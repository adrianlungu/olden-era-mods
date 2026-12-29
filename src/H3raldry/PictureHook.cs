using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;

namespace H3raldry;

/// <summary>
/// Works on the finished map picture just before post-processing; the interface is drawn later and stays untouched.
///   Heroes 3: the whole picture on a coarse grid, each block the average of what it covers. Its sprites were rendered in 3D and scaled down, so they are fine-grained and smooth inside.
///   Songs of Conquest: only objects (see Contours) are coarse; the ground stays smooth, which sets them apart.
/// </summary>
[HarmonyPatch(typeof(PostProcessLayer), nameof(PostProcessLayer.Render))]
internal static class PictureHook
{
    private static int _camera;
    private static bool _pixelsFailed, _contoursFailed;
    private static Style? _logged;
    private static bool _finish, _blocky, _paletteFailed, _linesFailed;
    private static InnerLines _innerLines;
    private static RenderTargetIdentifier _destination;
    private static int _width, _height;
    private static RenderTexture _blocks, _sprites, _picture, _limited, _coarse, _coarseLimited, _halfway;
    private static Material _fine, _rough;
    private static Palette _palette;
    private static Material _whole, _mixed, _spriteOnly;

    /// <summary>Whether inner lines really end up in the picture, for the log.</summary>
    public static string LineCoverage() =>
        _linesFailed ? "off after an error" : Plugin.InnerLines.Value <= 0f ? "switched off (F2)" : _innerLines?.Coverage() ?? "not drawn yet";

    /// <summary>The camera to work on, or null for none.</summary>
    public static void Target(Camera camera) => _camera = camera == null ? 0 : camera.GetInstanceID();

    // ReSharper disable once UnusedMember.Local (called by Harmony)
    private static void Prefix(PostProcessRenderContext context)
    {
        _finish = false;
        if (_camera == 0) return;
        SpeedTest.Own.Start();
        try
        {
            var camera = context.camera;
            if (camera == null || camera.GetInstanceID() != _camera) return;

            var style = Plugin.Style.Value;
            var contours = _contoursFailed ? null : Contours.Active;
            // Songs of Conquest: whole steps only, so every block is the same size.
            var step = style == Style.SongsOfConquest ? Math.Max(1, (int)Math.Round(context.height / (double)Plugin.PixelRows.Value)) : 1;
            var (width, height) = (context.width / step, context.height / step);
            var kind = Plugin.Pixels.Value;
            if (style == Style.Heroes3)
            {
                // In half screen pixels, and more on very fine screens.
                var halves = (kind switch { Pixels.Off => 2, Pixels.Fine => 3, _ => 4 }) * (kind == Pixels.Off ? 1 : Math.Max(1, (int)Math.Round(context.height / 1200.0)));
                (width, height) = (context.width * 2 / halves, context.height * 2 / halves);
            }

            var pixels = !_pixelsFailed && height < context.height && style != Style.Heroes3;
            // Heroes 3 works on the finished colours, so after post-processing.
            if (style == Style.Heroes3 && !_pixelsFailed) (_finish, _blocky, _destination, _width, _height) = (true, kind is Pixels.Fine or Pixels.Full, context.destination, width, height);

            // Heroes 3: contours first, so they get the same pixels as everything else.
            if (style == Style.Heroes3 && kind == Pixels.Lines) DrawContours(context, camera, contours, width, height, 1f, smooth: false);
            else if (style == Style.Heroes3) DrawContours(context, camera, contours, context.width, context.height, 0.75f * Math.Max(2f, context.height / (float)height), smooth: true);
            if (pixels)
                try
                {
                    Pixelate(context, camera, contours, width, height);
                }
                catch (Exception e)
                {
                    _pixelsFailed = true;
                    Plugin.L.LogError($"Pixels are off: {e}");
                }

            // Songs of Conquest: on the grid of the pixelated objects.
            if (style == Style.SongsOfConquest && pixels) DrawContours(context, camera, contours, width, height, 1f, smooth: false);
            else if (style != Style.Heroes3) DrawContours(context, camera, contours, context.width, context.height, context.height / 800f, smooth: true);

            if (_logged == style) return;
            _logged = style;
            Plugin.L.LogInfo($"Style {style}: map picture {context.width}x{context.height}, drawn as {width}x{height}, contours {(contours == null ? "none" : "yes")}");
        }
        catch (Exception e)
        {
            _camera = 0;
            Plugin.L.LogError($"Pixels and contours are off: {e}");
        }
        finally
        {
            SpeedTest.Own.Stop();
        }
    }

    // ReSharper disable once UnusedMember.Local (called by Harmony)
    private static void Postfix(PostProcessRenderContext context)
    {
        if (!_finish) return;
        _finish = false;
        SpeedTest.Own.Start();
        try
        {
            Finish(context.command, context.camera, context.width, context.height);
        }
        catch (Exception e)
        {
            _pixelsFailed = true;
            Plugin.L.LogError($"Pixels are off: {e}");
        }
        finally
        {
            SpeedTest.Own.Stop();
        }
    }

