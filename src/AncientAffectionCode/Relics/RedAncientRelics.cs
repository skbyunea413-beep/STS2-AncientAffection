using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib;
using BaseLib.Abstracts;
using BaseLib.Hooks;
using BaseLib.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace AncientAffection;

[Pool(typeof(AncientAffectionRelicPool))]
public abstract class RedAncientRelic : CustomRelicModel
{
    private const int FirstAct = 1;
    private const int MaxScalingAct = 3;

    public override RelicRarity Rarity => RelicRarity.Ancient;
    public int PreviewActNumber { get; set; } = FirstAct;
    protected abstract string RedIconBaseName { get; }
    public override string PackedIconPath => $"{MainFile.ResPath}/images/relics/{RedIconBaseName}.webp";
    protected override string PackedIconOutlinePath => $"{MainFile.ResPath}/images/relics/{RedIconBaseName}_outline.webp";
    protected override string BigIconPath => PackedIconPath;
    public virtual bool CanAppear(Player player) => true;
    public virtual void ConfigureForChoice(Player player, MegaCrit.Sts2.Core.Random.Rng rng, string ancientKey) { }
    public abstract Task Execute(Player player, int actNumber);

    public override Task AfterObtained() =>
        Owner == null ? Task.CompletedTask : Execute(Owner, CurrentActNumber(Owner));

    public static int CurrentActNumber(Player player) =>
        player.RunState.CurrentActIndex + 1;

    protected static int ActScalingStep(int actNumber) =>
        int.Clamp(actNumber, FirstAct, MaxScalingAct) - FirstAct;
}

public sealed class RedBlame : RedAncientRelic
{
    protected override string RedIconBaseName => "red_blame";
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Curses", 0)];

    public override async Task Execute(Player player, int actNumber)
    {
        List<CardModel> curses = PileType.Deck.GetPile(player).Cards
            .Where(card => card.Type == CardType.Curse)
            .ToList();
        if (curses.Count > 0)
        {
            await CardPileCmd.RemoveFromDeck(curses);
        }
    }
}

public sealed class RedTorture : RedAncientRelic
{
    private const int CardsToRemove = 3;

    protected override string RedIconBaseName => "red_torture";
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(CardsToRemove),
    ];

    public override async Task Execute(Player player, int actNumber)
    {
        IEnumerable<CardModel> selected = await CardSelectCmd.FromDeckForRemoval(
            player,
            new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, CardsToRemove));
        List<CardModel> cards = selected.ToList();
        if (cards.Count > 0)
        {
            await CardPileCmd.RemoveFromDeck(cards);
        }

    }
}

public sealed class RedExtortion : RedAncientRelic
{
    private const int GoldToGain = 500;

    protected override string RedIconBaseName => "red_extortion";
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar(GoldToGain),
    ];

    public override async Task Execute(Player player, int actNumber)
    {
        await PlayerCmd.GainGold(GoldToGain, player);
    }
}

public sealed class RedHarassment : RedAncientRelic
{
    private const int RelicsToGain = 2;
    private List<RelicModel>? _configuredRewards;

    protected override string RedIconBaseName => "red_harassment";
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Relics", RelicsToGain)];

    public override void ConfigureForChoice(Player player, MegaCrit.Sts2.Core.Random.Rng rng, string ancientKey)
    {
        _configuredRewards = SelectRewardRelics(player, rng, RelicsToGain, relic =>
            relic.Rarity is RelicRarity.Common or RelicRarity.Uncommon or RelicRarity.Rare or RelicRarity.Shop);
    }

    public override async Task Execute(Player player, int actNumber)
    {
        List<Reward> rewards = CreateRelicRewards(
            _configuredRewards ?? SelectRewardRelics(player, null, RelicsToGain, relic =>
                relic.Rarity is RelicRarity.Common or RelicRarity.Uncommon or RelicRarity.Rare or RelicRarity.Shop),
            player,
            RelicsToGain);

        await new RewardsSet(player).WithCustomRewards(rewards).WithSkippingDisallowed().Offer();
    }

    internal static List<RelicModel> SelectRewardRelics(
        Player player,
        MegaCrit.Sts2.Core.Random.Rng? rng,
        int count,
        Func<RelicModel, bool> rarityFilter)
    {
        List<RelicModel> candidates = AncientAffectionRelicRewardPicker.GetEligibleCandidates(player, rarityFilter);
        candidates.Sort((left, right) => string.CompareOrdinal(left.Id.Entry, right.Id.Entry));

        var selected = new List<RelicModel>();
        while (selected.Count < count && candidates.Count > 0)
        {
            RelicModel relic = rng == null
                ? candidates[0]
                : rng.NextItem(candidates) ?? candidates[0];
            selected.Add(relic);
            candidates.RemoveAll(candidate => candidate.Id == relic.Id);
        }

        return selected;
    }

    internal static List<Reward> CreateRelicRewards(IReadOnlyList<RelicModel> relics, Player player, int count)
    {
        List<Reward> rewards = relics
            .Take(count)
            .Select(relic => (Reward)new RelicReward(AncientAffectionRelicRewardPicker.Prepare(relic, player), player))
            .ToList();

        while (rewards.Count < count)
        {
            rewards.Add(new RelicReward(AncientAffectionRelicRewardPicker.Prepare(RelicFactory.FallbackRelic, player), player));
        }

        return rewards;
    }
}

