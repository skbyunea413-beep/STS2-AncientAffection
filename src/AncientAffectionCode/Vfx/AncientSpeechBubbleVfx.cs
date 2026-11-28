using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.TestSupport;

namespace AncientAffection;

internal enum AncientReactionTrigger
{
    EnterRoom,
    TouchPet,
    Gift,
    Affection,
    Proposal,
    MarriageBond,
    RedChoice,
}

internal static class AncientSpeechBubbleVfx
{
    private const double DefaultSecondsToDisplay = 2.8;
    private const ulong SfxCooldownMsec = 1200;

    private static readonly StringName ShaderParamH = new("h");
    private static readonly StringName ShaderParamS = new("s");
    private static readonly StringName ShaderParamV = new("v");
    private static readonly Dictionary<string, int> LastPickedIndexByPool = [];
    private static readonly Dictionary<string, Texture2D?[]> EmoteFramesCache = [];

    private static CanvasLayer? _layer;
    private static NSpeechBubbleVfx? _activeBubble;
    private static TextureRect? _activeEmote;
    private static ulong _lastSfxMsec;
    private static int _bubbleSerial;
    private static int _emoteSerial;

    public static void ShowForAncient(
        string ancientKey,
        AncientReactionTrigger trigger,
        Vector2? anchorGlobalPos = null,
        string? explicitLocKey = null,
        bool playSfx = true,
        double? durationSeconds = null)
    {
        if (!AncientAffectionStore.SpeechBubblesEnabled || TestMode.IsOn)
        {
            return;
        }

        string? text = explicitLocKey != null
            ? ResolveFormattedLocText(explicitLocKey)
            : PickDialogueText(ancientKey, trigger);
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        ShowText(ancientKey, trigger, text, anchorGlobalPos, playSfx, durationSeconds);
    }

    public static void ShowText(
        string ancientKey,
        AncientReactionTrigger trigger,
        string text,
        Vector2? anchorGlobalPos = null,
        bool playSfx = true,
        double? durationSeconds = null)
    {
        try
        {
            if (!AncientAffectionStore.SpeechBubblesEnabled ||
                string.IsNullOrWhiteSpace(text) ||
                TestMode.IsOn ||
                !AncientWaifusCompat.IsAnyAncientLayoutForeground() ||
                NGame.Instance is not Node root ||
                !GodotObject.IsInstanceValid(root))
            {
                return;
            }

            Viewport viewport = root.GetViewport();
            Rect2 visibleRect = viewport.GetVisibleRect();
            Vector2 viewportSize = visibleRect.Size;
            if (viewportSize.X <= 1f || viewportSize.Y <= 1f)
            {
                return;
            }

            (Vector2 position, DialogueSide side, Vector2 emotePos) = ComputeBubblePlacement(viewportSize, anchorGlobalPos);
            double displaySeconds = durationSeconds ?? DefaultSecondsToDisplay;

            NSpeechBubbleVfx? bubble = NSpeechBubbleVfx.Create(
                text,
                side,
                position,
                displaySeconds,
                VfxColor.White);
            if (bubble == null)
            {
                return;
            }

            EnsureLayer(root);
            if (_layer == null || !GodotObject.IsInstanceValid(_layer))
            {
                bubble.QueueFree();
                return;
            }

            DismissActiveBubble();

            int serial = ++_bubbleSerial;
            _activeBubble = bubble;
            _layer.AddChild(bubble);
            ApplyAncientTint(bubble, ancientKey);
            ShowEmote(ancientKey, trigger, emotePos, displaySeconds);

            if (playSfx)
            {
                TryPlayAncientSfx(ancientKey, trigger);
            }

            ScheduleCleanup(bubble, serial, displaySeconds);
        }
        catch
        {
            // Ignore transient disposed-node races on scene transition or rewind.
        }
    }

