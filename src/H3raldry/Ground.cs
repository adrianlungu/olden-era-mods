using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace H3raldry;

/// <summary>
/// Calmer ground: every terrain keeps its own average colour, a little clearer, with less detail in it. When a map loads,
/// the game copies all ground textures into one stack; this repaints the stack, one texture per frame, and keeps a copy
/// of the original to put back.
/// </summary>
internal sealed class Ground
{
    private const string CopyName = "H3raldry original ground";

    private RenderTexture _stack, _original;
    private readonly List<(int Slice, Texture2D Texture)> _painted = new();
    private int _next, _tries;
    private bool _applied, _described;

    public void Apply()
    {
        if (_applied || !Plugin.CalmGround.Value || Plugin.Style.Value == Style.Regular) return;
        // Two stacks look alike: the textures, four per terrain, and the masks that blend them, one per terrain.
        var found = Resources.FindObjectsOfTypeAll<RenderTexture>().Where(t => t != null && t.name != CopyName && t.dimension == TextureDimension.Tex2DArray
            && t.useMipMap && t.volumeDepth >= 16 && t.width == t.height && t.width >= 256 && t.IsCreated())
            .OrderByDescending(t => t.volumeDepth).ToList();
        if (found.Count == 0 || found.Count > 1 && found[1].volumeDepth == found[0].volumeDepth)
        {
            // Normal while a map is still loading, so only worth a warning after a few tries.
            if (++_tries == 25)
                Plugin.L.LogWarning($"Ground stays as it is: {found.Count} possible texture stacks. All stacks: " + string.Join("; ",
                    Resources.FindObjectsOfTypeAll<RenderTexture>().Where(t => t != null && t.dimension == TextureDimension.Tex2DArray)
                        .Select(t => $"{t.name} {t.width}x{t.height}x{t.volumeDepth} {t.graphicsFormat} sRGB {t.sRGB} mips {t.useMipMap} created {t.IsCreated()}")));
            return;
        }

        if (_stack == null || _stack.GetInstanceID() != found[0].GetInstanceID())
        {
            Forget();
            _stack = found[0];
        }

        if (_original == null)
        {
            _original = new RenderTexture(_stack.descriptor) { name = CopyName, hideFlags = HideFlags.HideAndDontSave };
            _original.Create();
        }

        Graphics.CopyTexture(_stack, _original);
        _applied = true;
        if (_next >= _stack.volumeDepth) Show();
    }

    /// <summary>Call every frame: paints one texture, and shows them all once the last one is done.</summary>
    public void Step()
    {
        if (!_applied || _stack == null || _next >= _stack.volumeDepth) return;
        var layer = new RenderTexture(_stack.width, _stack.height, 0, _stack.graphicsFormat);
        try
        {
            Graphics.CopyTexture(_original, _next, 0, layer, 0, 0);
            var empty = false;
            var pixels = Muted.Read(layer, layer.width, layer.height, bytes =>
            {
                empty = IsEmpty(bytes);
                if (empty) return;
                Painter.Paint(bytes, layer.width, layer.height);
                Calm(bytes);
            });
            if (!empty)
            {
                var texture = new Texture2D(layer.width, layer.height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _painted.Add((_next, texture));
            }
        }
        finally
        {
            Object.Destroy(layer);
        }

        if (++_next >= _stack.volumeDepth) Show();
    }

    private void Show()
    {
        foreach (var (slice, texture) in _painted) Graphics.Blit(texture, _stack, 0, slice);
        _stack.GenerateMips();
        if (!_described) Plugin.L.LogInfo($"Ground: {_painted.Count} of {_stack.volumeDepth} textures repainted at {_stack.width}x{_stack.height}");
        _described = true;
    }

    public void Restore()
    {
        if (_applied && _stack != null && _original != null) Graphics.CopyTexture(_original, _stack);
        _applied = false;
    }

    private void Forget()
    {
        foreach (var (_, texture) in _painted) if (texture != null) Object.Destroy(texture);
        _painted.Clear();
        if (_original != null) Object.Destroy(_original);
        _original = null;
        _next = 0;
    }

    private static bool IsEmpty(byte[] rgba)
    {
        for (var i = 4; i < rgba.Length; i++) if (rgba[i] != rgba[i & 3]) return false;
        return true;
    }

    // Towards the average colour, which itself gets slightly clearer. Alpha is left alone: the game uses it for height.
    private static void Calm(byte[] rgba)
    {
        var average = new float[3];
        for (var i = 0; i < rgba.Length; i++) if ((i & 3) < 3) average[i & 3] += rgba[i];
        for (var c = 0; c < 3; c++) average[c] /= rgba.Length / 4f;
        var grey = average[0] * 0.3f + average[1] * 0.59f + average[2] * 0.11f;
        for (var c = 0; c < 3; c++) average[c] = grey + (average[c] - grey) * 1.15f;
        var keep = 1f - Plugin.GroundSimplicity.Value;
        for (var i = 0; i < rgba.Length; i++)
            if ((i & 3) < 3) rgba[i] = (byte)Math.Clamp(average[i & 3] + (rgba[i] - average[i & 3]) * keep, 0f, 255f);
    }
}
