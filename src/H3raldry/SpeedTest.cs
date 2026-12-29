using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;

namespace H3raldry;

/// <summary>
/// Measures what the look costs: the same view with parts switched off in turn, without frame limit, so the time per
/// frame shows the work and not the limit. The original comes first and last: if those two differ, something else on
/// the computer was busy and the numbers mean little.
/// </summary>
internal sealed class SpeedTest
{
    private const float Settle = 4f, Measure = 5f;

    private sealed record Part(string Name, bool Look, bool Lines, bool Choppy, bool Idle);

    private static readonly Part[] Parts =
    {
        new("original game", false, false, false, false),
        new("whole look", true, true, true, false),
        new("without contours and inner lines", true, false, true, false),
        new("without choppy animations", true, true, false, false),
        new("whole look, half the pictures (idle)", true, true, true, true),
        new("original game again", false, false, false, false),
    };

    /// <summary>Time spent in this mod's own code, on the main thread.</summary>
    public static readonly Stopwatch Own = new();

    private readonly List<string> _results = new();
    private int _at = -1, _frames, _limit;
    private float _start, _inner;
    private double _ownBefore;
    private bool _measuring, _lines, _choppy;

    public bool Running => _at >= 0;
    public bool ForceIdle => Running && Parts[_at].Idle;
    public string Progress => $"Speed test {_at + 1} of {Parts.Length}, please do not touch anything";

    public void Begin(Action<bool> show)
    {
        _results.Clear();
        (_limit, _lines, _choppy) = (Application.targetFrameRate, Plugin.Contours.Value, Plugin.ChoppyAnimations.Value);
        _inner = Plugin.InnerLines.Value;
        // Switched for the test only, so nothing of it may be saved.
        Plugin.Contours.ConfigFile.SaveOnConfigSet = false;
        _at = 0;
        Next(show);
    }

    private void Next(Action<bool> show)
    {
        var part = Parts[_at];
        Plugin.Contours.Value = part.Lines;
        Plugin.InnerLines.Value = part.Lines ? _inner : 0f;
        Plugin.ChoppyAnimations.Value = part.Choppy;
        (_measuring, _start) = (false, Time.unscaledTime);
        show(part.Look);
    }

    /// <summary>Call every frame while running; false when done.</summary>
    public bool Step(Action<bool> show)
    {
        Application.targetFrameRate = -1;
        var now = Time.unscaledTime;
        if (!_measuring)
        {
            if (now - _start < Settle) return true;
            (_measuring, _start, _frames, _ownBefore) = (true, now, 0, Own.Elapsed.TotalMilliseconds);
            return true;
        }

        _frames++;
        if (now - _start < Measure) return true;
        _results.Add($"{Parts[_at].Name,-40} {1000f * (now - _start) / _frames,6:0.00} ms per frame, of which this mod {(Own.Elapsed.TotalMilliseconds - _ownBefore) / _frames:0.00} ms");
        if (++_at < Parts.Length)
        {
            Next(show);
            return true;
        }

        Plugin.L.LogInfo("Speed test:\n  " + string.Join("\n  ", _results));
        End();
        return false;
    }

    public void End()
    {
        if (!Running) return;
        _at = -1;
        Application.targetFrameRate = _limit;
        (Plugin.Contours.Value, Plugin.ChoppyAnimations.Value) = (_lines, _choppy);
        Plugin.InnerLines.Value = _inner;
        Plugin.Contours.ConfigFile.SaveOnConfigSet = true;
    }
}
