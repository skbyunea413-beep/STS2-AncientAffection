using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace AncientAffection;

public sealed class NoRedConsoleCmd : AbstractConsoleCmd
{
    private static readonly string[] Values = ["on", "off", "status", "toggle"];

    public override string CmdName => "nored";

    public override string Args => "on|off|status|toggle";

    public override string Description => "Toggles Ancient Affection red event choices.";

    public override bool IsNetworked => false;

    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        AncientAffectionStore.RegisterDataStore();

        string value = args.Length > 0 ? args[0].ToLowerInvariant() : "toggle";
        return AncientAffectionConsoleCmd.SetNoRed(value);
    }

    public override CompletionResult GetArgumentCompletions(Player? player, string[] args)
    {
        string partial = args.Length == 0 ? "" : args[0];
        return CompleteArgument(Values, [], partial);
    }
}

internal static class AncientAffectionActionConsoleCmdHelper
{
    public static CmdResult Process(Player? issuingPlayer, string actionName, string[] args)
    {
        string[] forwarded = new string[args.Length + 1];
        forwarded[0] = actionName;
        Array.Copy(args, 0, forwarded, 1, args.Length);
        return new AncientAffectionConsoleCmd().Process(issuingPlayer, forwarded);
    }
}

public sealed class AncientAffectionGetConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "ancient_affection.get";

    public override string Args => "neow";

    public override string Description => "Gets affection for an ancient. Example: ancient_affection.get neow";

    public override bool IsNetworked => false;

    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args) =>
        AncientAffectionActionConsoleCmdHelper.Process(issuingPlayer, "get", args);
}

public sealed class AncientAffectionAddConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "ancient_affection.add";

    public override string Args => "neow 145";

    public override string Description => "Adds affection for an ancient. Example: ancient_affection.add neow 145";

    public override bool IsNetworked => false;

    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args) =>
        AncientAffectionActionConsoleCmdHelper.Process(issuingPlayer, "add", args);
}

public sealed class AncientAffectionSetConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "ancient_affection.set";

    public override string Args => "neow 145";

    public override string Description => "Sets affection for an ancient. Example: ancient_affection.set neow 145";

    public override bool IsNetworked => false;

    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args) =>
        AncientAffectionActionConsoleCmdHelper.Process(issuingPlayer, "set", args);
}

public sealed class AncientAffectionResetConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "ancient_affection.reset";

    public override string Args => "neow";

    public override string Description => "Resets affection for an ancient. Example: ancient_affection.reset neow";

    public override bool IsNetworked => false;

    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args) =>
        AncientAffectionActionConsoleCmdHelper.Process(issuingPlayer, "reset", args);
}

public sealed class AncientAffectionSetAllTierConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "ancient_affection.set_all_tier";

    public override string Args => "-2|-1|0|1|2|3|4|proposal";

    public override string Description => "Sets all ancient affection values to a tier threshold.";

    public override bool IsNetworked => false;

    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args) =>
        AncientAffectionActionConsoleCmdHelper.Process(issuingPlayer, "set_all_tier", args);
}

public sealed class AncientAffectionUpgradesConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "ancient_affection.upgrades";

    public override string Args => "on|off|status";

    public override string Description => "Toggles affection relic upgrades.";

    public override bool IsNetworked => false;

    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args) =>
        AncientAffectionActionConsoleCmdHelper.Process(issuingPlayer, "upgrades", args);
}

public sealed class AncientAffectionNoRedConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "ancient_affection.nored";

    public override string Args => "on|off|status|toggle";

    public override string Description => "Toggles Ancient Affection red event choices.";

    public override bool IsNetworked => false;

    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args) =>
        AncientAffectionActionConsoleCmdHelper.Process(issuingPlayer, "nored", args);
}

public sealed class AncientAffectionConsoleCmd : AbstractConsoleCmd
{
    private static readonly string[] Actions =
    [
        "get", "add", "set", "reset", "reset_all", "set_all_tier",
        "marry", "divorce", "marriage_depth", "gift", "story",
        "deck", "vuln_deck", "vakuu_duel", "vakuu_duel_vuln",
        "upgrades", "nored", "birthday", "test_beloved_neows_bones"
    ];

    public override string CmdName => "ancient_affection";

    public override string Args => "get|add|set|reset|marry|divorce|marriage_depth|gift ancientKey amount [character] OR story status|stage|flag|vakuu_duel|reset OR deck vuln | vuln_deck | vakuu_duel | vakuu_duel_vuln";

