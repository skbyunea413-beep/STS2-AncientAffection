using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;

namespace AncientAffection;

internal static class AncientAffectionRelicUpgrades
{
    private static readonly IReadOnlyDictionary<Type, Type[]> UpgradeTypes = new Dictionary<Type, Type[]>
    {
        [typeof(DistinguishedCape)] = [typeof(DevotedDistinguishedCape), typeof(BelovedDistinguishedCape)],
        [typeof(SereTalon)] = [typeof(DevotedSereTalon), typeof(BelovedSereTalon)],
        [typeof(ScrollBoxes)] = [typeof(DevotedScrollBoxes), typeof(BelovedScrollBoxes)],
        [typeof(SealOfGold)] = [typeof(DevotedSealOfGold), typeof(BelovedSealOfGold)],
        [typeof(SpikedGauntlets)] = [typeof(DevotedSpikedGauntlets), typeof(BelovedSpikedGauntlets)],
        [typeof(LeafyPoultice)] = [typeof(DevotedLeafyPoultice), typeof(BelovedLeafyPoultice)],
        [typeof(PrecariousShears)] = [typeof(DevotedPrecariousShears), typeof(BelovedPrecariousShears)],
        [typeof(PreservedFog)] = [typeof(DevotedPreservedFog), typeof(BelovedPreservedFog)],
        [typeof(NewLeaf)] = [typeof(DevotedNewLeaf), typeof(BelovedNewLeaf)],
        [typeof(PreciseScissors)] = [typeof(DevotedPreciseScissors), typeof(BelovedPreciseScissors)],
        [typeof(GoldenPearl)] = [typeof(DevotedGoldenPearl), typeof(BelovedGoldenPearl)],
        [typeof(Pomander)] = [typeof(DevotedPomander), typeof(BelovedPomander)],
        [typeof(LeadPaperweight)] = [typeof(DevotedLeadPaperweight), typeof(BelovedLeadPaperweight)],
        [typeof(ArcaneScroll)] = [typeof(DevotedArcaneScroll), typeof(BelovedArcaneScroll)],
        [typeof(LostCoffer)] = [typeof(DevotedLostCoffer), typeof(BelovedLostCoffer)],
        [typeof(PhialHolster)] = [typeof(DevotedPhialHolster), typeof(BelovedPhialHolster)],
        [typeof(NeowsTorment)] = [typeof(DevotedNeowsTorment), typeof(BelovedNeowsTorment)],
        [typeof(NeowsTalisman)] = [typeof(DevotedNeowsTalisman), typeof(BelovedNeowsTalisman)],
        [typeof(NutritiousOyster)] = [typeof(DevotedNutritiousOyster), typeof(BelovedNutritiousOyster)],
        [typeof(StoneHumidifier)] = [typeof(DevotedStoneHumidifier), typeof(BelovedStoneHumidifier)],
        [typeof(BoomingConch)] = [typeof(DevotedBoomingConch), typeof(BelovedBoomingConch)],
        [typeof(BlessedAntler)] = [typeof(DevotedBlessedAntler), typeof(BelovedBlessedAntler)],
        [typeof(BloodSoakedRose)] = [typeof(DevotedBloodSoakedRose), typeof(BelovedBloodSoakedRose)],
        [typeof(EmptyCage)] = [typeof(DevotedEmptyCage), typeof(BelovedEmptyCage)],
        [typeof(NeowsBones)] = [typeof(DevotedNeowsBones), typeof(BelovedNeowsBones)],
        [typeof(ArchaicTooth)] = [typeof(DevotedArchaicTooth), typeof(BelovedArchaicTooth)],
        [typeof(Fiddle)] = [typeof(DevotedFiddle), typeof(BelovedFiddle)],
        [typeof(ChoicesParadox)] = [typeof(DevotedChoicesParadox), typeof(BelovedChoicesParadox)],
        [typeof(JeweledMask)] = [typeof(DevotedJeweledMask), typeof(BelovedJeweledMask)],
        [typeof(LavaRock)] = [typeof(DevotedLavaRock), typeof(BelovedLavaRock)],
        [typeof(ToastyMittens)] = [typeof(DevotedToastyMittens), typeof(BelovedToastyMittens)],
        [typeof(VelvetChoker)] = [typeof(DevotedVelvetChoker), typeof(BelovedVelvetChoker)],
        [typeof(LoomingFruit)] = [typeof(DevotedLoomingFruit), typeof(BelovedLoomingFruit)],
        [typeof(AlchemicalCoffer)] = [typeof(DevotedAlchemicalCoffer), typeof(BelovedAlchemicalCoffer)],
        [typeof(FishingRod)] = [typeof(DevotedFishingRod), typeof(BelovedFishingRod)],
        [typeof(BeautifulBracelet)] = [typeof(DevotedBeautifulBracelet), typeof(BelovedBeautifulBracelet)],
        [typeof(RadiantPearl)] = [typeof(DevotedRadiantPearl), typeof(BelovedRadiantPearl)],
        [typeof(NutritiousSoup)] = [typeof(DevotedNutritiousSoup), typeof(BelovedNutritiousSoup)],
        [typeof(VeryHotCocoa)] = [typeof(DevotedVeryHotCocoa), typeof(BelovedVeryHotCocoa)],
        [typeof(Crossbow)] = [typeof(DevotedCrossbow), typeof(BelovedCrossbow)],
        [typeof(PumpkinCandle)] = [typeof(DevotedPumpkinCandle), typeof(BelovedPumpkinCandle)],
        [typeof(SmallCapsule)] = [typeof(DevotedSmallCapsule), typeof(BelovedSmallCapsule)],
        [typeof(SilverCrucible)] = [typeof(DevotedSilverCrucible), typeof(BelovedSilverCrucible)],
        [typeof(LargeCapsule)] = [typeof(DevotedLargeCapsule), typeof(BelovedLargeCapsule)],
        [typeof(SilkenTress)] = [typeof(DevotedSilkenTress), typeof(BelovedSilkenTress)],
        [typeof(PandorasBox)] = [typeof(DevotedPandorasBox), typeof(BelovedPandorasBox)],
        [typeof(BiiigHug)] = [typeof(DevotedBiiigHug), typeof(BelovedBiiigHug)],
        [typeof(ToyBox)] = [typeof(DevotedToyBox), typeof(BelovedToyBox)],
        [typeof(Kaleidoscope)] = [typeof(DevotedKaleidoscope), typeof(BelovedKaleidoscope)],
        [typeof(Sozu)] = [typeof(DevotedSozu), typeof(BelovedSozu)],
        [typeof(CursedPearl)] = [typeof(DevotedCursedPearl), typeof(BelovedCursedPearl)],
        [typeof(HeftyTablet)] = [typeof(DevotedHeftyTablet), typeof(BelovedHeftyTablet)],
        [typeof(WingedBoots)] = [typeof(DevotedWingedBoots), typeof(BelovedWingedBoots)],
        [typeof(ElectricShrymp)] = [typeof(DevotedElectricShrymp), typeof(BelovedElectricShrymp)],
        [typeof(GlassEye)] = [typeof(DevotedGlassEye), typeof(BelovedGlassEye)],
        [typeof(SandCastle)] = [typeof(DevotedSandCastle), typeof(BelovedSandCastle)],
        [typeof(JewelryBox)] = [typeof(DevotedJewelryBox), typeof(BelovedJewelryBox)],
        [typeof(Sai)] = [typeof(DevotedSai), typeof(BelovedSai)],
        [typeof(WarHammer)] = [typeof(DevotedWarHammer), typeof(BelovedWarHammer)],
        [typeof(TriBoomerang)] = [typeof(DevotedTriBoomerang), typeof(BelovedTriBoomerang)],
        [typeof(Claws)] = [typeof(DevotedClaws), typeof(BelovedClaws)],
        [typeof(PaelsBlood)] = [typeof(DevotedPaelsBlood), typeof(BelovedPaelsBlood)],
        [typeof(PaelsTears)] = [typeof(DevotedPaelsTears), typeof(BelovedPaelsTears)],
        [typeof(PaelsWing)] = [typeof(DevotedPaelsWing), typeof(BelovedPaelsWing)],
        [typeof(PaelsFlesh)] = [typeof(DevotedPaelsFlesh), typeof(BelovedPaelsFlesh)],
        [typeof(PaelsTooth)] = [typeof(DevotedPaelsTooth), typeof(BelovedPaelsTooth)],
        [typeof(DiamondDiadem)] = [typeof(DevotedDiamondDiadem), typeof(BelovedDiamondDiadem)],
        [typeof(IronClub)] = [typeof(DevotedIronClub), typeof(BelovedIronClub)],
        [typeof(ThrowingAxe)] = [typeof(DevotedThrowingAxe), typeof(BelovedThrowingAxe)],
        [typeof(PaelsHorn)] = [typeof(DevotedPaelsHorn), typeof(BelovedPaelsHorn)],
        [typeof(Storybook)] = [typeof(DevotedStorybook), typeof(BelovedStorybook)],
        [typeof(TanxsWhistle)] = [typeof(DevotedTanxsWhistle), typeof(BelovedTanxsWhistle)],
        [typeof(YummyCookie)] = [typeof(DevotedYummyCookie), typeof(BelovedYummyCookie)],
#if STS2_BETA_API
        [typeof(DowsingRod)] = [typeof(DevotedDowsingRod), typeof(BelovedDowsingRod)],
        [typeof(NeowsSacrifice)] = [typeof(DevotedNeowsSacrifice), typeof(BelovedNeowsSacrifice)],
#endif
    };

