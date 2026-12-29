using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using Hex;
using Hex.Render;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using UnityEngine.Bindings;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.PostProcessing;
using Object = UnityEngine.Object;

namespace H3raldry;

/// <summary>Applies the look while the adventure map is on screen, and handles the hotkeys.</summary>
public class LookController : MonoBehaviour
{
    private const float CheckSeconds = 1f;
    private const float RescanSeconds = 10f;

    private enum Report { None, Running }

    private readonly Contours _contours = new();
    private readonly Choppy _choppy = new();
    private readonly MapScene _scene;
    private readonly Look _look = new();
    private readonly Ground _ground = new();
    private readonly Idle _idle = new();
    private readonly SpeedTest _speed = new();

    private BhWorldCamera _world;
    private BhCameraContext _battle;

    private bool InView => _world != null || _battle != null;
    private Camera View => _battle != null ? _battle.GetComponent<Camera>() : _world == null ? null : _world.targetCamera_;

    private bool _on, _ready, _applied;
    private Report _report;
    private string _reportFile;
    private bool _captured, _wasOn;
    private int _shot;
    private Style _wasStyle;
    private Style[] _tour;
    private float _nextCheck, _nextScan, _settled, _measured, _reportStep;
    private int _frames;

    public LookController(IntPtr ptr) : base(ptr) => _scene = new MapScene(_contours);

    // The only list of hotkeys: the keys, the help panel and src/H3raldry/README.md follow it.
    private sealed record Hotkey(Key Key, bool Shift, string Name, Func<string> State, Action Press)
    {
        public string Keys => (Shift ? "Shift+" : "") + Key;
    }

    private Hotkey[] _hotkeys;

    [HideFromIl2Cpp]
    private Hotkey[] Hotkeys => _hotkeys ??= new[]
    {
        new Hotkey(Key.F1, false, "Show or hide this list", () => "", () => _help = !_help),
        new Hotkey(Key.F9, false, "Whole look", () => OnOff(_on), () => Change(() => _on = !_on, () => _on ? StyleName() : "Original game look")),
        new Hotkey(Key.F7, false, "Next style", () => StyleName()["Style: ".Length..],
            () => Change(() => Plugin.Style.Value = (Style)(((int)Plugin.Style.Value + 1) % 4), StyleName)),
        new Hotkey(Key.F6, false, "Pixels (Heroes 3)", PixelName, NextPixels),
        new Hotkey(Key.F2, false, "Inner lines (Heroes 3)", () => $"{Plugin.InnerLines.Value * 100f:0}%", StrongerLines),
        Switch(Key.F6, true, "Limited colours (Heroes 3)", Plugin.LimitedColours),
        Switch(Key.F10, false, "Contours", Plugin.Contours),
        Switch(Key.F10, true, "Calm ground", Plugin.CalmGround),
        Switch(Key.F9, true, "Steady daylight", Plugin.SteadyDaylight),
        Switch(Key.F7, true, "Choppy animations", Plugin.ChoppyAnimations),
        new Hotkey(Key.F8, false, "Save a screenshot of every style (30 s)", () => "", () => Try("Screenshots and survey", () => StartReport(Enum.GetValues<Style>()))),
        new Hotkey(Key.F8, true, "Speed test, results in the log (1 min)", () => "", () => Try("Speed test", StartSpeedTest)),
    };

    [HideFromIl2Cpp]
    private Hotkey Switch(Key key, bool shift, string name, ConfigEntry<bool> setting) =>
        new(key, shift, name, () => OnOff(setting.Value), () => Change(() => setting.Value = !setting.Value, () => $"{name} {OnOff(setting.Value)}"));

    private static string OnOff(bool on) => on ? "on" : "off";

    private static string PixelName() => Plugin.Pixels.Value switch { Pixels.Lines => "lines only", Pixels.Fine => "1.5 x 1.5", Pixels.Full => "2 x 2", _ => "off" };

