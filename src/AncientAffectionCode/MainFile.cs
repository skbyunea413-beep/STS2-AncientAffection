using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace AncientAffection;

[ModInitializer(nameof(Initialize))]
public sealed class MainFile
{
    public const string ModId = "AncientAffection";
    public static string ResPath => $"res://{ModId}";
    private static bool _isPatched;

    public static void Initialize()
    {
        AncientAffectionDiagnostics.LogStartup();
        InputMapCompatibilityPatch.EnsureControllerActionAliases();
        AncientAffectionStore.RegisterDataStore();
        AncientAffectionModConfig.Register();

        if (!_isPatched)
        {
            AncientAffectionOptionInjector.Register(NeowAffectionOption.Rule);
            AncientAffectionOptionInjector.Register(OrobasAffectionOption.Rule);
            AncientAffectionOptionInjector.Register(NonupeipeAffectionOption.Rule);
            AncientAffectionOptionInjector.Register(PaelAffectionOption.Rule);
            AncientAffectionOptionInjector.Register(DarvAffectionOption.Rule);
            AncientAffectionOptionInjector.Register(TezcataraAffectionOption.Rule);
            AncientAffectionOptionInjector.Register(VakuuAffectionOption.Rule);
            AncientAffectionOptionInjector.Register(TanxAffectionOption.Rule);

            ModHelper.AddModelToPool<AncientAffectionRelicPool, MarriageRingRelic>();
            ModHelper.AddModelToPool<AncientAffectionRelicPool, NeowAidRelic>();
            ModHelper.AddModelToPool<AncientAffectionRelicPool, HellNeowAidRelic>();
            ModHelper.AddModelToPool<AncientAffectionRelicPool, NeowGiftRelic>();
            ModHelper.AddModelToPool<AncientAffectionRelicPool, OrobasGiftRelic>();
            ModHelper.AddModelToPool<AncientAffectionRelicPool, NonupeipeGiftRelic>();
            ModHelper.AddModelToPool<AncientAffectionRelicPool, PaelGiftRelic>();
            ModHelper.AddModelToPool<AncientAffectionRelicPool, DarvGiftRelic>();
            ModHelper.AddModelToPool<AncientAffectionRelicPool, TezcataraGiftRelic>();
            ModHelper.AddModelToPool<AncientAffectionRelicPool, VakuuGiftRelic>();
            ModHelper.AddModelToPool<AncientAffectionRelicPool, TanxGiftRelic>();

            AncientWaifusCompat.Initialize();

            new Harmony($"{ModId}.harmony").PatchAll(typeof(MainFile).Assembly);
            _isPatched = true;
        }
    }
}
