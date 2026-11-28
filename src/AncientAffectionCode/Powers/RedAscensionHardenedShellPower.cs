using System;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using BaseLib.Abstracts;
using BaseLib.Utils.Attributes;
using MegaCrit.Sts2.Core.ValueProps;

namespace AncientAffection;

[CustomID("RED_ASCENSION_HARDENED_SHELL_POWER")]
public sealed class RedAscensionHardenedShellPower : CustomPowerModel
{
    private sealed class Data
    {
        public decimal DamageReceivedThisTurn;
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldScaleInMultiplayer => true;
    public override LocString Title => new("powers", "RedAscensionHardenedShellPower.title");
    public override LocString Description => new("powers", "RedAscensionHardenedShellPower.description");
    public override string? CustomPackedIconPath => ModelDb.Power<HardenedShellPower>().PackedIconPath;
    public override string? CustomBigIconPath => ModelDb.Power<HardenedShellPower>().ResolvedBigIconPath;
    public override int DisplayAmount => (int)Math.Max(0m, Amount - GetInternalData<Data>().DamageReceivedThisTurn);

    protected override object InitInternalData() => new Data();

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        UpdateSkulkingColonyInfiniteHp();
        return Task.CompletedTask;
    }

    public override decimal ModifyHpLostBeforeOstyLate(Creature target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner || amount == 0m)
        {
            return amount;
        }

        return Math.Min(amount, Math.Max(0m, Amount - GetInternalData<Data>().DamageReceivedThisTurn));
    }

    public override Task AfterModifyingHpLostBeforeOsty()
    {
        Flash();
        return Task.CompletedTask;
    }

    public override Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target == Owner && !result.WasFullyBlocked)
        {
            GetInternalData<Data>().DamageReceivedThisTurn += result.UnblockedDamage;
            InvokeDisplayAmountChanged();
            UpdateSkulkingColonyInfiniteHp();
        }

        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Player)
        {
            GetInternalData<Data>().DamageReceivedThisTurn = default;
            InvokeDisplayAmountChanged();
            UpdateSkulkingColonyInfiniteHp();
        }

        return Task.CompletedTask;
    }

    private void UpdateSkulkingColonyInfiniteHp()
    {
        if (Owner.Monster is not SkulkingColony)
        {
            return;
        }

        Owner.HpDisplay = Owner.CurrentHp > 0 && DisplayAmount <= 0
            ? HpDisplay.InfiniteWithNumbers
            : HpDisplay.Normal;
    }
}
