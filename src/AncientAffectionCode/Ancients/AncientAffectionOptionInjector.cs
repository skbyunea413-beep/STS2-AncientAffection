using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;

namespace AncientAffection;

[HarmonyPatch]
internal static class AncientAffectionOptionInjector
{
    private static readonly object SyncRoot = new();
    private static readonly List<AncientAffectionOptionRule> Rules = [];
    private static readonly FieldInfo? GeneratedOptionsField =
        AccessTools.Field(typeof(AncientEventModel), "_generatedOptions");
    private static readonly MegaCrit.Sts2.Core.Logging.Logger Logger =
        new(MainFile.ModId, LogType.Generic);

    public static void Register(AncientAffectionOptionRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        lock (SyncRoot)
        {
            if (Rules.Any(existing => existing.AncientType == rule.AncientType))
            {
                return;
            }

            Rules.Add(rule);
        }
    }

    [HarmonyPatch(typeof(AncientEventModel), "GenerateInitialOptionsWrapper")]
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Normal)]
    private static void Postfix(AncientEventModel __instance, ref IReadOnlyList<EventOption> __result)
    {
        if (__result.Count == 1 &&
            __result[0].IsProceed &&
            string.Equals(__result[0].TextKey, "PROCEED", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        AncientAffectionOptionRule[] rulesSnapshot;
        lock (SyncRoot)
        {
            rulesSnapshot = Rules.ToArray();
        }

        List<EventOption> list = (__result as List<EventOption>) ?? __result.ToList();
        int initialCount = list.Count;
        var seenTextKeys = new HashSet<string>(
            list.Select(option => option.TextKey)
                .Where(textKey => !string.IsNullOrWhiteSpace(textKey)),
            StringComparer.OrdinalIgnoreCase);

        foreach (AncientAffectionOptionRule rule in rulesSnapshot)
        {
            if (!rule.AncientType.IsInstanceOfType(__instance))
            {
                continue;
            }

            if (rule.Condition != null)
            {
                bool shouldApply;
                try
                {
                    shouldApply = rule.Condition(__instance);
                }
                catch (Exception ex)
                {
                    Logger.Warn($"[AncientOption] Condition threw for ancient '{__instance.Id.Entry}': {ex}");
                    continue;
                }

                if (!shouldApply)
                {
                    continue;
                }
            }

            EventOption[] generated;
            try
            {
                generated = rule.OptionFactory(__instance)?.ToArray() ?? [];
            }
            catch (Exception ex)
            {
                Logger.Warn($"[AncientOption] OptionFactory threw for ancient '{__instance.Id.Entry}': {ex}");
                continue;
            }

            foreach (EventOption option in generated)
            {
                if (option == null)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(option.TextKey))
                {
                    bool added = seenTextKeys.Add(option.TextKey);
                    if (rule.SkipDuplicateTextKeys && !added)
                    {
                        continue;
                    }
                }

                list.Add(option);
            }
        }

        if (list.Count != initialCount)
        {
            GeneratedOptionsField?.SetValue(__instance, list);
            __result = list;
        }
    }
}
