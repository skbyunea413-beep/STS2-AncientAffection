using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.Rewards;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;

namespace AncientAffection;

public abstract class ImprovedDistinguishedCape : AncientAffectionRelic
{
    private const string CursesKey = "Curses";

    public override Type OriginalRelicType => typeof(DistinguishedCape);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Curses { get; }
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromCardWithCardHoverTips<Apparition>();
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar(CursesKey, Curses), new CardsVar(3)];

    public override async Task AfterObtained()
    {
        if (DynamicVars[CursesKey].IntValue > 0)
        {
            List<CardModel> availableCurses = ModelDb.CardPool<CurseCardPool>()
                .GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)
                .Where(c => c.CanBeGeneratedByModifiers)
                .OrderBy(c => c.Id)
                .ToList();
            List<CardPileAddResult> curseResults = [];
            for (int i = 0; i < DynamicVars[CursesKey].IntValue && availableCurses.Count > 0; i++)
            {
#if STS2_114_API
                CardModel cardModel = Owner.PlayerRng.NonCombatGeneration.NextItem(availableCurses) ?? availableCurses[0];
#else
                CardModel cardModel = Owner.RunState.Rng.Niche.NextItem(availableCurses) ?? availableCurses[0];
#endif
                availableCurses.Remove(cardModel);
                CardModel card = Owner.RunState.CreateCard(cardModel, Owner);
                curseResults.Add(await CardPileCmd.Add(card, PileType.Deck));
            }
            CardCmd.PreviewCardPileAdd(curseResults, 2f);
            await Cmd.Wait(0.75f);
        }

        List<CardPileAddResult> results = [];
        for (int i = 0; i < DynamicVars.Cards.IntValue; i++)
        {
            CardModel card = Owner.RunState.CreateCard<Apparition>(Owner);
            results.Add(await CardPileCmd.Add(card, PileType.Deck));
        }
        CardCmd.PreviewCardPileAdd(results, 2f);
    }
}

public sealed class KindlyDistinguishedCape : ImprovedDistinguishedCape { public override int AffectionTier => 1; protected override decimal Curses => 1; }
public sealed class DevotedDistinguishedCape : ImprovedDistinguishedCape { public override int AffectionTier => 2; protected override decimal Curses => 1; }
public sealed class BelovedDistinguishedCape : ImprovedDistinguishedCape { public override int AffectionTier => 3; protected override decimal Curses => 0; }

public abstract class ImprovedSereTalon : AncientAffectionRelic
{
    private const string WishesKey = "Wishes";

    public override Type OriginalRelicType => typeof(SereTalon);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal HpLoss { get; }
    protected abstract decimal Wishes { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new HpLossVar(HpLoss), new DynamicVar(WishesKey, Wishes)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromCardWithCardHoverTips<Wish>();

    public override async Task AfterObtained()
    {
        if (DynamicVars.HpLoss.BaseValue > 0)
        {
#if STS2_114_API
            await CreatureCmd.LoseMaxHp(new ThrowingPlayerChoiceContext(), Owner.Creature, DynamicVars.HpLoss.BaseValue, cardSource: null);
#else
            await CreatureCmd.LoseMaxHp(new ThrowingPlayerChoiceContext(), Owner.Creature, DynamicVars.HpLoss.BaseValue, isFromCard: false);
#endif
        }

        List<CardPileAddResult> wishResults = [];
        for (int i = 0; i < DynamicVars[WishesKey].IntValue; i++)
        {
            CardModel card = Owner.RunState.CreateCard(ModelDb.Card<Wish>(), Owner);
            wishResults.Add(await CardPileCmd.Add(card, PileType.Deck));
        }
        CardCmd.PreviewCardPileAdd(wishResults, 2f);
        await Cmd.Wait(0.75f);
    }
}

public sealed class KindlySereTalon : ImprovedSereTalon { public override int AffectionTier => 1; protected override decimal HpLoss => 6; protected override decimal Wishes => 3; }
public sealed class DevotedSereTalon : ImprovedSereTalon { public override int AffectionTier => 2; protected override decimal HpLoss => 3; protected override decimal Wishes => 4; }
public sealed class BelovedSereTalon : ImprovedSereTalon { public override int AffectionTier => 3; protected override decimal HpLoss => 0; protected override decimal Wishes => 5; }

public abstract class ImprovedScrollBoxes : AncientAffectionRelic
{
    private const int ClawBundleChancePercent = 1;

    public override Type OriginalRelicType => typeof(ScrollBoxes);
    public override bool HasUponPickupEffect => true;
    protected abstract int BundleOptions { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Options", BundleOptions)];

    public override async Task AfterObtained()
    {
        List<IReadOnlyList<CardModel>> bundles = GenerateRandomBundles(Owner, BundleOptions);
        List<IReadOnlyList<CardModel>> createdBundles = [];
        foreach (IReadOnlyList<CardModel> bundle in bundles)
        {
            createdBundles.Add(bundle.Select(c => Owner.RunState.CreateCard(c, Owner)).ToList());
        }
        AncientAffectionCardRewardUtil.MarkCardsSeen(createdBundles.SelectMany(bundle => bundle));
        foreach (CardModel card in await CardSelectCmd.FromChooseABundleScreen(Owner, createdBundles))
        {
            AncientAffectionCardRewardUtil.MarkCardsSeen([card]);
            await CardPileCmd.Add(card, PileType.Deck);
        }
    }

    private static List<IReadOnlyList<CardModel>> GenerateRandomBundles(Player player, int bundleCount)
    {
        Rng rewards = player.PlayerRng.Rewards;
        bool canRollClawBundle = player.Character is Defect;
        CardPoolModel cardPool = GetCardPool(player.Character);

        CardCreationOptions commonOptions = CardCreationOptions
            .ForNonCombatWithUniformOdds([cardPool], c => c.Rarity == CardRarity.Common)
            .WithFlags(CardCreationFlags.NoRarityModification);
        commonOptions = Hook.ModifyCardRewardCreationOptions(player.RunState, player, commonOptions);

        CardCreationOptions uncommonOptions = CardCreationOptions
            .ForNonCombatWithUniformOdds([cardPool], c => c.Rarity == CardRarity.Uncommon)
            .WithFlags(CardCreationFlags.NoRarityModification);
        uncommonOptions = Hook.ModifyCardRewardCreationOptions(player.RunState, player, uncommonOptions);

        List<CardModel> commonCards = commonOptions.GetPossibleCards(player).ToList();
        List<CardModel> uncommonCards = uncommonOptions.GetPossibleCards(player).ToList();
        List<IReadOnlyList<CardModel>> bundles = [];
        HashSet<ModelId> usedCardIds = [];

        for (int i = 0; i < bundleCount; i++)
        {
            if (canRollClawBundle && rewards.NextInt(100) < ClawBundleChancePercent)
            {
                CardModel claw = ModelDb.Card<Claw>();
                bundles.Add([claw, claw, claw]);
                continue;
            }

            List<CardModel> bundle = [];
            AddRandomCards(bundle, commonCards, usedCardIds, rewards, 2);
            AddRandomCards(bundle, uncommonCards, usedCardIds, rewards, 1);
            bundles.Add(bundle);
        }

        return bundles;
    }

    private static void AddRandomCards(
        List<CardModel> bundle,
        List<CardModel> source,
        HashSet<ModelId> usedCardIds,
        Rng rewards,
        int count)
    {
        for (int i = 0; i < count && source.Count > 0; i++)
        {
            List<CardModel> available = source.Where(c => !usedCardIds.Contains(c.Id)).ToList();
            if (available.Count == 0)
            {
                available = source.ToList();
            }

            CardModel card = rewards.NextItem(available) ?? available[0];
            bundle.Add(card);
            usedCardIds.Add(card.Id);
        }
    }

    private static CardPoolModel GetCardPool(CharacterModel character)
    {
        if (TestMode.IsOn && character is Deprived)
        {
            return ModelDb.Character<Ironclad>().CardPool;
        }

        return character.CardPool;
    }
}

public sealed class KindlyScrollBoxes : ImprovedScrollBoxes { public override int AffectionTier => 1; protected override int BundleOptions => 2; }
public sealed class DevotedScrollBoxes : ImprovedScrollBoxes { public override int AffectionTier => 2; protected override int BundleOptions => 3; }
public sealed class BelovedScrollBoxes : ImprovedScrollBoxes { public override int AffectionTier => 3; protected override int BundleOptions => 4; }

public abstract class ImprovedSealOfGold : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(SealOfGold);
    protected abstract decimal GoldCost { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1), new GoldVar((int)GoldCost)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.ForEnergy(this)];

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != Owner.Creature.Side || Owner.Gold < DynamicVars.Gold.IntValue)
        {
            return;
        }

        Flash();
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        if (DynamicVars.Gold.IntValue > 0)
        {
            await PlayerCmd.LoseGold(DynamicVars.Gold.IntValue, Owner);
        }
    }
}

public sealed class KindlySealOfGold : ImprovedSealOfGold { public override int AffectionTier => 1; protected override decimal GoldCost => 2; }
public sealed class DevotedSealOfGold : ImprovedSealOfGold { public override int AffectionTier => 2; protected override decimal GoldCost => 1; }
public sealed class BelovedSealOfGold : ImprovedSealOfGold { public override int AffectionTier => 3; protected override decimal GoldCost => 0; }

public abstract class ImprovedSpikedGauntlets : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(SpikedGauntlets);
    protected abstract decimal PowerCostThreshold { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1), new DynamicVar("PowerCostThreshold", PowerCostThreshold)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.ForEnergy(this)];

    public override decimal ModifyMaxEnergy(Player player, decimal amount) =>
        player == Owner ? amount + DynamicVars.Energy.BaseValue : amount;

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (PowerCostThreshold <= 0 || card.Owner.Creature != Owner.Creature || card.Type != CardType.Power || originalCost < PowerCostThreshold)
        {
            return false;
        }

        modifiedCost = originalCost + 1m;
        return true;
    }
}

public sealed class KindlySpikedGauntlets : ImprovedSpikedGauntlets { public override int AffectionTier => 1; protected override decimal PowerCostThreshold => 2; }
public sealed class DevotedSpikedGauntlets : ImprovedSpikedGauntlets { public override int AffectionTier => 2; protected override decimal PowerCostThreshold => 3; }
public sealed class BelovedSpikedGauntlets : ImprovedSpikedGauntlets { public override int AffectionTier => 3; protected override decimal PowerCostThreshold => 0; }

public abstract class ImprovedLeafyPoultice : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(LeafyPoultice);
    protected abstract decimal MaxHpLoss { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new MaxHpVar(MaxHpLoss)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.Static(StaticHoverTip.Transform)];

    public override async Task AfterObtained()
    {
        if (DynamicVars.MaxHp.BaseValue > 0)
        {
#if STS2_114_API
            await CreatureCmd.LoseMaxHp(new ThrowingPlayerChoiceContext(), Owner.Creature, DynamicVars.MaxHp.BaseValue, cardSource: null);
#else
            await CreatureCmd.LoseMaxHp(new ThrowingPlayerChoiceContext(), Owner.Creature, DynamicVars.MaxHp.BaseValue, isFromCard: false);
#endif
        }

        List<CardModel> basics = PileType.Deck.GetPile(Owner).Cards.Where(c => c.Rarity == CardRarity.Basic).ToList();
        CardModel? strike = basics.FirstOrDefault(c => c.Tags.Contains(CardTag.Strike));
        CardModel? defend = basics.FirstOrDefault(c => c.Tags.Contains(CardTag.Defend));
        List<CardTransformation> transformations = [];
        if (strike != null)
        {
            transformations.Add(new CardTransformation(strike));
        }
        if (defend != null)
        {
            transformations.Add(new CardTransformation(defend));
        }
        await CardCmd.Transform(transformations, Owner.PlayerRng.Transformations);
    }
}

public sealed class KindlyLeafyPoultice : ImprovedLeafyPoultice { public override int AffectionTier => 1; protected override decimal MaxHpLoss => 8; }
public sealed class DevotedLeafyPoultice : ImprovedLeafyPoultice { public override int AffectionTier => 2; protected override decimal MaxHpLoss => 4; }
public sealed class BelovedLeafyPoultice : ImprovedLeafyPoultice { public override int AffectionTier => 3; protected override decimal MaxHpLoss => 2; }

public abstract class ImprovedPrecariousShears : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(PrecariousShears);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Damage { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2), new DamageVar(Damage, ValueProp.Unpowered)];

    public override async Task AfterObtained()
    {
        foreach (CardModel card in await CardSelectCmd.FromDeckForRemoval(prefs: new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, DynamicVars.Cards.IntValue), player: Owner))
        {
            await CardPileCmd.RemoveFromDeck(card);
        }

#if STS2_BETA_API
        await CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(),
            Owner.Creature,
            DynamicVars.Damage,
            dealer: null,
            cardSource: null,
            cardPlay: null);
#else
        await CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(),
            Owner.Creature,
            DynamicVars.Damage,
            dealer: null,
            cardSource: null);
#endif
    }
}

public sealed class KindlyPrecariousShears : ImprovedPrecariousShears { public override int AffectionTier => 1; protected override decimal Damage => 10; }
public sealed class DevotedPrecariousShears : ImprovedPrecariousShears { public override int AffectionTier => 2; protected override decimal Damage => 5; }
public sealed class BelovedPrecariousShears : ImprovedPrecariousShears { public override int AffectionTier => 3; protected override decimal Damage => 2; }

public abstract class ImprovedPreservedFog : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(PreservedFog);
    protected abstract decimal Cards { get; }
    protected abstract bool AddsFolly { get; }
    protected override IEnumerable<IHoverTip> ExtraHoverTips => AddsFolly ? HoverTipFactory.FromCardWithCardHoverTips<Folly>() : [];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards)];

    public override async Task AfterObtained()
    {
        foreach (CardModel card in await CardSelectCmd.FromDeckForRemoval(prefs: new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, DynamicVars.Cards.IntValue), player: Owner))
        {
            await CardPileCmd.RemoveFromDeck(card);
        }

        if (AddsFolly)
        {
            await CardPileCmd.AddCurseToDeck<Folly>(Owner);
        }
    }
}

public sealed class KindlyPreservedFog : ImprovedPreservedFog { public override int AffectionTier => 1; protected override decimal Cards => 3; protected override bool AddsFolly => true; }
public sealed class DevotedPreservedFog : ImprovedPreservedFog { public override int AffectionTier => 2; protected override decimal Cards => 4; protected override bool AddsFolly => true; }
public sealed class BelovedPreservedFog : ImprovedPreservedFog { public override int AffectionTier => 3; protected override decimal Cards => 3; protected override bool AddsFolly => false; }

