using MegaCrit.Sts2.Core.Models.Events;
using STS2RitsuLib.Scaffolding.Ancients.Options;

namespace AncientAffection;

internal static class DarvAffectionOption
{
    public static ModAncientOptionRule Rule => Definition.Rule;

    private static readonly AncientAffectionDefinition<Darv> Definition = new(
        AncientAffectionStore.DarvKey,
        "event:/sfx/npcs/darv/darv_endeared");
}
