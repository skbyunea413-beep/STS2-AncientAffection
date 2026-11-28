using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;

namespace AncientAffection;

internal static class AncientAffectionRelicTransformVfx
{
    public static void Show(RelicModel fromRelic, RelicModel toRelic)
    {
        ShowInternal(fromRelic, toRelic, ominous: false);
    }

    public static void ShowOminous(RelicModel relic)
    {
        ShowInternal(relic, relic, ominous: true);
    }

    private static void ShowInternal(RelicModel fromRelic, RelicModel toRelic, bool ominous)
    {
        if (NGame.Instance is not Node root || !GodotObject.IsInstanceValid(root))
        {
            return;
        }

        var layer = new CanvasLayer
        {
            Layer = 145,
            Name = "AncientAffectionRelicTransformVfx",
        };

        var host = new Control
        {
            AnchorLeft = 0.5f,
            AnchorTop = 0.5f,
            AnchorRight = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = -276f,
            OffsetTop = -86f,
            OffsetRight = 276f,
            OffsetBottom = 86f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = new Color(1f, 1f, 1f, 0f),
        };

        Color fromBackground = ominous ? new Color(0.08f, 0.04f, 0.05f, 0.96f) : new Color(0.32f, 0.24f, 0.32f, 0.92f);
        Color toBackground = ominous ? new Color(0.22f, 0.02f, 0.04f, 0.98f) : new Color(0.42f, 0.22f, 0.36f, 0.95f);
        Color accent = ominous ? new Color(0.92f, 0.05f, 0.04f, 1f) : new Color(1f, 0.74f, 0.36f, 1f);
        Color panelBorder = ominous ? new Color(0.86f, 0.02f, 0.03f, 0.92f) : new Color(1f, 0.73f, 0.34f, 0.88f);

        Control fromPanel = CreateRelicPanel(fromRelic, fromBackground, panelBorder);
        fromPanel.Position = new Vector2(20f, 18f);

        Control toPanel = CreateRelicPanel(toRelic, toBackground, panelBorder);
        toPanel.Position = new Vector2(352f, 18f);
        toPanel.Scale = Vector2.One * 0.72f;
        toPanel.Modulate = ominous ? new Color(1f, 0.35f, 0.35f, 0f) : new Color(1f, 0.92f, 0.68f, 0f);

        var arrow = new Label
        {
            Text = ominous ? "!" : ">",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Position = new Vector2(248f, 46f),
            Size = new Vector2(54f, 54f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Scale = Vector2.One * 1.6f,
        };
        arrow.AddThemeFontSizeOverride("font_size", 34);
        arrow.AddThemeColorOverride("font_color", accent);
        arrow.AddThemeColorOverride("font_outline_color", ominous ? Colors.Black : new Color(0.12f, 0.03f, 0.08f, 1f));
        arrow.AddThemeConstantOverride("outline_size", 8);

        root.AddChild(layer);
        layer.AddChild(host);
        host.AddChild(CreateFlashBand(ominous));
        host.AddChild(fromPanel);
        host.AddChild(arrow);
        host.AddChild(toPanel);
        AddSparks(host, ominous);

        Tween tween = layer.CreateTween().SetParallel();
        tween.TweenProperty(host, "modulate:a", 1f, 0.12f);
        tween.TweenProperty(fromPanel, "modulate:a", 0.16f, 0.42f).SetDelay(0.22f);
        tween.TweenProperty(fromPanel, "position:x", -22f, 0.42f).SetDelay(0.22f);
        tween.TweenProperty(fromPanel, "scale", Vector2.One * 0.78f, 0.42f).SetDelay(0.22f);
        tween.TweenProperty(arrow, "scale", Vector2.One * 2.35f, 0.18f).SetDelay(0.26f);
        tween.TweenProperty(arrow, "modulate:a", 0.15f, 0.38f).SetDelay(0.42f);
        tween.TweenProperty(toPanel, "modulate:a", 1f, 0.25f).SetDelay(0.34f);
        tween.TweenProperty(toPanel, "scale", Vector2.One * 1.08f, 0.25f).SetDelay(0.34f).SetTrans(Tween.TransitionType.Back);
        tween.TweenProperty(toPanel, "scale", Vector2.One, 0.16f).SetDelay(0.61f);
        tween.TweenProperty(host, "modulate:a", 0f, 0.28f).SetDelay(1.28f);
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(layer))
            {
                layer.QueueFree();
            }
        })).SetDelay(1.58f);
    }

    private static Control CreateRelicPanel(RelicModel relic, Color background, Color border)
    {
        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(180f, 126f),
            Size = new Vector2(180f, 126f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        panel.AddThemeStyleboxOverride("panel", CreatePanelStyle(background, border));

        var box = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        panel.AddChild(box);

        Texture2D? texture = LoadTexture(relic);
        if (texture != null)
        {
            box.AddChild(new TextureRect
            {
                Texture = texture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(62f, 62f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
        }

        var label = new Label
        {
            Text = relic.Title.GetFormattedText(),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(150f, 42f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", 16);
        label.AddThemeColorOverride("font_color", new Color(1f, 0.96f, 0.82f, 1f));
        label.AddThemeColorOverride("font_outline_color", new Color(0.12f, 0.03f, 0.08f, 1f));
        label.AddThemeConstantOverride("outline_size", 5);
        box.AddChild(label);

        return panel;
    }

    private static Control CreateFlashBand(bool ominous)
    {
        var band = new ColorRect
        {
            Color = ominous ? new Color(0.8f, 0f, 0.02f, 0.26f) : new Color(1f, 0.75f, 0.36f, 0.2f),
            Position = new Vector2(190f, 22f),
            Size = new Vector2(172f, 112f),
            Rotation = -0.22f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        return band;
    }

    private static void AddSparks(Control host, bool ominous)
    {
        for (int i = 0; i < 10; i++)
        {
            float x = 238f + (i % 5) * 18f;
            float y = 34f + (i / 5) * 54f;
            var spark = new ColorRect
            {
                Color = ominous ? new Color(0.95f, 0.04f, 0.03f, 0.78f) : new Color(1f, 0.82f, 0.38f, 0.72f),
                Position = new Vector2(x, y),
                Size = new Vector2(5f, 18f),
                Rotation = -0.65f + i * 0.14f,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            host.AddChild(spark);

            Tween tween = spark.CreateTween();
            tween.TweenProperty(spark, "position:y", y - 24f - i, 0.42f).SetDelay(0.18f + i * 0.025f);
            tween.Parallel().TweenProperty(spark, "modulate:a", 0f, 0.42f).SetDelay(0.18f + i * 0.025f);
        }
    }

    private static Texture2D? LoadTexture(RelicModel relic)
    {
        string path = relic.IconPath;
        return !string.IsNullOrWhiteSpace(path) && ResourceLoader.Exists(path)
            ? ResourceLoader.Load<Texture2D>(path)
            : null;
    }

    private static StyleBoxFlat CreatePanelStyle(Color background, Color border) =>
        new()
        {
            BgColor = background,
            BorderColor = border,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomRight = 8,
            CornerRadiusBottomLeft = 8,
            ContentMarginLeft = 12f,
            ContentMarginTop = 10f,
            ContentMarginRight = 12f,
            ContentMarginBottom = 10f,
        };
}
