namespace AncientAffection;

internal static class AncientDialogueTier
{
    public static int FromAffection(int affection) =>
        affection switch
        {
            < 34 => 0,
            < 67 => 1,
            < AncientAffectionStore.MaxAffection => 2,
            _ => 3,
        };
}
