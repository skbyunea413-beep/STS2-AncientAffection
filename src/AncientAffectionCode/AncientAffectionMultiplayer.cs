using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Runs;

namespace AncientAffection;

internal static class AncientAffectionMultiplayer
{
    public static bool IsRealMultiplayer(AncientEventModel ancient) =>
        IsNetworkedMultiplayer() || IsRealMultiplayer(ancient.Owner);

    public static bool IsRealMultiplayer(Player? player) =>
        IsNetworkedMultiplayer() || player?.RunState.Players.Count > 1;

    public static bool IsCurrentRunRealMultiplayer()
    {
        try
        {
            return IsNetworkedMultiplayer() || RunManager.Instance.DebugOnlyGetState()?.Players.Count > 1;
        }
        catch
        {
            return false;
        }
    }

    public static bool IsHost()
    {
        try
        {
            return RunManager.Instance.NetService is INetHostGameService or NetHostGameService;
        }
        catch
        {
            return false;
        }
    }

    public static bool IsClient()
    {
        try
        {
            return RunManager.Instance.NetService is INetClientGameService or NetClientGameService;
        }
        catch
        {
            return false;
        }
    }

    public static ulong LocalNetId()
    {
        try
        {
            return RunManager.Instance.NetService.NetId;
        }
        catch
        {
            return 0;
        }
    }

    public static bool IsLocalPlayer(Player? player)
    {
        if (!IsNetworkedMultiplayer())
        {
            return true;
        }

        if (player == null || player.NetId == 0)
        {
            return true;
        }

        return player.NetId == LocalNetId();
    }

    public static string NetworkMode()
    {
        try
        {
            RunManager runManager = RunManager.Instance;
            if (!runManager.IsInProgress)
            {
                return "not-in-run";
            }

            return runManager.NetService.Type.ToString();
        }
        catch
        {
            return "unknown";
        }
    }

    public static bool IsAiTeammateLoopback()
    {
        try
        {
            return string.Equals(
                RunManager.Instance.NetService?.GetType().FullName,
                "AITeammate.Scripts.AiTeammateLoopbackHostGameService",
                StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    public static string StablePlayerKey(Player? player)
    {
        if (player == null)
        {
            ulong localNetId = LocalNetId();
            return localNetId == 0 ? "player:none" : $"net:{localNetId}";
        }

        if (player.NetId != 0)
        {
            return $"net:{player.NetId}";
        }

        try
        {
            if (player.RunState is RunState runState)
            {
                return $"slot:{runState.GetPlayerSlotIndex(player)}";
            }
        }
        catch
        {
        }

        return "slot:unknown";
    }

    private static bool IsNetworkedMultiplayer()
    {
        try
        {
            RunManager runManager = RunManager.Instance;
            return runManager.IsInProgress && runManager.NetService.Type.IsMultiplayer();
        }
        catch
        {
            return false;
        }
    }
}