public abstract class ImprovedNewLeaf : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(NewLeaf);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Cards { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.Static(StaticHoverTip.Transform)];

    public override async Task AfterObtained()
    {
        List<CardModel> selected = (await CardSelectCmd.FromDeckForTransformation(
                player: Owner,
                prefs: new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, DynamicVars.Cards.IntValue)))
            .ToList();

        List<CardModel> transformed = [];
        foreach (CardModel card in selected)
        {
            CardPileAddResult result = await CardCmd.TransformToRandom(card, Owner.RunState.Rng.Niche, CardPreviewStyle.None);
            if (result.success)
            {
                transformed.Add(result.cardAdded);
            }
        }

        if (transformed.Count > 0)
        {
            CardCmd.Upgrade(transformed, CardPreviewStyle.HorizontalLayout);
        }
    }
}

public sealed class DevotedNewLeaf : ImprovedNewLeaf { public override int AffectionTier => 2; protected override decimal Cards => 1; }
public sealed class BelovedNewLeaf : ImprovedNewLeaf { public override int AffectionTier => 3; protected override decimal Cards => 2; }

public abstract class ImprovedPandorasBox : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(PandorasBox);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Upgrades { get; }
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.Static(StaticHoverTip.Transform)];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Upgrades", Upgrades)];

    public override async Task AfterObtained()
    {
        List<CardModel> source = PileType.Deck.GetPile(Owner).Cards
            .Where(c => c != null && c.IsBasicStrikeOrDefend && c.IsRemovable)
            .ToList();
        IEnumerable<CardTransformation> transformations = source.Select(c =>
            new CardTransformation(c, CardFactory.CreateRandomCardForTransform(c, isInCombat: false, Owner.RunState.Rng.Niche)));

        List<CardPileAddResult> results = (await CardCmd.Transform(transformations, null, CardPreviewStyle.None)).ToList();
        List<CardModel> upgradeTargets = results
            .Where(r => r.success && r.cardAdded != null && r.cardAdded.IsUpgradable)
            .Select(r => r.cardAdded)
            .ToList()
            .StableShuffle(Owner.RunState.Rng.Niche)
            .Take(DynamicVars["Upgrades"].IntValue)
            .ToList();

        if (upgradeTargets.Count > 0)
        {
            CardCmd.Upgrade(upgradeTargets, CardPreviewStyle.HorizontalLayout);
        }

        if (results.Count > 0 && LocalContext.IsMe(Owner))
        {
            NSimpleCardsViewScreen.ShowScreen(results, new LocString("relics", "PANDORAS_BOX.infoText"));
        }
    }
}

public sealed class DevotedPandorasBox : ImprovedPandorasBox { public override int AffectionTier => 2; protected override decimal Upgrades => 1; }
public sealed class BelovedPandorasBox : ImprovedPandorasBox { public override int AffectionTier => 3; protected override decimal Upgrades => 2; }

public abstract class ImprovedBiiigHug : AncientAffectionRelic
{
    private int _shufflesSeen;

    public override Type OriginalRelicType => typeof(BiiigHug);
    protected abstract decimal ShuffleInterval { get; }
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromCardWithCardHoverTips<Soot>();
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(4), new DynamicVar("ShuffleInterval", ShuffleInterval)];

    [SavedProperty]
    public int ShufflesSeen
    {
        get => _shufflesSeen;
        set
        {
            AssertMutable();
            _shufflesSeen = value;
        }
    }

    public override async Task AfterObtained()
    {
        List<CardModel> cards = (await CardSelectCmd.FromDeckForRemoval(
                player: Owner,
                prefs: new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, DynamicVars.Cards.IntValue)))
            .ToList();
        await CardPileCmd.RemoveFromDeck(cards);
    }

    public override async Task AfterShuffle(PlayerChoiceContext choiceContext, Player shuffler)
    {
        if (shuffler != Owner)
        {
            return;
        }

        ShufflesSeen++;
        if (ShufflesSeen % DynamicVars["ShuffleInterval"].IntValue != 0)
        {
            return;
        }

        if (shuffler.Creature.CombatState == null)
        {
            return;
        }

        CardModel soot = shuffler.Creature.CombatState.CreateCard<Soot>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(soot, PileType.Draw, Owner, CardPilePosition.Random);
        Flash();
        CardCmd.Preview(soot, 0.75f);
        await Cmd.Wait(1f);
    }
}

public sealed class DevotedBiiigHug : ImprovedBiiigHug { public override int AffectionTier => 2; protected override decimal ShuffleInterval => 2; }
public sealed class BelovedBiiigHug : ImprovedBiiigHug { public override int AffectionTier => 3; protected override decimal ShuffleInterval => 3; }

public abstract class ImprovedToyBox : AncientAffectionRelic
{
    private bool _isActivating;
    private int _combatsSeen;

    public override Type OriginalRelicType => typeof(ToyBox);
    public override bool HasUponPickupEffect => true;
    public override bool IsUsedUp => CombatsSeen >= DynamicVars["Combats"].IntValue * DynamicVars["Relics"].IntValue;
    public override bool ShowCounter => !IsUsedUp;
    public override int DisplayAmount => !IsActivating ? CombatsSeen % DynamicVars["Combats"].IntValue : DynamicVars["Combats"].IntValue;
    protected abstract decimal Relics { get; }
    protected abstract decimal Combats { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Relics", Relics), new DynamicVar("Combats", Combats)];

    private bool IsActivating
    {
        get => _isActivating;
        set
        {
            AssertMutable();
            _isActivating = value;
            InvokeDisplayAmountChanged();
        }
    }

    [SavedProperty]
    public int CombatsSeen
    {
        get => _combatsSeen;
        set
        {
            AssertMutable();
            _combatsSeen = value;
            InvokeDisplayAmountChanged();
            if (IsUsedUp)
            {
                Status = RelicStatus.Disabled;
            }
        }
    }

    public override async Task AfterObtained()
    {
        List<Reward> rewards = [];
        for (int i = 0; i < DynamicVars["Relics"].IntValue; i++)
        {
            RelicModel relic = AncientAffectionRelicRewardPicker.SelectOne(Owner, $"{GetType().Name}:pickup:{i}");
            relic.IsWax = true;
            rewards.Add(new RelicReward(relic, Owner));
        }

        await RewardsCmd.OfferCustom(Owner, rewards);
    }

    public override async Task AfterCombatEnd(CombatRoom __)
    {
        if (IsUsedUp)
        {
            return;
        }

        CombatsSeen++;
        if (CombatsSeen % DynamicVars["Combats"].IntValue != 0)
        {
            return;
        }

        _ = TaskHelper.RunSafely(DoActivateVisuals());
        RelicModel? relic = Owner.Relics.FirstOrDefault(r => r != null && r.IsWax && !r.IsMelted);
        if (relic != null)
        {
            await RelicCmd.Melt(relic);
            await Cmd.CustomScaledWait(0.5f, 0.75f);
        }
    }

    private async Task DoActivateVisuals()
    {
        IsActivating = true;
        Flash();
        await Cmd.Wait(1f);
        IsActivating = false;
    }
}

public sealed class DevotedToyBox : ImprovedToyBox { public override int AffectionTier => 2; protected override decimal Relics => 5; protected override decimal Combats => 4; }
public sealed class BelovedToyBox : ImprovedToyBox { public override int AffectionTier => 3; protected override decimal Relics => 5; protected override decimal Combats => 5; }

public abstract class ImprovedKaleidoscope : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(Kaleidoscope);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Rewards { get; }
    protected abstract decimal Options { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Rewards), new DynamicVar("Options", Options)];

    public override bool IsAllowedAtNeow(Player player)
    {
        return base.IsAllowedAtNeow(player) &&
               player.UnlockState.CharacterCardPools.Count() == ModelDb.AllCharacters.Count();
    }

    public override async Task AfterObtained()
    {
        List<Reward> rewards = [];
        CardCreationOptions rerollOptions = CardCreationOptions.ForNonCombatWithDefaultOdds([Owner.Character.CardPool]);
        for (int i = 0; i < DynamicVars.Cards.IntValue; i++)
        {
            List<CardModel> cards = [];
            IEnumerable<CardPoolModel> pools = Owner.UnlockState.CharacterCardPools
                .Where(p => p != Owner.Character.CardPool)
                .ToList()
                .StableShuffle(Owner.RunState.Rng.Niche)
                .Take(DynamicVars["Options"].IntValue);

            foreach (CardPoolModel pool in pools)
            {
                CardCreationOptions options = new CardCreationOptions([pool], CardCreationSource.Other, CardRarityOddsType.RegularEncounter)
                    .WithFlags(CardCreationFlags.NoCardPoolModifications);
                cards.Add(CardFactory.CreateForReward(Owner, 1, options).First().Card);
            }

            AncientAffectionCardRewardUtil.MarkCardsSeen(cards);
            rewards.Add(new CardReward(cards, CardCreationSource.Other, Owner, rerollOptions));
        }

        await RewardsCmd.OfferCustom(Owner, rewards);
    }
}

public sealed class DevotedKaleidoscope : ImprovedKaleidoscope { public override int AffectionTier => 2; protected override decimal Rewards => 2; protected override decimal Options => 4; }
public sealed class BelovedKaleidoscope : ImprovedKaleidoscope { public override int AffectionTier => 3; protected override decimal Rewards => 2; protected override decimal Options => 5; }

public abstract class ImprovedSozu : AncientAffectionRelic
{
    private int _potionProcureAttempts;

    public override Type OriginalRelicType => typeof(Sozu);
    protected abstract decimal PotionInterval { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1), new DynamicVar("PotionInterval", PotionInterval)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.ForEnergy(this)];

    [SavedProperty]
    public int PotionProcureAttempts
    {
        get => _potionProcureAttempts;
        set
        {
            AssertMutable();
            _potionProcureAttempts = value;
        }
    }

    public override bool ShouldProcurePotion(PotionModel potion, Player player)
    {
        if (player != Owner)
        {
            return true;
        }

        PotionProcureAttempts++;
        return PotionProcureAttempts % DynamicVars["PotionInterval"].IntValue == 0;
    }

    public override decimal ModifyMaxEnergy(Player player, decimal amount)
    {
        return player != Owner ? amount : amount + DynamicVars.Energy.IntValue;
    }
}

public sealed class DevotedSozu : ImprovedSozu { public override int AffectionTier => 2; protected override decimal PotionInterval => 3; }
public sealed class BelovedSozu : ImprovedSozu { public override int AffectionTier => 3; protected override decimal PotionInterval => 2; }

public abstract class ImprovedPreciseScissors : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(PreciseScissors);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Cards { get; }
    protected abstract decimal Upgrades { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards), new DynamicVar("Upgrades", Upgrades)];

    public override async Task AfterObtained()
    {
        foreach (CardModel card in await CardSelectCmd.FromDeckForRemoval(
                     player: Owner,
                     prefs: new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, DynamicVars.Cards.IntValue)))
        {
            await CardPileCmd.RemoveFromDeck(card);
        }

        if (DynamicVars["Upgrades"].IntValue <= 0)
        {
            return;
        }

        IEnumerable<CardModel> selected = await CardSelectCmd.FromDeckForUpgrade(
            Owner,
            new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, DynamicVars["Upgrades"].IntValue));
        CardCmd.Upgrade(selected, CardPreviewStyle.HorizontalLayout);
    }
}

public sealed class DevotedPreciseScissors : ImprovedPreciseScissors { public override int AffectionTier => 2; protected override decimal Cards => 1; protected override decimal Upgrades => 1; }
public sealed class BelovedPreciseScissors : ImprovedPreciseScissors { public override int AffectionTier => 3; protected override decimal Cards => 2; protected override decimal Upgrades => 0; }

public abstract class ImprovedGoldenPearl : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(GoldenPearl);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Gold { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new GoldVar((int)Gold)];

    public override async Task AfterObtained()
    {
        await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, Owner);
    }
}

public sealed class DevotedGoldenPearl : ImprovedGoldenPearl { public override int AffectionTier => 2; protected override decimal Gold => 175; }
public sealed class BelovedGoldenPearl : ImprovedGoldenPearl { public override int AffectionTier => 3; protected override decimal Gold => 200; }

public abstract class ImprovedPomander : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(Pomander);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Cards { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards)];

    public override async Task AfterObtained()
    {
        List<CardModel> selected = (await CardSelectCmd.FromDeckForUpgrade(
                Owner,
                new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, DynamicVars.Cards.IntValue)))
            .ToList();
        CardCmd.Upgrade(selected, CardPreviewStyle.HorizontalLayout);
    }
}

public sealed class DevotedPomander : ImprovedPomander { public override int AffectionTier => 2; protected override decimal Cards => 2; }
public sealed class BelovedPomander : ImprovedPomander { public override int AffectionTier => 3; protected override decimal Cards => 3; }

public abstract class ImprovedLeadPaperweight : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(LeadPaperweight);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Options { get; }
    protected abstract bool UpgradeChosen { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1), new DynamicVar("Options", Options)];

    public override async Task AfterObtained()
    {
        CardCreationOptions options = new CardCreationOptions(
            [ModelDb.CardPool<ColorlessCardPool>()],
            CardCreationSource.Other,
            CardRarityOddsType.RegularEncounter)
            .WithFlags(CardCreationFlags.NoCardPoolModifications | CardCreationFlags.NoModifyHooks);
        List<CardModel> choices = CardFactory.CreateForReward(Owner, (int)Options, options)
            .Select(c => c.Card)
            .ToList();
        choices = choices
            .Select(card =>
            {
                if (Owner.Relics.Any(relic => relic is RedHellwalk) &&
                    RedHellwalk.TryEnchantRewardCard(Owner, card, this, out CardModel? enchanted) &&
                    enchanted != null)
                {
                    return enchanted;
                }

                return card;
            })
            .ToList();
        AncientAffectionCardRewardUtil.MarkCardsSeen(choices);

        CardModel? chosenCard = await CardSelectCmd.FromChooseACardScreen(
            new BlockingPlayerChoiceContext(),
            choices,
            Owner,
            canSkip: true);
        if (chosenCard != null)
        {
            AncientAffectionCardRewardUtil.MarkCardsSeen([chosenCard]);
            if (UpgradeChosen && chosenCard.IsUpgradable)
            {
                CardCmd.Upgrade(chosenCard, CardPreviewStyle.None);
            }

            CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(chosenCard, PileType.Deck));
        }
    }
}

public sealed class DevotedLeadPaperweight : ImprovedLeadPaperweight { public override int AffectionTier => 2; protected override decimal Options => 3; protected override bool UpgradeChosen => false; }
public sealed class BelovedLeadPaperweight : ImprovedLeadPaperweight { public override int AffectionTier => 3; protected override decimal Options => 3; protected override bool UpgradeChosen => true; }

