using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Hex.Render;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Object = UnityEngine.Object;

namespace H3raldry;

/// <summary>
/// Sorts everything drawn on the map by kind and applies the clarity changes. Every change is remembered with its
/// original value, so Restore puts the game's own look back exactly.
/// </summary>
internal sealed class MapScene
{
    private const string Outline = "_ContourLinesOpacity";
    private const string InnerLines = "_NormalBasedContourLines";
    private const string MainTexture = "_MainTex";

    private sealed record Owner(Transform Root, Kind Kind);

    private readonly HashSet<int> _seen = new();
    private readonly List<(Renderer Renderer, bool Enabled)> _hidden = new();
    private readonly Dictionary<int, GameObject> _removed = new();
    private readonly Dictionary<int, (Transform Transform, Vector3 Scale)> _scaled = new();
    private readonly Dictionary<int, (Material Material, Action Undo)> _changed = new();
    private readonly Queue<(Material Material, Texture Texture, bool Scenery)> _toPaint = new();
    private readonly Contours _contours;

    public MapScene(Contours contours) => _contours = contours;

    private readonly HashSet<int> _usefulMaterials = new();

    private const int LookedAtPerFrame = 300;
    private Il2CppArrayBase<Renderer> _scan;
    private int _scanned;
    private readonly List<(Renderer Renderer, Owner Owner)> _fresh = new();