public sealed class RedDrunkenRiot : RedAncientRelic
{
    private const int MaxHpToGain = 30;

    protected override string RedIconBaseName => "red_drunken_riot";
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new MaxHpVar(MaxHpToGain),
    ];

    public override async Task Execute(Player player, int actNumber)
    {
        await CreatureCmd.GainMaxHp(player.Creature, DynamicVars.MaxHp.BaseValue);
    }
}

public sealed class RedDesecration : RedAncientRelic
{
    private const int RewardsToOffer = 1;
    private const int CardsPerReward = 3;

    protected override string RedIconBaseName => "red_desecration";
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Rewards", RewardsToOffer),
        new CardsVar(CardsPerReward),
    ];

    public override async Task Execute(Player player, int actNumber)
    {
        List<Reward> rewards = Enumerable.Range(0, RewardsToOffer)
            .Select(_ => (Reward)new CardReward(CardCreationOptions.ForRoom(player, RoomType.Boss), CardsPerReward, player))
            .ToList();

        await new RewardsSet(player).WithCustomRewards(rewards).WithSkippingDisallowed().Offer();
    }

}

public sealed class RedEmbezzlement : RedAncientRelic
{
    private const int GoldToGain = 500;

    protected override string RedIconBaseName => "red_embezzlement";
    protected override IEnumerable<DynamicVar> CanonicalVars => [new GoldVar(GoldToGain)];

    public override async Task Execute(Player player, int actNumber)
    {
        await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, player);
    }
}

public sealed class RedContamination : RedAncientRelic
{
    private const int PotionsToGain = 5;
    private const int PotionSlotsToGain = 5;

    protected override string RedIconBaseName => "red_contamination";
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Potions", PotionsToGain),
        new DynamicVar("PotionSlots", PotionSlotsToGain),
    ];

    public override async Task Execute(Player player, int actNumber)
    {
        int originalSlotCount = player.MaxPotionCount;
        await PlayerCmd.GainMaxPotionCount(DynamicVars["PotionSlots"].IntValue, player);
        List<PotionModel> potions = PotionFactory.CreateRandomPotionsOutOfCombat(
            player,
            DynamicVars["Potions"].IntValue,
            player.RunState.Rng.CombatPotionGeneration).ToList();
        for (int i = 0; i < potions.Count; i++)
        {
            await PotionCmd.TryToProcure(potions[i].ToMutable(), player, originalSlotCount + i);
        }
    }

}

public sealed class RedStolenRest : RedAncientRelic, IHealAmountModifier
{
    private const int MaxHpToGain = 40;
    private static Creature? _initialMaxHpGainCreature;

    protected override string RedIconBaseName => "red_stolen_rest";
    protected override IEnumerable<DynamicVar> CanonicalVars => [new MaxHpVar(MaxHpToGain)];

    public override async Task Execute(Player player, int actNumber)
    {
        _initialMaxHpGainCreature = player.Creature;
        try
        {
            await CreatureCmd.GainMaxHp(player.Creature, DynamicVars.MaxHp.BaseValue);
        }
        finally
        {
            _initialMaxHpGainCreature = null;
        }
    }

    public override decimal ModifyRestSiteHealAmount(Creature creature, decimal amount) =>
        amount;

    public decimal ModifyHealMultiplicative(Creature creature, decimal amount) =>
        1;

    internal static bool ShouldBlockMaxHpGain(Creature creature) =>
        false;
}

[HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.GainMaxHp))]
internal static class RedStolenRestGainMaxHpPatch
{
    private static bool Prefix(Creature creature, ref Task __result)
    {
        if (!RedStolenRest.ShouldBlockMaxHpGain(creature))
        {
            return true;
        }

        __result = Task.CompletedTask;
        return false;
    }
}

public sealed class RedOverload : RedAncientRelic
{
    private const int EnergyToGain = 1;
    private const int CardsToDraw = 1;

    protected override string RedIconBaseName => "red_overload";
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(EnergyToGain),
        new CardsVar(CardsToDraw),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.ForEnergy(this)];

    public override Task Execute(Player player, int actNumber) => Task.CompletedTask;

    public override decimal ModifyMaxEnergy(Player player, decimal amount) =>
        player == Owner ? amount + DynamicVars.Energy.BaseValue : amount;

    public override decimal ModifyHandDrawLate(Player player, decimal count) =>
        player == Owner ? count + DynamicVars.Cards.BaseValue : count;
}

public sealed class RedShoplifting : RedAncientRelic
{
    private const int RelicsToGain = 2;
    private List<RelicModel>? _configuredRewards;

