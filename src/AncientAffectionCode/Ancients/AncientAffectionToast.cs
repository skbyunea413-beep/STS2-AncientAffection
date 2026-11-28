using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace AncientAffection;

internal static class AncientAffectionToast
{
    private static readonly string HeartTexturePath = $"{MainFile.ResPath}/images/ui/ancient_affection_heart.webp";
    private static readonly string RingTexturePath = $"{MainFile.ResPath}/images/relics/marriage_ring.webp";

    private static Texture2D? _heartTexture;
    private static Texture2D? _ringTexture;
    private static CanvasLayer? _layer;
    private static Control? _host;
    private static Label? _valueLabel;
    private static Label? _deltaLabel;
    private static TextureRect? _heartRect;
    private static TextureRect? _ringRect;
    private static Tween? _tween;
    private static Godot.Timer? _watchdogTimer;
    private static bool _isFadingOut;

    public static void ShowPersistent(string ancientName, int value, bool isMarried = false, bool isResistance = false)
    {
        EnsureHud(ancientName, value, isMarried, isResistance);
        if (_host == null || !GodotObject.IsInstanceValid(_host))
        {
            return;
        }

        _tween?.Kill();
        _isFadingOut = false;
        _host.Modulate = new Color(1f, 1f, 1f, _host.Modulate.A);
        _tween = _host.CreateTween();
        _tween.TweenProperty(_host, "modulate:a", 1f, 0.22f);
    }

    public static void Show(string ancientName, int value, int delta, bool isMarried = false, bool isResistance = false)
    {
        EnsureHud(ancientName, value, isMarried, isResistance);
        if (_layer == null || _host == null || _valueLabel == null || _deltaLabel == null ||
            !GodotObject.IsInstanceValid(_layer) || !GodotObject.IsInstanceValid(_host))
        {
            return;
        }

        _valueLabel.Text = FormatValue(value, isMarried);
        UpdateValueStyle(isMarried);
        UpdateRingDecoration(isMarried);
        UpdateHeartDecoration(isResistance);
        string statLabel = FormatStatLabel(ancientName, isResistance);
        _deltaLabel.Text = $"{statLabel} {(delta >= 0 ? "+" : "")}{delta}";
        Color deltaColor = delta >= 0
            ? (isResistance ? new Color(1f, 0.56f, 0.34f, 1f) : new Color(1f, 0.88f, 0.42f, 1f))
            : new Color(1f, 0.36f, 0.32f, 1f);
        _deltaLabel.AddThemeColorOverride("font_color", deltaColor);

        _tween?.Kill();
        _isFadingOut = false;
        _host.Modulate = Colors.White;
        _tween = _host.CreateTween();
        _tween.TweenProperty(_host, "scale", Vector2.One * 1.05f, 0.10f);
        _tween.TweenProperty(_host, "scale", Vector2.One, 0.14f);
        _tween.TweenInterval(1.05f);
        _tween.TweenProperty(_host, "modulate:a", 0f, 0.34f);
        _tween.TweenCallback(Callable.From(ClearHud));
    }

    private static void EnsureHud(string ancientName, int value, bool isMarried = false, bool isResistance = false)
    {
        if (NGame.Instance is not Node root || !GodotObject.IsInstanceValid(root))
        {
            return;
        }

        if (_layer != null && GodotObject.IsInstanceValid(_layer) &&
            _host != null && GodotObject.IsInstanceValid(_host) &&
            _valueLabel != null && GodotObject.IsInstanceValid(_valueLabel) &&
            _deltaLabel != null && GodotObject.IsInstanceValid(_deltaLabel))
        {
            _valueLabel.Text = FormatValue(value, isMarried);
            UpdateValueStyle(isMarried);
            UpdateRingDecoration(isMarried);
            UpdateHeartDecoration(isResistance);
            _deltaLabel.Text = FormatStatLabel(ancientName, isResistance);
            _deltaLabel.AddThemeColorOverride("font_color", isResistance
                ? new Color(1f, 0.56f, 0.34f, 1f)
                : new Color(1f, 0.88f, 0.42f, 1f));
            return;
        }

        ClearHud();

        _layer = new CanvasLayer
        {
            Layer = 140,
            Name = "AncientAffectionToast",
        };

        _watchdogTimer = new Godot.Timer
        {
            WaitTime = 0.35,
            Autostart = true,
        };
        _watchdogTimer.Connect(Godot.Timer.SignalName.Timeout, Callable.From(FadeOutIfNotAncientEvent));

        _host = new Control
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

            _heartRect = CreateHeartTextureRect(texture);
            UpdateHeartDecoration(isResistance);
            heartBox.AddChild(_heartRect);
        }

