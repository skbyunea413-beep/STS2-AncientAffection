using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace AncientAffection;

[HarmonyPatch]
internal static class AncientDialogueVisitCountPatch
{
    private const double RandomIntroDialogueChance = 0.30;
    private const double MarriedRandomIntroDialogueChance = 0.60;

    private static readonly MegaCrit.Sts2.Core.Logging.Logger Logger = new(MainFile.ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);

    [HarmonyTargetMethod]
    private static MethodBase TargetMethod()
    {
        Type dialogueSetType = typeof(AncientEventModel).Assembly
            .GetTypes()
            .First(type => type.Name == "AncientDialogueSet");
        return AccessTools.Method(dialogueSetType, "GetValidDialogues");
    }

    [HarmonyPostfix]
    private static void UseAffectionDialogue(
        AncientDialogueSet __instance,
        ref IEnumerable<AncientDialogue> __result,
        ModelId characterId,
        int charVisits,
        int totalVisits)
    {
        if (AncientAffectionMultiplayer.IsCurrentRunRealMultiplayer())
        {
            return;
        }

        string? ancientKey = TryGetAncientKey(__instance);
        if (ancientKey == null)
        {
            return;
        }

        string characterKey = AncientAffectionStore.NormalizeCharacterKey(characterId.Entry);
        if (TryUseBirthdayDialogue(ancientKey, characterKey, ref __result))
        {
            return;
        }

        if (TryUseRandomIntroDialogue(ancientKey, characterKey, ref __result))
        {
            return;
        }

        int affection = AncientAffectionStore.Get(ancientKey, characterKey);
        int tier = AncientDialogueTier.FromAncientKey(ancientKey, characterKey);
        int variants = CountAffectionDialogueVariants(ancientKey, tier);
        if (variants <= 0 && tier == AncientAffectionStore.MarriageTier)
        {
            tier = AncientDialogueTier.FromAffection(affection);
            variants = CountAffectionDialogueVariants(ancientKey, tier);
        }

        if (variants <= 0)
        {
            return;
        }

        Rng rng = AncientAffectionSeededRng.ForDialogue(ancientKey, affection, tier, "affection_visit");
        int variant = rng.NextInt(0, variants);
        string key = $"{ancientKey}.talk.affection.{tier}.{variant}.ancient";
        __result = [CreateSequentialAncientDialogue(ancientKey, key, AncientDialogueLine.sfxFallbackPath)];
    }

    private static bool TryUseBirthdayDialogue(string ancientKey, string characterKey, ref IEnumerable<AncientDialogue> result)
    {
        if (!AncientAffectionStore.IsBirthdayToday())
        {
            return false;
        }

        int variants = CountUntieredDialogueVariants($"{ancientKey}.talk.birthday");
        if (variants <= 0)
        {
            return false;
        }

        int affection = AncientAffectionStore.Get(ancientKey, characterKey);
        Rng rng = AncientAffectionSeededRng.ForDialogue(ancientKey, affection, 0, $"birthday:{DateTime.Now:yyyyMMdd}");
        int variant = rng.NextInt(0, variants);
        string key = $"{ancientKey}.talk.birthday.{variant}.ancient";
        result = [CreateSequentialAncientDialogue(ancientKey, key, AncientDialogueLine.sfxFallbackPath)];
        return true;
    }

    private static AncientDialogue CreateSequentialAncientDialogue(string ancientKey, string baseKey, string firstLineSfx)
    {
        List<string> lineKeys = AncientDialogueTier.CollectSequentialKeys(baseKey);
        string[] sfxPaths = new string[lineKeys.Count];
        sfxPaths[0] = firstLineSfx;
        for (int i = 1; i < lineKeys.Count; i++)
        {
            sfxPaths[i] = "";
        }

        var dialogue = new AncientDialogue(sfxPaths)
        {
            IsRepeating = true,
        };

        for (int i = 0; i < lineKeys.Count; i++)
        {
            AncientDialogueLine line = dialogue.Lines[i];
            line.LineText = new LocString("ancients", lineKeys[i]);
            line.NextButtonText = i < lineKeys.Count - 1
                ? new LocString("ancients", $"{ancientKey}.pages.DONE.ANCIENT_AFFECTION_BOND.dialogue.next")
                : null;
            line.Speaker = AncientDialogueSpeaker.Ancient;
        }

        return dialogue;
    }

