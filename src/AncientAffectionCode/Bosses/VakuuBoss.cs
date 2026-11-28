using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils.Attributes;
using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace AncientAffection;

/// <summary>
/// Vakuu as a boss. He opens with Demon Form, then cycles through three moves:
///   DEMON_FORM      once, first: he laughs and takes the vanilla Demon Form power (Strength every turn)
///   REND            claw swipe, one heavy hit
///   PACT_OF_SOULS   he points, the pact seal lights up and four wraiths tear through the player
///   SPEC_DOWN       he points again, without the seal: a curse is stamped on the player, who becomes Weak
/// The visuals are a Spine rig loaded at runtime (see VakuuSpine); its clips are idle_loop, attack, cast, debuff,
/// buff, hurt and die.
/// </summary>
[CustomID("VAKUU_BOSS")]
public sealed class VakuuBoss : CustomMonsterModel
{
    /// <summary>The rig is about 1500 units tall, wings out about 2700 wide; this makes him roughly 420 by 730 px.</summary>
    internal const float VisualScale = 0.27f;

    private const int SoulsHitCount = 4;
    private const string AttackTrigger = "Attack";
    private const string CastTrigger = "Cast";
    private const string BuffTrigger = "Buff";
    private const string DebuffTrigger = "Debuff";

    // Seconds into each clip, as exported for the game (art/vakuu_boss/tools/export_game.py speeds the clips up).
    // These waits are not shortened by fast mode: the hit has to land where the animation shows it.
    private const float RendHitTime = 0.37f;      // the claw lands
    private const float CastPointTime = 0.96f;    // he points and the pact ignites
    private const float BuffFlareTime = 1.2f;     // the aura catches, shortly before the laugh peaks at 1.5
    private const float FirstStrikeAfterPoint = 0.12f;
    private const float LaughStart = 0.45f;       // the laugh breaks out of the low chuckle

