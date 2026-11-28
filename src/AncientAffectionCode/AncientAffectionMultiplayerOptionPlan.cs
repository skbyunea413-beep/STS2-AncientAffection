using System.Security.Cryptography;
using System.Text;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;

namespace AncientAffection;

internal static class AncientAffectionMultiplayerOptionPlan
{
    private const int MultiRevealAffectionCap = 200;
    private static readonly MegaCrit.Sts2.Core.Logging.Logger Logger = new(MainFile.ModId, LogType.Generic);
    private static readonly Dictionary<ulong, AffectionSnapshot> Snapshots = [];
    private static readonly Dictionary<string, OptionPlan> Plans = [];
    private static string LastSentSnapshotKey = "";

    public static void EnsureSnapshotSent()
    {
        if (!AncientAffectionMultiplayer.IsCurrentRunRealMultiplayer())
        {
            return;
        }

        ulong localNetId = AncientAffectionMultiplayer.LocalNetId();
        AffectionSnapshot snapshot = CaptureLocalSnapshot(localNetId);
        StoreSnapshot(snapshot);

        string snapshotKey = SnapshotKey(snapshot);
        if (snapshotKey == LastSentSnapshotKey || AncientAffectionMultiplayer.IsHost())
        {
            return;
        }

        LastSentSnapshotKey = snapshotKey;
        CustomMessageWrapper.Send(new AffectionSnapshotMessage(snapshot));
        Logger.Info($"[MultiplayerPlan] sent affection snapshot for netId={localNetId}.");
    }

    public static OptionPlanRequest CreateRequest(
        ulong playerNetId,
        string ancientKey,
        string signature,
        IReadOnlyList<EventRelicOption> relicOptions,
        int affection,
        bool isMarried) =>
        new()
        {
            PlayerNetId = playerNetId,
            AncientKey = ancientKey,
            Signature = signature,
            Affection = affection,
            IsMarried = isMarried,
            RelicOptions = relicOptions.ToList(),
        };

    public static void RequestPlan(OptionPlanRequest request)
    {
        if (!AncientAffectionMultiplayer.IsClient())
        {
            return;
        }

        CustomMessageWrapper.Send(new OptionPlanRequestMessage(request));
        Logger.Info($"[MultiplayerPlan] requested host option plan. player={request.PlayerNetId} ancient={request.AncientKey} signature={request.Signature}");
    }

    public static OptionPlan BuildPlan(OptionPlanRequest request)
    {
        int affection = request.Affection;
        bool isMarried = request.IsMarried;
        if (TryGetSnapshot(request.PlayerNetId, out AffectionSnapshot snapshot) &&
            snapshot.AffectionByAncient.TryGetValue(request.AncientKey, out int snapshotAffection))
        {
            affection = snapshotAffection;
            isMarried = snapshot.MarriedByAncient.TryGetValue(request.AncientKey, out bool married) && married;
        }

        List<RelicReplacementPlan> replacements = [];
        if (RollAwakenedChoice(request.PlayerNetId, affection, isMarried, request.Signature, out int tier, out Random rng))
        {
            int desiredCount = isMarried
                ? 1
                : RollRevealCount(affection, request.RelicOptions.Count, rng);
            foreach (EventRelicOption option in request.RelicOptions.OrderBy(_ => rng.Next()))
            {
                RelicModel? original = ModelDb.GetByIdOrNull<RelicModel>(new ModelId(option.RelicCategory, option.RelicEntry));
                if (original == null)
                {
                    continue;
                }

                RelicModel upgraded = AncientAffectionRelicUpgrades.CreateForTier(original, tier);
                if (upgraded.GetType() == original.GetType())
                {
                    continue;
                }

                replacements.Add(new RelicReplacementPlan(option.Index, upgraded.Id.Category, upgraded.Id.Entry));
                if (replacements.Count >= desiredCount)
                {
                    break;
                }
            }
        }

        return new OptionPlan
        {
            PlayerNetId = request.PlayerNetId,
            AncientKey = request.AncientKey,
            Signature = request.Signature,
            Replacements = replacements,
        };
    }

