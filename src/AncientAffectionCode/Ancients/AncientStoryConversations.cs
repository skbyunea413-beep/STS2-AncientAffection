using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace AncientAffection;

internal static class AncientStoryConversations
{
    public const string FlagArchitectMet = "ARCHITECT_MET";
    public const string FlagTruthNeowBlight = "TRUTH_NEOW_BLIGHT";
    public const string FlagTruthIroncladDoubt = "TRUTH_IRONCLAD_DOUBT";
    public const string FlagTruthBlightScent = "TRUTH_BLIGHT_SCENT";
    public const string FlagArchitectPleaAttempted = "ARCHITECT_PLEA_ATTEMPTED";
    public const string FlagNeowSuspicion = "NEOW_SUSPICION";
    public const string FlagNeowConfessed = "NEOW_CONFESSED";
    public const string FlagNeowConfrontedBlade = "NEOW_CONFRONTED_BLADE";
    public const string FlagNeowSharedSin = "NEOW_SHARED_SIN";
    public const string FlagIroncladReclaimedWill = "IRONCLAD_RECLAIMED_WILL";
    public const string FlagNeowSoftening = "NEOW_SOFTENING";
    public const string FlagArchitectReturnConfronted = "ARCHITECT_RETURN_CONFRONTED";
    public const string FlagNeowIcCh5Done = "NEOW_IC_CH5_DONE";
    public const string FlagNeowGoalWakeArchitect = "NEOW_GOAL_WAKE_ARCHITECT";
    public const string FlagNeowIcCh6Done = "NEOW_IC_CH6_DONE";

    public const string FlagVakuuControlCracked = "VAKUU_CONTROL_CRACKED";
    public const string FlagVakuuDefeated = "VAKUU_DEFEATED";
    public const string FlagVakuuJudgmentDone = "VAKUU_JUDGMENT_DONE";
    public const string FlagVakuuMercy = "VAKUU_MERCY";
    public const string FlagVakuuRedeemed = "VAKUU_REDEEMED";
    public const string FlagVakuuObliterated = "VAKUU_OBLITERATED";

    public const string IroncladCharacterKey = "IRONCLAD";
    public const string VakuuPreFightChapterId = "VAKUU_IC_CH2_PRE_FIGHT";
    private const string VakuuAngryBgPath = "res://images/ancients/vakuu_angry.png";

    private static readonly MegaCrit.Sts2.Core.Logging.Logger Logger =
        new(MainFile.ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);

    private static readonly FieldInfo? ContentContainerField =
        AccessTools.Field(typeof(NAncientEventLayout), "_contentContainer");

    private static readonly FieldInfo? FakeNextButtonContainerField =
        AccessTools.Field(typeof(NAncientEventLayout), "_fakeNextButtonContainer");

    private static readonly FieldInfo? FakeNextButtonLabelField =
        AccessTools.Field(typeof(NAncientEventLayout), "_fakeNextButtonLabel");

    private static readonly FieldInfo? AncientBgContainerField =
        AccessTools.Field(typeof(NAncientEventLayout), "_ancientBgContainer");

    private static readonly FieldInfo? AncientEventField =
        AccessTools.Field(typeof(NAncientEventLayout), "_ancientEvent");

    private static readonly FieldInfo? DialogueListField =
        AccessTools.Field(typeof(NAncientEventLayout), "_dialogue");

    private static readonly FieldInfo? EventEnteringCombatField =
        AccessTools.Field(typeof(EventModel), "EnteringEventCombat");

    private static readonly PropertyInfo? EventNodeProperty =
        AccessTools.Property(typeof(EventModel), nameof(EventModel.Node));

    private static readonly MethodInfo? ClearAncientDialogueMethod =
        AccessTools.Method(typeof(NAncientEventLayout), "ClearDialogue");

    private sealed class VakuuDuelResumeContext
    {
        public required string AncientKey { get; init; }
        public required string CharacterKey { get; init; }
        public required string Sfx { get; init; }
        public required bool IsMarried { get; init; }
        public required StoryChapterSpec AftermathChapter { get; init; }
        public required Func<AncientEventModel, string, int, Rng, RelicModel> RewardFactory { get; init; }
        public required Action<AncientEventModel> UpdateRunHistory { get; init; }
        public required Action<AncientEventModel, LocString> SetEventFinished { get; init; }
        public required Action<AncientEventModel, LocString, IEnumerable<EventOption>> SetEventState { get; init; }
        public bool AwaitLayoutDialogue { get; set; }
    }

    private static readonly ConditionalWeakTable<EventModel, VakuuDuelResumeContext> PendingVakuuDuelResumes = new();
    private static readonly ConditionalWeakTable<NAncientEventLayout, TaskCompletionSource<bool>> PendingDialogueCompletionWaiters = new();

    private static readonly IReadOnlyList<StoryLineSpec> VakuuPreFightOpeningLines =
    [
        new("open.0", AncientDialogueSpeaker.Ancient),
        new("open.1", AncientDialogueSpeaker.Character),
        new("open.2", AncientDialogueSpeaker.Ancient),
    ];

    private static readonly IReadOnlyList<StoryLineSpec> VakuuPreFightClashLines =
    [
        new("choice.FIGHT_VAKUU.0", AncientDialogueSpeaker.Character),
        new("choice.FIGHT_VAKUU.1", AncientDialogueSpeaker.Ancient),
    ];

    private static readonly IReadOnlyList<StoryLineSpec> VakuuPreFightDeferLines =
    [
        new("choice.DEFER_FIGHT.0", AncientDialogueSpeaker.Ancient),
    ];

    internal sealed record StoryLineSpec(string KeySuffix, AncientDialogueSpeaker Speaker);

    internal sealed record StoryChoiceSpec(
        string ChoiceId,
        int AffectionDelta,
        IReadOnlyList<string> MarkFlags,
        AncientReactionTrigger ReactionTrigger,
        IReadOnlyList<StoryLineSpec> ResolutionLines);

    internal sealed record StoryChapterSpec(
        string ChapterId,
        int NextStage,
        IReadOnlyList<string> CompleteFlags,
        IReadOnlyList<StoryLineSpec> OpeningLines,
        IReadOnlyList<StoryChoiceSpec> Choices);

