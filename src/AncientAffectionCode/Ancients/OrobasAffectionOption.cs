using MegaCrit.Sts2.Core.Models.Events;
using STS2RitsuLib.Scaffolding.Ancients.Options;

namespace AncientAffection;

internal static class OrobasAffectionOption
{
    public static ModAncientOptionRule Rule => Definition.Rule;

    private static readonly AncientAffectionDefinition<Orobas> Definition = new(
        AncientAffectionStore.OrobasKey,
        "");
}
