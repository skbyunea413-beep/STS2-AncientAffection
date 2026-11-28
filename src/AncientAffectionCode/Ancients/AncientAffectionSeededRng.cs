using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;

namespace AncientAffection;

internal static class AncientAffectionSeededRng
{
    public static Rng For(AncientEventModel ancient, string streamId, string extra = "")
    {
        IRunState? runState = ancient.Owner?.RunState;
#if STS2_109_API
        ulong seed = runState?.Rng.Seed ?? 0UL;
#else
        uint seed = runState?.Rng.Seed ?? 0U;
#endif
        string location = BuildLocationKey(runState);
        return new Rng(seed, $"{MainFile.ModId}:{streamId}:{ancient.Id.Entry}:{location}:{extra}");
    }

    public static Rng ForDialogue(string ancientKey, int affection, int tier, string extra = "") =>
        new(0u, $"{MainFile.ModId}:talk:{ancientKey}:affection={affection}:tier={tier}:{extra}");

    private static string BuildLocationKey(IRunState? runState)
    {
        if (runState == null)
        {
            return "no_run";
        }

        string coord = runState.CurrentMapCoord is { } mapCoord
            ? $"{mapCoord.row},{mapCoord.col}"
            : "no_coord";
        return $"act={runState.CurrentActIndex}:floor={runState.ActFloor}:room={runState.CurrentRoomCount}:coord={coord}";
    }
}
