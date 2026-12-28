using System.Reflection;
using HarmonyLib;
using Hex.QuestScript;

namespace SpicyWeeks;

[HarmonyPatch]
internal static class QuestManagerInitPatch
{
    static bool Prepare() => Game.Model.QuestInit != null;

    static MethodBase TargetMethod() => Game.Model.QuestInit;

    static void Prefix(Quests __0)
    {
        var quests = __0?.quests?.Length ?? -1;
        var counters = __0?.counters?.Length ?? -1;
        Plugin.L.LogInfo($"Quest system init: script {(__0 == null ? "null" : "present")}, quests={quests}, counters={counters}");
    }
}
