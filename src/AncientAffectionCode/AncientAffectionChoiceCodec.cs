using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Models;

namespace AncientAffection;

internal static class AncientAffectionChoiceCodec
{
    private const int Magic = 1095321931;
    private const int BondRewardVersion = 1;
    private const int BondRewardKind = 1;
    private const int BondAppliedKind = 2;

    public static PlayerChoiceResult CreateBondReward(
        string ancientKey,
        ModelId selectedRelicId,
        int selectedIndex,
        int affectionBefore,
        int affectionGain,
        int choiceOrdinal,
        string playerKey,
        IReadOnlyList<ModelId> candidateRelicIds)
    {
        List<int> payload =
        [
            Magic,
            BondRewardVersion,
            BondRewardKind,
            selectedIndex,
            affectionBefore,
            affectionGain,
            choiceOrdinal,
        ];
        AppendString(payload, ancientKey);
        AppendString(payload, playerKey);
        AncientAffectionStableModelIdListCodec.Append(payload, [selectedRelicId]);
        AncientAffectionStableModelIdListCodec.Append(payload, candidateRelicIds);
        return PlayerChoiceResult.FromIndexes(payload);
    }

    public static bool TryDecodeBondReward(
        PlayerChoiceResult result,
        out BondRewardPayload payload)
    {
        payload = new BondRewardPayload();
        if (!TryGetIndexPayload(result, out List<int> indexes) ||
            indexes.Count < 8 ||
            indexes[0] != Magic ||
            indexes[1] != BondRewardVersion ||
            indexes[2] != BondRewardKind)
        {
            return false;
        }

        int cursor = 3;
        payload.SelectedIndex = indexes[cursor++];
        payload.AffectionBefore = indexes[cursor++];
        payload.AffectionGain = indexes[cursor++];
        payload.ChoiceOrdinal = indexes[cursor++];
        if (!TryReadString(indexes, cursor, out string ancientKey, out cursor))
        {
            return false;
        }

        if (!TryReadString(indexes, cursor, out string playerKey, out cursor))
        {
            return false;
        }

        if (!AncientAffectionStableModelIdListCodec.TryDecode(indexes, cursor, out List<ModelId> selectedIds, out cursor) ||
            selectedIds.Count != 1)
        {
            return false;
        }

        if (!AncientAffectionStableModelIdListCodec.TryDecode(indexes, cursor, out List<ModelId> candidateIds, out cursor))
        {
            return false;
        }

        payload = new BondRewardPayload
        {
            AncientKey = ancientKey,
            SelectedRelicId = selectedIds[0],
            SelectedIndex = payload.SelectedIndex,
            AffectionBefore = payload.AffectionBefore,
            AffectionGain = payload.AffectionGain,
            ChoiceOrdinal = payload.ChoiceOrdinal,
            PlayerKey = playerKey,
            CandidateRelicIds = candidateIds,
        };
        return true;
    }

    public static PlayerChoiceResult CreateBondAppliedAck(
        string ancientKey,
        int choiceOrdinal,
        string playerKey,
        ModelId selectedRelicId,
        int affectionAfter)
    {
        List<int> payload =
        [
            Magic,
            BondRewardVersion,
            BondAppliedKind,
            choiceOrdinal,
            affectionAfter,
        ];
        AppendString(payload, ancientKey);
        AppendString(payload, playerKey);
        AncientAffectionStableModelIdListCodec.Append(payload, [selectedRelicId]);
        return PlayerChoiceResult.FromIndexes(payload);
    }

    public static bool TryDecodeBondAppliedAck(
        PlayerChoiceResult result,
        out BondAppliedAckPayload payload)
    {
        payload = new BondAppliedAckPayload();
        if (!TryGetIndexPayload(result, out List<int> indexes) ||
            indexes.Count < 7 ||
            indexes[0] != Magic ||
            indexes[1] != BondRewardVersion ||
            indexes[2] != BondAppliedKind)
        {
            return false;
        }

        int cursor = 3;
        int choiceOrdinal = indexes[cursor++];
        int affectionAfter = indexes[cursor++];
        if (!TryReadString(indexes, cursor, out string ancientKey, out cursor) ||
            !TryReadString(indexes, cursor, out string playerKey, out cursor) ||
            !AncientAffectionStableModelIdListCodec.TryDecode(indexes, cursor, out List<ModelId> selectedIds, out _) ||
            selectedIds.Count != 1)
        {
            return false;
        }

        payload = new BondAppliedAckPayload
        {
            AncientKey = ancientKey,
            ChoiceOrdinal = choiceOrdinal,
            PlayerKey = playerKey,
            SelectedRelicId = selectedIds[0],
            AffectionAfter = affectionAfter,
        };
        return true;
    }

    private static bool TryGetIndexPayload(PlayerChoiceResult result, out List<int> payload)
    {
        payload = [];
        try
        {
            payload = result.AsIndexes();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void AppendString(List<int> payload, string value)
    {
        payload.Add(value.Length);
        foreach (char c in value)
        {
            payload.Add(c);
        }
    }

    private static bool TryReadString(
        IReadOnlyList<int> payload,
        int cursor,
        out string value,
        out int nextCursor)
    {
        value = "";
        nextCursor = cursor;
        if (payload.Count <= cursor)
        {
            return false;
        }

        int length = payload[cursor++];
        if (length < 0 || length > 160 || payload.Count < cursor + length)
        {
            return false;
        }

        char[] chars = new char[length];
        for (int i = 0; i < length; i++)
        {
            int charValue = payload[cursor + i];
            if (charValue < char.MinValue || charValue > char.MaxValue)
            {
                return false;
            }

            chars[i] = (char)charValue;
        }

        value = new string(chars);
        nextCursor = cursor + length;
        return true;
    }

    internal sealed class BondRewardPayload
    {
        public string AncientKey { get; set; } = "";
        public ModelId SelectedRelicId { get; set; } = ModelId.none;
        public int SelectedIndex { get; set; } = -1;
        public int AffectionBefore { get; set; }
        public int AffectionGain { get; set; }
        public int ChoiceOrdinal { get; set; } = -1;
        public string PlayerKey { get; set; } = "";
        public List<ModelId> CandidateRelicIds { get; set; } = [];
    }

    internal sealed class BondAppliedAckPayload
    {
        public string AncientKey { get; set; } = "";
        public int ChoiceOrdinal { get; set; } = -1;
        public string PlayerKey { get; set; } = "";
        public ModelId SelectedRelicId { get; set; } = ModelId.none;
        public int AffectionAfter { get; set; }
    }
}
