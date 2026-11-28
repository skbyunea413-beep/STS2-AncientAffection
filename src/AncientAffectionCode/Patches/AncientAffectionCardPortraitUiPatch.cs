using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Cards;

namespace AncientAffection;

[HarmonyPatch(typeof(NCard), "Reload")]
internal static class AncientAffectionCardPortraitUiPatch
{
    private static readonly FieldInfo PortraitField = AccessTools.Field(typeof(NCard), "_portrait");
    private static readonly FieldInfo AncientPortraitField = AccessTools.Field(typeof(NCard), "_ancientPortrait");

    [HarmonyPostfix]
    private static void ForceAncientAffectionPortrait(NCard __instance)
    {
        Apply(__instance);
    }

    internal static void Apply(NCard cardNode)
    {
        if (cardNode.Model is not AncientAffectionAidCard card)
        {
            return;
        }

        Texture2D? portrait = card.CustomPortrait;
        if (portrait == null)
        {
            return;
        }

        if (PortraitField.GetValue(cardNode) is TextureRect portraitRect)
        {
            portraitRect.Texture = portrait;
        }

        if (AncientPortraitField.GetValue(cardNode) is TextureRect ancientPortraitRect)
        {
            ancientPortraitRect.Texture = portrait;
        }
    }
}

[HarmonyPatch]
internal static class AncientAffectionCardPortraitUpdateUiPatch
{
    private static MethodInfo? TargetMethod() =>
        AccessTools.Method(typeof(NCard), "UpdatePortrait");

    private static bool Prepare() => TargetMethod() != null;

    [HarmonyPostfix]
    private static void ForceAncientAffectionPortrait(NCard __instance)
    {
        AncientAffectionCardPortraitUiPatch.Apply(__instance);
    }
}
