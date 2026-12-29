using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace H3raldry;

/// <summary>
/// Dark lines inside objects: roof edges, folds, armour. The game draws such lines too, but one screen pixel wide, and
/// averaging into larger pixels fades them to grey. This runs the game's own line shader again on the pixel grid, so every
/// line is a whole dark pixel. Only on the objects that get a contour: the fog of war is already drawn at this point, and
/// lines anywhere else would show what lies under it.
/// </summary>
internal sealed class InnerLines
{
    private readonly Material _lines = new(Canvas.Shader("Hidden/Hex/ContourLines")) { hideFlags = HideFlags.HideAndDontSave };
    private readonly Material _onObjects = Canvas.Material(), _final = Canvas.Material();
    private RenderTexture _drawn, _all, _kept;
    private Material _toAlpha;

    public InnerLines()
    {
        // Only where Contours marked an object in the stencil buffer.
        _onObjects.SetFloat("_Stencil", 1f);
        _onObjects.SetFloat("_StencilComp", (float)CompareFunction.Equal);
    }

    public void Draw(CommandBuffer command, RenderTargetIdentifier picture, Camera camera, Contours contours, int width, int height)
    {
        if (_all == null || _all.width != width || _all.height != height)
        {
            _drawn = Canvas.Texture(_drawn, width, height, 0, RenderTextureFormat.ARGB32);
            _all = Canvas.Texture(_all, width, height, 0, RenderTextureFormat.ARGB32);
            _kept = Canvas.Texture(_kept, width, height, 24, RenderTextureFormat.ARGB32);
            _toAlpha = Canvas.PostProcessing(_drawn);
            // Brightness becomes opacity.
            _toAlpha.SetFloat("_LumaInAlpha", 1f);
            _onObjects.SetTexture("_MainTex", _all);
            Canvas.Enlarge(_final, _kept);
        }

        // The line shader writes colour but never opacity, so on an empty picture its lines are invisible. Drawn white on
        // black instead; the brightness then becomes the opacity.
        command.SetRenderTarget(new RenderTargetIdentifier(_drawn));
        command.ClearRenderTarget(false, true, Color.black);
        // The game sets these again before its own lines in every picture. Lower thresholds than its 0.15 and 0.1: more edges count.
        command.SetGlobalVector("_LineColor", new Vector4(1f, 1f, 1f, 2f));
        command.SetGlobalFloat("_ThresholdDepth", 0.1f);
        command.SetGlobalFloat("_StrengthDepth", 20f);
        command.SetGlobalFloat("_ThresholdNormal", 0.07f);
        command.SetGlobalFloat("_StrengthNormal", 20f);
        command.DrawProcedural(Matrix4x4.identity, _lines, 0, MeshTopology.Triangles, 3, 1);
        Canvas.Convert(command, _toAlpha, _all);

        command.SetRenderTarget(new RenderTargetIdentifier(_kept));
        command.ClearRenderTarget(true, true, Color.clear);
        contours.Mark(command, camera);
        Canvas.Lay(command, new RenderTargetIdentifier(_kept), _onObjects, camera);

        _final.SetColor("_Color", new Color(0.02f, 0.01f, 0.02f, Plugin.InnerLines.Value));
        Canvas.Lay(command, picture, _final, camera);
    }

    /// <summary>Share of the picture covered by lines, to tell "drawn but faint" from "not drawn" in the log.</summary>
    public string Coverage()
    {
        var before = RenderTexture.active;
        var copy = new Texture2D(_kept.width, _kept.height, TextureFormat.RGBA32, false, true);
        try
        {
            string Share(RenderTexture of)
            {
                RenderTexture.active = of;
                copy.ReadPixels(new Rect(0f, 0f, of.width, of.height), 0, 0);
                int covered = 0, all = 0;
                foreach (var pixel in copy.GetPixels32())
                {
                    all++;
                    if (pixel.a > 100) covered++;
                }

                return $"{100f * covered / all:0.0}%";
            }

            return $"{Share(_all)} of the picture, {Share(_kept)} on objects";
        }
        finally
        {
            RenderTexture.active = before;
            Object.Destroy(copy);
        }
    }
}
