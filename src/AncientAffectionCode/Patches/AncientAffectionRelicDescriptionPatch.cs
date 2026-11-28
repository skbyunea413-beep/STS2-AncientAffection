using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace AncientAffection;

[HarmonyPatch]
internal static class AncientAffectionRelicDescriptionPatch
{
    [HarmonyPatch(typeof(RelicModel), nameof(RelicModel.DynamicDescription), MethodType.Getter)]
    [HarmonyPrefix]
    private static bool DynamicDescriptionPrefix(RelicModel __instance, ref LocString __result)
    {
        if (__instance is not AncientAffectionRelic)
        {
            return true;
        }

        __result = BuildDescription(__instance, eventDescription: false);
        return false;
    }

    [HarmonyPatch(typeof(RelicModel), nameof(RelicModel.DynamicEventDescription), MethodType.Getter)]
    [HarmonyPrefix]
    private static bool DynamicEventDescriptionPrefix(RelicModel __instance, ref LocString __result)
    {
        if (__instance is not AncientAffectionRelic)
        {
            return true;
        }

        __result = BuildDescription(__instance, eventDescription: true);
        return false;
    }

    private static LocString BuildDescription(RelicModel relic, bool eventDescription)
    {
        string name = relic.GetType().Name;
        LocString locString = eventDescription
            ? LocString.GetIfExists("relics", $"{name}.eventDescription") ?? new LocString("relics", $"{name}.description")
            : new LocString("relics", $"{name}.description");

        relic.DynamicVars.AddTo(locString);
        string prefix = EnergyIconHelper.GetPrefix(relic);
        locString.Add("energyPrefix", prefix);
        locString.Add("singleStarIcon", "[img]res://images/packed/sprite_fonts/star_icon.png[/img]");
        foreach (KeyValuePair<string, object> variable in locString.Variables)
        {
            if (variable.Value is EnergyVar energyVar)
            {
                energyVar.ColorPrefix = prefix;
            }
        }

        return locString;
    }
}
