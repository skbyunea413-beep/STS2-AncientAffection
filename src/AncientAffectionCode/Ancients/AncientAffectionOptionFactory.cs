using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;

namespace AncientAffection;

internal static class AncientAffectionOptionFactory
{
    private const string OptionId = "ANCIENT_AFFECTION_BOND";
    private const string MultiplayerBondOptionId = "ANCIENT_AFFECTION_MULTIPLAYER_BOND";
    private const string MarriageProposalOptionId = "ANCIENT_AFFECTION_MARRIAGE_PROPOSAL";
    private const string MarriageBondOptionId = "ANCIENT_AFFECTION_MARRIAGE_BOND";
    private const string GiftOptionId = "ANCIENT_AFFECTION_GIFT";
    private const string RelicRewardOptionId = "ANCIENT_AFFECTION_RELICS";
    private const string RedOptionIdPrefix = "ANCIENT_AFFECTION_RED";
    private const int GiftAffectionGain = 35;
    private const int BondRelicAffectionCap = 200;
    private const int BondRelicAffectionGainMin = 12;
    private const int BondRelicAffectionGainMaxExclusive = 46;
    private const int OverflowBondRelicAffectionGainMin = 25;
    private const int OverflowBondRelicAffectionGainMaxExclusive = 91;
    private const int MultiplayerBondChoiceTimeoutSeconds = 20;
    private const int MultiplayerBondAckTimeoutSeconds = 8;

    private static readonly MegaCrit.Sts2.Core.Logging.Logger Logger = new(MainFile.ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);
    private static bool neowAscensionChosenThisSession;

    private static readonly Func<RelicModel>[] NeowRelicFactories =
    [
        () => ModelDb.Relic<ArcaneScroll>(),
        () => ModelDb.Relic<BoomingConch>(),
        () => ModelDb.Relic<GoldenPearl>(),
        () => ModelDb.Relic<LeadPaperweight>(),
        () => ModelDb.Relic<LostCoffer>(),
        () => ModelDb.Relic<NeowsTorment>(),
        () => ModelDb.Relic<NewLeaf>(),
        () => ModelDb.Relic<PreciseScissors>(),
        () => ModelDb.Relic<PhialHolster>(),
        () => ModelDb.Relic<WingedBoots>(),
        () => ModelDb.Relic<MassiveScroll>(),
        () => ModelDb.Relic<LavaRock>(),
        () => ModelDb.Relic<NeowsTalisman>(),
        () => ModelDb.Relic<NutritiousOyster>(),
        () => ModelDb.Relic<Pomander>(),
        () => ModelDb.Relic<ScrollBoxes>(),
        () => ModelDb.Relic<SmallCapsule>(),
        () => ModelDb.Relic<StoneHumidifier>(),
        () => ModelDb.Relic<CursedPearl>(),
        () => ModelDb.Relic<HeftyTablet>(),
        () => ModelDb.Relic<LargeCapsule>(),
        () => ModelDb.Relic<LeafyPoultice>(),
        () => ModelDb.Relic<PrecariousShears>(),
        () => ModelDb.Relic<SilverCrucible>(),
        () => ModelDb.Relic<NeowsBones>(),
        () => ModelDb.Relic<FishingRod>(),
        () => ModelDb.Relic<Kaleidoscope>(),
        () => ModelDb.Relic<SilkenTress>(),
#if STS2_BETA_API
        () => ModelDb.Relic<DowsingRod>(),
        () => ModelDb.Relic<NeowsSacrifice>(),
#endif
    ];

    private static readonly Func<RelicModel>[] OrobasRelicFactories =
    [
        () => ModelDb.Relic<ElectricShrymp>(),
        () => ModelDb.Relic<GlassEye>(),
        () => ModelDb.Relic<SandCastle>(),
        () => ModelDb.Relic<AlchemicalCoffer>(),
        () => ModelDb.Relic<Driftwood>(),
        () => ModelDb.Relic<RadiantPearl>(),
        () => ModelDb.Relic<PrismaticGem>(),
    ];

    private static readonly Func<RelicModel>[] NonupeipeRelicFactories =
    [
        () => ModelDb.Relic<BlessedAntler>(),
        () => ModelDb.Relic<BrilliantScarf>(),
        () => ModelDb.Relic<DelicateFrond>(),
        () => ModelDb.Relic<DiamondDiadem>(),
        () => ModelDb.Relic<FurCoat>(),
        () => ModelDb.Relic<Glitter>(),
        () => ModelDb.Relic<JewelryBox>(),
        () => ModelDb.Relic<LoomingFruit>(),
        () => ModelDb.Relic<SignetRing>(),
        () => ModelDb.Relic<BeautifulBracelet>(),
    ];

    private static readonly Func<RelicModel>[] PaelRelicFactories =
    [
        () => ModelDb.Relic<PaelsClaw>(),
        () => ModelDb.Relic<PaelsTooth>(),
        () => ModelDb.Relic<PaelsGrowth>(),
        () => ModelDb.Relic<PaelsLegion>(),
        () => ModelDb.Relic<PaelsFlesh>(),
        () => ModelDb.Relic<PaelsHorn>(),
        () => ModelDb.Relic<PaelsTears>(),
        () => ModelDb.Relic<PaelsWing>(),
        () => ModelDb.Relic<PaelsEye>(),
        () => ModelDb.Relic<PaelsBlood>(),
    ];

    private static readonly Func<RelicModel>[] DarvRelicFactories =
    [
        () => ModelDb.Relic<Astrolabe>(),
        () => ModelDb.Relic<BlackStar>(),
        () => ModelDb.Relic<CallingBell>(),
        () => ModelDb.Relic<EmptyCage>(),
        () => ModelDb.Relic<PandorasBox>(),
        () => ModelDb.Relic<RunicPyramid>(),
        () => ModelDb.Relic<SneckoEye>(),
        () => ModelDb.Relic<Ectoplasm>(),
        () => ModelDb.Relic<Sozu>(),
        () => ModelDb.Relic<PhilosophersStone>(),
        () => ModelDb.Relic<VelvetChoker>(),
        () => ModelDb.Relic<DustyTome>(),
    ];

    private static readonly Func<RelicModel>[] TezcataraRelicFactories =
    [
        () => ModelDb.Relic<NutritiousSoup>(),
        () => ModelDb.Relic<VeryHotCocoa>(),
        () => ModelDb.Relic<YummyCookie>(),
        () => ModelDb.Relic<BiiigHug>(),
        () => ModelDb.Relic<Storybook>(),
        () => ModelDb.Relic<SealOfGold>(),
        () => ModelDb.Relic<ToastyMittens>(),
        () => ModelDb.Relic<GoldenCompass>(),
        () => ModelDb.Relic<PumpkinCandle>(),
        () => ModelDb.Relic<ToyBox>(),
    ];

    private static readonly Func<RelicModel>[] VakuuRelicFactories =
    [
        () => ModelDb.Relic<BloodSoakedRose>(),
        () => ModelDb.Relic<WhisperingEarring>(),
        () => ModelDb.Relic<Fiddle>(),
        () => ModelDb.Relic<PreservedFog>(),
        () => ModelDb.Relic<SereTalon>(),
        () => ModelDb.Relic<DistinguishedCape>(),
        () => ModelDb.Relic<ChoicesParadox>(),
        () => ModelDb.Relic<MusicBox>(),
        () => ModelDb.Relic<LordsParasol>(),
        () => ModelDb.Relic<JeweledMask>(),
    ];

