using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;

namespace AncientAffection;

/// <summary>
/// Hit effects for the Vakuu boss, built from Spine skeletons whose origin is the target's centre.
/// The nodes are handed to AttackCommand.WithHitVfxNode, which parents them to the combat VFX container.
/// Everything random here is cosmetic and uses its own generator, so gameplay RNG and multiplayer sync are untouched.
/// </summary>
internal static class VakuuAttackVfx
{
    /// <summary>Seconds from the start of a wraith pass until it cuts through the target (the clip's `hit` event).</summary>
    public const float WraithHitTime = 0.46f;

    /// <summary>
    /// The effects are drawn in the boss rig's units and sized against the target, not the boss, so they keep
    /// their own scale when the boss is resized.
    /// </summary>
    private const float Scale = 0.34f;
    private const float WraithLifetime = 1.6f;
    private const float ClawLifetime = 0.7f;
    private const int WraithVariants = 4;

    // A borrowed vanilla sound. Vanilla starts an attack sound about a quarter second before its hit lands.
    private const string WraithSfx = "event:/sfx/enemy/enemy_attacks/spectral_knight/spectral_knight_soul_slash";
    private const float SfxLead = 0.25f;

    private static readonly string[] WraithClips = ["pass_a", "pass_b"];
    private static readonly Random Cosmetic = new();

    /// <summary>Claw marks raked across the target.</summary>
    public static Node2D? CreateClaw(Creature target)
    {
        Node2D? holder = CreateHolder(target);
        if (holder == null)
        {
            return null;
        }

        AddEffect(holder, "vakuu_claw", "slash", ClawLifetime, 0f, false, 0f, null);
        return holder;
    }

    /// <summary>Seconds into the curse effect at which the seal lands on the target (the clip's hit event).</summary>
    public const float CurseHitTime = 0.12f;
    private const float CurseLifetime = 1.15f;

    /// <summary>A small pact seal stamped on the target that drains down through it in strokes of ink.</summary>
    public static Node2D? CreateCurse(Creature target)
    {
        Node2D? holder = CreateHolder(target);
        if (holder == null)
        {
            return null;
        }

        AddEffect(holder, "vakuu_curse", "curse", CurseLifetime, 0f, false, 0f, null);
        return holder;
    }

    /// <summary>
    /// A volley of wraiths for one multi-hit attack. Hits come every <see cref="Interval"/> seconds, far closer
    /// together than one pass lasts, so the wraiths overlap: the first hit launches all of them, staggered, and
    /// each later hit only waits for its own wraith to arrive.
    /// </summary>
    public sealed class WraithVolley
    {
        /// <summary>Seconds between two hits of the volley.</summary>
        public const float Interval = 0.17f;

        private readonly int _count;
        private readonly Dictionary<Creature, int> _hitsByTarget = new();
        private ulong _startMsec;
        private int _hit;

        public WraithVolley(int count)
        {
            _count = count;
        }

        /// <summary>For AttackCommand.WithHitVfxNode: called once per target per hit.</summary>
        public Node2D? Launch(Creature target)
        {
            int hit = _hitsByTarget.GetValueOrDefault(target);
            _hitsByTarget[target] = hit + 1;
            if (hit > 0 && hit < _count)
            {
                // Its wraith is already on the way.
                return null;
            }

            Node2D? holder = CreateHolder(target);
            if (holder == null)
            {
                return null;
            }

            // The first hit launches the whole volley. A hit beyond the planned count (something raised the
            // hit count) gets a wraith of its own.
            int wraiths = hit == 0 ? _count : 1;
            for (int i = 0; i < wraiths; i++)
            {
                AddWraith(holder, i * Interval);
            }

            return holder;
        }

        /// <summary>For AttackCommand.BeforeDamage: waits until this hit's wraith reaches the target.</summary>
        public Task WaitForImpact()
        {
            ulong now = Time.GetTicksMsec();
            if (_hit == 0)
            {
                _startMsec = now;
            }

            // Scheduled against the volley's start, so time spent resolving earlier hits does not add up.
            float elapsed = (now - _startMsec) / 1000f;
            float impact = _hit < _count ? WraithHitTime + _hit * Interval : elapsed + WraithHitTime;
            _hit++;
            return Cmd.Wait(impact - elapsed);
        }
    }

    private static void AddWraith(Node2D holder, float startDelay)
    {
        string skeleton = $"vakuu_wraith_{Cosmetic.Next(1, WraithVariants + 1)}";
        string clip = WraithClips[Cosmetic.Next(WraithClips.Length)];
        float angle = (float)(Cosmetic.NextDouble() * 360.0);
        // The pass is drawn coming in from the right. Past a quarter turn either way the wraith would be
        // upside down, so mirror it instead.
        bool upsideDown = angle > 90f && angle < 270f;
        AddEffect(holder, skeleton, clip, WraithLifetime, angle, upsideDown, startDelay, WraithSfx);
    }

    /// <summary>An empty node at the target's centre; it frees itself once its effects have played out.</summary>
    private static Node2D? CreateHolder(Creature target)
    {
        if (TestMode.IsOn)
        {
            return null;
        }

        NCreature? creatureNode = NCombatRoom.Instance?.GetCreatureNode(target);
        if (creatureNode == null)
        {
            return null;
        }

        return new Node2D
        {
            Name = "VakuuAttackVfx",
            GlobalPosition = creatureNode.VfxSpawnPosition
        };
    }

    private static void AddEffect(Node2D holder, string skeleton, string clip, float lifetime, float angleDegrees, bool mirror, float startDelay, string? sfx)
    {
        Node2D? sprite = VakuuSpine.CreateSprite(skeleton);
        if (sprite == null)
        {
            return;
        }

        sprite.RotationDegrees = angleDegrees;
        sprite.Scale = new Vector2(Scale, mirror ? -Scale : Scale);
        sprite.Visible = startDelay <= 0f;
        holder.AddChild(sprite);
        if (startDelay <= 0f)
        {
            VakuuSpine.Play(sprite, clip, loop: false);
        }

        holder.Ready += () =>
        {
            SceneTree tree = holder.GetTree();
            if (startDelay > 0f)
            {
                tree.CreateTimer(startDelay).Timeout += () =>
                {
                    if (!GodotObject.IsInstanceValid(sprite))
                    {
                        return;
                    }

                    VakuuSpine.Play(sprite, clip, loop: false);
                    // Timers fire after this frame's processing, so the sprite still holds its setup pose.
                    // Show it at the start of the next frame, when it takes the clip's first pose.
                    tree.Connect(SceneTree.SignalName.ProcessFrame, Callable.From(() =>
                    {
                        if (GodotObject.IsInstanceValid(sprite))
                        {
                            sprite.Visible = true;
                        }
                    }), (uint)GodotObject.ConnectFlags.OneShot);
                };
            }

            if (sfx != null)
            {
                tree.CreateTimer(startDelay + WraithHitTime - SfxLead).Timeout += () => SfxCmd.Play(sfx);
            }

            // The holder is shared; it goes when the last effect added to it has played out.
            tree.CreateTimer(startDelay + lifetime).Timeout += () =>
            {
                if (!GodotObject.IsInstanceValid(holder))
                {
                    return;
                }

                if (holder.GetChildCount() <= 1)
                {
                    holder.QueueFree();
                }
                else if (GodotObject.IsInstanceValid(sprite))
                {
                    holder.RemoveChild(sprite);
                    sprite.QueueFree();
                }
            };
        };
    }
}
