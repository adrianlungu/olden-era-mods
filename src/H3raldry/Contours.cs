using System;
using System.Collections.Generic;
using System.Linq;
using Hex.Render;
using Hex.Session.World;
using SpicyWeeks;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;
using Object = UnityEngine.Object;
using SessionData = Hex.Session.Data.Data;
using StartInfo = Hex.Session.StartInfo;

namespace H3raldry;

/// <summary>
/// A crisp coloured contour around every useful thing, instead of the game's soft glow. Each object gets its own, drawn
/// from back to front, so a hero in front of a castle keeps a complete line of its own.
///
/// Per object, into a transparent picture: its silhouette in the contour colour, shifted one step to each side, then
/// the silhouette itself cut out again. What is left is a line around it, which is laid over the map.
/// Only things on explored tiles are drawn; the line ignores fog of war, so anything else would give it away.
/// </summary>
internal sealed class Contours
{
    private enum Role { Building, Town, Pickup, OwnHero, OtherHero, Stack, Fighter }

    private sealed class Item
    {
        public Transform Root;
        public Role Role;
        public bool Visible;
        public Vector3 Position;
        public float Depth;
        public bool Moves => Role is Role.OwnHero or Role.OtherHero or Role.Stack or Role.Fighter;
        public readonly List<(Renderer Renderer, int[] Parts)> Renderers = new();
    }

    private static readonly Dictionary<Role, Color> Colours = new()
    {
        [Role.Building] = Rgb(0xF2C14E), [Role.Pickup] = Rgb(0xFFF1B8), [Role.Town] = Rgb(0xF5F5F5),
        [Role.OwnHero] = Rgb(0x35E0FF), [Role.OtherHero] = Rgb(0xFF3B3B), [Role.Stack] = Rgb(0xFF6A3D),
        [Role.Fighter] = Rgb(0xFFF1D6),
    };

    private readonly Dictionary<int, Item> _items = new();
    private readonly GameModel _game;
    private readonly Dictionary<Role, Material> _solid = new();
    private Material _erase, _overlay, _mark;
    private RenderTexture _lines;
    private bool _logged, _sideLogged;

    // What to draw in this frame; worked out once and used for every pass.
    private readonly List<(Role Role, List<(Renderer Renderer, int[] Parts)> Renderers)> _shown = new();
    private int _shownFrame = -1;

    /// <summary>When something that can walk last did so on screen.</summary>
    public static float LastMove { get; private set; }

    /// <summary>What the drawing hook uses; null = no contours.</summary>
    public static Contours Active { get; private set; }

    public Contours() => _game = new GameModel(typeof(Hex.QuestScript.Quests).Assembly);

    public int Count => _items.Count;

    /// <summary>Every object that gets a contour: buildings, pickups, heroes and creature stacks.</summary>
    public IEnumerable<Transform> Roots => _items.Values.Where(i => i.Root != null).Select(i => i.Root);

    public void Add(Renderer renderer, Transform root, Kind kind)
    {
        if (Parts(renderer) is not { Length: > 0 } parts) return;
        if (!_items.TryGetValue(root.GetInstanceID(), out var item))
            _items[root.GetInstanceID()] = item = new Item
                { Root = root, Role = kind == Kind.Pickup ? Role.Pickup : root.name.Contains("_city") || root.name.StartsWith("necropolis") ? Role.Town : Role.Building };
        item.Renderers.Add((renderer, parts));
    }

    /// <summary>Heroes (children of the scene's WORLD object) and creature stacks (marked by a component of the game).</summary>
    public void AddUnits()
    {
        var world = GameObject.Find("WORLD");
        for (var i = 0; world != null && i < world.transform.childCount; i++)
        {
            var unit = world.transform.GetChild(i);
            if (unit.name.Contains("_hero_")) AddUnit(unit, Role.OtherHero);
        }

        foreach (var squad in Object.FindObjectsByType<BhSquadViewHelper>(FindObjectsSortMode.None))
            if (squad != null) AddUnit(squad.transform, Role.Stack);
    }

