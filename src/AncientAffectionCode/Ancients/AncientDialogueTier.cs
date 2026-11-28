using MegaCrit.Sts2.Core.Localization;

namespace AncientAffection;

internal static class AncientDialogueTier
{
    public static int FromAncientKey(string ancientKey, string? characterKey = null) =>
        AncientAffectionStore.IsMarried(ancientKey, characterKey)
            ? AncientAffectionStore.MarriageTier
            : FromAffection(AncientAffectionStore.Get(ancientKey, characterKey));

    public static int FromAffection(int affection) =>
        affection switch
        {
            <= -67 => -2,
            < 0 => -1,
            < 34 => 0,
            < 67 => 1,
            < AncientAffectionStore.MaxAffection => 2,
            _ => 3,
        };

    public static List<string> CollectSequentialKeys(string baseKey)
    {
        var keys = new List<string>(3) { baseKey };
        for (int subIndex = 1; subIndex <= 12; subIndex++)
        {
            string continuationKey = $"{baseKey}.{subIndex}";
            if (!LocString.Exists("ancients", continuationKey))
            {
                break;
            }

            keys.Add(continuationKey);
        }

        return keys;
    }
}