    private static (Vector2 Position, DialogueSide Side, Vector2 EmotePos) ComputeBubblePlacement(
        Vector2 viewportSize,
        Vector2? anchorGlobalPos)
    {
        if (AncientWaifusCompat.TryGetPortraitBubblePlacement(
                viewportSize,
                anchorGlobalPos,
                out Vector2 dynBubblePos,
                out DialogueSide dynSide,
                out Vector2 dynEmotePos))
        {
            return (dynBubblePos, dynSide, dynEmotePos);
        }

        Vector2 fallbackPos = new(viewportSize.X * 0.63f, viewportSize.Y * 0.24f);
        Vector2 fallbackEmotePos = new(viewportSize.X * 0.77f, viewportSize.Y * 0.16f);
        return (fallbackPos, DialogueSide.Right, fallbackEmotePos);
    }

    private static void EnsureLayer(Node root)
    {
        if (_layer != null && GodotObject.IsInstanceValid(_layer))
        {
            return;
        }

        _layer = new CanvasLayer
        {
            Layer = 135,
            Name = "AncientAffectionSpeechBubbleLayer",
        };
        root.AddChild(_layer);
    }

    internal static void DismissActiveBubble(bool immediate = false)
    {
        DismissActiveEmote(immediate);

        try
        {
            if (_activeBubble == null || !GodotObject.IsInstanceValid(_activeBubble))
            {
                _activeBubble = null;
                return;
            }

            NSpeechBubbleVfx outgoing = _activeBubble;
            _activeBubble = null;
            if (immediate)
            {
                outgoing.Visible = false;
                outgoing.QueueFree();
                return;
            }

            TaskHelper.RunSafely(FadeOutAndFreeAsync(outgoing));
        }
        catch
        {
            _activeBubble = null;
        }
    }

