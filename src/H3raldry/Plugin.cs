using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace H3raldry;

public enum Pixels { Off, Lines, Fine, Full }

/// <summary>How the map is drawn; F7 goes through them.</summary>
public enum Style { Regular, Heroes3, SongsOfConquest, Hoyo }

/// <summary>
/// Makes the adventure map readable at a glance: scenery steps back, things you can visit or pick up stand out.
/// Only changes what is drawn, never game state, so it does not matter in multiplayer who has it.
/// </summary>
[BepInPlugin(Guid, Name, Version)]
public class Plugin : BasePlugin
{
    public const string Guid = "olden-era-mods.h3raldry";
    public const string Name = "H3raldry";
    public const string Version = "0.13.0";

    internal static ManualLogSource L;

    internal static ConfigEntry<bool> StartOn;
    internal static ConfigEntry<bool> HideAmbience;
    internal static ConfigEntry<float> SceneryBrightness;
    internal static ConfigEntry<float> PickupScale;
    internal static ConfigEntry<bool> LightRendering;
    internal static ConfigEntry<bool> OutlineOnlyUseful;
    internal static ConfigEntry<float> SceneryFade;
    internal static ConfigEntry<bool> Contours;
    internal static ConfigEntry<float> ContourOpacity;
    internal static ConfigEntry<Style> Style;
    internal static ConfigEntry<Pixels> Pixels;
    internal static ConfigEntry<float> InkLines;
    internal static ConfigEntry<float> InnerLines;
    internal static ConfigEntry<bool> IdleSaver;
    internal static ConfigEntry<bool> HidePickupEffects;
    internal static ConfigEntry<bool> LimitedColours;
    internal static ConfigEntry<int> Shades;
    internal static ConfigEntry<bool> SteadyDaylight;
    internal static ConfigEntry<float> SunHeight;
    internal static ConfigEntry<bool> CalmGround;
    internal static ConfigEntry<float> GroundSimplicity;
    internal static ConfigEntry<bool> Battles;
    internal static ConfigEntry<bool> ChoppyAnimations;
    internal static ConfigEntry<int> AnimationFrames;
    internal static ConfigEntry<float> AnimationSpeed;
    internal static ConfigEntry<float> ShadowStrength;
    internal static ConfigEntry<int> PixelRows;

