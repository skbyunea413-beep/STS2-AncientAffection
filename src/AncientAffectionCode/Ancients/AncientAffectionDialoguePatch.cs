using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;

namespace AncientAffection;

[HarmonyPatch]
internal static class AncientAffectionDialoguePatch
{
    private const int VariantsPerTier = 3;

    private static readonly IReadOnlyDictionary<string, string> SfxByAncient = new Dictionary<string, string>
    {
        [AncientAffectionStore.NeowKey] = "event:/sfx/npcs/neow/neow_welcome",
        [AncientAffectionStore.OrobasKey] = "",
        [AncientAffectionStore.NonupeipeKey] = "event:/sfx/npcs/nonupeipe/nonupeipe_giggle",
        [AncientAffectionStore.PaelKey] = "",
        [AncientAffectionStore.DarvKey] = "event:/sfx/npcs/darv/darv_endeared",
        [AncientAffectionStore.TezcataraKey] = "",
        [AncientAffectionStore.VakuuKey] = "",
    };

    [HarmonyPatch(typeof(AncientEventModel), nameof(AncientEventModel.DialogueSet), MethodType.Getter)]
    [HarmonyPostfix]
    private static void ReplaceDialogueSet(AncientEventModel __instance, ref AncientDialogueSet __result)
    {
        string ancientKey = __instance.Id.Entry;
        if (!SfxByAncient.TryGetValue(ancientKey, out string? sfx))
        {
            return;
        }

        int tier = AncientDialogueTier.FromAffection(AncientAffectionStore.Get(ancientKey));
        __result = new AncientDialogueSet
        {
            FirstVisitEverDialogue = null,
            CharacterDialogues = [],
            AgnosticDialogues = CreateDialogues(ancientKey, tier, sfx),
        };
    }

    private static IReadOnlyList<AncientDialogue> CreateDialogues(string ancientKey, int tier, string sfx)
    {
        var dialogues = new List<AncientDialogue>();
        string prefix = $"{ancientKey}.talk.affection.{tier}";
        for (int variant = 0; variant < VariantsPerTier; variant++)
        {
            string key = $"{prefix}.{variant}.ancient";
            if (!LocString.Exists("ancients", key))
            {
                continue;
            }

            var dialogue = new AncientDialogue(sfx)
            {
                IsRepeating = true,
                VisitIndex = 0,
            };
            AncientDialogueLine line = dialogue.Lines[0];
            line.LineText = new LocString("ancients", key);
            line.NextButtonText = new LocString("ancients", $"{prefix}.next");
            line.Speaker = AncientDialogueSpeaker.Ancient;
            dialogues.Add(dialogue);
        }

        return dialogues.Count > 0 ? dialogues : CreateFallbackDialogues(ancientKey, sfx);
    }

    private static IReadOnlyList<AncientDialogue> CreateFallbackDialogues(string ancientKey, string sfx)
    {
        var dialogue = new AncientDialogue(sfx)
        {
            IsRepeating = true,
            VisitIndex = 0,
        };
        AncientDialogueLine line = dialogue.Lines[0];
        line.LineText = new LocString("ancients", $"{ancientKey}.pages.DONE.ANCIENT_AFFECTION_BOND.dialogue.0.0.ancient");
        line.NextButtonText = new LocString("ancients", $"{ancientKey}.pages.DONE.ANCIENT_AFFECTION_BOND.dialogue.next");
        line.Speaker = AncientDialogueSpeaker.Ancient;
        return [dialogue];
    }
}
