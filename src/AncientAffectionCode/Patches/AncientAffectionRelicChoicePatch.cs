using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.addons.mega_text;

namespace AncientAffection;

[HarmonyPatch]
internal static class AncientAffectionRelicChoicePatch
{
    private const int RelicChoiceAffectionGain = 5;
    private const int RedAvoidedAffectionRecoveryMin = 20;
    private const int RedAvoidedAffectionRecoveryMax = 45;
    private const int MultiRevealAffectionCap = 200;
    private static readonly MegaCrit.Sts2.Core.Logging.Logger Logger = new(MainFile.ModId, LogType.Generic);

    private static readonly FieldInfo? OnChosenField =
        AccessTools.Field(typeof(EventOption), "<OnChosen>k__BackingField");

    private static readonly FieldInfo? LayoutEventField =
        AccessTools.Field(typeof(NEventLayout), "_event");

    private static readonly List<PendingReveal> PendingReveals = new();

    [HarmonyPatch(typeof(AncientEventModel), "GenerateInitialOptionsWrapper")]
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Low)]
    private static void UpgradeInitialRelicOptions(EventModel __instance, ref IReadOnlyList<EventOption> __result)
    {
        if (__instance is not AncientEventModel ancient ||
            !TryGetAncientKey(ancient, out string ancientKey) ||
            __result.Count == 0)
        {
            return;
        }

        if (AncientAffectionMultiplayer.IsRealMultiplayer(ancient))
        {
            PendingReveals.RemoveAll(pending => ReferenceEquals(pending.Ancient, ancient));
            __result = UpgradeMultiplayerRelicOptions(ancient, ancientKey, __result);
            return;
        }

        if (ShouldDisableNeowAffectionForCustomOptions(ancient, __result))
        {
            List<EventOption> preservedOptions = __result
                .Where(option => !AncientAffectionOptionFactory.IsAffectionOption(option) &&
                                 !AncientAffectionOptionFactory.IsRedOption(option))
                .ToList();
            PendingReveals.RemoveAll(pending => ReferenceEquals(pending.Ancient, ancient));
            Logger.Info($"[Compatibility] {ancientKey}: detected custom Neow option; skipped affection option modifications. options=[{string.Join(", ", __result.Select(option => option.TextKey))}]");
            __result = preservedOptions;
            return;
        }

        AncientAffectionToast.ShowPersistent(
            new LocString("ancients", $"{ancientKey}.title").GetFormattedText(),
            AncientAffectionStore.Get(ancientKey),
            AncientAffectionStore.IsMarried(ancientKey),
            AncientStoryConversations.IsVakuuResistanceMode(ancientKey));

        List<EventOption> options = __result.ToList();
        EnsureMarriageStatusOption(ancient, ancientKey, options, allowInsert: true);
        bool redChoicesDisabled = AncientAffectionStore.RedChoicesDisabled;
        int ascensionOptionIndex = ReplaceMarriedFourthOptionWithAscension(ancient, ancientKey, options);
        List<int> redOptionIndexes = redChoicesDisabled
            ? []
            : ReplaceRedOptions(ancient, ancientKey, options, ascensionOptionIndex);
        if (redChoicesDisabled)
        {
            Logger.Info($"[RedChoice] {ancientKey}: skipped because NORED is enabled.");
        }

        List<int> relicOptionIndexes = options
            .Select((option, index) => (option, index))
            .Where(pair => pair.option.Relic != null &&
                           !pair.option.IsLocked &&
                           !redOptionIndexes.Contains(pair.index) &&
                           pair.index != ascensionOptionIndex &&
                           !AncientAffectionOptionFactory.IsAffectionOption(pair.option) &&
                           !AncientAffectionOptionFactory.IsRedOption(pair.option))
            .Select(pair => pair.index)
            .ToList();

        RegisterRedAvoidanceRecovery(ancientKey, options, redOptionIndexes);

        if (relicOptionIndexes.Count == 0)
        {
            Logger.Info($"[RelicChoice] {ancientKey}: no unlocked relic options.");
            __result = options;
            return;
        }

        ChooseAwakenedRelicOption(ancient, ancientKey, options, relicOptionIndexes);

        foreach (int index in relicOptionIndexes)
        {
            options[index].BeforeChosen += _ => GrantRelicChoiceAffection(ancientKey);
        }

        __result = options;
    }

    private static IReadOnlyList<EventOption> UpgradeMultiplayerRelicOptions(
        AncientEventModel ancient,
        string ancientKey,
        IReadOnlyList<EventOption> originalOptions)
    {
        AncientAffectionDiagnostics.EnsureMultiplayerSignatureSent();
        AncientAffectionMultiplayerOptionPlan.EnsureSnapshotSent();

        List<EventOption> options = originalOptions.ToList();
        bool isHostPlayerChoice =
            AncientAffectionMultiplayer.IsHost() &&
            AncientAffectionMultiplayer.IsLocalPlayer(ancient.Owner);
        int ascensionOptionIndex = isHostPlayerChoice
            ? ReplaceMarriedFourthOptionWithAscension(ancient, ancientKey, options)
            : -1;
        if (ascensionOptionIndex >= 0)
        {
            string mode = AncientAffectionStore.HellModeEnabled ? "hell" : "ascension";
            Logger.Info($"[MultiplayerAscensionChoice] host-only {mode} option enabled. ancient={ancientKey} player={AncientAffectionMultiplayer.StablePlayerKey(ancient.Owner)} index={ascensionOptionIndex}.");
        }

        if (!AncientAffectionStore.AffectionRelicUpgradesEnabled)
        {
            Logger.Info($"[Multiplayer] {ancientKey}: skipped relic upgrades because affection relic upgrades are disabled.");
            return options;
        }

        List<int> relicOptionIndexes = options
            .Select((option, index) => (option, index))
            .Where(pair => pair.option.Relic != null &&
                           !pair.option.IsLocked &&
                            !pair.option.IsProceed &&
                            pair.index != ascensionOptionIndex &&
                            !AncientAffectionOptionFactory.IsAffectionOption(pair.option) &&
                           !AncientAffectionOptionFactory.IsRedOption(pair.option))
            .Select(pair => pair.index)
            .ToList();

        if (relicOptionIndexes.Count == 0)
        {
            Logger.Info($"[Multiplayer] {ancientKey}: no safe relic options to upgrade.");
            return options;
        }

        ulong playerNetId = ancient.Owner?.NetId ?? AncientAffectionMultiplayer.LocalNetId();
        string playerKey = AncientAffectionMultiplayer.StablePlayerKey(ancient.Owner);
        string signature = BuildMultiplayerRelicChoiceSignature(ancientKey, options, relicOptionIndexes);
        List<AncientAffectionMultiplayerOptionPlan.EventRelicOption> planRelicOptions = relicOptionIndexes
            .Select(index => new AncientAffectionMultiplayerOptionPlan.EventRelicOption
            {
                Index = index,
                RelicCategory = options[index].Relic?.Id.Category ?? "",
                RelicEntry = options[index].Relic?.Id.Entry ?? "",
            })
            .Where(option => option.RelicCategory.Length > 0 && option.RelicEntry.Length > 0)
            .ToList();

        int upgradedCount = 0;
        if (AncientAffectionMultiplayer.IsHost())
        {
            AncientAffectionMultiplayerOptionPlan.OptionPlanRequest request =
                AncientAffectionMultiplayerOptionPlan.CreateRequest(
                    playerNetId,
                    ancientKey,
                    signature,
                    planRelicOptions,
                    AncientAffectionStore.Get(ancientKey),
                    AncientAffectionStore.IsMarried(ancientKey));
            AncientAffectionMultiplayerOptionPlan.OptionPlan plan = AncientAffectionMultiplayerOptionPlan.BuildPlan(request);
            AncientAffectionMultiplayerOptionPlan.PublishPlan(plan);
            upgradedCount = ApplyMultiplayerOptionPlan(ancient, ancientKey, options, plan);
            Logger.Info($"[MultiplayerRelicChoice] host built option plan. mode={AncientAffectionMultiplayer.NetworkMode()} ancient={ancientKey} player={playerKey} netId={playerNetId} signature={signature} replacements={plan.Replacements.Count}");
        }
        else if (AncientAffectionMultiplayerOptionPlan.TryGetPlan(playerNetId, ancientKey, signature, out AncientAffectionMultiplayerOptionPlan.OptionPlan? plan))
        {
            upgradedCount = ApplyMultiplayerOptionPlan(ancient, ancientKey, options, plan);
            Logger.Info($"[MultiplayerRelicChoice] client applied cached host option plan. mode={AncientAffectionMultiplayer.NetworkMode()} ancient={ancientKey} player={playerKey} netId={playerNetId} signature={signature} replacements={plan.Replacements.Count}");
        }
        else
        {
            AncientAffectionMultiplayerOptionPlan.OptionPlanRequest request =
                AncientAffectionMultiplayerOptionPlan.CreateRequest(
                    playerNetId,
                    ancientKey,
                    signature,
                    planRelicOptions,
                    AncientAffectionStore.Get(ancientKey),
                    AncientAffectionStore.IsMarried(ancientKey));
            AncientAffectionMultiplayerOptionPlan.RequestPlan(request);
            AncientAffectionMultiplayerOptionPlan.OptionPlan tentativePlan = AncientAffectionMultiplayerOptionPlan.BuildPlan(request);
            upgradedCount = ApplyMultiplayerOptionPlan(ancient, ancientKey, options, tentativePlan);
            Logger.Warn($"[MultiplayerRelicChoice] no host option plan yet; requested host plan and applied deterministic tentative plan for this render. mode={AncientAffectionMultiplayer.NetworkMode()} ancient={ancientKey} player={playerKey} netId={playerNetId} signature={signature} relicOptions={relicOptionIndexes.Count} tentativeReplacements={tentativePlan.Replacements.Count}");
        }

        foreach (int index in relicOptionIndexes)
        {
            options[index].BeforeChosen += _ => GrantRelicChoiceAffection(ancientKey);
        }

        Logger.Info($"[Multiplayer] {ancientKey}: applied safe relic option upgrades. player={playerKey} signature={signature} upgraded={upgradedCount}/{relicOptionIndexes.Count}.");
        return options;
    }

    private static int ApplyMultiplayerOptionPlan(
        AncientEventModel ancient,
        string ancientKey,
        List<EventOption> options,
        AncientAffectionMultiplayerOptionPlan.OptionPlan plan)
    {
        int upgradedCount = 0;
        foreach (AncientAffectionMultiplayerOptionPlan.RelicReplacementPlan replacement in plan.Replacements)
        {
            int index = replacement.Index;
            if (index < 0 || index >= options.Count)
            {
                continue;
            }

            EventOption option = options[index];
            RelicModel? original = option.Relic;
            if (original == null)
            {
                continue;
            }

            RelicModel? upgraded = ModelDb.GetByIdOrNull<RelicModel>(new ModelId(replacement.RelicCategory, replacement.RelicEntry));
            if (upgraded == null || upgraded.GetType() == original.GetType())
            {
                continue;
            }

            if (!upgraded.IsMutable)
            {
                upgraded = upgraded.ToMutable();
            }

            if (original.Owner != null)
            {
                upgraded.Owner = original.Owner;
            }

            if (!TryCreateRetargetedOption(ancient, option, upgraded, out EventOption? awakened))
            {
                Logger.Warn($"[MultiplayerRelicChoice] {ancientKey}: failed to apply host plan {original.GetType().Name} -> {upgraded.GetType().Name} at {index}.");
                continue;
            }

            options[index] = awakened!;
            upgradedCount++;
            Logger.Info($"[MultiplayerRelicChoice] {ancientKey}: applied host plan {index}: {original.GetType().Name} -> {upgraded.GetType().Name}.");
        }

        return upgradedCount;
    }

    private static bool EnsureMarriageStatusOption(
        AncientEventModel ancient,
        string ancientKey,
        List<EventOption> options,
        bool allowInsert)
    {
        EventOption? statusOption = null;
        if (AncientAffectionStore.IsMarried(ancientKey))
        {
            statusOption = AncientAffectionOptionFactory.CreateMarriageBondOption(ancient, ancientKey);
        }
        else if (AncientAffectionStore.Get(ancientKey) >= AncientAffectionStore.MarriageProposalAffection &&
                 !AncientStoryConversations.IsVakuuResistanceMode(ancientKey))
        {
            statusOption = AncientAffectionOptionFactory.CreateMarriageProposalOption(ancient, ancientKey);
        }

        if (statusOption == null ||
            options.Any(AncientAffectionOptionFactory.IsMarriageStatusOption))
        {
            return false;
        }

        int bondIndex = options.FindIndex(AncientAffectionOptionFactory.IsStandardBondOption);
        if (bondIndex >= 0)
        {
            options[bondIndex] = statusOption;
            Logger.Info($"[Marriage] {ancientKey}: replaced affection option at {bondIndex} with {statusOption.TextKey}.");
            return true;
        }

        if (!allowInsert)
        {
            return false;
        }

        int proceedIndex = options.FindIndex(option => option.IsProceed);
        int insertIndex = proceedIndex >= 0 ? proceedIndex : options.Count;
        options.Insert(insertIndex, statusOption);
        Logger.Info($"[Marriage] {ancientKey}: inserted {statusOption.TextKey} at {insertIndex}.");
        return true;
    }

    private static List<int> ReplaceRedOptions(
        AncientEventModel ancient,
        string ancientKey,
        List<EventOption> options,
        int reservedIndex)
    {
        IReadOnlyList<RedAncientRelic> redRelics = AncientAffectionOptionFactory.CreateRedRelics(ancient, ancientKey);
        if (redRelics.Count == 0)
        {
            return [];
        }

        List<int> replaceableIndexes = options
            .Select((option, index) => (option, index))
            .Where(pair => pair.index != reservedIndex &&
                           !pair.option.IsLocked &&
                           !pair.option.IsProceed &&
                           !AncientAffectionOptionFactory.IsAffectionOption(pair.option) &&
                           !AncientAffectionOptionFactory.IsRedOption(pair.option))
            .Select(pair => pair.index)
            .ToList();
        if (replaceableIndexes.Count == 0)
        {
            Logger.Info($"[RedChoice] {ancientKey}: no replaceable options.");
            return [];
        }

        int affection = AncientAffectionStore.Get(ancientKey);
        Rng rng = AncientAffectionSeededRng.For(ancient, "red_replace", BuildRedReplacementKey(affection, options, replaceableIndexes, redRelics));
        replaceableIndexes = replaceableIndexes.OrderBy(_ => rng.NextInt()).ToList();

        var replacedIndexes = new List<int>();
        foreach ((RedAncientRelic relic, int index) in redRelics.Zip(replaceableIndexes))
        {
            EventOption original = options[index];
            EventOption redOption = AncientAffectionOptionFactory.CreateRedOption(ancient, ancientKey, relic);
            RelicModel originalRelic = original.Relic ?? redOption.Relic ?? relic;
            RegisterPendingReveal(ancient, ancientKey, options, index, original, redOption, originalRelic, relic, isRed: true);
            Logger.Info($"[RedChoice] {ancientKey}: queued option {index} reveal to {relic.Id.Entry}.");
            replacedIndexes.Add(index);
        }

        return replacedIndexes;
    }

    private static int ReplaceMarriedFourthOptionWithAscension(
        AncientEventModel ancient,
        string ancientKey,
        List<EventOption> options)
    {
        const int fourthOptionIndex = 3;
        if (ancient.Owner == null ||
            ancientKey != AncientAffectionStore.NeowKey ||
            !AncientAffectionStore.IsMarried(ancientKey) ||
            options.Count <= fourthOptionIndex ||
            ancient.Owner.Relics.Any(relic => relic is RedAscension or RedHellwalk))
        {
            return -1;
        }

        EventOption original = options[fourthOptionIndex];
        if (original.IsLocked ||
            original.IsProceed ||
            AncientAffectionOptionFactory.IsAffectionOption(original) ||
            AncientAffectionOptionFactory.IsRedOption(original))
        {
            Logger.Info($"[AscensionChoice] {ancientKey}: fourth option is not replaceable. textKey={original.TextKey}");
            return -1;
        }

        Rng rng = AncientAffectionSeededRng.For(
            ancient,
            "fourth_ascension",
            $"affection={AncientAffectionStore.Get(ancientKey)};option={fourthOptionIndex}:{original.TextKey}");
        double roll = rng.NextDouble();
        bool guaranteed = AncientAffectionOptionFactory.ShouldGuaranteeNeowAscension(ancientKey);
        double chance = AncientAffectionStore.NeowAscensionChancePercent / 100d;
        if (!guaranteed && roll >= chance)
        {
            Logger.Info($"[AscensionChoice] {ancientKey}: skipped by roll {roll:0.000} >= chance {chance:0.000} at fourth option.");
            return -1;
        }

        RedAncientRelic ascension = AncientAffectionStore.HellModeEnabled
            ? (RedAncientRelic)ModelDb.Relic<RedHellwalk>().ToMutable()
            : (RedAncientRelic)ModelDb.Relic<RedAscension>().ToMutable();
        ascension.PreviewActNumber = RedAncientRelic.CurrentActNumber(ancient.Owner);
        EventOption ascensionOption = AncientAffectionOptionFactory.CreateRedOption(ancient, ancientKey, ascension);
        RelicModel originalRelic = original.Relic ?? ascension;
        RegisterPendingReveal(
            ancient,
            ancientKey,
            options,
            fourthOptionIndex,
            original,
            ascensionOption,
            originalRelic,
            ascension,
            isAscension: true);
        Logger.Info($"[AscensionChoice] {ancientKey}: queued fourth option reveal to {ascension.Id.Entry}. roll={roll:0.000}, chance={chance:0.000}, guaranteed={guaranteed}");
        return fourthOptionIndex;
    }

    private static int ChooseAwakenedRelicOption(
        AncientEventModel ancient,
        string ancientKey,
        List<EventOption> options,
        List<int> relicOptionIndexes)
    {
        if (!AncientAffectionStore.AffectionRelicUpgradesEnabled)
        {
            Logger.Info($"[RelicChoice] {ancientKey}: skipped because affection relic upgrades are disabled.");
            return 0;
        }

        int affection = AncientAffectionStore.Get(ancientKey);
        Rng rng = AncientAffectionSeededRng.For(ancient, "relic_choice", BuildRelicChoiceKey(affection, options, relicOptionIndexes));
        bool isMarried = AncientAffectionStore.IsMarried(ancientKey);
        if (!RollAwakenedChoice(affection, isMarried, rng, out int tier))
        {
            Logger.Info($"[RelicChoice] {ancientKey}: skipped. affection={affection}, relicOptions={relicOptionIndexes.Count}");
            return 0;
        }

        int desiredRevealCount = isMarried ? 1 : RollRevealCount(affection, relicOptionIndexes.Count, rng);
        Logger.Info($"[RelicChoice] {ancientKey}: roll passed. affection={affection}, tier={tier}, desiredReveals={desiredRevealCount}, relicOptions={relicOptionIndexes.Count}");

        int revealedCount = 0;
        foreach (int index in relicOptionIndexes.OrderBy(_ => rng.NextInt()))
        {
            EventOption option = options[index];
            RelicModel? original = option.Relic;
            if (original == null)
            {
                continue;
            }

            RelicModel upgraded = AncientAffectionRelicUpgrades.CreateForTier(original, tier);
            if (upgraded.GetType() == original.GetType())
            {
                Logger.Info($"[RelicChoice] {ancientKey}: no upgrade mapping for {original.GetType().Name} at tier={tier}.");
                continue;
            }

            if (!upgraded.IsMutable)
            {
                upgraded = upgraded.ToMutable();
            }

            if (original.Owner != null)
            {
                upgraded.Owner = original.Owner;
            }

            if (!TryCreateRetargetedOption(ancient, option, upgraded, out EventOption? awakened))
            {
                Logger.Warn($"[RelicChoice] {ancientKey}: failed to retarget captured relic {original.GetType().Name} -> {upgraded.GetType().Name}.");
                continue;
            }

            awakened!.BeforeChosen += _ => GrantRelicChoiceAffection(ancientKey);
            Logger.Info($"[RelicChoice] {ancientKey}: upgraded option {index}: {original.GetType().Name} -> {upgraded.GetType().Name}.");
            RegisterPendingReveal(ancient, ancientKey, options, index, option, awakened, original, upgraded);
            revealedCount++;
            if (revealedCount >= desiredRevealCount)
            {
                return revealedCount;
            }
        }

        Logger.Info($"[RelicChoice] {ancientKey}: roll passed but only {revealedCount}/{desiredRevealCount} eligible relic option(s) could be upgraded.");
        return revealedCount;
    }

    private static int ChooseMultiplayerAwakenedRelicOptions(
        AncientEventModel ancient,
        string ancientKey,
        List<EventOption> options,
        List<int> relicOptionIndexes)
    {
        int affection = AncientAffectionStore.Get(ancientKey);
        bool isMarried = AncientAffectionStore.IsMarried(ancientKey);
        Rng rng = AncientAffectionSeededRng.For(
            ancient,
            "multiplayer_relic_choice",
            BuildRelicChoiceKey(affection, options, relicOptionIndexes));
        if (!RollAwakenedChoice(affection, isMarried, rng, out int tier))
        {
            Logger.Info($"[MultiplayerRelicChoice] {ancientKey}: skipped. affection={affection}, relicOptions={relicOptionIndexes.Count}");
            return 0;
        }

        int desiredUpgradeCount = isMarried ? 1 : RollRevealCount(affection, relicOptionIndexes.Count, rng);
        int upgradedCount = 0;
        foreach (int index in relicOptionIndexes.OrderBy(_ => rng.NextInt()))
        {
            EventOption option = options[index];
            RelicModel? original = option.Relic;
            if (original == null)
            {
                continue;
            }

            RelicModel upgraded = AncientAffectionRelicUpgrades.CreateForTier(original, tier);
            if (upgraded.GetType() == original.GetType())
            {
                Logger.Info($"[MultiplayerRelicChoice] {ancientKey}: no upgrade mapping for {original.GetType().Name} at tier={tier}.");
                continue;
            }

            if (!upgraded.IsMutable)
            {
                upgraded = upgraded.ToMutable();
            }

            if (original.Owner != null)
            {
                upgraded.Owner = original.Owner;
            }

            if (!TryCreateRetargetedOption(ancient, option, upgraded, out EventOption? awakened))
            {
                Logger.Warn($"[MultiplayerRelicChoice] {ancientKey}: failed to retarget captured relic {original.GetType().Name} -> {upgraded.GetType().Name}.");
                continue;
            }

            options[index] = awakened!;
            Logger.Info($"[MultiplayerRelicChoice] {ancientKey}: upgraded option {index}: {original.GetType().Name} -> {upgraded.GetType().Name}.");
            upgradedCount++;
            if (upgradedCount >= desiredUpgradeCount)
            {
                break;
            }
        }

        return upgradedCount;
    }

    private static bool RollAwakenedChoice(int affection, bool isMarried, Rng rng, out int tier)
    {
        if (isMarried)
        {
            tier = rng.NextDouble() < 0.65 ? 2 : 1;
            return true;
        }

        if (affection >= AncientAffectionStore.MaxAffection)
        {
            tier = rng.NextDouble() < 0.65 ? 2 : 1;
            return true;
        }

        double chance = 0.07 + Math.Max(affection, 0) * 0.0093;

        if (rng.NextDouble() >= chance)
        {
            tier = 0;
            return false;
        }

        tier = 1;
        return true;
    }

    private static int RollRevealCount(int affection, int relicOptionCount, Rng rng)
    {
        int count = 1;
        double scale = Math.Clamp(Math.Max(affection, 0) / (double)MultiRevealAffectionCap, 0.0, 1.0);
        double secondChance = Lerp(0.07, 0.20, scale);
        double thirdChance = Lerp(0.005, 0.07, scale);

        if (relicOptionCount >= 2 && rng.NextDouble() < secondChance)
        {
            count = 2;
        }

        if (relicOptionCount >= 3 && rng.NextDouble() < thirdChance)
        {
            count = 3;
        }

        return Math.Min(count, relicOptionCount);
    }

    private static double Lerp(double from, double to, double scale) =>
        from + (to - from) * scale;

    private static string BuildRelicChoiceKey(int affection, List<EventOption> options, List<int> relicOptionIndexes) =>
        $"affection={affection};options={string.Join(",", relicOptionIndexes.Select(index => $"{index}:{options[index].Relic?.Id.Entry ?? "none"}"))}";

    private static string BuildMultiplayerRelicChoiceSignature(
        string ancientKey,
        List<EventOption> options,
        List<int> relicOptionIndexes)
    {
        HashSet<int> relicIndexes = relicOptionIndexes.ToHashSet();
        return $"ancient={ancientKey};options={string.Join(",", options.Select((option, index) => BuildOptionSignaturePart(index, option, relicIndexes.Contains(index))))}";
    }

    private static string BuildOptionSignaturePart(int index, EventOption option, bool isRelicChoice)
    {
        string relicId = option.Relic == null
            ? "none"
            : $"{option.Relic.Id.Category}.{option.Relic.Id.Entry}";
        return $"{index}:key={option.TextKey}:locked={option.IsLocked}:proceed={option.IsProceed}:relicChoice={isRelicChoice}:relic={relicId}";
    }

    private static string BuildRedReplacementKey(
        int affection,
        List<EventOption> options,
        List<int> replaceableIndexes,
        IReadOnlyList<RedAncientRelic> redRelics) =>
        $"affection={affection};options={string.Join(",", replaceableIndexes.Select(index => $"{index}:{options[index].TextKey}"))};red={string.Join(",", redRelics.Select(relic => relic.Id.Entry))}";

    [HarmonyPatch(typeof(NEventLayout), nameof(NEventLayout.AddOptions))]
    [HarmonyPrefix]
    private static void EnsureMarriageStatusOptionBeforeAdd(NEventLayout __instance, ref IEnumerable<EventOption> options)
    {
        if (LayoutEventField?.GetValue(__instance) is not AncientEventModel ancient ||
            !TryGetAncientKey(ancient, out string ancientKey))
        {
            return;
        }

        if (AncientAffectionMultiplayer.IsRealMultiplayer(ancient))
        {
            int removed = PendingReveals.RemoveAll(pending =>
                ReferenceEquals(pending.Ancient, ancient) &&
                !pending.IsAscension);
            bool hasHostAscensionReveal = PendingReveals.Any(pending =>
                ReferenceEquals(pending.Ancient, ancient) &&
                pending.IsAscension);
            Logger.Info($"[Multiplayer] {ancientKey}: skipped marriage option injection before AddOptions. preservedHostAscensionReveal={hasHostAscensionReveal} removedOtherReveals={removed}.");
            return;
        }

        var optionList = options.ToList();
        if (optionList.Count == 0)
        {
            options = optionList;
            return;
        }

        if (PendingReveals.Any(pending => ReferenceEquals(pending.Ancient, ancient) && pending.IsAscension))
        {
            options = optionList;
            return;
        }

        options = optionList;
        bool changed = EnsureMarriageStatusOption(ancient, ancientKey, optionList, allowInsert: false);
        if (!changed &&
            optionList.Any(option => !option.IsProceed) &&
            AncientAffectionStore.Get(ancientKey) >= AncientAffectionStore.MarriageProposalAffection)
        {
            changed = EnsureMarriageStatusOption(ancient, ancientKey, optionList, allowInsert: true);
        }

        options = optionList;
    }

    [HarmonyPatch(typeof(NEventLayout), nameof(NEventLayout.AddOptions))]
    [HarmonyPostfix]
    private static void RevealPendingRelicChoices(NEventLayout __instance)
    {
        if (PendingReveals.Count == 0 ||
            LayoutEventField?.GetValue(__instance) is not AncientEventModel ancient)
        {
            return;
        }

        List<NEventOptionButton> buttons = __instance.OptionButtons.ToList();
        List<PendingReveal> matches = PendingReveals
            .Where(pending => ReferenceEquals(pending.Ancient, ancient) &&
                              buttons.Any(button => ReferenceEquals(button.Option, pending.RevealedOption)))
            .ToList();

        bool playedRedRevealSfx = false;
        foreach (PendingReveal pending in matches)
        {
            PendingReveals.Remove(pending);
            NEventOptionButton? button = buttons.FirstOrDefault(candidate => ReferenceEquals(candidate.Option, pending.RevealedOption));
            if (button == null)
            {
                continue;
            }

            RefreshButtonVisuals(button, pending.OriginalOption);
            Callable.From(() =>
            {
                Action apply = () => ApplyRevealVisuals(pending, button);
                if (pending.IsAscension)
                {
                    AncientAffectionRelicChoiceRevealVfx.PlayAscension(button, apply);
                    return;
                }

                if (pending.IsRed)
                {
                    if (!playedRedRevealSfx)
                    {
                        AncientAffectionRedChoiceImpactVfx.PlayRevealSfx();
                        playedRedRevealSfx = true;
                    }

                    AncientAffectionRelicChoiceRevealVfx.PlayRed(button, apply);
                    return;
                }

                AncientAffectionRelicChoiceRevealVfx.Play(
                    button,
                    pending.OriginalRelic,
                    pending.UpgradedRelic,
                    apply);
            }).CallDeferred();
        }

        // Preserve already-revealed Red / Ascension button styling if SetEventState refreshes options (e.g. after giving a gift).
        foreach (NEventOptionButton button in buttons)
        {
            if (matches.Any(pending => ReferenceEquals(pending.RevealedOption, button.Option)))
            {
                continue;
            }

            if (button.Option.Relic is RedAscension)
            {
                ApplyAscensionButtonStyle(button, button.Option);
            }
            else if (AncientAffectionOptionFactory.IsRedOption(button.Option) || button.Option.Relic is RedAncientRelic)
            {
                ApplyRedButtonStyle(button, button.Option);
            }
        }
    }

    private static void RegisterPendingReveal(
        AncientEventModel ancient,
        string ancientKey,
        List<EventOption> generatedOptions,
        int index,
        EventOption originalOption,
        EventOption awakenedOption,
        RelicModel originalRelic,
        RelicModel upgradedRelic,
        bool isRed = false,
        bool isAscension = false)
    {
        PendingReveals.RemoveAll(pending => ReferenceEquals(pending.Ancient, ancient) && pending.Index == index);
        if (generatedOptions.Count > index &&
            ReferenceEquals(generatedOptions[index], originalOption))
        {
            generatedOptions[index] = awakenedOption;
        }

        PendingReveals.Add(new PendingReveal(
            ancient,
            ancientKey,
            index,
            originalOption,
            awakenedOption,
            originalRelic,
            upgradedRelic,
            isRed,
            isAscension));
    }

    private static void ApplyRevealVisuals(PendingReveal pending, NEventOptionButton button)
    {
        RefreshButtonVisuals(button, pending.RevealedOption);
        if (pending.IsAscension && pending.UpgradedRelic is RedHellwalk)
        {
            ApplyRedButtonStyle(button, pending.RevealedOption);
        }
        else if (pending.IsAscension)
        {
            ApplyAscensionButtonStyle(button, pending.RevealedOption);
        }
        else if (pending.IsRed)
        {
            ApplyRedButtonStyle(button, pending.RevealedOption);
        }

        string kind = pending.IsAscension ? "AscensionChoice" : pending.IsRed ? "RedChoice" : "RelicChoice";
        Logger.Info($"[{kind}] {pending.AncientKey}: reveal visuals applied at option {pending.Index}.");
    }

    private static void RefreshButtonVisuals(NEventOptionButton button, EventOption option)
    {
        button.Event.DynamicVars.AddTo(option.Description);
        button.Event.DynamicVars.AddTo(option.Title);

        MegaRichTextLabel? label = button.GetNodeOrNull<MegaRichTextLabel>("%Text");
        if (label != null)
        {
            string title = option.Title.GetFormattedText();
            string description = option.Description.GetFormattedText();
            label.Text = string.IsNullOrEmpty(title)
                ? description
                : $"[gold][b]{title}[/b][/gold]\n{description}";
        }

        if (button.GetNodeOrNull<TextureRect>("%RelicIcon") is { } relicIcon)
        {
            if (option.Relic != null)
            {
                relicIcon.SetTexture(option.Relic.Icon);
                relicIcon.GetNode<TextureRect>("%Outline").SetTexture(option.Relic.IconOutline);
                relicIcon.Visible = true;
            }
            else
            {
                relicIcon.Visible = false;
            }
        }
    }

    private static void ApplyRedButtonStyle(NEventOptionButton button, EventOption option)
    {
        ColorRect background = button.GetNodeOrNull<ColorRect>("AncientAffectionRedChoiceBackground") ?? new ColorRect
        {
            Name = "AncientAffectionRedChoiceBackground",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = -4,
            Color = new Color(0.42f, 0.025f, 0.035f, 0.36f),
        };
        if (background.GetParent() == null)
        {
            background.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            background.OffsetLeft = 0f;
            background.OffsetTop = 0f;
            background.OffsetRight = 0f;
            background.OffsetBottom = 0f;
            button.AddChild(background);
            button.MoveChild(background, 0);
        }

        MegaRichTextLabel? label = button.GetNodeOrNull<MegaRichTextLabel>("%Text");
        if (label != null)
        {
            string title = StripRedTags(option.Title.GetFormattedText());
            string description = option.Description.GetFormattedText();
            string text = string.IsNullOrEmpty(title)
                ? description
                : $"[b][color=#ff4a40]{title}[/color][/b]\n{description}";
            label.Text = $"[shake rate=32.0 level=4 connected=0]{text}[/shake]";
        }

        if (button.GetNodeOrNull<TextureRect>("%RelicIcon") is { } relicIcon)
        {
            relicIcon.Modulate = new Color(1f, 0.68f, 0.64f, 1f);
        }
    }

    private static void ApplyAscensionButtonStyle(NEventOptionButton button, EventOption option)
    {
        ColorRect background = button.GetNodeOrNull<ColorRect>("AncientAffectionAscensionChoiceBackground") ?? new ColorRect
        {
            Name = "AncientAffectionAscensionChoiceBackground",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = -4,
            Color = new Color(0.86f, 0.56f, 0.12f, 0.24f),
        };
        if (background.GetParent() == null)
        {
            background.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            background.OffsetLeft = 0f;
            background.OffsetTop = 0f;
            background.OffsetRight = 0f;
            background.OffsetBottom = 0f;
            button.AddChild(background);
            button.MoveChild(background, 0);
        }

        MegaRichTextLabel? label = button.GetNodeOrNull<MegaRichTextLabel>("%Text");
        if (label != null)
        {
            string title = StripRedTags(option.Title.GetFormattedText());
            string description = option.Description.GetFormattedText();
            string text = string.IsNullOrEmpty(title)
                ? description
                : $"[b][color=#ffd978]{title}[/color][/b]\n{description}";
            label.Text = $"[shake rate=18.0 level=2 connected=0]{text}[/shake]";
        }

        if (button.GetNodeOrNull<TextureRect>("%RelicIcon") is { } relicIcon)
        {
            relicIcon.Modulate = new Color(1f, 0.92f, 0.58f, 1f);
        }
    }

    private static string StripRedTags(string text) =>
        text
            .Replace("[red]", "", StringComparison.OrdinalIgnoreCase)
            .Replace("[/red]", "", StringComparison.OrdinalIgnoreCase);

    private static bool TryCreateRetargetedOption(
        EventModel eventModel,
        EventOption originalOption,
        RelicModel upgraded,
        out EventOption? awakened)
    {
        awakened = null;
        if (originalOption.Relic == null)
        {
            Logger.Warn($"[RelicChoice] failed to retarget option '{originalOption.TextKey}' to '{upgraded.GetType().Name}': originalOption.Relic was null.");
            return false;
        }

        if (OnChosenField?.GetValue(originalOption) is not Func<Task> onChosen)
        {
            Logger.Warn($"[RelicChoice] failed to retarget option '{originalOption.TextKey}' to '{upgraded.GetType().Name}': OnChosen delegate was missing.");
            return false;
        }

        if (!TryRetargetCapturedRelic(onChosen, originalOption.Relic, upgraded))
        {
            Logger.Warn($"[RelicChoice] failed to retarget option '{originalOption.TextKey}' from '{originalOption.Relic.GetType().Name}' to '{upgraded.GetType().Name}': closure RelicModel field was not found.");
            return false;
        }

        awakened = new EventOption(
                eventModel,
                onChosen,
                upgraded.Title,
                upgraded.DynamicEventDescription,
                originalOption.TextKey,
                upgraded.HoverTipsExcludingRelic)
            .WithRelic(upgraded)
            .WithOverridenHistoryName(upgraded.Title);
        return true;
    }

    private static bool TryRetargetCapturedRelic(Func<Task> onChosen, RelicModel original, RelicModel upgraded)
    {
        object? target = onChosen.Target;
        if (target == null)
        {
            return false;
        }

        bool changed = false;
        foreach (FieldInfo field in target.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (!typeof(RelicModel).IsAssignableFrom(field.FieldType))
            {
                continue;
            }

            object? value = field.GetValue(target);
            if (!ReferenceEquals(value, original))
            {
                continue;
            }

            field.SetValue(target, upgraded);
            changed = true;
        }

        return changed;
    }

    private static Task GrantRelicChoiceAffection(string ancientKey)
    {
        AncientAffectionStore.AffectionChange change =
            AncientAffectionStore.Increment(ancientKey, RelicChoiceAffectionGain);
        AncientAffectionToast.Show(
            new LocString("ancients", $"{ancientKey}.title").GetFormattedText(),
            change.Value,
            change.Delta,
            AncientAffectionStore.IsMarried(ancientKey),
            AncientStoryConversations.IsVakuuResistanceMode(ancientKey));
        return Task.CompletedTask;
    }

    private static void RegisterRedAvoidanceRecovery(
        string ancientKey,
        List<EventOption> options,
        IReadOnlyCollection<int> redOptionIndexes)
    {
        if (redOptionIndexes.Count == 0)
        {
            return;
        }

        for (int index = 0; index < options.Count; index++)
        {
            EventOption option = options[index];
            if (redOptionIndexes.Contains(index) ||
                option.IsLocked ||
                AncientAffectionOptionFactory.IsGiftOption(option) ||
                AncientAffectionOptionFactory.IsRedOption(option))
            {
                continue;
            }

            option.BeforeChosen += _ => GrantRedAvoidedAffection(ancientKey);
        }
    }

    private static Task GrantRedAvoidedAffection(string ancientKey)
    {
        int current = AncientAffectionStore.Get(ancientKey);
        if (current >= 0)
        {
            return Task.CompletedTask;
        }

        int recovery = (-current + 1) / 2;
        recovery = Math.Min(RedAvoidedAffectionRecoveryMax, Math.Max(RedAvoidedAffectionRecoveryMin, recovery));
        AncientAffectionStore.AffectionChange change = AncientAffectionStore.Increment(ancientKey, recovery);
        AncientAffectionToast.Show(
            new LocString("ancients", $"{ancientKey}.title").GetFormattedText(),
            change.Value,
            change.Delta,
            AncientAffectionStore.IsMarried(ancientKey),
            AncientStoryConversations.IsVakuuResistanceMode(ancientKey));
        Logger.Info($"[RedChoice] {ancientKey}: avoided red choice, recovered {change.Delta} affection to {change.Value}.");
        return Task.CompletedTask;
    }

    private static bool TryGetAncientKey(AncientEventModel ancient, out string ancientKey)
    {
        ancientKey = ancient switch
        {
            Neow => AncientAffectionStore.NeowKey,
            Orobas => AncientAffectionStore.OrobasKey,
            Nonupeipe => AncientAffectionStore.NonupeipeKey,
            Pael => AncientAffectionStore.PaelKey,
            Darv => AncientAffectionStore.DarvKey,
            Tezcatara => AncientAffectionStore.TezcataraKey,
            Vakuu => AncientAffectionStore.VakuuKey,
            Tanx => AncientAffectionStore.TanxKey,
            _ => "",
        };

        return ancientKey.Length > 0;
    }

    private static bool ShouldDisableNeowAffectionForCustomOptions(
        AncientEventModel ancient,
        IReadOnlyList<EventOption> options)
    {
        return ancient is Neow &&
               options.Any(option => IsCustomNeowOption(ancient, option)) &&
               !options.Any(option => IsBaseNeowOption(ancient, option));
    }

    private static bool IsCustomNeowOption(AncientEventModel ancient, EventOption option)
    {
        if (AncientAffectionOptionFactory.IsAffectionOption(option) ||
            AncientAffectionOptionFactory.IsRedOption(option))
        {
            return false;
        }

        return !IsBaseNeowOption(ancient, option);
    }

    private static bool IsBaseNeowOption(AncientEventModel ancient, EventOption option)
    {
        if (option.TextKey.StartsWith("NEOW.", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(option.TextKey, "BLITZ", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return ancient.Owner?.RunState.Modifiers.Any(modifier =>
                   string.Equals(modifier.Id.Entry, option.TextKey, StringComparison.OrdinalIgnoreCase)) == true;
    }

    private sealed record PendingReveal(
        AncientEventModel Ancient,
        string AncientKey,
        int Index,
        EventOption OriginalOption,
        EventOption RevealedOption,
        RelicModel OriginalRelic,
        RelicModel UpgradedRelic,
        bool IsRed,
        bool IsAscension);
}