    private static readonly Func<RelicModel>[] TanxRelicFactories =
    [
        () => ModelDb.Relic<Claws>(),
        () => ModelDb.Relic<Crossbow>(),
        () => ModelDb.Relic<IronClub>(),
        () => ModelDb.Relic<MeatCleaver>(),
        () => ModelDb.Relic<Sai>(),
        () => ModelDb.Relic<SpikedGauntlets>(),
        () => ModelDb.Relic<TanxsWhistle>(),
        () => ModelDb.Relic<ThrowingAxe>(),
        () => ModelDb.Relic<WarHammer>(),
        () => ModelDb.Relic<TriBoomerang>(),
    ];

    private static readonly Func<RelicModel>[] AncientRelicFactories =
    [
        () => ModelDb.Relic<ArcaneScroll>(),
        () => ModelDb.Relic<BoomingConch>(),
        () => ModelDb.Relic<GoldenPearl>(),
        () => ModelDb.Relic<LeadPaperweight>(),
        () => ModelDb.Relic<LostCoffer>(),
        () => ModelDb.Relic<NeowsTorment>(),
        () => ModelDb.Relic<NewLeaf>(),
        () => ModelDb.Relic<PreciseScissors>(),
        () => ModelDb.Relic<PhialHolster>(),
        () => ModelDb.Relic<WingedBoots>(),
        () => ModelDb.Relic<MassiveScroll>(),
        () => ModelDb.Relic<LavaRock>(),
        () => ModelDb.Relic<NeowsTalisman>(),
        () => ModelDb.Relic<NutritiousOyster>(),
        () => ModelDb.Relic<Pomander>(),
        () => ModelDb.Relic<ScrollBoxes>(),
        () => ModelDb.Relic<SmallCapsule>(),
        () => ModelDb.Relic<StoneHumidifier>(),
        () => ModelDb.Relic<CursedPearl>(),
        () => ModelDb.Relic<HeftyTablet>(),
        () => ModelDb.Relic<LargeCapsule>(),
        () => ModelDb.Relic<LeafyPoultice>(),
        () => ModelDb.Relic<PrecariousShears>(),
        () => ModelDb.Relic<SilverCrucible>(),
        () => ModelDb.Relic<NeowsBones>(),
        () => ModelDb.Relic<ElectricShrymp>(),
        () => ModelDb.Relic<GlassEye>(),
        () => ModelDb.Relic<SandCastle>(),
        () => ModelDb.Relic<AlchemicalCoffer>(),
        () => ModelDb.Relic<Driftwood>(),
        () => ModelDb.Relic<RadiantPearl>(),
        () => ModelDb.Relic<PrismaticGem>(),
        () => ModelDb.Relic<BlessedAntler>(),
        () => ModelDb.Relic<BrilliantScarf>(),
        () => ModelDb.Relic<DelicateFrond>(),
        () => ModelDb.Relic<DiamondDiadem>(),
        () => ModelDb.Relic<FurCoat>(),
        () => ModelDb.Relic<Glitter>(),
        () => ModelDb.Relic<JewelryBox>(),
        () => ModelDb.Relic<LoomingFruit>(),
        () => ModelDb.Relic<SignetRing>(),
        () => ModelDb.Relic<BeautifulBracelet>(),
        () => ModelDb.Relic<PaelsClaw>(),
        () => ModelDb.Relic<PaelsTooth>(),
        () => ModelDb.Relic<PaelsGrowth>(),
        () => ModelDb.Relic<PaelsLegion>(),
        () => ModelDb.Relic<PaelsFlesh>(),
        () => ModelDb.Relic<PaelsHorn>(),
        () => ModelDb.Relic<PaelsTears>(),
        () => ModelDb.Relic<PaelsWing>(),
        () => ModelDb.Relic<PaelsEye>(),
        () => ModelDb.Relic<PaelsBlood>(),
        () => ModelDb.Relic<NutritiousSoup>(),
        () => ModelDb.Relic<VeryHotCocoa>(),
        () => ModelDb.Relic<YummyCookie>(),
        () => ModelDb.Relic<BiiigHug>(),
        () => ModelDb.Relic<Storybook>(),
        () => ModelDb.Relic<SealOfGold>(),
        () => ModelDb.Relic<ToastyMittens>(),
        () => ModelDb.Relic<GoldenCompass>(),
        () => ModelDb.Relic<PumpkinCandle>(),
        () => ModelDb.Relic<ToyBox>(),
        () => ModelDb.Relic<BloodSoakedRose>(),
        () => ModelDb.Relic<WhisperingEarring>(),
        () => ModelDb.Relic<Fiddle>(),
        () => ModelDb.Relic<PreservedFog>(),
        () => ModelDb.Relic<SereTalon>(),
        () => ModelDb.Relic<DistinguishedCape>(),
        () => ModelDb.Relic<ChoicesParadox>(),
        () => ModelDb.Relic<MusicBox>(),
        () => ModelDb.Relic<LordsParasol>(),
        () => ModelDb.Relic<JeweledMask>(),
        () => ModelDb.Relic<Claws>(),
        () => ModelDb.Relic<Crossbow>(),
        () => ModelDb.Relic<IronClub>(),
        () => ModelDb.Relic<MeatCleaver>(),
        () => ModelDb.Relic<Sai>(),
        () => ModelDb.Relic<SpikedGauntlets>(),
        () => ModelDb.Relic<TanxsWhistle>(),
        () => ModelDb.Relic<ThrowingAxe>(),
        () => ModelDb.Relic<WarHammer>(),
        () => ModelDb.Relic<TriBoomerang>(),
        () => ModelDb.Relic<FishingRod>(),
        () => ModelDb.Relic<Kaleidoscope>(),
        () => ModelDb.Relic<SilkenTress>(),
#if STS2_BETA_API
        () => ModelDb.Relic<DowsingRod>(),
        () => ModelDb.Relic<NeowsSacrifice>(),
#endif
    ];

    private static readonly Func<RedAncientRelic>[] RedRelicFactories =
    [
        () => ModelDb.Relic<RedBlame>(),
        () => ModelDb.Relic<RedTorture>(),
        () => ModelDb.Relic<RedExtortion>(),
        () => ModelDb.Relic<RedHarassment>(),
        () => ModelDb.Relic<RedDrunkenRiot>(),
        () => ModelDb.Relic<RedDesecration>(),
        () => ModelDb.Relic<RedEmbezzlement>(),
        () => ModelDb.Relic<RedContamination>(),
        () => ModelDb.Relic<RedStolenRest>(),
        () => ModelDb.Relic<RedOverload>(),
        () => ModelDb.Relic<RedShoplifting>(),
        () => ModelDb.Relic<RedDrench>(),
    ];

    private static readonly MethodInfo UpdateRunHistoryMethod =
        AccessTools.Method(typeof(AncientEventModel), "UpdateRunHistory");

    private static readonly MethodInfo SetEventFinishedMethod =
        AccessTools.Method(typeof(EventModel), "SetEventFinished");

    private static readonly MethodInfo SetEventStateMethod =
        AccessTools.Method(typeof(EventModel), "SetEventState");

    private static readonly MethodInfo? ClearAncientDialogueMethod =
        AccessTools.Method(typeof(NAncientEventLayout), "ClearDialogue");

    public static AncientAffectionOptionRule CreateRule<TAncient>(AncientAffectionDefinition<TAncient> definition)
        where TAncient : AncientEventModel =>
        new(typeof(TAncient), ancient => CreateOptions(ancient, definition))
        {
            Condition = ancient => ancient is TAncient,
        };

