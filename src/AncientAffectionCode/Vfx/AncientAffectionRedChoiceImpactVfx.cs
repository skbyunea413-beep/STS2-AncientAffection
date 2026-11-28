using Godot;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Audio.Debug;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Random;

namespace AncientAffection;

internal static class AncientAffectionRedChoiceImpactVfx
{
    private const string RedRevealSfx = "event:/sfx/enemy/enemy_attacks/the_lost/the_lost_cast";
    private const ulong RedRevealSfxCooldownMs = 900;
    private static ulong _lastRedRevealSfxMs;

    public static void PlayRevealSfx()
    {
        ulong now = Time.GetTicksMsec();
        if (now - _lastRedRevealSfxMs < RedRevealSfxCooldownMs)
        {
            return;
        }

        _lastRedRevealSfxMs = now;
        SfxCmd.Play(RedRevealSfx, 0.35f);
    }

    public static void PlayAscensionRevealSfx()
    {
        NDebugAudioManager.Instance?.Play("relic_get.mp3", 0.9f, PitchVariance.Medium);
        SfxCmd.Play("event:/sfx/heal", 0.5f);
    }

    public static async Task PlayChosenImpact(Player player)
    {
        if (!LocalContext.IsMe(player))
        {
            return;
        }

        Control? container = NEventRoom.Instance?.VfxContainer;
        if (container == null)
        {
            return;
        }

        AddRedFlash(container);
        NGame.Instance?.ScreenRumble(ShakeStrength.Medium, ShakeDuration.Short, RumbleStyle.Rumble);
        await HitStop(0.08f);

        Vector2 center = new(container.Size.X * 0.5f, container.Size.Y * 0.56f);
        for (int i = 0; i < 2; i++)
        {
            Vector2 offset = new(
                Rng.Chaotic.NextFloat(-180f, 180f),
                Rng.Chaotic.NextFloat(-120f, 120f));
            Vector2 position = center + offset;
            Node2D? slash = VfxCmd.PlayNonCombatVfx(container, position, "vfx/vfx_attack_slash");
            Node2D? slice = VfxCmd.PlayNonCombatVfx(container, position, "vfx/events/dense_vegetation_slice_vfx");
            NDebugAudioManager.Instance?.Play("slash_attack.mp3", 0.8f, PitchVariance.Medium);
            if (slash != null)
            {
                slash.RotationDegrees = -Rng.Chaotic.NextFloat() * 180f;
            }

            if (slice != null)
            {
                slice.RotationDegrees = -Rng.Chaotic.NextFloat() * 180f;
            }

            await Cmd.CustomScaledWait(0.06f, 0.12f);
        }
    }

    public static async Task PlayAscensionImpact(Player player)
    {
        if (!LocalContext.IsMe(player))
        {
            return;
        }

        Control? container = NEventRoom.Instance?.VfxContainer ?? NRun.Instance?.GlobalUi;
        if (container == null)
        {
            return;
        }

        AddAscensionFlash(container);
        NDebugAudioManager.Instance?.Play("relic_get.mp3", 1.1f, PitchVariance.Medium);
        await Cmd.Wait(0.18f);
    }

    private static void AddRedFlash(Control container)
    {
        var flash = new ColorRect
        {
            Name = "AncientAffectionRedChoiceFlash",
            Color = new Color(1f, 0.02f, 0.02f, 0.42f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 900,
        };
        flash.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        flash.OffsetLeft = 0f;
        flash.OffsetTop = 0f;
        flash.OffsetRight = 0f;
        flash.OffsetBottom = 0f;
        container.AddChild(flash);

        Tween tween = flash.CreateTween();
        tween.TweenProperty(flash, "color:a", 0f, 0.24f)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(flash))
            {
                flash.QueueFree();
            }
        }));
    }

    private static void AddAscensionFlash(Control container)
    {
        var flash = new ColorRect
        {
            Name = "AncientAffectionAscensionFlash",
            Color = new Color(1f, 0.93f, 0.58f, 0.64f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 950,
        };
        flash.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        flash.OffsetLeft = 0f;
        flash.OffsetTop = 0f;
        flash.OffsetRight = 0f;
        flash.OffsetBottom = 0f;
        container.AddChild(flash);

        Tween tween = flash.CreateTween();
        tween.TweenProperty(flash, "color:a", 0.18f, 0.08f)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.TweenProperty(flash, "color:a", 0f, 0.38f)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(flash))
            {
                flash.QueueFree();
            }
        }));
    }

    private static async Task HitStop(float seconds)
    {
        double previousScale = Engine.TimeScale;
        try
        {
            Engine.TimeScale = Mathf.Min((float)previousScale, 0.08f);
            await Task.Delay(TimeSpan.FromSeconds(seconds));
        }
        finally
        {
            Engine.TimeScale = previousScale;
        }
    }
}
