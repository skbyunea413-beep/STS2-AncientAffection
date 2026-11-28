using System.Collections.Generic;
using BaseLib.Abstracts;
using BaseLib.Utils.Attributes;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;

namespace AncientAffection;

/// <summary>
/// The Vakuu boss fight. It is registered but never placed in an act, so normal play is unchanged; for now it
/// is started from the developer console with `fight VAKUU_BOSS_FIGHT`. The story hook comes later.
/// </summary>
[CustomID("VAKUU_BOSS_FIGHT")]
public sealed class VakuuBossFight : CustomEncounterModel
{
    public VakuuBossFight() : base(RoomType.Boss)
    {
    }

    public override bool IsValidForAct(ActModel act) => false;

    // It never appears on a map, so it has no boss map node.
    public override MegaSkeletonDataResource? BossNodeSpineResource => null;

    public override IEnumerable<MonsterModel> AllPossibleMonsters => [ModelDb.Monster<VakuuBoss>()];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        return [(ModelDb.Monster<VakuuBoss>().ToMutable(), null)];
    }
}
