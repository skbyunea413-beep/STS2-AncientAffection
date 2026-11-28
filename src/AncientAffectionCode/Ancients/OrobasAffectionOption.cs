using MegaCrit.Sts2.Core.Models.Events;

namespace AncientAffection;

internal static class OrobasAffectionOption
{
    public static AncientAffectionOptionRule Rule => Definition.Rule;

    private static readonly AncientAffectionDefinition<Orobas> Definition = new(
        AncientAffectionStore.OrobasKey,
        "");
}