    private static readonly IReadOnlyDictionary<string, StoryChapterSpec> NeowIroncladChapters =
        new Dictionary<string, StoryChapterSpec>(StringComparer.Ordinal)
        {
            ["NEOW_IC_CH0_PUPPET"] = new(
                "NEOW_IC_CH0_PUPPET",
                1,
                [],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                    new("open.1", AncientDialogueSpeaker.Character),
                    new("open.2", AncientDialogueSpeaker.Ancient),
                ],
                [
                    new(
                        "OBEY_VAKUU",
                        15,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.OBEY_VAKUU.0", AncientDialogueSpeaker.Character),
                            new("choice.OBEY_VAKUU.1", AncientDialogueSpeaker.Ancient),
                            new("choice.OBEY_VAKUU.2", AncientDialogueSpeaker.Character),
                        ]),
                    new(
                        "HUNGER_BLOOD",
                        10,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.HUNGER_BLOOD.0", AncientDialogueSpeaker.Character),
                            new("choice.HUNGER_BLOOD.1", AncientDialogueSpeaker.Ancient),
                            new("choice.HUNGER_BLOOD.2", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "STARE_NEOW",
                        25,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.STARE_NEOW.0", AncientDialogueSpeaker.Character),
                            new("choice.STARE_NEOW.1", AncientDialogueSpeaker.Ancient),
                            new("choice.STARE_NEOW.2", AncientDialogueSpeaker.Character),
                        ]),
                ]),
            ["NEOW_IC_CH1_CHAINS"] = new(
                "NEOW_IC_CH1_CHAINS",
                2,
                [],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                    new("open.1", AncientDialogueSpeaker.Character),
                    new("open.2", AncientDialogueSpeaker.Ancient),
                ],
                [
                    new(
                        "WHY_KILL",
                        20,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.WHY_KILL.0", AncientDialogueSpeaker.Character),
                            new("choice.WHY_KILL.1", AncientDialogueSpeaker.Ancient),
                            new("choice.WHY_KILL.2", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "VAKUU_NOISE",
                        14,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.VAKUU_NOISE.0", AncientDialogueSpeaker.Character),
                            new("choice.VAKUU_NOISE.1", AncientDialogueSpeaker.Ancient),
                            new("choice.VAKUU_NOISE.2", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "QUIET_LISTEN",
                        28,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.QUIET_LISTEN.0", AncientDialogueSpeaker.Character),
                            new("choice.QUIET_LISTEN.1", AncientDialogueSpeaker.Ancient),
                            new("choice.QUIET_LISTEN.2", AncientDialogueSpeaker.Ancient),
                        ]),
                ]),
            ["NEOW_IC_CH2_CRACK"] = new(
                "NEOW_IC_CH2_CRACK",
                3,
                [],
                [
                    new("open.0", AncientDialogueSpeaker.Character),
                    new("open.1", AncientDialogueSpeaker.Ancient),
                    new("open.2", AncientDialogueSpeaker.Character),
                ],
                [
                    new(
                        "SMELL_TEA",
                        15,
                        [FlagNeowSuspicion],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.SMELL_TEA.0", AncientDialogueSpeaker.Character),
                            new("choice.SMELL_TEA.1", AncientDialogueSpeaker.Ancient),
                            new("choice.SMELL_TEA.2", AncientDialogueSpeaker.Character),
                        ]),
                    new(
                        "ASK_NAME",
                        25,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.ASK_NAME.0", AncientDialogueSpeaker.Character),
                            new("choice.ASK_NAME.1", AncientDialogueSpeaker.Ancient),
                            new("choice.ASK_NAME.2", AncientDialogueSpeaker.Character),
                        ]),
                    new(
                        "CLENCH_BLADE",
                        18,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.CLENCH_BLADE.0", AncientDialogueSpeaker.Character),
                            new("choice.CLENCH_BLADE.1", AncientDialogueSpeaker.Ancient),
                        ]),
                ]),
            ["NEOW_IC_CH3_TRUTH"] = new(
                "NEOW_IC_CH3_TRUTH",
                4,
                [FlagNeowConfessed],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                    new("open.1", AncientDialogueSpeaker.Character),
                    new("open.2", AncientDialogueSpeaker.Ancient),
                    new("open.3", AncientDialogueSpeaker.Ancient),
                ],
                [
                    new(
                        "POINT_BLADE",
                        -10,
                        [FlagNeowConfrontedBlade],
                        AncientReactionTrigger.RedChoice,
                        [
                            new("choice.POINT_BLADE.0", AncientDialogueSpeaker.Character),
                            new("choice.POINT_BLADE.1", AncientDialogueSpeaker.Ancient),
                            new("choice.POINT_BLADE.2", AncientDialogueSpeaker.Character),
                        ]),
                    new(
                        "ASK_WHY",
                        20,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.ASK_WHY.0", AncientDialogueSpeaker.Character),
                            new("choice.ASK_WHY.1", AncientDialogueSpeaker.Ancient),
                            new("choice.ASK_WHY.2", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "HOLD_SILENCE",
                        35,
                        [FlagNeowSharedSin],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.HOLD_SILENCE.0", AncientDialogueSpeaker.Character),
                            new("choice.HOLD_SILENCE.1", AncientDialogueSpeaker.Ancient),
                            new("choice.HOLD_SILENCE.2", AncientDialogueSpeaker.Ancient),
                        ]),
                ]),
            ["NEOW_IC_CH4_AWAKENING"] = new(
                "NEOW_IC_CH4_AWAKENING",
                5,
                [FlagIroncladReclaimedWill, FlagNeowSoftening],
                [
                    new("open.0", AncientDialogueSpeaker.Character),
                    new("open.1", AncientDialogueSpeaker.Ancient),
                    new("open.2", AncientDialogueSpeaker.Character),
                ],
                [
                    new(
                        "BREAK_CHAINS",
                        22,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.BREAK_CHAINS.0", AncientDialogueSpeaker.Character),
                            new("choice.BREAK_CHAINS.1", AncientDialogueSpeaker.Ancient),
                            new("choice.BREAK_CHAINS.2", AncientDialogueSpeaker.Character),
                        ]),
                    new(
                        "STAY_WITH_SIN",
                        38,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.STAY_WITH_SIN.0", AncientDialogueSpeaker.Character),
                            new("choice.STAY_WITH_SIN.1", AncientDialogueSpeaker.Ancient),
                            new("choice.STAY_WITH_SIN.2", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "LOOK_AT_SELF",
                        26,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.LOOK_AT_SELF.0", AncientDialogueSpeaker.Character),
                            new("choice.LOOK_AT_SELF.1", AncientDialogueSpeaker.Ancient),
                            new("choice.LOOK_AT_SELF.2", AncientDialogueSpeaker.Character),
                        ]),
                ]),
            ["NEOW_IC_CH5_RETURN"] = new(
                "NEOW_IC_CH5_RETURN",
                6,
                [FlagNeowIcCh5Done, FlagNeowGoalWakeArchitect],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                    new("open.1", AncientDialogueSpeaker.Character),
                    new("open.2", AncientDialogueSpeaker.Ancient),
                ],
                [
                    new(
                        "CARRY_TRUTH",
                        25,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.CARRY_TRUTH.0", AncientDialogueSpeaker.Character),
                            new("choice.CARRY_TRUTH.1", AncientDialogueSpeaker.Ancient),
                            new("choice.CARRY_TRUTH.2", AncientDialogueSpeaker.Character),
                        ]),
                    new(
                        "PROTECT_HER",
                        40,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.PROTECT_HER.0", AncientDialogueSpeaker.Character),
                            new("choice.PROTECT_HER.1", AncientDialogueSpeaker.Ancient),
                            new("choice.PROTECT_HER.2", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "OWN_PATH",
                        20,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.OWN_PATH.0", AncientDialogueSpeaker.Character),
                            new("choice.OWN_PATH.1", AncientDialogueSpeaker.Ancient),
                            new("choice.OWN_PATH.2", AncientDialogueSpeaker.Character),
                        ]),
                ]),
            ["NEOW_IC_CH6_VAKUU_ECHO"] = new(
                "NEOW_IC_CH6_VAKUU_ECHO",
                7,
                [FlagNeowIcCh6Done],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                    new("open.1", AncientDialogueSpeaker.Character),
                    new("open.2", AncientDialogueSpeaker.Ancient),
                ],
                [
                    new(
                        "VAKUU_PROOF",
                        30,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.VAKUU_PROOF.0", AncientDialogueSpeaker.Character),
                            new("choice.VAKUU_PROOF.1", AncientDialogueSpeaker.Ancient),
                            new("choice.VAKUU_PROOF.2", AncientDialogueSpeaker.Character),
                        ]),
                    new(
                        "SAVE_ALL",
                        38,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.SAVE_ALL.0", AncientDialogueSpeaker.Character),
                            new("choice.SAVE_ALL.1", AncientDialogueSpeaker.Ancient),
                            new("choice.SAVE_ALL.2", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "NEXT_CLIMB",
                        24,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.NEXT_CLIMB.0", AncientDialogueSpeaker.Character),
                            new("choice.NEXT_CLIMB.1", AncientDialogueSpeaker.Ancient),
                        ]),
                ]),
            ["NEOW_IC_CH6_VAKUU_OBLITERATED"] = new(
                "NEOW_IC_CH6_VAKUU_OBLITERATED",
                7,
                [FlagNeowIcCh6Done],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                    new("open.1", AncientDialogueSpeaker.Character),
                    new("open.2", AncientDialogueSpeaker.Ancient),
                ],
                [
                    new(
                        "NECESSARY_END",
                        18,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.NECESSARY_END.0", AncientDialogueSpeaker.Character),
                            new("choice.NECESSARY_END.1", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "DIFFERENT_FOR_ARCHITECT",
                        32,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.DIFFERENT_FOR_ARCHITECT.0", AncientDialogueSpeaker.Character),
                            new("choice.DIFFERENT_FOR_ARCHITECT.1", AncientDialogueSpeaker.Ancient),
                            new("choice.DIFFERENT_FOR_ARCHITECT.2", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "SILENT_NOD",
                        24,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.SILENT_NOD.0", AncientDialogueSpeaker.Character),
                            new("choice.SILENT_NOD.1", AncientDialogueSpeaker.Ancient),
                        ]),
                ]),
            ["NEOW_IC_SIT_FERAL"] = new(
                "NEOW_IC_SIT_FERAL",
                3,
                [],
                [
                    new("open.0", AncientDialogueSpeaker.Character),
                    new("open.1", AncientDialogueSpeaker.Ancient),
                ],
                [
                    new(
                        "FIGHT_VAKUU",
                        24,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.FIGHT_VAKUU.0", AncientDialogueSpeaker.Character),
                            new("choice.FIGHT_VAKUU.1", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "CARVE_BLADE",
                        16,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.CARVE_BLADE.0", AncientDialogueSpeaker.Character),
                            new("choice.CARVE_BLADE.1", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "LOOK_SUMMIT",
                        20,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.LOOK_SUMMIT.0", AncientDialogueSpeaker.Character),
                            new("choice.LOOK_SUMMIT.1", AncientDialogueSpeaker.Ancient),
                        ]),
                ]),
            ["NEOW_IC_SIT_AFTER_TRUTH"] = new(
                "NEOW_IC_SIT_AFTER_TRUTH",
                5,
                [],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                    new("open.1", AncientDialogueSpeaker.Character),
                ],
                [
                    new(
                        "SPEAK_HONEST",
                        28,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.SPEAK_HONEST.0", AncientDialogueSpeaker.Character),
                            new("choice.SPEAK_HONEST.1", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "REST_BY_TAIL",
                        32,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.REST_BY_TAIL.0", AncientDialogueSpeaker.Character),
                            new("choice.REST_BY_TAIL.1", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "STEEL_RESOLVE",
                        20,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.STEEL_RESOLVE.0", AncientDialogueSpeaker.Character),
                            new("choice.STEEL_RESOLVE.1", AncientDialogueSpeaker.Ancient),
                        ]),
                ]),
            ["NEOW_IC_SIT_MARRIED"] = new(
                "NEOW_IC_SIT_MARRIED",
                5,
                [],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                    new("open.1", AncientDialogueSpeaker.Character),
                ],
                [
                    new(
                        "LEAN_AGAINST",
                        0,
                        [],
                        AncientReactionTrigger.MarriageBond,
                        [
                            new("choice.LEAN_AGAINST.0", AncientDialogueSpeaker.Character),
                            new("choice.LEAN_AGAINST.1", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "QUIET_PROMISE",
                        0,
                        [],
                        AncientReactionTrigger.MarriageBond,
                        [
                            new("choice.QUIET_PROMISE.0", AncientDialogueSpeaker.Character),
                            new("choice.QUIET_PROMISE.1", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "SHARE_WARMTH",
                        0,
                        [],
                        AncientReactionTrigger.MarriageBond,
                        [
                            new("choice.SHARE_WARMTH.0", AncientDialogueSpeaker.Character),
                            new("choice.SHARE_WARMTH.1", AncientDialogueSpeaker.Ancient),
                        ]),
                ]),
        };

    private static readonly IReadOnlyDictionary<string, StoryChapterSpec> VakuuIroncladChapters =
        new Dictionary<string, StoryChapterSpec>(StringComparer.Ordinal)
        {
            ["VAKUU_IC_CH0_SLAVE"] = new(
                "VAKUU_IC_CH0_SLAVE",
                1,
                [],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                    new("open.1", AncientDialogueSpeaker.Character),
                    new("open.2", AncientDialogueSpeaker.Ancient),
                ],
                [
                    new(
                        "SNARL_DEMON",
                        14,
                        [],
                        AncientReactionTrigger.RedChoice,
                        [
                            new("choice.SNARL_DEMON.0", AncientDialogueSpeaker.Character),
                            new("choice.SNARL_DEMON.1", AncientDialogueSpeaker.Ancient),
                            new("choice.SNARL_DEMON.2", AncientDialogueSpeaker.Character),
                        ]),
                    new(
                        "CLENCH_CHAINS",
                        22,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.CLENCH_CHAINS.0", AncientDialogueSpeaker.Character),
                            new("choice.CLENCH_CHAINS.1", AncientDialogueSpeaker.Ancient),
                            new("choice.CLENCH_CHAINS.2", AncientDialogueSpeaker.Character),
                        ]),
                    new(
                        "ASK_FACE",
                        18,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.ASK_FACE.0", AncientDialogueSpeaker.Character),
                            new("choice.ASK_FACE.1", AncientDialogueSpeaker.Ancient),
                            new("choice.ASK_FACE.2", AncientDialogueSpeaker.Character),
                        ]),
                ]),
            ["VAKUU_IC_CH1_RESIST"] = new(
                "VAKUU_IC_CH1_RESIST",
                2,
                [FlagVakuuControlCracked],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                    new("open.1", AncientDialogueSpeaker.Character),
                    new("open.2", AncientDialogueSpeaker.Ancient),
                ],
                [
                    new(
                        "STEP_FORWARD",
                        24,
                        [],
                        AncientReactionTrigger.RedChoice,
                        [
                            new("choice.STEP_FORWARD.0", AncientDialogueSpeaker.Character),
                            new("choice.STEP_FORWARD.1", AncientDialogueSpeaker.Ancient),
                            new("choice.STEP_FORWARD.2", AncientDialogueSpeaker.Character),
                        ]),
                    new(
                        "REJECT_PACT",
                        26,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.REJECT_PACT.0", AncientDialogueSpeaker.Character),
                            new("choice.REJECT_PACT.1", AncientDialogueSpeaker.Ancient),
                            new("choice.REJECT_PACT.2", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "SEE_FEAR",
                        20,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.SEE_FEAR.0", AncientDialogueSpeaker.Character),
                            new("choice.SEE_FEAR.1", AncientDialogueSpeaker.Ancient),
                            new("choice.SEE_FEAR.2", AncientDialogueSpeaker.Character),
                        ]),
                ]),
            ["VAKUU_IC_CH2_STRIKE_DOWN"] = new(
                "VAKUU_IC_CH2_STRIKE_DOWN",
                3,
                [FlagVakuuDefeated],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                ],
                [
                    new(
                        "HOLD_BLADE",
                        20,
                        [],
                        AncientReactionTrigger.RedChoice,
                        [
                            new("choice.HOLD_BLADE.0", AncientDialogueSpeaker.Character),
                            new("choice.HOLD_BLADE.1", AncientDialogueSpeaker.Ancient),
                            new("choice.HOLD_BLADE.2", AncientDialogueSpeaker.Character),
                        ]),
                    new(
                        "STARE_DOWN",
                        28,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.STARE_DOWN.0", AncientDialogueSpeaker.Character),
                            new("choice.STARE_DOWN.1", AncientDialogueSpeaker.Ancient),
                            new("choice.STARE_DOWN.2", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "TEAR_CHAINS",
                        32,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.TEAR_CHAINS.0", AncientDialogueSpeaker.Character),
                            new("choice.TEAR_CHAINS.1", AncientDialogueSpeaker.Ancient),
                            new("choice.TEAR_CHAINS.2", AncientDialogueSpeaker.Character),
                        ]),
                ]),
            ["VAKUU_IC_CH3_TORMENT"] = new(
                "VAKUU_IC_CH3_TORMENT",
                4,
                [],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                    new("open.1", AncientDialogueSpeaker.Character),
                    new("open.2", AncientDialogueSpeaker.Ancient),
                ],
                [
                    new(
                        "SPEAK_PAIN",
                        25,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.SPEAK_PAIN.0", AncientDialogueSpeaker.Character),
                            new("choice.SPEAK_PAIN.1", AncientDialogueSpeaker.Ancient),
                            new("choice.SPEAK_PAIN.2", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "CONFRONT_COWARDICE",
                        30,
                        [],
                        AncientReactionTrigger.RedChoice,
                        [
                            new("choice.CONFRONT_COWARDICE.0", AncientDialogueSpeaker.Character),
                            new("choice.CONFRONT_COWARDICE.1", AncientDialogueSpeaker.Ancient),
                            new("choice.CONFRONT_COWARDICE.2", AncientDialogueSpeaker.Character),
                        ]),
                    new(
                        "OFFER_BREATH",
                        35,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.OFFER_BREATH.0", AncientDialogueSpeaker.Character),
                            new("choice.OFFER_BREATH.1", AncientDialogueSpeaker.Ancient),
                            new("choice.OFFER_BREATH.2", AncientDialogueSpeaker.Ancient),
                        ]),
                ]),
            ["VAKUU_IC_CH4_JUDGMENT"] = new(
                "VAKUU_IC_CH4_JUDGMENT",
                5,
                [FlagVakuuJudgmentDone],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                    new("open.1", AncientDialogueSpeaker.Character),
                    new("open.2", AncientDialogueSpeaker.Ancient),
                ],
                [
                    new(
                        "OBLITERATE",
                        -200,
                        [FlagVakuuObliterated],
                        AncientReactionTrigger.RedChoice,
                        [
                            new("choice.OBLITERATE.0", AncientDialogueSpeaker.Character),
                            new("choice.OBLITERATE.1", AncientDialogueSpeaker.Ancient),
                            new("choice.OBLITERATE.2", AncientDialogueSpeaker.Character),
                        ]),
                    new(
                        "MERCY",
                        35,
                        [FlagVakuuMercy, FlagVakuuRedeemed],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.MERCY.0", AncientDialogueSpeaker.Character),
                            new("choice.MERCY.1", AncientDialogueSpeaker.Ancient),
                            new("choice.MERCY.2", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "MERCY_NEW_PACT",
                        45,
                        [FlagVakuuMercy, FlagVakuuRedeemed],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.MERCY_NEW_PACT.0", AncientDialogueSpeaker.Character),
                            new("choice.MERCY_NEW_PACT.1", AncientDialogueSpeaker.Ancient),
                            new("choice.MERCY_NEW_PACT.2", AncientDialogueSpeaker.Character),
                        ]),
                ]),
            ["VAKUU_IC_SIT_MERCY"] = new(
                "VAKUU_IC_SIT_MERCY",
                5,
                [],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                    new("open.1", AncientDialogueSpeaker.Character),
                ],
                [
                    new(
                        "CHECK_SCARS",
                        26,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.CHECK_SCARS.0", AncientDialogueSpeaker.Character),
                            new("choice.CHECK_SCARS.1", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "TALK_ARCHITECT",
                        22,
                        [],
                        AncientReactionTrigger.EnterRoom,
                        [
                            new("choice.TALK_ARCHITECT.0", AncientDialogueSpeaker.Character),
                            new("choice.TALK_ARCHITECT.1", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "TEASE_DEMON",
                        30,
                        [],
                        AncientReactionTrigger.Affection,
                        [
                            new("choice.TEASE_DEMON.0", AncientDialogueSpeaker.Character),
                            new("choice.TEASE_DEMON.1", AncientDialogueSpeaker.Ancient),
                        ]),
                ]),
            ["VAKUU_IC_SIT_MARRIED"] = new(
                "VAKUU_IC_SIT_MARRIED",
                5,
                [],
                [
                    new("open.0", AncientDialogueSpeaker.Ancient),
                    new("open.1", AncientDialogueSpeaker.Character),
                ],
                [
                    new(
                        "HOLD_CONTRACT",
                        0,
                        [],
                        AncientReactionTrigger.MarriageBond,
                        [
                            new("choice.HOLD_CONTRACT.0", AncientDialogueSpeaker.Character),
                            new("choice.HOLD_CONTRACT.1", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "CALM_FLAME",
                        0,
                        [],
                        AncientReactionTrigger.MarriageBond,
                        [
                            new("choice.CALM_FLAME.0", AncientDialogueSpeaker.Character),
                            new("choice.CALM_FLAME.1", AncientDialogueSpeaker.Ancient),
                        ]),
                    new(
                        "PROMISE_RETURN",
                        0,
                        [],
                        AncientReactionTrigger.MarriageBond,
                        [
                            new("choice.PROMISE_RETURN.0", AncientDialogueSpeaker.Character),
                            new("choice.PROMISE_RETURN.1", AncientDialogueSpeaker.Ancient),
                        ]),
                ]),
        };

    public static bool IsVakuuResistanceMode(string? ancientKey, string? characterKey = null)
    {
        string normalizedAncient = AncientAffectionStore.NormalizeAncientKey(ancientKey);
        if (normalizedAncient != AncientAffectionStore.VakuuKey)
        {
            return false;
        }

        string normalizedChar = AncientAffectionStore.NormalizeCharacterKey(characterKey ?? AncientAffectionStore.ResolveCurrentCharacterKey());
        if (normalizedChar != IroncladCharacterKey)
        {
            return false;
        }

        if (AncientAffectionStore.IsMarried(normalizedAncient, normalizedChar))
        {
            return false;
        }

        return !AncientAffectionStore.HasSeenStoryScene(FlagVakuuMercy, normalizedChar) &&
               !AncientAffectionStore.HasSeenStoryScene(FlagVakuuObliterated, normalizedChar);
    }

    public static bool IsVakuuObliteratedFor(string? characterKey)
    {
        string normalizedChar = AncientAffectionStore.NormalizeCharacterKey(characterKey);
        return normalizedChar == IroncladCharacterKey &&
               AncientAffectionStore.HasSeenStoryScene(FlagVakuuObliterated, normalizedChar);
    }

    public static string GetResistanceWord() =>
        LocString.GetIfExists("ancients", "ANCIENT_STORY.RESISTANCE_WORD")?.GetFormattedText() ?? "Resistance";

    public static string FormatAncientStatTitle(string ancientKey, string? characterKey = null)
    {
        string ancientTitle = new LocString("ancients", $"{ancientKey}.title").GetFormattedText();
        return IsVakuuResistanceMode(ancientKey, characterKey)
            ? $"{ancientTitle} {GetResistanceWord()}"
            : ancientTitle;
    }

    public static bool HasInteractiveConversation(AncientEventModel ancient, string ancientKey)
    {
        if (AncientAffectionMultiplayer.IsRealMultiplayer(ancient))
        {
            return false;
        }

        string normalizedAncient = AncientAffectionStore.NormalizeAncientKey(ancientKey);
        string characterKey = AncientAffectionStore.ResolveCharacterKey(ancient.Owner);
        return characterKey == IroncladCharacterKey &&
               (normalizedAncient == AncientAffectionStore.NeowKey ||
                normalizedAncient == AncientAffectionStore.VakuuKey);
    }

    public static EventOption CreateConversationEntryOption(
        AncientEventModel ancient,
        string ancientKey,
        bool isMarried,
        string defaultTextKey,
        Func<Task> onChosen)
    {
        string normalizedAncient = AncientAffectionStore.NormalizeAncientKey(ancientKey);
        string characterKey = AncientAffectionStore.ResolveCharacterKey(ancient.Owner);
        string entryVariant = SelectInitialOptionVariant(normalizedAncient, characterKey, isMarried);
        string titleKey = $"{normalizedAncient}.STORY.{entryVariant}.option.title";
        string descKey = $"{normalizedAncient}.STORY.{entryVariant}.option.description";

        if (LocString.Exists("ancients", titleKey) && LocString.Exists("ancients", descKey))
        {
            var title = new LocString("ancients", titleKey);
            var description = new LocString("ancients", descKey);
            return new EventOption(
                    ancient,
                    onChosen,
                    title,
                    description,
                    defaultTextKey,
                    [])
                .WithOverridenHistoryName(title);
        }

        if (isMarried)
        {
            var fallbackTitle = new LocString("ancients", "pages.INITIAL.options.ANCIENT_AFFECTION_MARRIAGE_BOND.title");
            var fallbackDesc = new LocString("ancients", "pages.INITIAL.options.ANCIENT_AFFECTION_MARRIAGE_BOND.description");
            return new EventOption(
                    ancient,
                    onChosen,
                    fallbackTitle,
                    fallbackDesc,
                    defaultTextKey,
                    [])
                .WithOverridenHistoryName(fallbackTitle);
        }

        return new EventOption(ancient, onChosen, defaultTextKey, []);
    }

    public static async Task StartConversationAsync(
        AncientEventModel ancient,
        string ancientKey,
        string sfx,
        bool isMarried,
        Func<AncientEventModel, string, int, Rng, RelicModel> rewardFactory,
        Action<AncientEventModel> updateRunHistory,
        Action<AncientEventModel, LocString> setEventFinished,
        Action<AncientEventModel, LocString, IEnumerable<EventOption>> setEventState)
    {
        string normalizedAncient = AncientAffectionStore.NormalizeAncientKey(ancientKey);
        string characterKey = AncientAffectionStore.ResolveCharacterKey(ancient.Owner);
        StoryChapterSpec chapter = SelectChapter(normalizedAncient, characterKey, isMarried);
        Logger.Info($"[Story] Starting chapter '{chapter.ChapterId}' for character={characterKey}, ancient={normalizedAncient}, married={isMarried}.");

        if (ShouldLaunchVakuuPreFight(ancient, normalizedAncient, characterKey, chapter))
        {
            await StartVakuuPreFightAsync(
                ancient,
                normalizedAncient,
                characterKey,
                sfx,
                isMarried,
                chapter,
                rewardFactory,
                updateRunHistory,
                setEventFinished,
                setEventState);
            return;
        }

        List<EventOption> choiceOptions = BuildChapterChoiceOptions(
            ancient,
            normalizedAncient,
            characterKey,
            sfx,
            isMarried,
            chapter,
            rewardFactory,
            updateRunHistory,
            setEventFinished);

        var emptyDesc = new LocString("ancients", "ANCIENT_STORY.EMPTY_DESC");
        setEventState(ancient, emptyDesc, choiceOptions);

        await PlayNativeDialogueSequenceAsync(
            ancient,
            normalizedAncient,
            sfx,
            chapter.ChapterId,
            chapter.OpeningLines);
    }

    private static List<EventOption> BuildChapterChoiceOptions(
        AncientEventModel ancient,
        string normalizedAncient,
        string characterKey,
        string sfx,
        bool isMarried,
        StoryChapterSpec chapter,
        Func<AncientEventModel, string, int, Rng, RelicModel> rewardFactory,
        Action<AncientEventModel> updateRunHistory,
        Action<AncientEventModel, LocString> setEventFinished)
    {
        var choiceOptions = new List<EventOption>(chapter.Choices.Count);
        foreach (StoryChoiceSpec choice in chapter.Choices)
        {
            string titleKey = $"ANCIENT_STORY.{chapter.ChapterId}.choice.{choice.ChoiceId}.title";
            string descKey = $"ANCIENT_STORY.{chapter.ChapterId}.choice.{choice.ChoiceId}.description";
            var title = new LocString("ancients", titleKey);
            var description = new LocString("ancients", descKey);
            string optionTextKey = $"ANCIENT_STORY.{chapter.ChapterId}.{choice.ChoiceId}";

            choiceOptions.Add(new EventOption(
                    ancient,
                    () => OnChoiceSelectedAsync(
                        ancient,
                        normalizedAncient,
                        characterKey,
                        sfx,
                        isMarried,
                        chapter,
                        choice,
                        rewardFactory,
                        updateRunHistory,
                        setEventFinished),
                    title,
                    description,
                    optionTextKey,
                    [])
                .ThatWontSaveToChoiceHistory()
                .WithOverridenHistoryName(title));
        }

        return choiceOptions;
    }

    private static bool ShouldLaunchVakuuPreFight(
        AncientEventModel ancient,
        string normalizedAncient,
        string characterKey,
        StoryChapterSpec chapter)
    {
        return normalizedAncient == AncientAffectionStore.VakuuKey &&
               characterKey == IroncladCharacterKey &&
               chapter.ChapterId == "VAKUU_IC_CH2_STRIKE_DOWN" &&
               !AncientAffectionStore.HasSeenStoryScene(FlagVakuuDefeated, characterKey) &&
               !AncientAffectionMultiplayer.IsRealMultiplayer(ancient) &&
               ancient.Owner?.RunState.Players.Count == 1;
    }

    private static async Task StartVakuuPreFightAsync(
        AncientEventModel ancient,
        string ancientKey,
        string characterKey,
        string sfx,
        bool isMarried,
        StoryChapterSpec aftermathChapter,
        Func<AncientEventModel, string, int, Rng, RelicModel> rewardFactory,
        Action<AncientEventModel> updateRunHistory,
        Action<AncientEventModel, LocString> setEventFinished,
        Action<AncientEventModel, LocString, IEnumerable<EventOption>> setEventState)
    {
        Logger.Info($"[Story] Starting Vakuu pre-combat showdown '{VakuuPreFightChapterId}' for character={characterKey}.");
        TrySetVakuuAngryBackground(ancient.Node as NAncientEventLayout);

        var fightTitle = new LocString("ancients", $"ANCIENT_STORY.{VakuuPreFightChapterId}.choice.FIGHT_VAKUU.title");
        var fightDesc = new LocString("ancients", $"ANCIENT_STORY.{VakuuPreFightChapterId}.choice.FIGHT_VAKUU.description");
        var deferTitle = new LocString("ancients", $"ANCIENT_STORY.{VakuuPreFightChapterId}.choice.DEFER_FIGHT.title");
        var deferDesc = new LocString("ancients", $"ANCIENT_STORY.{VakuuPreFightChapterId}.choice.DEFER_FIGHT.description");

        var options = new List<EventOption>(2)
        {
            new EventOption(
                    ancient,
                    () => OnVakuuFightChosenAsync(
                        ancient,
                        ancientKey,
                        characterKey,
                        sfx,
                        isMarried,
                        aftermathChapter,
                        rewardFactory,
                        updateRunHistory,
                        setEventFinished,
                        setEventState),
                    fightTitle,
                    fightDesc,
                    $"ANCIENT_STORY.{VakuuPreFightChapterId}.FIGHT_VAKUU",
                    [])
                .ThatWontSaveToChoiceHistory()
                .WithOverridenHistoryName(fightTitle),
            new EventOption(
                    ancient,
                    () => OnVakuuDeferChosenAsync(
                        ancient,
                        ancientKey,
                        characterKey,
                        sfx,
                        rewardFactory,
                        updateRunHistory,
                        setEventFinished),
                    deferTitle,
                    deferDesc,
                    $"ANCIENT_STORY.{VakuuPreFightChapterId}.DEFER_FIGHT",
                    [])
                .ThatWontSaveToChoiceHistory()
                .WithOverridenHistoryName(deferTitle),
        };

        var emptyDesc = new LocString("ancients", "ANCIENT_STORY.EMPTY_DESC");
        setEventState(ancient, emptyDesc, options);

        await PlayNativeDialogueSequenceAsync(
            ancient,
            ancientKey,
            sfx,
            VakuuPreFightChapterId,
            VakuuPreFightOpeningLines);
    }

    private static async Task OnVakuuFightChosenAsync(
        AncientEventModel ancient,
        string ancientKey,
        string characterKey,
        string sfx,
        bool isMarried,
        StoryChapterSpec aftermathChapter,
        Func<AncientEventModel, string, int, Rng, RelicModel> rewardFactory,
        Action<AncientEventModel> updateRunHistory,
        Action<AncientEventModel, LocString> setEventFinished,
        Action<AncientEventModel, LocString, IEnumerable<EventOption>> setEventState)
    {
        if (ancient.Owner?.RunState is not { Players.Count: 1 } runState ||
            AncientAffectionMultiplayer.IsRealMultiplayer(ancient))
        {
            Logger.Warn("[Story] Vakuu boss duel requested outside singleplayer; falling back to non-combat CH2.");
            List<EventOption> fallbackChoices = BuildChapterChoiceOptions(
                ancient, ancientKey, characterKey, sfx, isMarried, aftermathChapter, rewardFactory, updateRunHistory, setEventFinished);
            setEventState(ancient, new LocString("ancients", "ANCIENT_STORY.EMPTY_DESC"), fallbackChoices);
            await PlayNativeDialogueSequenceAsync(ancient, ancientKey, sfx, aftermathChapter.ChapterId, aftermathChapter.OpeningLines);
            return;
        }

        var emptyDesc = new LocString("ancients", "ANCIENT_STORY.EMPTY_DESC");
        setEventState(ancient, emptyDesc, Array.Empty<EventOption>());
        TrySetVakuuAngryBackground(ancient.Node as NAncientEventLayout);

        Task<bool> reachedFinalLine = Task.FromResult(true);
        if (ancient.Node is NAncientEventLayout clashLayout &&
            GodotObject.IsInstanceValid(clashLayout) &&
            ((Node)clashLayout).IsInsideTree())
        {
            reachedFinalLine = RegisterDialogueLastLineWaiter(clashLayout);
        }

        await PlayNativeDialogueSequenceAsync(
            ancient,
            ancientKey,
            sfx,
            VakuuPreFightChapterId,
            VakuuPreFightClashLines);

        bool completedClashDialogue = await reachedFinalLine;
        if (!completedClashDialogue ||
            ancient.Node is not NAncientEventLayout activeLayout ||
            !GodotObject.IsInstanceValid(activeLayout) ||
            !((Node)activeLayout).IsInsideTree())
        {
            Logger.Info("[Story] Vakuu pre-combat clash cancelled because layout exited tree.");
            return;
        }

        await Cmd.Wait(1.35f);
        if (!GodotObject.IsInstanceValid(activeLayout) || !((Node)activeLayout).IsInsideTree())
        {
            return;
        }

        PendingVakuuDuelResumes.Remove(ancient);
        PendingVakuuDuelResumes.Add(ancient, new VakuuDuelResumeContext
        {
            AncientKey = ancientKey,
            CharacterKey = characterKey,
            Sfx = sfx,
            IsMarried = isMarried,
            AftermathChapter = aftermathChapter,
            RewardFactory = rewardFactory,
            UpdateRunHistory = updateRunHistory,
            SetEventFinished = setEventFinished,
            SetEventState = setEventState,
            AwaitLayoutDialogue = false,
        });

        try
        {
            if (EventEnteringCombatField?.GetValue(ancient) is Action enteringHandler)
            {
                enteringHandler.Invoke();
            }

            EventNodeProperty?.SetValue(ancient, null);

            EncounterModel mutableEncounter = ModelDb.Encounter<VakuuBossFight>().ToMutable();
            var combatRoom = new CombatRoom(mutableEncounter, runState)
            {
                ShouldCreateCombat = true,
                ShouldResumeParentEventAfterCombat = true,
                ParentEventId = ancient.Id,
            };

            Logger.Info($"[Story] Launching VAKUU_BOSS_FIGHT from Vakuu event (parent={ancient.Id.Entry}, shouldResume=true).");
            _ = TaskHelper.RunSafely(RunManager.Instance.EnterRoomWithoutExitingCurrentRoom(combatRoom, fadeToBlack: true));
        }
        catch (Exception ex)
        {
            PendingVakuuDuelResumes.Remove(ancient);
            Logger.Error($"[Story] Failed to launch VAKUU_BOSS_FIGHT from Vakuu event: {ex}");
            throw;
        }
    }

    private static async Task OnVakuuDeferChosenAsync(
        AncientEventModel ancient,
        string ancientKey,
        string characterKey,
        string sfx,
        Func<AncientEventModel, string, int, Rng, RelicModel> rewardFactory,
        Action<AncientEventModel> updateRunHistory,
        Action<AncientEventModel, LocString> setEventFinished)
    {
        int affectionBefore = AncientAffectionStore.Get(ancientKey, characterKey);
        Rng rng = AncientAffectionSeededRng.For(
            ancient,
            "story_vakuu_defer",
            $"chapter={VakuuPreFightChapterId};choice=DEFER_FIGHT;char={characterKey};affection={affectionBefore}");
        RelicModel reward = rewardFactory(ancient, ancientKey, affectionBefore, rng);
        if (ancient.Owner != null)
        {
            reward.Owner = ancient.Owner;
            await RelicCmd.Obtain(reward, ancient.Owner);
        }

        // Intentionally do NOT advance Vakuu's story stage or mark CH2_STRIKE_DOWN seen,
        // so the player can challenge Vakuu on a future visit.
        var doneDesc = new LocString("ancients", "ANCIENT_STORY.VAKUU_DEFER_DONE_DESC");
        doneDesc.Add("Relic", reward.Title);
        updateRunHistory(ancient);
        setEventFinished(ancient, doneDesc);

        await PlayNativeDialogueSequenceAsync(
            ancient,
            ancientKey,
            sfx,
            VakuuPreFightChapterId,
            VakuuPreFightDeferLines);
    }

    internal static void OnVakuuCombatResumed(EventModel eventModel, AbstractRoom exitedRoom)
    {
        if (exitedRoom is not CombatRoom ||
            eventModel is not AncientEventModel ancient ||
            !PendingVakuuDuelResumes.TryGetValue(eventModel, out VakuuDuelResumeContext? ctx))
        {
            return;
        }

        Logger.Info($"[Story] Resuming Vakuu event after VAKUU_BOSS_FIGHT victory -> '{ctx.AftermathChapter.ChapterId}'.");
        List<EventOption> aftermathOptions = BuildChapterChoiceOptions(
            ancient,
            ctx.AncientKey,
            ctx.CharacterKey,
            ctx.Sfx,
            ctx.IsMarried,
            ctx.AftermathChapter,
            ctx.RewardFactory,
            ctx.UpdateRunHistory,
            ctx.SetEventFinished);

        ctx.AwaitLayoutDialogue = true;
        var emptyDesc = new LocString("ancients", "ANCIENT_STORY.EMPTY_DESC");
        ctx.SetEventState(ancient, emptyDesc, aftermathOptions);
    }

    internal static bool TryConsumeVakuuResumeDialogue(
        NAncientEventLayout layout,
        out IReadOnlyList<AncientDialogueLine> lines)
    {
        lines = Array.Empty<AncientDialogueLine>();
        if (AncientEventField?.GetValue(layout) is not AncientEventModel ancient ||
            !PendingVakuuDuelResumes.TryGetValue(ancient, out VakuuDuelResumeContext? ctx) ||
            !ctx.AwaitLayoutDialogue)
        {
            return false;
        }

        ctx.AwaitLayoutDialogue = false;
        PendingVakuuDuelResumes.Remove(ancient);
        TrySetVakuuAngryBackground(layout);

        lines = BuildNativeDialogueLines(
            ctx.Sfx,
            ctx.AftermathChapter.ChapterId,
            ctx.AftermathChapter.OpeningLines);
        Logger.Info($"[Story] Injected {lines.Count} post-victory Vakuu collapse dialogue lines.");
        return lines.Count > 0;
    }

    internal static void NotifyDialogueLineAdvanced(NAncientEventLayout layout, int lineIndex)
    {
        if (!PendingDialogueCompletionWaiters.TryGetValue(layout, out TaskCompletionSource<bool>? tcs))
        {
            return;
        }

        int count = DialogueListField?.GetValue(layout) is IReadOnlyList<AncientDialogueLine> list
            ? list.Count
            : 0;
        if (count > 0 && lineIndex >= count - 1)
        {
            PendingDialogueCompletionWaiters.Remove(layout);
            tcs.TrySetResult(true);
        }
    }

    private static Task<bool> RegisterDialogueLastLineWaiter(NAncientEventLayout layout)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        PendingDialogueCompletionWaiters.Remove(layout);
        PendingDialogueCompletionWaiters.Add(layout, tcs);
        ((Node)layout).TreeExiting += () =>
        {
            PendingDialogueCompletionWaiters.Remove(layout);
            tcs.TrySetResult(false);
        };
        return tcs.Task;
    }

    private static void TrySetVakuuAngryBackground(NAncientEventLayout? layout)
    {
        if (layout == null || !GodotObject.IsInstanceValid(layout))
        {
            return;
        }

        try
        {
            if (!ResourceLoader.Exists(VakuuAngryBgPath))
            {
                return;
            }

            Texture2D? angryTex = ResourceLoader.Load<Texture2D>(VakuuAngryBgPath);
            if (angryTex == null)
            {
                return;
            }

            if (AncientBgContainerField?.GetValue(layout) is not Node bgContainer ||
                !GodotObject.IsInstanceValid(bgContainer))
            {
                return;
            }

            foreach (Node child in bgContainer.GetChildren())
            {
                TextureRect? rect = child as TextureRect ?? child.GetNodeOrNull<TextureRect>("TextureRect");
                if (rect != null && GodotObject.IsInstanceValid(rect))
                {
                    rect.Texture = angryTex;
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"[Story] Could not switch Vakuu background to angry portrait: {ex.Message}");
        }
    }

    private static async Task OnChoiceSelectedAsync(
        AncientEventModel ancient,
        string ancientKey,
        string characterKey,
        string sfx,
        bool isMarried,
        StoryChapterSpec chapter,
        StoryChoiceSpec choice,
        Func<AncientEventModel, string, int, Rng, RelicModel> rewardFactory,
        Action<AncientEventModel> updateRunHistory,
        Action<AncientEventModel, LocString> setEventFinished)
    {
        bool wasResistanceMode = IsVakuuResistanceMode(ancientKey, characterKey);
        int affectionBefore = AncientAffectionStore.Get(ancientKey, characterKey);
        Rng rng = AncientAffectionSeededRng.For(
            ancient,
            "story_bond",
            $"chapter={chapter.ChapterId};choice={choice.ChoiceId};char={characterKey};affection={affectionBefore}");
        RelicModel reward = rewardFactory(ancient, ancientKey, affectionBefore, rng);
        if (ancient.Owner != null)
        {
            reward.Owner = ancient.Owner;
            await RelicCmd.Obtain(reward, ancient.Owner);
        }

        bool obliteratedVakuu = choice.MarkFlags.Contains(FlagVakuuObliterated, StringComparer.Ordinal);
        bool grantedMercyToVakuu = choice.MarkFlags.Contains(FlagVakuuMercy, StringComparer.Ordinal);

        AncientAffectionStore.AffectionChange change;
        if (isMarried && !grantedMercyToVakuu && !obliteratedVakuu)
        {
            int marriedVal = AncientAffectionStore.Get(ancientKey, characterKey);
            change = new AncientAffectionStore.AffectionChange(marriedVal, marriedVal, 0);
        }
        else
        {
            change = AncientAffectionStore.Increment(ancientKey, choice.AffectionDelta, characterKey);
        }

        int currentStage = AncientAffectionStore.GetStoryStage(ancientKey, characterKey);
        if (chapter.NextStage > currentStage)
        {
            AncientAffectionStore.SetStoryStage(ancientKey, chapter.NextStage, characterKey);
        }

        foreach (string completeFlag in chapter.CompleteFlags)
        {
            AncientAffectionStore.MarkStorySceneSeen(completeFlag, characterKey);
        }

        foreach (string choiceFlag in choice.MarkFlags)
        {
            AncientAffectionStore.MarkStorySceneSeen(choiceFlag, characterKey);
        }

        AncientAffectionStore.MarkStorySceneSeen(chapter.ChapterId, characterKey);

        bool showAsResistance = wasResistanceMode && !grantedMercyToVakuu && !obliteratedVakuu;
        LocString doneDesc = CreateDoneDescription(
            ancientKey,
            isMarried,
            showAsResistance,
            grantedMercyToVakuu,
            obliteratedVakuu,
            reward,
            change);
        updateRunHistory(ancient);
        setEventFinished(ancient, doneDesc);

        await PlayNativeDialogueSequenceAsync(
            ancient,
            ancientKey,
            sfx,
            chapter.ChapterId,
            choice.ResolutionLines);

        AncientWaifusCompat.PlaySituationReaction(ancient, ancientKey, choice.ReactionTrigger);
        AncientAffectionToast.Show(
            new LocString("ancients", $"{ancientKey}.title").GetFormattedText(),
            change.Value,
            change.Delta,
            AncientAffectionStore.IsMarried(ancientKey, characterKey) && !showAsResistance && !obliteratedVakuu,
            isResistance: showAsResistance);
    }

    private static LocString CreateDoneDescription(
        string ancientKey,
        bool isMarried,
        bool isResistance,
        bool grantedMercyToVakuu,
        bool obliteratedVakuu,
        RelicModel reward,
        AncientAffectionStore.AffectionChange change)
    {
        if (obliteratedVakuu)
        {
            var obliterateDesc = new LocString("ancients", "ANCIENT_STORY.VAKUU_OBLITERATED_DONE_DESC");
            obliterateDesc.Add("Relic", reward.Title);
            return obliterateDesc;
        }

        if (grantedMercyToVakuu)
        {
            var mercyDesc = new LocString("ancients", "ANCIENT_STORY.VAKUU_MERCY_DONE_DESC");
            mercyDesc.Add("AncientTitle", new LocString("ancients", $"{ancientKey}.title"));
            mercyDesc.Add("Relic", reward.Title);
            mercyDesc.Add(new IntVar("Affinity", change.Value));
            mercyDesc.Add(new IntVar("AffinityGain", Math.Abs(change.Delta)));
            return mercyDesc;
        }

        if (isMarried && !isResistance)
        {
            var marriedDesc = new LocString("ancients", "ANCIENT_STORY.MARRIED_DONE_DESC");
            marriedDesc.Add("Relic", reward.Title);
            marriedDesc.Add("Affinity", "∞");
            return marriedDesc;
        }

        string key = isResistance
            ? (change.Delta >= 0 ? "ANCIENT_STORY.RESISTANCE_DONE_DESC" : "ANCIENT_STORY.RESISTANCE_DONE_DESC_NEGATIVE")
            : (change.Delta >= 0 ? "ANCIENT_STORY.DONE_DESC" : "ANCIENT_STORY.DONE_DESC_NEGATIVE");
        var desc = new LocString("ancients", key);
        desc.Add("AncientTitle", new LocString("ancients", $"{ancientKey}.title"));
        desc.Add("Relic", reward.Title);
        desc.Add(new IntVar("Affinity", change.Value));
        desc.Add(new IntVar("AffinityGain", Math.Abs(change.Delta)));
        return desc;
    }

    private static string SelectInitialOptionVariant(string ancientKey, string characterKey, bool isMarried)
    {
        if (ancientKey == AncientAffectionStore.VakuuKey)
        {
            if (AncientAffectionStore.HasSeenStoryScene(FlagVakuuMercy, characterKey))
            {
                return isMarried ? "IC_MARRIED" : "IC_MERCY";
            }

            if (AncientAffectionStore.GetStoryStage(AncientAffectionStore.VakuuKey, characterKey) >= 4)
            {
                return "IC_JUDGMENT";
            }

            if (AncientAffectionStore.HasSeenStoryScene(FlagVakuuDefeated, characterKey))
            {
                return "IC_TORMENT";
            }

            if (AncientAffectionStore.GetStoryStage(AncientAffectionStore.VakuuKey, characterKey) == 2)
            {
                return "IC_DUEL";
            }

            return "IC";
        }

        if (AncientAffectionStore.HasSeenStoryScene(FlagTruthNeowBlight, characterKey) &&
            !AncientAffectionStore.HasSeenStoryScene(FlagNeowConfessed, characterKey))
        {
            return "IC_TRUTH";
        }

        if (isMarried && AncientAffectionStore.HasSeenStoryScene(FlagNeowConfessed, characterKey))
        {
            return "IC_MARRIED";
        }

        if (AncientAffectionStore.HasSeenStoryScene(FlagNeowConfessed, characterKey))
        {
            return "IC_AWAKENED";
        }

        return "IC";
    }

    private static StoryChapterSpec SelectChapter(string ancientKey, string characterKey, bool isMarried)
    {
        if (ancientKey == AncientAffectionStore.VakuuKey)
        {
            return SelectVakuuChapter(characterKey, isMarried);
        }

        return SelectNeowChapter(characterKey, isMarried);
    }

    private static StoryChapterSpec SelectNeowChapter(string characterKey, bool isMarried)
    {
        if (AncientAffectionStore.HasSeenStoryScene(FlagTruthNeowBlight, characterKey) &&
            !AncientAffectionStore.HasSeenStoryScene(FlagNeowConfessed, characterKey))
        {
            return NeowIroncladChapters["NEOW_IC_CH3_TRUTH"];
        }

        if (AncientAffectionStore.HasSeenStoryScene(FlagNeowConfessed, characterKey) &&
            !AncientAffectionStore.HasSeenStoryScene(FlagIroncladReclaimedWill, characterKey))
        {
            return NeowIroncladChapters["NEOW_IC_CH4_AWAKENING"];
        }

        if (AncientAffectionStore.HasSeenStoryScene(FlagIroncladReclaimedWill, characterKey) &&
            AncientAffectionStore.HasSeenStoryScene(FlagArchitectPleaAttempted, characterKey) &&
            !AncientAffectionStore.HasSeenStoryScene(FlagNeowIcCh5Done, characterKey))
        {
            return NeowIroncladChapters["NEOW_IC_CH5_RETURN"];
        }

        if (AncientAffectionStore.HasSeenStoryScene(FlagNeowIcCh5Done, characterKey) &&
            !AncientAffectionStore.HasSeenStoryScene(FlagNeowIcCh6Done, characterKey))
        {
            if (AncientAffectionStore.HasSeenStoryScene(FlagVakuuMercy, characterKey))
            {
                return NeowIroncladChapters["NEOW_IC_CH6_VAKUU_ECHO"];
            }

            if (AncientAffectionStore.HasSeenStoryScene(FlagVakuuObliterated, characterKey))
            {
                return NeowIroncladChapters["NEOW_IC_CH6_VAKUU_OBLITERATED"];
            }
        }

        int stage = AncientAffectionStore.GetStoryStage(AncientAffectionStore.NeowKey, characterKey);
        if (stage == 0)
        {
            return NeowIroncladChapters["NEOW_IC_CH0_PUPPET"];
        }

        if (stage == 1)
        {
            return NeowIroncladChapters["NEOW_IC_CH1_CHAINS"];
        }

        if (stage == 2)
        {
            return NeowIroncladChapters["NEOW_IC_CH2_CRACK"];
        }

        if (isMarried)
        {
            return NeowIroncladChapters["NEOW_IC_SIT_MARRIED"];
        }

        if (AncientAffectionStore.HasSeenStoryScene(FlagNeowConfessed, characterKey))
        {
            return NeowIroncladChapters["NEOW_IC_SIT_AFTER_TRUTH"];
        }

        return NeowIroncladChapters["NEOW_IC_SIT_FERAL"];
    }

    private static StoryChapterSpec SelectVakuuChapter(string characterKey, bool isMarried)
    {
        if (AncientAffectionStore.HasSeenStoryScene(FlagVakuuMercy, characterKey))
        {
            return isMarried
                ? VakuuIroncladChapters["VAKUU_IC_SIT_MARRIED"]
                : VakuuIroncladChapters["VAKUU_IC_SIT_MERCY"];
        }

        int stage = AncientAffectionStore.GetStoryStage(AncientAffectionStore.VakuuKey, characterKey);
        return stage switch
        {
            0 => VakuuIroncladChapters["VAKUU_IC_CH0_SLAVE"],
            1 => VakuuIroncladChapters["VAKUU_IC_CH1_RESIST"],
            2 => VakuuIroncladChapters["VAKUU_IC_CH2_STRIKE_DOWN"],
            3 => VakuuIroncladChapters["VAKUU_IC_CH3_TORMENT"],
            _ => VakuuIroncladChapters["VAKUU_IC_CH4_JUDGMENT"],
        };
    }

    private static async Task PlayNativeDialogueSequenceAsync(
        AncientEventModel ancient,
        string ancientKey,
        string sfx,
        string chapterId,
        IReadOnlyList<StoryLineSpec> lineSpecs)
    {
        if (lineSpecs.Count == 0)
        {
            return;
        }

        await Task.Yield();
        if (ancient.Node is not NAncientEventLayout layout ||
            !GodotObject.IsInstanceValid(layout) ||
            !((Node)layout).IsInsideTree())
        {
            Logger.Warn($"[Story] Layout unavailable for chapter '{chapterId}', ancient='{ancientKey}'.");
            return;
        }

        ClearAncientDialogueMethod?.Invoke(layout, null);

        List<AncientDialogueLine> lines = BuildNativeDialogueLines(sfx, chapterId, lineSpecs);

        if (lines.Count > 1)
        {
            RestoreMultiLineLayoutState(layout);
        }

        layout.SetDialogue(lines);
        layout.OnSetupComplete();
    }

    private static List<AncientDialogueLine> BuildNativeDialogueLines(
        string sfx,
        string chapterId,
        IReadOnlyList<StoryLineSpec> lineSpecs)
    {
        var expandedEntries = new List<(string LineKey, AncientDialogueSpeaker Speaker, string Sfx)>(lineSpecs.Count * 2);
        foreach (StoryLineSpec spec in lineSpecs)
        {
            string baseKey = $"ANCIENT_STORY.{chapterId}.{spec.KeySuffix}";
            List<string> subKeys = AncientDialogueTier.CollectSequentialKeys(baseKey);
            for (int sub = 0; sub < subKeys.Count; sub++)
            {
                string lineSfx = sub == 0 && spec.Speaker == AncientDialogueSpeaker.Ancient ? sfx : "";
                expandedEntries.Add((subKeys[sub], spec.Speaker, lineSfx));
            }
        }

        var lines = new List<AncientDialogueLine>(expandedEntries.Count);
        for (int i = 0; i < expandedEntries.Count; i++)
        {
            (string lineKey, AncientDialogueSpeaker speaker, string lineSfx) = expandedEntries[i];
            bool isLast = i == expandedEntries.Count - 1;
            string nextKey = !isLast &&
                             speaker == AncientDialogueSpeaker.Ancient &&
                             expandedEntries[i + 1].Speaker == AncientDialogueSpeaker.Character
                ? "ANCIENT_STORY.NEXT_RESPOND"
                : "ANCIENT_STORY.NEXT_CONTINUE";

            lines.Add(new AncientDialogueLine(lineSfx)
            {
                LineText = new LocString("ancients", lineKey),
                NextButtonText = isLast ? null : new LocString("ancients", nextKey),
                Speaker = speaker,
            });
        }

        return lines;
    }

    internal static void RestoreMultiLineLayoutState(NAncientEventLayout layout)
    {
        if (FakeNextButtonLabelField?.GetValue(layout) is CanvasItem fakeNextLabel &&
            GodotObject.IsInstanceValid(fakeNextLabel))
        {
            fakeNextLabel.Visible = true;
        }

        if (ContentContainerField?.GetValue(layout) is Control contentContainer &&
            FakeNextButtonContainerField?.GetValue(layout) is Control fakeNextContainer &&
            GodotObject.IsInstanceValid(contentContainer) &&
            GodotObject.IsInstanceValid(fakeNextContainer))
        {
            float targetHeight = fakeNextContainer.GlobalPosition.Y - contentContainer.GlobalPosition.Y;
            if (targetHeight > 40f)
            {
                contentContainer.Size = new Vector2(contentContainer.Size.X, targetHeight);
            }
        }
    }
}
