using MegaCrit.Sts2.Core.Models.Events;
using STS2RitsuLib.Scaffolding.Ancients.Options;

namespace AncientAffection;

internal static class NeowAffectionOption
{
    public static ModAncientOptionRule Rule => Definition.Rule;

    private static readonly AncientAffectionDefinition<Neow> Definition = new(
        AncientAffectionStore.NeowKey,
        "event:/sfx/npcs/neow/neow_welcome");
}