public abstract class ImprovedArcaneScroll : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(ArcaneScroll);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Options { get; }
    protected abstract bool UpgradeChosen { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1), new DynamicVar("Options", Options)];

    public override async Task AfterObtained()
    {
        List<CardModel> choices = AncientAffectionCardRewardUtil.CreateUnlockedRareChoices(Owner, (int)Options);

        CardModel? chosenCard = await CardSelectCmd.FromChooseACardScreen(
            new BlockingPlayerChoiceContext(),
            choices,
            Owner,
            canSkip: true);
        if (chosenCard == null)
        {
            return;
        }

        if (UpgradeChosen && chosenCard.IsUpgradable)
        {
            CardCmd.Upgrade(chosenCard, CardPreviewStyle.None);
        }
        AncientAffectionCardRewardUtil.MarkCardsSeen([chosenCard]);

        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(chosenCard, PileType.Deck));
    }
}

public sealed class DevotedArcaneScroll : ImprovedArcaneScroll { public override int AffectionTier => 2; protected override decimal Options => 2; protected override bool UpgradeChosen => false; }
public sealed class BelovedArcaneScroll : ImprovedArcaneScroll { public override int AffectionTier => 3; protected override decimal Options => 3; protected override bool UpgradeChosen => true; }

public abstract class ImprovedLostCoffer : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(LostCoffer);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Options { get; }
    protected abstract decimal Potions { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Options", Options), new DynamicVar("Potions", Potions)];

    public override async Task AfterObtained()
    {
        List<Reward> rewards = [];
        CardCreationOptions options = new CardCreationOptions(
            [Owner.Character.CardPool],
            CardCreationSource.Other,
            CardRarityOddsType.RegularEncounter);
        rewards.Add(new CardReward(options, DynamicVars["Options"].IntValue, Owner));
        for (int i = 0; i < DynamicVars["Potions"].IntValue; i++)
        {
            rewards.Add(new PotionReward(Owner));
        }

        await RewardsCmd.OfferCustom(Owner, rewards);
    }
}

public sealed class DevotedLostCoffer : ImprovedLostCoffer { public override int AffectionTier => 2; protected override decimal Options => 3; protected override decimal Potions => 1; }
public sealed class BelovedLostCoffer : ImprovedLostCoffer { public override int AffectionTier => 3; protected override decimal Options => 3; protected override decimal Potions => 2; }

public abstract class ImprovedPhialHolster : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(PhialHolster);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal PotionSlots { get; }
    protected abstract decimal Potions { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("PotionSlots", PotionSlots), new DynamicVar("Potions", Potions)];

    public override async Task AfterObtained()
    {
        await PlayerCmd.GainMaxPotionCount(DynamicVars["PotionSlots"].IntValue, Owner);
        List<PotionModel> potions = PotionFactory.CreateRandomPotionsOutOfCombat(
            Owner,
            DynamicVars["Potions"].IntValue,
            Owner.RunState.Rng.CombatPotionGeneration).ToList();
        foreach (PotionModel potion in potions)
        {
            await PotionCmd.TryToProcure(potion.ToMutable(), Owner);
        }
    }
}

public sealed class DevotedPhialHolster : ImprovedPhialHolster { public override int AffectionTier => 2; protected override decimal PotionSlots => 1; protected override decimal Potions => 3; }
public sealed class BelovedPhialHolster : ImprovedPhialHolster { public override int AffectionTier => 3; protected override decimal PotionSlots => 2; protected override decimal Potions => 3; }

public abstract class ImprovedNeowsTorment : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(NeowsTorment);
    public override bool HasUponPickupEffect => true;
    protected abstract bool UpgradeFury { get; }
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        AncientAffectionCardUpgradeUtil.FromCardWithCardHoverTips<NeowsFury>(UpgradeFury ? 1 : 0);

    public override async Task AfterObtained()
    {
        CardModel card = Owner.RunState.CreateCard<NeowsFury>(Owner);
        if (UpgradeFury && card.IsUpgradable)
        {
            CardCmd.Upgrade(card, CardPreviewStyle.None);
        }

        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(card, PileType.Deck), 2f);
    }
}

public sealed class DevotedNeowsTorment : ImprovedNeowsTorment { public override int AffectionTier => 2; protected override bool UpgradeFury => true; }
public sealed class BelovedNeowsTorment : ImprovedNeowsTorment { public override int AffectionTier => 3; protected override bool UpgradeFury => true; }

public abstract class ImprovedNeowsTalisman : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(NeowsTalisman);
    public override bool HasUponPickupEffect => true;
    protected abstract bool UpgradeAllBasics { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(UpgradeAllBasics ? 0 : 2)];

    public override Task AfterObtained()
    {
        List<CardModel> basics = PileType.Deck.GetPile(Owner)
            .Cards
            .Where(c => c.Rarity == CardRarity.Basic)
            .ToList();
        IEnumerable<CardModel?> selected = UpgradeAllBasics
            ? basics
            : [basics.LastOrDefault(c => c.Tags.Contains(CardTag.Strike)), basics.LastOrDefault(c => c.Tags.Contains(CardTag.Defend))];

        foreach (CardModel? card in selected)
        {
            if (card is { IsUpgradable: true })
            {
                CardCmd.Upgrade(card);
            }
        }

        return Task.CompletedTask;
    }
}

public sealed class DevotedNeowsTalisman : ImprovedNeowsTalisman { public override int AffectionTier => 2; protected override bool UpgradeAllBasics => true; }
public sealed class BelovedNeowsTalisman : ImprovedNeowsTalisman { public override int AffectionTier => 3; protected override bool UpgradeAllBasics => true; }

public abstract class ImprovedNutritiousOyster : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(NutritiousOyster);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal MaxHp { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new MaxHpVar(MaxHp)];

    public override async Task AfterObtained()
    {
        await CreatureCmd.GainMaxHp(Owner.Creature, DynamicVars.MaxHp.BaseValue);
    }
}

public sealed class DevotedNutritiousOyster : ImprovedNutritiousOyster { public override int AffectionTier => 2; protected override decimal MaxHp => 14; }
public sealed class BelovedNutritiousOyster : ImprovedNutritiousOyster { public override int AffectionTier => 3; protected override decimal MaxHp => 17; }

public abstract class ImprovedStoneHumidifier : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(StoneHumidifier);
    protected abstract decimal MaxHp { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new MaxHpVar(MaxHp)];

    public override async Task AfterRestSiteHeal(Player player, bool isMimicked)
    {
        if (player == Owner)
        {
            Flash();
            await CreatureCmd.GainMaxHp(Owner.Creature, DynamicVars.MaxHp.BaseValue);
        }
    }

    public override IReadOnlyList<LocString> ModifyExtraRestSiteHealText(Player player, IReadOnlyList<LocString> currentExtraText)
    {
        if (!LocalContext.IsMe(Owner))
        {
            return currentExtraText;
        }

        LocString? additionalText = AdditionalRestSiteHealText;
        if (additionalText == null)
        {
            return currentExtraText;
        }

        LocString[] text = new LocString[1 + currentExtraText.Count];
        for (int i = 0; i < currentExtraText.Count; i++)
        {
            text[i] = currentExtraText[i];
        }

        text[^1] = additionalText;
        return text;
    }
}

public sealed class DevotedStoneHumidifier : ImprovedStoneHumidifier { public override int AffectionTier => 2; protected override decimal MaxHp => 7; }
public sealed class BelovedStoneHumidifier : ImprovedStoneHumidifier { public override int AffectionTier => 3; protected override decimal MaxHp => 9; }

public abstract class ImprovedBoomingConch : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(BoomingConch);
    protected abstract decimal Heal { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2), new EnergyVar(1), new HealVar(Heal)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.ForEnergy(this)];

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        Player? owner = Owner;
        if (owner == null ||
            player != owner ||
            owner.PlayerCombatState?.TurnNumber > 1 ||
            player.RunState.CurrentRoom?.RoomType != RoomType.Elite)
        {
            return count;
        }

        return count + DynamicVars.Cards.IntValue;
    }

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (Owner?.Creature == null || Owner.Creature.IsDead || room.RoomType != RoomType.Elite)
        {
            return;
        }

        Flash();
        await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue);
    }

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        Player? owner = Owner;
        if (owner?.Creature == null ||
            !participants.Contains(owner.Creature) ||
            owner.PlayerCombatState?.TurnNumber > 1 ||
            combatState.RunState.CurrentRoom?.RoomType != RoomType.Elite)
        {
            return;
        }

        Flash();
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, owner);
    }
}

public sealed class DevotedBoomingConch : ImprovedBoomingConch { public override int AffectionTier => 2; protected override decimal Heal => 8; }
public sealed class BelovedBoomingConch : ImprovedBoomingConch { public override int AffectionTier => 3; protected override decimal Heal => 15; }

public abstract class ImprovedBlessedAntler : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(BlessedAntler);
    protected abstract decimal Energy { get; }
    protected abstract decimal DazedCards { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar((int)Energy), new CardsVar((int)DazedCards)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            List<IHoverTip> tips = [HoverTipFactory.ForEnergy(this)];
            tips.AddRange(HoverTipFactory.FromCardWithCardHoverTips<Dazed>());
            return tips;
        }
    }

    public override decimal ModifyMaxEnergy(Player player, decimal amount)
    {
        return player == Owner ? amount + DynamicVars.Energy.BaseValue : amount;
    }

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (Owner is not { PlayerCombatState.TurnNumber: 1 } owner || player != owner)
        {
            return;
        }

        Flash();
        List<CardModel> cards = [];
        for (int i = 0; i < DynamicVars.Cards.IntValue; i++)
        {
            cards.Add(combatState.CreateCard<Dazed>(owner));
        }

        CardCmd.PreviewCardPileAdd(await CardPileCmd.AddGeneratedCardsToCombat(cards, PileType.Draw, owner, CardPilePosition.Random));
        await Cmd.Wait(3f);
    }
}

public sealed class DevotedBlessedAntler : ImprovedBlessedAntler { public override int AffectionTier => 2; protected override decimal Energy => 1; protected override decimal DazedCards => 2; }
public sealed class BelovedBlessedAntler : ImprovedBlessedAntler { public override int AffectionTier => 3; protected override decimal Energy => 1; protected override decimal DazedCards => 1; }

public abstract class ImprovedBloodSoakedRose : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(BloodSoakedRose);
    public override bool HasUponPickupEffect => AddsCurse || BonusGold > 0;
    protected abstract decimal Energy { get; }
    protected abstract decimal BonusGold { get; }
    protected abstract bool AddsCurse { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar((int)Energy), new GoldVar((int)BonusGold)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            List<IHoverTip> tips = [HoverTipFactory.ForEnergy(this)];
            if (AddsCurse)
            {
                tips.AddRange(HoverTipFactory.FromCardWithCardHoverTips<Enthralled>());
            }

            return tips;
        }
    }

    public override async Task AfterObtained()
    {
        if (AddsCurse)
        {
            await CardPileCmd.AddCurseToDeck<Enthralled>(Owner);
        }

        if (DynamicVars.Gold.BaseValue > 0)
        {
            await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, Owner);
        }
    }

    public override decimal ModifyMaxEnergy(Player player, decimal amount)
    {
        return player == Owner ? amount + DynamicVars.Energy.BaseValue : amount;
    }
}

public sealed class DevotedBloodSoakedRose : ImprovedBloodSoakedRose { public override int AffectionTier => 2; protected override decimal Energy => 1; protected override decimal BonusGold => 25; protected override bool AddsCurse => true; }
public sealed class BelovedBloodSoakedRose : ImprovedBloodSoakedRose { public override int AffectionTier => 3; protected override decimal Energy => 1; protected override decimal BonusGold => 0; protected override bool AddsCurse => false; }

public abstract class ImprovedEmptyCage : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(EmptyCage);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Cards { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards)];

    public override async Task AfterObtained()
    {
        IEnumerable<CardModel> selected = await CardSelectCmd.FromDeckForRemoval(
            Owner,
            new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, DynamicVars.Cards.IntValue));

        foreach (CardModel card in selected)
        {
            await CardPileCmd.RemoveFromDeck(card);
        }
    }
}

public sealed class DevotedEmptyCage : ImprovedEmptyCage { public override int AffectionTier => 2; protected override decimal Cards => 3; }
public sealed class BelovedEmptyCage : ImprovedEmptyCage { public override int AffectionTier => 3; protected override decimal Cards => 3; }

public abstract class ImprovedNeowsBones : AncientAffectionRelic
{
    private static readonly MegaCrit.Sts2.Core.Logging.Logger Logger = new(MainFile.ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);

    public override Type OriginalRelicType => typeof(NeowsBones);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Relics { get; }
    protected abstract decimal Curses { get; }
    protected abstract decimal Gold { get; }
    protected abstract bool AddsGuilty { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Relics", Relics),
        new DynamicVar("Curses", Curses),
        new GoldVar((int)Gold),
    ];

    private static IEnumerable<RelicModel> GetValidRelics(Player owner)
    {
        return GetValidRelicsWithDiagnostics(owner, logDiagnostics: false);
    }

    private static List<RelicModel> GetValidRelicsWithDiagnostics(Player owner, bool logDiagnostics)
    {
        List<EventOption> options = ModelDb.Event<Neow>().AllPossibleOptions.ToList();
        var relicOptions = options
            .Select(option => option.Relic)
            .Where(relic => relic != null)
            .Cast<RelicModel>()
            .ToList();
        var validRelics = relicOptions
            .Where(relic => relic.IsAllowedAtNeow(owner) && relic is not NeowsBones)
            .ToList();

        if (logDiagnostics)
        {
            string allRelics = string.Join(",", relicOptions.Select(relic => $"{relic.Id.Entry}:allowedAtNeow={relic.IsAllowedAtNeow(owner)}:isBones={relic is NeowsBones}"));
            Logger.Info($"[NeowsBonesDiag] owner={owner.NetId}, allOptions={options.Count}, relicOptions={relicOptions.Count}, validRelics={validRelics.Count}, reltips=[{allRelics}]");
        }

        return validRelics;
    }