    protected override string RedIconBaseName => "red_shoplifting";
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Relics", RelicsToGain),
    ];

    public override void ConfigureForChoice(Player player, MegaCrit.Sts2.Core.Random.Rng rng, string ancientKey)
    {
        _configuredRewards = RedHarassment.SelectRewardRelics(
            player,
            rng,
            RelicsToGain,
            relic => relic.Rarity == RelicRarity.Shop);
    }

    public override async Task Execute(Player player, int actNumber)
    {
        List<Reward> rewards = RedHarassment.CreateRelicRewards(
            _configuredRewards ?? RedHarassment.SelectRewardRelics(
                player,
                null,
                RelicsToGain,
                relic => relic.Rarity == RelicRarity.Shop),
            player,
            RelicsToGain);
        await new RewardsSet(player).WithCustomRewards(rewards).WithSkippingDisallowed().Offer();
    }
}

public sealed class RedDrench : RedAncientRelic
{
    private const int PotionsToGain = 5;
    private const int PotionSlotsToGain = 5;

    protected override string RedIconBaseName => "red_drench";
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Potions", PotionsToGain),
        new DynamicVar("PotionSlots", PotionSlotsToGain),
    ];

    public override async Task Execute(Player player, int actNumber)
    {
        await PlayerCmd.GainMaxPotionCount(DynamicVars["PotionSlots"].IntValue, player);
        List<PotionModel> potions = PotionFactory.CreateRandomPotionsOutOfCombat(
            player,
            DynamicVars["Potions"].IntValue,
            player.RunState.Rng.CombatPotionGeneration).ToList();
        for (int i = 0; i < potions.Count; i++)
        {
            await PotionCmd.TryToProcure(potions[i].ToMutable(), player);
        }
    }

    public override bool ShouldProcurePotion(PotionModel potion, Player player) =>
        true;
}

public class RedAscension : RedAncientRelic
{
    protected static readonly MegaCrit.Sts2.Core.Logging.Logger Logger = new(MainFile.ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);

    private const decimal BaseEnemyHpIncreasePercent = 25m;
    private const decimal BaseEnemyDamageIncreasePercent = 60m;
    private const decimal NormalHardenedShellAmount = 20m;
    private const decimal EliteHardenedShellAmount = 40m;
    private const decimal LargeEliteHardenedShellAmount = 80m;
    private const decimal HugeEliteHardenedShellAmount = 100m;
    private const int EliteHardenedShellHpThreshold = 77;
    private const int LargeEliteHardenedShellHpThreshold = 166;
    private const int HugeEliteHardenedShellHpThreshold = 299;
    private const decimal NormalHardToKillAmount = 12m;
    private const decimal EliteHardToKillAmount = 20m;
    private const decimal LargeHardToKillAmount = 30m;
    private const decimal HugeHardToKillAmount = 40m;
    private const decimal DefaultAscensionPowerAmount = 1m;
    private const float RewardDelaySeconds = 0.06f;

    private string _savedAppliedCombatLocation = "";
    private int _savedAppliedCombatChoice = -1;
    private string _savedAppliedEnemyCombatIds = "";

    private enum CombatPowerChoice
    {
        Ritual,
        Slippery,
        ReaperForm,
        HardenedShell,
        HardToKill,
    }

    private sealed record CombatPowerRoll(
        CombatPowerChoice Choice,
        IReadOnlyList<uint> EnemyCombatIds,
        string Location,
        RoomType RoomType,
        bool IsBossCombat);