    private static readonly IReadOnlyDictionary<Type, string> ReviewedWithoutUpgradeTypes = new Dictionary<Type, string>
    {
        [typeof(Astrolabe)] = "Already transforms and upgrades 3 selected cards.",
        [typeof(BlackStar)] = "Already grants an extra relic from every elite.",
        [typeof(BrilliantScarf)] = "Cost reduction cadence is too sensitive to buff safely.",
        [typeof(CallingBell)] = "Three relic rewards plus curse is already a major reward package.",
        [typeof(DelicateFrond)] = "Already fills potion slots before each combat.",
        [typeof(Driftwood)] = "Global card reward reroll is already broad.",
        [typeof(DustyTome)] = "Already grants an upgraded Ancient card.",
        [typeof(Ectoplasm)] = "Energy relic; gold penalty mitigation would be too direct.",
        [typeof(FurCoat)] = "Already marks several combats and sets enemies to 1 HP.",
        [typeof(Glitter)] = "Enchantment reward modifier; avoid stacking enchantment improvements.",
        [typeof(GoldenCompass)] = "Already regenerates the current act into a golden path.",
        [typeof(LordsParasol)] = "Already purchases the whole shop.",
        [typeof(MassiveScroll)] = "Its multiplayer card picker only supports the original three choices safely.",
        [typeof(MeatCleaver)] = "Cook rest option is already strong; custom option copy would add UI scope.",
        [typeof(MusicBox)] = "Ethereal attack clone improvements are too easy to overbuff.",
        [typeof(PaelsClaw)] = "Deck-wide enchantment; avoid stacking enchantment improvements.",
        [typeof(PaelsEye)] = "Extra-turn relic; penalty changes are high risk.",
        [typeof(PaelsGrowth)] = "Clone enchantment and rest option; avoid stacking enchantment improvements.",
        [typeof(PaelsLegion)] = "Block doubling cooldown is too sensitive to buff safely.",
        [typeof(PhilosophersStone)] = "Energy relic; enemy Strength penalty is core balance.",
        [typeof(PrismaticGem)] = "Energy plus expanded card pools is already broad.",
        [typeof(RunicPyramid)] = "Full hand retention is already strong.",
        [typeof(SeaGlass)] = "Already offers a large cross-character card grid.",
        [typeof(SignetRing)] = "Already grants 999 Gold.",
        [typeof(SneckoEye)] = "Draw plus Confused is core balance and high variance.",
        [typeof(TouchOfOrobas)] = "Already upgrades the starter relic.",
        [typeof(WhisperingEarring)] = "Energy plus forced autoplay is too risky to tune upward.",
    };

