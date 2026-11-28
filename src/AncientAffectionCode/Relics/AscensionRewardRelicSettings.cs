namespace AncientAffection;

/// <summary>
/// Stable keys for the configurable relic bursts granted by Red Ascension and Hellwalk.
/// The fixed final reward screen is deliberately not represented here.
/// </summary>
internal static class AscensionRewardRelicSettings
{
    public const string AscensionNeowAid = "ascension.neow_aid";
    public const string AscensionMoltenEgg = "ascension.molten_egg";
    public const string AscensionFrozenEgg = "ascension.frozen_egg";
    public const string AscensionToxicEgg = "ascension.toxic_egg";
    public const string AscensionMeatCleaver = "ascension.meat_cleaver";
    public const string AscensionBoomingConch = "ascension.booming_conch";
    public const string AscensionFishingRod = "ascension.fishing_rod";
    public const string AscensionStoneHumidifier = "ascension.stone_humidifier";

    public const string HellNeowAid = "hell.neow_aid";
    public const string HellMoltenEgg = "hell.molten_egg";
    public const string HellFrozenEgg = "hell.frozen_egg";
    public const string HellToxicEgg = "hell.toxic_egg";
    public const string HellMeatCleaver = "hell.meat_cleaver";
    public const string HellPaelsLegion = "hell.paels_legion";
    public const string HellLoomingFruit = "hell.looming_fruit";
    public const string HellDingyRug = "hell.dingy_rug";
    public const string HellBelovedSai = "hell.beloved_sai";
    public const string HellBelovedWingedBoots = "hell.beloved_winged_boots";
    public const string HellMembershipCard = "hell.membership_card";
    public const string HellTheCourier = "hell.the_courier";
    public const string HellBoomingConch = "hell.booming_conch";
    public const string HellStoneHumidifier = "hell.stone_humidifier";

    public static bool IsEnabled(string key, bool defaultValue) =>
        AncientAffectionStore.IsAscensionRewardRelicEnabled(key, defaultValue);

    public static void SetEnabled(string key, bool enabled) =>
        AncientAffectionStore.SetAscensionRewardRelicEnabled(key, enabled);
}
