using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace SpicyWeeks;

/// <summary>
/// Finds everything the mod touches in the game by shape. Obfuscated names (dez, egv, cnab, ...) change with every
/// game update, so none may appear in the mod's code: each target is described by the readable types around it
/// (Hex.Map.Map, Hex.QuestScript.Quests, ...), which survive obfuscation, and located when the game starts.
///
/// Pure reflection that compares types by full name, so tools/CompatCheck runs this same file against any
/// game build's interop assemblies without starting the game. A target must match exactly once: no match or an
/// ambiguous one is recorded in Problems and only the feature that needs it is turned off.
/// </summary>
internal sealed class GameModel
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly;
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly;

    private const string QuestsType = "Hex.QuestScript.Quests";
    private const string QuestDataType = "Hex.Session.Quests2.Data.Data";
    private const string SessionDataType = "Hex.Session.Data.Data";
    private const string StartInfoType = "Hex.Session.StartInfo";
    private const string MapType = "Hex.Map.Map";
    private const string MapDataType = "Hex.Map.MapData";
    private const string WeekType = "Hex.Session.Data.Week";
    private const string RandomType = "Hex.SerializableRandom";
    private const string ByteArray = "Il2CppStructArray<Byte>";

    private readonly Type[] _types;

    /// <summary>What could not be found, one readable line each. Empty when the game is fully supported.</summary>
    public List<string> Problems { get; } = new();

    // Quest system: the session's quest slot and the factory that builds a manager from a script.
    public MethodInfo QuestInit { get; }
    public MethodInfo QuestFactory { get; }

    // Session: static current session → its data, quest manager slot, and world → map.
    public PropertyInfo Session { get; }
    public PropertyInfo SessionData { get; }
    public PropertyInfo SessionQuests { get; }
    public PropertyInfo SessionWorld { get; }
    public PropertyInfo WorldMap { get; }
    public PropertyInfo StartInfo { get; }

    // Terrain: map → tile data, and map → occupancy table with its two per-tile counters.
    public PropertyInfo MapData { get; }
    public PropertyInfo MapOccupancy { get; }
    public PropertyInfo OccupancyBlocked { get; }
    public PropertyInfo OccupancyOther { get; }

    // Astrologer: picker methods to hook, lookup of an effect by sid, and the rolled effect's data.
    public MethodInfo[] WeekPickers { get; } = Array.Empty<MethodInfo>();
    public MethodInfo WeekLookup { get; }
    public PropertyInfo ResultWeek { get; }

    // Localization: static provider → sid table → entry's displayed text.
    public PropertyInfo TextProvider { get; }
    public PropertyInfo TextTable { get; }
    public PropertyInfo EntryText { get; }

    public bool CanInvade => QuestFactory != null && Session != null && SessionQuests != null
                             && SessionWorld != null && WorldMap != null && MapData != null;
    public bool CanReadTerrain => CanInvade && MapOccupancy != null && OccupancyBlocked != null && OccupancyOther != null;
    public bool CanOverrideWeeks => WeekPickers.Length > 0 && WeekLookup != null && ResultWeek != null;
    public bool CanAnnounce => Session != null && SessionData != null && EntryText != null;

    public GameModel(Assembly hex)
    {
        _types = LoadableTypes(hex);

        // Quest manager: bool Init(Quests, Data, campaignCounters).
        QuestInit = One("quest manager Init", _types.SelectMany(t => t.GetMethods(Instance))
            .Where(m => m.Name == "Init" && Safe(() => Name(m.ReturnType) == "Boolean" && m.GetParameters() is { Length: 3 } p
                        && Is(p[0].ParameterType, QuestsType) && Is(p[1].ParameterType, QuestDataType))));
        var manager = QuestInit?.DeclaringType;
        // static Manager X(Quests, int[] humans, int[] firstBot, campaignCounters): the obfuscator emits several
        // identical copies (new Data → fill → new Manager → Init); any works.
        QuestFactory = manager?.GetMethods(Static)
            .Where(m => Is(m.ReturnType, manager.FullName) && m.GetParameters() is { Length: 4 } p
                        && Is(p[0].ParameterType, QuestsType)
                        && Name(p[1].ParameterType) == "Il2CppStructArray<Int32>"
                        && Name(p[2].ParameterType) == "Il2CppStructArray<Int32>")
            .OrderByDescending(Callers).FirstOrDefault();
        if (manager != null && QuestFactory == null) Problems.Add("quest manager factory: no match");

        // The session holds the session data and a quest manager, and keeps itself in a static property.
        var session = One("session class", _types.Where(t => HasProperty(t, SessionDataType)
            && manager != null && HasProperty(t, manager.FullName)
            && t.GetProperties(Static).Any(p => Is(p.PropertyType, t.FullName))));
        if (session != null)
        {
            Session = OneProperty("current session", session, Static, p => Is(p.PropertyType, session.FullName));
            SessionData = OneProperty("session data", session, Instance, p => Is(p.PropertyType, SessionDataType));
            SessionQuests = OneProperty("session quest slot", session, Instance, p => Is(p.PropertyType, manager!.FullName));
            SessionWorld = OneProperty("session world", session, Instance,
                p => InHex(p.PropertyType) && HasProperty(p.PropertyType, MapType));
            if (SessionWorld != null)
                WorldMap = OneProperty("world map", SessionWorld.PropertyType, Instance, p => Is(p.PropertyType, MapType));
        }

        StartInfo = One("start info", Fields(_types.SelectMany(t => t.GetProperties(Static)), p => Is(p.PropertyType, StartInfoType)));

        var map = _types.FirstOrDefault(t => Is(t, MapType));
        if (map == null) Problems.Add($"{MapType}: no match");
        else
        {
            MapData = OneProperty("map data", map, Instance, p => Is(p.PropertyType, MapDataType));
            // Occupancy: the only map part with a tile config list and exactly two per-tile byte counters.
            MapOccupancy = OneProperty("tile occupancy", map, Instance,
                p => InHex(p.PropertyType) && HasProperty(p.PropertyType, "Hex.Map.TileConfig[]")
                                           && ByteArrays(p.PropertyType).Length == 2);
            if (MapOccupancy != null)
            {
                // In declaration order: "blocked by an object" first (the one SpawnSquad checks).
                var counters = ByteArrays(MapOccupancy.PropertyType);
                (OccupancyBlocked, OccupancyOther) = (counters[0], counters[1]);
            }
        }

        // Astrologer: Result X(SerializableRandom) and Result X(string), where Result wraps the Week config.
        var picker = One("week picker class", _types.Where(t => PickerResult(t) != null));
        if (picker != null)
        {
            var result = PickerResult(picker);
            var methods = picker.GetMethods(Instance)
                .Where(m => Is(m.ReturnType, result.FullName) && m.GetParameters().Length == 1).ToArray();
            // The obfuscator adds decoy copies that nothing calls; CallerCount tells the real one apart.
            var pickers = methods.Where(m => Is(m.GetParameters()[0].ParameterType, RandomType)).ToArray();
            var called = pickers.Where(m => Callers(m) > 0).ToArray();
            WeekPickers = called.Length > 0 ? called : pickers;
            WeekLookup = methods.Where(m => Name(m.GetParameters()[0].ParameterType) == "String")
                .OrderByDescending(Callers).FirstOrDefault();
            ResultWeek = OneProperty("rolled week", result, Instance, p => Is(p.PropertyType, WeekType));
        }

        // Text: a static provider with a Dictionary<string, Entry>, where Entry is (string, string, string[]).
        var text = One("text provider", Fields(_types.SelectMany(t => t.GetProperties(Static)),
            p => InHex(p.PropertyType) && TextTables(p.PropertyType).Length > 0));
        if (text != null)
        {
            TextTable = One("text table", TextTables(text.PropertyType));
            TextProvider = text;
            // The displayed text is the entry's second string (the one the provider's lookup returns).
            if (TextTable != null) EntryText = Fields(TextTable.PropertyType.GetGenericArguments()[1]
                .GetProperties(Instance), p => Name(p.PropertyType) == "String")[1];
        }
    }

    /// <summary>Every target and what it resolved to, for logs and the compatibility check.</summary>
    public IEnumerable<string> Describe()
    {
        foreach (var p in typeof(GameModel).GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (p.GetValue(this) is not { } value)
            {
                if (typeof(MemberInfo).IsAssignableFrom(p.PropertyType)) yield return $"{p.Name}: MISSING";
            }
            else if (value is MemberInfo m) yield return $"{p.Name}: {m.DeclaringType?.FullName}.{m.Name}";
            else if (value is MethodInfo[] ms) yield return $"{p.Name}: {string.Join(", ", ms.Select(x => $"{x.DeclaringType?.FullName}.{x.Name}"))}";
        }
    }

    private T One<T>(string what, IEnumerable<T> candidates) where T : MemberInfo
    {
        var found = candidates.ToList();
        if (found.Count == 1) return found[0];
        Problems.Add(found.Count == 0
            ? $"{what}: no match"
            : $"{what}: ambiguous ({string.Join(", ", found.Take(6).Select(m => $"{m.DeclaringType?.FullName}.{m.Name}"))})");
        return null;
    }

    private PropertyInfo OneProperty(string what, Type type, BindingFlags flags, Func<PropertyInfo, bool> match) =>
        One(what, Fields(type.GetProperties(flags), match));

    // Interop exposes an auto-property twice: its backing field ("_x_k__BackingField", a direct memory access) and
    // the accessor "x" (a call into game code). Keep only the field where both exist; plain fields have one entry.
    private static PropertyInfo[] Fields(IEnumerable<PropertyInfo> properties, Func<PropertyInfo, bool> match)
    {
        var matching = properties.Where(p => Safe(() => match(p))).ToArray();
        var backed = matching.Where(IsBackingField)
            .Select(p => (p.DeclaringType!.FullName, p.Name[1..^BackingSuffix.Length])).ToHashSet();
        return matching.Where(p => IsBackingField(p) || !backed.Contains((p.DeclaringType!.FullName, p.Name))).ToArray();
    }

    private const string BackingSuffix = "_k__BackingField";
    private static bool IsBackingField(PropertyInfo p) => p.Name.StartsWith('_') && p.Name.EndsWith(BackingSuffix);

    private static Type PickerResult(Type type)
    {
        var results = type.GetMethods(Instance)
            .Where(m => Safe(() => m.GetParameters() is { Length: 1 } p && Is(p[0].ParameterType, RandomType)
                                   && InHex(m.ReturnType) && HasProperty(m.ReturnType, WeekType)))
            .Select(m => m.ReturnType).Distinct().ToArray();
        return results.Length == 1 ? results[0] : null;
    }

    private static PropertyInfo[] ByteArrays(Type type) =>
        Fields(type.GetProperties(Instance), p => Name(p.PropertyType) == ByteArray);

    private static PropertyInfo[] TextTables(Type type) => Fields(type.GetProperties(Instance), p =>
        p.PropertyType.IsGenericType && p.PropertyType.Name == "Dictionary`2"
        && p.PropertyType.GetGenericArguments() is var args && Name(args[0]) == "String" && InHex(args[1])
        && Fields(args[1].GetProperties(Instance), _ => true).Select(x => Name(x.PropertyType))
            .SequenceEqual(new[] { "String", "String", "Il2CppStringArray" }));

    private static bool HasProperty(Type type, string typeName) =>
        type.GetProperties(Instance).Any(p => Safe(() => Is(p.PropertyType, typeName)));

    private static bool InHex(Type type) => type.IsClass && !type.IsGenericType && type.Assembly.GetName().Name == "Hex";

    private static bool Is(Type type, string fullName) => fullName.EndsWith("[]")
        ? type.IsGenericType && type.Name == "Il2CppReferenceArray`1" && type.GetGenericArguments()[0].FullName == fullName[..^2]
        : type.FullName == fullName;

    private static string Name(Type type) => type.IsGenericType
        ? $"{type.Name.Split('`')[0]}<{string.Join(",", type.GetGenericArguments().Select(a => a.Name))}>"
        : type.Name;

    private static int Callers(MethodInfo m) => m.GetCustomAttributesData()
        .Where(a => a.AttributeType.Name == "CallerCountAttribute")
        .Select(a => (int)a.ConstructorArguments[0].Value!).FirstOrDefault();

    // A member whose own type cannot be loaded is simply not the one we are looking for.
    private static bool Safe(Func<bool> match)
    {
        try { return match(); }
        catch (Exception e) when (e is TypeLoadException or System.IO.IOException) { return false; }
    }

    private static Type[] LoadableTypes(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null).ToArray(); }
    }
}
