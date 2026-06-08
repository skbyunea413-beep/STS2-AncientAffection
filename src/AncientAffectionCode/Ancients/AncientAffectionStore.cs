using STS2RitsuLib.Data;
using STS2RitsuLib.Utils.Persistence;

namespace AncientAffection;

internal static class AncientAffectionStore
{
    public const string NeowKey = "NEOW";
    public const string OrobasKey = "OROBAS";
    public const string NonupeipeKey = "NONUPEIPE";
    public const string PaelKey = "PAEL";
    public const string DarvKey = "DARV";
    public const string TezcataraKey = "TEZCATARA";
    public const string VakuuKey = "VAKUU";
    public const int MaxAffection = 100;

    public static readonly IReadOnlyList<string> AncientKeys =
    [
        NeowKey,
        OrobasKey,
        NonupeipeKey,
        PaelKey,
        DarvKey,
        TezcataraKey,
        VakuuKey,
    ];

    private const string DataKey = "ancient_affection";
    private const string FileName = "ancient_affection.json";

    private static bool _isRegistered;

    private static ModDataStore Store => ModDataStore.For(MainFile.ModId);

    public static void RegisterDataStore()
    {
        if (_isRegistered)
        {
            return;
        }

        Store.Register(DataKey, FileName, SaveScope.Profile, () => new Data(), autoCreateIfMissing: true);
        _isRegistered = true;
    }

    public static AffectionChange Increment(string ancientKey, int amount)
    {
        RegisterDataStore();

        if (string.IsNullOrWhiteSpace(ancientKey))
        {
            ancientKey = NeowKey;
        }

        var change = new AffectionChange(0, 0, 0);
        Store.Modify<Data>(DataKey, data =>
        {
            data.AffectionByAncient.TryGetValue(ancientKey, out int current);
            int value = Math.Clamp(current + amount, 0, MaxAffection);
            change = new AffectionChange(current, value, value - current);
            data.AffectionByAncient[ancientKey] = value;
        });
        Store.Save(DataKey);
        return change;
    }

    public static AffectionChange Set(string ancientKey, int value)
    {
        RegisterDataStore();

        if (string.IsNullOrWhiteSpace(ancientKey))
        {
            ancientKey = NeowKey;
        }

        var change = new AffectionChange(0, 0, 0);
        Store.Modify<Data>(DataKey, data =>
        {
            data.AffectionByAncient.TryGetValue(ancientKey, out int current);
            int clamped = Math.Clamp(value, 0, MaxAffection);
            change = new AffectionChange(current, clamped, clamped - current);
            data.AffectionByAncient[ancientKey] = clamped;
        });
        Store.Save(DataKey);
        return change;
    }

    public static int Get(string ancientKey)
    {
        RegisterDataStore();

        int value = 0;
        Store.Modify<Data>(DataKey, data =>
        {
            data.AffectionByAncient.TryGetValue(ancientKey, out value);
        });
        return value;
    }

    public sealed class Data
    {
        public Dictionary<string, int> AffectionByAncient { get; set; } = [];
    }

    public readonly record struct AffectionChange(int PreviousValue, int Value, int Delta);
}
