using System;
using System.Reflection;
using Hex.QuestScript;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Map = Hex.Map.Map;
using MapData = Hex.Map.MapData;
using SessionData = Hex.Session.Data.Data;
using StartInfo = Hex.Session.StartInfo;

namespace SpicyWeeks;

/// <summary>
/// The running game, read through the targets GameModel located. Everything obfuscated goes through here as
/// reflection; code elsewhere only sees readable game types.
/// </summary>
internal static class Game
{
    public static GameModel Model { get; private set; }

    public static void Locate()
    {
        Model = new GameModel(typeof(Quests).Assembly);
        foreach (var line in Model.Describe()) Plugin.L.LogDebug($"Game target {line}");
        foreach (var problem in Model.Problems) Plugin.L.LogWarning($"Game target not found: {problem}");
        if (!Model.CanInvade) Plugin.L.LogWarning("This game version changed too much: invasions are off until the mod is updated");
        else if (!Model.CanReadTerrain) Plugin.L.LogWarning("Map terrain not recognised: invasion stacks use unfiltered random tiles");
        if (!Model.CanOverrideWeeks) Plugin.L.LogWarning("Astrologer not recognised: banned effects and invasion announcements are off");
        else if (!Model.CanAnnounce) Plugin.L.LogWarning("Game texts not recognised: invasion weeks keep the normal week effect");
    }

    /// <summary>The current session, or null outside a game.</summary>
    public static Il2CppObjectBase Session() => Get<Il2CppObjectBase>(Model.Session, null);

    public static SessionData SessionData() => Session() is { } s ? Get<SessionData>(Model.SessionData, s) : null;

    /// <summary>
    /// The lobby's start info: shared by every client in a game. Kept by the game in a static field.
    /// </summary>
    public static StartInfo StartInfo() => Get<StartInfo>(Model.StartInfo, null);

    public static bool HasQuestManager(Il2CppObjectBase session) => Get<object>(Model.SessionQuests, session) != null;

    public static void SetQuestManager(Il2CppObjectBase session, object manager) => Model.SessionQuests.SetValue(session, manager);

    /// <summary>Builds a quest manager from a script. Random maps never do this themselves: their start path skips the quest system.</summary>
    public static object CreateQuestManager(Quests script, int[] humans, int[] firstBot) =>
        Model.QuestFactory.Invoke(null, new object[]
        {
            script, new Il2CppStructArray<int>(humans), new Il2CppStructArray<int>(firstBot), null,
        });

    public static Map Map()
    {
        var world = Session() is { } s ? Get<object>(Model.SessionWorld, s) : null;
        return world == null ? null : Get<Map>(Model.WorldMap, world);
    }

    public static MapData MapData() => Map() is { } map ? Get<MapData>(Model.MapData, map) : null;

    public static bool TryGetMapSize(out int width, out int height)
    {
        width = height = 0;
        if (MapData() is not { } data) return false;
        (width, height) = (data.sizeX_, data.sizeZ_);
        return width is >= 8 and <= 1024 && height is >= 8 and <= 1024;
    }

    /// <summary>The map's two per-tile object counters: tiles blocked by an object, and a second one (debug only).</summary>
    public static (Il2CppStructArray<byte> Blocked, Il2CppStructArray<byte> Other) Occupancy(Map map)
    {
        var table = Get<object>(Model.MapOccupancy, map);
        return table == null
            ? (null, null)
            : (Get<Il2CppStructArray<byte>>(Model.OccupancyBlocked, table), Get<Il2CppStructArray<byte>>(Model.OccupancyOther, table));
    }

    private static T Get<T>(PropertyInfo property, object target) where T : class => property?.GetValue(target) as T;
}