    /// <summary>Creatures and heroes in battle: animated models the game created for it, unlike the birds and sheep of the scenery.</summary>
    public void AddFighters(Camera camera)
    {
        foreach (var animator in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
        {
            if (animator == null || _items.ContainsKey(animator.transform.GetInstanceID())) continue;
            var layer = animator.gameObject.layer;
            if (layer == LayerMask.NameToLayer("UI") || (camera.cullingMask & (1 << layer)) == 0) continue;
            if (animator.GetComponentInChildren<SkinnedMeshRenderer>() == null) continue;
            var (created, inside) = (animator.name.EndsWith("(Clone)"), false);
            for (var parent = animator.transform.parent; parent != null; parent = parent.parent)
            {
                created |= parent.name.EndsWith("(Clone)");
                inside |= parent.GetComponent<Animator>() != null;
            }

            if (created && !inside) AddUnit(animator.transform, Role.Fighter);
        }
    }

    /// <summary>In battle everything is in plain sight.</summary>
    public void ShowAll()
    {
        foreach (var id in _items.Where(i => i.Value.Root == null).Select(i => i.Key).ToList()) _items.Remove(id);
        foreach (var item in _items.Values) item.Visible = item.Root.gameObject.activeInHierarchy;
        Active = this;
    }

    private void AddUnit(Transform unit, Role role)
    {
        if (_items.ContainsKey(unit.GetInstanceID())) return;
        var item = new Item { Root = unit, Role = role };
        foreach (var renderer in unit.GetComponentsInChildren<Renderer>())
            if (Parts(renderer) is { Length: > 0 } parts) item.Renderers.Add((renderer, parts));
        // The model can load a moment after its holder; try again at the next scan.
        if (item.Renderers.Count > 0) _items[unit.GetInstanceID()] = item;
    }

    // Which parts of a model make up its shape: leaves out effects, flags, glass and the painted ground under buildings.
    private static int[] Parts(Renderer renderer)
    {
        if (renderer.TryCast<ParticleSystemRenderer>() != null || renderer.name == "Quad" || renderer.name.Contains("decal")
            || renderer.GetComponent<BhFlagRenderer>() != null) return null;
        var materials = renderer.sharedMaterials;
        return Enumerable.Range(0, materials.Length).Where(i => materials[i] is { } m && m != null && m.shader != null
            && m.shader.name is "Hex/Lit" or "Hex/Environment" && materials[i].renderQueue < 2900).ToArray();
    }

    public IEnumerable<Renderer> UnitRenderers => _items.Values.Where(i => i.Role is Role.OwnHero or Role.OtherHero or Role.Stack or Role.Fighter).SelectMany(i => i.Renderers).Select(r => r.Renderer);

    /// <summary>Works out which objects are on explored tiles and which heroes are yours. Cheap enough to do every second.</summary>
    public void Refresh()
    {
        Active = null;
        foreach (var id in _items.Where(i => i.Value.Root == null).Select(i => i.Key).ToList()) _items.Remove(id);

        var session = _game.Session?.GetValue(null);
        var data = session == null ? null : _game.SessionData?.GetValue(session) as SessionData;
        var start = _game.StartInfo?.GetValue(null) as StartInfo;
        var sides = start?.sides;
        if (data?.sides?.array == null || sides == null) return;

        // The game lists the sides played on this computer. Several of them (hotseat) means no contours: guessing whose turn
        // it is could reveal another player's map.
        var humans = Enumerable.Range(0, sides.Length).Where(i => sides[i]?.eType.ToString() == "Player").ToList();
        var mySides = start.mySides is { Length: > 0 } own ? own.ToArray().ToList() : humans;
        if (mySides.Count != 1 || !humans.Contains(mySides[0]) || mySides[0] >= data.sides.array.Length) return;
        var me = mySides[0];
        if (!_sideLogged)
        {
            _sideLogged = true;
            Plugin.L.LogInfo($"Contours: this computer plays side {me}, {humans.Count} human player(s)");
        }

        var fog = data.sides.array[me]?.fogData;
        if (fog?.visibilityMap == null) return;
        int width = fog.sizeX, height = fog.sizeZ;

        var mine = new HashSet<string>();
        if (data.heroes?.list != null)
            foreach (var hero in data.heroes.list) if (hero != null && hero.sideId == me) mine.Add(hero.configSid);

        foreach (var item in _items.Values)
        {
            // Tile (x, z) is at world (x - width / 2, z - height / 2).
            var position = item.Moves ? item.Root.position : item.Position = item.Root.position;
            int x = Mathf.RoundToInt(position.x + width / 2f), z = Mathf.RoundToInt(position.z + height / 2f);
            item.Visible = item.Root.gameObject.activeInHierarchy && x >= 0 && z >= 0 && x < width && z < height && fog.visibilityMap[x + z * width];
            if (item.Role is Role.OwnHero or Role.OtherHero) item.Role = mine.Contains(item.Root.name) ? Role.OwnHero : Role.OtherHero;
        }

        Active = this;
    }

    // Back to front.
    private List<(Role Role, List<(Renderer Renderer, int[] Parts)> Renderers)> Shown(Camera camera)
    {
        if (_shownFrame == Time.frameCount) return _shown;
        _shownFrame = Time.frameCount;
        _shown.Clear();
        var view = new Viewpoint(camera);
        var near = new List<Item>();
        foreach (var item in _items.Values)
        {
            if (!item.Visible) continue;
            var moved = false;
            if (item.Moves)
            {
                if (item.Root == null) continue;
                var position = item.Root.position;
                moved = (position - item.Position).sqrMagnitude > 0.00001f;
                item.Position = position;
            }

            // Buildings and pickups stay where they are: their position is read once a second, in Refresh.
            if (!view.Sees(item.Position, 0.15f, 0.25f, 0.15f, out item.Depth) || item.Root == null) continue;
            if (moved) LastMove = Time.unscaledTime;
            near.Add(item);
        }

        foreach (var item in near.OrderByDescending(i => i.Depth))
            _shown.Add((item.Role, item.Renderers.Where(r => r.Renderer != null && r.Renderer.enabled && r.Renderer.gameObject.activeInHierarchy).ToList()));
        return _shown;
    }

    /// <summary>Marks every useful object, in the current target's stencil buffer.</summary>
    public void Mark(CommandBuffer command, Camera camera)
    {
        if (_mark == null)
        {
            _mark = Canvas.Material();
            foreach (var (name, value) in new[] { ("_Stencil", 1f), ("_StencilComp", (float)CompareFunction.Always), ("_StencilOp", (float)StencilOp.Replace), ("_ColorMask", 0f) })
                _mark.SetFloat(name, value);
        }

        command.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.nonJitteredProjectionMatrix);
        foreach (var (_, renderers) in Shown(camera)) Silhouette(command, renderers, _mark);
    }

