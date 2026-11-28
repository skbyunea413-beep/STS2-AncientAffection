using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace AncientAffection;

[Pool(typeof(AncientAffectionRelicPool))]
public class NeowAidRelic : RelicModel
{
    private const int LowHpPercent = 50;
    private const int RecentDamagePercent = 15;
    private const int RecentDamageFlat = 10;
    private const int MissingHpFlat = 10;
    private const int CriticalHpPercent = 15;
    private const int ManyEnemyCount = 3;
    private int _lastObservedHp = -1;
    private int _unansweredHpLoss;

    private static int TriggerChancePercent => AncientAffectionStore.NeowAidTriggerChancePercent;

    [SavedProperty]
    public bool HasGrantedStartingBreath { get; set; }

    public override RelicRarity Rarity => RelicRarity.Ancient;
    public override string PackedIconPath => $"{MainFile.ResPath}/images/relics/marriage_ring.webp";
    protected override string PackedIconOutlinePath => PackedIconPath;
    protected override string BigIconPath => PackedIconPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Chance", TriggerChancePercent)];

    public override Task BeforeCombatStart()
    {
        _lastObservedHp = Owner?.Creature.CurrentHp ?? -1;
        _unansweredHpLoss = 0;
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        Player? owner = Owner;
        if (owner == null || player != owner)
        {
            return;
        }

        if (AncientAffectionMultiplayer.IsRealMultiplayer(owner))
        {
            return;
        }

        UpdateUnansweredHpLoss(owner);
        try
        {
            AidGrant? aidGrant = CreateForcedAidCard(owner);
            if (aidGrant == null && !RollForAid(owner))
            {
                return;
            }

            aidGrant ??= CreateNextAidCard(owner);
            if (aidGrant == null)
            {
                return;
            }

            if (aidGrant.Kind == AidKind.StartingBreath)
            {
                _unansweredHpLoss = 0;
                HasGrantedStartingBreath = true;
            }

            Flash();
            AncientAffectionCombatAidToast.Show(
                new LocString("relics", "NeowAidRelic.title").GetFormattedText(),
                GetAidLine(aidGrant.Kind));
            await CardPileCmd.AddGeneratedCardToCombat(aidGrant.Card, PileType.Hand, owner);
        }
        finally
        {
            _lastObservedHp = owner.Creature.CurrentHp;
        }
    }

    private static bool RollForAid(Player owner)
    {
        int chance = TriggerChancePercent;
        return chance >= 100 ||
               (chance > 0 && owner.RunState.Rng.Niche.NextDouble() < chance / 100d);
    }

    private AidGrant? CreateForcedAidCard(Player owner)
    {
        ICombatState? combatState = owner.Creature.CombatState;
        if (combatState == null)
        {
            return null;
        }

        if (!HasGrantedStartingBreath && IsCriticalHp(owner))
        {
            return CreateAidGrant(owner, combatState, AidKind.StartingBreath);
        }

        if (combatState.HittableEnemies.Count >= ManyEnemyCount)
        {
            return CreateAidGrant(owner, combatState, AidKind.WhaleShadow);
        }

        return null;
    }

    private AidGrant? CreateNextAidCard(Player owner)
    {
        ICombatState? combatState = owner.Creature.CombatState;
        if (combatState == null)
        {
            return null;
        }

        if (!HasGrantedStartingBreath && ShouldGiveStartingBreath(owner, _unansweredHpLoss))
        {
            AidGrant? urgentHeal = CreateAidGrant(owner, combatState, AidKind.StartingBreath);
            if (urgentHeal != null)
            {
                return urgentHeal;
            }
        }

        if (combatState.HittableEnemies.Count == 0)
        {
            return null;
        }

        if (combatState.HittableEnemies.Count >= ManyEnemyCount)
        {
            return CreateAidGrant(owner, combatState, AidKind.WhaleShadow);
        }

        AidKind kind = owner.RunState.Rng.Niche.NextDouble() < 0.5
            ? AidKind.ForbiddenStrike
            : AidKind.ForgottenBlessing;
        return CreateAidGrant(owner, combatState, kind);
    }

    private static AidGrant? CreateAidGrant(Player owner, ICombatState combatState, AidKind kind)
    {
        CardModel? card = kind switch
        {
            AidKind.StartingBreath => combatState.CreateCard<NeowStartingBreath>(owner),
            AidKind.WhaleShadow => combatState.CreateCard<NeowWhaleShadow>(owner),
            AidKind.ForbiddenStrike => combatState.CreateCard<NeowForbiddenStrike>(owner),
            AidKind.ForgottenBlessing => combatState.CreateCard<NeowForgottenBlessing>(owner),
            _ => null
        };

        return card == null ? null : new AidGrant(card, kind);
    }

    private static string GetAidLine(AidKind kind)
    {
        string suffix = kind switch
        {
            AidKind.StartingBreath => "starting_breath",
            AidKind.WhaleShadow => "whale_shadow",
            AidKind.ForbiddenStrike => "forbidden_strike",
            AidKind.ForgottenBlessing => "forgotten_blessing",
            _ => "forgotten_blessing"
        };

        return new LocString("relics", $"NeowAidRelic.line.{suffix}").GetFormattedText();
    }

    private void UpdateUnansweredHpLoss(Player owner)
    {
        int currentHp = owner.Creature.CurrentHp;
        if (_lastObservedHp < 0)
        {
            _lastObservedHp = currentHp;
            return;
        }

        _unansweredHpLoss += Math.Max(0, _lastObservedHp - currentHp);
    }

    private static bool ShouldGiveStartingBreath(Player owner, int unansweredHpLoss)
    {
        int currentHp = owner.Creature.CurrentHp;
        int maxHp = Math.Max(1, owner.Creature.MaxHp);
        if (currentHp >= maxHp)
        {
            return false;
        }

        int missingHp = maxHp - currentHp;
        int recentDamageThreshold = Math.Max(RecentDamageFlat, maxHp * RecentDamagePercent / 100);
        return currentHp * 100 <= maxHp * LowHpPercent ||
               missingHp >= MissingHpFlat ||
               unansweredHpLoss >= recentDamageThreshold;
    }

    private static bool IsCriticalHp(Player owner)
    {
        int currentHp = owner.Creature.CurrentHp;
        int maxHp = Math.Max(1, owner.Creature.MaxHp);
        return currentHp < maxHp && currentHp * 100 <= maxHp * CriticalHpPercent;
    }

    private enum AidKind
    {
        StartingBreath,
        WhaleShadow,
        ForbiddenStrike,
        ForgottenBlessing
    }

    private sealed record AidGrant(CardModel Card, AidKind Kind);
}
