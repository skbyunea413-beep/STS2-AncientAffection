using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;

namespace AncientAffection;

[Pool(typeof(AncientAffectionAidCardPool))]
public abstract class AncientAffectionAidCard(int cost, CardType type, TargetType target)
    : CustomCardModel(cost, type, CardRarity.Token, target)
{
    public override CardPoolModel Pool => ModelDb.CardPool<AncientAffectionAidCardPool>();
    public override CardPoolModel VisualCardPool => ModelDb.CardPool<AncientAffectionAidCardPool>();
    public override bool CanBeGeneratedInCombat => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override IEnumerable<string> AllPortraitPaths => CustomPortraitPath == null ? [] : [CustomPortraitPath];

    protected abstract string PortraitFileName { get; }
    public override string? CustomPortraitPath => $"{MainFile.ResPath}/images/card_portraits/{PortraitFileName}";
}
