using MegaCrit.Sts2.Core.Models.Events;

namespace AncientAffection;

internal static class VakuuAffectionOption
{
    public static AncientAffectionOptionRule Rule => Definition.Rule;

    private static readonly AncientAffectionDefinition<Vakuu> Definition = new(
        AncientAffectionStore.VakuuKey,
        "");
}
