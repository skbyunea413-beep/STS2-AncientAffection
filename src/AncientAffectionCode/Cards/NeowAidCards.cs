using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace AncientAffection;

public sealed class NeowStartingBreath : AncientAffectionAidCard
{
    protected override string PortraitFileName => "neow_starting_breath.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(CardKeyword.Exhaust)];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HealVar(28m),
        new BlockVar(6m, ValueProp.Move)
    ];

    public NeowStartingBreath() : base(0, CardType.Skill, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay cardPlay)
    {
        await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Heal.UpgradeValueBy(5m);
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}

public sealed class NeowWhaleShadow : AncientAffectionAidCard
{
    protected override string PortraitFileName => "neow_whale_shadow.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(CardKeyword.Exhaust)];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move)
    ];

    public NeowWhaleShadow() : base(0, CardType.Attack, TargetType.AllEnemies) { }

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay cardPlay)
    {
        if (CombatState == null)
        {
            return;
        }

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
#if STS2_BETA_API
            .FromCard(this, cardPlay)
#else
            .FromCard(this)
#endif
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(ctx);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

public sealed class NeowForbiddenStrike : AncientAffectionAidCard
{
    protected override string PortraitFileName => "neow_forbidden_strike.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(null),
        HoverTipFactory.FromPower<VulnerablePower>(null),
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new DynamicVar("Weak", 1m),
        new DynamicVar("Vulnerable", 1m)
    ];

    public NeowForbiddenStrike() : base(0, CardType.Attack, TargetType.AnyEnemy) { }

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay cardPlay)
    {
        Creature? target = cardPlay.Target ?? CombatState?.HittableEnemies.FirstOrDefault();
        if (target == null)
        {
            return;
        }

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
#if STS2_BETA_API
            .FromCard(this, cardPlay)
#else
            .FromCard(this)
#endif
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(ctx);
        await PowerCmd.Apply<WeakPower>(ctx, target, DynamicVars["Weak"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<VulnerablePower>(ctx, target, DynamicVars["Vulnerable"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Weak"].UpgradeValueBy(1m);
        DynamicVars["Vulnerable"].UpgradeValueBy(1m);
    }
}

public sealed class NeowForgottenBlessing : AncientAffectionAidCard
{
    protected override string PortraitFileName => "neow_forgotten_blessing.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(CardKeyword.Exhaust)];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1),
        new EnergyVar(1)
    ];

    public NeowForgottenBlessing() : base(0, CardType.Skill, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay cardPlay)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await CardPileCmd.Draw(ctx, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