    private void NextPixels()
    {
        // Read again for every picture, so nothing has to be rebuilt.
        Plugin.Pixels.Value = (Pixels)(((int)Plugin.Pixels.Value + 1) % 4);
        Say($"Pixels: {PixelName()}");
    }

    private void StrongerLines()
    {
        Plugin.InnerLines.Value = Plugin.InnerLines.Value switch { < 0.25f => 0.25f, < 0.5f => 0.5f, < 0.75f => 0.75f, < 1f => 1f, _ => 0f };
        Say($"Inner lines {Plugin.InnerLines.Value * 100f:0}%");
    }

    private void Update()
    {
        SpeedTest.Own.Start();
        Try("H3raldry", Tick);
        SpeedTest.Own.Stop();
    }

    private readonly HashSet<string> _broken = new();

    // Each part on its own: one that fails is reported once and stays off, the others and the hotkeys keep working.
    [HideFromIl2Cpp]
    private bool Try(string part, Action action)
    {
        if (_broken.Contains(part)) return false;
        try
        {
            action();
            return true;
        }
        catch (Exception e)
        {
            _broken.Add(part);
            Plugin.L.LogError($"{part} is off until the game restarts: {e}");
            return false;
        }
    }

    private void Tick()
    {
        if (!_ready)
        {
            _ready = true;
            _on = Plugin.StartOn.Value;
            Try("Object list", Catalog.Load);
            Plugin.L.LogInfo($"{Catalog.Count} map object prefabs known");
        }

        var keyboard = Keyboard.current;
        if (keyboard != null && InView && _report == Report.None && !_speed.Running)
        {
            var shift = keyboard.shiftKey.isPressed;
            foreach (var hotkey in Hotkeys)
                if (hotkey.Shift == shift && keyboard[hotkey.Key].wasPressedThisFrame) hotkey.Press();
        }

        if (InView)
        {
            _measured += Time.unscaledDeltaTime;
            _frames++;
        }

        if (_applied)
        {
            Try("Painted textures", _scene.PaintNext);
            Try("Map objects", _scene.ScanNext);
            Try("Choppy animations", () => _choppy.Advance(View));
            Try("Calm ground", _ground.Step);
        }

        var now = Time.unscaledTime;
        if (_speed.Running && !(InView && Try("Speed test", StepSpeedTest))) EndSpeedTest();
        var idle = _applied && _world != null && _battle == null && _report == Report.None && Plugin.IdleSaver.Value && Plugin.Style.Value != Style.Regular;
        if (!idle || _speed.Running && !_speed.ForceIdle || !Try("Idle saver", () => _idle.Step(View, _speed.ForceIdle))) Try("Idle saver off", _idle.Stop);
        if (_report != Report.None && InView && !Try("Screenshots and survey", () => StepReport(now))) EndReport();
        if (now < _nextCheck) return;
        // Quick while waiting for a map, so the look is there when the loading screen goes.
        _nextCheck = now + (!InView || now < _settled ? 0.1f : CheckSeconds);

        // Both find active ones only: no map camera in menus and towns that replace the map view.
        var battle = Plugin.Battles.Value ? BattleCamera() : null;
        var world = battle == null && Object.FindObjectsByType<BhWorldCamera>(FindObjectsSortMode.None) is { Length: > 0 } found ? found[0] : null;
        if (Id(world) != Id(_world) || Id(battle) != Id(_battle) || !InView)
        {
            if (_applied) Restore();
            (_world, _battle) = (world, battle);
            _settled = now + 10f;
            if (_report != Report.None) EndReport();
            if (battle != null) Plugin.L.LogInfo($"Battle: camera {battle.name}");
        }

        if (!InView || !_on) return;

        var camera = View;
        var layer = camera == null ? null : camera.GetComponent<PostProcessLayer>();
        if (layer != null) Try("Light and colours", () => _look.Apply(layer, _battle != null ? _battle : _world.cameraRenderContext_, _battle != null));
        else if (!_applied) Plugin.L.LogWarning("Camera has no post-processing: colours and light stay as they are");
        Try("Contours", _battle != null ? _contours.ShowAll : _contours.Refresh);
        Try("Pixels", () => PictureHook.Target(camera));
        _applied = true;

        if (now < _nextScan) return;
        // Objects keep arriving while a map loads.
        _nextScan = now + (now < _settled ? 0.5f : _battle != null ? 2f : RescanSeconds);
        if (_battle != null && camera != null) Try("Battle", () => _scene.ApplyBattle(camera));
        else if (_world != null)
        {
            Try("Map objects", () => _scene.Apply(atOnce: now < _settled));
            Try("Calm ground", _ground.Apply);
        }

        if (!Plugin.ChoppyAnimations.Value || Plugin.Style.Value == Style.Regular) return;
        // In battle at full speed on average, so nothing the fight waits for takes longer.
        _choppy.Speed = _battle != null ? 1f : Plugin.AnimationSpeed.Value;
        var before = _choppy.Count;
        Try("Choppy animations", () => _choppy.Add(_contours.Roots));
        if (_world != null) Try("Choppy flags", _choppy.AddFlags);
        if (_choppy.Count != before) Plugin.L.LogInfo($"Choppy animations: {_choppy.Count} animated models and effects");
    }