    public override async Task AfterObtained()
    {
        if (Owner == null)
        {
            Logger.Error($"[NeowsBonesDiag] {GetType().Name}.AfterObtained aborted: Owner is null.");
            return;
        }

        Logger.Info($"[NeowsBonesDiag] {GetType().Name}.AfterObtained start. owner={Owner.NetId}, relicsVar={DynamicVars["Relics"].IntValue}, cursesVar={DynamicVars["Curses"].IntValue}, goldVar={DynamicVars.Gold.BaseValue}.");
        List<RelicModel> relics = GetValidRelicsWithDiagnostics(Owner, logDiagnostics: true);
        int initialCandidateCount = relics.Count;
        relics = AncientAffectionRelicRewardPicker.SelectFromCandidates(
            Owner,
            $"{GetType().Name}:pickup",
            DynamicVars["Relics"].IntValue,
            relics);
        while (relics.Count < DynamicVars["Relics"].IntValue)
        {
            Logger.Warn($"[NeowsBonesDiag] {GetType().Name}: candidate count {relics.Count} below requested {DynamicVars["Relics"].IntValue}; adding Circlet fallback.");
            relics.Add(ModelDb.Relic<Circlet>());
        }

        List<RelicModel> rewardRelics = relics
            .Take(DynamicVars["Relics"].IntValue)
            .ToList();
        Logger.Info($"[NeowsBonesDiag] {GetType().Name}: candidates={initialCandidateCount}, offering={string.Join(",", rewardRelics.Select(relic => relic.Id.Entry))}.");

        List<Reward> rewards = rewardRelics
            .Select(relic => (Reward)new RelicReward(relic, Owner))
            .ToList();
        Logger.Info($"[NeowsBonesDiag] {GetType().Name}: RewardsSet.Offer start. rewards={rewards.Count}, populated={string.Join(",", rewards.Select(reward => reward.IsPopulated))}.");
        try
        {
            await new RewardsSet(Owner).WithCustomRewards(rewards).WithSkippingDisallowed().Offer();
            Logger.Info($"[NeowsBonesDiag] {GetType().Name}: RewardsSet.Offer completed.");
        }
        catch (Exception ex)
        {
            Logger.Error($"[NeowsBonesDiag] {GetType().Name}: RewardsSet.Offer failed: {ex}");
            throw;
        }

        if (DynamicVars.Gold.BaseValue > 0)
        {
            Logger.Info($"[NeowsBonesDiag] {GetType().Name}: gaining gold {DynamicVars.Gold.BaseValue}.");
            await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, Owner);
        }

        if (AddsGuilty)
        {
            Logger.Info($"[NeowsBonesDiag] {GetType().Name}: adding Guilty curse.");
            if (!LocalContext.IsMe(Owner))
            {
                Logger.Info($"[NeowsBonesDiag] {GetType().Name}.AfterObtained end after non-local Guilty skip.");
                return;
            }

            CardModel guilty = Owner.RunState.CreateCard<Guilty>(Owner);
            CardPileAddResult result = await CardPileCmd.Add(guilty, PileType.Deck);
            RunManager.Instance.RewardSynchronizer.SyncLocalObtainedCard(result.cardAdded);
            CardCmd.PreviewCardPileAdd(result, 2f);
            await Cmd.Wait(0.75f);
            Logger.Info($"[NeowsBonesDiag] {GetType().Name}.AfterObtained end after Guilty.");
            return;
        }

        if (DynamicVars["Curses"].IntValue <= 0)
        {
            Logger.Info($"[NeowsBonesDiag] {GetType().Name}.AfterObtained end without curses.");
            return;
        }

        List<CardModel> availableCurses = ModelDb.CardPool<CurseCardPool>()
            .GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)
            .Where(card => card.CanBeGeneratedByModifiers)
            .OrderBy(card => card.Id)
            .ToList();
        List<CardPileAddResult> curseResults = [];
        for (int i = 0; i < DynamicVars["Curses"].IntValue; i++)
        {
            CardModel? model = Owner.RunState.Rng.Niche.NextItem(availableCurses);
            if (model == null)
            {
                break;
            }

            availableCurses.Remove(model);
            CardModel card = Owner.RunState.CreateCard(model, Owner);
            curseResults.Add(await CardPileCmd.Add(card, PileType.Deck));
        }

        if (curseResults.Count > 0)
        {
            CardCmd.PreviewCardPileAdd(curseResults, 2f);
            await Cmd.Wait(0.75f);
        }

        Logger.Info($"[NeowsBonesDiag] {GetType().Name}.AfterObtained end. cursesAdded={curseResults.Count}.");
    }
}

public sealed class DevotedNeowsBones : ImprovedNeowsBones { public override int AffectionTier => 2; protected override decimal Relics => 2; protected override decimal Curses => 0; protected override decimal Gold => 0; protected override bool AddsGuilty => true; }
public sealed class BelovedNeowsBones : ImprovedNeowsBones { public override int AffectionTier => 3; protected override decimal Relics => 2; protected override decimal Curses => 0; protected override decimal Gold => 0; protected override bool AddsGuilty => false; }

public abstract class ImprovedVelvetChoker : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(VelvetChoker);
    public override bool ShowCounter => CombatManager.Instance.IsInProgress;
    public override int DisplayAmount => IsCanonical ? 0 : GetCardsPlayedThisTurn();
    protected abstract decimal Cards { get; }
    protected abstract decimal Energy { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards), new EnergyVar((int)Energy)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.ForEnergy(this)];
    private bool ShouldPreventCardPlay => GetCardsPlayedThisTurn() >= DynamicVars.Cards.IntValue;

    private int GetCardsPlayedThisTurn()
    {
        if (!CombatManager.Instance.IsInProgress || Owner?.Creature?.CombatState == null)
        {
            return 0;
        }

        return CombatManager.Instance.History.CardPlaysStarted.Count(
#if STS2_114_API
            e => e.HappenedThisTurn(Owner.Creature.CombatState) && e.CardPlay.Player == Owner);
#else
            e => e.HappenedThisTurn(Owner.Creature.CombatState) && e.CardPlay.Card.Owner == Owner);
#endif
    }

    public override decimal ModifyMaxEnergy(Player player, decimal amount)
    {
        return player == Owner ? amount + DynamicVars.Energy.BaseValue : amount;
    }

    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType)
    {
        return card.Owner != Owner || !ShouldPreventCardPlay;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is CombatRoom)
        {
            InvokeDisplayAmountChanged();
        }

        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (Owner?.Creature != null && participants.Contains(Owner.Creature))
        {
            InvokeDisplayAmountChanged();
        }

        return Task.CompletedTask;
    }
}

public sealed class DevotedVelvetChoker : ImprovedVelvetChoker { public override int AffectionTier => 2; protected override decimal Cards => 7; protected override decimal Energy => 1; }
public sealed class BelovedVelvetChoker : ImprovedVelvetChoker { public override int AffectionTier => 3; protected override decimal Cards => 8; protected override decimal Energy => 1; }

public abstract class ImprovedLoomingFruit : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(LoomingFruit);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal MaxHp { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new MaxHpVar(MaxHp)];

    public override async Task AfterObtained()
    {
        await CreatureCmd.GainMaxHp(Owner.Creature, DynamicVars.MaxHp.BaseValue);
    }
}

public sealed class DevotedLoomingFruit : ImprovedLoomingFruit { public override int AffectionTier => 2; protected override decimal MaxHp => 36; }
public sealed class BelovedLoomingFruit : ImprovedLoomingFruit { public override int AffectionTier => 3; protected override decimal MaxHp => 40; }

public abstract class ImprovedAlchemicalCoffer : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(AlchemicalCoffer);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal PotionSlots { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("PotionSlots", PotionSlots)];

    public override async Task AfterObtained()
    {
        int originalSlotCount = Owner.MaxPotionCount;
        await PlayerCmd.GainMaxPotionCount(DynamicVars["PotionSlots"].IntValue, Owner);
        List<PotionModel> potions = PotionFactory.CreateRandomPotionsOutOfCombat(
            Owner,
            DynamicVars["PotionSlots"].IntValue,
            Owner.RunState.Rng.CombatPotionGeneration).ToList();
        for (int i = 0; i < potions.Count; i++)
        {
            await PotionCmd.TryToProcure(potions[i].ToMutable(), Owner, originalSlotCount + i);
        }
    }
}

public sealed class DevotedAlchemicalCoffer : ImprovedAlchemicalCoffer { public override int AffectionTier => 2; protected override decimal PotionSlots => 5; }
public sealed class BelovedAlchemicalCoffer : ImprovedAlchemicalCoffer { public override int AffectionTier => 3; protected override decimal PotionSlots => 5; }

public abstract class ImprovedFishingRod : AncientAffectionRelic
{
    private int _combatsSeen;

    public override Type OriginalRelicType => typeof(FishingRod);
    public override int DisplayAmount => CombatsSeen % DynamicVars["Combats"].IntValue;
    public override bool ShowCounter => true;
    protected abstract decimal Combats { get; }
    protected abstract decimal Cards { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Combats", Combats), new CardsVar((int)Cards)];

    [SavedProperty]
    public int CombatsSeen
    {
        get => _combatsSeen;
        set
        {
            AssertMutable();
            _combatsSeen = value;
            InvokeDisplayAmountChanged();
        }
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (room.Encounter.RoomType != RoomType.Monster)
        {
            return Task.CompletedTask;
        }

        CombatsSeen++;
        if (CombatsSeen % DynamicVars["Combats"].IntValue != 0)
        {
            return Task.CompletedTask;
        }

        Flash();
        List<CardModel> candidates = PileType.Deck.GetPile(Owner).Cards
            .Where(card => card.IsUpgradable)
            .ToList();
        for (int i = 0; i < DynamicVars.Cards.IntValue && candidates.Count > 0; i++)
        {
            CardModel? card = Owner.RunState.Rng.Niche.NextItem(candidates);
            if (card == null)
            {
                break;
            }

            candidates.Remove(card);
            CardCmd.Upgrade(card);
        }

        return Task.CompletedTask;
    }
}

public sealed class DevotedFishingRod : ImprovedFishingRod { public override int AffectionTier => 2; protected override decimal Combats => 3; protected override decimal Cards => 2; }
public sealed class BelovedFishingRod : ImprovedFishingRod { public override int AffectionTier => 3; protected override decimal Combats => 2; protected override decimal Cards => 1; }

public abstract class ImprovedBeautifulBracelet : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(BeautifulBracelet);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Cards { get; }
    protected abstract decimal SwiftAmount { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards), new DynamicVar("Swift", SwiftAmount)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromEnchantment<Swift>(DynamicVars["Swift"].IntValue);

    public override Task AfterObtained()
    {
        EnchantmentModel swift = ModelDb.Enchantment<Swift>();
        List<CardModel> selected = PileType.Deck.GetPile(Owner).Cards
            .Where(swift.CanEnchant)
            .TakeRandom(DynamicVars.Cards.IntValue, Owner.RunState.Rng.Niche)
            .ToList();

        foreach (CardModel card in selected)
        {
            CardCmd.Enchant<Swift>(card, DynamicVars["Swift"].BaseValue);
            NCardEnchantVfx? vfx = NCardEnchantVfx.Create(card);
            if (vfx != null)
            {
                NRun.Instance?.GlobalUi.CardPreviewContainer.AddChildSafely(vfx);
            }
        }

        return Task.CompletedTask;
    }
}

public sealed class DevotedBeautifulBracelet : ImprovedBeautifulBracelet { public override int AffectionTier => 2; protected override decimal Cards => 4; protected override decimal SwiftAmount => 3; }
public sealed class BelovedBeautifulBracelet : ImprovedBeautifulBracelet { public override int AffectionTier => 3; protected override decimal Cards => 4; protected override decimal SwiftAmount => 4; }

public abstract class ImprovedRadiantPearl : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(RadiantPearl);
    protected abstract decimal Cards { get; }
    protected abstract decimal UpgradeLevel { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards), new DynamicVar("UpgradeLevel", UpgradeLevel)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            List<IHoverTip> tips = [HoverTipFactory.ForEnergy(this)];
            tips.AddRange(AncientAffectionCardUpgradeUtil.FromCardWithCardHoverTips<Luminesce>(DynamicVars["UpgradeLevel"].IntValue));
            return tips;
        }
    }

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (Owner is not { Creature: { } creature, PlayerCombatState.TurnNumber: 1 } owner || player != owner)
        {
            return;
        }

        List<CardModel> cards = [];
        for (int i = 0; i < DynamicVars.Cards.IntValue; i++)
        {
            CardModel card = combatState.CreateCard<Luminesce>(owner);
            AncientAffectionCardUpgradeUtil.EnsureUpgradeEffect(card, DynamicVars["UpgradeLevel"].IntValue, CardPreviewStyle.None);

            cards.Add(card);
        }

        Flash();
        await CardPileCmd.AddGeneratedCardsToCombat(cards, PileType.Hand, owner);
    }
}

public sealed class DevotedRadiantPearl : ImprovedRadiantPearl { public override int AffectionTier => 2; protected override decimal Cards => 1; protected override decimal UpgradeLevel => 1; }
public sealed class BelovedRadiantPearl : ImprovedRadiantPearl { public override int AffectionTier => 3; protected override decimal Cards => 1; protected override decimal UpgradeLevel => 2; }

public abstract class ImprovedNutritiousSoup : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(NutritiousSoup);
    protected abstract decimal Upgrades { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Upgrades", Upgrades)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromEnchantment<TezcatarasEmber>();

    public override Task AfterObtained()
    {
        List<CardModel> strikes = PileType.Deck.GetPile(Owner).Cards
            .Where(card => card.Rarity == CardRarity.Basic && card.Tags.Contains(CardTag.Strike))
            .ToList();

        foreach (CardModel card in strikes)
        {
            if (!ModelDb.Enchantment<TezcatarasEmber>().CanEnchant(card))
            {
                continue;
            }

            CardCmd.Enchant<TezcatarasEmber>(card, 1m);
            NCardEnchantVfx? vfx = NCardEnchantVfx.Create(card);
            if (vfx != null)
            {
                NRun.Instance?.GlobalUi.CardPreviewContainer.AddChildSafely(vfx);
            }
        }

        for (int i = 0; i < DynamicVars["Upgrades"].IntValue; i++)
        {
            List<CardModel> upgradable = strikes.Where(card => card.IsUpgradable).ToList();
            if (upgradable.Count == 0)
            {
                break;
            }

            CardModel card = Owner.PlayerRng.Rewards.NextItem(upgradable) ?? upgradable[0];
            CardCmd.Upgrade(card, CardPreviewStyle.None);
            CardCmd.Preview(card);
            strikes.Remove(card);
        }

        return Task.CompletedTask;
    }
}

public sealed class DevotedNutritiousSoup : ImprovedNutritiousSoup { public override int AffectionTier => 2; protected override decimal Upgrades => 1; }
public sealed class BelovedNutritiousSoup : ImprovedNutritiousSoup { public override int AffectionTier => 3; protected override decimal Upgrades => 2; }

public abstract class ImprovedVeryHotCocoa : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(VeryHotCocoa);
    protected abstract decimal Energy { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar((int)Energy)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.ForEnergy(this)];

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (Owner is not { Creature: { } creature, PlayerCombatState.TurnNumber: <= 1 } owner ||
            !participants.Contains(creature))
        {
            return;
        }

        Flash();
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, owner);
    }
}

public sealed class DevotedVeryHotCocoa : ImprovedVeryHotCocoa { public override int AffectionTier => 2; protected override decimal Energy => 5; }
public sealed class BelovedVeryHotCocoa : ImprovedVeryHotCocoa { public override int AffectionTier => 3; protected override decimal Energy => 6; }