    /// <summary>Draws the contours over a picture, at the given resolution and thickness in its pixels.</summary>
    public void Draw(CommandBuffer command, RenderTargetIdentifier picture, Camera camera, int width, int height, float thickness, bool smooth)
    {
        Prepare(width, height, smooth ? 4 : 1);
        command.SetRenderTarget(new RenderTargetIdentifier(_lines));
        command.ClearRenderTarget(false, true, Color.clear);

        var view = camera.worldToCameraMatrix;
        var projection = camera.nonJitteredProjectionMatrix;
        float dx = 2f * thickness / width, dy = 2f * thickness / height;
        var directions = new List<Vector3> { new(dx, 0, 0), new(-dx, 0, 0), new(0, dy, 0), new(0, -dy, 0) };
        // Corners too when smooth, for an even width all around.
        if (smooth) foreach (var (x, y) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) }) directions.Add(new Vector3(x * dx * 0.7f, y * dy * 0.7f, 0));
        var shifts = directions.Select(s => Matrix4x4.Translate(s) * projection).ToArray();

        var drawn = 0;
        foreach (var (role, renderers) in Shown(camera))
        {
            foreach (var shifted in shifts)
            {
                command.SetViewProjectionMatrices(view, shifted);
                Silhouette(command, renderers, _solid[role]);
            }

            command.SetViewProjectionMatrices(view, projection);
            Silhouette(command, renderers, _erase);
            drawn++;
        }

        _overlay.SetColor("_Color", new Color(1f, 1f, 1f, Plugin.ContourOpacity.Value));
        Canvas.Lay(command, picture, _overlay, camera);

        if (_logged || drawn == 0) return;
        _logged = true;
        Plugin.L.LogInfo($"Contours: {drawn} of {_items.Count} objects drawn ({string.Join(", ", _items.Values.GroupBy(i => i.Role).Select(g => $"{g.Count()} {g.Key}"))})");
    }

    private static void Silhouette(CommandBuffer command, List<(Renderer Renderer, int[] Parts)> renderers, Material material)
    {
        foreach (var (renderer, parts) in renderers)
            foreach (var part in parts) command.DrawRenderer(renderer, material, part);
    }

    private void Prepare(int width, int height, int samples)
    {
        if (_erase == null)
        {
            // The game's own flat-colour shader: no light, no depth, just the colour.
            var flat = Canvas.Shader("Hidden/Hex/SolidColorDebug");
            foreach (var (role, colour) in Colours) _solid[role] = Solid(flat, colour);
            _overlay = Canvas.Material();
            _erase = Solid(flat, Color.clear);
        }

        if (_lines != null && _lines.width == width && _lines.height == height && _lines.antiAliasing == samples) return;
        _lines = Canvas.Texture(_lines, width, height, 0, RenderTextureFormat.ARGB32, samples);
        _overlay.SetTexture("_MainTex", _lines);
    }

    private static Material Solid(Shader shader, Color colour)
    {
        var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        material.SetColor("_Color", colour);
        return material;
    }

    private static Color Rgb(int rgb) => new((rgb >> 16) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

    public void Clear()
    {
        Active = null;
        _items.Clear();
        _shown.Clear();
        _shownFrame = -1;
        _logged = false;
    }
}
