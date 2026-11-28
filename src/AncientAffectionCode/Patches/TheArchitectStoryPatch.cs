using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace AncientAffection;

[HarmonyPatch]
internal static class TheArchitectStoryPatch
{
    private const string IroncladCharacterKey = "IRONCLAD";

    private sealed class ArchitectStoryState
    {
        public bool InjectedChoices;
        public bool CompletedStory;
    }

    private sealed record ArchitectBubbleLine(string LocKey, AncientDialogueSpeaker Speaker);

    private sealed record ArchitectBranchSpec(
        string OptionSuffix,
        IReadOnlyList<string> FlagsToMark,
        IReadOnlyList<ArchitectBubbleLine> Lines);

    private static readonly MegaCrit.Sts2.Core.Logging.Logger Logger =
        new(MainFile.ModId, LogType.Generic);

    private static readonly ConditionalWeakTable<TheArchitect, ArchitectStoryState> States = new();

    private static readonly PropertyInfo? ArchitectCreatureProperty =
        AccessTools.Property(typeof(TheArchitect), "ArchitectCreature");

    private static readonly PropertyInfo? SpeechBubbleProperty =
        AccessTools.Property(typeof(TheArchitect), "SpeechBubble");

    private static readonly PropertyInfo? IsOnLastLineProperty =
        AccessTools.Property(typeof(TheArchitect), "IsOnLastLine");

    private static readonly FieldInfo? EmptyLocStringField =
        AccessTools.Field(typeof(TheArchitect), "_emptyLocString");

    private static readonly MethodInfo? SetEventStateMethod =
        AccessTools.Method(typeof(EventModel), "SetEventState");

    private static readonly MethodInfo? CreateProceedOptionMethod =
        AccessTools.Method(typeof(TheArchitect), "CreateProceedOption");

