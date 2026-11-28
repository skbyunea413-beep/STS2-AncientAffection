using MegaCrit.Sts2.Core.Models.Events;

namespace AncientAffection;

internal static class PaelAffectionOption
{
    public static AncientAffectionOptionRule Rule => Definition.Rule;

    private static readonly AncientAffectionDefinition<Pael> Definition = new(
        AncientAffectionStore.PaelKey,
        "");
}
