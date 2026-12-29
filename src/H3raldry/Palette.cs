using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace H3raldry;

/// <summary>
/// Limited colours: a few shades of brightness instead of a smooth range, so surfaces look painted and soft edges (fog of
/// war, shadows) turn into steps. Works on the finished picture through a colour table and the game's own post-processing
/// shader, so the game's colour settings, brightness and contrast stay as they are.
/// </summary>
internal sealed class Palette
{
    private const int Size = 64;

    private Texture2D _table;
    private int _shades;

    public Material Material(Texture picture)
    {
        var material = Canvas.PostProcessing(picture);
        material.EnableKeyword("COLOR_GRADING_LDR_2D");
        return material;
    }

    public void Draw(CommandBuffer command, Material material, RenderTexture target)
    {
        if (_table == null || _shades != Plugin.Shades.Value) Build();
        material.SetTexture("_Lut2D", _table);
        material.SetVector("_Lut2D_Params", new Vector4(1f / _table.width, 1f / _table.height, _table.height - 1f, 0f));
        Canvas.Convert(command, material, target);
    }

    private void Build()
    {
        _shades = Plugin.Shades.Value;
        if (_table != null) UnityEngine.Object.Destroy(_table);
        var colours = new Color32[Size * Size * Size];
        for (var b = 0; b < Size; b++)
        for (var g = 0; g < Size; g++)
        for (var r = 0; r < Size; r++)
            colours[g * Size * Size + b * Size + r] = Limit(r / (Size - 1f), g / (Size - 1f), b / (Size - 1f), _shades);
        _table = new Texture2D(Size * Size, Size, TextureFormat.RGBA32, false, true)
            // Exact entries only: slices of dark colours lie next to bright red ones, and any smoothing mixes them. The game
            // forces anisotropic smoothing on every texture whose level is not 0.
            { filterMode = FilterMode.Point, anisoLevel = 0, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        _table.SetPixels32(colours);
        _table.Apply(false, false);
    }

    // Brightness in steps with a short ramp between them; the tint mostly in steps too. Average brightness stays the same.
    private static Color32 Limit(float r, float g, float b, int shades)
    {
        var light = 0.3f * r + 0.59f * g + 0.11f * b;
        var at = light * shades;
        var step = MathF.Floor(at);
        var stepped = (step + Math.Clamp((at - step - 0.5f) * 2.5f + 0.5f, 0f, 1f)) / shades;
        return new Color32(Channel(r), Channel(g), Channel(b), 255);

        byte Channel(float value)
        {
            var tint = value - light;
            return (byte)(Math.Clamp(stepped + MathF.Round(tint * shades) / shades * 0.7f + tint * 0.3f, 0f, 1f) * 255f + 0.5f);
        }
    }
}