public abstract class ImprovedCrossbow : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(Crossbow);
    protected abstract decimal Cards { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards)];

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (Owner is not { Creature: { } creature } owner || !participants.Contains(creature))
        {
            return;
        }

        IReadOnlyList<CardModel> attacks = owner.Character.CardPool
            .GetUnlockedCards(owner.UnlockState, owner.RunState.CardMultiplayerConstraint)
            .Where(card => card.Type == CardType.Attack)
            .ToList();
        if (attacks.Count == 0)
        {
            return;
        }

        Flash();
        List<CardModel> cards = CardFactory.GetDistinctForCombat(
                owner,
                attacks,
                DynamicVars.Cards.IntValue,
                owner.RunState.Rng.CombatCardGeneration)
            .ToList();
        foreach (CardModel card in cards)
        {
            card.SetToFreeThisTurn();
        }

        await CardPileCmd.AddGeneratedCardsToCombat(cards, PileType.Hand, owner);
    }
}

public sealed class DevotedCrossbow : ImprovedCrossbow { public override int AffectionTier => 2; protected override decimal Cards => 2; }
public sealed class BelovedCrossbow : ImprovedCrossbow { public override int AffectionTier => 3; protected override decimal Cards => 3; }

public abstract class ImprovedPumpkinCandle : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(PumpkinCandle);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Gold { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new GoldVar((int)Gold)];

    public override async Task AfterObtained()
    {
        Player owner = Owner;
        await RelicCmd.Remove(this);
        await RelicCmd.Obtain<PumpkinCandle>(owner);
        await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, owner);
    }
}

public sealed class DevotedPumpkinCandle : ImprovedPumpkinCandle { public override int AffectionTier => 2; protected override decimal Gold => 100; }
public sealed class BelovedPumpkinCandle : ImprovedPumpkinCandle { public override int AffectionTier => 3; protected override decimal Gold => 200; }

public abstract class ImprovedSmallCapsule : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(SmallCapsule);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Relics { get; }
    protected abstract decimal Gold { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Relics", Relics), new GoldVar((int)Gold)];

    public override async Task AfterObtained()
    {
        List<Reward> rewards = [];
        for (int i = 0; i < DynamicVars["Relics"].IntValue; i++)
        {
            rewards.Add(new RelicReward(CreateShopRelic(), Owner));
        }

        await RewardsCmd.OfferCustom(Owner, rewards);

        if (DynamicVars.Gold.BaseValue > 0)
        {
            await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, Owner);
        }
    }

    private RelicModel CreateShopRelic()
    {
        return AncientAffectionRelicRewardPicker.SelectOne(
            Owner,
            $"{GetType().Name}:shop",
            relic => relic.Rarity == RelicRarity.Shop);
    }
}

public sealed class DevotedSmallCapsule : ImprovedSmallCapsule { public override int AffectionTier => 2; protected override decimal Relics => 1; protected override decimal Gold => 0; }
public sealed class BelovedSmallCapsule : ImprovedSmallCapsule { public override int AffectionTier => 3; protected override decimal Relics => 1; protected override decimal Gold => 99; }

public abstract class ImprovedSilverCrucible : AncientAffectionRelic
{
    private int _timesUsed;
    private int _treasureRoomsEntered;

    public override Type OriginalRelicType => typeof(SilverCrucible);
    public override bool IsUsedUp => TimesUsed >= DynamicVars.Cards.IntValue && TreasureRoomsEntered > 0;
    public override bool ShowCounter => DynamicVars.Cards.IntValue > 0 && TimesUsed < DynamicVars.Cards.IntValue;
    public override int DisplayAmount => DynamicVars.Cards.IntValue - TimesUsed;
    protected abstract decimal Cards { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards)];

    [SavedProperty]
    public int TimesUsed
    {
        get => _timesUsed;
        set
        {
            AssertMutable();
            _timesUsed = value;
            InvokeDisplayAmountChanged();
            CheckIfUsedUp();
        }
    }

    [SavedProperty]
    public int TreasureRoomsEntered
    {
        get => _treasureRoomsEntered;
        set
        {
            AssertMutable();
            _treasureRoomsEntered = value;
            CheckIfUsedUp();
        }
    }

#if STS2_114_API
    protected override bool IsAllowedInternal(IRunState runState)
#else
    public override bool IsAllowed(IRunState runState)
#endif
    {
        return runState.Players.Count == 1;
    }

    private void CheckIfUsedUp()
    {
        if (IsUsedUp)
        {
            Status = RelicStatus.Disabled;
        }
    }

    public override bool TryModifyCardRewardOptionsLate(Player player, List<CardCreationResult> cardRewards, CardCreationOptions options)
    {
        if (player != Owner ||
            TimesUsed >= DynamicVars.Cards.IntValue ||
            !options.Flags.HasFlag(CardCreationFlags.IsCardReward))
        {
            return false;
        }

        foreach (CardCreationResult cardReward in cardRewards)
        {
            CardModel card = cardReward.Card;
            if (!card.IsUpgradable)
            {
                continue;
            }

            CardModel upgraded = Owner.RunState.CloneCard(card);
            CardCmd.Upgrade(upgraded);
            cardReward.ModifyCard(upgraded, this);
        }

        return true;
    }

    public override Task AfterModifyingCardRewardOptions()
    {
        if (TimesUsed < DynamicVars.Cards.IntValue)
        {
            TimesUsed++;
        }

        return Task.CompletedTask;
    }

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is TreasureRoom)
        {
            TreasureRoomsEntered++;
        }

        return Task.CompletedTask;
    }

    public override bool ShouldGenerateTreasure(Player player)
    {
        return player != Owner || TreasureRoomsEntered > 1;
    }
}

public sealed class DevotedSilverCrucible : ImprovedSilverCrucible { public override int AffectionTier => 2; protected override decimal Cards => 4; }
public sealed class BelovedSilverCrucible : ImprovedSilverCrucible { public override int AffectionTier => 3; protected override decimal Cards => 5; }

public abstract class ImprovedLargeCapsule : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(LargeCapsule);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Relics { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Relics", Relics)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            if (Owner?.Character == null)
            {
                return [];
            }

            CardModel strike = GetStrikeForCharacter(Owner.Character);
            CardModel defend = GetDefendForCharacter(Owner.Character);
            return AncientAffectionCardUpgradeUtil.FromCardWithCardHoverTips(strike, 1)
                .Concat(AncientAffectionCardUpgradeUtil.FromCardWithCardHoverTips(defend, 1));
        }
    }

    public override async Task AfterObtained()
    {
        for (int i = 0; i < DynamicVars["Relics"].IntValue; i++)
        {
            RelicModel relic = AncientAffectionRelicRewardPicker.SelectOne(Owner, $"{GetType().Name}:pickup:{i}");
            await RelicCmd.Obtain(relic, Owner);
        }

        CardModel strike = Owner.RunState.CreateCard(GetStrikeForCharacter(Owner.Character), Owner);
        CardModel defend = Owner.RunState.CreateCard(GetDefendForCharacter(Owner.Character), Owner);
        if (strike.IsUpgradable)
        {
            CardCmd.Upgrade(strike);
        }

        if (defend.IsUpgradable)
        {
            CardCmd.Upgrade(defend);
        }

        List<CardPileAddResult> added = [];
        added.Add(await CardPileCmd.Add(strike, PileType.Deck));
        added.Add(await CardPileCmd.Add(defend, PileType.Deck));
        CardCmd.PreviewCardPileAdd(added, 2f);
    }

    private static CardModel GetStrikeForCharacter(CharacterModel character)
    {
        if (TestMode.IsOn && character is Deprived)
        {
            return ModelDb.Card<StrikeIronclad>();
        }

        return character.CardPool.AllCards.FirstOrDefault(c => c.Rarity == CardRarity.Basic && c.Tags.Contains(CardTag.Strike)) ??
            ModelDb.Card<StrikeIronclad>();
    }

    private static CardModel GetDefendForCharacter(CharacterModel character)
    {
        if (TestMode.IsOn && character is Deprived)
        {
            return ModelDb.Card<DefendIronclad>();
        }

        return character.CardPool.AllCards.FirstOrDefault(c => c.Rarity == CardRarity.Basic && c.Tags.Contains(CardTag.Defend)) ??
            ModelDb.Card<DefendIronclad>();
    }
}

public sealed class DevotedLargeCapsule : ImprovedLargeCapsule { public override int AffectionTier => 2; protected override decimal Relics => 2; }
public sealed class BelovedLargeCapsule : ImprovedLargeCapsule { public override int AffectionTier => 3; protected override decimal Relics => 2; }

public abstract class ImprovedSilkenTress : AncientAffectionRelic
{
    private bool _isUsed;

    public override Type OriginalRelicType => typeof(SilkenTress);
    public override bool IsUsedUp => IsUsed;
    protected abstract decimal GoldLossPercent { get; }
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromEnchantment<Glam>();
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("GoldLossPercent", GoldLossPercent),
        new DynamicVar("Glam", 1),
    ];

    [SavedProperty]
    public bool IsUsed
    {
        get => _isUsed;
        set
        {
            AssertMutable();
            _isUsed = value;
            if (IsUsedUp)
            {
                Status = RelicStatus.Disabled;
            }
        }
    }

    public override async Task AfterObtained()
    {
        decimal goldLoss = Math.Ceiling(Owner.Gold * DynamicVars["GoldLossPercent"].BaseValue / 100m);
        if (goldLoss > 0)
        {
            await PlayerCmd.LoseGold(goldLoss, Owner);
        }
    }

    public override bool TryModifyCardRewardOptionsLate(Player player, List<CardCreationResult> cardRewards, CardCreationOptions options)
    {
        if (player != Owner ||
            IsUsed ||
            !options.Flags.HasFlag(CardCreationFlags.IsCardReward))
        {
            return false;
        }

        Glam glam = ModelDb.Enchantment<Glam>();
        foreach (CardCreationResult cardReward in cardRewards)
        {
            CardModel card = cardReward.Card;
            if (!glam.CanEnchant(card))
            {
                continue;
            }

            CardModel enchanted = Owner.RunState.CloneCard(card);
            CardCmd.Enchant<Glam>(enchanted, DynamicVars["Glam"].BaseValue);
            cardReward.ModifyCard(enchanted, this);
        }

        return true;
    }

    public override Task AfterModifyingCardRewardOptions()
    {
        if (IsUsed)
        {
            return Task.CompletedTask;
        }

        IsUsed = true;
        return Task.CompletedTask;
    }
}

public sealed class DevotedSilkenTress : ImprovedSilkenTress { public override int AffectionTier => 2; protected override decimal GoldLossPercent => 25; }
public sealed class BelovedSilkenTress : ImprovedSilkenTress { public override int AffectionTier => 3; protected override decimal GoldLossPercent => 5; }

public abstract class ImprovedCursedPearl : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(CursedPearl);
    protected abstract decimal Gold { get; }
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromCardWithCardHoverTips<Greed>();
    protected override IEnumerable<DynamicVar> CanonicalVars => [new GoldVar((int)Gold)];

    public override async Task AfterObtained()
    {
        await CardPileCmd.AddCurseToDeck<Greed>(Owner);
        await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, Owner);
    }
}

public sealed class DevotedCursedPearl : ImprovedCursedPearl { public override int AffectionTier => 2; protected override decimal Gold => 350; }
public sealed class BelovedCursedPearl : ImprovedCursedPearl { public override int AffectionTier => 3; protected override decimal Gold => 400; }

internal static class AncientAffectionCardRewardUtil
{
    public static List<CardModel> CreateUnlockedRareChoices(Player owner, int count)
    {
        CardCreationOptions options = new CardCreationOptions(
            [owner.Character.CardPool],
            CardCreationSource.Other,
            CardRarityOddsType.Uniform,
            c => c.Rarity == CardRarity.Rare)
            .WithFlags(CardCreationFlags.NoUpgradeRoll);

        List<CardModel> choices = CardFactory.CreateForReward(owner, count, options)
            .Select(r => r.Card)
            .ToList();
        MarkCardsSeen(choices);
        return choices;
    }

    public static void MarkCardsSeen(IEnumerable<CardModel> cards)
    {
        foreach (CardModel card in cards)
        {
            SaveManager.Instance.MarkCardAsSeen(card);
        }
    }

    public static void RecordUnpickedChoices(Player owner, IEnumerable<CardModel> choices, CardModel? chosenCard)
    {
        foreach (CardModel card in choices)
        {
            if (card != chosenCard)
            {
                owner.RunState.CurrentMapPointHistoryEntry?.GetEntry(owner.NetId).CardChoices.Add(new CardChoiceHistoryEntry(card, wasPicked: false));
            }
        }
    }
}

public abstract class ImprovedHeftyTablet : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(HeftyTablet);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Options { get; }
    protected abstract bool UpgradeChosen { get; }
    protected abstract bool AddsInjury { get; }
    protected override IEnumerable<IHoverTip> ExtraHoverTips => AddsInjury ? HoverTipFactory.FromCardWithCardHoverTips<Injury>() : [];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Options)];

    public override async Task AfterObtained()
    {
        List<CardModel> choices = AncientAffectionCardRewardUtil.CreateUnlockedRareChoices(Owner, DynamicVars.Cards.IntValue);

        CardModel? chosenCard = await CardSelectCmd.FromChooseACardScreen(
            new BlockingPlayerChoiceContext(),
            choices,
            Owner,
            canSkip: true);

        List<CardModel> cards = [];
        if (chosenCard != null)
        {
            AncientAffectionCardRewardUtil.MarkCardsSeen([chosenCard]);
            if (UpgradeChosen && chosenCard.IsUpgradable)
            {
                CardCmd.Upgrade(chosenCard, CardPreviewStyle.None);
            }

            cards.Add(chosenCard);
        }

        if (AddsInjury)
        {
            cards.Add(Owner.RunState.CreateCard<Injury>(Owner));
        }

        if (cards.Count > 0)
        {
            CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(cards, PileType.Deck));
        }

        AncientAffectionCardRewardUtil.RecordUnpickedChoices(Owner, choices, chosenCard);
    }
}

public sealed class DevotedHeftyTablet : ImprovedHeftyTablet { public override int AffectionTier => 2; protected override decimal Options => 3; protected override bool UpgradeChosen => true; protected override bool AddsInjury => true; }
public sealed class BelovedHeftyTablet : ImprovedHeftyTablet { public override int AffectionTier => 3; protected override decimal Options => 3; protected override bool UpgradeChosen => true; protected override bool AddsInjury => false; }

public abstract class ImprovedWingedBoots : AncientAffectionRelic
{
    private int _timesUsed;

    public override Type OriginalRelicType => typeof(WingedBoots);
    protected abstract decimal Rooms { get; }
    public override bool IsUsedUp => TimesUsed >= DynamicVars["Rooms"].BaseValue;
    public override bool ShowCounter => !IsUsedUp;
    public override int DisplayAmount => DynamicVars["Rooms"].IntValue - TimesUsed;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Rooms", Rooms)];

