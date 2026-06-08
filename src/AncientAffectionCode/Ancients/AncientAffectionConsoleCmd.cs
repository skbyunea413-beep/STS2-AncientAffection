using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.Players;

namespace AncientAffection;

public sealed class AncientAffectionConsoleCmd : AbstractConsoleCmd
{
    private static readonly string[] Actions = ["get", "add", "set", "reset"];

    public override string CmdName => "ancient_affection";

    public override string Args => "[get|add|set|reset] [ancientKey] [amount]";

    public override string Description => "Gets or changes ancient affection. Default ancientKey is NEOW.";

    public override bool IsNetworked => false;

    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        AncientAffectionStore.RegisterDataStore();

        string action = args.Length > 0 ? args[0].ToLowerInvariant() : "get";
        string ancientKey = args.Length > 1 ? NormalizeAncientKey(args[1]) : AncientAffectionStore.NeowKey;

        return action switch
        {
            "get" => Get(ancientKey),
            "add" => Add(ancientKey, args),
            "set" => Set(ancientKey, args),
            "reset" => Reset(ancientKey),
            _ => new CmdResult(success: false, $"Unknown action '{action}'. Use: get, add, set, reset."),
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
            return CompleteArgument(AncientAffectionStore.AncientKeys, [args[0]], args[1]);
        }

        return base.GetArgumentCompletions(player, args);
    }

    private static CmdResult Get(string ancientKey)
    {
        int value = AncientAffectionStore.Get(ancientKey);
        return new CmdResult(success: true, $"{ancientKey} affection: {value}/{AncientAffectionStore.MaxAffection}");
    }

    private static CmdResult Add(string ancientKey, string[] args)
    {
        if (args.Length < 3 || !int.TryParse(args[2], out int amount))
        {
            return new CmdResult(success: false, "Usage: ancient_affection add [ancientKey] [amount]");
        }

        AncientAffectionStore.AffectionChange change = AncientAffectionStore.Increment(ancientKey, amount);
        return new CmdResult(success: true, $"{ancientKey} affection: {change.PreviousValue} -> {change.Value} ({change.Delta:+#;-#;0})");
    }

    private static CmdResult Set(string ancientKey, string[] args)
    {
        if (args.Length < 3 || !int.TryParse(args[2], out int value))
        {
            return new CmdResult(success: false, "Usage: ancient_affection set [ancientKey] [value]");
        }

        AncientAffectionStore.AffectionChange change = AncientAffectionStore.Set(ancientKey, value);
        return new CmdResult(success: true, $"{ancientKey} affection: {change.PreviousValue} -> {change.Value} ({change.Delta:+#;-#;0})");
    }

    private static CmdResult Reset(string ancientKey)
    {
        AncientAffectionStore.AffectionChange change = AncientAffectionStore.Set(ancientKey, 0);
        return new CmdResult(success: true, $"{ancientKey} affection reset: {change.PreviousValue} -> {change.Value}");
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