    private static IEnumerable<EventOption> CreateOptions<TAncient>(
        AncientEventModel ancient,
        AncientAffectionDefinition<TAncient> definition)
        where TAncient : AncientEventModel
    {
        if (ancient is not TAncient typedAncient)
        {
            yield break;
        }

        if (AncientAffectionMultiplayer.IsRealMultiplayer(typedAncient))
        {
            Logger.Info($"[Multiplayer] {definition.AncientKey}: added deterministic multiplayer affection option.");
            yield return CreateMultiplayerBondOption(typedAncient, definition);
            yield break;
        }

        if (AncientAffectionStore.IsMarried(definition.AncientKey))
        {
            if (AncientStoryConversations.HasInteractiveConversation(typedAncient, definition.AncientKey))
            {
                yield return AncientStoryConversations.CreateConversationEntryOption(
                    typedAncient,
                    definition.AncientKey,
                    isMarried: true,
                    MarriageBondTextKey(definition.AncientKey),
                    () => OnStoryConversationChosen(typedAncient, definition, isMarried: true));
                yield break;
            }

            yield return CreateMarriageBondOption(typedAncient, definition);
            yield break;
        }

        if (AncientAffectionStore.Get(definition.AncientKey) >= AncientAffectionStore.MarriageProposalAffection &&
            !AncientStoryConversations.IsVakuuResistanceMode(definition.AncientKey))
        {
            yield return CreateMarriageProposalOption(typedAncient, definition);
            yield break;
        }

        if (AncientStoryConversations.HasInteractiveConversation(typedAncient, definition.AncientKey))
        {
            yield return AncientStoryConversations.CreateConversationEntryOption(
                typedAncient,
                definition.AncientKey,
                isMarried: false,
                OptionKey(definition.AncientKey),
                () => OnStoryConversationChosen(typedAncient, definition, isMarried: false));
        }
        else
        {
            yield return new EventOption(
                typedAncient,
                () => OnBondChosen(typedAncient, definition),
                OptionKey(definition.AncientKey),
                []);
        }

        if (AncientAffectionStore.GetGiftCount(definition.AncientKey) > 0)
        {
            yield return CreateGiftOption(typedAncient, definition);
        }
    }

    private static EventOption CreateMultiplayerBondOption<TAncient>(
        TAncient ancient,
        AncientAffectionDefinition<TAncient> definition)
        where TAncient : AncientEventModel
    {
        var title = new LocString("ancients", MultiplayerBondOptionKey("title"));
        var description = new LocString("ancients", MultiplayerBondOptionKey("description"));
        return new EventOption(
                ancient,
                () => OnBondChosen(ancient, definition),
                title,
                description,
                MultiplayerBondTextKey(definition.AncientKey),
                [])
            .WithOverridenHistoryName(title);
    }

    private static EventOption CreateMarriageProposalOption<TAncient>(
        TAncient ancient,
        AncientAffectionDefinition<TAncient> definition)
        where TAncient : AncientEventModel
    {
        return CreateMarriageProposalOption(ancient, definition.AncientKey, definition.Sfx);
    }

    internal static EventOption CreateMarriageProposalOption(
        AncientEventModel ancient,
        string ancientKey)
    {
        return CreateMarriageProposalOption(ancient, ancientKey, SfxForAncientKey(ancientKey));
    }

    private static EventOption CreateMarriageProposalOption(
        AncientEventModel ancient,
        string ancientKey,
        string sfx)
    {
        var title = new LocString("ancients", MarriageProposalOptionKey(ancientKey, "title"));
        var description = new LocString("ancients", MarriageProposalOptionKey(ancientKey, "description"));
        RelicModel ring = ModelDb.Relic<MarriageRingRelic>().ToMutable();
        return new EventOption(
                ancient,
                () => OnMarriageProposalChosen(ancient, ancientKey, sfx),
                title,
                description,
                MarriageProposalTextKey(ancientKey),
                ring.HoverTipsExcludingRelic)
            .WithRelic(ring)
            .WithOverridenHistoryName(title);
    }

    private static EventOption CreateMarriageBondOption<TAncient>(
        TAncient ancient,
        AncientAffectionDefinition<TAncient> definition)
        where TAncient : AncientEventModel
    {
        return CreateMarriageBondOption(ancient, definition.AncientKey, definition.Sfx);
    }

    internal static EventOption CreateMarriageBondOption(
        AncientEventModel ancient,
        string ancientKey)
    {
        return CreateMarriageBondOption(ancient, ancientKey, SfxForAncientKey(ancientKey));
    }

    private static EventOption CreateMarriageBondOption(
        AncientEventModel ancient,
        string ancientKey,
        string sfx)
    {
        var title = new LocString("ancients", MarriageBondOptionKey(ancientKey, "title"));
        var description = new LocString("ancients", MarriageBondOptionKey(ancientKey, "description"));
        return new EventOption(
                ancient,
                () => OnMarriageBondChosen(ancient, ancientKey, sfx),
                title,
                description,
                MarriageBondTextKey(ancientKey),
                [])
            .WithOverridenHistoryName(title);
    }

    private static EventOption CreateGiftOption<TAncient>(
        TAncient ancient,
        AncientAffectionDefinition<TAncient> definition)
        where TAncient : AncientEventModel
    {
        RelicModel? giftRelic = AncientGiftRelic.CreateForAncient(definition.AncientKey)?.ToMutable();
        var title = new LocString("ancients", GiftOptionKey(definition.AncientKey, "title"));
        var description = new LocString("ancients", GiftOptionKey(definition.AncientKey, "description"));
        description.Add(new IntVar("Count", AncientAffectionStore.GetGiftCount(definition.AncientKey)));
        if (giftRelic != null)
        {
            title.Add("GiftName", giftRelic.Title);
            description.Add("GiftName", giftRelic.Title);
        }

        EventOption option = new EventOption(
                ancient,
                () => OnGiftChosen(ancient, definition),
                title,
                description,
                GiftTextKey(definition.AncientKey),
                [])
            .WithOverridenHistoryName(title);
        return giftRelic != null ? option.WithRelic(giftRelic) : option;
    }

    private static async Task OnGiftChosen<TAncient>(
        TAncient ancient,
        AncientAffectionDefinition<TAncient> definition)
        where TAncient : AncientEventModel
    {
        if (!AncientAffectionStore.ConsumeGift(definition.AncientKey, 1))
        {
            return;
        }

        RelicModel? giftRelic = AncientGiftRelic.CreateForAncient(definition.AncientKey);
        AncientAffectionStore.AffectionChange change =
            AncientAffectionStore.Increment(definition.AncientKey, GiftAffectionGain);

        var description = new LocString("ancients", GiftDoneKey(definition.AncientKey));
        description.Add(new IntVar("Affinity", change.Value));
        description.Add(new IntVar("AffinityGain", change.Delta));
        description.Add(new IntVar("Count", AncientAffectionStore.GetGiftCount(definition.AncientKey)));
        if (giftRelic != null)
        {
            description.Add("GiftName", giftRelic.Title);
        }

        List<EventOption> remainingOptions = ancient.CurrentOptions
            .Where(option => !IsGiftOption(option))
            .ToList();

        if (remainingOptions.Count > 0)
        {
            SetEventStateMethod.Invoke(ancient, [description, remainingOptions]);
        }
        else
        {
            UpdateRunHistoryMethod.Invoke(ancient, null);
            SetEventFinishedMethod.Invoke(ancient, [description]);
        }

        await ShowResolutionDialogueAsync(
            ancient,
            definition.AncientKey,
            GiftOptionId,
            change.Value,
            AncientDialogueTier.FromAncientKey(definition.AncientKey),
            definition.Sfx,
            clearExisting: true);
        AncientWaifusCompat.PlaySituationReaction(ancient, definition.AncientKey, AncientReactionTrigger.Gift);
        AncientAffectionToast.Show(
            new LocString("ancients", $"{definition.AncientKey}.title").GetFormattedText(),
            change.Value,
            change.Delta,
            AncientAffectionStore.IsMarried(definition.AncientKey),
            AncientStoryConversations.IsVakuuResistanceMode(definition.AncientKey));
    }

