using HarmonyLib;
using MegaCrit.Sts2.Core.Models;

namespace AncientAffection;

[HarmonyPatch(typeof(RelicModel), nameof(RelicModel.Pool), MethodType.Getter)]
internal static class AncientAffectionRelicPoolPatch
{
    private static bool Prefix(RelicModel __instance, ref RelicPoolModel __result)
    {
        if (__instance is RedAncientRelic or MarriageRingRelic or NeowAidRelic or AncientGiftRelic)
        {
            __result = ModelDb.RelicPool<AncientAffectionRelicPool>();
            return false;
        }

        if (__instance is not AncientAffectionRelic affectionRelic)
        {
            return true;
        }

        RelicModel original = ModelDb.GetById<RelicModel>(ModelDb.GetId(affectionRelic.OriginalRelicType));
        __result = original.Pool;
        return false;
    }
}
