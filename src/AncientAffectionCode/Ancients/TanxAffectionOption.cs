using MegaCrit.Sts2.Core.Models.Events;

namespace AncientAffection;

internal static class TanxAffectionOption
{
    public static AncientAffectionOptionRule Rule => Definition.Rule;

    private static readonly AncientAffectionDefinition<Tanx> Definition = new(
        AncientAffectionStore.TanxKey,
        "event:/sfx/npcs/tanx/tanx_curiosity");
}
