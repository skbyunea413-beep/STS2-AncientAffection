using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Rooms;

namespace AncientAffection;

[HarmonyPatch]
internal static class VakuuBossDuelPatch
{
    [HarmonyPatch(typeof(EventModel), nameof(EventModel.Resume))]
    [HarmonyPostfix]
    private static void OnEventResume(EventModel __instance, AbstractRoom exitedRoom)
    {
        AncientStoryConversations.OnVakuuCombatResumed(__instance, exitedRoom);
    }

    [HarmonyPatch(typeof(NAncientEventLayout), nameof(NAncientEventLayout.SetDialogue))]
    [HarmonyPrefix]
    private static void OverrideResumeDialogue(
        NAncientEventLayout __instance,
        ref IReadOnlyList<AncientDialogueLine> lines)
    {
        if (AncientStoryConversations.TryConsumeVakuuResumeDialogue(__instance, out IReadOnlyList<AncientDialogueLine> overrideLines))
        {
            lines = overrideLines;
        }
    }

    [HarmonyPatch(typeof(NAncientEventLayout), "SetDialogueLineAndAnimate")]
    [HarmonyPostfix]
    private static void OnDialogueLineShown(NAncientEventLayout __instance, int lineIndex)
    {
        AncientStoryConversations.NotifyDialogueLineAdvanced(__instance, lineIndex);
    }
}