    [SavedProperty]
    public int TimesUsed
    {
        get => _timesUsed;
        set
        {
            AssertMutable();
            _timesUsed = value;
            InvokeDisplayAmountChanged();
            CheckIfUsedUp();
        }
    }

#if STS2_114_API
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count == 1;
#else
    public override bool IsAllowed(IRunState runState) => runState.Players.Count == 1;
#endif

    public override bool ShouldAllowFreeTravel() => !IsUsedUp;

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (IsUsedUp || Owner.RunState.CurrentRoomCount > 1 || Owner.RunState is not RunState runState)
        {
            return Task.CompletedTask;
        }

        if (runState.VisitedMapCoords.Count <= 1)
        {
            return Task.CompletedTask;
        }

        IReadOnlyList<MapCoord> visitedMapCoords = runState.VisitedMapCoords;
        MapPoint? previousPoint = runState.Map.GetPoint(visitedMapCoords[^2]);
        MapPoint? currentPoint = Owner.RunState.CurrentMapPoint;
        if (previousPoint == null || currentPoint == null || previousPoint.Children.Contains(currentPoint))
        {
            return Task.CompletedTask;
        }

        TimesUsed++;
        return Task.CompletedTask;
    }

    private void CheckIfUsedUp()
    {
        if (IsUsedUp)
        {
            Status = RelicStatus.Disabled;
        }
    }
}

public sealed class DevotedWingedBoots : ImprovedWingedBoots { public override int AffectionTier => 2; protected override decimal Rooms => 4; }
public sealed class BelovedWingedBoots : ImprovedWingedBoots { public override int AffectionTier => 3; protected override decimal Rooms => 5; }

public abstract class ImprovedElectricShrymp : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(ElectricShrymp);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Cards { get; }
    protected abstract decimal PotionSlots { get; }
    protected abstract decimal Potions { get; }
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromEnchantment<Imbued>();
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards), new DynamicVar("PotionSlots", PotionSlots), new DynamicVar("Potions", Potions)];

    public override async Task AfterObtained()
    {
        RelicModel original = ModelDb.Relic<ElectricShrymp>().ToMutable();
        original.Owner = Owner;
        await original.AfterObtained();

        int originalSlotCount = Owner.MaxPotionCount;
        await PlayerCmd.GainMaxPotionCount(DynamicVars["PotionSlots"].IntValue, Owner);
        List<PotionModel> potions = PotionFactory.CreateRandomPotionsOutOfCombat(
            Owner,
            DynamicVars["Potions"].IntValue,
            Owner.RunState.Rng.CombatPotionGeneration).ToList();
        for (int i = 0; i < potions.Count; i++)
        {
            await PotionCmd.TryToProcure(potions[i].ToMutable(), Owner, originalSlotCount + i);
        }
    }
}

public sealed class DevotedElectricShrymp : ImprovedElectricShrymp { public override int AffectionTier => 2; protected override decimal Cards => 1; protected override decimal PotionSlots => 1; protected override decimal Potions => 1; }
public sealed class BelovedElectricShrymp : ImprovedElectricShrymp { public override int AffectionTier => 3; protected override decimal Cards => 1; protected override decimal PotionSlots => 2; protected override decimal Potions => 2; }

public abstract class ImprovedGlassEye : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(GlassEye);
    protected abstract decimal Options { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Options", Options)];

    public override async Task AfterObtained()
    {
        List<Reward> rewards = [];
        CardRarity[] rarities =
        [
            CardRarity.Common,
            CardRarity.Common,
            CardRarity.Uncommon,
            CardRarity.Uncommon,
            CardRarity.Rare,
        ];

        foreach (CardRarity rarity in rarities)
        {
            CardCreationOptions options = CardCreationOptions
                .ForNonCombatWithUniformOdds([Owner.Character.CardPool], c => c.Rarity == rarity)
                .WithFlags(CardCreationFlags.NoRarityModification);
            rewards.Add(new CardReward(options, DynamicVars["Options"].IntValue, Owner));
        }

        await RewardsCmd.OfferCustom(Owner, rewards);
    }
}

public sealed class DevotedGlassEye : ImprovedGlassEye { public override int AffectionTier => 2; protected override decimal Options => 3; }
public sealed class BelovedGlassEye : ImprovedGlassEye { public override int AffectionTier => 3; protected override decimal Options => 3; }

public abstract class ImprovedSandCastle : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(SandCastle);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Cards { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards)];

    public override Task AfterObtained()
    {
        IEnumerable<CardModel> cards = PileType.Deck.GetPile(Owner)
            .Cards
            .Where(c => c?.IsUpgradable ?? false)
            .ToList()
            .StableShuffle(Owner.RunState.Rng.Niche)
            .Take(DynamicVars.Cards.IntValue);
        NRun.Instance?.GlobalUi.GridCardPreviewContainer.ForceMaxColumnsUntilEmpty(3);
        foreach (CardModel card in cards)
        {
            CardCmd.Upgrade(card, CardPreviewStyle.GridLayout);
        }

        return Task.CompletedTask;
    }
}

public sealed class DevotedSandCastle : ImprovedSandCastle { public override int AffectionTier => 2; protected override decimal Cards => 8; }
public sealed class BelovedSandCastle : ImprovedSandCastle { public override int AffectionTier => 3; protected override decimal Cards => 10; }

public abstract class ImprovedJewelryBox : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(JewelryBox);
    public override bool HasUponPickupEffect => true;
    protected abstract bool UpgradeCard { get; }
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        AncientAffectionCardUpgradeUtil.FromCardWithCardHoverTips<Apotheosis>(UpgradeCard ? 1 : 0);

    public override async Task AfterObtained()
    {
        CardModel card = Owner.RunState.CreateCard<Apotheosis>(Owner);
        if (UpgradeCard && card.IsUpgradable)
        {
            CardCmd.Upgrade(card, CardPreviewStyle.None);
        }

        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(card, PileType.Deck), 2f);
    }
}

public sealed class DevotedJewelryBox : ImprovedJewelryBox { public override int AffectionTier => 2; protected override bool UpgradeCard => true; }
public sealed class BelovedJewelryBox : ImprovedJewelryBox { public override int AffectionTier => 3; protected override bool UpgradeCard => true; }

public abstract class ImprovedSai : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(Sai);
    protected abstract decimal Block { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(Block, ValueProp.Unpowered)];

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (Owner is not { Creature: { } creature } || !participants.Contains(creature))
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(creature, DynamicVars.Block, null);
    }
}

public sealed class DevotedSai : ImprovedSai { public override int AffectionTier => 2; protected override decimal Block => 9; }
public sealed class BelovedSai : ImprovedSai { public override int AffectionTier => 3; protected override decimal Block => 11; }

public abstract class ImprovedWarHammer : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(WarHammer);
    protected abstract decimal Cards { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards)];

    public override Task AfterCombatVictory(CombatRoom room)
    {
        if (room.RoomType != RoomType.Elite)
        {
            return Task.CompletedTask;
        }

        Flash();
        IEnumerable<CardModel> cards = PileType.Deck.GetPile(Owner)
            .Cards
            .Where(c => c.IsUpgradable)
            .ToList()
            .StableShuffle(Owner.RunState.Rng.Niche)
            .Take(DynamicVars.Cards.IntValue);
        foreach (CardModel card in cards)
        {
            CardCmd.Upgrade(card);
        }

        return Task.CompletedTask;
    }
}

public sealed class DevotedWarHammer : ImprovedWarHammer { public override int AffectionTier => 2; protected override decimal Cards => 5; }
public sealed class BelovedWarHammer : ImprovedWarHammer { public override int AffectionTier => 3; protected override decimal Cards => 6; }

public abstract class ImprovedTriBoomerang : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(TriBoomerang);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Cards { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromEnchantment<Instinct>();

    public override async Task AfterObtained()
    {
        foreach (CardModel card in await CardSelectCmd.FromDeckForEnchantment(
                     Owner,
                     ModelDb.Enchantment<Instinct>(),
                     DynamicVars.Cards.IntValue,
                     new CardSelectorPrefs(CardSelectorPrefs.EnchantSelectionPrompt, DynamicVars.Cards.IntValue)))
        {
            CardCmd.Enchant<Instinct>(card, 1m);
            NCardEnchantVfx? vfx = NCardEnchantVfx.Create(card);
            if (vfx != null)
            {
                NRun.Instance?.GlobalUi.CardPreviewContainer.AddChildSafely(vfx);
            }
        }
    }
}

public sealed class DevotedTriBoomerang : ImprovedTriBoomerang { public override int AffectionTier => 2; protected override decimal Cards => 4; }
public sealed class BelovedTriBoomerang : ImprovedTriBoomerang { public override int AffectionTier => 3; protected override decimal Cards => 5; }

public abstract class ImprovedClaws : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(Claws);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Cards { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromCardWithCardHoverTips<Maul>();

    public override async Task AfterObtained()
    {
        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 0, DynamicVars.Cards.IntValue)
        {
            Cancelable = false,
            RequireManualConfirmation = true,
        };
        List<CardTransformation> transformations = (await CardSelectCmd.FromDeckForTransformation(
                Owner,
                prefs,
                c => new CardTransformation(c, CreateMaulFromOriginal(c, forPreview: true))))
            .Select(original => new CardTransformation(original, CreateMaulFromOriginal(original, forPreview: false)))
            .ToList();
        await CardCmd.Transform(transformations, Owner.PlayerRng.Transformations);
    }

    private CardModel CreateMaulFromOriginal(CardModel original, bool forPreview)
    {
        CardModel card = forPreview ? ModelDb.Card<Maul>().ToMutable() : Owner.RunState.CreateCard<Maul>(Owner);
        if (original.IsUpgraded && card.IsUpgradable)
        {
            if (forPreview)
            {
                card.UpgradeInternal();
            }
            else
            {
                CardCmd.Upgrade(card);
            }
        }

        if (original.Enchantment is EnchantmentModel originalEnchantment)
        {
            EnchantmentModel enchantment = (EnchantmentModel)originalEnchantment.MutableClone();
            if (enchantment.CanEnchant(card))
            {
                if (forPreview)
                {
                    card.EnchantInternal(enchantment, enchantment.Amount);
                    enchantment.ModifyCard();
                }
                else
                {
                    CardCmd.Enchant(enchantment, card, enchantment.Amount);
                }
            }
        }

        return card;
    }
}

public sealed class DevotedClaws : ImprovedClaws { public override int AffectionTier => 2; protected override decimal Cards => 8; }
public sealed class BelovedClaws : ImprovedClaws { public override int AffectionTier => 3; protected override decimal Cards => 10; }

public abstract class ImprovedPaelsBlood : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(PaelsBlood);
    protected abstract decimal Cards { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards)];

    public override decimal ModifyHandDraw(Player player, decimal count) =>
        player == Owner ? count + DynamicVars.Cards.IntValue : count;
}

public sealed class DevotedPaelsBlood : ImprovedPaelsBlood { public override int AffectionTier => 2; protected override decimal Cards => 2; }
public sealed class BelovedPaelsBlood : ImprovedPaelsBlood { public override int AffectionTier => 3; protected override decimal Cards => 2; }

public abstract class ImprovedPaelsTears : AncientAffectionRelic
{
    private bool _hadLeftoverEnergy;

    public override Type OriginalRelicType => typeof(PaelsTears);
    protected abstract decimal Energy { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar((int)Energy)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.ForEnergy(this)];

    private bool HadLeftoverEnergy
    {
        get => _hadLeftoverEnergy;
        set
        {
            AssertMutable();
            _hadLeftoverEnergy = value;
        }
    }

    public override Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (Owner is { Creature: { } creature, PlayerCombatState: { } playerState } && participants.Contains(creature))
        {
            HadLeftoverEnergy = playerState.Energy > 0;
        }

        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (Owner is not { Creature: { } creature } owner || !participants.Contains(creature) || !HadLeftoverEnergy)
        {
            return;
        }

        Flash();
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, owner);
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        HadLeftoverEnergy = false;
        return Task.CompletedTask;
    }
}

public sealed class DevotedPaelsTears : ImprovedPaelsTears { public override int AffectionTier => 2; protected override decimal Energy => 2; }
public sealed class BelovedPaelsTears : ImprovedPaelsTears { public override int AffectionTier => 3; protected override decimal Energy => 3; }

public abstract class ImprovedPaelsWing : AncientAffectionRelic
{
    private bool _isActivating;
    private int _rewardsSacrificed;

    public override Type OriginalRelicType => typeof(PaelsWing);
    protected abstract decimal Sacrifices { get; }
    public override bool ShowCounter => true;
    public override int DisplayAmount => !IsActivating
        ? RewardsSacrificed % DynamicVars["Sacrifices"].IntValue
        : DynamicVars["Sacrifices"].IntValue;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Sacrifices", Sacrifices)];

    private bool IsActivating
    {
        get => _isActivating;
        set
        {
            AssertMutable();
            _isActivating = value;
            InvokeDisplayAmountChanged();
        }
    }

    [SavedProperty]
    public int RewardsSacrificed
    {
        get => _rewardsSacrificed;
        set
        {
            AssertMutable();
            _rewardsSacrificed = value;
            InvokeDisplayAmountChanged();
        }
    }

    public override bool TryModifyCardRewardAlternatives(Player player, CardReward cardReward, List<CardRewardAlternative> alternatives)
    {
        if (Owner != player)
        {
            return false;
        }

        alternatives.Add(new CardRewardAlternative("SACRIFICE", OnSacrifice, PostAlternateCardRewardAction.EndSelectionAndCompleteReward));
        return true;
    }

    public async Task OnSacrifice()
    {
        RewardsSacrificed++;
        Flash();
        if (RewardsSacrificed % DynamicVars["Sacrifices"].IntValue == 0)
        {
            _ = TaskHelper.RunSafely(DoActivateVisuals());
            RelicModel relic = AncientAffectionRelicRewardPicker.SelectOne(Owner, $"{GetType().Name}:sacrifice:{RewardsSacrificed}");
            await RelicCmd.Obtain(relic, Owner);
        }
    }

    private async Task DoActivateVisuals()
    {
        IsActivating = true;
        await Cmd.Wait(1f);
        IsActivating = false;
    }
}

public sealed class DevotedPaelsWing : ImprovedPaelsWing { public override int AffectionTier => 2; protected override decimal Sacrifices => 2; }
public sealed class BelovedPaelsWing : ImprovedPaelsWing { public override int AffectionTier => 3; protected override decimal Sacrifices => 1; }

