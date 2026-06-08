using MegaCrit.Sts2.Core.Models.Events;
using STS2RitsuLib.Scaffolding.Ancients.Options;

namespace AncientAffection;

internal static class NonupeipeAffectionOption
{
    public static ModAncientOptionRule Rule => Definition.Rule;

    private static readonly AncientAffectionDefinition<Nonupeipe> Definition = new(
        AncientAffectionStore.NonupeipeKey,
        "event:/sfx/npcs/nonupeipe/nonupeipe_giggle");
}
