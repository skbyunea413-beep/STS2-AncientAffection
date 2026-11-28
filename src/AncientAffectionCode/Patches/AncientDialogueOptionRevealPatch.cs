using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Nodes.Events;

namespace AncientAffection;

[HarmonyPatch]
internal static class AncientDialogueOptionRevealPatch
{
    private static readonly FieldInfo DialogueField =
        AccessTools.Field(typeof(NAncientEventLayout), "_dialogue");

    private static readonly FieldInfo OptionsContainerField =
        AccessTools.Field(typeof(NEventLayout), "_optionsContainer");

    [HarmonyTargetMethod]
    private static MethodBase TargetMethod() =>
        AccessTools.Method(typeof(NAncientEventLayout), "SetDialogueLineAndAnimate");

    [HarmonyPrefix]
    private static void SetOptionVisibilityBeforeLayout(NAncientEventLayout __instance, int lineIndex)
    {
        ApplyOptionVisibility(__instance, ShouldShowOptions(__instance, lineIndex));
    }

    internal static void RestoreOptionsIfDialogueComplete(NEventLayout layout)
    {
        if (layout is not NAncientEventLayout ancientLayout ||
            AncientAffectionMultiplayer.IsCurrentRunRealMultiplayer())
        {
            return;
        }

        int dialogueCount = GetDialogueCount(ancientLayout);
        if (dialogueCount <= 1 || GetCurrentLineIndex(ancientLayout) >= dialogueCount - 1)
        {
            ApplyOptionVisibility(ancientLayout, shouldShowOptions: true);
        }
    }

    private static bool ShouldShowOptions(NAncientEventLayout layout, int lineIndex)
    {
        if (AncientAffectionMultiplayer.IsCurrentRunRealMultiplayer())
        {
            return true;
        }

        int dialogueCount = GetDialogueCount(layout);
        return dialogueCount <= 1 || lineIndex >= dialogueCount - 1;
    }

    private static int GetDialogueCount(NAncientEventLayout layout) =>
        DialogueField.GetValue(layout) is IReadOnlyList<AncientDialogueLine> dialogue
            ? dialogue.Count
            : 0;

    private static int GetCurrentLineIndex(NAncientEventLayout layout)
    {
        FieldInfo? field = AccessTools.Field(typeof(NAncientEventLayout), "_currentDialogueLine");
        return field?.GetValue(layout) is int lineIndex ? lineIndex : 0;
    }

    private static void ApplyOptionVisibility(NAncientEventLayout layout, bool shouldShowOptions)
    {
        if (AncientAffectionMultiplayer.IsCurrentRunRealMultiplayer())
        {
            return;
        }

        VBoxContainer? optionsContainer = OptionsContainerField.GetValue(layout) as VBoxContainer;
        if (optionsContainer == null)
        {
            return;
        }

        optionsContainer.Visible = true;
        optionsContainer.Modulate = new Color(1f, 1f, 1f, shouldShowOptions ? 1f : 0f);
        optionsContainer.MouseFilter = shouldShowOptions
            ? Control.MouseFilterEnum.Pass
            : Control.MouseFilterEnum.Ignore;
        foreach (Node child in optionsContainer.GetChildren())
        {
            if (child is not Control control)
            {
                continue;
            }

            control.MouseFilter = shouldShowOptions
                ? Control.MouseFilterEnum.Stop
                : Control.MouseFilterEnum.Ignore;
            control.FocusMode = shouldShowOptions
                ? Control.FocusModeEnum.All
                : Control.FocusModeEnum.None;
        }
    }
}

[HarmonyPatch(typeof(NEventLayout), nameof(NEventLayout.AddOptions))]
internal static class AncientDialogueOptionRevealAddOptionsPatch
{
    [HarmonyPostfix]
    private static void RestoreOptionsAfterAdd(NEventLayout __instance)
    {
        AncientDialogueOptionRevealPatch.RestoreOptionsIfDialogueComplete(__instance);
    }
}

[HarmonyPatch(typeof(NAncientEventLayout), nameof(NAncientEventLayout.OnSetupComplete))]
internal static class AncientDialogueOptionRevealSetupPatch
{
    [HarmonyPostfix]
    private static void RestoreOptionsAfterSetup(NAncientEventLayout __instance)
    {
        AncientDialogueOptionRevealPatch.RestoreOptionsIfDialogueComplete(__instance);
    }
}