    /// <summary>Starts looking for objects that appeared since the last time; at once, or a few per frame through ScanNext.</summary>
    public void Apply(bool atOnce)
    {
        if (_scan == null) (_scan, _scanned) = (Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None), 0);
        // Right after a switch everything is new, and should change in one go.
        if (atOnce || _seen.Count == 0) Scan(int.MaxValue);
    }

    public void ScanNext()
    {
        if (_scan != null) Scan(LookedAtPerFrame);
    }

    private void Scan(int count)
    {
        var watch = Stopwatch.StartNew();
        for (; _scanned < _scan.Length && count > 0; _scanned++, count--)
        {
            var renderer = _scan[_scanned];
            if (renderer == null || !_seen.Add(renderer.GetInstanceID())) continue;
            if (Find(renderer.transform) is { } owner) _fresh.Add((renderer, owner));
        }

        if (_scanned < _scan.Length) return;
        _scan = null;
        Change(_fresh, watch);
        _fresh.Clear();
    }

    private void Change(List<(Renderer Renderer, Owner Owner)> fresh, Stopwatch watch)
    {
        // Materials shared with something useful must keep their colour, so collect those first.
        foreach (var (renderer, _) in fresh.Where(f => f.Owner.Kind is Kind.Building or Kind.Pickup))
            foreach (var material in renderer.sharedMaterials)
                if (material != null) _usefulMaterials.Add(material.GetInstanceID());

        // The regular style is the game's own picture; only the contours come on top.
        var calm = Plugin.Style.Value != Style.Regular;
        foreach (var (renderer, owner) in fresh)
        {
            var particles = renderer.TryCast<ParticleSystemRenderer>() != null;
            if (calm && owner.Kind == Kind.Ambience && Plugin.HideAmbience.Value) Remove(owner.Root.gameObject);
            else if (calm && particles && owner.Kind == Kind.Pickup && Plugin.HidePickupEffects.Value) Hide(renderer);
            else if (particles) continue;
            else if (owner.Kind == Kind.Scenery && calm) Each(renderer, Calm);
            else if (owner.Kind is Kind.Building or Kind.Pickup)
            {
                if (calm) Each(renderer, Improve);
                _contours.Add(renderer, owner.Root, owner.Kind);
            }

            if (calm && owner.Kind == Kind.Pickup) Enlarge(owner.Root);
        }

        _contours.AddUnits();
        if (Plugin.Style.Value == Style.Heroes3)
            foreach (var renderer in _contours.UnitRenderers) if (renderer != null) Each(renderer, Ink);

        if (fresh.Count > 0)
            Plugin.L.LogInfo($"Map objects: {fresh.Count} new ({string.Join(", ", fresh.GroupBy(f => f.Owner.Kind).Select(g => $"{g.Count()} {g.Key}"))}); " +
                             $"total removed {_removed.Count}, effects hidden {_hidden.Count}, materials changed {_changed.Count}, enlarged {_scaled.Count}, contours {_contours.Count}; {watch.ElapsedMilliseconds} ms");
    }

    /// <summary>Battle: only the fighters are touched.</summary>
    public void ApplyBattle(Camera camera)
    {
        _contours.AddFighters(camera);
        if (Plugin.Style.Value != Style.Heroes3) return;
        foreach (var renderer in _contours.UnitRenderers) if (renderer != null) Each(renderer, Ink);
    }

    public void Restore()
    {
        foreach (var (renderer, enabled) in _hidden) if (renderer != null) renderer.enabled = enabled;
        foreach (var (transform, scale) in _scaled.Values) if (transform != null) transform.localScale = scale;
        foreach (var (material, undo) in _changed.Values) if (material != null) undo();
        foreach (var item in _removed.Values) if (item != null) item.SetActive(true);
        _scan = null;
        _fresh.Clear();
        _hidden.Clear();
        _removed.Clear();
        _scaled.Clear();
        _changed.Clear();
        _contours.Clear();
        _toPaint.Clear();
        _seen.Clear();
        _usefulMaterials.Clear();
    }

    // The nearest parent named like a map object prefab.
    private static Owner Find(Transform transform)
    {
        for (var depth = 0; transform != null && depth < 10; depth++, transform = transform.parent)
            if (Catalog.Of(transform.name) is var kind and not Kind.Unknown) return new Owner(transform, kind);
        return null;
    }

    // Switched off as a whole, so its animation and particles stop costing time too.
    private void Remove(GameObject item)
    {
        if (!item.activeSelf || !_removed.TryAdd(item.GetInstanceID(), item)) return;
        item.SetActive(false);
    }

    private void Hide(Renderer renderer)
    {
        _hidden.Add((renderer, renderer.enabled));
        renderer.enabled = false;
    }

    private void Enlarge(Transform root)
    {
        if (Plugin.PickupScale.Value <= 1f || _scaled.ContainsKey(root.GetInstanceID())) return;
        _scaled[root.GetInstanceID()] = (root, root.localScale);
        root.localScale *= Plugin.PickupScale.Value;
    }

    // On the shared material: one change covers every copy of the object and keeps the game's draw batching.
    private void Each(Renderer renderer, Func<Material, Action> change)
    {
        foreach (var material in renderer.sharedMaterials)
            if (material != null && !_changed.ContainsKey(material.GetInstanceID()) && change(material) is { } undo)
                _changed[material.GetInstanceID()] = (material, undo);
    }

    // Scenery: no ink outline, faded texture. Returns how to undo it, or null if the material was left alone.
    private Action Calm(Material material)
    {
        if (_usefulMaterials.Contains(material.GetInstanceID())) return null;
        Action undo = null;
        if (Plugin.OutlineOnlyUseful.Value && material.HasProperty(Outline))
        {
            var outline = material.GetFloat(Outline);
            material.SetFloat(Outline, 0f);
            undo += () => material.SetFloat(Outline, outline);
        }

        if ((Plugin.SceneryFade.Value > 0f || Plugin.SceneryBrightness.Value < 1f) && material.HasProperty(MainTexture)
            && material.GetTexture(MainTexture) is { } texture && texture != null)
        {
            _toPaint.Enqueue((material, texture, true));
            undo += () => material.SetTexture(MainTexture, texture);
        }

        return undo;
    }

    private Action Improve(Material material)
    {
        var undo = Plugin.Style.Value == Style.Heroes3 ? Ink(material) : null;
        if (Plugin.Style.Value is Style.SongsOfConquest or Style.Hoyo && material.HasProperty(MainTexture) && material.GetTexture(MainTexture) is { } texture && texture != null)
        {
            _toPaint.Enqueue((material, texture, false));
            undo += () => material.SetTexture(MainTexture, texture);
        }

        return undo;
    }

    // Lines where a surface turns, not only where one object ends: the game has this, but almost no material uses it.
    private static Action Ink(Material material)
    {
        if (Plugin.InkLines.Value <= 0f || !material.HasProperty(InnerLines)) return null;
        var before = material.GetFloat(InnerLines);
        material.SetFloat(InnerLines, 1f);
        return () => material.SetFloat(InnerLines, before);
    }

    /// <summary>Applies waiting painted textures: any number already made, but at most one new one per frame.</summary>
    public void PaintNext()
    {
        while (_toPaint.Count > 0)
        {
            var (material, texture, scenery) = _toPaint.Dequeue();
            if (material == null || texture == null) continue;
            var ready = Muted.IsPainted(texture);
            if ((scenery ? Muted.Scenery(texture) : Muted.Painted(texture)) is { } painted) material.SetTexture(MainTexture, painted);
            if (!ready) return;
        }
    }

    /// <summary>Writes what the map is made of: kinds, shaders with their settings, and unmatched object names.</summary>
    public static void Survey(Camera camera, string file)
    {
        var text = new StringBuilder();
        text.AppendLine($"camera {camera.name}: fov {camera.fieldOfView}, orthographic {camera.orthographic}, position {camera.transform.position}, " +
                        $"rotation {camera.transform.eulerAngles}, near {camera.nearClipPlane}, far {camera.farClipPlane}");
        foreach (var component in camera.GetComponents<Component>()) text.AppendLine($"  {component.GetIl2CppType().FullName}");

        var renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r != null)
            .Select(r => (Renderer: r, Owner: Find(r.transform))).ToList();
        text.AppendLine().AppendLine($"{renderers.Count} renderers");
        foreach (var group in renderers.GroupBy(r => (Kind: r.Owner?.Kind ?? Kind.Unknown, Type: r.Renderer.GetIl2CppType().Name)).OrderByDescending(g => g.Count()))
            text.AppendLine($"  {group.Count(),6} {group.Key.Kind} {group.Key.Type}");

        text.AppendLine().AppendLine("shaders per kind");
        var shaders = new Dictionary<string, Shader>();
        foreach (var group in renderers.SelectMany(r => r.Renderer.sharedMaterials.Where(m => m != null && m.shader != null)
                     .Select(m => (Kind: r.Owner?.Kind ?? Kind.Unknown, m.shader))).GroupBy(x => (x.Kind, x.shader.name)).OrderByDescending(g => g.Count()))
        {
            text.AppendLine($"  {group.Count(),6} {group.Key.Kind} {group.Key.name}");
            shaders[group.Key.name] = group.First().shader;
        }

        text.AppendLine().AppendLine("shader properties");
        foreach (var (name, shader) in shaders)
            text.AppendLine($"  {name}: {string.Join(", ", Enumerable.Range(0, shader.GetPropertyCount()).Select(i => $"{shader.GetPropertyName(i)}:{shader.GetPropertyType(i)}"))}");

        foreach (var kind in Enum.GetValues<Kind>())
        {
            text.AppendLine().AppendLine($"sample paths, {kind}");
            foreach (var path in renderers.Where(r => (r.Owner?.Kind ?? Kind.Unknown) == kind).Select(r => PathOf(r.Renderer.transform)).Distinct().Take(kind == Kind.Unknown ? 250 : 25))
                text.AppendLine("  " + path);
        }

        text.AppendLine().AppendLine("flags");
        foreach (var flag in Object.FindObjectsByType<BhFlagRenderer>(FindObjectsSortMode.None)) text.AppendLine($"  {PathOf(flag.transform)} at {flag.transform.position}");

        text.AppendLine().AppendLine("building sizes");
        foreach (var building in renderers.Where(r => r.Owner is { Kind: Kind.Building }).GroupBy(r => r.Owner.Root.name).Take(30))
            text.AppendLine($"  {building.Key}: size {building.First().Renderer.bounds.size}, at {building.First().Owner.Root.position}, scale {building.First().Owner.Root.lossyScale}");

        File.WriteAllText(file, text.ToString());
    }

    private static string PathOf(Transform transform)
    {
        var path = transform.name;
        for (var t = transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
        return path;
    }
}