    // Limited colours over the whole picture, then the same picture in blocks.
    private static void Finish(CommandBuffer command, Camera camera, int fullWidth, int fullHeight)
    {
        if (_mixed == null) _mixed = Canvas.Material();
        if (_picture == null || _picture.width != fullWidth || _picture.height != fullHeight || _coarse == null || _coarse.width != _width || _coarse.height != _height)
        {
            // A format without alpha: what the game leaves in the alpha channel is unknown, and this reads as opaque.
            const RenderTextureFormat format = RenderTextureFormat.RGB111110Float;
            _picture = Canvas.Texture(_picture, fullWidth, fullHeight, 0, format);
            _picture.filterMode = FilterMode.Bilinear;
            _limited = Canvas.Texture(_limited, fullWidth, fullHeight, 0, format);
            _coarse = Canvas.Texture(_coarse, _width, _height, 0, format);
            _coarseLimited = Canvas.Texture(_coarseLimited, _width, _height, 0, format);
            _halfway = Canvas.Texture(_halfway, _width * 2, _height * 2, 0, format);
            _halfway.filterMode = FilterMode.Bilinear;
            _fine = _rough = null;
        }

        var coarse = _coarse;
        // Sampling between pixels averages them, which smooths each block's inside.
        var limited = Plugin.LimitedColours.Value && !_paletteFailed;
        if (limited || _blocky) command.Blit(_destination, new RenderTargetIdentifier(_picture));
        // That reaches two pixels far, so larger blocks take two steps.
        var large = fullHeight > _height * 2;
        if (_blocky && large) command.Blit(new RenderTargetIdentifier(_picture), new RenderTargetIdentifier(_halfway));
        if (_blocky) command.Blit(new RenderTargetIdentifier(large ? _halfway : _picture), new RenderTargetIdentifier(_coarse));
        if (limited)
            try
            {
                _palette ??= new Palette();
                _fine ??= _palette.Material(_picture);
                _rough ??= _palette.Material(_coarse);
                _palette.Draw(command, _fine, _limited);
                if (_blocky) _palette.Draw(command, _rough, _coarseLimited);
                command.Blit(new RenderTargetIdentifier(_limited), _destination);
                coarse = _coarseLimited;
            }
            catch (Exception e)
            {
                _paletteFailed = true;
                Plugin.L.LogError($"Limited colours are off: {e}");
            }

        if (_blocky)
        {
            Canvas.Enlarge(_mixed, coarse);
            Canvas.Lay(command, _destination, _mixed, camera);
        }

        if (_linesFailed || Plugin.InnerLines.Value <= 0f || Contours.Active is not { } contours) return;
        try
        {
            (_innerLines ??= new InnerLines()).Draw(command, _destination, camera, contours, _width, _height);
        }
        catch (Exception e)
        {
            _linesFailed = true;
            Plugin.L.LogError($"Inner lines are off: {e}");
        }
    }

    private static void DrawContours(PostProcessRenderContext context, Camera camera, Contours contours, int width, int height, float thickness, bool smooth)
    {
        if (_contoursFailed || contours == null || !Plugin.Contours.Value) return;
        try
        {
            contours.Draw(context.command, context.source, camera, width, height, thickness, smooth);
        }
        catch (Exception e)
        {
            _contoursFailed = true;
            Plugin.L.LogError($"Contours are off: {e}");
        }
    }

    private static void Pixelate(PostProcessRenderContext context, Camera camera, Contours contours, int width, int height)
    {
        if (_whole == null)
        {
            _whole = Canvas.Material();
            _spriteOnly = Canvas.Material();
            // Only where Contours marked an object in the stencil buffer.
            _spriteOnly.SetFloat("_Stencil", 1f);
            _spriteOnly.SetFloat("_StencilComp", (float)CompareFunction.Equal);
        }

        if (_blocks == null || _blocks.width != width || _blocks.height != height)
        {
            // A format without alpha: what the game leaves in the alpha channel is unknown, and this reads as opaque.
            _blocks = Canvas.Texture(_blocks, width, height, 0, RenderTextureFormat.RGB111110Float);
            _sprites = Canvas.Texture(_sprites, width, height, 24, RenderTextureFormat.ARGBHalf);
            _whole.SetTexture("_MainTex", _sprites);
            _spriteOnly.SetTexture("_MainTex", _blocks);
        }

        var command = context.command;
        // Sampling between pixels averages them, which smooths each block's inside.
        command.Blit(context.source, new RenderTargetIdentifier(_blocks));

        if (contours == null) return;
        command.SetRenderTarget(new RenderTargetIdentifier(_sprites));
        command.ClearRenderTarget(true, true, Color.clear);
        contours.Mark(command, camera);
        Canvas.Lay(command, new RenderTargetIdentifier(_sprites), _spriteOnly, camera);
        Canvas.Lay(command, context.source, _whole, camera);
    }
}
