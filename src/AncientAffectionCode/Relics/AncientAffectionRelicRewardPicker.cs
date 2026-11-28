using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;

namespace AncientAffection;

internal static class AncientAffectionRelicRewardPicker
{
    public static List<RelicModel> Select(
        Player owner,
        string source,
        int count,
        Func<RelicModel, bool>? predicate = null,
        Rng? rngOverride = null)
    {
        return SelectFromCandidates(owner, source, count, GetEligibleCandidates(owner, predicate), rngOverride);
    }

    public static List<RelicModel> SelectFromCandidates(
        Player owner,
        string source,
        int count,
        IEnumerable<RelicModel> sourceCandidates,
        Rng? rngOverride = null)
    {
        List<RelicModel> candidates = sourceCandidates
            .GroupBy(relic => relic.Id)
            .Select(group => group.First())
            .ToList();
        candidates.Sort((left, right) => string.CompareOrdinal(left.Id.Entry, right.Id.Entry));

        Rng rng = rngOverride ?? For(owner, source);
        var selected = new List<RelicModel>();
        while (selected.Count < count && candidates.Count > 0)
        {
            RelicModel relic = rng.NextItem(candidates) ?? candidates[0];
            selected.Add(Prepare(relic, owner));
            candidates.RemoveAll(candidate => candidate.Id == relic.Id);
        }

        while (selected.Count < count)
        {
            selected.Add(Prepare(ModelDb.Relic<Circlet>(), owner));
        }

        return selected;
    }

    public static RelicModel SelectOne(Player owner, string source, Func<RelicModel, bool>? predicate = null) =>
        Select(owner, source, 1, predicate)[0];

    public static List<RelicModel> GetEligibleCandidates(Player owner, Func<RelicModel, bool>? predicate = null)
    {
        List<RelicModel> candidates = ModelDb.AllRelics
            .Where(relic =>
                relic is not AncientAffectionRelic &&
                relic is not RedAncientRelic &&
                relic.IsAllowed(owner.RunState) &&
                owner.Relics.All(owned => owned.Id != relic.Id) &&
                IsCompatibleWithPlayer(relic, owner) &&
                (predicate?.Invoke(relic) ?? IsStandardRewardRarity(relic)))
            .GroupBy(relic => relic.Id)
            .Select(group => group.First())
            .ToList();

        return candidates;
    }

    private static bool IsStandardRewardRarity(RelicModel relic) =>
        relic.Rarity is RelicRarity.Common or RelicRarity.Uncommon or RelicRarity.Rare;

    public static bool IsCompatibleWithPlayer(RelicModel relic, Player owner)
    {
        RelicPoolModel? relicPool = GetRelicPoolOrNull(relic);
        if (relicPool == null)
        {
            return false;
        }

        if (ModelIdsEqual(relicPool, owner.Character.RelicPool) || !IsCharacterRelicPool(relicPool))
        {
            return true;
        }

        return !IsOtherCharacterStarterRelic(relic, owner) &&
            !IsCharacterRelicPool(relicPool);
    }

    private static RelicPoolModel? GetRelicPoolOrNull(RelicModel relic)
    {
        try
        {
            return relic.Pool;
        }
        catch
        {
            return null;
        }
    }

    private static bool IsCharacterRelicPool(RelicPoolModel pool) =>
        ModelDb.AllCharacterRelicPools.Any(characterPool => ModelIdsEqual(characterPool, pool));

    private static bool IsOtherCharacterStarterRelic(RelicModel relic, Player owner) =>
        ModelDb.AllCharacters
            .Where(character => !ModelIdsEqual(character, owner.Character))
            .SelectMany(character => character.StartingRelics)
            .Any(starter => starter.Id == relic.Id);

    private static bool ModelIdsEqual(AbstractModel left, AbstractModel right) =>
        left.Id == right.Id;

    public static RelicModel Prepare(RelicModel relic, Player owner)
    {
        if (!relic.IsMutable)
        {
            relic = relic.ToMutable();
        }

        relic.Owner = owner;
        if (relic is DustyTome { AncientCard: null } dustyTome)
        {
            dustyTome.SetupForPlayer(owner);
        }

        return relic;
    }

    private static Rng For(Player owner, string source)
    {
        IRunState runState = owner.RunState;
        string coord = runState.CurrentMapCoord is { } mapCoord
            ? $"{mapCoord.row},{mapCoord.col}"
            : "no_coord";
        string location = $"act={runState.CurrentActIndex}:floor={runState.ActFloor}:room={runState.CurrentRoomCount}:coord={coord}";
#if STS2_109_API
        return new Rng(runState.Rng.Seed, $"{MainFile.ModId}:relic_reward:{source}:owner={owner.NetId}:{location}");
#else
        return new Rng(runState.Rng.Seed, $"{MainFile.ModId}:relic_reward:{source}:owner={owner.NetId}:{location}");
#endif
    }
}