    public override string Description => "Gets or changes per-character ancient affection, story state, test decks, and Vakuu duel warp. Default ancientKey is NEOW.";

    public override bool IsNetworked => false;

    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        AncientAffectionStore.RegisterDataStore();

        string action = args.Length > 0 ? args[0].ToLowerInvariant() : "get";
        string ancientKey = args.Length > 1 ? NormalizeAncientKey(args[1]) : AncientAffectionStore.NeowKey;
        string currentCharacter = AncientAffectionStore.ResolveCharacterKey(issuingPlayer);

        return action switch
        {
            "get" => Get(ancientKey, args.Length > 2 ? args[2] : currentCharacter),
            "add" => Add(ancientKey, args, args.Length > 3 ? args[3] : currentCharacter),
            "set" => Set(ancientKey, args, args.Length > 3 ? args[3] : currentCharacter),
            "reset" => Reset(ancientKey, args.Length > 2 ? args[2] : currentCharacter),
            "reset_all" => ResetAll(args),
            "set_all_tier" or "all_tier" => SetAllTier(args, currentCharacter),
            "marry" => Marry(ancientKey, args.Length > 2 ? args[2] : currentCharacter),
            "divorce" => Divorce(ancientKey, args.Length > 2 ? args[2] : currentCharacter),
            "marriage_depth" or "depth" => MarriageDepth(ancientKey, args, currentCharacter),
            "gift" => Gift(ancientKey, args),
            "story" => Story(issuingPlayer, args, currentCharacter),
            "deck" => Deck(issuingPlayer, args),
            "vuln_deck" => GiveVulnerableDeck(issuingPlayer),
            "vakuu_duel" => WarpToVakuuDuel(issuingPlayer, args.Length > 1 ? args[1] : AncientStoryConversations.IroncladCharacterKey),
            "vakuu_duel_vuln" => GiveVulnerableDeckAndWarpToVakuuDuel(issuingPlayer, args.Length > 1 ? args[1] : AncientStoryConversations.IroncladCharacterKey),
            "upgrades" or "relic_upgrades" => SetRelicUpgrades(args),
            "nored" or "no_red" => SetNoRed(args.Length > 1 ? args[1].ToLowerInvariant() : "toggle"),
            "birthday" => Birthday(args),
            "test_beloved_neows_bones" or "beloved_neows_bones" or "test_bones" => GiveBelovedNeowsBones(issuingPlayer),
            _ => new CmdResult(success: false, $"Unknown action '{action}'. Use: get, add, set, reset, reset_all, set_all_tier, marry, divorce, marriage_depth, gift, story, deck, vuln_deck, vakuu_duel, vakuu_duel_vuln, upgrades, nored, birthday."),
        };
    }

    public override CompletionResult GetArgumentCompletions(Player? player, string[] args)
    {
        if (args.Length <= 1)
        {
            string partial = args.Length == 0 ? "" : args[0];
            return CompleteArgument(Actions, [], partial);
        }

        if (args.Length == 2)
        {
            if (args[0].Equals("deck", StringComparison.OrdinalIgnoreCase))
            {
                return CompleteArgument(["vuln"], [args[0]], args[1]);
            }

            if (args[0].Equals("set_all_tier", StringComparison.OrdinalIgnoreCase) ||
                args[0].Equals("all_tier", StringComparison.OrdinalIgnoreCase))
            {
                return CompleteArgument(["-2", "-1", "0", "1", "2", "3", "4", "proposal"], [args[0]], args[1]);
            }

            if (args[0].Equals("upgrades", StringComparison.OrdinalIgnoreCase) ||
                args[0].Equals("relic_upgrades", StringComparison.OrdinalIgnoreCase))
            {
                return CompleteArgument(["on", "off", "status"], [args[0]], args[1]);
            }

            if (args[0].Equals("nored", StringComparison.OrdinalIgnoreCase) ||
                args[0].Equals("no_red", StringComparison.OrdinalIgnoreCase))
            {
                return CompleteArgument(["on", "off", "status", "toggle"], [args[0]], args[1]);
            }

            if (args[0].Equals("birthday", StringComparison.OrdinalIgnoreCase))
            {
                return CompleteArgument(["status", "clear", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12"], [args[0]], args[1]);
            }

            if (args[0].Equals("story", StringComparison.OrdinalIgnoreCase))
            {
                return CompleteArgument(["status", "stage", "flag", "vakuu_duel", "reset"], [args[0]], args[1]);
            }

            return CompleteArgument(AncientAffectionStore.AncientKeys, [args[0]], args[1]);
        }

        return base.GetArgumentCompletions(player, args);
    }

    private static CmdResult Get(string ancientKey, string characterKey)
    {
        string normalizedChar = AncientAffectionStore.NormalizeCharacterKey(characterKey);
        int value = AncientAffectionStore.Get(ancientKey, normalizedChar);
        int max = AncientAffectionStore.GetMaxStoredAffection(ancientKey, normalizedChar);
        bool isMarried = AncientAffectionStore.IsMarried(ancientKey, normalizedChar);
        int depth = AncientAffectionStore.GetMarriageDepth(ancientKey, normalizedChar);
        return new CmdResult(
            success: true,
            $"[{normalizedChar}] {ancientKey} affection: {value} ({AncientAffectionStore.MinAffection}..{max}), married: {isMarried}, marriage_depth: {depth}");
    }

    private static CmdResult Add(string ancientKey, string[] args, string characterKey)
    {
        if (args.Length < 3 || !int.TryParse(args[2], out int amount))
        {
            return new CmdResult(success: false, "Usage: ancient_affection.add neow 145 OR ancient_affection add neow 145");
        }

        string normalizedChar = AncientAffectionStore.NormalizeCharacterKey(characterKey);
        AncientAffectionStore.AffectionChange change = AncientAffectionStore.Increment(ancientKey, amount, normalizedChar);
        return new CmdResult(success: true, $"[{normalizedChar}] {ancientKey} affection: {change.PreviousValue} -> {change.Value} ({change.Delta:+#;-#;0})");
    }

    private static CmdResult Set(string ancientKey, string[] args, string characterKey)
    {
        if (args.Length < 3 || !int.TryParse(args[2], out int value))
        {
            return new CmdResult(success: false, "Usage: ancient_affection.set neow 145 OR ancient_affection set neow 145");
        }

        string normalizedChar = AncientAffectionStore.NormalizeCharacterKey(characterKey);
        AncientAffectionStore.AffectionChange change = AncientAffectionStore.Set(ancientKey, value, normalizedChar);
        return new CmdResult(success: true, $"[{normalizedChar}] {ancientKey} affection: {change.PreviousValue} -> {change.Value} ({change.Delta:+#;-#;0})");
    }

    private static CmdResult Reset(string ancientKey, string characterKey)
    {
        string normalizedChar = AncientAffectionStore.NormalizeCharacterKey(characterKey);
        AncientAffectionStore.AffectionChange change = AncientAffectionStore.ResetRelationship(ancientKey, 0, normalizedChar);
        return new CmdResult(success: true, $"[{normalizedChar}] {ancientKey} affection reset: {change.PreviousValue} -> {change.Value}");
    }

    private static CmdResult ResetAll(string[] args)
    {
        if (args.Length >= 2 && !string.IsNullOrWhiteSpace(args[1]) && !args[1].Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            string normalizedChar = AncientAffectionStore.NormalizeCharacterKey(args[1]);
            AncientAffectionStore.ResetAllRelationships(normalizedChar);
            return new CmdResult(success: true, $"All ancient relationships reset for character '{normalizedChar}'.");
        }

        AncientAffectionStore.ResetAllRelationships();
        return new CmdResult(success: true, "All ancient relationships reset for ALL characters.");
    }

    private static CmdResult SetAllTier(string[] args, string defaultCharacter)
    {
        string tierArg = args.Length >= 2 ? args[1].ToLowerInvariant() : "";
        bool isProposalTier = tierArg is "4" or "proposal" or "marriage_proposal";
        int tier = 0;
        if (args.Length < 2 || (!isProposalTier && (!int.TryParse(args[1], out tier) || tier is < -2 or > 3)))
        {
            return new CmdResult(success: false, "Usage: ancient_affection.set_all_tier 2 [character] OR ancient_affection set_all_tier 2 [character]");
        }

        int value = isProposalTier ? AncientAffectionStore.MarriageProposalAffection : tier switch
        {
            -2 => AncientAffectionStore.MinAffection,
            -1 => -34,
            0 => 0,
            1 => 34,
            2 => 67,
            _ => AncientAffectionStore.MaxAffection,
        };

        string targetChar = AncientAffectionStore.NormalizeCharacterKey(args.Length >= 3 ? args[2] : defaultCharacter);
        foreach (string ancientKey in AncientAffectionStore.AncientKeys)
        {
            AncientAffectionStore.ResetRelationship(ancientKey, value, targetChar);
        }

        string label = isProposalTier ? "proposal" : tier.ToString();
        return new CmdResult(success: true, $"[{targetChar}] All ancient affection set to tier {label} ({value}/{AncientAffectionStore.MaxStoredAffection}).");
    }

    private static CmdResult Marry(string ancientKey, string characterKey)
    {
        string normalizedChar = AncientAffectionStore.NormalizeCharacterKey(characterKey);
        AncientAffectionStore.SetMarried(ancientKey, true, normalizedChar);
        return new CmdResult(success: true, $"[{normalizedChar}] {ancientKey} married. affection is now at least {AncientAffectionStore.MarriageProposalAffection}.");
    }

    private static CmdResult Divorce(string ancientKey, string characterKey)
    {
        string normalizedChar = AncientAffectionStore.NormalizeCharacterKey(characterKey);
        AncientAffectionStore.SetMarried(ancientKey, false, normalizedChar);
        return new CmdResult(success: true, $"[{normalizedChar}] {ancientKey} marriage cleared.");
    }

    private static CmdResult MarriageDepth(string ancientKey, string[] args, string defaultCharacter)
    {
        string normalizedChar = AncientAffectionStore.NormalizeCharacterKey(args.Length >= 4 ? args[3] : defaultCharacter);
        if (args.Length >= 3 && int.TryParse(args[2], out int amount))
        {
            int newDepth = AncientAffectionStore.IncrementMarriageDepth(ancientKey, amount, normalizedChar);
            return new CmdResult(success: true, $"[{normalizedChar}] {ancientKey} marriage_depth: {newDepth}");
        }

        return new CmdResult(success: true, $"[{normalizedChar}] {ancientKey} marriage_depth: {AncientAffectionStore.GetMarriageDepth(ancientKey, normalizedChar)}");
    }

    private static CmdResult Story(Player? issuingPlayer, string[] args, string defaultCharacter)
    {
        string subAction = args.Length > 1 ? args[1].ToLowerInvariant() : "status";
        switch (subAction)
        {
            case "vakuu_duel" or "vakuu_boss" or "duel":
            {
                return WarpToVakuuDuel(
                    issuingPlayer,
                    args.Length > 2 ? args[2] : AncientStoryConversations.IroncladCharacterKey);
            }
            case "status" or "get":
            {
                string characterKey = AncientAffectionStore.NormalizeCharacterKey(args.Length > 2 ? args[2] : defaultCharacter);
                int neowStage = AncientAffectionStore.GetStoryStage(AncientAffectionStore.NeowKey, characterKey);
                int vakuuStage = AncientAffectionStore.GetStoryStage(AncientAffectionStore.VakuuKey, characterKey);
                string vakuuMode = AncientStoryConversations.IsVakuuObliteratedFor(characterKey)
                    ? "OBLITERATED"
                    : AncientStoryConversations.IsVakuuResistanceMode(AncientAffectionStore.VakuuKey, characterKey)
                        ? "RESISTANCE"
                        : "MERCY";
                IReadOnlyList<string> flags = AncientAffectionStore.GetSeenStoryScenes(characterKey);
                string flagsText = flags.Count > 0 ? string.Join(", ", flags) : "(none)";
                return new CmdResult(success: true, $"[{characterKey}] neow_stage={neowStage}, vakuu_stage={vakuuStage} ({vakuuMode}), flags=[{flagsText}]");
            }
            case "stage":
            {
                if (args.Length < 3 || !int.TryParse(args[2], out int stageValue))
                {
                    return new CmdResult(success: false, "Usage: ancient_affection story stage <0..7> [neow|vakuu] [character]");
                }

                string targetAncient = AncientAffectionStore.NeowKey;
                int charIdx = 3;
                if (args.Length > 3 && args[3].Equals("vakuu", StringComparison.OrdinalIgnoreCase) ||
                    args.Length > 3 && args[3].Equals("baku", StringComparison.OrdinalIgnoreCase) ||
                    args.Length > 3 && args[3].Equals("neow", StringComparison.OrdinalIgnoreCase))
                {
                    targetAncient = NormalizeAncientKey(args[3]);
                    charIdx = 4;
                }

                string characterKey = AncientAffectionStore.NormalizeCharacterKey(args.Length > charIdx ? args[charIdx] : defaultCharacter);
                int saved = AncientAffectionStore.SetStoryStage(targetAncient, stageValue, characterKey);
                return new CmdResult(success: true, $"[{characterKey}] {targetAncient} story_stage -> {saved}");
            }
            case "flag":
            {
                if (args.Length < 3 || string.IsNullOrWhiteSpace(args[2]))
                {
                    return new CmdResult(success: false, "Usage: ancient_affection story flag <truth|confessed|will|plea|soft|wake|ch6|vakuu_defeat|vakuu_mercy|vakuu_obliterate|FLAG> [on|off] [character]");
                }

                string resolvedFlag = ResolveStoryFlagAlias(args[2]);
                bool enable = true;
                int charArgIndex = 3;
                if (args.Length > 3 && args[3].ToLowerInvariant() is "on" or "off" or "true" or "false" or "1" or "0")
                {
                    enable = args[3].ToLowerInvariant() is "on" or "true" or "1";
                    charArgIndex = 4;
                }

                string characterKey = AncientAffectionStore.NormalizeCharacterKey(args.Length > charArgIndex ? args[charArgIndex] : defaultCharacter);
                if (enable)
                {
                    AncientAffectionStore.MarkStorySceneSeen(resolvedFlag, characterKey);
                }
                else
                {
                    AncientAffectionStore.UnmarkStorySceneSeen(resolvedFlag, characterKey);
                }

                return new CmdResult(success: true, $"[{characterKey}] story flag '{resolvedFlag}' -> {(enable ? "ON" : "OFF")}");
            }
            case "reset":
            {
                string characterKey = AncientAffectionStore.NormalizeCharacterKey(args.Length > 2 ? args[2] : defaultCharacter);
                AncientAffectionStore.ResetStoryProgress("ALL", characterKey);
                return new CmdResult(success: true, $"[{characterKey}] All NEOW & VAKUU story progress and flags reset.");
            }
            default:
                return new CmdResult(success: false, "Usage: ancient_affection story status|stage|flag|reset ...");
        }
    }

    private static string ResolveStoryFlagAlias(string flagArg) =>
        flagArg.Trim().ToUpperInvariant() switch
        {
            "MET" or "ARCHITECT_MET" => AncientStoryConversations.FlagArchitectMet,
            "TRUTH" or "BLIGHT" or "TRUTH_NEOW_BLIGHT" => AncientStoryConversations.FlagTruthNeowBlight,
            "DOUBT" or "TRUTH_IRONCLAD_DOUBT" => AncientStoryConversations.FlagTruthIroncladDoubt,
            "SCENT" or "TRUTH_BLIGHT_SCENT" => AncientStoryConversations.FlagTruthBlightScent,
            "PLEA" or "ARCHITECT_PLEA_ATTEMPTED" => AncientStoryConversations.FlagArchitectPleaAttempted,
            "SUSPICION" or "NEOW_SUSPICION" => AncientStoryConversations.FlagNeowSuspicion,
            "CONFESSED" or "NEOW_CONFESSED" => AncientStoryConversations.FlagNeowConfessed,
            "BLADE" or "NEOW_CONFRONTED_BLADE" => AncientStoryConversations.FlagNeowConfrontedBlade,
            "SHARED" or "NEOW_SHARED_SIN" => AncientStoryConversations.FlagNeowSharedSin,
            "WILL" or "AWAKENING" or "IRONCLAD_RECLAIMED_WILL" => AncientStoryConversations.FlagIroncladReclaimedWill,
            "SOFT" or "SOFTENING" or "NEOW_SOFTENING" => AncientStoryConversations.FlagNeowSoftening,
            "RETURN" or "ARCHITECT_RETURN_CONFRONTED" => AncientStoryConversations.FlagArchitectReturnConfronted,
            "CH5" or "NEOW_IC_CH5_DONE" => AncientStoryConversations.FlagNeowIcCh5Done,
            "WAKE" or "NEOW_GOAL_WAKE_ARCHITECT" => AncientStoryConversations.FlagNeowGoalWakeArchitect,
            "CH6" or "NEOW_IC_CH6_DONE" => AncientStoryConversations.FlagNeowIcCh6Done,
            "VAKUU_CRACK" or "VAKUU_CONTROL_CRACKED" => AncientStoryConversations.FlagVakuuControlCracked,
            "VAKUU_DEFEAT" or "VAKUU_DEFEATED" => AncientStoryConversations.FlagVakuuDefeated,
            "VAKUU_MERCY" => AncientStoryConversations.FlagVakuuMercy,
            "VAKUU_REDEEM" or "VAKUU_REDEEMED" => AncientStoryConversations.FlagVakuuRedeemed,
            "VAKUU_OBLITERATE" or "OBLITERATE" or "VAKUU_OBLITERATED" => AncientStoryConversations.FlagVakuuObliterated,
            _ => flagArg.Trim().ToUpperInvariant(),
        };

    private static CmdResult Gift(string ancientKey, string[] args)
    {
        if (args.Length >= 3)
        {
            if (args[2].Equals("clear", StringComparison.OrdinalIgnoreCase))
            {
                AncientAffectionStore.SetGiftCount(ancientKey, 0);
                return new CmdResult(success: true, $"{ancientKey} gifts cleared (0).");
            }

            if (int.TryParse(args[2], out int count))
            {
                if (count > 0)
                {
                    int total = AncientAffectionStore.AddGift(ancientKey, count);
                    return new CmdResult(success: true, $"{ancientKey} gifts: +{count} -> {total}");
                }

                AncientAffectionStore.SetGiftCount(ancientKey, Math.Max(0, count));
                return new CmdResult(success: true, $"{ancientKey} gifts set to {Math.Max(0, count)}.");
            }
        }

        return new CmdResult(success: true, $"{ancientKey} gifts held: {AncientAffectionStore.GetGiftCount(ancientKey)}");
    }

    private static CmdResult SetRelicUpgrades(string[] args)
    {
        string value = args.Length > 1 ? args[1].ToLowerInvariant() : "status";
        if (value is "status" or "get")
        {
            return new CmdResult(success: true, $"Affection relic upgrades are {(AncientAffectionStore.AffectionRelicUpgradesEnabled ? "enabled" : "disabled")}.");
        }

        if (value is not ("on" or "off" or "true" or "false" or "1" or "0"))
        {
            return new CmdResult(success: false, "Usage: ancient_affection.upgrades on OR ancient_affection upgrades on");
        }

        bool enabled = value is "on" or "true" or "1";
        bool previous = AncientAffectionStore.SetAffectionRelicUpgradesEnabled(enabled);
        return new CmdResult(success: true, $"Affection relic upgrades: {(previous ? "enabled" : "disabled")} -> {(enabled ? "enabled" : "disabled")}.");
    }

    public static CmdResult SetNoRed(string value)
    {
        if (value is "status" or "get")
        {
            return new CmdResult(success: true, $"Red choices are {(AncientAffectionStore.RedChoicesDisabled ? "disabled" : "enabled")}.");
        }

        if (value is "toggle" or "")
        {
            bool disabled = !AncientAffectionStore.RedChoicesDisabled;
            bool previous = AncientAffectionStore.SetRedChoicesDisabled(disabled);
            return new CmdResult(success: true, $"Red choices: {(previous ? "disabled" : "enabled")} -> {(disabled ? "disabled" : "enabled")}.");
        }

        if (value is not ("on" or "off" or "true" or "false" or "1" or "0"))
        {
            return new CmdResult(success: false, "Usage: nored on OR ancient_affection.nored on");
        }

        bool disabledByCommand = value is "on" or "true" or "1";
        bool previousByCommand = AncientAffectionStore.SetRedChoicesDisabled(disabledByCommand);
        return new CmdResult(success: true, $"Red choices: {(previousByCommand ? "disabled" : "enabled")} -> {(disabledByCommand ? "disabled" : "enabled")}.");
    }

    private static CmdResult Birthday(string[] args)
    {
        string value = args.Length > 1 ? args[1].ToLowerInvariant() : "status";
        if (value is "status" or "get")
        {
            AncientAffectionStore.Birthday? birthday = AncientAffectionStore.GetBirthday();
            string status = birthday is { } date
                ? $"{date.Month}/{date.Day}, today: {AncientAffectionStore.IsBirthdayToday()}"
                : "not set";
            return new CmdResult(success: true, $"Birthday: {status}");
        }

        if (value is "clear" or "reset" or "off")
        {
            AncientAffectionStore.ClearBirthday();
            return new CmdResult(success: true, "Birthday cleared.");
        }

        if (args.Length < 3 || !int.TryParse(args[1], out int month) || !int.TryParse(args[2], out int day))
        {
            return new CmdResult(success: false, "Usage: ancient_affection birthday 7 5 OR ancient_affection birthday status");
        }

        if (!AncientAffectionStore.SetBirthday(month, day))
        {
            return new CmdResult(success: false, "Birthday must be a valid month/day. February 29 is allowed.");
        }

        return new CmdResult(success: true, $"Birthday set to {month}/{day}. Today: {AncientAffectionStore.IsBirthdayToday()}");
    }

    private static readonly Func<CardModel>[] VulnerableDeckCardFactories =
    [
        () => ModelDb.Card<Cruelty>(),
        () => ModelDb.Card<Vicious>(),
        () => ModelDb.Card<Dominate>(),
        () => ModelDb.Card<MoltenFist>(),
        () => ModelDb.Card<Bash>(),
        () => ModelDb.Card<Uppercut>(),
        () => ModelDb.Card<Shockwave>(),
        () => ModelDb.Card<Tremble>(),
        () => ModelDb.Card<Taunt>(),
        () => ModelDb.Card<Bully>(),
        () => ModelDb.Card<Bully>(),
        () => ModelDb.Card<Dismantle>(),
        () => ModelDb.Card<Bludgeon>(),
        () => ModelDb.Card<Colossus>(),
        () => ModelDb.Card<Impervious>(),
        () => ModelDb.Card<Offering>(),
    ];

    private static readonly Func<RelicModel>[] VulnerableDeckRelicFactories =
    [
        () => ModelDb.Relic<PaperPhrog>(),
        () => ModelDb.Relic<BagOfMarbles>(),
        () => ModelDb.Relic<Lantern>(),
        () => ModelDb.Relic<BagOfPreparation>(),
        () => ModelDb.Relic<Vajra>(),
    ];

    private static CmdResult Deck(Player? issuingPlayer, string[] args)
    {
        string preset = args.Length > 1 ? args[1].ToLowerInvariant() : "";
        return preset switch
        {
            "vuln" or "vulnerable" => GiveVulnerableDeck(issuingPlayer),
            _ => new CmdResult(success: false, "Usage: ancient_affection deck vuln (or ancient_affection vuln_deck)"),
        };
    }

    private static CmdResult GiveVulnerableDeck(Player? issuingPlayer)
    {
        if (!RunManager.Instance.IsInProgress || issuingPlayer == null)
        {
            return new CmdResult(success: false, "A run is currently not in progress!");
        }

        string summary = BuildVulnerableDeckSummary(issuingPlayer);
        Task task = ApplyVulnerableDeckAsync(issuingPlayer);
        return new CmdResult(task, success: true, summary);
    }

    private static CmdResult WarpToVakuuDuel(Player? issuingPlayer, string rawCharacter)
    {
        string characterKey = PrepareVakuuDuelStoryState(rawCharacter);
        if (RunManager.Instance.IsInProgress && issuingPlayer != null)
        {
            Task task = EnterVakuuEventRoomAsync(issuingPlayer);
            return new CmdResult(
                task,
                success: true,
                $"[{characterKey}] Prepared Vakuu duel state (stage=2) and warped into Vakuu's pre-combat event.");
        }

        return new CmdResult(
            success: true,
            $"[{characterKey}] Prepared Vakuu duel state (stage=2). Start an Ironclad run and run `ancient_affection vakuu_duel` (or `event VAKUU`).");
    }

    private static CmdResult GiveVulnerableDeckAndWarpToVakuuDuel(Player? issuingPlayer, string rawCharacter)
    {
        if (!RunManager.Instance.IsInProgress || issuingPlayer == null)
        {
            string preparedChar = PrepareVakuuDuelStoryState(rawCharacter);
            return new CmdResult(
                success: false,
                $"A run is currently not in progress! (Prepared [{preparedChar}] Vakuu stage=2; start an Ironclad run and re-run `ancient_affection vakuu_duel_vuln`.)");
        }

        string characterKey = PrepareVakuuDuelStoryState(rawCharacter);
        string deckSummary = BuildVulnerableDeckSummary(issuingPlayer);
        Task task = ApplyVulnerableDeckAndWarpAsync(issuingPlayer);
        return new CmdResult(
            task,
            success: true,
            $"[{characterKey}] {deckSummary}\nWarping into Vakuu's pre-combat duel event (stage=2)...");
    }

    private static string PrepareVakuuDuelStoryState(string rawCharacter)
    {
        string characterKey = AncientAffectionStore.NormalizeCharacterKey(rawCharacter);
        AncientAffectionStore.SetStoryStage(AncientAffectionStore.VakuuKey, 2, characterKey);
        AncientAffectionStore.MarkStorySceneSeen("VAKUU_IC_CH0_SLAVE", characterKey);
        AncientAffectionStore.MarkStorySceneSeen("VAKUU_IC_CH1_RESIST", characterKey);
        AncientAffectionStore.MarkStorySceneSeen(AncientStoryConversations.FlagVakuuControlCracked, characterKey);
        AncientAffectionStore.UnmarkStorySceneSeen("VAKUU_IC_CH2_STRIKE_DOWN", characterKey);
        AncientAffectionStore.UnmarkStorySceneSeen(AncientStoryConversations.FlagVakuuDefeated, characterKey);
        AncientAffectionStore.UnmarkStorySceneSeen(AncientStoryConversations.FlagVakuuJudgmentDone, characterKey);
        AncientAffectionStore.UnmarkStorySceneSeen(AncientStoryConversations.FlagVakuuMercy, characterKey);
        AncientAffectionStore.UnmarkStorySceneSeen(AncientStoryConversations.FlagVakuuRedeemed, characterKey);
        AncientAffectionStore.UnmarkStorySceneSeen(AncientStoryConversations.FlagVakuuObliterated, characterKey);
        return characterKey;
    }

    private static async Task ApplyVulnerableDeckAndWarpAsync(Player player)
    {
        await ApplyVulnerableDeckAsync(player);
        await EnterVakuuEventRoomAsync(player);
    }

    private static Task EnterVakuuEventRoomAsync(Player player)
    {
        EventModel vakuu = ModelDb.AncientEvent<Vakuu>();
        player.RunState.AppendToMapPointHistory(MapPointType.Ancient, RoomType.Event, vakuu.Id);
        return RunManager.Instance.EnterRoom(new EventRoom(vakuu));
    }

    private static async Task ApplyVulnerableDeckAsync(Player player)
    {
        List<CardModel> starterToRemove = player.Deck.Cards
            .Where(card =>
                card.Rarity == CardRarity.Basic ||
                card is StrikeIronclad or DefendIronclad)
            .ToList();
        if (starterToRemove.Count > 0)
        {
            await CardPileCmd.RemoveFromDeck(starterToRemove, showPreview: false);
        }

        var cardsToAdd = new List<CardModel>(VulnerableDeckCardFactories.Length);
        foreach (Func<CardModel> factory in VulnerableDeckCardFactories)
        {
            CardModel card = player.RunState.CreateCard(factory(), player);
            if (card.IsUpgradable)
            {
                CardCmd.Upgrade(card, CardPreviewStyle.None);
            }

            cardsToAdd.Add(card);
        }

        await CardPileCmd.Add(cardsToAdd, PileType.Deck, skipVisuals: true);

        foreach (Func<RelicModel> relicFactory in VulnerableDeckRelicFactories)
        {
            RelicModel canonical = relicFactory();
            if (player.Relics.Any(owned => owned.Id == canonical.Id))
            {
                continue;
            }

            await RelicCmd.Obtain(canonical.ToMutable(), player);
        }

        int missingHp = player.Creature.MaxHp - player.Creature.CurrentHp;
        if (missingHp > 0)
        {
            await CreatureCmd.Heal(player.Creature, missingHp, playAnim: false);
        }
    }

    private static string BuildVulnerableDeckSummary(Player player)
    {
        List<string> cardNames = VulnerableDeckCardFactories
            .Select(factory => $"{factory().Title}+")
            .ToList();
        List<string> relicNames = VulnerableDeckRelicFactories
            .Select(factory =>
            {
                RelicModel relic = factory();
                string title = relic.Title.GetFormattedText();
                return player.Relics.Any(owned => owned.Id == relic.Id)
                    ? $"{title} (owned)"
                    : title;
            })
            .ToList();
        int missingHp = Math.Max(0, player.Creature.MaxHp - player.Creature.CurrentHp);
        return $"Applied Vulnerable Deck ({cardNames.Count} upgraded cards, starter Strikes/Defends/Bash removed, HP healed +{missingHp} -> {player.Creature.MaxHp}/{player.Creature.MaxHp}):\n" +
               $"  Cards: {string.Join(", ", cardNames)}\n" +
               $"  Relics: {string.Join(", ", relicNames)}";
    }

    private static CmdResult GiveBelovedNeowsBones(Player? issuingPlayer)
    {
        if (issuingPlayer == null)
        {
            return new CmdResult(success: false, "A run is currently not in progress!");
        }

        RelicModel relic = ModelDb.Relic<BelovedNeowsBones>().ToMutable();
        TaskHelper.RunSafely(RelicCmd.Obtain(relic, issuingPlayer));
        return new CmdResult(success: true, "Added Beloved Neow's Bones.");
    }

    private static string NormalizeAncientKey(string value)
    {
        string normalized = value.ToUpperInvariant();
        return normalized switch
        {
            "BAKU" => AncientAffectionStore.VakuuKey,
            "바쿠" => AncientAffectionStore.VakuuKey,
            "TEZ" => AncientAffectionStore.TezcataraKey,
            "테즈타카라" => AncientAffectionStore.TezcataraKey,
            "노누파이페" => AncientAffectionStore.NonupeipeKey,
            "다브" => AncientAffectionStore.DarvKey,
            "니오우" => AncientAffectionStore.NeowKey,
            "오로바스" => AncientAffectionStore.OrobasKey,
            _ => normalized,
        };
    }
}
