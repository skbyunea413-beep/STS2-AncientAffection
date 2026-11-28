using BaseLib.Abstracts;
using BaseLib.Utils.Attributes;

namespace AncientAffection;

[CustomID("ANCIENT_AFFECTION_RELIC_POOL")]
public sealed class AncientAffectionRelicPool : CustomRelicPoolModel
{
    public override bool IsShared => true;
    public override string EnergyColorName => "ancient_affection";
}