    public static void PublishPlan(OptionPlan plan)
    {
        StorePlan(plan);
        if (AncientAffectionMultiplayer.IsHost())
        {
            CustomMessageWrapper.Send(new OptionPlanMessage(plan));
            Logger.Info($"[MultiplayerPlan] broadcast option plan. player={plan.PlayerNetId} ancient={plan.AncientKey} replacements={plan.Replacements.Count}");
        }
    }

    public static bool TryGetPlan(ulong playerNetId, string ancientKey, string signature, out OptionPlan plan) =>
        Plans.TryGetValue(PlanKey(playerNetId, ancientKey, signature), out plan!);

    public static AffectionSnapshot CaptureLocalSnapshot(ulong playerNetId)
    {
        var affection = new Dictionary<string, int>(StringComparer.Ordinal);
        var married = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (string key in AncientAffectionStore.AncientKeys)
        {
            affection[key] = AncientAffectionStore.Get(key);
            married[key] = AncientAffectionStore.IsMarried(key);
        }

        return new AffectionSnapshot
        {
            PlayerNetId = playerNetId,
            AffectionByAncient = affection,
            MarriedByAncient = married,
        };
    }

    public static void StoreSnapshot(AffectionSnapshot snapshot)
    {
        if (snapshot.PlayerNetId == 0)
        {
            return;
        }

        Snapshots[snapshot.PlayerNetId] = snapshot;
    }

    private static bool TryGetSnapshot(ulong playerNetId, out AffectionSnapshot snapshot) =>
        Snapshots.TryGetValue(playerNetId, out snapshot!);

    private static void StorePlan(OptionPlan plan)
    {
        if (plan.PlayerNetId == 0 || string.IsNullOrWhiteSpace(plan.AncientKey) || string.IsNullOrWhiteSpace(plan.Signature))
        {
            return;
        }

        Plans[PlanKey(plan.PlayerNetId, plan.AncientKey, plan.Signature)] = plan;
    }

    private static string PlanKey(ulong playerNetId, string ancientKey, string signature) =>
        $"{playerNetId}|{ancientKey}|{signature}";

    private static string SnapshotKey(AffectionSnapshot snapshot) =>
        $"{snapshot.PlayerNetId}|{string.Join(",", AncientAffectionStore.AncientKeys.Select(key => $"{key}:{snapshot.AffectionByAncient.GetValueOrDefault(key)}:{snapshot.MarriedByAncient.GetValueOrDefault(key)}"))}";

    private static bool RollAwakenedChoice(ulong playerNetId, int affection, bool isMarried, string signature, out int tier, out Random rng)
    {
        rng = CreateRandom($"player={playerNetId};{signature};affection={affection};married={isMarried}");
        if (isMarried || affection >= AncientAffectionStore.MaxAffection)
        {
            tier = rng.NextDouble() < 0.65 ? 2 : 1;
            return true;
        }

        double chance = 0.07 + Math.Max(affection, 0) * 0.0093;
        if (rng.NextDouble() >= chance)
        {
            tier = 0;
            return false;
        }

        tier = 1;
        return true;
    }

    private static int RollRevealCount(int affection, int relicOptionCount, Random rng)
    {
        int count = 1;
        double scale = Math.Clamp(Math.Max(affection, 0) / (double)MultiRevealAffectionCap, 0.0, 1.0);
        double secondChance = Lerp(0.07, 0.20, scale);
        double thirdChance = Lerp(0.005, 0.07, scale);

        if (relicOptionCount >= 2 && rng.NextDouble() < secondChance)
        {
            count = 2;
        }

        if (relicOptionCount >= 3 && rng.NextDouble() < thirdChance)
        {
            count = 3;
        }

        return Math.Min(count, relicOptionCount);
    }

    private static double Lerp(double from, double to, double scale) =>
        from + (to - from) * scale;

