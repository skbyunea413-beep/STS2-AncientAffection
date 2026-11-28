using MegaCrit.Sts2.Core.Models.Events;

namespace AncientAffection;

internal static class TezcataraAffectionOption
{
    public static AncientAffectionOptionRule Rule => Definition.Rule;

    private static readonly AncientAffectionDefinition<Tezcatara> Definition = new(
        AncientAffectionStore.TezcataraKey,
        "");
}
