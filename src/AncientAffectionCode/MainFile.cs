using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models.Events;
using STS2RitsuLib;
using STS2RitsuLib.Content;
using STS2RitsuLib.Unlocks;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Timeline.Scaffolding;

namespace AncientAffection;

[ModInitializer(nameof(Initialize))]
public sealed class MainFile
{
    public const string ModId = "AncientAffection";
    public static string ResPath => $"res://{ModId}";
    private static bool _isPatched;

    public static void Initialize()
    {
        AncientAffectionStore.RegisterDataStore();

        if (!_isPatched)
        {
            new Harmony($"{ModId}.harmony").PatchAll(typeof(MainFile).Assembly);
            _isPatched = true;
        }

        RitsuLibFramework.CreateContentPack(ModId)
            .AncientOption<Neow>(NeowAffectionOption.Rule)
            .AncientOption<Orobas>(OrobasAffectionOption.Rule)
            .AncientOption<Nonupeipe>(NonupeipeAffectionOption.Rule)
            .AncientOption<Pael>(PaelAffectionOption.Rule)
            .AncientOption<Darv>(DarvAffectionOption.Rule)
            .AncientOption<Tezcatara>(TezcataraAffectionOption.Rule)
            .AncientOption<Vakuu>(VakuuAffectionOption.Rule)
            .Apply();
    }
}
