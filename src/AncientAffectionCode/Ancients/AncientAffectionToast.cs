using Godot;
using MegaCrit.Sts2.Core.Nodes;

namespace AncientAffection;

internal static class AncientAffectionToast
{
    private static readonly string HeartTexturePath = $"{MainFile.ResPath}/images/ui/ancient_affection_heart.webp";

    private static Texture2D? _heartTexture;

    public static void Show(string ancientName, int value, int delta)
    {
        if (NGame.Instance is not Node root || !GodotObject.IsInstanceValid(root))
        {
            return;
        }

        var layer = new CanvasLayer
        {
            Layer = 140,
            Name = "AncientAffectionToast",
        };

        var host = new Control
        {
            AnchorLeft = 1f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 0f,
            OffsetLeft = -284f,
            OffsetTop = 96f,
            OffsetRight = -24f,
            OffsetBottom = 184f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        var heartBox = new Control
        {
            OffsetRight = 88f,
            OffsetBottom = 88f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        Texture2D? texture = GetHeartTexture();
        if (texture != null)
        {
            var shadow = CreateHeartTextureRect(texture);
            shadow.Modulate = new Color(0f, 0f, 0f, 0.32f);
            shadow.Position = new Vector2(5f, 7f);
            heartBox.AddChild(shadow);

            heartBox.AddChild(CreateHeartTextureRect(texture));
        }

        var fallbackPanel = new PanelContainer
        {
            Visible = texture == null,
            CustomMinimumSize = new Vector2(88f, 72f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        fallbackPanel.AddThemeStyleboxOverride("panel", CreatePanelStyle());
        heartBox.AddChild(fallbackPanel);

        var valueLabel = new Label
        {
            Text = $"{value}/{AncientAffectionStore.MaxAffection}",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        valueLabel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        valueLabel.AddThemeFontSizeOverride("font_size", 22);
        valueLabel.AddThemeColorOverride("font_color", new Color(1f, 0.96f, 0.82f, 1f));
        valueLabel.AddThemeColorOverride("font_outline_color", new Color(0.22f, 0.03f, 0.08f, 1f));
        valueLabel.AddThemeConstantOverride("outline_size", 8);
        heartBox.AddChild(valueLabel);

        var deltaLabel = new Label
        {
            Text = $"{ancientName} +{delta}",
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetLeft = 92f,
            OffsetTop = 19f,
        };
        deltaLabel.AddThemeFontSizeOverride("font_size", 24);
        deltaLabel.AddThemeColorOverride("font_color", new Color(1f, 0.88f, 0.42f, 1f));
        deltaLabel.AddThemeColorOverride("font_outline_color", new Color(0.12f, 0.035f, 0.06f, 1f));
        deltaLabel.AddThemeConstantOverride("outline_size", 8);

        root.AddChild(layer);
        layer.AddChild(host);
        host.AddChild(heartBox);
        host.AddChild(deltaLabel);

        host.Modulate = new Color(1f, 1f, 1f, 0f);
        host.Position += new Vector2(18f, 0f);

        Tween tween = layer.CreateTween();
        tween.TweenProperty(host, "modulate:a", 1f, 0.18f);
        tween.Parallel().TweenProperty(host, "position:x", host.Position.X - 18f, 0.24f);
        tween.TweenInterval(1.15f);
        tween.TweenProperty(host, "modulate:a", 0f, 0.32f);
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(layer))
            {
                layer.QueueFree();
            }
        }));
    }

    private static TextureRect CreateHeartTextureRect(Texture2D texture) =>
        new()
        {
            Texture = texture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(84f, 84f),
            OffsetRight = 84f,
            OffsetBottom = 84f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

    private static Texture2D? GetHeartTexture()
    {
        if (_heartTexture != null)
        {
            return _heartTexture;
        }

        if (ResourceLoader.Exists(HeartTexturePath))
        {
            _heartTexture = ResourceLoader.Load<Texture2D>(HeartTexturePath);
        }

        return _heartTexture;
    }

    private static StyleBoxFlat CreatePanelStyle() =>
        new()
        {
            BgColor = new Color(0.12f, 0.055f, 0.12f, 0.9f),
            BorderColor = new Color(0.86f, 0.63f, 0.22f, 0.95f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomRight = 8,
            CornerRadiusBottomLeft = 8,
            ContentMarginLeft = 24f,
            ContentMarginTop = 12f,
            ContentMarginRight = 24f,
            ContentMarginBottom = 12f,
        };
}
