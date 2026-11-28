using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using BaseLib.Abstracts;
using BaseLib.Utils.Attributes;
using MegaCrit.Sts2.Core.ValueProps;

namespace AncientAffection;

[CustomID("RED_ASCENSION_REAPER_FORM_POWER")]
public sealed class RedAscensionReaperFormPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override LocString Title => ModelDb.Power<ReaperFormPower>().Title;
    public override LocString Description => new("powers", "RedAscensionReaperFormPower.description");
    public override string? CustomPackedIconPath => ModelDb.Power<ReaperFormPower>().PackedIconPath;
    public override string? CustomBigIconPath => ModelDb.Power<ReaperFormPower>().ResolvedBigIconPath;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<DoomPower>()];

    public override async Task AfterDamageGiven(PlayerChoiceContext choiceContext, Creature? dealer, DamageResult result, ValueProp props, Creature target, CardModel? cardSource)
    {
        if (dealer != null &&
            (dealer == Owner || dealer.PetOwner?.Creature == Owner) &&
            props.IsPoweredAttack() &&
            result.UnblockedDamage > 0)
        {
            await PowerCmd.Apply<DoomPower>(choiceContext, target, result.UnblockedDamage * Amount, Owner, null);
        }
    }
}
