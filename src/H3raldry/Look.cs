using Hex.Render;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using LightingSettings = Hex.Render.LightingSettings;
using Object = UnityEngine.Object;

namespace H3raldry;

/// <summary>
/// Light and picture settings, as one extra post-processing volume that outranks the game's own (weather, time of
/// day). Removing the volume brings the game's settings back by itself.
/// </summary>
internal sealed class Look
{
    private const float Priority = 10000f;

    private PostProcessVolume _volume;

    private BhCameraContext _context;
    private bool _reflections, _cascades;
    private BhCameraContext _smoothed, _glowing;
    private bool _glow, _described;
    private SoContourLinesPreset _lines;
    private float _depthLines, _normalLines;
    private CameraAntiAliasingMode _antiAliasing;

    public void Apply(PostProcessLayer layer, BhCameraContext context, bool battle)
    {
        if (_volume != null) return;

        if (Plugin.LightRendering.Value && Plugin.Style.Value != Style.Regular && context != null)
        {
            _context = context;
            (_reflections, _cascades) = (context.screenSpacePlanarReflections, context.cascadedShadows);
            context.screenSpacePlanarReflections = false;
            context.cascadedShadows = false;
        }

        // The game draws dark lines along edges; stronger ones give shapes a drawn look (see MapScene.Ink).
        if (Plugin.Style.Value == Style.Heroes3 && context != null && context.contourLinesPreset is { } lines && lines != null)
        {
            _lines = lines;
            (_depthLines, _normalLines) = (lines.strengthDepth, lines.strengthNormal);
            lines.strengthDepth *= Plugin.InkLines.Value;
            lines.strengthNormal *= Plugin.InkLines.Value;
            if (!_described)
                Plugin.L.LogInfo($"Ink lines: depth {_depthLines} from {lines.thresholdDepth}, normal {_normalLines} from {lines.thresholdNormal}, " +
                                 $"fade {lines.zoomFade}/{lines.zoomThresholdMult}, colour {lines.contourLinesColor}, now x{Plugin.InkLines.Value}");
            _described = true;
        }

        // The game's soft glow around usable things; ours is a line (see Contours).
        // In battle that glow shows who can act or be attacked, so it stays.
        if (Plugin.Contours.Value && context != null && !battle)
        {
            _glowing = context;
            _glow = context.selectionOutlines;
            context.selectionOutlines = false;
        }

        // Smoothing works against hard pixel edges, and its per-frame jitter would make them shimmer.
        if (Plugin.Style.Value == Style.SongsOfConquest && context != null)
        {
            _smoothed = context;
            _antiAliasing = context.antiAliasing;
            context.antiAliasing = System.Enum.Parse<CameraAntiAliasingMode>("None");
        }

        var settings = new System.Collections.Generic.List<PostProcessEffectSettings>();
        var light = ScriptableObject.CreateInstance<LightingSettings>();
        On(light);
        if (Plugin.LightRendering.Value && Plugin.Style.Value != Style.Regular) Set(light.ssaoEnabled, false);
        if (Plugin.Style.Value == Style.Hoyo) Set(light.shadowsStrength, Plugin.ShadowStrength.Value);
        if (Plugin.SteadyDaylight.Value && Plugin.Style.Value != Style.Regular && !battle)
        {
            // One neutral sun instead of the changing time of day: higher, so shadows are short, and without the blue shade.
            // About as bright on flat ground as the game's own day.
            Set(light.mainLightColor, new Color(1f, 0.95f, 0.86f));
            Set(light.mainLightIntensity, 1.15f);
            Set(light.lightZenithAngle, Plugin.SunHeight.Value);
            Set(light.lightAzimuthAngle, 31f);
            Set(light.ambientColor, new Color(0.58f, 0.6f, 0.68f));
            Set(light.shadowsStrength, 0.6f);
            Set(light.cloudShadowsOpacity, 0f);
        }

        settings.Add(light);
        // Blur and haze of the lens work against clear shapes; they do not touch colours.
        if (Plugin.Style.Value != Style.Regular)
        {
            settings.Add(Off(ScriptableObject.CreateInstance<DepthOfField>()));
            settings.Add(Off(ScriptableObject.CreateInstance<Grain>()));
        }

        _volume = PostProcessManager.instance.QuickVolume(FirstLayer(layer.volumeLayer.value), Priority, new Il2CppReferenceArray<PostProcessEffectSettings>(settings.ToArray()));
        _volume.weight = 1f;
        Plugin.L.LogInfo($"Look volume added on layer {_volume.gameObject.layer} ({layer.gameObject.name})");
    }

    public void Restore()
    {
        if (_volume != null) Object.Destroy(_volume.gameObject);
        _volume = null;
        if (_context != null) (_context.screenSpacePlanarReflections, _context.cascadedShadows) = (_reflections, _cascades);
        _context = null;
        if (_smoothed != null) _smoothed.antiAliasing = _antiAliasing;
        _smoothed = null;
        if (_glowing != null) _glowing.selectionOutlines = _glow;
        _glowing = null;
        if (_lines != null) (_lines.strengthDepth, _lines.strengthNormal) = (_depthLines, _normalLines);
        _lines = null;
    }

    private static int FirstLayer(int mask)
    {
        for (var i = 0; i < 32; i++) if ((mask & (1 << i)) != 0) return i;
        return 0;
    }

    private static void On(PostProcessEffectSettings effect)
    {
        effect.active = true;
        effect.enabled.overrideState = true;
        effect.enabled.value = true;
    }

    private static PostProcessEffectSettings Off(PostProcessEffectSettings effect)
    {
        effect.active = true;
        effect.enabled.overrideState = true;
        effect.enabled.value = false;
        return effect;
    }

    private static void Set(FloatParameter parameter, float value)
    {
        parameter.overrideState = true;
        parameter.value = value;
    }

    private static void Set(ColorParameter parameter, Color value)
    {
        parameter.overrideState = true;
        parameter.value = value;
    }

    private static void Set(BoolParameter parameter, bool value)
    {
        parameter.overrideState = true;
        parameter.value = value;
    }
}
