using System;
using System.Linq;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;
using Object = UnityEngine.Object;

namespace H3raldry;

/// <summary>Lays one picture over another, using the interface's standard shader (transparency, tint and stencil).</summary>
internal static class Canvas
{
    private static Mesh _quad;

    public static Material Material() => new(Shader("UI/Default")) { hideFlags = HideFlags.HideAndDontSave };

    public static RenderTexture Texture(RenderTexture old, int width, int height, int depth, RenderTextureFormat format, int samples = 1)
    {
        if (old != null) Object.Destroy(old);
        return new RenderTexture(width, height, depth, format) { filterMode = FilterMode.Point, antiAliasing = samples, hideFlags = HideFlags.HideAndDontSave };
    }

    /// <summary>
    /// Shows a coarse picture with hard edges. Blocks of 1.5 pixels become one and two pixels wide in turn; the small shift
    /// keeps screen pixels off the exact border between two blocks, where the choice would be random.
    /// </summary>
    public static void Enlarge(Material material, Texture coarse)
    {
        material.SetTexture("_MainTex", coarse);
        material.SetTextureOffset("_MainTex", new Vector2(0.1f / coarse.width, 0.1f / coarse.height));
    }

    public static void Lay(CommandBuffer command, RenderTargetIdentifier target, Material picture, Camera camera)
    {
        command.SetRenderTarget(target);
        command.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(-0.5f, 0.5f, -0.5f, 0.5f, -1f, 1f));
        command.DrawMesh(Quad(), Matrix4x4.identity, picture);
        command.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
    }

    /// <summary>The game's post-processing shader with every effect off, for use with <see cref="Convert"/>.</summary>
    public static Material PostProcessing(Texture picture)
    {
        var material = new Material(Shader("Hidden/PostProcessing/Uber")) { hideFlags = HideFlags.HideAndDontSave };
        material.SetTexture("_MainTex", picture);
        material.SetTexture("_AutoExposureTex", Texture2D.whiteTexture);
        material.SetFloat("_RenderViewportScaleFactor", 1f);
        material.SetFloat("_LumaInAlpha", 0f);
        material.SetVector("_UVTransform", SystemInfo.graphicsUVStartsAtTop ? new Vector4(1f, -1f, 0f, 1f) : new Vector4(1f, 1f, 0f, 0f));
        return material;
    }

    public static void Convert(CommandBuffer command, Material material, RenderTexture target)
    {
        command.SetRenderTarget(new RenderTargetIdentifier(target));
        command.DrawMesh(RuntimeUtilities.fullscreenTriangle, Matrix4x4.identity, material, 0, 0);
    }

    public static Shader Shader(string name) =>
        UnityEngine.Shader.Find(name) ?? Resources.FindObjectsOfTypeAll<Shader>().FirstOrDefault(s => s != null && s.name == name)
        ?? throw new InvalidOperationException($"shader {name} not found");

    private static Mesh Quad()
    {
        if (_quad != null) return _quad;
        _quad = new Mesh { name = "H3raldry quad", hideFlags = HideFlags.HideAndDontSave };
        _quad.vertices = new Il2CppStructArray<Vector3>(new Vector3[] { new(-0.5f, -0.5f, 0f), new(0.5f, -0.5f, 0f), new(-0.5f, 0.5f, 0f), new(0.5f, 0.5f, 0f) });
        _quad.uv = new Il2CppStructArray<Vector2>(new Vector2[] { new(0f, 0f), new(1f, 0f), new(0f, 1f), new(1f, 1f) });
        _quad.colors32 = new Il2CppStructArray<Color32>(Enumerable.Repeat(new Color32(255, 255, 255, 255), 4).ToArray());
        _quad.triangles = new Il2CppStructArray<int>(new[] { 0, 2, 1, 2, 3, 1 });
        _quad.RecalculateBounds();
        return _quad;
    }
}