    public override void Load()
    {
        L = Log;

        StartOn = Config.Bind("General", "StartOn", true, "Start with the mod's look on. F9 switches it on and off in game.");
        Style = Config.Bind("General", "Style", H3raldry.Style.Heroes3,
            "Regular = the game's own picture. Heroes3 = fine, smooth pixels over everything. SongsOfConquest = chunky pixels on objects only, " +
            "smooth ground. Hoyo = no pixels, flat painted surfaces and light shadows. F7 goes through them in game.");
        PixelRows = Config.Bind("General", "PixelRows", 600,
            new ConfigDescription("Songs of Conquest style: rows of pixels. Fewer = chunkier.", new AcceptableValueRange<int>(200, 1080)));
        Pixels = Config.Bind("General", "Heroes3Pixels", H3raldry.Pixels.Lines,
            "Heroes 3 style. Off = no pixels. Lines = only contours and inner lines are pixelated, the picture stays sharp. " +
            "Fine = blocks of 1.5 screen pixels. Full = blocks of 2. F6 goes through them in game.");
        ShadowStrength = Config.Bind("General", "HoyoShadowStrength", 0.55f,
            new ConfigDescription("How dark shadows are in the Hoyo style.", new AcceptableValueRange<float>(0f, 1f)));

        LimitedColours = Config.Bind("Limited colours", "On", true,
            "Heroes 3 style: a few shades instead of smooth ones. Shift+F6 switches it on and off in game.");
        Shades = Config.Bind("Limited colours", "Shades", 12,
            new ConfigDescription("Shades from black to white. Fewer = flatter and more painted.", new AcceptableValueRange<int>(5, 24)));
        SteadyDaylight = Config.Bind("Daylight", "Steady", true,
            "One neutral daylight with short shadows on the map, in every style but Regular. Shift+F9 switches it on and off in game.");
        SunHeight = Config.Bind("Daylight", "SunHeight", 50f,
            new ConfigDescription("Height of the sun in degrees. Higher = shorter shadows. The game's day has 34.", new AcceptableValueRange<float>(20f, 85f)));
        CalmGround = Config.Bind("Ground", "Calm", true,
            "One clear colour per terrain with less detail, in every style but Regular. Shift+F10 switches it on and off in game.");
        GroundSimplicity = Config.Bind("Ground", "Simplicity", 0.55f,
            new ConfigDescription("How much detail is taken out of the ground. 1 = a single flat colour.", new AcceptableValueRange<float>(0f, 1f)));
        Battles = Config.Bind("Battles", "On", true, "Use the style in battles too: pixels, colours, contours and choppy animations.");

        ChoppyAnimations = Config.Bind("Animations", "Choppy", true,
            "Heroes, creatures, buildings, flags and effects on the map move in steps, like sprites, in every style but Regular. Shift+F7 switches it on and off in game.");
        AnimationFrames = Config.Bind("Animations", "FramesPerSecond", 15,
            new ConfigDescription("Poses per second. Fewer = choppier.", new AcceptableValueRange<int>(2, 30)));
        AnimationSpeed = Config.Bind("Animations", "Speed", 0.9f,
            new ConfigDescription("How fast animations play. 1 = the game's own speed.", new AcceptableValueRange<float>(0.2f, 1f)));


        InnerLines = Config.Bind("General", "Heroes3InnerLines", 0.25f,
            new ConfigDescription("Heroes 3 style: dark pixel lines inside buildings, items, heroes and creatures. 0 = none, 1 = black. F2 goes through 0, 25, 50, 75 and 100% in game.",
                new AcceptableValueRange<float>(0f, 1f)));
        InkLines = Config.Bind("General", "Heroes3InkLines", 2f,
            new ConfigDescription("How strong the game's own fine lines are in the Heroes 3 style, under the pixel lines. 1 = the game's own, 0 = none.",
                new AcceptableValueRange<float>(0f, 6f)));

        HidePickupEffects = Config.Bind("Clarity", "HidePickupEffects", true,
            "Hide the sparkles and glows on resources and artifacts. Effects on buildings, like fires and smoke, always stay.");
        HideAmbience = Config.Bind("Clarity", "HideAmbience", true,
            "Hide pure decoration that moves: animals, fireflies, mist and other ambient effects.");
        OutlineOnlyUseful = Config.Bind("Clarity", "OutlineOnlyUseful", true,
            "Ink outlines only around things you can use, not around trees and rocks.");
        SceneryFade = Config.Bind("Clarity", "SceneryFade", 0.45f,
            new ConfigDescription("How much colour scenery loses. 0 = unchanged, 1 = grey.", new AcceptableValueRange<float>(0f, 1f)));
        SceneryBrightness = Config.Bind("Clarity", "SceneryBrightness", 0.8f,
            new ConfigDescription("Brightness of scenery. 1 = unchanged.", new AcceptableValueRange<float>(0.2f, 1f)));
        PickupScale = Config.Bind("Clarity", "PickupScale", 1.1f,
            new ConfigDescription("Size of resources and artifacts lying on the map. 1 = unchanged.",
                new AcceptableValueRange<float>(1f, 2f)));

        Contours = Config.Bind("Contours", "Show", true,
            "A crisp line around things you can use, instead of the game's glow: gold buildings, pale pickups, white towns, blue own heroes, red enemies. " +
            "Only on explored tiles, and not when several people share one computer. F10 switches it on and off in game.");

        ContourOpacity = Config.Bind("Contours", "Opacity", 0.5f,
            new ConfigDescription("1 = solid lines, 0 = invisible.", new AcceptableValueRange<float>(0f, 1f)));

        IdleSaver = Config.Bind("Performance", "IdleSaver", true,
            "Draw fewer pictures while nothing moves on the map and you do not touch anything: as many as there are animation poses. Saves processor and graphics card.");

        LightRendering = Config.Bind("Look", "LightRendering", true,
            "Skip costly rendering steps the simpler look does not need: ambient occlusion, water reflections and layered shadows.");



        try { new Harmony(Guid).CreateClassProcessor(typeof(PictureHook)).Patch(); }
        catch (System.Exception e) { L.LogWarning($"Pixels and contours are off: {e.InnerException?.Message ?? e.Message}"); }

        AddComponent<LookController>();
        L.LogInfo($"{Name} {Version} loaded. F1 on the map or in battle lists the hotkeys");
    }
}