        var fallbackPanel = new PanelContainer
        {
            Visible = texture == null,
            CustomMinimumSize = new Vector2(88f, 72f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        fallbackPanel.AddThemeStyleboxOverride("panel", CreatePanelStyle());
        heartBox.AddChild(fallbackPanel);

        Texture2D? ringTexture = GetRingTexture();
        if (ringTexture != null)
        {
            _ringRect = CreateRingTextureRect(ringTexture);
            heartBox.AddChild(_ringRect);
        }

        _valueLabel = new Label
        {
            Text = FormatValue(value, isMarried),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 5,
        };
        _valueLabel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _valueLabel.AddThemeColorOverride("font_color", new Color(1f, 0.96f, 0.82f, 1f));
        _valueLabel.AddThemeColorOverride("font_outline_color", new Color(0.22f, 0.03f, 0.08f, 1f));
        UpdateValueStyle(isMarried);
        UpdateRingDecoration(isMarried);
        heartBox.AddChild(_valueLabel);

        _deltaLabel = new Label
        {
            Text = FormatStatLabel(ancientName, isResistance),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetLeft = 92f,
            OffsetTop = 19f,
        };
        _deltaLabel.AddThemeFontSizeOverride("font_size", 24);
        _deltaLabel.AddThemeColorOverride("font_color", isResistance
            ? new Color(1f, 0.56f, 0.34f, 1f)
            : new Color(1f, 0.88f, 0.42f, 1f));
        _deltaLabel.AddThemeColorOverride("font_outline_color", new Color(0.12f, 0.035f, 0.06f, 1f));
        _deltaLabel.AddThemeConstantOverride("outline_size", 8);

        root.AddChild(_layer);
        _layer.AddChild(_watchdogTimer);
        _layer.AddChild(_host);
        _host.AddChild(heartBox);
        _host.AddChild(_deltaLabel);

        _host.Modulate = new Color(1f, 1f, 1f, 0f);
        _host.Scale = Vector2.One;
        _host.Position += new Vector2(18f, 0f);
        _isFadingOut = false;

        _tween = _host.CreateTween();
        _tween.TweenProperty(_host, "modulate:a", 1f, 0.22f);
        _tween.Parallel().TweenProperty(_host, "position:x", _host.Position.X - 18f, 0.26f);
    }

    private static void FadeOutIfNotAncientEvent()
    {
        if (_layer == null || _host == null ||
            !GodotObject.IsInstanceValid(_layer) ||
            !GodotObject.IsInstanceValid(_host) ||
            _isFadingOut)
        {
            return;
        }

        if (NEventRoom.Instance?.Layout is NAncientEventLayout)
        {
            return;
        }

        _isFadingOut = true;
        _tween?.Kill();
        _tween = _host.CreateTween();
        _tween.TweenProperty(_host, "modulate:a", 0f, 0.30f);
        _tween.TweenCallback(Callable.From(ClearHud));
    }

    private static void ClearHud()
    {
        _tween?.Kill();
        _tween = null;
        _watchdogTimer = null;
        _isFadingOut = false;
        if (_layer != null && GodotObject.IsInstanceValid(_layer))
        {
            _layer.QueueFree();
        }

        _layer = null;
        _host = null;
        _valueLabel = null;
        _deltaLabel = null;
        _heartRect = null;
        _ringRect = null;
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
            ZIndex = 1,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

    private static TextureRect CreateRingTextureRect(Texture2D texture) =>
        new()
        {
            Texture = texture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(34f, 34f),
            OffsetRight = 34f,
            OffsetBottom = 34f,
            Position = new Vector2(55f, 49f),
            Rotation = -0.18f,
            ZIndex = 4,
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

    private static Texture2D? GetRingTexture()
    {
        if (_ringTexture != null)
        {
            return _ringTexture;
        }

        if (ResourceLoader.Exists(RingTexturePath))
        {
            _ringTexture = ResourceLoader.Load<Texture2D>(RingTexturePath);
        }

        return _ringTexture;
    }

    private static void UpdateValueStyle(bool isMarried)
    {
        if (_valueLabel == null || !GodotObject.IsInstanceValid(_valueLabel))
        {
            return;
        }

        _valueLabel.AddThemeFontSizeOverride("font_size", isMarried ? 36 : 22);
        _valueLabel.AddThemeConstantOverride("outline_size", isMarried ? 9 : 8);
    }

    private static void UpdateRingDecoration(bool isMarried)
    {
        if (_ringRect == null || !GodotObject.IsInstanceValid(_ringRect))
        {
            return;
        }

        _ringRect.Visible = isMarried;
    }

    private static void UpdateHeartDecoration(bool isResistance)
    {
        if (_heartRect == null || !GodotObject.IsInstanceValid(_heartRect))
        {
            return;
        }

        _heartRect.Modulate = isResistance
            ? new Color(0.88f, 0.24f, 0.20f, 1f)
            : Colors.White;
    }

    private static string FormatStatLabel(string ancientName, bool isResistance) =>
        isResistance ? $"{ancientName} {AncientStoryConversations.GetResistanceWord()}" : ancientName;

    private static string FormatValue(int value, bool isMarried) =>
        isMarried ? "∞" : $"{value}/{AncientAffectionStore.MaxAffection}";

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
