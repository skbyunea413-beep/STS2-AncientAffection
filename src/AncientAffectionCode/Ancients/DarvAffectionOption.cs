using MegaCrit.Sts2.Core.Models.Events;

namespace AncientAffection;

internal static class DarvAffectionOption
{
    public static AncientAffectionOptionRule Rule => Definition.Rule;

    private static readonly AncientAffectionDefinition<Darv> Definition = new(
        AncientAffectionStore.DarvKey,
        "event:/sfx/npcs/darv/darv_endeared");
}
