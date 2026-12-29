using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace H3raldry;

/// <summary>
/// While the map stands still, draws only as many pictures as there are animation poses (15 a second). Only drawing is
/// skipped: input, game logic and network run at full speed. Any input or movement brings every picture back at once.
/// </summary>
internal sealed class Idle
{
    private const float Wait = 1f;

    private Point _mouse;
    private uint _input;
    private Matrix4x4 _camera;
    private float _busy;

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput { public uint Size, Time; }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LastInput info);

    /// <summary>Call every frame. Force: as if nothing had happened for a while (speed test).</summary>
    public void Step(Camera camera, bool force)
    {
        var now = Time.unscaledTime;
        var last = new LastInput { Size = 8 };
        GetLastInputInfo(ref last);
        GetCursorPos(out var mouse);
        var view = camera.worldToCameraMatrix;
        if (last.Time != _input || mouse.X != _mouse.X || mouse.Y != _mouse.Y || Differs(view, _camera)) _busy = now;
        (_input, _mouse, _camera) = (last.Time, mouse, view);

        // Contours also watch heroes and creatures; without them nobody would notice one walking by.
        var still = Contours.Active != null && now - Math.Max(_busy, Contours.LastMove) > Wait;
        var rate = Application.targetFrameRate > 0 ? Application.targetFrameRate : 60;
        Interval(force ? 2 : still ? Math.Clamp((int)Math.Round(rate / (double)Plugin.AnimationFrames.Value), 1, 8) : 1);
    }

    public void Stop() => Interval(1);

    private static void Interval(int frames)
    {
        if (OnDemandRendering.renderFrameInterval != frames) OnDemandRendering.renderFrameInterval = frames;
    }

    private static bool Differs(Matrix4x4 a, Matrix4x4 b) =>
        Math.Abs(a.m03 - b.m03) + Math.Abs(a.m13 - b.m13) + Math.Abs(a.m23 - b.m23) + Math.Abs(a.m00 - b.m00) + Math.Abs(a.m11 - b.m11) > 0.0005f;
}