    private static Task OnMarriageProposalChosen<TAncient>(
        TAncient ancient,
        AncientAffectionDefinition<TAncient> definition)
        where TAncient : AncientEventModel
    {
        return OnMarriageProposalChosen(ancient, definition.AncientKey, definition.Sfx);
    }

    private static async Task OnMarriageProposalChosen(
        AncientEventModel ancient,
        string ancientKey,
        string sfx)
    {
        int affection = AncientAffectionStore.Get(ancientKey);
        Rng rng = AncientAffectionSeededRng.For(ancient, "marriage_proposal_reward", $"choice=marriage_proposal;affection={affection}");
        RelicModel reward = CreateBondRewardRelic(ancient, ancientKey, affection, rng);
        if (ancient.Owner != null)
        {
            reward.Owner = ancient.Owner;
            await RelicCmd.Obtain(reward, ancient.Owner);
        }
        AncientAffectionStore.SetMarried(ancientKey, true);

        var description = new LocString("ancients", MarriageProposalDoneKey(ancientKey));
        description.Add("Affinity", "∞");
        description.Add("Relic", reward.Title);

        UpdateRunHistoryMethod.Invoke(ancient, null);
        SetEventFinishedMethod.Invoke(ancient, [description]);
        await ShowResolutionDialogueAsync(
            ancient,
            ancientKey,
            MarriageProposalOptionId,
            affection,
            AncientAffectionStore.MarriageTier,
            sfx);
        AncientWaifusCompat.PlaySituationReaction(ancient, ancientKey, AncientReactionTrigger.Proposal);
        AncientAffectionToast.Show(
            new LocString("ancients", $"{ancientKey}.title").GetFormattedText(),
            affection,
            0,
            isMarried: true,
            isResistance: AncientStoryConversations.IsVakuuResistanceMode(ancientKey));
    }

    private static Task OnMarriageBondChosen<TAncient>(
        TAncient ancient,
        AncientAffectionDefinition<TAncient> definition)
        where TAncient : AncientEventModel
    {
        return OnMarriageBondChosen(ancient, definition.AncientKey, definition.Sfx);
    }

    private static async Task OnMarriageBondChosen(
        AncientEventModel ancient,
        string ancientKey,
        string sfx)
    {
        int affection = AncientAffectionStore.Get(ancientKey);
        Rng rng = AncientAffectionSeededRng.For(ancient, "marriage_bond_reward", $"choice=marriage_bond;affection={affection}");
        RelicModel reward = CreateBondRewardRelic(ancient, ancientKey, affection, rng);
        if (ancient.Owner != null)
        {
            reward.Owner = ancient.Owner;
            await RelicCmd.Obtain(reward, ancient.Owner);
        }

        var description = new LocString("ancients", MarriageBondDoneKey(ancientKey));
        description.Add("Affinity", "∞");
        description.Add("Relic", reward.Title);

        UpdateRunHistoryMethod.Invoke(ancient, null);
        SetEventFinishedMethod.Invoke(ancient, [description]);
        await ShowResolutionDialogueAsync(
            ancient,
            ancientKey,
            MarriageBondOptionId,
            affection,
            AncientAffectionStore.MarriageTier,
            sfx);
        AncientWaifusCompat.PlaySituationReaction(ancient, ancientKey, AncientReactionTrigger.MarriageBond);
        AncientAffectionToast.Show(
            new LocString("ancients", $"{ancientKey}.title").GetFormattedText(),
            affection,
            0,
            isMarried: true,
            isResistance: AncientStoryConversations.IsVakuuResistanceMode(ancientKey));
    }

    private static Task OnStoryConversationChosen<TAncient>(
        TAncient ancient,
        AncientAffectionDefinition<TAncient> definition,
        bool isMarried)
        where TAncient : AncientEventModel
    {
        return AncientStoryConversations.StartConversationAsync(
            ancient,
            definition.AncientKey,
            definition.Sfx,
            isMarried,
            CreateBondRewardRelic,
            evt => UpdateRunHistoryMethod.Invoke(evt, null),
            (evt, desc) => SetEventFinishedMethod.Invoke(evt, [desc]),
            (evt, desc, opts) => SetEventStateMethod.Invoke(evt, [desc, opts]));
    }

