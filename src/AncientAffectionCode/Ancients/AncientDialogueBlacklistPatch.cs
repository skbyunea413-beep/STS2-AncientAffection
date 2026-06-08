using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;

namespace AncientAffection;

[HarmonyPatch]
internal static class AncientDialogueBlacklistPatch
{
    [HarmonyTargetMethods]
    private static IEnumerable<MethodBase> TargetMethods() =>
        typeof(AncientEventModel).Assembly
            .GetTypes()
            .Where(type => !type.IsAbstract && typeof(AncientEventModel).IsAssignableFrom(type))
            .Select(type => AccessTools.PropertyGetter(type, nameof(AncientEventModel.AnyCharacterDialogueBlacklist)))
            .Where(method => method != null)!;

    [HarmonyPostfix]
    private static void ClearBlacklist(ref IEnumerable<CharacterModel> __result)
    {
        __result = [];
    }
}