    protected override string RedIconBaseName => "red_ascension";
    protected virtual int EnemyHpIncreasePercent => AncientAffectionStore.AscensionEnemyHpIncreasePercent;
    protected virtual int EnemyDamageIncreasePercent => AncientAffectionStore.AscensionEnemyDamageIncreasePercent;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("BaseEnemyHp", EnemyHpIncreasePercent),
        new DynamicVar("BaseEnemyDamage", EnemyDamageIncreasePercent),
    ];

    [SavedProperty]
    public string SavedAppliedCombatLocation
    {
        get => _savedAppliedCombatLocation;
        set
        {
            AssertMutable();
            _savedAppliedCombatLocation = value ?? "";
        }
    }

    [SavedProperty]
    public int SavedAppliedCombatChoice
    {
        get => _savedAppliedCombatChoice;
        set
        {
            AssertMutable();
            _savedAppliedCombatChoice = value;
        }
    }

    [SavedProperty]
    public string SavedAppliedEnemyCombatIds
    {
        get => _savedAppliedEnemyCombatIds;
        set
        {
            AssertMutable();
            _savedAppliedEnemyCombatIds = value ?? "";
        }
    }

    public override bool CanAppear(Player player) =>
        !HasAscensionRelic(player);

    public override async Task Execute(Player player, int actNumber)
    {
        IReadOnlyList<Player> recipients = ModeRewardRecipients(player);
        if (recipients.Count == 0)
        {
            return;
        }

        await AncientAffectionRedChoiceImpactVfx.PlayAscensionImpact(player);
        foreach (Player recipient in recipients)
        {
            await ObtainConfiguredIfMissing<NeowAidRelic>(recipient, AscensionRewardRelicSettings.AscensionNeowAid);
            await ObtainConfiguredIfMissing<MoltenEgg>(recipient, AscensionRewardRelicSettings.AscensionMoltenEgg);
            await ObtainConfiguredIfMissing<FrozenEgg>(recipient, AscensionRewardRelicSettings.AscensionFrozenEgg);
            await ObtainConfiguredIfMissing<ToxicEgg>(recipient, AscensionRewardRelicSettings.AscensionToxicEgg);
            await ObtainConfiguredIfMissing<MeatCleaver>(recipient, AscensionRewardRelicSettings.AscensionMeatCleaver);
            await ObtainConfiguredIfMissing<BoomingConch>(recipient, AscensionRewardRelicSettings.AscensionBoomingConch, defaultEnabled: false);
            await ObtainConfiguredIfMissing<FishingRod>(recipient, AscensionRewardRelicSettings.AscensionFishingRod, defaultEnabled: false);
            await ObtainConfiguredIfMissing<StoneHumidifier>(recipient, AscensionRewardRelicSettings.AscensionStoneHumidifier, defaultEnabled: false);
            await ObtainIfMissing<BelovedNeowsBones>(recipient);
        }

        Logger.Info($"[RedAscension] granted configured mode rewards to {recipients.Count} player(s). owner={AncientAffectionMultiplayer.StablePlayerKey(player)} multiplayer={AncientAffectionMultiplayer.IsCurrentRunRealMultiplayer()}.");
    }

    public override async Task BeforeCombatStart()
    {
        if (Owner?.Creature.CombatState is not { } combatState)
        {
            return;
        }

        List<Creature> enemies = GetAscensionEnemies(combatState);
        LogCombatTargetAudit(combatState, enemies);
        if (enemies.Count == 0)
        {
            Logger.Info("[RedAscension] skipped combat start effects because no valid enemy targets were found.");
            return;
        }

        Flash();
        string location = BuildCombatLocationKey(Owner.RunState);
        if (SavedAppliedCombatLocation == location)
        {
            Logger.Warn($"[RedAscension] skipped duplicate combat start effects for saved location={location} choice={SavedAppliedCombatChoice} enemies={SavedAppliedEnemyCombatIds}.");
            return;
        }

        await BeforeApplyingAscensionCombatEffects(combatState, location);
        enemies = GetAscensionEnemies(combatState);
        LogCombatTargetAudit(combatState, enemies);
        if (enemies.Count == 0)
        {
            Logger.Info("[RedAscension] skipped combat start effects after pre-application hook because no valid enemy targets were found.");
            return;
        }

        foreach (Creature enemy in enemies)
        {
            ApplyEnemyHpIncrease(enemy, EnemyHpIncreasePercent);
        }

        if (AncientAffectionStore.AscensionEnemyBuffEffectsEnabled)
        {
            CombatPowerRoll roll = RollCombatPower(enemies);
            Logger.Info($"[RedAscension] combat roll: choice={roll.Choice} room={roll.RoomType} boss={roll.IsBossCombat} location={roll.Location} enemies={string.Join(",", roll.EnemyCombatIds)}");
            await ApplyCombatPowerRoll(roll, enemies);
            SavedAppliedCombatChoice = (int)roll.Choice;
            SavedAppliedEnemyCombatIds = string.Join(",", roll.EnemyCombatIds);
        }
        else
        {
            Logger.Info($"[RedAscension] skipped combat power roll because ascension enemy buff effects are disabled. location={location}");
            SavedAppliedCombatChoice = -1;
            SavedAppliedEnemyCombatIds = string.Join(",", enemies.Select(enemy => enemy.CombatId).Where(id => id.HasValue).Select(id => id!.Value));
        }

        SavedAppliedCombatLocation = location;
    }

    protected virtual Task BeforeApplyingAscensionCombatEffects(ICombatState combatState, string location) =>
        Task.CompletedTask;

#if STS2_BETA_API
    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
#else
    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
