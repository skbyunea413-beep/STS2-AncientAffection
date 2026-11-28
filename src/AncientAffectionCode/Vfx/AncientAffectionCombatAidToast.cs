using Godot;
using MegaCrit.Sts2.Core.Nodes;

namespace AncientAffection;

internal static class AncientAffectionCombatAidToast
{
    private static readonly string IconPath = $"{MainFile.ResPath}/images/relics/marriage_ring.webp";

    private static Texture2D? _iconTexture;
    private static CanvasLayer? _layer;
    private static Control? _host;
    private static Tween? _tween;

    public static void Show(string speakerName, string message)
    {
        try
        {
            if (NGame.Instance is not Node root || !GodotObject.IsInstanceValid(root))
            {
                return;
            }

            Clear();

            _layer = new CanvasLayer
            {
                Layer = 155,
                Name = "AncientAffectionCombatAidToast",
            };

            _host = new PanelContainer
            {
                AnchorLeft = 0.5f,
                AnchorTop = 0f,
                AnchorRight = 0.5f,
                AnchorBottom = 0f,
                OffsetLeft = -360f,
                OffsetTop = 82f,
                OffsetRight = 360f,
                OffsetBottom = 154f,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            ((PanelContainer)_host).AddThemeStyleboxOverride("panel", CreatePanelStyle());

            var row = new HBoxContainer
            {
                Alignment = BoxContainer.AlignmentMode.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            row.AddThemeConstantOverride("separation", 14);

            Texture2D? iconTexture = GetIconTexture();
            if (iconTexture != null)
            {
                row.AddChild(new TextureRect
                {
                    Texture = iconTexture,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    CustomMinimumSize = new Vector2(52f, 52f),
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                });
            }

            var label = new Label
            {
                Text = $"{speakerName}: {message}",
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new Vector2(590f, 52f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            label.AddThemeFontSizeOverride("font_size", 24);
            label.AddThemeColorOverride("font_color", new Color(0.94f, 0.98f, 1f, 1f));
            label.AddThemeColorOverride("font_outline_color", new Color(0.01f, 0.035f, 0.055f, 1f));
            label.AddThemeConstantOverride("outline_size", 8);
            row.AddChild(label);

            root.AddChild(_layer);
            _layer.AddChild(_host);
            _host.AddChild(row);

            _host.Modulate = new Color(1f, 1f, 1f, 0f);
            _host.Position += new Vector2(0f, -12f);

            _tween = _host.CreateTween();
            _tween.TweenProperty(_host, "modulate:a", 1f, 0.18f);
            _tween.Parallel().TweenProperty(_host, "position:y", _host.Position.Y + 12f, 0.20f);
            _tween.TweenInterval(2.15f);
            _tween.TweenProperty(_host, "modulate:a", 0f, 0.34f);
            _tween.TweenCallback(Callable.From(Clear));
        }
        catch (System.Exception ex)
        {
            GD.PushWarning($"AncientAffection combat aid toast failed: {ex}");
        }
    }

    private static void Clear()
    {
        _tween?.Kill();
        _tween = null;

        if (_layer != null && GodotObject.IsInstanceValid(_layer))
        {
            _layer.QueueFree();
        }

        _layer = null;
        _host = null;
    }

    private static Texture2D? GetIconTexture()
    {
        if (_iconTexture != null)
        {
            return _iconTexture;
        }

        if (ResourceLoader.Exists(IconPath))
        {
            _iconTexture = ResourceLoader.Load<Texture2D>(IconPath);
        }

        return _iconTexture;
    }

    private static StyleBoxFlat CreatePanelStyle() =>
        new()
        {
            BgColor = new Color(0.025f, 0.055f, 0.075f, 0.88f),
            BorderColor = new Color(0.38f, 0.78f, 0.9f, 0.8f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomRight = 8,
            CornerRadiusBottomLeft = 8,
            ContentMarginLeft = 18f,
            ContentMarginTop = 9f,
            ContentMarginRight = 18f,
            ContentMarginBottom = 9f,
        };
}
