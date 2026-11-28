using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace AncientAffection;

public abstract class AncientGiftRelic : RelicModel
{
    private static readonly MegaCrit.Sts2.Core.Logging.Logger GiftLogger =
        new(MainFile.ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);

    public abstract string AncientKey { get; }

    protected abstract string IconSlug { get; }

    public override RelicRarity Rarity => RelicRarity.Common;

    public override bool IsAllowedInShops => true;

    public override bool HasUponPickupEffect => true;

    public override string PackedIconPath => $"{MainFile.ResPath}/images/relics/gift_{IconSlug}.webp";

    protected override string PackedIconOutlinePath => $"{MainFile.ResPath}/images/relics/gift_{IconSlug}_outline.webp";

    protected override string BigIconPath => PackedIconPath;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new GoldVar(150)];

    public override async Task AfterObtained()
    {
        Flash();
        await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, Owner);

        if (!AncientAffectionMultiplayer.IsCurrentRunRealMultiplayer() ||
            (Owner != null && AncientAffectionMultiplayer.IsLocalPlayer(Owner)))
        {
            int total = AncientAffectionStore.AddGift(AncientKey, 1);
            GiftLogger.Info($"[Gift] Obtained {GetType().Name} for {AncientKey}. held={total}");
        }
    }

    public static AncientGiftRelic? CreateForAncient(string ancientKey) =>
        ancientKey switch
        {
            AncientAffectionStore.NeowKey => ModelDb.Relic<NeowGiftRelic>(),
            AncientAffectionStore.OrobasKey => ModelDb.Relic<OrobasGiftRelic>(),
            AncientAffectionStore.NonupeipeKey => ModelDb.Relic<NonupeipeGiftRelic>(),
            AncientAffectionStore.PaelKey => ModelDb.Relic<PaelGiftRelic>(),
            AncientAffectionStore.DarvKey => ModelDb.Relic<DarvGiftRelic>(),
            AncientAffectionStore.TezcataraKey => ModelDb.Relic<TezcataraGiftRelic>(),
            AncientAffectionStore.VakuuKey => ModelDb.Relic<VakuuGiftRelic>(),
            AncientAffectionStore.TanxKey => ModelDb.Relic<TanxGiftRelic>(),
            _ => null,
        };
}

[Pool(typeof(AncientAffectionRelicPool))]
public sealed class NeowGiftRelic : AncientGiftRelic
{
    public override string AncientKey => AncientAffectionStore.NeowKey;
    protected override string IconSlug => "neow";
}

[Pool(typeof(AncientAffectionRelicPool))]
public sealed class OrobasGiftRelic : AncientGiftRelic
{
    public override string AncientKey => AncientAffectionStore.OrobasKey;
    protected override string IconSlug => "orobas";
}

[Pool(typeof(AncientAffectionRelicPool))]
public sealed class NonupeipeGiftRelic : AncientGiftRelic
{
    public override string AncientKey => AncientAffectionStore.NonupeipeKey;
    protected override string IconSlug => "nonupeipe";
}

[Pool(typeof(AncientAffectionRelicPool))]
public sealed class PaelGiftRelic : AncientGiftRelic
{
    public override string AncientKey => AncientAffectionStore.PaelKey;
    protected override string IconSlug => "pael";
}

[Pool(typeof(AncientAffectionRelicPool))]
public sealed class DarvGiftRelic : AncientGiftRelic
{
    public override string AncientKey => AncientAffectionStore.DarvKey;
    protected override string IconSlug => "darv";
}

[Pool(typeof(AncientAffectionRelicPool))]
public sealed class TezcataraGiftRelic : AncientGiftRelic
{
    public override string AncientKey => AncientAffectionStore.TezcataraKey;
    protected override string IconSlug => "tezcatara";
}

[Pool(typeof(AncientAffectionRelicPool))]
public sealed class VakuuGiftRelic : AncientGiftRelic
{
    public override string AncientKey => AncientAffectionStore.VakuuKey;
    protected override string IconSlug => "vakuu";
}

[Pool(typeof(AncientAffectionRelicPool))]
public sealed class TanxGiftRelic : AncientGiftRelic
{
    public override string AncientKey => AncientAffectionStore.TanxKey;
    protected override string IconSlug => "tanx";
}
