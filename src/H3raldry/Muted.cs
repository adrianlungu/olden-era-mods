using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Object = UnityEngine.Object;

namespace H3raldry;

/// <summary>
/// Simplified copies of the game's textures. Scenery: less colour, a little darker, half the resolution. Useful
/// objects: small and painted, with flat areas of colour and clean borders between them instead of fine noise.
/// Made once per texture and kept for the session.
/// </summary>
internal static class Muted
{
    private const int PaintedSize = 256;

    private static readonly Dictionary<int, Texture> Copies = new();

    /// <summary>The calm copy of a scenery texture, or null if it cannot be copied (it then keeps the game's look).</summary>
    public static Texture Scenery(Texture original) => Copy(original, () =>
    {
        if (original.TryCast<Texture2DArray>() is not { } array) return null;
        int width = Math.Max(1, array.width / 2), height = Math.Max(1, array.height / 2);
        var result = new Texture2DArray(width, height, array.depth, TextureFormat.RGBA32, true)
            { wrapMode = array.wrapMode, filterMode = array.filterMode, hideFlags = HideFlags.HideAndDontSave };
        var layer = new Texture2D(array.width, array.height, array.format, false);
        try
        {
            for (var i = 0; i < array.depth; i++)
            {
                Graphics.CopyTexture(array, i, 0, layer, 0, 0);
                // Through a flat texture: writing into the array directly always fails in the interop layer.
                var faded = new Texture2D(width, height, TextureFormat.RGBA32, true);
                try
                {
                    faded.SetPixels32(Read(layer, width, height, Fade));
                    faded.Apply(true, false);
                    Graphics.CopyTexture(faded, 0, result, i);
                }
                finally
                {
                    Object.Destroy(faded);
                }
            }
        }
        finally
        {
            Object.Destroy(layer);
        }

        return result;
    });

    public static bool IsPainted(Texture original) => Copies.ContainsKey(original.GetInstanceID());

    /// <summary>The painted copy of a useful object's texture, or null if it cannot be copied.</summary>
    public static Texture Painted(Texture original) => Copy(original, () =>
    {
        if (original.TryCast<Texture2D>() is not { } flat) return null;
        var shrink = Math.Max(1, Math.Max(flat.width, flat.height) / PaintedSize);
        int width = Math.Max(1, flat.width / shrink), height = Math.Max(1, flat.height / shrink);
        var result = new Texture2D(width, height, TextureFormat.RGBA32, true)
            { wrapMode = flat.wrapMode, filterMode = flat.filterMode, hideFlags = HideFlags.HideAndDontSave };
        result.SetPixels32(Read(flat, width, height, pixels => Painter.Paint(pixels, width, height)));
        result.Apply(true, true);
        return result;
    });

    private static Texture Copy(Texture original, Func<Texture> make)
    {
        var id = original.GetInstanceID();
        if (Copies.TryGetValue(id, out var known)) return known;
        try
        {
            return Copies[id] = make();
        }
        catch (Exception e)
        {
            Plugin.L.LogWarning($"Texture {original.name} stays as it is: {e}");
            return Copies[id] = null;
        }
    }

    // The game's textures only exist in graphics memory, so they are drawn at the wanted size and read back.
    public static unsafe Il2CppStructArray<Color32> Read(Texture source, int width, int height, Action<byte[]> change)
    {
        var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        var readable = new Texture2D(width, height, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            readable.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            var pixels = readable.GetPixels32();
            // Elements start after the array header; copying through a pointer is far quicker than the indexer.
            var data = new Span<byte>((void*)(pixels.Pointer + 4 * IntPtr.Size), pixels.Length * 4);
            var bytes = data.ToArray();
            change(bytes);
            bytes.CopyTo(data);
            return pixels;
        }
        finally
        {
            // Not "whatever was active before": that can be a temporary the game has already dropped.
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(readable);
        }
    }

    private static void Fade(byte[] rgba)
    {
        float keep = 1f - Plugin.SceneryFade.Value, brightness = Plugin.SceneryBrightness.Value;
        for (var i = 0; i < rgba.Length; i += 4)
        {
            var grey = rgba[i] * 0.3f + rgba[i + 1] * 0.59f + rgba[i + 2] * 0.11f;
            for (var c = i; c < i + 3; c++) rgba[c] = (byte)Math.Clamp((grey + (rgba[c] - grey) * keep) * brightness, 0f, 255f);
        }
    }
}