    public static bool IsHandled(Type relicType) =>
        UpgradeTypes.ContainsKey(relicType) || ReviewedWithoutUpgradeTypes.ContainsKey(relicType);

    public static RelicModel CreateForAffection(string ancientKey, RelicModel original)
    {
        int affection = AncientAffectionStore.Get(ancientKey);
        int tier = RelicTierFromAffection(affection);
        return CreateForTier(original, tier);
    }

    public static RelicModel CreateForTier(RelicModel original, int tier)
    {
        if (tier <= 0)
        {
            return EnsureMutable(original);
        }

        if (original is ArchaicTooth archaicTooth && UpgradeTypes.TryGetValue(typeof(ArchaicTooth), out Type[]? archaicUpgrades))
        {
            int archaicIndex = Math.Clamp(tier - 1, 0, archaicUpgrades.Length - 1);
            RelicModel archaicModel = ModelDb.GetById<RelicModel>(ModelDb.GetId(archaicUpgrades[archaicIndex]));
            ImprovedArchaicTooth improvedArchaic = (ImprovedArchaicTooth)(archaicModel.IsMutable ? archaicModel : archaicModel.ToMutable());
            if (archaicTooth.StarterCard != null && archaicTooth.AncientCard != null)
            {
                improvedArchaic.SetupForTests(archaicTooth.StarterCard, archaicTooth.AncientCard);
            }
            else if (archaicTooth.Owner != null)
            {
                improvedArchaic.SetupForPlayer(archaicTooth.Owner);
            }
            return improvedArchaic;
        }

        if (original.IsMutable)
        {
            original = ModelDb.GetById<RelicModel>(original.Id);
        }

        if (!UpgradeTypes.TryGetValue(original.GetType(), out Type[]? upgrades))
        {
            return EnsureMutable(original);
        }

        int index = Math.Clamp(tier - 1, 0, upgrades.Length - 1);
        RelicModel upgraded = ModelDb.GetById<RelicModel>(ModelDb.GetId(upgrades[index]));
        return EnsureMutable(upgraded);
    }

    private static RelicModel EnsureMutable(RelicModel relic) =>
        relic.IsMutable ? relic : relic.ToMutable();

    private static int RelicTierFromAffection(int affection) =>
        affection switch
        {
            < 50 => 0,
            < AncientAffectionStore.MaxAffection => 1,
            _ => 2,
        };
}
