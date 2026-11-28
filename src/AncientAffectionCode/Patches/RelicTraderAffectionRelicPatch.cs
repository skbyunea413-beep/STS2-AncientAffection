using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;

namespace AncientAffection;

[HarmonyPatch]
internal static class RelicTraderAffectionRelicPatch
{
    private static MethodInfo? TargetMethod() =>
        AccessTools.Method(typeof(RelicTrader), "GetValidRelics");

    private static bool Prepare() => TargetMethod() != null;

    private static void Postfix(ref IEnumerable<RelicModel> __result)
    {
        __result = __result.Where(IsAllowedTradeRelic);
    }

    private static bool IsAllowedTradeRelic(RelicModel relic) =>
        relic is not AncientAffectionRelic affectionRelic || affectionRelic.AffectionTier < 2;
}