    // Destroyed objects compare equal to null but still are objects, hence the ids.
    private static int Id(Object item) => item == null ? 0 : item.GetInstanceID();

    [HideFromIl2Cpp]
    private static BhCameraContext BattleCamera()
    {
        foreach (var context in Object.FindObjectsByType<BhCameraContext>(FindObjectsSortMode.None))
            if (context != null && context.name.Contains("BattleMainCamera") && context.GetComponent<Camera>() is { } camera && camera != null && camera.enabled) return context;
        return null;
    }

    private static string StyleName() => Plugin.Style.Value switch
    {
        Style.Heroes3 => "Style: Heroes 3",
        Style.SongsOfConquest => "Style: Songs of Conquest",
        Style.Hoyo => "Style: Hoyo",
        _ => "Style: regular",
    };

    [HideFromIl2Cpp]
    private void Change(Action change, Func<string> describe)
    {
        // For comparing the cost of the looks (only meaningful without a frame rate limit).
        Plugin.L.LogInfo($"{(_on ? StyleName() : "Original")}: {1000f * _measured / Math.Max(1, _frames):0.0} ms per frame over {_measured:0} s");
        (_measured, _frames) = (0f, 0);
        change();
        Restore();
        Say(describe());
    }

    [HideFromIl2Cpp]
    private void Say(string message)
    {
        (_message, _messageUntil) = (message, Time.unscaledTime + 2f);
        Plugin.L.LogInfo(message);
    }

    // The hotkey list while it is open, otherwise the name of what was switched, for a moment.
    private void OnGUI()
    {
        if (!InView || _report != Report.None) return;
        if (_speed.Running) Try("On-screen names", () => GUI.Label(new Rect(Screen.width / 2f - 160f, Screen.height * 0.12f, 400f, 40f), _speed.Progress));
        else if (_help) Try("Hotkey list", DrawHelp);
        else if (_message != null && Time.unscaledTime <= _messageUntil)
            Try("On-screen names", () => GUI.Label(new Rect(Screen.width / 2f - 120f, Screen.height * 0.12f, 400f, 40f), _message));
    }

    private void DrawHelp()
    {
        const float row = 24f, width = 480f;
        float left = (Screen.width - width) / 2f, top = Screen.height * 0.12f;
        // Drawn twice: one box alone is too see-through to read on snow.
        var box = new Rect(left, top, width, row * (Hotkeys.Length + 1));
        GUI.Box(box, "");
        GUI.Box(box, "");
        for (var i = 0; i < Hotkeys.Length; i++)
        {
            var y = top + row * (i + 0.5f);
            GUI.Label(new Rect(left + 16f, y, 90f, row), Hotkeys[i].Keys);
            GUI.Label(new Rect(left + 110f, y, 240f, row), Hotkeys[i].Name);
            GUI.Label(new Rect(left + 355f, y, 115f, row), Hotkeys[i].State());
        }
    }

