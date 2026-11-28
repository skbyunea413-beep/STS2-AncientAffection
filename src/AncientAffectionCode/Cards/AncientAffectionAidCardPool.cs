using BaseLib.Abstracts;
using BaseLib.Utils.Attributes;
using Godot;
using MegaCrit.Sts2.Core.Models.CardPools;

namespace AncientAffection;

[CustomID("ANCIENT_AFFECTION_AID_CARD_POOL")]
public sealed class AncientAffectionAidCardPool : CustomCardPoolModel
{
    public override bool IsShared => true;
    public override string Title => $"{MainFile.ModId}.AID";
    public override string EnergyColorName => "colorless";
    public override string CardFrameMaterialPath => "card_frame_colorless";
    public override Color DeckEntryCardColor => new Color("#62a8b8");
    public override bool IsColorless => false;
}
