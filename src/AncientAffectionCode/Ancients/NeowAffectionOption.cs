using MegaCrit.Sts2.Core.Models.Events;

namespace AncientAffection;

internal static class NeowAffectionOption
{
    public static AncientAffectionOptionRule Rule => Definition.Rule;

    private static readonly AncientAffectionDefinition<Neow> Definition = new(
        AncientAffectionStore.NeowKey,
        "event:/sfx/npcs/neow/neow_welcome");
}
