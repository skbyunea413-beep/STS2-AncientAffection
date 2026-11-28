using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Events;

namespace AncientAffection;

internal static class AncientAffectionRelicChoiceRevealVfx
{
    public static void PlayRed(
        NEventOptionButton button,
        Action applyReveal)
    {
        if (!GodotObject.IsInstanceValid(button))
        {
            applyReveal();
            return;
        }

        Control overlay = CreateOverlay();
        ColorRect glow = CreateRedGlow();

        button.AddChild(overlay);
        overlay.AddChild(glow);

        Tween tween = overlay.CreateTween().SetParallel();
        tween.TweenProperty(glow, "modulate:a", 0.58f, 0.08f);
        tween.TweenCallback(Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(button))
            {
                return;
            }

            applyReveal();
            FlashRelicIconRed(button);
        })).SetDelay(0.10f);
        tween.TweenProperty(button, "modulate", new Color(1f, 0.48f, 0.48f, 1f), 0.08f).SetDelay(0.10f);
        tween.TweenProperty(button, "modulate", Colors.White, 0.22f).SetDelay(0.20f);
        tween.TweenProperty(glow, "modulate:a", 0f, 0.28f).SetDelay(0.14f);
        tween.TweenProperty(overlay, "modulate:a", 0f, 0.18f).SetDelay(0.34f);
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(overlay))
            {
                overlay.QueueFree();
            }
        })).SetDelay(0.52f);
    }

    public static void PlayAscension(
        NEventOptionButton button,
        Action applyReveal)
    {
        if (!GodotObject.IsInstanceValid(button))
        {
            applyReveal();
            return;
        }

        Control overlay = CreateOverlay();
        ColorRect glow = CreateAscensionGlow();
        ColorRect scan = CreateAscensionScanBand(button);
        Label sigil = CreateAscensionSigil(button);

        button.AddChild(overlay);
        overlay.AddChild(glow);
        overlay.AddChild(scan);
        overlay.AddChild(sigil);

        Tween tween = overlay.CreateTween().SetParallel();
        tween.TweenInterval(0.36f);
        tween.TweenProperty(glow, "modulate:a", 0.64f, 0.18f).SetDelay(0.36f);
        tween.TweenProperty(scan, "position:x", button.Size.X + 96f, 0.52f)
            .SetDelay(0.42f)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sigil, "modulate:a", 1f, 0.14f).SetDelay(0.50f);
        tween.TweenProperty(sigil, "scale", Vector2.One * 1.45f, 0.36f)
            .SetDelay(0.50f)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);
        tween.TweenProperty(button, "modulate", new Color(1f, 0.9f, 0.46f, 1f), 0.14f).SetDelay(0.74f);
        tween.TweenCallback(Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(button))
            {
                return;
            }

            AncientAffectionRedChoiceImpactVfx.PlayAscensionRevealSfx();
            applyReveal();
            FlashRelicIconAscension(button);
        })).SetDelay(1.02f);
        tween.TweenProperty(button, "modulate", Colors.White, 0.30f).SetDelay(1.06f);
        tween.TweenProperty(glow, "modulate:a", 0f, 0.36f).SetDelay(1.10f);
        tween.TweenProperty(sigil, "modulate:a", 0f, 0.22f).SetDelay(1.10f);
        tween.TweenProperty(overlay, "modulate:a", 0f, 0.24f).SetDelay(1.34f);
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(overlay))
            {
                overlay.QueueFree();
            }
        })).SetDelay(1.60f);
    }

    public static void Play(
        NEventOptionButton button,
        RelicModel fromRelic,
        RelicModel toRelic,
        Action applyReveal)
    {
        if (!GodotObject.IsInstanceValid(button))
        {
            applyReveal();
            return;
        }

        Control overlay = CreateOverlay();
        ColorRect glow = CreateGlow();
        ColorRect scan = CreateScanBand(button);
        Label sigil = CreateSigil(button);

        button.AddChild(overlay);
        overlay.AddChild(glow);
        overlay.AddChild(scan);
        overlay.AddChild(sigil);

        Tween tween = overlay.CreateTween().SetParallel();
        tween.TweenInterval(0.32f);
        tween.TweenProperty(glow, "modulate:a", 0.52f, 0.22f).SetDelay(0.32f);
        tween.TweenProperty(glow, "modulate:a", 0.16f, 0.34f).SetDelay(0.58f);
        tween.TweenProperty(scan, "position:x", button.Size.X + 54f, 0.72f)
            .SetDelay(0.36f)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.InOut);
        tween.TweenProperty(sigil, "modulate:a", 1f, 0.18f).SetDelay(0.42f);
        tween.TweenProperty(sigil, "scale", Vector2.One * 1.32f, 0.48f)
            .SetDelay(0.42f)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);
        tween.TweenProperty(button, "scale", Vector2.One * 1.018f, 0.28f).SetDelay(0.48f);
        tween.TweenProperty(button, "scale", Vector2.One, 0.24f).SetDelay(0.82f);
        tween.TweenCallback(Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(button))
            {
                return;
            }

            applyReveal();
            FlashRelicIcon(button);
        })).SetDelay(1.0f);
        tween.TweenProperty(glow, "modulate:a", 0.72f, 0.12f).SetDelay(1.0f);
        tween.TweenProperty(glow, "modulate:a", 0f, 0.44f).SetDelay(1.14f);
        tween.TweenProperty(sigil, "modulate:a", 0f, 0.24f).SetDelay(1.04f);
        tween.TweenProperty(overlay, "modulate:a", 0f, 0.28f).SetDelay(1.42f);
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(overlay))
            {
                overlay.QueueFree();
            }
        })).SetDelay(1.72f);
    }

    private static Control CreateOverlay()
    {
        var overlay = new Control
        {
            Name = "AncientAffectionRelicChoiceRevealVfx",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ClipContents = true,
        };
        overlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        overlay.OffsetLeft = 0f;
        overlay.OffsetTop = 0f;
        overlay.OffsetRight = 0f;
        overlay.OffsetBottom = 0f;
        return overlay;
    }

    private static ColorRect CreateGlow()
    {
        var glow = new ColorRect
        {
            Color = new Color(1f, 0.68f, 0.26f, 1f),
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        glow.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        glow.OffsetLeft = 0f;
        glow.OffsetTop = 0f;
        glow.OffsetRight = 0f;
        glow.OffsetBottom = 0f;
        return glow;
    }

    private static ColorRect CreateRedGlow()
    {
        var glow = new ColorRect
        {
            Color = new Color(0.96f, 0.08f, 0.06f, 1f),
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        glow.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        glow.OffsetLeft = 0f;
        glow.OffsetTop = 0f;
        glow.OffsetRight = 0f;
        glow.OffsetBottom = 0f;
        return glow;
    }

    private static ColorRect CreateAscensionGlow()
    {
        var glow = new ColorRect
        {
            Color = new Color(1f, 0.82f, 0.32f, 1f),
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        glow.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        glow.OffsetLeft = 0f;
        glow.OffsetTop = 0f;
        glow.OffsetRight = 0f;
        glow.OffsetBottom = 0f;
        return glow;
    }

    private static ColorRect CreateScanBand(Control button)
    {
        return new ColorRect
        {
            Color = new Color(1f, 0.93f, 0.56f, 0.62f),
            Position = new Vector2(-72f, -button.Size.Y * 0.25f),
            Size = new Vector2(42f, Math.Max(button.Size.Y * 1.5f, 120f)),
            Rotation = -0.24f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    private static ColorRect CreateAscensionScanBand(Control button)
    {
        return new ColorRect
        {
            Color = new Color(1f, 0.96f, 0.72f, 0.78f),
            Position = new Vector2(-96f, -button.Size.Y * 0.28f),
            Size = new Vector2(64f, Math.Max(button.Size.Y * 1.55f, 132f)),
            Rotation = -0.18f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    private static Label CreateSigil(Control button)
    {
        var sigil = new Label
        {
            Text = ">",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Position = new Vector2(button.Size.X - 62f, Math.Max(6f, button.Size.Y * 0.5f - 24f)),
            Size = new Vector2(48f, 48f),
            Scale = Vector2.One * 0.82f,
            Modulate = new Color(1f, 0.92f, 0.52f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        sigil.AddThemeFontSizeOverride("font_size", 30);
        sigil.AddThemeColorOverride("font_color", new Color(1f, 0.86f, 0.42f, 1f));
        sigil.AddThemeColorOverride("font_outline_color", new Color(0.18f, 0.02f, 0.08f, 1f));
        sigil.AddThemeConstantOverride("outline_size", 7);
        return sigil;
    }

    private static Label CreateAscensionSigil(Control button)
    {
        var sigil = new Label
        {
            Text = "*",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Position = new Vector2(button.Size.X - 70f, Math.Max(6f, button.Size.Y * 0.5f - 30f)),
            Size = new Vector2(60f, 60f),
            Scale = Vector2.One * 0.82f,
            Modulate = new Color(1f, 0.92f, 0.52f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        sigil.AddThemeFontSizeOverride("font_size", 34);
        sigil.AddThemeColorOverride("font_color", new Color(1f, 0.93f, 0.58f, 1f));
        sigil.AddThemeColorOverride("font_outline_color", new Color(0.38f, 0.09f, 0.02f, 1f));
        sigil.AddThemeConstantOverride("outline_size", 8);
        return sigil;
    }

    private static void FlashRelicIcon(NEventOptionButton button)
    {
        TextureRect? icon = button.GetNodeOrNull<TextureRect>("%RelicIcon");
        if (icon == null)
        {
            return;
        }

        Tween tween = icon.CreateTween().SetParallel();
        tween.TweenProperty(icon, "scale", Vector2.One * 1.25f, 0.16f)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);
        tween.TweenProperty(icon, "modulate", new Color(1f, 0.88f, 0.48f, 1f), 0.08f);
        tween.TweenProperty(icon, "scale", Vector2.One, 0.18f).SetDelay(0.16f);
        tween.TweenProperty(icon, "modulate", Colors.White, 0.24f).SetDelay(0.12f);
    }

    private static void FlashRelicIconRed(NEventOptionButton button)
    {
        TextureRect? icon = button.GetNodeOrNull<TextureRect>("%RelicIcon");
        if (icon == null)
        {
            return;
        }

        Tween tween = icon.CreateTween().SetParallel();
        tween.TweenProperty(icon, "scale", Vector2.One * 1.12f, 0.10f)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.TweenProperty(icon, "modulate", new Color(1f, 0.32f, 0.28f, 1f), 0.08f);
        tween.TweenProperty(icon, "scale", Vector2.One, 0.14f).SetDelay(0.10f);
        tween.TweenProperty(icon, "modulate", Colors.White, 0.18f).SetDelay(0.12f);
    }

    private static void FlashRelicIconAscension(NEventOptionButton button)
    {
        TextureRect? icon = button.GetNodeOrNull<TextureRect>("%RelicIcon");
        if (icon == null)
        {
            return;
        }

        Tween tween = icon.CreateTween().SetParallel();
        tween.TweenProperty(icon, "scale", Vector2.One * 1.22f, 0.14f)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);
        tween.TweenProperty(icon, "modulate", new Color(1f, 0.9f, 0.44f, 1f), 0.10f);
        tween.TweenProperty(icon, "scale", Vector2.One, 0.18f).SetDelay(0.14f);
        tween.TweenProperty(icon, "modulate", Colors.White, 0.22f).SetDelay(0.14f);
    }
}
