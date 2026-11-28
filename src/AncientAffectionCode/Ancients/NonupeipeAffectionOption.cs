using MegaCrit.Sts2.Core.Models.Events;

namespace AncientAffection;

internal static class NonupeipeAffectionOption
{
    public static AncientAffectionOptionRule Rule => Definition.Rule;

    private static readonly AncientAffectionDefinition<Nonupeipe> Definition = new(
        AncientAffectionStore.NonupeipeKey,
        "event:/sfx/npcs/nonupeipe/nonupeipe_giggle");
}
