using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace AncientAffection;

[HarmonyPatch]
internal static class VakuuObliterationPatch
{
    private static readonly MegaCrit.Sts2.Core.Logging.Logger Logger =
        new(MainFile.ModId, LogType.Generic);

    private static readonly PropertyInfo? RunManagerStateProperty =
        AccessTools.Property(typeof(RunManager), "State");

    private static readonly FieldInfo? ActRoomsField =
        AccessTools.Field(typeof(ActModel), "_rooms");

    private static readonly FieldInfo? RoomSetAncientField =
        AccessTools.Field(typeof(RoomSet), "_ancient");

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.GenerateRooms))]
    [HarmonyPostfix]
    private static void ReplaceObliteratedVakuuInGeneratedActs(RunManager __instance)
    {
        if (AncientAffectionMultiplayer.IsCurrentRunRealMultiplayer())
        {
            return;
        }

        RunState? state = RunManagerStateProperty?.GetValue(__instance) as RunState ?? __instance.DebugOnlyGetState();
        if (state == null || state.Players.Count != 1)
        {
            return;
        }

        string? charEntry = state.Players[0].Character?.Id.Entry;
        if (!AncientStoryConversations.IsVakuuObliteratedFor(charEntry))
        {
            return;
        }

        foreach (ActModel act in state.Acts)
        {
            if (act.Ancient is not Vakuu)
            {
                continue;
            }

            if (ActRoomsField?.GetValue(act) is not RoomSet rooms || RoomSetAncientField == null)
            {
                continue;
            }

            AncientEventModel replacement = PickReplacementAncient(act, state);
            RoomSetAncientField.SetValue(rooms, replacement);
            Logger.Info($"[VakuuObliteration] Replaced Vakuu in Act '{act.Id.Entry}' with '{replacement.Id.Entry}' for '{charEntry}'.");
        }
    }

    [HarmonyPatch(typeof(ActModel), nameof(ActModel.PullAncient))]
    [HarmonyPostfix]
    private static void PreventPullingObliteratedVakuu(ActModel __instance, ref EventModel __result)
    {
        if (__result is not Vakuu || AncientAffectionMultiplayer.IsCurrentRunRealMultiplayer())
        {
            return;
        }

        RunState? state = RunManager.Instance?.DebugOnlyGetState();
        if (state == null || state.Players.Count != 1)
        {
            return;
        }

        string? charEntry = state.Players[0].Character?.Id.Entry;
        if (!AncientStoryConversations.IsVakuuObliteratedFor(charEntry))
        {
            return;
        }

        AncientEventModel replacement = PickReplacementAncient(__instance, state);
        if (ActRoomsField?.GetValue(__instance) is RoomSet rooms)
        {
            RoomSetAncientField?.SetValue(rooms, replacement);
        }

        __result = replacement;
        Logger.Info($"[VakuuObliteration] Intercepted PullAncient for Vakuu; substituted '{replacement.Id.Entry}' for '{charEntry}'.");
    }

    private static AncientEventModel PickReplacementAncient(ActModel act, RunState state)
    {
        List<AncientEventModel> candidates = act.GetUnlockedAncients(state.UnlockState)
            .Where(ancient => ancient is not Vakuu && !string.Equals(ancient.Id.Entry, AncientAffectionStore.VakuuKey, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (candidates.Count == 0)
        {
            candidates =
            [
                ModelDb.AncientEvent<Tanx>(),
                ModelDb.AncientEvent<Nonupeipe>(),
            ];
        }

        return state.Rng.UpFront.NextItem(candidates) ?? candidates[0];
    }
}
