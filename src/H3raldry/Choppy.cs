using System;
using System.Collections.Generic;
using System.Linq;
using Hex.Render;
using UnityEngine;

namespace H3raldry;

/// <summary>
/// Sprite-like animation: map models and their effects hold each pose and then jump to the next, a few times a second, and play a little
/// slower. Done with their own playing speed (0 while holding, then one large step), so the game's animation logic
/// keeps running normally. Moving across the map is not animation and stays smooth.
/// </summary>
internal sealed class Choppy
{
    private const string Horizontal = "_HorizontalWave", Vertical = "_VerticalWave";

    private sealed class Entry
    {
        public Component Owner;
        public Func<float> Get;
        public Action<float> Put;
        public float Normal, Set;
    }

    // One map object with everything on it that moves. Only those near the screen are stepped; the rest costs nothing.
    private sealed class Group
    {
        public Transform Root;
        public readonly List<Entry> Entries = new();
        public bool Near;
    }

    private const float LookAroundSeconds = 0.25f;
    private const int NewPerFrame = 10;

    private readonly Dictionary<int, Group> _groups = new();
    private readonly HashSet<int> _known = new();
    private readonly Queue<Transform> _waiting = new();
    private float _nextLook;
    // Flags wave in their shader, by time multiplied with a speed (z). No way to stop that time, so the speed is corrected instead.
    private readonly Dictionary<int, (Material Material, Vector4 Horizontal, Vector4 Vertical)> _flags = new();
    private float _flagTime;
    private float _held;
    private bool _stepping;

    /// <summary>How fast animations play; 1 = the game's own speed.</summary>
    public float Speed { get; set; } = 1f;

    public int Count => _known.Count + _flags.Count;

    /// <summary>Takes these objects in over the next frames; known ones are looked through again for new parts.</summary>
    public void Add(IEnumerable<Transform> roots)
    {
        if (_waiting.Count > 0) return;
        foreach (var root in roots) _waiting.Enqueue(root);
    }

    private void TakeIn(Transform root)
    {
        if (root == null) return;
        if (!_groups.TryGetValue(root.GetInstanceID(), out var group)) _groups[root.GetInstanceID()] = group = new Group { Root = root };
        foreach (var animator in root.GetComponentsInChildren<Animator>())
            if (animator != null) Add(group, animator, () => animator.speed, v => animator.speed = v);
        foreach (var effect in root.GetComponentsInChildren<ParticleSystem>())
        {
            if (effect == null || _known.Contains(effect.GetInstanceID())) continue;
            var main = effect.main;
            Add(group, effect, () => main.simulationSpeed, v => main.simulationSpeed = v);
        }
    }

    private void LookAround(Camera camera)
    {
        var view = new Viewpoint(camera);
        List<int> gone = null;
        foreach (var (id, group) in _groups)
        {
            if (group.Root == null)
            {
                (gone ??= new List<int>()).Add(id);
                continue;
            }

            // Generous: tall buildings reach far into the picture, and the map can move a good way until the next look.
            var near = view.Sees(group.Root.position, 0.4f, 0.6f, 0.4f, out _);
            if (group.Near && !near) foreach (var entry in group.Entries) Release(entry);
            group.Near = near;
        }

        if (gone != null) foreach (var id in gone) _groups.Remove(id);
    }

    private static void Release(Entry entry)
    {
        if (entry.Owner == null) return;
        entry.Put(entry.Normal);
        entry.Set = entry.Normal;
    }

    public void AddFlags()
    {
        foreach (var flag in UnityEngine.Object.FindObjectsByType<BhFlagRenderer>(FindObjectsSortMode.None))
        {
            var renderer = flag == null ? null : flag.GetComponent<Renderer>();
            var material = renderer == null ? null : renderer.sharedMaterial;
            if (material == null || _flags.ContainsKey(material.GetInstanceID()) || !material.HasProperty(Horizontal) || !material.HasProperty(Vertical)) continue;
            _flags[material.GetInstanceID()] = (material, material.GetVector(Horizontal), material.GetVector(Vertical));
        }
    }

    private void Wave()
    {
        var now = Time.timeSinceLevelLoad;
        if (now <= 0f) return;
        // First use, or a new level started counting from zero.
        if (_flagTime <= 0f || _flagTime > now) _flagTime = now;
        var factor = _flagTime / now;
        foreach (var (material, horizontal, vertical) in _flags.Values)
        {
            if (material == null) continue;
            material.SetVector(Horizontal, new Vector4(horizontal.x, horizontal.y, horizontal.z * factor, horizontal.w));
            material.SetVector(Vertical, new Vector4(vertical.x, vertical.y, vertical.z * factor, vertical.w));
        }
    }

    private void Add(Group group, Component owner, Func<float> get, Action<float> put)
    {
        if (!_known.Add(owner.GetInstanceID())) return;
        var speed = get();
        group.Entries.Add(new Entry { Owner = owner, Get = get, Put = put, Normal = speed, Set = speed });
    }

    /// <summary>Call every frame, before the game animates.</summary>
    public void Advance(Camera camera)
    {
        for (var i = 0; i < NewPerFrame && _waiting.Count > 0; i++) TakeIn(_waiting.Dequeue());
        if (camera != null && Time.unscaledTime >= _nextLook)
        {
            _nextLook = Time.unscaledTime + LookAroundSeconds;
            LookAround(camera);
        }

        if (Count == 0 || Time.deltaTime <= 0f) return;
        _held += Time.deltaTime;
        // Half a frame of tolerance, so poses that fall on every second frame do so evenly.
        if (_held + Time.deltaTime / 2f >= 1f / Plugin.AnimationFrames.Value)
        {
            _flagTime += _held * Speed;
            // The whole time since the last pose, squeezed into this one frame.
            Set(_held / Time.deltaTime * Speed);
            (_held, _stepping) = (0f, true);
        }
        else if (_stepping || _held <= Time.deltaTime)
        {
            Set(0f);
            _stepping = false;
        }

        Wave();
    }

    private static readonly List<Entry> Nothing = new();

    private void Set(float factor)
    {
        foreach (var group in _groups.Values)
        foreach (var entry in group.Near ? group.Entries : Nothing)
        {
            if (entry.Owner == null) continue;
            // A speed we did not set is the game's own new choice.
            var now = entry.Get();
            if (Math.Abs(now - entry.Set) > 0.001f) entry.Normal = now;
            entry.Set = entry.Normal * factor;
            entry.Put(entry.Set);
        }
    }

    public void Restore()
    {
        foreach (var group in _groups.Values) foreach (var entry in group.Entries) Release(entry);
        _groups.Clear();
        _known.Clear();
        _waiting.Clear();
        _nextLook = 0f;
        foreach (var (material, horizontal, vertical) in _flags.Values)
        {
            if (material == null) continue;
            material.SetVector(Horizontal, horizontal);
            material.SetVector(Vertical, vertical);
        }

        _flags.Clear();
        _flagTime = 0f;
        (_held, _stepping) = (0f, false);
    }
}
