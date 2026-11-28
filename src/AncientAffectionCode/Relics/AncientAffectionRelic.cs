using BaseLib;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;

namespace AncientAffection;

[Pool(typeof(AncientAffectionRelicPool))]
public abstract class AncientAffectionRelic : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Ancient;

    public abstract Type OriginalRelicType { get; }

    public abstract int AffectionTier { get; }

    public override LocString Title
    {
        get
        {
            if (AffectionTier <= 1)
            {
                return OriginalRelic.Title;
            }

            var title = new LocString("relics", $"AncientAffectionRelic.tier.{AffectionTier}.title");
            title.Add("Relic", OriginalRelic.Title);
            return title;
        }
    }

    public override string PackedIconPath => OriginalRelic.IconPath;

    protected override string PackedIconOutlinePath => OriginalRelic.IconPath;

    protected override string BigIconPath => OriginalRelic.IconPath;

    private RelicModel OriginalRelic => ModelDb.GetById<RelicModel>(ModelDb.GetId(OriginalRelicType));
}