    private static async Task OnBondChosen<TAncient>(
        TAncient ancient,
        AncientAffectionDefinition<TAncient> definition)
        where TAncient : AncientEventModel
    {
        int currentAffection = AncientAffectionStore.Get(definition.AncientKey);
        bool isMultiplayer = AncientAffectionMultiplayer.IsRealMultiplayer(ancient);
        bool isAiTeammateLoopback = AncientAffectionMultiplayer.IsAiTeammateLoopback();
        if (isMultiplayer)
        {
            AncientAffectionDiagnostics.EnsureMultiplayerSignatureSent();
        }

        string playerKey = AncientAffectionMultiplayer.StablePlayerKey(ancient.Owner);
        PlayerChoiceSynchronizer? synchronizer = null;
        uint choiceId = 0;
        uint ackChoiceId = 0;
        bool canSyncChoice = false;
        if (isMultiplayer && ancient.Owner != null)
        {
            try
            {
                synchronizer = RunManager.Instance.PlayerChoiceSynchronizer;
                choiceId = synchronizer.ReserveChoiceId(ancient.Owner);
                ackChoiceId = synchronizer.ReserveChoiceId(ancient.Owner);
                canSyncChoice = true;
                Logger.Info($"[MultiplayerBond] reserved choice. mode={AncientAffectionMultiplayer.NetworkMode()} ancient={definition.AncientKey} player={playerKey} choiceId={choiceId} ackChoiceId={ackChoiceId} local={AncientAffectionMultiplayer.IsLocalPlayer(ancient.Owner)} aiLoopback={isAiTeammateLoopback}");
            }
            catch (Exception ex)
            {
                Logger.Warn($"[MultiplayerBond] failed to reserve player choice; falling back to deterministic local reward. ancient={definition.AncientKey} player={playerKey} {ex.GetType().Name}: {ex.Message}");
            }
        }
        bool canUseRemoteChoiceSync = canSyncChoice && !isAiTeammateLoopback;

        Rng rng = AncientAffectionSeededRng.For(
            ancient,
            isMultiplayer ? "multiplayer_bond" : "bond",
            isMultiplayer
                ? $"choice=bond;player={playerKey};affection={currentAffection}"
                : $"choice=bond;affection={currentAffection}");
        int gain = currentAffection >= AncientAffectionStore.MaxAffection
            ? rng.NextInt(OverflowBondRelicAffectionGainMin, OverflowBondRelicAffectionGainMaxExclusive)
            : rng.NextInt(BondRelicAffectionGainMin, BondRelicAffectionGainMaxExclusive);

        BondRewardSelection rewardSelection;
        RelicModel reward;
        if (canUseRemoteChoiceSync &&
            synchronizer != null &&
            ancient.Owner != null &&
            !AncientAffectionMultiplayer.IsLocalPlayer(ancient.Owner))
        {
            try
            {
                PlayerChoiceResult remoteChoice = await synchronizer
                    .WaitForRemoteChoice(ancient.Owner, choiceId)
                    .WaitAsync(TimeSpan.FromSeconds(MultiplayerBondChoiceTimeoutSeconds));
                if (AncientAffectionChoiceCodec.TryDecodeBondReward(remoteChoice, out AncientAffectionChoiceCodec.BondRewardPayload decoded) &&
                    decoded.AncientKey == definition.AncientKey &&
                    decoded.ChoiceOrdinal == choiceId &&
                    TryCreateBondRewardSelectionFromPayload(ancient, decoded, out BondRewardSelection decodedSelection))
                {
                    gain = decoded.AffectionGain;
                    rewardSelection = decodedSelection;
                    Logger.Info($"[MultiplayerBond] applied remote payload. mode={AncientAffectionMultiplayer.NetworkMode()} ancient={definition.AncientKey} player={playerKey} choiceId={choiceId} selected={decoded.SelectedRelicId} index={decoded.SelectedIndex} gain={gain}");
                    goto RewardReady;
                }

                Logger.Warn($"[MultiplayerBond] remote payload decode failed; falling back to deterministic local reward. ancient={definition.AncientKey} player={playerKey} choiceId={choiceId}");
            }
            catch (Exception ex)
            {
                Logger.Warn($"[MultiplayerBond] remote choice wait failed; falling back to deterministic local reward. ancient={definition.AncientKey} player={playerKey} choiceId={choiceId} {ex.GetType().Name}: {ex.Message}");
            }
        }

        rewardSelection = CreateBondRewardSelection(ancient, definition.AncientKey, currentAffection, rng, playerKey);
        reward = rewardSelection.Reward;
        if (isMultiplayer)
        {
            PlayerChoiceResult payload = AncientAffectionChoiceCodec.CreateBondReward(
                definition.AncientKey,
                rewardSelection.RewardId,
                rewardSelection.SelectedIndex,
                currentAffection,
                gain,
                canUseRemoteChoiceSync ? (int)choiceId : -1,
                playerKey,
                rewardSelection.CandidateRewardIds);
            Logger.Info($"[MultiplayerBond] encoded payload. mode={AncientAffectionMultiplayer.NetworkMode()} ancient={definition.AncientKey} player={playerKey} selected={rewardSelection.RewardId} index={rewardSelection.SelectedIndex} candidates={rewardSelection.CandidateRewardIds.Count} gain={gain}");
            if (!AncientAffectionChoiceCodec.TryDecodeBondReward(payload, out AncientAffectionChoiceCodec.BondRewardPayload decoded) ||
                decoded.AncientKey != definition.AncientKey ||
                decoded.SelectedRelicId != rewardSelection.RewardId ||
                decoded.SelectedIndex != rewardSelection.SelectedIndex ||
                decoded.AffectionBefore != currentAffection ||
                decoded.AffectionGain != gain ||
                decoded.ChoiceOrdinal != (canUseRemoteChoiceSync ? (int)choiceId : -1) ||
                decoded.PlayerKey != playerKey)
            {
                Logger.Warn($"[MultiplayerBond] encoded payload failed local decode validation. ancient={definition.AncientKey} player={playerKey}");
            }

            if (canUseRemoteChoiceSync &&
                synchronizer != null &&
                ancient.Owner != null &&
                AncientAffectionMultiplayer.IsLocalPlayer(ancient.Owner))
            {
                try
                {
                    synchronizer.SyncLocalChoice(ancient.Owner, choiceId, payload);
                    Logger.Info($"[MultiplayerBond] sent local payload. mode={AncientAffectionMultiplayer.NetworkMode()} ancient={definition.AncientKey} player={playerKey} choiceId={choiceId} ackChoiceId={ackChoiceId}");
                }
                catch (Exception ex)
                {
                    Logger.Warn($"[MultiplayerBond] failed to send local payload. ancient={definition.AncientKey} player={playerKey} choiceId={choiceId} {ex.GetType().Name}: {ex.Message}");
                }
            }
        }

RewardReady:
        reward = rewardSelection.Reward;
        if (ancient.Owner != null)
        {
            reward.Owner = ancient.Owner;
            await RelicCmd.Obtain(reward, ancient.Owner);
        }

        AncientAffectionStore.AffectionChange change =
            AncientAffectionStore.Increment(definition.AncientKey, gain);
        await SyncBondAppliedAck(
            ancient,
            definition.AncientKey,
            synchronizer,
            canUseRemoteChoiceSync,
            choiceId,
            ackChoiceId,
            playerKey,
            rewardSelection.RewardId,
            change.Value);
        var description = new LocString("ancients", DoneKey(definition.AncientKey));
        description.Add(new IntVar("Affinity", change.Value));
        description.Add(new IntVar("AffinityGain", change.Delta));
        description.Add("Relic", reward.Title);

        UpdateRunHistoryMethod.Invoke(ancient, null);
        SetEventFinishedMethod.Invoke(ancient, [description]);
        await ShowResolutionDialogueAsync(
            ancient,
            definition.AncientKey,
            OptionId,
            change.Value,
            AncientDialogueTier.FromAffection(change.Value),
            definition.Sfx);
        AncientWaifusCompat.PlaySituationReaction(ancient, definition.AncientKey, AncientReactionTrigger.Affection);
        AncientAffectionToast.Show(
            new LocString("ancients", $"{definition.AncientKey}.title").GetFormattedText(),
            change.Value,
            change.Delta,
            AncientAffectionStore.IsMarried(definition.AncientKey),
            AncientStoryConversations.IsVakuuResistanceMode(definition.AncientKey));
    }

    private static async Task ShowResolutionDialogueAsync(
        AncientEventModel ancient,
        string ancientKey,
        string optionId,
        int affection,
        int tier,
        string sfx,
        bool clearExisting = false)
    {
        int variantCount = CountResolutionDialogueVariants(ancientKey, optionId, tier);
        if (variantCount <= 0)
        {
            Logger.Warn($"[ResolutionDialogue] no dialogue variants: ancient={ancientKey}, option={optionId}, tier={tier}.");
            return;
        }

        Rng rng = AncientAffectionSeededRng.ForDialogue(
            ancientKey,
            affection,
            tier,
            $"resolution:{optionId}");
        int variant = rng.NextInt(0, variantCount);

        // SetEventFinished synchronously requests the vanilla event-state refresh.
        // Yield once so its dialogue clear and Proceed option setup finish before
        // adding the optional post-resolution dialogue sequence.
        await Task.Yield();
        if (ancient.Node is not NAncientEventLayout layout)
        {
            Logger.Warn($"[ResolutionDialogue] ancient layout unavailable: ancient={ancientKey}, option={optionId}.");
            return;
        }

        if (clearExisting)
        {
            ClearAncientDialogueMethod?.Invoke(layout, null);
        }

        string baseKey = $"{ancientKey}.pages.DONE.{optionId}.dialogue.{tier}.{variant}.ancient";
        List<string> lineKeys = AncientDialogueTier.CollectSequentialKeys(baseKey);
        var lines = new List<AncientDialogueLine>(lineKeys.Count);
        for (int i = 0; i < lineKeys.Count; i++)
        {
            bool isLast = i == lineKeys.Count - 1;
            lines.Add(new AncientDialogueLine(i == 0 ? sfx : "")
            {
                LineText = new LocString("ancients", lineKeys[i]),
                NextButtonText = isLast
                    ? null
                    : new LocString("ancients", $"{ancientKey}.pages.DONE.ANCIENT_AFFECTION_BOND.dialogue.next"),
                Speaker = AncientDialogueSpeaker.Ancient,
            });
        }

        if (lines.Count > 1)
        {
            AncientStoryConversations.RestoreMultiLineLayoutState(layout);
        }

        layout.SetDialogue(lines);
        layout.OnSetupComplete();
        Logger.Info($"[ResolutionDialogue] shown: ancient={ancientKey}, option={optionId}, tier={tier}, variant={variant}/{variantCount}, lines={lines.Count}.");
    }