    private static Random CreateRandom(string key)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        int seed = BitConverter.ToInt32(hash, 0);
        return new Random(seed);
    }

    internal sealed class AffectionSnapshotMessage : ICustomMessage
    {
        private AffectionSnapshot _snapshot = new();

        public AffectionSnapshotMessage()
        {
        }

        public AffectionSnapshotMessage(AffectionSnapshot snapshot)
        {
            _snapshot = snapshot;
        }

        public void HandleMessage(ulong senderId)
        {
            if (!AncientAffectionMultiplayer.IsHost())
            {
                return;
            }

            if (_snapshot.PlayerNetId == 0)
            {
                _snapshot.PlayerNetId = senderId;
            }

            StoreSnapshot(_snapshot);
            Logger.Info($"[MultiplayerPlan] received affection snapshot. sender={senderId} player={_snapshot.PlayerNetId}");
        }

        public bool ShouldBroadcast => false;

        public void Serialize(PacketWriter writer) => WriteSnapshot(writer, _snapshot);

        public void Deserialize(PacketReader reader) => _snapshot = ReadSnapshot(reader);
    }

    internal sealed class OptionPlanRequestMessage : ICustomMessage
    {
        private OptionPlanRequest _request = new();

        public OptionPlanRequestMessage()
        {
        }

        public OptionPlanRequestMessage(OptionPlanRequest request)
        {
            _request = request;
        }

        public void HandleMessage(ulong senderId)
        {
            if (!AncientAffectionMultiplayer.IsHost())
            {
                return;
            }

            if (_request.PlayerNetId == 0)
            {
                _request.PlayerNetId = senderId;
            }

            var snapshot = new AffectionSnapshot
            {
                PlayerNetId = _request.PlayerNetId,
                AffectionByAncient = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    [_request.AncientKey] = _request.Affection,
                },
                MarriedByAncient = new Dictionary<string, bool>(StringComparer.Ordinal)
                {
                    [_request.AncientKey] = _request.IsMarried,
                },
            };
            StoreSnapshot(snapshot);

            OptionPlan plan = BuildPlan(_request);
            PublishPlan(plan);
            Logger.Info($"[MultiplayerPlan] built requested option plan. sender={senderId} player={_request.PlayerNetId} ancient={_request.AncientKey} replacements={plan.Replacements.Count}");
        }

        public bool ShouldBroadcast => false;

        public void Serialize(PacketWriter writer) => WriteRequest(writer, _request);

        public void Deserialize(PacketReader reader) => _request = ReadRequest(reader);
    }

    internal sealed class OptionPlanMessage : ICustomMessage
    {
        private OptionPlan _plan = new();

        public OptionPlanMessage()
        {
        }

        public OptionPlanMessage(OptionPlan plan)
        {
            _plan = plan;
        }

        public void HandleMessage(ulong senderId)
        {
            StorePlan(_plan);
            Logger.Info($"[MultiplayerPlan] received option plan. sender={senderId} player={_plan.PlayerNetId} ancient={_plan.AncientKey} replacements={_plan.Replacements.Count}");
        }

        public bool ShouldBroadcast => true;

        public void Serialize(PacketWriter writer) => WritePlan(writer, _plan);

        public void Deserialize(PacketReader reader) => _plan = ReadPlan(reader);
    }

    internal sealed class AffectionSnapshot
    {
        public ulong PlayerNetId { get; set; }
        public Dictionary<string, int> AffectionByAncient { get; set; } = new(StringComparer.Ordinal);
        public Dictionary<string, bool> MarriedByAncient { get; set; } = new(StringComparer.Ordinal);
    }

    internal sealed class EventRelicOption
    {
        public int Index { get; set; }
        public string RelicCategory { get; set; } = "";
        public string RelicEntry { get; set; } = "";
    }

    internal sealed class OptionPlanRequest
    {
        public ulong PlayerNetId { get; set; }
        public string AncientKey { get; set; } = "";
        public string Signature { get; set; } = "";
        public int Affection { get; set; }
        public bool IsMarried { get; set; }
        public List<EventRelicOption> RelicOptions { get; set; } = [];
    }

    internal sealed class OptionPlan
    {
        public ulong PlayerNetId { get; set; }
        public string AncientKey { get; set; } = "";
        public string Signature { get; set; } = "";
        public List<RelicReplacementPlan> Replacements { get; set; } = [];
    }

    internal sealed class RelicReplacementPlan
    {
        public int Index { get; set; }
        public string RelicCategory { get; set; } = "";
        public string RelicEntry { get; set; } = "";

        public RelicReplacementPlan()
        {
        }

        public RelicReplacementPlan(int index, string relicCategory, string relicEntry)
        {
            Index = index;
            RelicCategory = relicCategory;
            RelicEntry = relicEntry;
        }
    }

    private static void WriteSnapshot(PacketWriter writer, AffectionSnapshot snapshot)
    {
        writer.WriteULong(snapshot.PlayerNetId);
        writer.WriteInt(AncientAffectionStore.AncientKeys.Count);
        foreach (string key in AncientAffectionStore.AncientKeys)
        {
            writer.WriteString(key);
            writer.WriteInt(snapshot.AffectionByAncient.GetValueOrDefault(key));
            writer.WriteBool(snapshot.MarriedByAncient.GetValueOrDefault(key));
        }
    }

    private static AffectionSnapshot ReadSnapshot(PacketReader reader)
    {
        var snapshot = new AffectionSnapshot
        {
            PlayerNetId = reader.ReadULong(),
        };
        int count = reader.ReadInt();
        for (int i = 0; i < count; i++)
        {
            string key = reader.ReadString();
            snapshot.AffectionByAncient[key] = reader.ReadInt();
            snapshot.MarriedByAncient[key] = reader.ReadBool();
        }

        return snapshot;
    }

    private static void WriteRequest(PacketWriter writer, OptionPlanRequest request)
    {
        writer.WriteULong(request.PlayerNetId);
        writer.WriteString(request.AncientKey);
        writer.WriteString(request.Signature);
        writer.WriteInt(request.Affection);
        writer.WriteBool(request.IsMarried);
        writer.WriteInt(request.RelicOptions.Count);
        foreach (EventRelicOption option in request.RelicOptions)
        {
            writer.WriteInt(option.Index);
            writer.WriteString(option.RelicCategory);
            writer.WriteString(option.RelicEntry);
        }
    }

    private static OptionPlanRequest ReadRequest(PacketReader reader)
    {
        var request = new OptionPlanRequest
        {
            PlayerNetId = reader.ReadULong(),
            AncientKey = reader.ReadString(),
            Signature = reader.ReadString(),
            Affection = reader.ReadInt(),
            IsMarried = reader.ReadBool(),
        };
        int count = reader.ReadInt();
        for (int i = 0; i < count; i++)
        {
            request.RelicOptions.Add(new EventRelicOption
            {
                Index = reader.ReadInt(),
                RelicCategory = reader.ReadString(),
                RelicEntry = reader.ReadString(),
            });
        }

        return request;
    }

    private static void WritePlan(PacketWriter writer, OptionPlan plan)
    {
        writer.WriteULong(plan.PlayerNetId);
        writer.WriteString(plan.AncientKey);
        writer.WriteString(plan.Signature);
        writer.WriteInt(plan.Replacements.Count);
        foreach (RelicReplacementPlan replacement in plan.Replacements)
        {
            writer.WriteInt(replacement.Index);
            writer.WriteString(replacement.RelicCategory);
            writer.WriteString(replacement.RelicEntry);
        }
    }

    private static OptionPlan ReadPlan(PacketReader reader)
    {
        var plan = new OptionPlan
        {
            PlayerNetId = reader.ReadULong(),
            AncientKey = reader.ReadString(),
            Signature = reader.ReadString(),
        };
        int count = reader.ReadInt();
        for (int i = 0; i < count; i++)
        {
            plan.Replacements.Add(new RelicReplacementPlan
            {
                Index = reader.ReadInt(),
                RelicCategory = reader.ReadString(),
                RelicEntry = reader.ReadString(),
            });
        }

        return plan;
    }
}