    [HarmonyPatch(typeof(EventModel), "SetEventState")]
    [HarmonyPrefix]
    private static void InjectIroncladChoicesPrefix(
        EventModel __instance,
        ref IEnumerable<EventOption> eventOptions)
    {
        if (__instance is not TheArchitect architect ||
            architect.Owner == null ||
            AncientAffectionMultiplayer.IsRealMultiplayer(architect.Owner) ||
            !LocalContext.IsMe(architect.Owner))
        {
            return;
        }

        if (AncientAffectionStore.ResolveCharacterKey(architect.Owner) != IroncladCharacterKey)
        {
            return;
        }

        if (ArchitectCreatureProperty?.GetValue(architect) is not Creature)
        {
            return;
        }

        if (IsOnLastLineProperty?.GetValue(architect) is not bool isOnLastLine || !isOnLastLine)
        {
            return;
        }

        ArchitectStoryState state = States.GetOrCreateValue(architect);
        if (state.InjectedChoices || state.CompletedStory)
        {
            return;
        }

        List<EventOption> existing = eventOptions as List<EventOption> ?? eventOptions.ToList();
        if (existing.Count != 1 ||
            !string.Equals(existing[0].TextKey, "PROCEED", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        state.InjectedChoices = true;
        IReadOnlyList<ArchitectBranchSpec> branches = BuildBranchesForIronclad();
        var options = new List<EventOption>(branches.Count);
        foreach (ArchitectBranchSpec branch in branches)
        {
            string titleKey = $"THE_ARCHITECT.IC_STORY.{branch.OptionSuffix}.title";
            string descKey = $"THE_ARCHITECT.IC_STORY.{branch.OptionSuffix}.description";
            var title = new LocString("ancients", titleKey);
            var description = new LocString("ancients", descKey);
            options.Add(new EventOption(
                    architect,
                    () => StartBranchAsync(architect, state, branch),
                    title,
                    description,
                    $"THE_ARCHITECT.IC_STORY.{branch.OptionSuffix}",
                    [])
                .ThatWontSaveToChoiceHistory()
                .WithOverridenHistoryName(title));
        }

        eventOptions = options;
        Logger.Info("[ArchitectStory] Injected 3 Ironclad summit dialogue choices.");
    }

    private static IReadOnlyList<ArchitectBranchSpec> BuildBranchesForIronclad()
    {
        bool knowsTruth = AncientAffectionStore.HasSeenStoryScene(
            AncientStoryConversations.FlagTruthNeowBlight,
            IroncladCharacterKey);
        if (!knowsTruth)
        {
            return
            [
                new(
                    "TRUTH.BLIND_KILL",
                    [
                        AncientStoryConversations.FlagArchitectMet,
                        AncientStoryConversations.FlagTruthNeowBlight,
                        AncientStoryConversations.FlagTruthIroncladDoubt,
                    ],
                    [
                        new("THE_ARCHITECT.IC_STORY.TRUTH.BLIND_KILL.0", AncientDialogueSpeaker.Character),
                        new("THE_ARCHITECT.IC_STORY.TRUTH.BLIND_KILL.1", AncientDialogueSpeaker.Ancient),
                        new("THE_ARCHITECT.IC_STORY.TRUTH.BLIND_KILL.2", AncientDialogueSpeaker.Character),
                    ]),
                new(
                    "TRUTH.ASK_NAME",
                    [
                        AncientStoryConversations.FlagArchitectMet,
                        AncientStoryConversations.FlagTruthNeowBlight,
                        AncientStoryConversations.FlagTruthIroncladDoubt,
                    ],
                    [
                        new("THE_ARCHITECT.IC_STORY.TRUTH.ASK_NAME.0", AncientDialogueSpeaker.Character),
                        new("THE_ARCHITECT.IC_STORY.TRUTH.ASK_NAME.1", AncientDialogueSpeaker.Ancient),
                        new("THE_ARCHITECT.IC_STORY.TRUTH.ASK_NAME.2", AncientDialogueSpeaker.Character),
                    ]),
                new(
                    "TRUTH.SMELL_BLIGHT",
                    [
                        AncientStoryConversations.FlagArchitectMet,
                        AncientStoryConversations.FlagTruthNeowBlight,
                        AncientStoryConversations.FlagTruthBlightScent,
                    ],
                    [
                        new("THE_ARCHITECT.IC_STORY.TRUTH.SMELL_BLIGHT.0", AncientDialogueSpeaker.Character),
                        new("THE_ARCHITECT.IC_STORY.TRUTH.SMELL_BLIGHT.1", AncientDialogueSpeaker.Ancient),
                        new("THE_ARCHITECT.IC_STORY.TRUTH.SMELL_BLIGHT.2", AncientDialogueSpeaker.Character),
                    ]),
            ];
        }

        bool neowConfessed = AncientAffectionStore.HasSeenStoryScene(
            AncientStoryConversations.FlagNeowConfessed,
            IroncladCharacterKey);
        bool attemptedPlea = AncientAffectionStore.HasSeenStoryScene(
            AncientStoryConversations.FlagArchitectPleaAttempted,
            IroncladCharacterKey);

        if (!attemptedPlea)
        {
            string secondBranchKey = neowConfessed ? "PLEA.NEOW_WAVERING" : "PLEA.UNCONFESSED_PLEA";
            return
            [
                new(
                    "PLEA.BREAK_FREE",
                    [
                        AncientStoryConversations.FlagArchitectMet,
                        AncientStoryConversations.FlagArchitectReturnConfronted,
                        AncientStoryConversations.FlagArchitectPleaAttempted,
                    ],
                    [
                        new("THE_ARCHITECT.IC_STORY.PLEA.BREAK_FREE.0", AncientDialogueSpeaker.Character),
                        new("THE_ARCHITECT.IC_STORY.PLEA.BREAK_FREE.1", AncientDialogueSpeaker.Ancient),
                        new("THE_ARCHITECT.IC_STORY.PLEA.BREAK_FREE.2", AncientDialogueSpeaker.Character),
                    ]),
                new(
                    secondBranchKey,
                    [
                        AncientStoryConversations.FlagArchitectMet,
                        AncientStoryConversations.FlagArchitectReturnConfronted,
                        AncientStoryConversations.FlagArchitectPleaAttempted,
                    ],
                    [
                        new($"THE_ARCHITECT.IC_STORY.{secondBranchKey}.0", AncientDialogueSpeaker.Character),
                        new($"THE_ARCHITECT.IC_STORY.{secondBranchKey}.1", AncientDialogueSpeaker.Ancient),
                        new($"THE_ARCHITECT.IC_STORY.{secondBranchKey}.2", AncientDialogueSpeaker.Character),
                    ]),
                new(
                    "PLEA.WAKE_UP",
                    [
                        AncientStoryConversations.FlagArchitectMet,
                        AncientStoryConversations.FlagArchitectReturnConfronted,
                        AncientStoryConversations.FlagArchitectPleaAttempted,
                    ],
                    [
                        new("THE_ARCHITECT.IC_STORY.PLEA.WAKE_UP.0", AncientDialogueSpeaker.Character),
                        new("THE_ARCHITECT.IC_STORY.PLEA.WAKE_UP.1", AncientDialogueSpeaker.Ancient),
                        new("THE_ARCHITECT.IC_STORY.PLEA.WAKE_UP.2", AncientDialogueSpeaker.Character),
                    ]),
            ];
        }

        string middleKey = AncientAffectionStore.HasSeenStoryScene(
                AncientStoryConversations.FlagVakuuMercy,
                IroncladCharacterKey)
            ? "RELENTLESS.VAKUU_SAVED"
            : AncientAffectionStore.HasSeenStoryScene(
                AncientStoryConversations.FlagVakuuObliterated,
                IroncladCharacterKey)
                ? "RELENTLESS.VAKUU_OBLITERATED"
                : "RELENTLESS.NEOW_CHANGED";

        return
        [
            new(
                "RELENTLESS.SHOUT_AGAIN",
                [
                    AncientStoryConversations.FlagArchitectMet,
                    AncientStoryConversations.FlagArchitectReturnConfronted,
                ],
                [
                    new("THE_ARCHITECT.IC_STORY.RELENTLESS.SHOUT_AGAIN.0", AncientDialogueSpeaker.Character),
                    new("THE_ARCHITECT.IC_STORY.RELENTLESS.SHOUT_AGAIN.1", AncientDialogueSpeaker.Ancient),
                    new("THE_ARCHITECT.IC_STORY.RELENTLESS.SHOUT_AGAIN.2", AncientDialogueSpeaker.Character),
                ]),
            new(
                middleKey,
                [
                    AncientStoryConversations.FlagArchitectMet,
                    AncientStoryConversations.FlagArchitectReturnConfronted,
                ],
                [
                    new($"THE_ARCHITECT.IC_STORY.{middleKey}.0", AncientDialogueSpeaker.Character),
                    new($"THE_ARCHITECT.IC_STORY.{middleKey}.1", AncientDialogueSpeaker.Ancient),
                    new($"THE_ARCHITECT.IC_STORY.{middleKey}.2", AncientDialogueSpeaker.Character),
                ]),
            new(
                "RELENTLESS.NEVER_STOP",
                [
                    AncientStoryConversations.FlagArchitectMet,
                    AncientStoryConversations.FlagArchitectReturnConfronted,
                ],
                [
                    new("THE_ARCHITECT.IC_STORY.RELENTLESS.NEVER_STOP.0", AncientDialogueSpeaker.Character),
                    new("THE_ARCHITECT.IC_STORY.RELENTLESS.NEVER_STOP.1", AncientDialogueSpeaker.Ancient),
                    new("THE_ARCHITECT.IC_STORY.RELENTLESS.NEVER_STOP.2", AncientDialogueSpeaker.Character),
                ]),
        ];
    }

    private static async Task StartBranchAsync(
        TheArchitect architect,
        ArchitectStoryState state,
        ArchitectBranchSpec branch)
    {
        foreach (string flag in branch.FlagsToMark)
        {
            AncientAffectionStore.MarkStorySceneSeen(flag, IroncladCharacterKey);
        }

        var expandedLines = new List<ArchitectBubbleLine>(branch.Lines.Count * 2);
        foreach (ArchitectBubbleLine line in branch.Lines)
        {
            foreach (string key in AncientDialogueTier.CollectSequentialKeys(line.LocKey))
            {
                expandedLines.Add(new ArchitectBubbleLine(key, line.Speaker));
            }
        }

        await PlayBranchLineAsync(architect, state, expandedLines, 0);
    }

    private static Task PlayBranchLineAsync(
        TheArchitect architect,
        ArchitectStoryState state,
        IReadOnlyList<ArchitectBubbleLine> lines,
        int index)
    {
        if (LocalContext.IsMe(architect.Owner))
        {
            DismissActiveBubble(architect);
            if (index < lines.Count)
            {
                PlaySpeechBubble(architect, lines[index]);
            }
        }

        LocString emptyDesc = GetEmptyDescription();
        if (index < lines.Count - 1)
        {
            ArchitectBubbleLine currentLine = lines[index];
            ArchitectBubbleLine nextLine = lines[index + 1];
            string nextKey = currentLine.Speaker == AncientDialogueSpeaker.Ancient &&
                             nextLine.Speaker == AncientDialogueSpeaker.Character
                ? "THE_ARCHITECT.RESPOND"
                : "THE_ARCHITECT.CONTINUE";
            var nextOption = new EventOption(
                    architect,
                    () => PlayBranchLineAsync(architect, state, lines, index + 1),
                    new LocString("ancients", nextKey),
                    emptyDesc,
                    $"THE_ARCHITECT.IC_STORY.NEXT.{index}",
                    [])
                .ThatWontSaveToChoiceHistory();
            InvokeSetEventState(architect, emptyDesc, [nextOption]);
            return Task.CompletedTask;
        }

        state.CompletedStory = true;
        EventOption proceedOption = CreateVanillaProceedOption(architect);
        InvokeSetEventState(architect, emptyDesc, [proceedOption]);
        return Task.CompletedTask;
    }

    private static void DismissActiveBubble(TheArchitect architect)
    {
        if (SpeechBubbleProperty?.GetValue(architect) is NSpeechBubbleVfx existing &&
            GodotObject.IsInstanceValid(existing))
        {
            TaskHelper.RunSafely(existing.AnimOut());
        }

        SpeechBubbleProperty?.SetValue(architect, null);
    }

    private static void PlaySpeechBubble(TheArchitect architect, ArchitectBubbleLine line)
    {
        Creature? speaker = line.Speaker switch
        {
            AncientDialogueSpeaker.Ancient => ArchitectCreatureProperty?.GetValue(architect) as Creature,
            AncientDialogueSpeaker.Character => architect.Owner?.Creature,
            _ => null,
        };

        if (speaker == null || architect.Owner == null)
        {
            return;
        }

        var lineText = new LocString("ancients", line.LocKey);
#if STS2_114_API
        architect.Owner.Character.AddDetailsTo(lineText, architect.FoolPronounGuess);
#endif
        VfxColor color = line.Speaker == AncientDialogueSpeaker.Ancient
            ? VfxColor.DarkGray
            : architect.Owner.Character.SpeechBubbleColor;

        NSpeechBubbleVfx? bubble = TalkCmd.Play(lineText, speaker, color, VfxDuration.Forever);
        SpeechBubbleProperty?.SetValue(architect, bubble);
    }

    private static LocString GetEmptyDescription() =>
        EmptyLocStringField?.GetValue(null) as LocString ?? new LocString("ancients", "PROCEED.description");

    private static void InvokeSetEventState(TheArchitect architect, LocString description, IEnumerable<EventOption> options)
    {
        SetEventStateMethod?.Invoke(architect, [description, options]);
    }

    private static EventOption CreateVanillaProceedOption(TheArchitect architect)
    {
        if (CreateProceedOptionMethod?.Invoke(architect, null) is EventOption vanillaProceed)
        {
            return vanillaProceed;
        }

        throw new InvalidOperationException("TheArchitect.CreateProceedOption returned null.");
    }
}