public abstract class ImprovedPaelsFlesh : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(PaelsFlesh);
    public override int DisplayAmount => Owner.PlayerCombatState?.TurnNumber ?? 1;
    public override bool ShowCounter => CombatManager.Instance.IsInProgress && Status == RelicStatus.Normal;
    protected abstract decimal Turn { get; }
    protected abstract decimal Energy { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar((int)Energy), new DynamicVar("Turn", Turn)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.ForEnergy(this)];

    public override Task BeforeCombatStart()
    {
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (participants.Contains(Owner.Creature))
        {
            InvokeDisplayAmountChanged();
        }

        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (!participants.Contains(Owner.Creature) || Owner.PlayerCombatState == null)
        {
            return;
        }

        if (Owner.PlayerCombatState.TurnNumber >= DynamicVars["Turn"].IntValue)
        {
            Status = RelicStatus.Active;
            InvokeDisplayAmountChanged();
            Flash();
            await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        }
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }
}

public sealed class DevotedPaelsFlesh : ImprovedPaelsFlesh { public override int AffectionTier => 2; protected override decimal Turn => 2; protected override decimal Energy => 1; }
public sealed class BelovedPaelsFlesh : ImprovedPaelsFlesh { public override int AffectionTier => 3; protected override decimal Turn => 2; protected override decimal Energy => 1; }

public abstract class ImprovedPaelsTooth : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(PaelsTooth);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Cards { get; }
    protected abstract decimal Upgrades { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards), new DynamicVar("Upgrades", Upgrades)];

    public override async Task AfterObtained()
    {
        foreach (CardModel card in await CardSelectCmd.FromDeckForRemoval(
                     player: Owner,
                     prefs: new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, DynamicVars.Cards.IntValue)))
        {
            await CardPileCmd.RemoveFromDeck(card);
        }

        if (DynamicVars["Upgrades"].IntValue <= 0)
        {
            return;
        }

        IEnumerable<CardModel> upgradeTargets = await CardSelectCmd.FromDeckForUpgrade(
            Owner,
            new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, DynamicVars["Upgrades"].IntValue));
        CardCmd.Upgrade(upgradeTargets, CardPreviewStyle.HorizontalLayout);
    }
}

public sealed class DevotedPaelsTooth : ImprovedPaelsTooth { public override int AffectionTier => 2; protected override decimal Cards => 1; protected override decimal Upgrades => 1; }
public sealed class BelovedPaelsTooth : ImprovedPaelsTooth { public override int AffectionTier => 3; protected override decimal Cards => 1; protected override decimal Upgrades => 3; }

public abstract class ImprovedDiamondDiadem : AncientAffectionRelic
{
    protected abstract decimal Block { get; }

    public override Type OriginalRelicType => typeof(DiamondDiadem);
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(Block, ValueProp.Unpowered)];

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (participants.Contains(Owner.Creature) && Owner.PlayerCombatState.TurnNumber <= 1)
        {
            Flash();
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
            await PowerCmd.Apply<BlurPower>(new ThrowingPlayerChoiceContext(), Owner.Creature, 1m, Owner.Creature, null);
        }
    }
}

public sealed class DevotedDiamondDiadem : ImprovedDiamondDiadem
{
    public override int AffectionTier => 2;
    protected override decimal Block => 25;
}

public sealed class BelovedDiamondDiadem : ImprovedDiamondDiadem
{
    public override int AffectionTier => 3;
    protected override decimal Block => 30;
}

public abstract class ImprovedArchaicTooth : AncientAffectionRelic
{
    private const string StarterCardKey = "StarterCard";
    private const string AncientCardKey = "AncientCard";

    private SerializableCard? _serializableStarterCard;
    private SerializableCard? _serializableAncientCard;
    private List<IHoverTip> _extraHoverTips = [];

    public override Type OriginalRelicType => typeof(ArchaicTooth);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal PotionSlots { get; }
    protected abstract decimal Potions { get; }

    [SavedProperty]
    public SerializableCard? StarterCard
    {
        get => _serializableStarterCard;
        private set
        {
            AssertMutable();
            _serializableStarterCard = value;
            UpdateHoverTips();
        }
    }

    [SavedProperty]
    public SerializableCard? AncientCard
    {
        get => _serializableAncientCard;
        private set
        {
            AssertMutable();
            _serializableAncientCard = value;
            UpdateHoverTips();
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new StringVar(StarterCardKey),
        new StringVar(AncientCardKey),
        new DynamicVar("PotionSlots", PotionSlots),
        new DynamicVar("Potions", Potions),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => _extraHoverTips;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _extraHoverTips = [];
    }

    public bool SetupForPlayer(Player player)
    {
        AssertMutable();
        ArchaicTooth original = (ArchaicTooth)ModelDb.Relic<ArchaicTooth>().ToMutable();
        original.Owner = player;
        if (!original.SetupForPlayer(player) ||
            original.StarterCard == null ||
            original.AncientCard == null)
        {
            return false;
        }

        StarterCard = original.StarterCard;
        AncientCard = original.AncientCard;
        UpdateHoverTips();
        return true;
    }

    public void SetupForTests(SerializableCard starterCard, SerializableCard ancientCard)
    {
        AssertMutable();
        StarterCard = starterCard;
        AncientCard = ancientCard;
        UpdateHoverTips();
    }

    public override async Task AfterObtained()
    {
        ArchaicTooth original = (ArchaicTooth)ModelDb.Relic<ArchaicTooth>().ToMutable();
        original.Owner = Owner;
        if (StarterCard != null && AncientCard != null)
        {
            original.SetupForTests(StarterCard, AncientCard);
        }
        else if (!original.SetupForPlayer(Owner))
        {
            await GrantBonusPotions();
            return;
        }

        await original.AfterObtained();
        await GrantBonusPotions();
    }

    private async Task GrantBonusPotions()
    {
        int originalSlotCount = Owner.MaxPotionCount;
        await PlayerCmd.GainMaxPotionCount(DynamicVars["PotionSlots"].IntValue, Owner);
        List<PotionModel> potions = PotionFactory.CreateRandomPotionsOutOfCombat(
            Owner,
            DynamicVars["Potions"].IntValue,
            Owner.RunState.Rng.CombatPotionGeneration).ToList();
        for (int i = 0; i < potions.Count; i++)
        {
            await PotionCmd.TryToProcure(potions[i].ToMutable(), Owner, originalSlotCount + i);
        }
    }

    private void UpdateHoverTips()
    {
        _extraHoverTips.Clear();
        if (StarterCard != null)
        {
            CardModel starter = CardModel.FromSerializable(StarterCard);
            _extraHoverTips.AddRange(starter.HoverTips);
            _extraHoverTips.Add(HoverTipFactory.FromCard(starter));
            ((StringVar)DynamicVars[StarterCardKey]).StringValue = starter.Title;
        }
        if (AncientCard != null)
        {
            CardModel ancient = CardModel.FromSerializable(AncientCard);
            _extraHoverTips.AddRange(ancient.HoverTips);
            _extraHoverTips.Add(HoverTipFactory.FromCard(ancient));
            ((StringVar)DynamicVars[AncientCardKey]).StringValue = ancient.Title;
        }
    }
}

public sealed class DevotedArchaicTooth : ImprovedArchaicTooth { public override int AffectionTier => 2; protected override decimal PotionSlots => 1; protected override decimal Potions => 1; }
public sealed class BelovedArchaicTooth : ImprovedArchaicTooth { public override int AffectionTier => 3; protected override decimal PotionSlots => 2; protected override decimal Potions => 2; }

public abstract class ImprovedIronClub : AncientAffectionRelic
{
    private bool _isActivating;
    private int _cardsPlayed;

    public override Type OriginalRelicType => typeof(IronClub);
    public override string FlashSfx => "event:/sfx/ui/relic_activate_draw";
    public override bool ShowCounter => true;
    public override int DisplayAmount => !IsActivating ? CardsPlayed % DynamicVars.Cards.IntValue : DynamicVars.Cards.IntValue;
    protected abstract decimal Cards { get; }
    protected abstract decimal Draw { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards), new DynamicVar("Draw", Draw)];

    private bool IsActivating
    {
        get => _isActivating;
        set
        {
            AssertMutable();
            _isActivating = value;
            UpdateDisplay();
        }
    }

    [SavedProperty]
    public int CardsPlayed
    {
        get => _cardsPlayed;
        set
        {
            AssertMutable();
            _cardsPlayed = value;
            UpdateDisplay();
        }
    }

    private void UpdateDisplay()
    {
        if (IsActivating)
        {
            Status = RelicStatus.Normal;
        }
        else
        {
            int cards = DynamicVars.Cards.IntValue;
            Status = CardsPlayed % cards == cards - 1 ? RelicStatus.Active : RelicStatus.Normal;
        }

        InvokeDisplayAmountChanged();
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner)
        {
            return;
        }

        CardsPlayed++;
        int cards = DynamicVars.Cards.IntValue;
        if (CombatManager.Instance.IsInProgress && CardsPlayed % cards == 0)
        {
            _ = TaskHelper.RunSafely(DoActivateVisuals());
            await CardPileCmd.Draw(choiceContext, DynamicVars["Draw"].BaseValue, Owner);
        }
    }

    private async Task DoActivateVisuals()
    {
        IsActivating = true;
        Flash();
        await Cmd.Wait(1f);
        IsActivating = false;
    }
}

public sealed class DevotedIronClub : ImprovedIronClub { public override int AffectionTier => 2; protected override decimal Cards => 3; protected override decimal Draw => 1; }
public sealed class BelovedIronClub : ImprovedIronClub { public override int AffectionTier => 3; protected override decimal Cards => 3; protected override decimal Draw => 2; }

public abstract class ImprovedThrowingAxe : AncientAffectionRelic
{
    private int _usedThisCombat;

    public override Type OriginalRelicType => typeof(ThrowingAxe);
    protected abstract decimal Uses { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Uses", Uses)];

    private int UsedThisCombat
    {
        get => _usedThisCombat;
        set
        {
            AssertMutable();
            _usedThisCombat = value;
        }
    }

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is not CombatRoom)
        {
            return Task.CompletedTask;
        }

        UsedThisCombat = 0;
        Status = RelicStatus.Active;
        return Task.CompletedTask;
    }

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (UsedThisCombat >= DynamicVars["Uses"].IntValue || card.Owner != Owner)
        {
            return playCount;
        }

        return playCount + 1;
    }

    public override Task AfterModifyingCardPlayCount(CardModel card)
    {
        UsedThisCombat++;
        Flash();
        if (UsedThisCombat >= DynamicVars["Uses"].IntValue)
        {
            Status = RelicStatus.Normal;
        }

        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom _)
    {
        UsedThisCombat = 0;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }
}

public sealed class DevotedThrowingAxe : ImprovedThrowingAxe { public override int AffectionTier => 2; protected override decimal Uses => 2; }
public sealed class BelovedThrowingAxe : ImprovedThrowingAxe { public override int AffectionTier => 3; protected override decimal Uses => 2; }

public abstract class ImprovedMassiveScroll : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(MassiveScroll);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Options { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Options", Options)];

#if STS2_114_API
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;
#else
    public override bool IsAllowed(IRunState runState) => runState.Players.Count > 1;
#endif

    public override async Task AfterObtained()
    {
        IEnumerable<CardModel> customCardPool = ModelDb.CardPool<ColorlessCardPool>()
            .GetUnlockedCards(Owner.RunState.UnlockState, Owner.RunState.CardMultiplayerConstraint)
            .Concat(Owner.Character.CardPool.GetUnlockedCards(Owner.RunState.UnlockState, Owner.RunState.CardMultiplayerConstraint))
            .Where(c => c.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly);
        HashSet<ModelId> customCardIds = customCardPool.Select(card => card.Id).ToHashSet();
        CardCreationOptions options = new CardCreationOptions(
            [ModelDb.CardPool<ColorlessCardPool>(), Owner.Character.CardPool],
            CardCreationSource.Other,
            CardRarityOddsType.RegularEncounter,
            card => customCardIds.Contains(card.Id));
        List<CardModel> choices = CardFactory.CreateForReward(Owner, DynamicVars["Options"].IntValue, options)
            .Select(r => r.Card)
            .ToList();
        if (choices.Count == 0)
        {
            return;
        }

        AncientAffectionCardRewardUtil.MarkCardsSeen(choices);

        // FromChooseACardScreen throws ArgumentException above 3 cards, and this
        // relic offers 4-5. FromSimpleGrid has no such cap and keeps the same
        // multiplayer choice synchronization. MinSelect 0 preserves the skip.
        CardModel? chosenCard = (await CardSelectCmd.FromSimpleGrid(
                new BlockingPlayerChoiceContext(),
                choices,
                Owner,
                new CardSelectorPrefs(
                    new LocString("relics", "ImprovedMassiveScroll.selectionScreenPrompt"),
                    0,
                    1)))
            .FirstOrDefault();

        if (chosenCard != null)
        {
            AncientAffectionCardRewardUtil.MarkCardsSeen([chosenCard]);
            CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(chosenCard, PileType.Deck));
        }

        AncientAffectionCardRewardUtil.RecordUnpickedChoices(Owner, choices, chosenCard);
    }
}

public sealed class DevotedMassiveScroll : ImprovedMassiveScroll { public override int AffectionTier => 2; protected override decimal Options => 4; }
public sealed class BelovedMassiveScroll : ImprovedMassiveScroll { public override int AffectionTier => 3; protected override decimal Options => 5; }

internal static class AncientAffectionCardUpgradeUtil
{
    public static IEnumerable<IHoverTip> FromCardWithCardHoverTips<TCard>(int targetUpgradeLevel = 0)
        where TCard : CardModel
    {
        return FromCardWithCardHoverTips(ModelDb.Card<TCard>(), targetUpgradeLevel);
    }

    public static IEnumerable<IHoverTip> FromCardWithCardHoverTips(CardModel cardModel, int targetUpgradeLevel = 0)
    {
        CardModel card = cardModel.ToMutable();
        EnsureUpgradeEffectForPreview(card, targetUpgradeLevel);
        return new[] { HoverTipFactory.FromCard(card) }.Concat(card.HoverTips);
    }

    public static void EnsureUpgradeEffect(CardModel card, int targetUpgradeLevel, CardPreviewStyle style = CardPreviewStyle.HorizontalLayout)
    {
        if (targetUpgradeLevel <= 0)
        {
            return;
        }

        while (card.CurrentUpgradeLevel < targetUpgradeLevel && card.IsUpgradable)
        {
            CardCmd.Upgrade(card, style);
        }

        for (int applied = Math.Max(card.IsUpgraded ? 1 : 0, card.CurrentUpgradeLevel); applied < targetUpgradeLevel; applied++)
        {
            ApplyExtraUpgradeEffect(card);
        }
    }

