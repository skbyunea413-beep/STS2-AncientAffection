using MegaCrit.Sts2.Core.Models.Events;
using STS2RitsuLib.Scaffolding.Ancients.Options;

namespace AncientAffection;

internal static class TezcataraAffectionOption
{
    public static ModAncientOptionRule Rule => Definition.Rule;

    private static readonly AncientAffectionDefinition<Tezcatara> Definition = new(
        AncientAffectionStore.TezcataraKey,
        "");
}