    [HideFromIl2Cpp]
    private void StartSpeedTest()
    {
        _wasOn = _on;
        _speed.Begin(ShowForTest);
    }

    [HideFromIl2Cpp]
    private void ShowForTest(bool look)
    {
        Restore();
        _on = look;
    }

    private void StepSpeedTest()
    {
        if (!_speed.Step(ShowForTest)) EndSpeedTest();
    }

    private void EndSpeedTest()
    {
        _speed.End();
        Restore();
        _on = _wasOn;
        Say("Speed test finished");
    }

    private bool _help;
    private string _message;
    private float _messageUntil;

    // The game's own look, then the given styles in turn, a picture of each; then back to what was chosen.
    [HideFromIl2Cpp]
    private void StartReport(params Style[] styles)
    {
        Restore();
        (_wasOn, _wasStyle, _tour) = (_on, Plugin.Style.Value, styles);
        // The styles shown for the pictures are not the player's choice: quitting halfway must not save one.
        Plugin.Style.ConfigFile.SaveOnConfigSet = false;
        _on = false;
        (_report, _captured, _shot, _reportStep) = (Report.Running, false, -1, Time.unscaledTime + 5f);
        var folder = Path.Combine(Paths.BepInExRootPath, "h3raldry");
        Directory.CreateDirectory(folder);
        _reportFile = Path.Combine(folder, DateTime.Now.ToString("yyyyMMdd-HHmmss"));
    }

    // Unity's own CaptureScreenshot(string) cannot run in this game (part of its text handling is stripped), so this
    // hands the file name to the engine directly.
    [HideFromIl2Cpp]
    private static unsafe void Screenshot(string file)
    {
        fixed (char* begin = file)
        {
            var name = new ManagedSpanWrapper(begin, file.Length);
            ScreenCapture.CaptureScreenshot_Injected(ref name, 1, ScreenCapture.StereoScreenCaptureMode.LeftEye);
        }
    }

    // Back to what the player had chosen, also when the map is left halfway.
    private void EndReport()
    {
        (_report, _captured, _on, Plugin.Style.Value) = (Report.None, false, _wasOn, _wasStyle);
        Plugin.Style.ConfigFile.SaveOnConfigSet = true;
    }

    private void StepReport(float now)
    {
        if (now < _reportStep) return;
        if (!_captured)
        {
            Screenshot($"{_reportFile}-{(_shot < 0 ? "original" : _tour[_shot])}.png");
            (_captured, _reportStep) = (true, now + 0.5f);
            if (_shot >= 0 && _tour[_shot] == Style.Heroes3) Try("Inner line check", () => Plugin.L.LogInfo($"Inner lines {Plugin.InnerLines.Value * 100f:0}%: {PictureHook.LineCoverage()}"));
            return;
        }

        _captured = false;
        Restore();
        if (++_shot < _tour.Length)
        {
            (_on, Plugin.Style.Value) = (true, _tour[_shot]);
            // Longer while textures are being painted for the first time.
            _reportStep = now + (_tour[_shot] is Style.SongsOfConquest or Style.Hoyo ? 7f : 4f);
            return;
        }

        EndReport();
        MapScene.Survey(View, _reportFile + "-survey.txt");
        Plugin.L.LogInfo($"Screenshots and survey saved as {_reportFile}-*");
    }

    // Everything back to the game's own; Tick applies again whatever is switched on.
    private void Restore()
    {
        Try("Restoring pixels", () => PictureHook.Target(null));
        Try("Restoring light", _look.Restore);
        Try("Restoring ground", _ground.Restore);
        Try("Restoring animations", _choppy.Restore);
        Try("Restoring objects", _scene.Restore);
        _applied = false;
        _nextCheck = _nextScan = 0f;
    }
}
