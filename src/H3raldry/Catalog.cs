using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using UnityEngine;

namespace H3raldry;

/// <summary>What a map object is for, from the game's own tags.</summary>
internal enum Kind { Unknown, Scenery, Ambience, Pickup, Building }

/// <summary>
/// The game's own list in Core.zip: DB/map/objects tags every prefab (environment, animal, resource, interactable, ...).
/// Scene objects are matched by prefab name, which needs nothing obfuscated.
/// </summary>
internal static class Catalog
{
    private static readonly Dictionary<string, Kind> Prefabs = new(StringComparer.OrdinalIgnoreCase);

    public static int Count => Prefabs.Count;

    public static void Load()
    {
        using var zip = ZipFile.OpenRead(Path.Combine(Application.streamingAssetsPath, "Core.zip"));

        foreach (var entry in Entries(zip, "DB/map/objects/"))
            Each(entry, item =>
            {
                var kind = KindOf(Text(item, "tag"));
                if (kind == Kind.Unknown || !item.TryGetProperty("prefs", out var prefabs)) return;
                foreach (var prefab in prefabs.EnumerateArray())
                    if (prefab.GetString() is { } path) Prefabs[path[(path.LastIndexOf('/') + 1)..]] = kind;
            });
    }

    private static IEnumerable<ZipArchiveEntry> Entries(ZipArchive zip, string folder) =>
        zip.Entries.Where(e => e.FullName.StartsWith(folder) && e.Name.EndsWith(".json"));

    private static void Each(ZipArchiveEntry entry, Action<JsonElement> action)
    {
        try
        {
            using var stream = entry.Open();
            using var json = JsonDocument.Parse(stream, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            if (!json.RootElement.TryGetProperty("array", out var array)) return;
            foreach (var item in array.EnumerateArray()) action(item);
        }
        catch (JsonException e)
        {
            Plugin.L.LogWarning($"Skipped {entry.FullName}: {e.Message}");
        }
    }

    private static string Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static Kind KindOf(string tag) => tag switch
    {
        "Environment" => Kind.Scenery,
        "Animals" or "FX" => Kind.Ambience,
        "Resource" or "Artifact" => Kind.Pickup,
        "Interact" => Kind.Building,
        _ => Kind.Unknown,
    };

    /// <summary>The kind of a scene object by its name: "tree_dirt_1(Clone)" or "tree_dirt_1 (3)" → tree_dirt_1.</summary>
    public static Kind Of(string objectName)
    {
        var end = objectName.IndexOf('(');
        return Prefabs.TryGetValue((end < 0 ? objectName : objectName[..end]).Trim(), out var known) ? known : Kind.Unknown;
    }
}