    // His voice is the mod's own audio (art/vakuu_boss/audio/README.md lists the sources). A res:// path given
    // to the game's sound commands is played by BaseLib instead of FMOD. The impact sounds are borrowed vanilla
    // events; vanilla starts an attack sound about a quarter second before its hit lands, so these do too.
    private const float SfxLead = 0.25f;
    private const string RendSfx = "event:/sfx/enemy/enemy_attacks/test_subject/test_subject_slash";
    private const string PactSfx = "event:/sfx/enemy/enemy_attacks/spectral_knight/spectral_knight_hex";
    private static readonly string[] RendVoices = ["vakuu_rend_1", "vakuu_rend_2"];
    private static readonly string[] PactVoices = ["vakuu_pact_1", "vakuu_pact_2", "vakuu_pact_3"];
    private static readonly string[] HurtVoices = ["vakuu_hurt_1", "vakuu_hurt_2"];
    private static readonly Random Cosmetic = new();

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 265, 250);
    public override int MaxInitialHp => MinInitialHp;

    private int RendDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 20, 18);
    private int SoulsDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 6, 5);
    private int DemonFormStrength => 2;
    private int SpecDownWeak => 2;

    public override string DeathSfx => Voice("vakuu_death");
    public override string? HurtSfx => Voice(HurtVoices);
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Fur;

    // Reachable only through the console for now, so keep him out of the compendium.
    public override bool ShouldShowInCompendium => false;

    // There is no creature_visuals scene to preload: the visuals are built in code.
    // Demon Form brings its own vanilla effect scene, which nothing else in this fight would preload.
    public override IEnumerable<string> AssetPaths => base.AssetPaths.Where(path => path != VisualsPath).Append(DemonFormVfxScene);

    private static readonly string DemonFormVfxScene = SceneHelper.GetScenePath("vfx/forms/demon/vfx_demon_form_idle_vfx");

    /// <summary>Path of one of his voice clips; with several names, one picked at random (cosmetic only).</summary>
    private static string Voice(params string[] names)
    {
        return $"res://AncientAffection/audio/{names[Cosmetic.Next(names.Length)]}.ogg";
    }

    public override NCreatureVisuals? CreateCustomVisuals()
    {
        Node2D? sprite = VakuuSpine.CreateSprite("vakuu_boss", defaultMix: 0.12f);
        if (sprite == null)
        {
            // Returning null lets the game fall back to its error visuals instead of crashing the fight.
            return null;
        }

        NCreatureVisuals visuals = new() { Name = "VakuuBoss" };
        sprite.Scale = Vector2.One * VisualScale;
        // Where form powers (Demon Form) hang their effect: without this node the power throws when applied.
        // The vanilla effect is centred 125 px above its holder and sized for the Ironclad, so it is enlarged
        // and placed to sit on his chest, behind the body as on a player.
        AddUnique(visuals, new Control
        {
            Position = new Vector2(0f, -103f),
            Scale = Vector2.One * 1.4f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        }, "FormVfx");
        AddUnique(visuals, sprite, "Visuals");
        AddUnique(visuals, new Control
        {
            Position = new Vector2(-200f, -450f),
            Size = new Vector2(400f, 450f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        }, "Bounds");
        AddUnique(visuals, new Marker2D { Position = new Vector2(0f, -240f) }, "CenterPos");
        AddUnique(visuals, new Marker2D { Position = new Vector2(0f, -530f) }, "IntentPos");
        AddUnique(visuals, new Marker2D { Position = new Vector2(-120f, -410f) }, "TalkPos");
        return visuals;
    }

    /// <summary>NCreatureVisuals finds its parts by unique name (%Visuals, %Bounds, ...), which needs an owner.</summary>
    private static void AddUnique(Node owner, Node child, string name)
    {
        child.Name = name;
        owner.AddChild(child);
        child.Owner = owner;
        child.UniqueNameInOwner = true;
    }

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
    {
        AnimState idle = new("idle_loop", isLooping: true);
        AnimState attack = new("attack") { NextState = idle };
        AnimState cast = new("cast") { NextState = idle };
        AnimState debuff = new("debuff") { NextState = idle };
        AnimState buff = new("buff") { NextState = idle };
        AnimState hurt = new("hurt") { NextState = idle };
        AnimState die = new("die");

        CreatureAnimator animator = new(idle, controller);
        animator.AddAnyState("Idle", idle);
        animator.AddAnyState(AttackTrigger, attack);
        animator.AddAnyState(CastTrigger, cast);
        animator.AddAnyState(DebuffTrigger, debuff);
        animator.AddAnyState(BuffTrigger, buff);
        animator.AddAnyState("Hit", hurt);
        animator.AddAnyState("Dead", die);
        return animator;
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        MoveState demonForm = new("DEMON_FORM", DemonFormMove, new BuffIntent());
        MoveState rend = new("REND", RendMove, new SingleAttackIntent(RendDamage));
        MoveState souls = new("PACT_OF_SOULS", PactOfSoulsMove, new MultiAttackIntent(SoulsDamage, SoulsHitCount));
        MoveState specDown = new("SPEC_DOWN", SpecDownMove, new DebuffIntent());
        demonForm.FollowUpState = rend;
        rend.FollowUpState = souls;
        souls.FollowUpState = specDown;
        specDown.FollowUpState = rend;
        return new MonsterMoveStateMachine(new List<MonsterState> { demonForm, rend, souls, specDown }, demonForm);
    }

    private async Task DemonFormMove(IReadOnlyList<Creature> targets)
    {
        await CreatureCmd.TriggerAnim(Creature, BuffTrigger, 0f);
        await Cmd.Wait(LaughStart);
        SfxCmd.Play(Voice("vakuu_laugh"));
        await Cmd.Wait(BuffFlareTime - LaughStart);
        await PowerCmd.Apply<DemonFormPower>(new ThrowingPlayerChoiceContext(), Creature, DemonFormStrength, Creature, null);
        await Cmd.CustomScaledWait(0.2f, 0.4f);
    }

    private async Task RendMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(RendDamage)
            .FromMonster(this)
            .WithAttackerAnim(AttackTrigger, 0f)
            .AfterAttackerAnim(async () =>
            {
                SfxCmd.Play(Voice(RendVoices));
                await Cmd.Wait(RendHitTime - SfxLead);
                SfxCmd.Play(RendSfx);
                await Cmd.Wait(SfxLead);
            })
            .WithHitVfxNode(VakuuAttackVfx.CreateClaw)
            .Execute(null);
    }

    private async Task PactOfSoulsMove(IReadOnlyList<Creature> targets)
    {
        // He sinks, rises and points, and the pact ignites as he points. The wraiths set off early enough for
        // the first one to strike just after that; the rest follow in quick succession, overlapping.
        await CreatureCmd.TriggerAnim(Creature, CastTrigger, 0f);
        SfxCmd.Play(Voice(PactVoices));
        await Cmd.Wait(CastPointTime + FirstStrikeAfterPoint - VakuuAttackVfx.WraithHitTime);
        SfxCmd.Play(PactSfx);
        VakuuAttackVfx.WraithVolley volley = new(SoulsHitCount);
        await DamageCmd.Attack(SoulsDamage)
            .WithHitCount(SoulsHitCount)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .WithHitVfxNode(volley.Launch)
            .BeforeDamage(volley.WaitForImpact)
            .Execute(null);
        await Cmd.CustomScaledWait(0.15f, 0.3f);
    }

    private async Task SpecDownMove(IReadOnlyList<Creature> targets)
    {
        // The same pointing move without the seal. As he points, a small seal is stamped on each player and
        // drains away in ink; Weak lands with the stamp.
        await CreatureCmd.TriggerAnim(Creature, DebuffTrigger, 0f);
        SfxCmd.Play(Voice("vakuu_weak"));
        await Cmd.Wait(CastPointTime);
        foreach (Creature target in targets)
        {
            target.GetVfxContainer()?.AddChildSafely(VakuuAttackVfx.CreateCurse(target));
        }

        await Cmd.Wait(VakuuAttackVfx.CurseHitTime);
        await PowerCmd.Apply<WeakPower>(new ThrowingPlayerChoiceContext(), targets, SpecDownWeak, Creature, null);
        await Cmd.CustomScaledWait(0.2f, 0.4f);
    }
}
