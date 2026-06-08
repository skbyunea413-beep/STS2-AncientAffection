using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.Events;
using STS2RitsuLib.Scaffolding.Ancients.Options;

namespace AncientAffection;

internal static class AncientAffectionOptionFactory
{
    private const string OptionId = "ANCIENT_AFFECTION_BOND";

    private static readonly MethodInfo UpdateRunHistoryMethod =
        AccessTools.Method(typeof(AncientEventModel), "UpdateRunHistory");

    private static readonly MethodInfo SetEventFinishedMethod =
        AccessTools.Method(typeof(EventModel), "SetEventFinished");

    public static ModAncientOptionRule CreateRule<TAncient>(AncientAffectionDefinition<TAncient> definition)
        where TAncient : AncientEventModel =>
        ModAncientOptionRule.Single(
            ancient => CreateOption(ancient, definition),
            ancient => ancient is TAncient);

    private static EventOption? CreateOption<TAncient>(
        AncientEventModel ancient,
        AncientAffectionDefinition<TAncient> definition)
        where TAncient : AncientEventModel
    {
        if (ancient is not TAncient typedAncient)
        {
            return null;
        }

        return new EventOption(
            typedAncient,
            () => OnBondChosen(typedAncient, definition),
            OptionKey(definition.AncientKey),
            []);
    }

    private static Task OnBondChosen<TAncient>(
        TAncient ancient,
        AncientAffectionDefinition<TAncient> definition)
        where TAncient : AncientEventModel
    {
        int gain = Random.Shared.Next(10, 31);
        AncientAffectionStore.AffectionChange change =
            AncientAffectionStore.Increment(definition.AncientKey, gain);

        var description = new LocString("ancients", DoneKey(definition.AncientKey));
        description.Add(new IntVar("Affinity", change.Value));
        description.Add(new IntVar("AffinityGain", change.Delta));

        UpdateRunHistoryMethod.Invoke(ancient, null);
        SetEventFinishedMethod.Invoke(ancient, [description]);
        ShowDialogue(ancient, definition, change.Value);
        AncientAffectionToast.Show(new LocString("ancients", $"{definition.AncientKey}.title").GetFormattedText(), change.Value, change.Delta);
        return Task.CompletedTask;
    }

    private static void ShowDialogue<TAncient>(
        TAncient ancient,
        AncientAffectionDefinition<TAncient> definition,
        int affection)
        where TAncient : AncientEventModel
    {
        if (ancient.Node is not NAncientEventLayout layout)
        {
            return;
        }

        int tier = AncientDialogueTier.FromAffection(affection);
        int variant = Random.Shared.Next(0, CountDialogueVariants(definition.AncientKey, tier));

        var lines = new List<AncientDialogueLine>
        {
            new(definition.Sfx)
            {
                LineText = new LocString("ancients", $"{DialoguePrefix(definition.AncientKey)}.{tier}.{variant}.ancient"),
                NextButtonText = new LocString("ancients", $"{DialoguePrefix(definition.AncientKey)}.next"),
                Speaker = AncientDialogueSpeaker.Ancient,
            },
        };

        layout.SetDialogue(lines);
        layout.OnSetupComplete();
    }

    private static int CountDialogueVariants(string ancientKey, int tier)
    {
        int count = 0;
        while (LocString.Exists("ancients", $"{DialoguePrefix(ancientKey)}.{tier}.{count}.ancient"))
        {
            count++;
        }

        return Math.Max(count, 1);
    }

    private static string OptionKey(string ancientKey) =>
        $"{ancientKey}.pages.INITIAL.options.{OptionId}";

    private static string DoneKey(string ancientKey) =>
        $"{ancientKey}.pages.DONE.{OptionId}.description";

    private static string DialoguePrefix(string ancientKey) =>
        $"{ancientKey}.pages.DONE.{OptionId}.dialogue";
}