    private static int CountResolutionDialogueVariants(string ancientKey, string optionId, int tier)
    {
        int count = 0;
        while (LocString.Exists(
            "ancients",
            $"{ancientKey}.pages.DONE.{optionId}.dialogue.{tier}.{count}.ancient"))
        {
            count++;
        }

        return count;
    }

    private static async Task SyncBondAppliedAck(
        AncientEventModel ancient,
        string ancientKey,
        PlayerChoiceSynchronizer? synchronizer,
        bool canSyncChoice,
        uint choiceId,
        uint ackChoiceId,
        string playerKey,
        ModelId selectedRelicId,
        int affectionAfter)
    {
        if (!canSyncChoice || synchronizer == null || ancient.Owner == null)
        {
            return;
        }

        PlayerChoiceResult ack = AncientAffectionChoiceCodec.CreateBondAppliedAck(
            ancientKey,
            (int)choiceId,
            playerKey,
            selectedRelicId,
            affectionAfter);

        if (AncientAffectionMultiplayer.IsLocalPlayer(ancient.Owner))
        {
            try
            {
                synchronizer.SyncLocalChoice(ancient.Owner, ackChoiceId, ack);
                Logger.Info($"[MultiplayerBond] sent applied ack. mode={AncientAffectionMultiplayer.NetworkMode()} ancient={ancientKey} player={playerKey} choiceId={choiceId} ackChoiceId={ackChoiceId} selected={selectedRelicId} affectionAfter={affectionAfter}");
            }
            catch (Exception ex)
            {
                Logger.Warn($"[MultiplayerBond] failed to send applied ack. ancient={ancientKey} player={playerKey} choiceId={choiceId} ackChoiceId={ackChoiceId} {ex.GetType().Name}: {ex.Message}");
            }

            return;
        }

        try
        {
            PlayerChoiceResult remoteAck = await synchronizer
                .WaitForRemoteChoice(ancient.Owner, ackChoiceId)
                .WaitAsync(TimeSpan.FromSeconds(MultiplayerBondAckTimeoutSeconds));
            if (AncientAffectionChoiceCodec.TryDecodeBondAppliedAck(remoteAck, out AncientAffectionChoiceCodec.BondAppliedAckPayload decoded) &&
                decoded.AncientKey == ancientKey &&
                decoded.ChoiceOrdinal == choiceId &&
                decoded.SelectedRelicId == selectedRelicId)
            {
                Logger.Info($"[MultiplayerBond] received applied ack. mode={AncientAffectionMultiplayer.NetworkMode()} ancient={ancientKey} player={playerKey} choiceId={choiceId} ackChoiceId={ackChoiceId} selected={decoded.SelectedRelicId} affectionAfter={decoded.AffectionAfter}");
                return;
            }

            Logger.Warn($"[MultiplayerBond] applied ack decode mismatch. ancient={ancientKey} player={playerKey} choiceId={choiceId} ackChoiceId={ackChoiceId}");
        }
        catch (Exception ex)
        {
            Logger.Warn($"[MultiplayerBond] applied ack wait failed. ancient={ancientKey} player={playerKey} choiceId={choiceId} ackChoiceId={ackChoiceId} {ex.GetType().Name}: {ex.Message}");
        }
    }

    internal static EventOption CreateRedOption(
        AncientEventModel ancient,
        string ancientKey,
        RedAncientRelic relic)
    {
        RedAncientRelic displayRelic = relic.IsMutable ? relic : (RedAncientRelic)relic.ToMutable();
        displayRelic.PreviewActNumber = relic.PreviewActNumber;
        if (ancient.Owner != null)
        {
            displayRelic.Owner = ancient.Owner;
        }

        string key = RedOptionKey(displayRelic);
        var title = new LocString("ancients", $"{key}.title");
        LocString description = new("ancients", $"{key}.description");
        displayRelic.DynamicVars.AddTo(description);

        return new EventOption(
                ancient,
                () => OnRedChosen(ancient, ancientKey, displayRelic),
                title,
                description,
                key,
                displayRelic.HoverTipsExcludingRelic)
            .WithRelic(displayRelic)
            .WithOverridenHistoryName(title);
    }

    internal static bool ShouldGuaranteeNeowAscension(string ancientKey) =>
        ancientKey == AncientAffectionStore.NeowKey && neowAscensionChosenThisSession;

    private static async Task OnRedChosen(
        AncientEventModel ancient,
        string ancientKey,
        RedAncientRelic relic)
    {
        if (ancient.Owner == null)
        {
            return;
        }

        await AncientAffectionRedChoiceImpactVfx.PlayChosenImpact(ancient.Owner);
        await RelicCmd.Obtain(relic, ancient.Owner);
        if (ancientKey == AncientAffectionStore.NeowKey && relic is RedAscension)
        {
            neowAscensionChosenThisSession = true;
        }

        bool isMarried = AncientAffectionStore.IsMarried(ancientKey);
        AncientAffectionStore.AffectionChange change = new(
            AncientAffectionStore.Get(ancientKey),
            AncientAffectionStore.Get(ancientKey),
            0);

        bool useMarriedDone = isMarried && relic is not RedAscension;
        var description = new LocString("ancients", useMarriedDone ? RedMarriedDoneKey() : $"{RedOptionKey(relic)}.done");
        description.Add(new IntVar("Affinity", change.Value));
        description.Add(new IntVar("AffinityLoss", -change.Delta));
        description.Add("Relic", relic.Title);

        UpdateRunHistoryMethod.Invoke(ancient, null);
        SetEventFinishedMethod.Invoke(ancient, [description]);
        bool isAscension = relic is RedAscension;
        AncientWaifusCompat.PlaySituationReaction(ancient, ancientKey, AncientReactionTrigger.RedChoice);
        AncientAffectionToast.Show(
            new LocString("ancients", $"{ancientKey}.title").GetFormattedText(),
            change.Value,
            change.Delta,
            isMarried,
            AncientStoryConversations.IsVakuuResistanceMode(ancientKey));
    }

    internal static IReadOnlyList<RedAncientRelic> CreateRedRelics(AncientEventModel ancient, string ancientKey)
    {
        if (ancient.Owner == null)
        {
            return [];
        }

        int affection = AncientAffectionStore.Get(ancientKey);
        int tier = AncientDialogueTier.FromAncientKey(ancientKey);
        int count = RedOptionCount(tier, AncientAffectionSeededRng.For(ancient, "red_options", $"affection={affection}"));
        if (count <= 0)
        {
            return [];
        }

        List<RedAncientRelic> candidates = RedRelicFactories
            .Select(factory => factory())
            .Where(relic =>
                ancient.Owner.Relics.All(owned => owned.Id != relic.Id) &&
                relic.CanAppear(ancient.Owner))
            .ToList();
        foreach (RedAncientRelic candidate in candidates)
        {
            candidate.PreviewActNumber = RedAncientRelic.CurrentActNumber(ancient.Owner);
        }

        SortRelics(candidates);
        Rng rng = AncientAffectionSeededRng.For(ancient, "red_relics", $"affection={affection};count={count}");
        var selected = new List<RedAncientRelic>();
        while (selected.Count < count && candidates.Count > 0)
        {
            RedAncientRelic relic = rng.NextItem(candidates) ?? candidates[0];
            relic.ConfigureForChoice(
                ancient.Owner,
                AncientAffectionSeededRng.For(ancient, "red_reward", $"{relic.Id.Entry}:affection={affection}"),
                ancientKey);
            selected.Add(relic);
            candidates.Remove(relic);
        }

        return selected;
    }