    private static void EnsureUpgradeEffectForPreview(CardModel card, int targetUpgradeLevel)
    {
        if (targetUpgradeLevel <= 0)
        {
            return;
        }

        while (card.CurrentUpgradeLevel < targetUpgradeLevel && card.IsUpgradable)
        {
            card.UpgradeInternal();
            card.FinalizeUpgradeInternal();
        }

        for (int applied = Math.Max(card.IsUpgraded ? 1 : 0, card.CurrentUpgradeLevel); applied < targetUpgradeLevel; applied++)
        {
            ApplyExtraUpgradeEffect(card);
        }
    }

    private static void ApplyExtraUpgradeEffect(CardModel card)
    {
        MethodInfo? onUpgrade = GetOnUpgradeMethod(card.GetType());
        if (onUpgrade == null)
        {
            GD.PushWarning($"AncientAffection: cannot apply extra upgrade effect to {card.Id}; OnUpgrade was not found.");
            return;
        }

        onUpgrade.Invoke(card, null);
        card.DynamicVars.RecalculateForUpgradeOrEnchant();
        card.FinalizeUpgradeInternal();
    }

    private static MethodInfo? GetOnUpgradeMethod(Type type)
    {
        for (Type? current = type; current != null; current = current.BaseType)
        {
            MethodInfo? method = current.GetMethod("OnUpgrade", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (method != null)
            {
                return method;
            }
        }

        return null;
    }
}

[HarmonyPatch(typeof(CardModel), nameof(CardModel.MaxUpgradeLevel), MethodType.Getter)]
internal static class AncientAffectionRelaxMaxUpgradeLevelPatch
{
    private static void Postfix(CardModel __instance, ref int __result)
    {
        if (__instance is Relax or Luminesce)
        {
            __result = Math.Max(__result, 2);
        }
    }
}

public abstract class ImprovedPaelsHorn : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(PaelsHorn);
    protected abstract decimal Cards { get; }
    protected abstract decimal UpgradeLevel { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards), new DynamicVar("UpgradeLevel", UpgradeLevel)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        AncientAffectionCardUpgradeUtil.FromCardWithCardHoverTips<Relax>(DynamicVars["UpgradeLevel"].IntValue);

    public override async Task AfterObtained()
    {
        var results = new List<CardPileAddResult>();
        for (int i = 0; i < DynamicVars.Cards.IntValue; i++)
        {
            CardModel card = Owner.RunState.CreateCard<Relax>(Owner);
            AncientAffectionCardUpgradeUtil.EnsureUpgradeEffect(card, DynamicVars["UpgradeLevel"].IntValue, CardPreviewStyle.None);

            results.Add(await CardPileCmd.Add(card, PileType.Deck));
        }

        CardCmd.PreviewCardPileAdd(results, 2f);
    }
}

public sealed class DevotedPaelsHorn : ImprovedPaelsHorn { public override int AffectionTier => 2; protected override decimal Cards => 1; protected override decimal UpgradeLevel => 1; }
public sealed class BelovedPaelsHorn : ImprovedPaelsHorn { public override int AffectionTier => 3; protected override decimal Cards => 1; protected override decimal UpgradeLevel => 2; }

public abstract class ImprovedStorybook : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(Storybook);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal MaxHp { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new MaxHpVar(MaxHp)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        AncientAffectionCardUpgradeUtil.FromCardWithCardHoverTips<BrightestFlame>();

    public override async Task AfterObtained()
    {
        CardModel card = Owner.RunState.CreateCard<BrightestFlame>(Owner);
        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(card, PileType.Deck), 2f);

        await CreatureCmd.GainMaxHp(Owner.Creature, DynamicVars.MaxHp.BaseValue);
    }
}

public sealed class DevotedStorybook : ImprovedStorybook { public override int AffectionTier => 2; protected override decimal MaxHp => 7; }
public sealed class BelovedStorybook : ImprovedStorybook { public override int AffectionTier => 3; protected override decimal MaxHp => 11; }

public abstract class ImprovedTanxsWhistle : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(TanxsWhistle);
    protected abstract bool UpgradeCard { get; }
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        AncientAffectionCardUpgradeUtil.FromCardWithCardHoverTips<Whistle>(UpgradeCard ? 1 : 0);

    public override async Task AfterObtained()
    {
        CardModel card = Owner.RunState.CreateCard<Whistle>(Owner);
        if (UpgradeCard && card.IsUpgradable)
        {
            CardCmd.Upgrade(card, CardPreviewStyle.None);
        }

        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(card, PileType.Deck), 2f);
    }
}

public sealed class DevotedTanxsWhistle : ImprovedTanxsWhistle { public override int AffectionTier => 2; protected override bool UpgradeCard => true; }
public sealed class BelovedTanxsWhistle : ImprovedTanxsWhistle { public override int AffectionTier => 3; protected override bool UpgradeCard => true; }

public abstract class ImprovedYummyCookie : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(YummyCookie);
    public override bool HasUponPickupEffect => true;
    protected abstract decimal Cards { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Cards)];

    public override async Task AfterObtained()
    {
        List<CardModel> selected = (await CardSelectCmd.FromDeckForUpgrade(
                Owner,
                new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, DynamicVars.Cards.IntValue)))
            .ToList();
        foreach (CardModel card in selected)
        {
            CardCmd.Upgrade(card);
        }
    }
}

public sealed class DevotedYummyCookie : ImprovedYummyCookie { public override int AffectionTier => 2; protected override decimal Cards => 5; }
public sealed class BelovedYummyCookie : ImprovedYummyCookie { public override int AffectionTier => 3; protected override decimal Cards => 6; }

public abstract class ImprovedFiddle : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(Fiddle);
    public override bool HasUponPickupEffect => AddsRandomCurse;
    protected abstract bool AddsRandomCurse { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        return player == Owner ? count + DynamicVars.Cards.IntValue : count;
    }

    public override async Task AfterObtained()
    {
        if (!AddsRandomCurse)
        {
            return;
        }

        List<CardModel> availableCurses = ModelDb.CardPool<CurseCardPool>()
            .GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)
            .Where(card => card.CanBeGeneratedByModifiers)
            .OrderBy(card => card.Id)
            .ToList();
        CardModel? curseModel = Owner.RunState.Rng.Niche.NextItem(availableCurses);
        if (curseModel == null)
        {
            return;
        }

        CardModel curse = Owner.RunState.CreateCard(curseModel, Owner);
        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(curse, PileType.Deck), 2f);
        await Cmd.Wait(0.75f);
    }
}

public sealed class DevotedFiddle : ImprovedFiddle { public override int AffectionTier => 2; protected override bool AddsRandomCurse => true; }
public sealed class BelovedFiddle : ImprovedFiddle { public override int AffectionTier => 3; protected override bool AddsRandomCurse => false; }

public abstract class ImprovedChoicesParadox : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(ChoicesParadox);
    protected abstract decimal Options { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar((int)Options)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(CardKeyword.Retain)];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        Player? owner = Owner;
        if (owner == null || player != owner || owner.PlayerCombatState?.TurnNumber != 1)
        {
            return;
        }

        Flash();
        List<CardModel> choices = CardFactory.GetDistinctForCombat(
                owner,
                owner.Character.CardPool.GetUnlockedCards(owner.UnlockState, owner.RunState.CardMultiplayerConstraint),
                DynamicVars.Cards.IntValue,
                owner.RunState.Rng.CombatCardGeneration)
            .ToList();
        if (choices.Count == 0)
        {
            return;
        }

        foreach (CardModel choice in choices)
        {
            CardCmd.ApplyKeyword(choice, CardKeyword.Retain);
        }
        AncientAffectionCardRewardUtil.MarkCardsSeen(choices);

        foreach (CardModel chosen in await CardSelectCmd.FromSimpleGrid(choiceContext, choices, owner, new CardSelectorPrefs(L10NLookup("CHOICES_PARADOX.selectionScreenPrompt"), 1)))
        {
            AncientAffectionCardRewardUtil.MarkCardsSeen([chosen]);
            await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, owner);
        }
    }
}

public sealed class DevotedChoicesParadox : ImprovedChoicesParadox { public override int AffectionTier => 2; protected override decimal Options => 6; }
public sealed class BelovedChoicesParadox : ImprovedChoicesParadox { public override int AffectionTier => 3; protected override decimal Options => 7; }

public abstract class ImprovedJeweledMask : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(JeweledMask);

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        Player? owner = Owner;
        if (owner == null || player != owner || owner.PlayerCombatState?.TurnNumber > 1)
        {
            return;
        }

        List<CardModel> powers = PileType.Draw.GetPile(player).Cards
            .Concat(PileType.Discard.GetPile(player).Cards)
            .Where(c => c.Type == CardType.Power)
            .ToList();
        if (powers.Count == 0)
        {
            return;
        }

        List<CardModel> nonInnatePowers = powers
            .Where(c => !c.Keywords.Contains(CardKeyword.Innate))
            .ToList();
        if (nonInnatePowers.Count > 0)
        {
            powers = nonInnatePowers;
        }

        CardModel? power = player.RunState.Rng.CombatCardSelection.NextItem(powers);
        if (power == null)
        {
            return;
        }

        Flash();
        power.SetToFreeThisCombat();
        await CardPileCmd.Add(power, PileType.Hand);
    }
}

public sealed class DevotedJeweledMask : ImprovedJeweledMask { public override int AffectionTier => 2; }
public sealed class BelovedJeweledMask : ImprovedJeweledMask { public override int AffectionTier => 3; }

public abstract class ImprovedLavaRock : AncientAffectionRelic
{
    private bool _hasTriggered;

    public override Type OriginalRelicType => typeof(LavaRock);
    public override bool HasUponPickupEffect => true;
    public override bool ShowCounter => false;
    protected abstract decimal MaxHp { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Relics", 2m), new MaxHpVar(MaxHp)];

    [SavedProperty]
    public bool HasTriggered
    {
        get => _hasTriggered;
        set
        {
            AssertMutable();
            _hasTriggered = value;
            InvokeDisplayAmountChanged();
        }
    }

    public override async Task AfterObtained()
    {
        await CreatureCmd.GainMaxHp(Owner.Creature, DynamicVars.MaxHp.BaseValue);
    }

    public override bool TryModifyRewards(Player player, List<Reward> rewards, AbstractRoom? room)
    {
        if (player != Owner || room == null || room.RoomType != RoomType.Boss || Owner.RunState.CurrentActIndex != 0 || HasTriggered)
        {
            return false;
        }

        Flash();
        for (int i = 0; i < DynamicVars["Relics"].IntValue; i++)
        {
            rewards.Add(new RelicReward(player));
        }

        HasTriggered = true;
        Status = RelicStatus.Disabled;
        return true;
    }
}

public sealed class DevotedLavaRock : ImprovedLavaRock { public override int AffectionTier => 2; protected override decimal MaxHp => 3; }
public sealed class BelovedLavaRock : ImprovedLavaRock { public override int AffectionTier => 3; protected override decimal MaxHp => 5; }

public abstract class ImprovedToastyMittens : AncientAffectionRelic
{
    public override Type OriginalRelicType => typeof(ToastyMittens);
    protected abstract decimal SafeTurns { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<StrengthPower>(1m), new DynamicVar("SafeTurns", SafeTurns)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.FromPower<StrengthPower>(null),
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        Player? owner = Owner;
        if (owner == null || player != owner)
        {
            return;
        }

        Flash();
        if (owner.PlayerCombatState?.TurnNumber > DynamicVars["SafeTurns"].BaseValue)
        {
            IEnumerable<CardModel> selected = await CardSelectCmd.FromHand(
                choiceContext,
                player,
                new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, 1),
                null,
                this);
            foreach (CardModel card in selected)
            {
                await CardCmd.Exhaust(choiceContext, card);
            }
        }

        await PowerCmd.Apply<StrengthPower>(choiceContext, player.Creature, DynamicVars.Strength.BaseValue, player.Creature, null);
    }
}

public sealed class DevotedToastyMittens : ImprovedToastyMittens { public override int AffectionTier => 2; protected override decimal SafeTurns => 1; }
public sealed class BelovedToastyMittens : ImprovedToastyMittens { public override int AffectionTier => 3; protected override decimal SafeTurns => 2; }

#if STS2_BETA_API
public abstract class ImprovedDowsingRod : AncientAffectionRelic
{
    private const string RoomsKey = "Rooms";

    public override Type OriginalRelicType => typeof(DowsingRod);
    public override bool HasUponPickupEffect => true;
    protected abstract int RemainingRooms { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar(RoomsKey, RemainingRooms)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromCardWithCardHoverTips<Dowsing>();

    public override async Task AfterObtained()
    {
        Dowsing card = (Dowsing)Owner.RunState.CreateCard<Dowsing>(Owner);
        card.RoomsEntered = Math.Clamp(Dowsing.maxRooms - DynamicVars[RoomsKey].IntValue, 0, Dowsing.maxRooms - 1);
        CardCmd.PreviewCardPileAdd([await CardPileCmd.Add(card, PileType.Deck)], 2f);
    }
}

public sealed class DevotedDowsingRod : ImprovedDowsingRod { public override int AffectionTier => 2; protected override int RemainingRooms => 3; }
public sealed class BelovedDowsingRod : ImprovedDowsingRod { public override int AffectionTier => 3; protected override int RemainingRooms => 2; }

public abstract class ImprovedNeowsSacrifice : AncientAffectionRelic
{
    private const string CombatsKey = "Combats";

    public override Type OriginalRelicType => typeof(NeowsSacrifice);
    public override bool HasUponPickupEffect => true;
    protected abstract int GuiltyCombatsRemaining { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars => GuiltyCombatsRemaining > 0
        ? [new DynamicVar(CombatsKey, GuiltyCombatsRemaining)]
        : [];
    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            List<IHoverTip> tips = [HoverTipFactory.FromPotion<Ambergris>()];
            if (GuiltyCombatsRemaining > 0)
            {
                tips.AddRange(HoverTipFactory.FromCardWithCardHoverTips<Guilty>());
            }
            return tips;
        }
    }

    public override async Task AfterObtained()
    {
        await PotionCmd.TryToProcure<Ambergris>(Owner);
        if (GuiltyCombatsRemaining > 0)
        {
            Guilty card = (Guilty)Owner.RunState.CreateCard<Guilty>(Owner);
            card.CombatsSeen = Math.Clamp(Guilty.maxCombats - DynamicVars[CombatsKey].IntValue, 0, Guilty.maxCombats - 1);
            CardCmd.PreviewCardPileAdd([await CardPileCmd.Add(card, PileType.Deck)], 2f);
        }
    }
}

public sealed class DevotedNeowsSacrifice : ImprovedNeowsSacrifice { public override int AffectionTier => 2; protected override int GuiltyCombatsRemaining => 2; }
public sealed class BelovedNeowsSacrifice : ImprovedNeowsSacrifice { public override int AffectionTier => 3; protected override int GuiltyCombatsRemaining => 0; }
#endif
