using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;

namespace AncientAffection;

internal sealed record AncientAffectionOptionRule(
    Type AncientType,
    Func<AncientEventModel, IEnumerable<EventOption>> OptionFactory)
{
    public Func<AncientEventModel, bool>? Condition { get; init; }
    public bool SkipDuplicateTextKeys { get; init; } = true;
}

internal sealed record AncientAffectionDefinition<TAncient>(
    string AncientKey,
    string Sfx)
    where TAncient : AncientEventModel
{
    public AncientAffectionOptionRule Rule =>
        AncientAffectionOptionFactory.CreateRule(this);
}
