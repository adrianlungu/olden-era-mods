using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Mono.Cecil;
using SpicyWeeks;

// Will the mod work on a game build? Checked without starting the game:
//   1. every obfuscated target is found by shape (the mod's own GameModel);
//   2. with a built SpicyWeeks.dll: every game type and member it was compiled against still exists;
//   3. with the game's Core.zip: the creatures and week effects the mod names still exist, with the same strength ranges.
// Usage: CompatCheck <interop folder> [dependency folders] [SpicyWeeks.dll] [Core.zip]
// Exit code 0 = compatible, 1 = something needs attention.
var folders = args.Where(Directory.Exists).ToList();
if (folders.Count == 0 || args.Any(a => !Directory.Exists(a) && !File.Exists(a)))
{
    Console.Error.WriteLine("usage: CompatCheck <interop folder> [dependency folders] [SpicyWeeks.dll] [Core.zip]");
    return 2;
}

var problems = new List<string>();
CheckTargets();
if (args.FirstOrDefault(a => a.EndsWith(".dll")) is { } plugin) CheckReferences(plugin);
if (args.FirstOrDefault(a => a.EndsWith(".zip")) is { } core) CheckData(core);

foreach (var problem in problems) Console.WriteLine("PROBLEM " + problem);
Console.WriteLine(problems.Count == 0 ? "COMPATIBLE" : "NOT COMPATIBLE");
return problems.Count == 0 ? 0 : 1;

void CheckTargets()
{
    var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
    var files = folders.Append(runtime).SelectMany(d => Directory.GetFiles(d, "*.dll")).GroupBy(Path.GetFileName).Select(g => g.First());
    using var context = new MetadataLoadContext(new PathAssemblyResolver(files), typeof(object).Assembly.GetName().Name);
    var model = new GameModel(context.LoadFromAssemblyPath(Path.GetFullPath(Path.Combine(folders[0], "Hex.dll"))));

    foreach (var line in model.Describe()) Console.WriteLine("  " + line);
    problems.AddRange(model.Problems);
    if (!model.CanInvade) problems.Add("invasions would be off");
    if (!model.CanReadTerrain) problems.Add("spawn tiles would be unfiltered");
    if (!model.CanOverrideWeeks || !model.CanAnnounce) problems.Add("week effects or announcements would be off");
}

void CheckReferences(string path)
{
    var resolver = new DefaultAssemblyResolver();
    foreach (var known in resolver.GetSearchDirectories()) resolver.RemoveSearchDirectory(known);
    foreach (var folder in folders) resolver.AddSearchDirectory(folder);
    using var module = ModuleDefinition.ReadModule(path, new ReaderParameters { AssemblyResolver = resolver });

    // Only what comes from the game or the interop; the .NET runtime ships with the mod.
    var available = folders.SelectMany(d => Directory.GetFiles(d, "*.dll")).Select(Path.GetFileNameWithoutExtension).ToHashSet();
    var members = module.GetMemberReferences()
        .Where(m => m.DeclaringType != null && available.Contains(Scope(m.DeclaringType))).ToList();
    var types = module.GetTypeReferences().Where(t => available.Contains(Scope(t))).ToList();
    foreach (var type in types.Where(t => t.Resolve() == null)) problems.Add($"missing type {type.FullName}");
    foreach (var member in members.Where(m => !Resolves(m))) problems.Add($"missing member {member.FullName}");
    // Unity methods the game does not use are stripped from it; interop then has a stub that only throws.
    foreach (var member in members.Where(m => Resolves(m) && IsThrowingStub(m))) problems.Add($"stripped from the game: {member.FullName}");
    // Restored Unity methods can also call something that does not exist, which only fails when they run.
    var visited = new Dictionary<string, string>();
    foreach (var member in members.OfType<MethodReference>().Where(m => Resolves(m) && !IsThrowingStub(m)))
        if (Broken(member, visited, 0) is { } why) problems.Add($"fails when called: {member.FullName} ({why})");
    Console.WriteLine($"  {Path.GetFileName(path)}: {types.Count} game types and {members.Count} members referenced");
}

static string Scope(TypeReference type) => type.GetElementType().Scope.Name;

// What a method would trip over, following the calls it makes inside the game's assemblies; null if nothing.
static string Broken(MethodReference reference, Dictionary<string, string> visited, int depth)
{
    if (visited.TryGetValue(reference.FullName, out var known)) return known;
    visited[reference.FullName] = null;
    MethodDefinition method;
    try { method = reference.Resolve(); }
    catch (AssemblyResolutionException) { return null; }
    if (method == null) return visited[reference.FullName] = $"no {reference.FullName}";
    if (!method.HasBody || depth > 6) return null;
    if (IsThrowingStub(method)) return visited[reference.FullName] = $"stripped {method.FullName}";
    foreach (var called in method.Body.Instructions.Select(i => i.Operand).OfType<MethodReference>())
        if (called.DeclaringType is not ArrayType && Broken(called, visited, depth + 1) is { } why) return visited[reference.FullName] = why;
    return null;
}

static bool IsThrowingStub(MemberReference member) =>
    member.Resolve() is MethodDefinition { HasBody: true } method
    && method.Body.Instructions.Any(i => i.Operand is string text && text.Contains("unstripping failed"));

static bool Resolves(MemberReference member)
{
    try { return member.Resolve() != null; }
    catch (AssemblyResolutionException) { return false; }
}

void CheckData(string path)
{
    using var zip = ZipFile.OpenRead(path);
    var squads = zip.Entries.Where(e => e.Name.Contains("_one_unit_t") && e.Name.EndsWith(".json"))
        .GroupBy(e => Path.GetFileNameWithoutExtension(e.Name)).ToDictionary(g => g.Key, g => g.First());
    var pool = Creatures.Pool("all");
    foreach (var creature in pool)
    {
        if (!squads.TryGetValue(creature.SquadId, out var entry)) { problems.Add($"creature squad {creature.SquadId} is gone"); continue; }
        var squad = Json(entry).GetProperty("array")[0];
        var min = squad.GetProperty("dynamicSquad").GetProperty("requiredValue").GetInt32();
        var max = squad.GetProperty("randomSquad").GetProperty("maxValue").GetInt32();
        if ((min, max) != (creature.Min, creature.Max))
            problems.Add($"{creature.SquadId} now ranges {min}..{max}, the mod expects {creature.Min}..{creature.Max}");
    }

    var weeks = zip.Entries.Where(e => e.FullName.StartsWith("DB/weeks/") && e.Name.EndsWith(".json"))
        .SelectMany(e => Json(e).GetProperty("array").EnumerateArray().Select(w => w.GetProperty("id").GetString())).ToHashSet();
    foreach (var sid in new[] { "astrologist_week_10", "astrologist_month_10", "astrologist_month_5", "astrologist_month_1" })
        if (!weeks.Contains(sid)) problems.Add($"week effect {sid} is gone");
    Console.WriteLine($"  {Path.GetFileName(path)}: {pool.Length} creatures and {weeks.Count} week effects checked");
}

static JsonElement Json(ZipArchiveEntry entry)
{
    using var stream = entry.Open();
    return JsonDocument.Parse(stream, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }).RootElement;
}

namespace SpicyWeeks
{
    // Stands in for the BepInEx plugin class, whose logger Creatures uses.
    internal static class Plugin
    {
        internal static class L
        {
            public static void LogWarning(string text) => Console.WriteLine("  " + text);
        }
    }
}
