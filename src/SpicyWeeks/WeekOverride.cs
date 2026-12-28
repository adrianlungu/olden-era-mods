using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Week = Hex.Session.Data.Week;

namespace SpicyWeeks;

/// <summary>
/// On invasion weeks, replaces the astrologer's roll with Week (or Month) of Calm — which has no effect —
/// and rewrites Calm's name and description so the game's own announcement presents the invasion.
/// The picker runs inside the lockstep game logic and every client holds the same schedule, so all
/// clients make the same replacement. Calm's original text is restored on every other week.
/// </summary>
[HarmonyPatch]
internal static class WeekOverride
{
    private static readonly (string Sid, string Name, string Desc)[] Calm =
    {
        ("astrologist_week_10", "astrologist_week_10_name", "astrologist_week_10_desc"),
        ("astrologist_month_10", "astrologist_month_10_name", "astrologist_month_10_desc"),
    };

    private static readonly Dictionary<string, string> Originals = new();

    static bool Prepare() => Game.Model.CanOverrideWeeks;

    static IEnumerable<MethodBase> TargetMethods() => Game.Model.WeekPickers;

    // The picker and its result are obfuscated classes, so they are typed by their common base here.
    static void Postfix(Il2CppObjectBase __instance, ref Il2CppObjectBase __result)
    {
        try
        {
            RestoreText();

            var data = Game.SessionData();
            var invasion = Plugin.OverrideWeekEffect.Value && Game.Model.CanAnnounce && data != null
                ? InvasionSchedule.For(InvasionSchedule.AbsoluteWeek(data.month, data.week))
                : null;

            if (invasion != null)
            {
                if (!ReplaceWithCalm(__instance, ref __result, out var calm)) return;
                SetText(calm.Name, invasion.WeekName);
                SetText(calm.Desc, invasion.Announcement);
                Plugin.L.LogInfo($"Week {invasion.AbsoluteWeek + 1}: replaced astrologer roll with {calm.Sid} for {invasion.WeekName}");
                return;
            }

            // Banned effects apply on every map, scripted or random.
            var rolled = __result == null ? null : (Game.Model.ResultWeek.GetValue(__result) as Week)?.sid;
            if (rolled == null || !Plugin.BannedEffectSids().Contains(rolled)) return;
            if (ReplaceWithCalm(__instance, ref __result, out var quiet))
                Plugin.L.LogInfo($"Banned effect {rolled} rolled; replaced with {quiet.Sid}");
        }
        catch (Exception e)
        {
            Plugin.L.LogError($"Week override failed: {e}");
        }
    }

    // Week of Calm from the week picker, Month of Calm from the month picker.
    private static bool ReplaceWithCalm(Il2CppObjectBase picker, ref Il2CppObjectBase result, out (string Sid, string Name, string Desc) calm)
    {
        foreach (var candidate in Calm)
        {
            if (Game.Model.WeekLookup.Invoke(picker, new object[] { candidate.Sid }) is not Il2CppObjectBase replacement) continue;
            result = replacement;
            calm = candidate;
            return true;
        }

        calm = default;
        Plugin.L.LogWarning("No Calm effect available to replace the astrologer roll");
        return false;
    }

    public static void RestoreText()
    {
        foreach (var (sid, text) in Originals)
            if (TextEntry(sid) is { } entry) Game.Model.EntryText.SetValue(entry, text);
        Originals.Clear();
    }

    private static void SetText(string sid, string text)
    {
        if (TextEntry(sid) is not { } entry)
        {
            Plugin.L.LogWarning($"Localization entry {sid} not found; invasion week keeps Calm's text");
            return;
        }

        if (!Originals.ContainsKey(sid)) Originals[sid] = Game.Model.EntryText.GetValue(entry) as string;
        Game.Model.EntryText.SetValue(entry, text);
    }

    // Localized text lives in the text provider's sid → entry dictionary.
    private static object TextEntry(string sid)
    {
        var provider = Game.Model.TextProvider?.GetValue(null);
        var table = provider == null ? null : Game.Model.TextTable.GetValue(provider);
        if (table == null) return null;
        var type = table.GetType();
        var key = new object[] { sid };
        return type.GetMethod("ContainsKey")!.Invoke(table, key) is true ? type.GetMethod("get_Item")!.Invoke(table, key) : null;
    }
}