    private static int RedOptionCount(int tier, Rng rng) =>
        tier switch
        {
            <= -2 => 3,
            -1 => 2,
            0 => rng.NextDouble() < 0.60 ? 1 : 0,
            1 => rng.NextDouble() < 0.25 ? 1 : 0,
            2 => rng.NextDouble() < 0.06 ? 1 : 0,
            3 => rng.NextDouble() < 0.01 ? 1 : 0,
            AncientAffectionStore.MarriageTier => rng.NextDouble() < 0.30 ? 1 : 0,
            _ => 0,
        };

    private static EventOption CreateRelicRewardOption<TAncient>(
        TAncient ancient,
        AncientAffectionDefinition<TAncient> definition,
        IReadOnlyList<RelicModel> relics)
        where TAncient : AncientEventModel
    {
        var title = ancient.GetOptionTitle(RelicRewardOptionKey(definition.AncientKey))!;
        var description = ancient.GetOptionDescription(RelicRewardOptionKey(definition.AncientKey))!;
        description.Add("Relic1", relics[0].Title);
        description.Add("Relic2", relics.Count > 1 ? relics[1].Title : relics[0].Title);

        IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> hoverTips =
            relics.SelectMany(relic => relic.HoverTipsExcludingRelic);

        return new EventOption(
                ancient,
                () => OnRelicRewardChosen(ancient, definition, relics),
                title,
                description,
                RelicRewardOptionKey(definition.AncientKey),
                hoverTips)
            .WithRelic(relics[0])
            .WithOverridenHistoryName(title);
    }

    private static async Task OnRelicRewardChosen<TAncient>(
        TAncient ancient,
        AncientAffectionDefinition<TAncient> definition,
        IReadOnlyList<RelicModel> relics)
        where TAncient : AncientEventModel
    {
        if (ancient.Owner == null)
        {
            return;
        }

        foreach (RelicModel relic in relics)
        {
            relic.Owner = ancient.Owner;
            await RelicCmd.Obtain(relic, ancient.Owner);
        }

        var description = new LocString("ancients", RelicRewardDoneKey(definition.AncientKey));
        description.Add("Relic1", relics[0].Title);
        description.Add("Relic2", relics.Count > 1 ? relics[1].Title : relics[0].Title);

        UpdateRunHistoryMethod.Invoke(ancient, null);
        SetEventFinishedMethod.Invoke(ancient, [description]);
    }

    private static IReadOnlyList<RelicModel> CreateRewardRelics(AncientEventModel ancient)
    {
        List<RelicModel> candidates = AncientRelicFactories
            .Select(factory => factory())
            .Where(relic =>
                ancient.Owner == null ||
                (relic.IsAllowed(ancient.Owner.RunState) &&
                 AncientAffectionRelicRewardPicker.IsCompatibleWithPlayer(relic, ancient.Owner) &&
                 ancient.Owner.Relics.All(owned => owned.Id != relic.Id)))
            .GroupBy(relic => relic.Id)
            .Select(group => group.First())
            .ToList();
        SortRelics(candidates);

        if (candidates.Count == 0)
        {
            candidates.Add(ModelDb.Relic<Circlet>());
        }

        var selected = new List<RelicModel>();
        var selectedRelicIds = ancient.Owner?.Relics.Select(relic => relic.Id).ToHashSet() ?? [];
        while (selected.Count < 2 && candidates.Count > 0)
        {
            Rng rng = AncientAffectionSeededRng.For(ancient, "legacy_relic_reward", $"selected={selected.Count}");
            RelicModel candidate = rng.NextItem(candidates) ?? candidates[0];

            RelicModel relic = AncientAffectionStore.AffectionRelicUpgradesEnabled
                ? AncientAffectionRelicUpgrades.CreateForAffection(ancient.Id.Entry, candidate)
                : candidate;
            if (!selectedRelicIds.Add(relic.Id))
            {
                candidates.RemoveAll(other => other.Id == candidate.Id);
                continue;
            }

            selected.Add(PrepareRewardRelic(relic, ancient.Owner));
            candidates.RemoveAll(other => other.Id == candidate.Id);
        }

        while (selected.Count < 2)
        {
            selected.Add(PrepareRewardRelic(ModelDb.Relic<Circlet>(), ancient.Owner));
        }

        return selected;
    }

    private static RelicModel CreateBondRewardRelic(AncientEventModel ancient, string ancientKey, int affection, Rng rng) =>
        CreateBondRewardSelection(
            ancient,
            ancientKey,
            affection,
            rng,
            AncientAffectionMultiplayer.StablePlayerKey(ancient.Owner)).Reward;

    private static BondRewardSelection CreateBondRewardSelection(
        AncientEventModel ancient,
        string ancientKey,
        int affection,
        Rng rng,
        string playerKey)
    {
        List<RelicModel> candidates = GetRelicFactoriesForAncient(ancientKey)
            .Select(factory => factory())
            .Where(relic =>
                ancient.Owner == null ||
                (relic.IsAllowed(ancient.Owner.RunState) &&
                 AncientAffectionRelicRewardPicker.IsCompatibleWithPlayer(relic, ancient.Owner) &&
                 ancient.Owner.Relics.All(owned => owned.Id != relic.Id)))
            .GroupBy(relic => relic.Id)
            .Select(group => group.First())
            .ToList();
        SortRelics(candidates);

        int tier = AncientAffectionStore.AffectionRelicUpgradesEnabled
            ? RollBondRewardTier(affection, rng)
            : 0;
        List<RelicRewardCandidate> rewardCandidates = CreateAvailableRewardCandidates(candidates, ancient.Owner, tier);
        if (rewardCandidates.Count == 0 && tier > 0)
        {
            rewardCandidates = CreateAvailableRewardCandidates(candidates, ancient.Owner, 0);
        }

        if (rewardCandidates.Count == 0)
        {
            RelicModel circlet = ModelDb.Relic<Circlet>();
            rewardCandidates.Add(new RelicRewardCandidate(circlet, circlet, 0));
        }

        SortRewardCandidates(rewardCandidates);
        int selectedIndex = rng.NextInt(rewardCandidates.Count);
        RelicRewardCandidate selected = rewardCandidates[selectedIndex];
        List<ModelId> candidateRewardIds = rewardCandidates
            .Select(candidate => CanonicalModelId(candidate.Reward))
            .ToList();
        ModelId rewardId = CanonicalModelId(selected.Reward);
        Logger.Info($"Bond relic reward selected: ancient={ancientKey}, player={playerKey}, affection={affection}, candidates={rewardCandidates.Count}, selectedIndex={selectedIndex}, tier={selected.Tier}, original={selected.Original.Id.Entry}, reward={selected.Reward.Id.Entry}");
        return new BondRewardSelection(
            PrepareRewardRelic(selected.Reward, ancient.Owner),
            rewardId,
            selectedIndex,
            selected.Tier,
            candidateRewardIds);
    }

    private static List<RelicRewardCandidate> CreateAvailableRewardCandidates(IEnumerable<RelicModel> originals, Player? owner, int tier) =>
        originals
            .Select(original =>
            {
                RelicModel reward = AncientAffectionStore.AffectionRelicUpgradesEnabled
                    ? AncientAffectionRelicUpgrades.CreateForTier(original, tier)
                    : original;
                return new RelicRewardCandidate(original, reward, tier);
            })
            .Where(candidate => owner == null || owner.Relics.All(owned => owned.Id != candidate.Reward.Id))
            .ToList();