    private static bool TryUseRandomIntroDialogue(string ancientKey, string characterKey, ref IEnumerable<AncientDialogue> result)
    {
        bool isMarried = AncientAffectionStore.IsMarried(ancientKey, characterKey);
        string dialoguePrefix = isMarried
            ? $"{ancientKey}.talk.married_random_intro"
            : $"{ancientKey}.talk.random_intro";
        int variants = CountRandomIntroDialogueVariants(dialoguePrefix);
        if (variants <= 0)
        {
            Logger.Info($"[IntroDialogue] {ancientKey}: no variants for {dialoguePrefix}.");
            return false;
        }

        double chance = isMarried ? MarriedRandomIntroDialogueChance : RandomIntroDialogueChance;
        int affection = AncientAffectionStore.Get(ancientKey, characterKey);
        Rng rng = AncientAffectionSeededRng.ForDialogue(ancientKey, affection, isMarried ? AncientAffectionStore.MarriageTier : AncientDialogueTier.FromAffection(affection), $"random_intro:{dialoguePrefix}");
        double roll = rng.NextDouble();
        if (roll >= chance)
        {
            Logger.Info($"[IntroDialogue] {ancientKey}: skipped by roll {roll:0.000} >= {chance:0.000}.");
            return false;
        }

        int variant = rng.NextInt(0, variants);
        AncientDialogue? dialogue = CreateRandomIntroDialogue(ancientKey, dialoguePrefix, variant);
        if (dialogue == null)
        {
            Logger.Info($"[IntroDialogue] {ancientKey}: variant {variant} produced no lines.");
            return false;
        }

        Logger.Info($"[IntroDialogue] {ancientKey}: showing {dialoguePrefix}.{variant} with {dialogue.Lines.Count} lines. married={isMarried} roll={roll:0.000} chance={chance:0.000}.");
        result = [dialogue];
        return true;
    }

    private static AncientDialogue? CreateRandomIntroDialogue(string ancientKey, string dialoguePrefix, int variant)
    {
        string ancientSfx = SfxForAncientKey(ancientKey);
        var lineEntries = new List<(string Key, AncientDialogueSpeaker Speaker, string Sfx)>();
        for (int index = 0; ; index++)
        {
            string ancientLineKey = $"{dialoguePrefix}.{variant}.{index}.ancient";
            string charLineKey = $"{dialoguePrefix}.{variant}.{index}.char";
            bool hasAncientLine = LocString.Exists("ancients", ancientLineKey);
            bool hasCharLine = LocString.Exists("ancients", charLineKey);
            if (!hasAncientLine && !hasCharLine)
            {
                break;
            }

            string baseKey = hasAncientLine ? ancientLineKey : charLineKey;
            AncientDialogueSpeaker speaker = hasAncientLine
                ? AncientDialogueSpeaker.Ancient
                : AncientDialogueSpeaker.Character;
            List<string> subKeys = AncientDialogueTier.CollectSequentialKeys(baseKey);
            for (int sub = 0; sub < subKeys.Count; sub++)
            {
                string sfx = sub == 0 && speaker == AncientDialogueSpeaker.Ancient ? ancientSfx : "";
                lineEntries.Add((subKeys[sub], speaker, sfx));
            }
        }

        if (lineEntries.Count == 0)
        {
            return null;
        }

        var dialogue = new AncientDialogue(lineEntries.Select(entry => entry.Sfx).ToArray())
        {
            IsRepeating = true,
        };

        for (int i = 0; i < lineEntries.Count; i++)
        {
            AncientDialogueLine line = dialogue.Lines[i];
            line.LineText = new LocString("ancients", lineEntries[i].Key);
            line.NextButtonText = i < lineEntries.Count - 1
                ? new LocString("ancients", $"{ancientKey}.pages.DONE.ANCIENT_AFFECTION_BOND.dialogue.next")
                : null;
            line.Speaker = lineEntries[i].Speaker;
        }

        return dialogue;
    }

    private static int CountAffectionDialogueVariants(string ancientKey, int tier)
    {
        int count = 0;
        while (LocString.Exists("ancients", $"{ancientKey}.talk.affection.{tier}.{count}.ancient"))
        {
            count++;
        }

        return count;
    }

    private static int CountUntieredDialogueVariants(string dialoguePrefix)
    {
        int count = 0;
        while (LocString.Exists("ancients", $"{dialoguePrefix}.{count}.ancient"))
        {
            count++;
        }

        return count;
    }

    private static int CountRandomIntroDialogueVariants(string dialoguePrefix)
    {
        int count = 0;
        while (LocString.Exists("ancients", $"{dialoguePrefix}.{count}.0.ancient") ||
               LocString.Exists("ancients", $"{dialoguePrefix}.{count}.0.char"))
        {
            count++;
        }

        return count;
    }

    private static string SfxForAncientKey(string ancientKey) =>
        ancientKey switch
        {
            AncientAffectionStore.NeowKey => "event:/sfx/npcs/neow/neow_welcome",
            AncientAffectionStore.NonupeipeKey => "event:/sfx/npcs/nonupeipe/nonupeipe_giggle",
            AncientAffectionStore.DarvKey => "event:/sfx/npcs/darv/darv_endeared",
            AncientAffectionStore.TanxKey => "event:/sfx/npcs/tanx/tanx_curiosity",
            _ => "",
        };

    private static string? TryGetAncientKey(AncientDialogueSet dialogueSet)
    {
        AncientDialogue? dialogue = dialogueSet.FirstVisitEverDialogue
            ?? dialogueSet.CharacterDialogues.Values.SelectMany(dialogues => dialogues).FirstOrDefault()
            ?? dialogueSet.AgnosticDialogues.FirstOrDefault();
        string? key = dialogue?.Lines.FirstOrDefault()?.LineText?.LocEntryKey;
        string? ancientKey = key?.Split('.')[0];
        return ancientKey != null && AncientAffectionStore.AncientKeys.Contains(ancientKey)
            ? ancientKey
            : null;
    }
}
