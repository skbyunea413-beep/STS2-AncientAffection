using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Ancients.Options;

namespace AncientAffection;

internal sealed record AncientAffectionDefinition<TAncient>(
    string AncientKey,
    string Sfx)
    where TAncient : AncientEventModel
{
    public ModAncientOptionRule Rule =>
        AncientAffectionOptionFactory.CreateRule(this);
}