    private static bool TryCreateBondRewardSelectionFromPayload(
        AncientEventModel ancient,
        AncientAffectionChoiceCodec.BondRewardPayload payload,
        out BondRewardSelection selection)
    {
        selection = null!;
        RelicModel? reward = ModelDb.GetByIdOrNull<RelicModel>(payload.SelectedRelicId);
        if (reward == null)
        {
            Logger.Warn($"[MultiplayerBond] payload relic is unknown: {payload.SelectedRelicId}");
            return false;
        }

        selection = new BondRewardSelection(
            PrepareRewardRelic(reward, ancient.Owner),
            payload.SelectedRelicId,
            payload.SelectedIndex,
            0,
            payload.CandidateRelicIds);
        return true;
    }

    private static void SortRelics<T>(List<T> relics)
        where T : RelicModel =>
        relics.Sort((left, right) => string.CompareOrdinal(left.Id.Entry, right.Id.Entry));

    private static void SortRewardCandidates(List<RelicRewardCandidate> candidates) =>
        candidates.Sort((left, right) => CanonicalModelId(left.Reward).CompareTo(CanonicalModelId(right.Reward)));

    private static ModelId CanonicalModelId(RelicModel relic) =>
        relic.CanonicalInstance?.Id ?? relic.Id;

    private sealed record RelicRewardCandidate(RelicModel Original, RelicModel Reward, int Tier);

    private sealed record BondRewardSelection(
        RelicModel Reward,
        ModelId RewardId,
        int SelectedIndex,
        int Tier,
        IReadOnlyList<ModelId> CandidateRewardIds);

    private static RelicModel PrepareRewardRelic(RelicModel relic, Player? owner)
    {
        if (!relic.IsMutable)
        {
            relic = relic.ToMutable();
        }

        if (owner != null)
        {
            relic.Owner = owner;
            if (relic is DustyTome { AncientCard: null } dustyTome)
            {
                dustyTome.SetupForPlayer(owner);
            }
        }

        return relic;
    }

    private static IReadOnlyList<Func<RelicModel>> GetRelicFactoriesForAncient(string ancientKey) =>
        ancientKey switch
        {
            AncientAffectionStore.NeowKey => NeowRelicFactories,
            AncientAffectionStore.OrobasKey => OrobasRelicFactories,
            AncientAffectionStore.NonupeipeKey => NonupeipeRelicFactories,
            AncientAffectionStore.PaelKey => PaelRelicFactories,
            AncientAffectionStore.DarvKey => DarvRelicFactories,
            AncientAffectionStore.TezcataraKey => TezcataraRelicFactories,
            AncientAffectionStore.VakuuKey => VakuuRelicFactories,
            AncientAffectionStore.TanxKey => TanxRelicFactories,
            _ => AncientRelicFactories,
        };

    private static int RollBondRewardTier(int affection, Rng rng)
    {
        double scale = Math.Clamp(Math.Max(affection, 0) / (double)BondRelicAffectionCap, 0.0, 1.0);
        double devotedChance = Lerp(0.07, 0.45, scale);
        double belovedChance = Lerp(0.01, 0.20, scale);
        double roll = rng.NextDouble();

        if (roll < belovedChance)
        {
            return 2;
        }

        if (roll < belovedChance + devotedChance)
        {
            return 1;
        }

        return 0;
    }

    private static double Lerp(double from, double to, double scale) =>
        from + (to - from) * scale;

    private static string SfxForAncientKey(string ancientKey) =>
        ancientKey switch
        {
            AncientAffectionStore.NeowKey => "event:/sfx/npcs/neow/neow_welcome",
            AncientAffectionStore.NonupeipeKey => "event:/sfx/npcs/nonupeipe/nonupeipe_giggle",
            AncientAffectionStore.DarvKey => "event:/sfx/npcs/darv/darv_endeared",
            AncientAffectionStore.TanxKey => "event:/sfx/npcs/tanx/tanx_curiosity",
            _ => "",
        };

    private static string OptionKey(string ancientKey) =>
        $"{ancientKey}.pages.INITIAL.options.{OptionId}";

    private static string MultiplayerBondOptionKey(string suffix) =>
        $"pages.INITIAL.options.{MultiplayerBondOptionId}.{suffix}";

    private static string MultiplayerBondTextKey(string ancientKey) =>
        $"{ancientKey}.pages.INITIAL.options.{MultiplayerBondOptionId}";

    private static string DoneKey(string ancientKey) =>
        $"{ancientKey}.pages.DONE.{OptionId}.description";

    private static string MarriageProposalOptionKey(string ancientKey, string? suffix = null) =>
        $"pages.INITIAL.options.{MarriageProposalOptionId}{(suffix == null ? "" : $".{suffix}")}";

    private static string MarriageProposalTextKey(string ancientKey) =>
        $"{ancientKey}.pages.INITIAL.options.{MarriageProposalOptionId}";

    private static string MarriageProposalDoneKey(string ancientKey) =>
        $"pages.DONE.{MarriageProposalOptionId}.description";

    private static string MarriageBondOptionKey(string ancientKey, string? suffix = null) =>
        $"pages.INITIAL.options.{MarriageBondOptionId}{(suffix == null ? "" : $".{suffix}")}";

    private static string MarriageBondTextKey(string ancientKey) =>
        $"{ancientKey}.pages.INITIAL.options.{MarriageBondOptionId}";

    private static string MarriageBondDoneKey(string ancientKey) =>
        $"pages.DONE.{MarriageBondOptionId}.description";

    private static string RelicRewardOptionKey(string ancientKey) =>
        $"{ancientKey}.pages.INITIAL.options.{RelicRewardOptionId}";

    private static string RelicRewardDoneKey(string ancientKey) =>
        $"{ancientKey}.pages.DONE.{RelicRewardOptionId}.description";

    private static string RedMarriedDoneKey() =>
        $"{RedOptionIdPrefix}.married_done";

    private static string GiftOptionKey(string ancientKey, string suffix) =>
        $"pages.INITIAL.options.{GiftOptionId}.{suffix}";

    private static string GiftTextKey(string ancientKey) =>
        $"{ancientKey}.pages.INITIAL.options.{GiftOptionId}";

    private static string GiftDoneKey(string ancientKey) =>
        $"pages.DONE.{GiftOptionId}.description";

    internal static bool IsRedOption(EventOption option) =>
        option.TextKey.StartsWith(RedOptionIdPrefix, StringComparison.OrdinalIgnoreCase);

    internal static bool IsGiftOption(EventOption option) =>
        option.TextKey.Contains(GiftOptionId, StringComparison.OrdinalIgnoreCase);

    internal static bool IsAffectionOption(EventOption option) =>
        option.TextKey.Contains(OptionId, StringComparison.OrdinalIgnoreCase) ||
        option.TextKey.Contains(MultiplayerBondOptionId, StringComparison.OrdinalIgnoreCase) ||
        option.TextKey.Contains(MarriageProposalOptionId, StringComparison.OrdinalIgnoreCase) ||
        option.TextKey.Contains(MarriageBondOptionId, StringComparison.OrdinalIgnoreCase) ||
        option.TextKey.Contains(GiftOptionId, StringComparison.OrdinalIgnoreCase);

    internal static bool IsStandardBondOption(EventOption option) =>
        option.TextKey.Contains(OptionId, StringComparison.OrdinalIgnoreCase) &&
        !option.TextKey.Contains(MarriageProposalOptionId, StringComparison.OrdinalIgnoreCase) &&
        !option.TextKey.Contains(MarriageBondOptionId, StringComparison.OrdinalIgnoreCase);

    internal static bool IsMarriageStatusOption(EventOption option) =>
        option.TextKey.Contains(MarriageProposalOptionId, StringComparison.OrdinalIgnoreCase) ||
        option.TextKey.Contains(MarriageBondOptionId, StringComparison.OrdinalIgnoreCase);

    private static string RedOptionKey(RedAncientRelic relic) =>
        $"{RedOptionIdPrefix}.{relic.GetType().Name}";
}