    private static void DismissActiveEmote(bool immediate = false)
    {
        try
        {
            if (_activeEmote == null || !GodotObject.IsInstanceValid(_activeEmote))
            {
                _activeEmote = null;
                return;
            }

            TextureRect outgoing = _activeEmote;
            _activeEmote = null;
            if (immediate)
            {
                outgoing.Visible = false;
                outgoing.QueueFree();
                return;
            }

            Tween fade = outgoing.CreateTween();
            fade.TweenProperty(outgoing, "modulate:a", 0f, 0.16);
            fade.TweenCallback(Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(outgoing))
                {
                    outgoing.QueueFree();
                }
            }));
        }
        catch
        {
            _activeEmote = null;
        }
    }

    private static void ShowEmote(
        string ancientKey,
        AncientReactionTrigger trigger,
        Vector2 emotePos,
        double displaySeconds)
    {
        try
        {
            if (_layer == null || !GodotObject.IsInstanceValid(_layer))
            {
                return;
            }

            string mood = ResolveEmoteMood(ancientKey, trigger);
            Texture2D?[] frames = LoadEmoteFrames(mood);
            if (frames[0] == null)
            {
                return;
            }

            const float emoteSize = 84f;
            var emote = new TextureRect
            {
                Name = $"AncientAffectionEmote_{mood}",
                Texture = frames[0],
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Size = new Vector2(emoteSize, emoteSize),
                CustomMinimumSize = new Vector2(emoteSize, emoteSize),
                Position = emotePos - new Vector2(emoteSize * 0.5f, emoteSize * 0.5f),
                PivotOffset = new Vector2(emoteSize * 0.5f, emoteSize * 0.5f),
                Scale = new Vector2(0.15f, 0.15f),
                Modulate = new Color(1f, 1f, 1f, 0f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                ZIndex = 2,
            };

            int serial = ++_emoteSerial;
            _activeEmote = emote;
            _layer.AddChild(emote);

            float baseY = emote.Position.Y;
            Tween tween = emote.CreateTween();
            tween.TweenProperty(emote, "modulate:a", 1f, 0.14);
            tween.Parallel().TweenProperty(emote, "scale", new Vector2(1.16f, 1.16f), 0.14)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
            tween.TweenProperty(emote, "scale", Vector2.One, 0.10)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Sine);

            // Cycle 4 keyframes twice (~1.2s of animated comic motion), then hold briefly and float away.
            for (int step = 0; step < 8; step++)
            {
                int frameIndex = step % 4;
                float bobY = (step % 2 == 0) ? baseY - 4f : baseY + 1f;
                float tiltDeg = (step % 2 == 0) ? -4f : 4f;
                tween.TweenInterval(0.15);
                tween.TweenCallback(Callable.From(() =>
                {
                    if (!GodotObject.IsInstanceValid(emote))
                    {
                        return;
                    }

                    if (frames[frameIndex] != null)
                    {
                        emote.Texture = frames[frameIndex];
                    }

                    emote.Position = new Vector2(emote.Position.X, bobY);
                    emote.RotationDegrees = tiltDeg;
                }));
            }

            double hold = Math.Max(0.25, displaySeconds - 1.65);
            tween.TweenInterval(hold);
            tween.TweenProperty(emote, "rotation_degrees", 0f, 0.08);
            tween.TweenProperty(emote, "position:y", baseY - 14f, 0.28)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Sine);
            tween.Parallel().TweenProperty(emote, "modulate:a", 0f, 0.28);
            tween.TweenCallback(Callable.From(() =>
            {
                if (ReferenceEquals(_activeEmote, emote) && _emoteSerial == serial)
                {
                    _activeEmote = null;
                }

                if (GodotObject.IsInstanceValid(emote))
                {
                    emote.QueueFree();
                }
            }));
        }
        catch
        {
            // Emotion bubble is purely cosmetic.
        }
    }

    private static string ResolveEmoteMood(string ancientKey, AncientReactionTrigger trigger)
    {
        bool isMarried = AncientAffectionStore.IsMarried(ancientKey);
        int tier = AncientDialogueTier.FromAncientKey(ancientKey);

        if (trigger == AncientReactionTrigger.RedChoice || tier <= -2)
        {
            return "anger";
        }

        if (trigger == AncientReactionTrigger.Gift ||
            ((trigger is AncientReactionTrigger.EnterRoom or AncientReactionTrigger.TouchPet) &&
             AncientAffectionStore.IsBirthdayToday()))
        {
            return "sparkle";
        }

        if (trigger is AncientReactionTrigger.Proposal or AncientReactionTrigger.MarriageBond)
        {
            return "heart";
        }

        bool shyAncient = ancientKey is AncientAffectionStore.NeowKey or AncientAffectionStore.VakuuKey;
        if (trigger == AncientReactionTrigger.Affection)
        {
            return (shyAncient && !isMarried && tier <= 1) ? "sweat" : "heart";
        }

        if (trigger == AncientReactionTrigger.TouchPet)
        {
            if (isMarried || tier >= 2)
            {
                return "heart";
            }

            if (tier == -1 || (shyAncient && tier == 0))
            {
                return "sweat";
            }

            return "note";
        }

        if (isMarried || tier >= 3)
        {
            return "sparkle";
        }

        return tier == -1 ? "sweat" : "note";
    }

    private static Texture2D?[] LoadEmoteFrames(string mood)
    {
        if (EmoteFramesCache.TryGetValue(mood, out Texture2D?[]? cached))
        {
            return cached;
        }

        var frames = new Texture2D?[4];
        for (int i = 0; i < 4; i++)
        {
            string path = $"{MainFile.ResPath}/images/ui/emotes/emote_{mood}_{i}.webp";
            if (ResourceLoader.Exists(path))
            {
                frames[i] = ResourceLoader.Load<Texture2D>(path);
            }
        }

        EmoteFramesCache[mood] = frames;
        return frames;
    }

    private static async Task FadeOutAndFreeAsync(NSpeechBubbleVfx bubble)
    {
        if (!GodotObject.IsInstanceValid(bubble))
        {
            return;
        }

        try
        {
            await bubble.AnimOut();
        }
        catch
        {
            // Ignore animation interruption during scene cleanup.
        }

        if (GodotObject.IsInstanceValid(bubble))
        {
            bubble.QueueFree();
        }
    }

    private static async void ScheduleCleanup(NSpeechBubbleVfx bubble, int serial, double displaySeconds)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(displaySeconds + 0.6));
        }
        catch
        {
            return;
        }

        if (!GodotObject.IsInstanceValid(bubble))
        {
            return;
        }

        if (ReferenceEquals(_activeBubble, bubble) && _bubbleSerial == serial)
        {
            _activeBubble = null;
        }

        bubble.QueueFree();
    }

    private static void ApplyAncientTint(NSpeechBubbleVfx bubble, string ancientKey)
    {
        try
        {
            Sprite2D? sprite = bubble.GetNodeOrNull<Sprite2D>("%Bubble");
            if (sprite?.Material is not ShaderMaterial material)
            {
                return;
            }

            // Duplicate so shader params only affect this speech bubble instance.
            if (material.Duplicate() is not ShaderMaterial uniqueMaterial)
            {
                return;
            }

            (float h, float s, float v) = GetHsvTint(ancientKey);
            uniqueMaterial.SetShaderParameter(ShaderParamH, Variant.From(h));
            uniqueMaterial.SetShaderParameter(ShaderParamS, Variant.From(s));
            uniqueMaterial.SetShaderParameter(ShaderParamV, Variant.From(v));
            sprite.Material = uniqueMaterial;
        }
        catch
        {
            // Keep default STS2 White bubble shader on unexpected node layouts.
        }
    }

    private static (float H, float S, float V) GetHsvTint(string ancientKey) =>
        ancientKey switch
        {
            AncientAffectionStore.NeowKey => (0.02f, 1.15f, 0.50f),
            AncientAffectionStore.OrobasKey => (0.18f, 0.85f, 0.52f),
            AncientAffectionStore.NonupeipeKey => (0.93f, 1.35f, 0.50f),
            AncientAffectionStore.PaelKey => (0.55f, 0.35f, 0.42f),
            AncientAffectionStore.DarvKey => (0.30f, 0.95f, 0.48f),
            AncientAffectionStore.TezcataraKey => (0.58f, 1.45f, 0.52f),
            AncientAffectionStore.VakuuKey => (0.38f, 1.15f, 0.45f),
            AncientAffectionStore.TanxKey => (0.49f, 2.20f, 0.42f),
            _ => (1f, 0.9f, 0.5f),
        };

    private static void TryPlayAncientSfx(string ancientKey, AncientReactionTrigger trigger)
    {
        ulong now = Time.GetTicksMsec();
        if (now - _lastSfxMsec < SfxCooldownMsec)
        {
            return;
        }

        string sfx = GetSfxEvent(ancientKey, trigger);
        if (string.IsNullOrEmpty(sfx))
        {
            return;
        }

        _lastSfxMsec = now;
        try
        {
            SfxCmd.Play(sfx, 0.85f);
        }
        catch
        {
            // SFX is purely cosmetic.
        }
    }

    private static string GetSfxEvent(string ancientKey, AncientReactionTrigger trigger) =>
        (ancientKey, trigger) switch
        {
            (AncientAffectionStore.NeowKey, AncientReactionTrigger.Gift or AncientReactionTrigger.Proposal or AncientReactionTrigger.MarriageBond)
                => "event:/sfx/npcs/neow/neow_welcome",
            (AncientAffectionStore.NeowKey, AncientReactionTrigger.RedChoice)
                => "event:/sfx/npcs/neow/neow_sleepy",
            (AncientAffectionStore.NeowKey, _)
                => "event:/sfx/npcs/neow/neow_curious",

            (AncientAffectionStore.NonupeipeKey, AncientReactionTrigger.RedChoice)
                => "event:/sfx/npcs/nonupeipe/nonupeipe_eeked",
            (AncientAffectionStore.NonupeipeKey, AncientReactionTrigger.EnterRoom)
                => "event:/sfx/npcs/nonupeipe/nonupeipe_welcome",
            (AncientAffectionStore.NonupeipeKey, _)
                => "event:/sfx/npcs/nonupeipe/nonupeipe_giggle",

            (AncientAffectionStore.DarvKey, AncientReactionTrigger.Gift or AncientReactionTrigger.Affection or AncientReactionTrigger.TouchPet)
                => "event:/sfx/npcs/darv/darv_excited",
            (AncientAffectionStore.DarvKey, AncientReactionTrigger.Proposal or AncientReactionTrigger.MarriageBond)
                => "event:/sfx/npcs/darv/darv_endeared",
            (AncientAffectionStore.DarvKey, _)
                => "event:/sfx/npcs/darv/darv_introduction",

            (AncientAffectionStore.TezcataraKey, AncientReactionTrigger.Gift or AncientReactionTrigger.Proposal or AncientReactionTrigger.MarriageBond)
                => "event:/sfx/npcs/tezcatara/tezcatara_laugh",
            (AncientAffectionStore.TezcataraKey, AncientReactionTrigger.EnterRoom)
                => "event:/sfx/npcs/tezcatara/tezcatara_greeting",
            (AncientAffectionStore.TezcataraKey, _)
                => "event:/sfx/npcs/tezcatara/tezcatara_inquisitive",

            (AncientAffectionStore.TanxKey, AncientReactionTrigger.RedChoice)
                => "event:/sfx/npcs/tanx/tanx_roar",
            (AncientAffectionStore.TanxKey, AncientReactionTrigger.TouchPet)
                => "event:/sfx/npcs/tanx/tanx_curiosity",
            (AncientAffectionStore.TanxKey, _)
                => "event:/sfx/npcs/tanx/tanx_laugh",

            _ => "",
        };

    private static string? PickDialogueText(string ancientKey, AncientReactionTrigger trigger)
    {
        foreach (string poolPrefix in GetPoolCandidates(ancientKey, trigger))
        {
            List<string> keys = CollectIndexedKeys(poolPrefix);
            if (keys.Count == 0)
            {
                continue;
            }

            int pickedIndex = PickNonRepeatingIndex(poolPrefix, keys.Count);
            string? text = ResolveFormattedLocText(keys[pickedIndex]);
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text;
            }
        }

        return null;
    }

    private static IEnumerable<string> GetPoolCandidates(string ancientKey, AncientReactionTrigger trigger)
    {
        bool isMarried = AncientAffectionStore.IsMarried(ancientKey);
        int tier = AncientDialogueTier.FromAncientKey(ancientKey);

        switch (trigger)
        {
            case AncientReactionTrigger.Gift:
                yield return $"{ancientKey}.bubble.gift";
                break;

            case AncientReactionTrigger.RedChoice:
                yield return $"{ancientKey}.bubble.red";
                break;

            case AncientReactionTrigger.Proposal:
                yield return $"{ancientKey}.bubble.proposal";
                yield return $"{ancientKey}.bubble.married";
                break;

            case AncientReactionTrigger.MarriageBond:
                yield return $"{ancientKey}.bubble.married";
                break;

            case AncientReactionTrigger.Affection:
                yield return $"{ancientKey}.bubble.affection";
                break;

            case AncientReactionTrigger.EnterRoom:
            case AncientReactionTrigger.TouchPet:
                if (AncientAffectionStore.IsBirthdayToday())
                {
                    yield return $"{ancientKey}.bubble.birthday";
                }
                break;
        }

        if (isMarried)
        {
            yield return $"{ancientKey}.bubble.married";
        }
        else if (tier <= -2)
        {
            yield return $"{ancientKey}.bubble.hostile";
        }
        else if (tier == -1)
        {
            yield return $"{ancientKey}.bubble.cold";
        }
        else if (tier >= 3)
        {
            yield return $"{ancientKey}.bubble.devoted";
        }
        else if (tier >= 1)
        {
            yield return $"{ancientKey}.bubble.warm";
        }

        yield return $"{ancientKey}.bubble.neutral";
    }

    private static List<string> CollectIndexedKeys(string prefix)
    {
        var keys = new List<string>();
        for (int index = 0; index < 16; index++)
        {
            string key = $"{prefix}.{index}";
            if (!LocString.Exists("ancients", key))
            {
                break;
            }

            keys.Add(key);
        }

        return keys;
    }

    private static readonly Random CosmeticRng = new();

    private static int PickNonRepeatingIndex(string poolKey, int count)
    {
        if (count <= 1)
        {
            return 0;
        }

        int last = LastPickedIndexByPool.GetValueOrDefault(poolKey, -1);
        int index = CosmeticRng.Next(count);
        if (index == last)
        {
            index = (index + 1 + CosmeticRng.Next(count - 1)) % count;
        }

        LastPickedIndexByPool[poolKey] = index;
        return index;
    }

    private static string? ResolveFormattedLocText(string locKey)
    {
        if (!LocString.Exists("ancients", locKey))
        {
            return null;
        }

        try
        {
            string formatted = new LocString("ancients", locKey).GetFormattedText();
            return formatted.Replace("\r\n", " ").Replace('\n', ' ').Trim();
        }
        catch
        {
            return null;
        }
    }
}