#endif
    {
        if (dealer == null || !IsAscensionEnemy(dealer) || !props.IsPoweredAttack())
        {
            return 1m;
        }

        return 1m + EnemyDamageIncreasePercent / 100m;
    }

    protected static bool HasAscensionRelic(Player player) =>
        player.Relics.Any(owned => owned is RedAscension or RedHellwalk);

    private static bool IsAscensionEnemy(Creature creature) =>
        creature.IsMonster
        && !creature.IsPlayer
        && creature.IsAlive
        && creature.Side == CombatSide.Enemy
        && !creature.IsPet
        && creature.PetOwner == null
        && creature.Monster is not Osty;

    protected static List<Creature> GetAscensionEnemies(ICombatState combatState) =>
        combatState.Enemies
            .Where(IsAscensionEnemy)
            .OrderBy(enemy => enemy.CombatId ?? 0)
            .ThenBy(enemy => enemy.Monster?.Id.Entry, StringComparer.Ordinal)
            .ToList();

    private static void LogCombatTargetAudit(ICombatState combatState, IReadOnlyList<Creature> selectedEnemies)
    {
        try
        {
            HashSet<uint> selectedIds = selectedEnemies
                .Select(enemy => enemy.CombatId)
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .ToHashSet();
            List<string> selected = selectedEnemies
                .Select(creature => $"{DescribeCreature(creature)}:{AscensionSelectionStatus(creature)}")
                .ToList();
            List<string> excluded = combatState.Creatures
                .Where(creature => creature.CombatId == null || !selectedIds.Contains(creature.CombatId.Value))
                .Select(creature => $"{DescribeCreature(creature)}:{AscensionExclusionReason(creature)}")
                .ToList();
            Logger.Info($"[RedAscension] target audit: selected=[{string.Join("; ", selected)}] excluded=[{string.Join("; ", excluded)}]");
        }
        catch (Exception ex)
        {
            Logger.Warn($"[RedAscension] target audit failed. {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static string DescribeCreature(Creature creature)
    {
        string id = creature.CombatId?.ToString() ?? "no_id";
        string model = creature.Monster?.Id.Entry
            ?? creature.GetType().Name;
        return $"{id}:{model}";
    }

    private static string AscensionExclusionReason(Creature creature)
    {
        if (!creature.IsMonster)
        {
            return "not_monster";
        }

        if (creature.IsPlayer)
        {
            return "player";
        }

        if (!creature.IsAlive)
        {
            return "dead";
        }

        if (creature.Side != CombatSide.Enemy)
        {
            return $"side_{creature.Side}";
        }

        if (creature.IsPet)
        {
            return "pet";
        }

        if (creature.PetOwner != null)
        {
            return "pet_owner";
        }

        if (creature.Monster is Osty)
        {
            return "osty";
        }

        return "unknown";
    }

    private static string AscensionSelectionStatus(Creature creature)
    {
        string reason = AscensionExclusionReason(creature);
        return reason == "unknown" ? "selected" : $"INVALID_{reason}";
    }

    protected static async Task ObtainWithShortDelay(RelicModel relic, Player player)
    {
        await RelicCmd.Obtain(relic, player);
        await Cmd.Wait(RewardDelaySeconds);
    }

    protected static Task ObtainIfMissing<T>(Player player) where T : RelicModel =>
        player.Relics.Any(owned => owned is T)
            ? Task.CompletedTask
            : ObtainWithShortDelay(ModelDb.Relic<T>().ToMutable(), player);

    protected static Task ObtainConfiguredIfMissing<T>(
        Player player,
        string settingKey,
        bool defaultEnabled = true) where T : RelicModel =>
        AscensionRewardRelicSettings.IsEnabled(settingKey, defaultEnabled)
            ? ObtainIfMissing<T>(player)
            : Task.CompletedTask;

    protected static IReadOnlyList<Player> ModeRewardRecipients(Player owner)
    {
        if (!AncientAffectionMultiplayer.IsCurrentRunRealMultiplayer())
        {
            return [owner];
        }

        if (!AncientAffectionMultiplayer.IsHost())
        {
            Logger.Info($"[RedAscension] skipped replicated mode reward execution on non-host. owner={AncientAffectionMultiplayer.StablePlayerKey(owner)}.");
            return [];
        }

        return owner.RunState.Players.ToList();
    }

    private static void ApplyEnemyHpIncrease(Creature enemy, decimal increasePercent)
    {
        int previousMaxHp = enemy.MaxHp;
        int scaledMaxHp = (int)Math.Ceiling(previousMaxHp * (1m + increasePercent / 100m));
        if (scaledMaxHp <= previousMaxHp)
        {
            return;
        }

        int gainedHp = scaledMaxHp - previousMaxHp;
        enemy.SetMaxHpInternal(scaledMaxHp);
        enemy.SetCurrentHpInternal(enemy.CurrentHp + gainedHp);
    }

    private CombatPowerRoll RollCombatPower(IReadOnlyList<Creature> enemies)
    {
        RoomType roomType = Owner?.RunState.CurrentRoom?.RoomType ?? RoomType.Monster;
        List<CombatPowerChoice> choices =
        [
            CombatPowerChoice.Ritual,
            CombatPowerChoice.Slippery,
            CombatPowerChoice.ReaperForm,
            CombatPowerChoice.HardenedShell,
            CombatPowerChoice.HardToKill,
        ];

        CombatPowerChoice choice = IsBossCombat(roomType)
            ? CombatPowerChoice.ReaperForm
            : SelectCombatPowerChoice(choices, roomType);
        return new CombatPowerRoll(
            choice,
            enemies
                .Select(enemy => enemy.CombatId)
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .ToList(),
            BuildCombatLocationKey(Owner?.RunState),
            roomType,
            IsBossCombat(roomType));
    }

    private async Task ApplyCombatPowerRoll(CombatPowerRoll roll, IReadOnlyList<Creature> enemies)
    {
        var context = new ThrowingPlayerChoiceContext();
        switch (roll.Choice)
        {
            case CombatPowerChoice.Ritual:
                await PowerCmd.Apply<RitualPower>(context, enemies, DefaultAscensionPowerAmount, null, null);
                break;
            case CombatPowerChoice.Slippery:
                await PowerCmd.Apply<SlipperyPower>(context, enemies, DefaultAscensionPowerAmount, null, null);
                break;
            case CombatPowerChoice.ReaperForm:
                await PowerCmd.Apply<RedAscensionReaperFormPower>(context, enemies, DefaultAscensionPowerAmount, null, null);
                break;
            case CombatPowerChoice.HardenedShell:
                await ApplyHardenedShellPower(context, enemies);
                break;
            case CombatPowerChoice.HardToKill:
                await ApplyHardToKillPower(context, enemies);
                break;
        }
    }

    private bool IsBossCombat(RoomType roomType)
    {
        if (roomType == RoomType.Boss)
        {
            return true;
        }

        IRunState? runState = Owner?.RunState;
        return runState?.CurrentMapCoord is { } coord
            && runState.Map.GetPoint(coord)?.PointType == MapPointType.Boss;
    }

    protected static string BuildCombatLocationKey(IRunState? runState)
    {
        if (runState == null)
        {
            return "no_run";
        }

        string coord = runState.CurrentMapCoord is { } mapCoord
            ? $"{mapCoord.row},{mapCoord.col}"
            : "no_coord";
        return $"act={runState.CurrentActIndex}:floor={runState.ActFloor}:room={runState.CurrentRoomCount}:coord={coord}";
    }

    private static async Task ApplyHardenedShellPower(
        ThrowingPlayerChoiceContext context,
        IReadOnlyList<Creature> enemies)
    {
        foreach (IGrouping<decimal, Creature> group in enemies.GroupBy(HardenedShellAmountFor))
        {
            await PowerCmd.Apply<RedAscensionHardenedShellPower>(context, group.ToList(), group.Key, null, null);
        }
    }

    private static async Task ApplyHardToKillPower(
        ThrowingPlayerChoiceContext context,
        IReadOnlyList<Creature> enemies)
    {
        foreach (IGrouping<decimal, Creature> group in enemies.GroupBy(HardToKillAmountFor))
        {
            await PowerCmd.Apply<HardToKillPower>(context, group.ToList(), group.Key, null, null);
        }
    }

    private CombatPowerChoice SelectCombatPowerChoice(IReadOnlyList<CombatPowerChoice> choices, RoomType roomType)
    {
        if (choices.Count == 0)
        {
            return CombatPowerChoice.Ritual;
        }

        IRunState? runState = Owner?.RunState;
#if STS2_109_API
        ulong seed = runState?.Rng.Seed ?? 0UL;
#else
        uint seed = runState?.Rng.Seed ?? 0U;
#endif
        string location = BuildCombatLocationKey(runState);
        var rng = new MegaCrit.Sts2.Core.Random.Rng(
            seed,
            $"{MainFile.ModId}:red_ascension_combat_power:{roomType}:{location}");
        return choices[rng.NextInt(choices.Count)];
    }

    private static decimal HardenedShellAmountFor(Creature enemy) =>
        enemy.MaxHp switch
        {
            >= HugeEliteHardenedShellHpThreshold => HugeEliteHardenedShellAmount,
            >= LargeEliteHardenedShellHpThreshold => LargeEliteHardenedShellAmount,
            >= EliteHardenedShellHpThreshold => EliteHardenedShellAmount,
            _ => NormalHardenedShellAmount,
        };

    private static decimal HardToKillAmountFor(Creature enemy) =>
        enemy.MaxHp switch
        {
            >= HugeEliteHardenedShellHpThreshold => HugeHardToKillAmount,
            >= LargeEliteHardenedShellHpThreshold => LargeHardToKillAmount,
            >= EliteHardenedShellHpThreshold => EliteHardToKillAmount,
            _ => NormalHardToKillAmount,
        };
}

[HarmonyPatch(typeof(EncounterModel), nameof(EncounterModel.GenerateMonstersWithSlots))]
internal static class RedHellwalkEncounterGenerationPatch
{
    private static readonly MegaCrit.Sts2.Core.Logging.Logger HellLogger = new(MainFile.ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);
    private static readonly System.Reflection.FieldInfo MonstersWithSlotsField =
        AccessTools.Field(typeof(EncounterModel), "_monstersWithSlots");

    private static void Postfix(EncounterModel __instance, IRunState runState)
    {
        if (__instance.RoomType is not (RoomType.Monster or RoomType.Elite) ||
            runState.Players.All(player => player.Relics.All(relic => relic is not RedHellwalk)))
        {
            return;
        }

        IReadOnlyList<(MonsterModel, string?)> existing = __instance.MonstersWithSlots;
        string? slot = SelectExtraSlot(__instance, existing);
        if (__instance.Slots.Count > 0 && slot == null)
        {
            HellLogger.Info($"[RedHellwalk] skipped encounter extra enemy because no empty slot exists. encounter={__instance.Id.Entry}");
            return;
        }

        List<MonsterModel> candidates = GetCurrentEncounterExtraMonsterCandidates(__instance, existing).ToList();
        if (candidates.Count == 0)
        {
            candidates = existing
                .Select(entry => entry.Item1.CanonicalInstance)
                .Where(monster => monster is not null)
                .DistinctBy(monster => monster.Id.Entry)
                .OrderBy(monster => monster.Id.Entry, StringComparer.Ordinal)
                .ToList()!;
        }

        if (candidates.Count == 0)
        {
            HellLogger.Info($"[RedHellwalk] skipped encounter extra enemy because current encounter has no candidate. encounter={__instance.Id.Entry}");
            return;
        }

        string location = BuildHellEncounterLocationKey(runState);
#if STS2_109_API
        ulong seed = runState.Rng.Seed;
#else
        uint seed = runState.Rng.Seed;
#endif
        var rng = new MegaCrit.Sts2.Core.Random.Rng(
            seed,
            $"{MainFile.ModId}:red_hellwalk_generate_extra_enemy:{location}:{__instance.Id.Entry}");
        MonsterModel selected = candidates[rng.NextInt(candidates.Count)];

        List<(MonsterModel, string?)> updated = existing.ToList();
        updated.Add((selected.ToMutable(), slot));
        MonstersWithSlotsField.SetValue(__instance, updated);
        HellLogger.Info($"[RedHellwalk] generated extra enemy {selected.Id.Entry} in encounter={__instance.Id.Entry} slot={slot ?? "null"} location={location}");
    }

    private static string? SelectExtraSlot(
        EncounterModel encounter,
        IReadOnlyList<(MonsterModel, string?)> existing)
    {
        if (encounter.Slots.Count == 0)
        {
            return null;
        }

        HashSet<string> usedSlots = existing
            .Select(entry => entry.Item2)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        return encounter.Slots.FirstOrDefault(slot => !usedSlots.Contains(slot));
    }

    private static IEnumerable<MonsterModel> GetCurrentEncounterExtraMonsterCandidates(
        EncounterModel encounter,
        IReadOnlyList<(MonsterModel, string?)> existing)
    {
        HashSet<string> existingMonsterIds = existing
            .Select(entry => entry.Item1.Id.Entry)
            .ToHashSet(StringComparer.Ordinal);
        return encounter.AllPossibleMonsters
            .Where(monster => !existingMonsterIds.Contains(monster.Id.Entry))
            .OrderBy(monster => monster.Id.Entry, StringComparer.Ordinal);
    }

    private static string BuildHellEncounterLocationKey(IRunState runState)
    {
        string coord = runState.CurrentMapCoord is { } mapCoord
            ? $"{mapCoord.row},{mapCoord.col}"
            : "no_coord";
        return $"act={runState.CurrentActIndex}:floor={runState.ActFloor}:room={runState.CurrentRoomCount}:coord={coord}";
    }
}

public sealed class RedHellwalk : RedAscension
{
    internal const int CombatCardRewardOptions = 5;

    protected override string RedIconBaseName => "red_hellwalk";
    public override string PackedIconPath => $"{MainFile.ResPath}/images/relics/red_hellwalk.png";
    protected override string PackedIconOutlinePath => PackedIconPath;
    protected override string BigIconPath => PackedIconPath;
    protected override int EnemyHpIncreasePercent => AncientAffectionStore.HellModeEnemyHpIncreasePercent;
    protected override int EnemyDamageIncreasePercent => AncientAffectionStore.HellModeEnemyDamageIncreasePercent;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("BaseEnemyHp", EnemyHpIncreasePercent),
        new DynamicVar("BaseEnemyDamage", EnemyDamageIncreasePercent),
        new CardsVar(CombatCardRewardOptions),
    ];

    public override bool CanAppear(Player player) =>
        !HasAscensionRelic(player);

    public override async Task Execute(Player player, int actNumber)
    {
        IReadOnlyList<Player> recipients = ModeRewardRecipients(player);
        if (recipients.Count == 0)
        {
            return;
        }

        await AncientAffectionRedChoiceImpactVfx.PlayAscensionImpact(player);
        foreach (Player recipient in recipients)
        {
            await ObtainConfiguredIfMissing<HellNeowAidRelic>(recipient, AscensionRewardRelicSettings.HellNeowAid);
            await ObtainConfiguredIfMissing<MoltenEgg>(recipient, AscensionRewardRelicSettings.HellMoltenEgg);
            await ObtainConfiguredIfMissing<FrozenEgg>(recipient, AscensionRewardRelicSettings.HellFrozenEgg);
            await ObtainConfiguredIfMissing<ToxicEgg>(recipient, AscensionRewardRelicSettings.HellToxicEgg);
            await ObtainConfiguredIfMissing<MeatCleaver>(recipient, AscensionRewardRelicSettings.HellMeatCleaver);
            await ObtainConfiguredIfMissing<MegaCrit.Sts2.Core.Models.Relics.PaelsLegion>(recipient, AscensionRewardRelicSettings.HellPaelsLegion);
            await ObtainConfiguredIfMissing<LoomingFruit>(recipient, AscensionRewardRelicSettings.HellLoomingFruit);
            await ObtainConfiguredIfMissing<DingyRug>(recipient, AscensionRewardRelicSettings.HellDingyRug);
            await ObtainConfiguredIfMissing<BelovedSai>(recipient, AscensionRewardRelicSettings.HellBelovedSai);
            await ObtainConfiguredIfMissing<BelovedWingedBoots>(recipient, AscensionRewardRelicSettings.HellBelovedWingedBoots);
            await ObtainConfiguredIfMissing<MembershipCard>(recipient, AscensionRewardRelicSettings.HellMembershipCard, defaultEnabled: false);
            await ObtainConfiguredIfMissing<TheCourier>(recipient, AscensionRewardRelicSettings.HellTheCourier, defaultEnabled: false);
            await ObtainConfiguredIfMissing<BoomingConch>(recipient, AscensionRewardRelicSettings.HellBoomingConch, defaultEnabled: false);
            await ObtainConfiguredIfMissing<StoneHumidifier>(recipient, AscensionRewardRelicSettings.HellStoneHumidifier, defaultEnabled: false);
        }

        foreach (Player recipient in recipients)
        {
            await ObtainIfMissing<BelovedNeowsBones>(recipient);
        }

        Logger.Info($"[RedHellwalk] granted configured mode rewards and one BelovedNeowsBones to {recipients.Count} player(s). owner={AncientAffectionMultiplayer.StablePlayerKey(player)} multiplayer={AncientAffectionMultiplayer.IsCurrentRunRealMultiplayer()}.");
    }

    internal static bool TryEnchantRewardCard(Player owner, CardModel card, RelicModel source, out CardModel? enchanted)
    {
        enchanted = null;
        List<EnchantmentModel> candidates = GetRewardEnchantmentCandidates(card);
        if (candidates.Count == 0)
        {
            return false;
        }

        EnchantmentModel? rolled = owner.PlayerRng.Rewards.NextItem(candidates);
        if (rolled == null)
        {
            return false;
        }

        EnchantmentModel primary = rolled.ToMutable();
        decimal amount = RollRewardEnchantmentAmount(owner, primary);

        enchanted = owner.RunState.CloneCard(card);
        CardCmd.Enchant(primary, enchanted, amount);
        return true;
    }

    private static List<EnchantmentModel> GetRewardEnchantmentCandidates(CardModel card)
    {
        return ModelDb.DebugEnchantments
            .Where(IsRewardEnchantmentCandidate)
            .Where(enchantment => enchantment.CanEnchant(card))
            .Where(enchantment => IsRewardEnchantmentSuitableForCard(enchantment, card))
            .ToList();
    }

    private static decimal RollRewardEnchantmentAmount(Player owner, EnchantmentModel enchantment)
    {
        var rng = owner.PlayerRng.Rewards;
        return enchantment switch
        {
            Adroit or Nimble => rng.NextInt(5, 8),
            Swift => rng.NextInt(2, 4),
            Sharp or Vigorous or Momentum => rng.NextInt(4, 7),
            _ => 1m,
        };
    }

    private static bool IsRewardEnchantmentSuitableForCard(EnchantmentModel enchantment, CardModel card)
    {
        if (enchantment is RoyallyApproved or Clone or PerfectFit or Steady)
        {
            return false;
        }

        if (enchantment is Slither)
        {
            return card.EnergyCost.Canonical >= 3;
        }

        if (enchantment is Inky)
        {
            return card.Type == CardType.Attack &&
                // Inky reads CardPlay.Target. RandomEnemy cards intentionally do
                // not have a player-selected target, so applying Inky would add
                // an invalid target-selection flow to an otherwise random hit.
                card.TargetType is TargetType.AnyEnemy or TargetType.AllEnemies;
        }

        return true;
    }

    private static bool IsRewardEnchantmentCandidate(EnchantmentModel enchantment)
    {
        Type type = enchantment.GetType();
        return enchantment is not DeprecatedEnchantment
            && type.Namespace?.Contains(".Mocks", StringComparison.OrdinalIgnoreCase) != true
            && !enchantment.Id.Entry.Contains("DEPRECATED", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsCombatRewardRoom(RoomType roomType) =>
        roomType is RoomType.Monster or RoomType.Elite or RoomType.Boss;
}

[Pool(typeof(AncientAffectionRelicPool))]
public sealed class HellNeowAidRelic : NeowAidRelic
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Chance", AncientAffectionStore.NeowAidTriggerChancePercent),
        new CardsVar(RedHellwalk.CombatCardRewardOptions),
    ];

    public override bool TryModifyRewards(Player player, List<Reward> rewards, AbstractRoom? room)
    {
        if (player != Owner || room == null || !RedHellwalk.IsCombatRewardRoom(room.RoomType))
        {
            return false;
        }

        bool modified = false;
        for (int i = 0; i < rewards.Count; i++)
        {
            if (rewards[i] is not CardReward)
            {
                continue;
            }

            CardCreationOptions options = CardCreationOptions.ForRoom(player, room.RoomType);
#if STS2_BETA_API
            options = options.WithFlags(CardCreationFlags.IsFromCombat);
#endif
            rewards[i] = new CardReward(options, RedHellwalk.CombatCardRewardOptions, player);
            modified = true;
        }

        return modified;
    }

    public override bool TryModifyCardRewardOptionsLate(Player player, List<CardCreationResult> cardRewards, CardCreationOptions options)
    {
        if (player != Owner || !options.Flags.HasFlag(CardCreationFlags.IsCardReward))
        {
            return false;
        }

        bool modified = false;
        foreach (CardCreationResult cardReward in cardRewards)
        {
            if (!RedHellwalk.TryEnchantRewardCard(player, cardReward.Card, this, out CardModel? enchanted) ||
                enchanted == null)
            {
                continue;
            }

            // Do not register this relic as a presentation modifier. The reward
            // screen flashes every modifying relic on every card, producing a
            // very loud repeated effect when all five cards are enchanted.
            cardReward.ModifyCard(enchanted);
            modified = true;
        }

        return modified;
    }
}
