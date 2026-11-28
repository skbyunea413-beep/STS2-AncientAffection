using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.TestSupport;

namespace AncientAffection;

internal static class AncientWaifusCompat
{
    private const ulong TouchBubbleCooldownMsec = 850;
    private const ulong TouchAffectionCooldownMsec = 1800;
    private const int MaxTouchAffectionPerVisit = 2;

    private static readonly MegaCrit.Sts2.Core.Logging.Logger Logger =
        new(MainFile.ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);

    private static readonly FieldInfo? LayoutEventField =
        AccessTools.Field(typeof(NEventLayout), "_event");

    private static readonly FieldInfo? AncientBgContainerField =
        AccessTools.Field(typeof(NAncientEventLayout), "_ancientBgContainer");

    private static readonly FieldInfo? ContentContainerField =
        AccessTools.Field(typeof(NAncientEventLayout), "_contentContainer");

    private static readonly ConditionalWeakTable<AncientEventModel, object> EnteredAncients = new();

    private const float TopHudBarHeight = 72f;

    private static bool _globalTouchHookPatched;
    private static bool _screenContextSubscribed;
    private static Assembly? _waifuAssembly;
    private static MethodInfo? _isWaifuEnabledMethod;
    private static FieldInfo? _activeTouchesField;
    private static FieldInfo? _touchBoxField;
    private static FieldInfo? _touchClickAnimField;
    private static MethodInfo? _handleGlobalInputMethod;

    private static string _currentVisitKey = "";
    private static int _touchAffectionCount;
    private static ulong _lastTouchBubbleMsec;
    private static ulong _lastTouchAffectionMsec;

    public static void Initialize()
    {
        EnsureScreenContextSubscription();
        TryResolveWaifuAssembly();
        EnsureGlobalTouchHookPatched();
    }

    internal static bool IsAnyAncientLayoutForeground() =>
        NEventRoom.Instance?.Layout is NAncientEventLayout layout &&
        IsAncientLayoutForeground(layout);

    internal static bool IsAncientLayoutForeground(NAncientEventLayout? layout)
    {
        try
        {
            if (layout == null ||
                !GodotObject.IsInstanceValid(layout) ||
                !layout.IsInsideTree() ||
                !layout.IsVisibleInTree())
            {
                return false;
            }

            if (NEventRoom.Instance is not { } eventRoom ||
                !GodotObject.IsInstanceValid(eventRoom) ||
                eventRoom.Layout != layout ||
                eventRoom.EmbeddedCombatRoom != null)
            {
                return false;
            }

            if (NGame.Instance?.Transition is { Visible: true })
            {
                return false;
            }

            return ActiveScreenContext.Instance.IsCurrent(eventRoom);
        }
        catch
        {
            return false;
        }
    }

    private static void EnsureScreenContextSubscription()
    {
        if (_screenContextSubscribed)
        {
            return;
        }

        _screenContextSubscribed = true;
        ActiveScreenContext.Instance.Updated += OnActiveScreenUpdated;
    }

    private static void OnActiveScreenUpdated()
    {
        try
        {
            if (!IsAnyAncientLayoutForeground())
            {
                AncientSpeechBubbleVfx.DismissActiveBubble(immediate: true);
            }
        }
        catch
        {
            // Ignore transient disposed-node races on scene transitions.
        }
    }

    public static void PlaySituationReaction(
        AncientEventModel ancient,
        string ancientKey,
        AncientReactionTrigger trigger)
    {
        AncientSpeechBubbleVfx.ShowForAncient(ancientKey, trigger);

        if (!AncientAffectionStore.WaifuIntegrationEnabled ||
            !IsWaifuActiveForAncient(ancientKey) ||
            NEventRoom.Instance?.Layout is not NAncientEventLayout layout ||
            !GodotObject.IsInstanceValid(layout))
        {
            return;
        }

        try
        {
            Node? spineNode = FindSpineSpriteNode(layout);
            if (spineNode != null)
            {
                PlaySpineSituationReaction(spineNode, ancientKey, trigger);
            }

            if (FindWaifuTextureRect(layout) is { } portrait)
            {
                PlayStaticPortraitSituationReaction(portrait, ancientKey, trigger);
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"[WaifuCompat] PlaySituationReaction failed ({ancientKey}, {trigger}): {ex.GetType().Name}: {ex.Message}");
        }
    }

    internal static void OnAncientLayoutEntered(NAncientEventLayout layout)
    {
        try
        {
            if (!GodotObject.IsInstanceValid(layout) ||
                LayoutEventField?.GetValue(layout) is not AncientEventModel ancient ||
                !TryGetAncientKey(ancient, out string ancientKey))
            {
                return;
            }

            _currentVisitKey = ancientKey;
            _touchAffectionCount = 0;
            _lastTouchBubbleMsec = 0;
            _lastTouchAffectionMsec = 0;

            TryResolveWaifuAssembly();
            EnsureScreenContextSubscription();
            EnsureGlobalTouchHookPatched();

            if (!EnteredAncients.TryGetValue(ancient, out _))
            {
                EnteredAncients.Add(ancient, new object());
                ScheduleEnterRoomBubble(layout, ancient, ancientKey);
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"[WaifuCompat] OnAncientLayoutEntered failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static async void ScheduleEnterRoomBubble(
        NAncientEventLayout layout,
        AncientEventModel ancient,
        string ancientKey)
    {
        try
        {
            await Task.Delay(550);
        }
        catch
        {
            return;
        }

        if (TestMode.IsOn || !IsAncientLayoutForeground(layout))
        {
            return;
        }

        AncientSpeechBubbleVfx.ShowForAncient(ancientKey, AncientReactionTrigger.EnterRoom);
    }

    private static void TryResolveWaifuAssembly()
    {
        if (_waifuAssembly != null)
        {
            return;
        }

        _waifuAssembly = AppDomain.CurrentDomain
            .GetAssemblies()
            .FirstOrDefault(asm => string.Equals(asm.GetName().Name, "AncientWaifus", StringComparison.OrdinalIgnoreCase));
        if (_waifuAssembly == null)
        {
            return;
        }

        Type? scannerType = _waifuAssembly.GetType("AncientWaifus.Core.WaifuAssetScanner");
        _isWaifuEnabledMethod = scannerType?.GetMethod("IsWaifuEnabled", BindingFlags.Public | BindingFlags.Static);

        Type? touchHookType = _waifuAssembly.GetType("AncientWaifus.Core.GlobalTouchHook");
        if (touchHookType != null)
        {
            _activeTouchesField = touchHookType.GetField("ActiveTouches", BindingFlags.Public | BindingFlags.Static);
            _handleGlobalInputMethod = touchHookType.GetMethod("HandleGlobalInput", BindingFlags.Public | BindingFlags.Static);
            Type? touchDataType = touchHookType.GetNestedType("TouchData", BindingFlags.Public);
            _touchBoxField = touchDataType?.GetField("Box", BindingFlags.Public | BindingFlags.Instance);
            _touchClickAnimField = touchDataType?.GetField("ClickAnim", BindingFlags.Public | BindingFlags.Instance);
        }

        Logger.Info("[WaifuCompat] Detected AncientWaifus assembly; soft integration active.");
    }

    private static void EnsureGlobalTouchHookPatched()
    {
        if (_globalTouchHookPatched || _handleGlobalInputMethod == null)
        {
            return;
        }

        try
        {
            var harmony = new Harmony($"{MainFile.ModId}.waifu_compat");
            MethodInfo prefix = AccessTools.Method(typeof(AncientWaifusCompat), nameof(GlobalTouchHookPrefix));
            MethodInfo postfix = AccessTools.Method(typeof(AncientWaifusCompat), nameof(GlobalTouchHookPostfix));
            harmony.Patch(_handleGlobalInputMethod, prefix: new HarmonyMethod(prefix), postfix: new HarmonyMethod(postfix));
            _globalTouchHookPatched = true;
            Logger.Info("[WaifuCompat] Hooked AncientWaifus GlobalTouchHook.HandleGlobalInput.");
        }
        catch (Exception ex)
        {
            _globalTouchHookPatched = true;
            Logger.Warn($"[WaifuCompat] Failed to hook GlobalTouchHook: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private sealed class TouchHitState
    {
        public Vector2 GlobalPos { get; init; }
        public string ClickAnim { get; init; } = "";
        public bool IsStaticCg { get; init; }
    }

    private static void GlobalTouchHookPrefix(InputEvent @event, out TouchHitState? __state)
    {
        __state = null;
        try
        {
            if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse ||
                !AncientAffectionStore.WaifuIntegrationEnabled)
            {
                return;
            }

            if (NEventRoom.Instance?.Layout is not NAncientEventLayout activeLayout ||
                !IsAncientLayoutForeground(activeLayout) ||
                mouse.GlobalPosition.Y < TopHudBarHeight ||
                IsOverOptionButtons(activeLayout, mouse.GlobalPosition))
            {
                return;
            }

            (Control? box, string clickAnim) = FindHitActiveTouch(mouse.GlobalPosition, activeLayout);
            if (box != null)
            {
                __state = new TouchHitState
                {
                    GlobalPos = mouse.GlobalPosition,
                    ClickAnim = clickAnim,
                    IsStaticCg = false,
                };
                return;
            }

            if (FindSpineSpriteNode(activeLayout) != null ||
                LayoutEventField?.GetValue(activeLayout) is not AncientEventModel ancient ||
                !TryGetAncientKey(ancient, out string ancientKey) ||
                !IsWaifuActiveForAncient(ancientKey))
            {
                return;
            }

            TextureRect? portrait = FindWaifuTextureRect(activeLayout);
            if (portrait != null && IsInsidePortraitHitZone(portrait, mouse.GlobalPosition))
            {
                __state = new TouchHitState
                {
                    GlobalPos = mouse.GlobalPosition,
                    ClickAnim = "static_cg",
                    IsStaticCg = true,
                };
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"[WaifuCompat] GlobalTouchHookPrefix failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static void GlobalTouchHookPostfix(TouchHitState? __state)
    {
        try
        {
            if (__state == null ||
                !AncientAffectionStore.WaifuIntegrationEnabled ||
                NEventRoom.Instance?.Layout is not NAncientEventLayout layout ||
                !IsAncientLayoutForeground(layout) ||
                LayoutEventField?.GetValue(layout) is not AncientEventModel ancient ||
                !TryGetAncientKey(ancient, out string ancientKey))
            {
                return;
            }

            if (__state.IsStaticCg && FindWaifuTextureRect(layout) is { } portrait)
            {
                PlayPortraitBounce(portrait);
            }

            HandleWaifuTouched(ancientKey, __state.GlobalPos, __state.ClickAnim);
        }
        catch (Exception ex)
        {
            Logger.Warn($"[WaifuCompat] GlobalTouchHookPostfix failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static (Control? Box, string ClickAnim) FindHitActiveTouch(Vector2 globalPos, NAncientEventLayout activeLayout)
    {
        if (_activeTouchesField?.GetValue(null) is not IEnumerable activeTouches ||
            _touchBoxField == null)
        {
            return (null, "");
        }

        foreach (object? entry in activeTouches)
        {
            if (entry == null)
            {
                continue;
            }

            if (_touchBoxField.GetValue(entry) is Control box &&
                GodotObject.IsInstanceValid(box) &&
                box.IsVisibleInTree() &&
                IsDescendantOf(box, activeLayout) &&
                box.GetGlobalRect().HasPoint(globalPos))
            {
                string anim = _touchClickAnimField?.GetValue(entry) as string ?? "";
                return (box, anim);
            }
        }

        return (null, "");
    }

    private static bool IsDescendantOf(Node node, Node ancestor)
    {
        Node? current = node;
        while (current != null && GodotObject.IsInstanceValid(current))
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }

            current = current.GetParentOrNull<Node>();
        }

        return false;
    }

    internal static bool TryGetPortraitBubblePlacement(
        Vector2 viewportSize,
        Vector2? clickGlobalPos,
        out Vector2 bubblePos,
        out DialogueSide bubbleSide,
        out Vector2 emotePos)
    {
        bubblePos = new Vector2(viewportSize.X * 0.63f, viewportSize.Y * 0.24f);
        bubbleSide = DialogueSide.Right;
        emotePos = new Vector2(viewportSize.X * 0.77f, viewportSize.Y * 0.16f);

        try
        {
            if (NEventRoom.Instance?.Layout is not NAncientEventLayout layout ||
                !IsAncientLayoutForeground(layout))
            {
                return false;
            }

            bool contentOnRight = false;
            float openMinX = viewportSize.X * 0.44f;
            float openMaxX = viewportSize.X * 0.94f;
            if (ContentContainerField?.GetValue(layout) is Control contentControl &&
                GodotObject.IsInstanceValid(contentControl))
            {
                Rect2 contentRect = contentControl.GetGlobalRect();
                contentOnRight = contentRect.GetCenter().X > viewportSize.X * 0.50f;
                if (contentOnRight)
                {
                    openMinX = viewportSize.X * 0.06f;
                    openMaxX = Math.Max(viewportSize.X * 0.45f, contentRect.Position.X - 16f);
                }
                else
                {
                    openMinX = Math.Min(viewportSize.X * 0.56f, contentRect.End.X + 16f);
                    openMaxX = viewportSize.X * 0.94f;
                }
            }

            if (TryFindHeadTouchBoxRect(layout, out Rect2 headRect))
            {
                float headCenterX = headRect.GetCenter().X;
                bool headRightSide = headCenterX >= viewportSize.X * 0.48f;
                if (headRightSide && !contentOnRight)
                {
                    bubbleSide = DialogueSide.Right;
                    float bx = Math.Clamp(headRect.Position.X + headRect.Size.X * 0.16f, openMinX + viewportSize.X * 0.06f, viewportSize.X * 0.72f);
                    float by = Math.Clamp(headRect.Position.Y + headRect.Size.Y * 0.36f, TopHudBarHeight + 56f, viewportSize.Y * 0.46f);
                    if (clickGlobalPos is { } click && click.Y > 0f)
                    {
                        by = Mathf.Lerp(by, Math.Clamp(click.Y - 36f, TopHudBarHeight + 52f, viewportSize.Y * 0.48f), 0.25f);
                    }

                    bubblePos = new Vector2(bx, by);
                    float ex = Math.Clamp(headRect.End.X + 16f, openMinX + 48f, viewportSize.X * 0.90f);
                    float ey = Math.Clamp(headRect.Position.Y + 10f, TopHudBarHeight + 48f, viewportSize.Y * 0.36f);
                    emotePos = new Vector2(ex, ey);
                    return true;
                }

                bubbleSide = DialogueSide.Left;
                float lbx = Math.Clamp(headRect.End.X - headRect.Size.X * 0.16f, viewportSize.X * 0.22f, openMaxX - viewportSize.X * 0.06f);
                float lby = Math.Clamp(headRect.Position.Y + headRect.Size.Y * 0.36f, TopHudBarHeight + 56f, viewportSize.Y * 0.46f);
                bubblePos = new Vector2(lbx, lby);
                float lex = Math.Clamp(headRect.Position.X - 16f, viewportSize.X * 0.10f, openMaxX - 48f);
                float ley = Math.Clamp(headRect.Position.Y + 10f, TopHudBarHeight + 48f, viewportSize.Y * 0.36f);
                emotePos = new Vector2(lex, ley);
                return true;
            }

            if (contentOnRight)
            {
                bubbleSide = DialogueSide.Left;
                float bx = Math.Clamp(openMaxX * 0.62f, viewportSize.X * 0.20f, openMaxX - 36f);
                float by = viewportSize.Y * 0.24f;
                if (clickGlobalPos is { } click && click.Y > 0f)
                {
                    by = Mathf.Lerp(by, Math.Clamp(click.Y - 38f, TopHudBarHeight + 52f, viewportSize.Y * 0.46f), 0.30f);
                }

                bubblePos = new Vector2(bx, by);
                emotePos = new Vector2(Math.Max(viewportSize.X * 0.12f, bx - viewportSize.X * 0.12f), Math.Clamp(by - 56f, TopHudBarHeight + 48f, viewportSize.Y * 0.36f));
                return true;
            }

            bubbleSide = DialogueSide.Right;
            float rbx = Math.Clamp(Math.Max(openMinX + viewportSize.X * 0.17f, viewportSize.X * 0.63f), openMinX + 48f, viewportSize.X * 0.72f);
            float rby = viewportSize.Y * 0.24f;
            if (clickGlobalPos is { } clickR && clickR.Y > 0f)
            {
                rby = Mathf.Lerp(rby, Math.Clamp(clickR.Y - 38f, TopHudBarHeight + 52f, viewportSize.Y * 0.46f), 0.30f);
            }

            bubblePos = new Vector2(rbx, rby);
            emotePos = new Vector2(Math.Min(viewportSize.X * 0.86f, rbx + viewportSize.X * 0.12f), Math.Clamp(rby - 56f, TopHudBarHeight + 48f, viewportSize.Y * 0.36f));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryFindHeadTouchBoxRect(NAncientEventLayout activeLayout, out Rect2 headRect)
    {
        headRect = default;
        if (_activeTouchesField?.GetValue(null) is not IEnumerable activeTouches || _touchBoxField == null)
        {
            return false;
        }

        Control? bestBox = null;
        int bestScore = int.MinValue;
        foreach (object? entry in activeTouches)
        {
            if (entry == null ||
                _touchBoxField.GetValue(entry) is not Control box ||
                !GodotObject.IsInstanceValid(box) ||
                !box.IsVisibleInTree() ||
                !IsDescendantOf(box, activeLayout))
            {
                continue;
            }

            Rect2 rect = box.GetGlobalRect();
            if (rect.Size.X <= 4f || rect.Size.Y <= 4f)
            {
                continue;
            }

            string name = box.Name.ToString();
            string anim = _touchClickAnimField?.GetValue(entry) as string ?? "";
            int score = name.Contains("Head", StringComparison.OrdinalIgnoreCase) ||
                        anim.Contains("Head", StringComparison.OrdinalIgnoreCase)
                ? 10000
                : 0;
            score -= (int)rect.Position.Y;

            if (score > bestScore)
            {
                bestScore = score;
                bestBox = box;
                headRect = rect;
            }
        }

        return bestBox != null;
    }

    internal static void HandleWaifuTouched(string ancientKey, Vector2 globalPos, string sourceTag)
    {
        if (!AncientAffectionStore.WaifuIntegrationEnabled)
        {
            return;
        }

        ulong now = Time.GetTicksMsec();
        if (now - _lastTouchBubbleMsec < TouchBubbleCooldownMsec)
        {
            return;
        }

        _lastTouchBubbleMsec = now;

        if (!string.Equals(_currentVisitKey, ancientKey, StringComparison.Ordinal))
        {
            _currentVisitKey = ancientKey;
            _touchAffectionCount = 0;
        }

        AncientSpeechBubbleVfx.ShowForAncient(
            ancientKey,
            AncientReactionTrigger.TouchPet,
            globalPos);

        if (AncientAffectionStore.WaifuTouchAffectionEnabled &&
            !AncientAffectionMultiplayer.IsCurrentRunRealMultiplayer() &&
            _touchAffectionCount < MaxTouchAffectionPerVisit &&
            now - _lastTouchAffectionMsec >= TouchAffectionCooldownMsec)
        {
            _lastTouchAffectionMsec = now;
            _touchAffectionCount++;

            AncientAffectionStore.AffectionChange change = AncientAffectionStore.Increment(ancientKey, 1);
            string title = new LocString("ancients", $"{ancientKey}.title").GetFormattedText();
            AncientAffectionToast.Show(
                title,
                change.Value,
                change.Delta,
                AncientAffectionStore.IsMarried(ancientKey),
                AncientStoryConversations.IsVakuuResistanceMode(ancientKey));
            Logger.Info($"[WaifuCompat] Petting +1 affection: ancient={ancientKey}, source={sourceTag}, visitCount={_touchAffectionCount}/{MaxTouchAffectionPerVisit}, value={change.Value}.");
        }
    }

    private static bool IsWaifuActiveForAncient(string ancientKey)
    {
        TryResolveWaifuAssembly();
        if (_waifuAssembly == null || _isWaifuEnabledMethod == null)
        {
            return false;
        }

        string? waifuName = MapAncientKeyToWaifuName(ancientKey);
        if (string.IsNullOrEmpty(waifuName))
        {
            return false;
        }

        try
        {
            return _isWaifuEnabledMethod.Invoke(null, [waifuName]) is true;
        }
        catch
        {
            return false;
        }
    }

    private static string? MapAncientKeyToWaifuName(string ancientKey) =>
        ancientKey switch
        {
            AncientAffectionStore.NeowKey => "Neow",
            AncientAffectionStore.OrobasKey => "Orobas",
            AncientAffectionStore.NonupeipeKey => "Nonupeipe",
            AncientAffectionStore.PaelKey => "Pael",
            AncientAffectionStore.DarvKey => "Darv",
            AncientAffectionStore.TezcataraKey => "Tezcatara",
            AncientAffectionStore.VakuuKey => "Vakuu",
            AncientAffectionStore.TanxKey => "Tanx",
            _ => null,
        };

    private static Node? FindSpineSpriteNode(NAncientEventLayout layout)
    {
        if (AncientBgContainerField?.GetValue(layout) is not Node bgContainer || !GodotObject.IsInstanceValid(bgContainer))
        {
            return null;
        }

        return FindNodeRecursive(bgContainer, node => node.GetClass() == "SpineSprite" || node.Name == "SpineSprite");
    }

    private static TextureRect? FindWaifuTextureRect(NAncientEventLayout layout)
    {
        if (AncientBgContainerField?.GetValue(layout) is not Node bgContainer || !GodotObject.IsInstanceValid(bgContainer))
        {
            return null;
        }

        TextureRect? tagged = FindNodeRecursive(bgContainer, node =>
            node is TextureRect rect &&
            rect.IsVisibleInTree() &&
            rect.Texture?.ResourcePath is { } path &&
            path.Contains("waifu_assets", StringComparison.OrdinalIgnoreCase)) as TextureRect;

        if (tagged != null)
        {
            return tagged;
        }

        // Fallback to largest visible TextureRect inside background container.
        TextureRect? largest = null;
        float bestArea = 0f;
        VisitRecursive(bgContainer, node =>
        {
            if (node is TextureRect rect && rect.IsVisibleInTree() && rect.Texture != null)
            {
                Vector2 size = rect.GetGlobalRect().Size;
                float area = size.X * size.Y;
                if (area > bestArea)
                {
                    bestArea = area;
                    largest = rect;
                }
            }
        });
        return largest;
    }

    private static Node? FindNodeRecursive(Node root, Func<Node, bool> predicate)
    {
        if (predicate(root))
        {
            return root;
        }

        foreach (Node child in root.GetChildren())
        {
            if (FindNodeRecursive(child, predicate) is { } match)
            {
                return match;
            }
        }

        return null;
    }

    private static void VisitRecursive(Node root, Action<Node> visitor)
    {
        visitor(root);
        foreach (Node child in root.GetChildren())
        {
            VisitRecursive(child, visitor);
        }
    }

    private static void PlaySpineSituationReaction(Node spineNode, string ancientKey, AncientReactionTrigger trigger)
    {
        var megaSprite = new MegaSprite(Variant.From((GodotObject)spineNode));
        MegaAnimationState animState = megaSprite.GetAnimationState();

        if (trigger == AncientReactionTrigger.RedChoice && ancientKey == AncientAffectionStore.OrobasKey)
        {
            animState.SetAnimation("Cry", loop: false, trackId: 1);
            ClearSpineTrackAfterDelay(spineNode, trackId: 1, delayMs: 1400);
            return;
        }

        if (trigger is AncientReactionTrigger.Gift or AncientReactionTrigger.Proposal or AncientReactionTrigger.MarriageBond or AncientReactionTrigger.Affection)
        {
            string anim = ancientKey == AncientAffectionStore.TezcataraKey && trigger == AncientReactionTrigger.Proposal
                ? "Touch_Rod"
                : "Touch_Head_Start";
            animState.SetAnimation(anim, loop: false, trackId: 1);
            ClearSpineTrackAfterDelay(spineNode, trackId: 1, delayMs: 900);
        }
    }

    private static async void ClearSpineTrackAfterDelay(Node spineNode, int trackId, int delayMs)
    {
        try
        {
            await Task.Delay(delayMs);
        }
        catch
        {
            return;
        }

        if (!GodotObject.IsInstanceValid(spineNode) || !spineNode.IsInsideTree())
        {
            return;
        }

        try
        {
            var megaSprite = new MegaSprite(Variant.From((GodotObject)spineNode));
            megaSprite.GetAnimationState().AddEmptyAnimation(trackId);
        }
        catch
        {
            // Ignore animation state teardown on room exit.
        }
    }

    private static void PlayStaticPortraitSituationReaction(TextureRect portrait, string ancientKey, AncientReactionTrigger trigger)
    {
        if (trigger == AncientReactionTrigger.RedChoice)
        {
            if (ancientKey == AncientAffectionStore.VakuuKey)
            {
                const string vakuuAngryPath = "res://waifu_assets/vakuu/images/ancients/vakuu_angry.png";
                if (ResourceLoader.Exists(vakuuAngryPath) &&
                    ResourceLoader.Load<Texture2D>(vakuuAngryPath) is { } angryTex)
                {
                    portrait.Texture = angryTex;
                }
            }

            PlayPortraitShake(portrait);
            return;
        }

        if (trigger is AncientReactionTrigger.Gift or AncientReactionTrigger.Proposal or AncientReactionTrigger.MarriageBond or AncientReactionTrigger.Affection)
        {
            PlayPortraitBounce(portrait);
        }
    }

    internal static void PlayPortraitBounce(Control portrait)
    {
        if (!GodotObject.IsInstanceValid(portrait))
        {
            return;
        }

        portrait.PivotOffset = portrait.Size * 0.5f;
        Tween tween = portrait.CreateTween();
        tween.TweenProperty(portrait, "scale", new Vector2(1.035f, 0.968f), 0.08).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        tween.TweenProperty(portrait, "scale", new Vector2(0.99f, 1.02f), 0.10).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Sine);
        tween.TweenProperty(portrait, "scale", Vector2.One, 0.14).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Elastic);
    }

    private static void PlayPortraitShake(Control portrait)
    {
        if (!GodotObject.IsInstanceValid(portrait))
        {
            return;
        }

        Vector2 basePos = portrait.Position;
        Tween tween = portrait.CreateTween();
        tween.TweenProperty(portrait, "position", basePos + new Vector2(-8f, 0f), 0.05);
        tween.TweenProperty(portrait, "position", basePos + new Vector2(8f, 0f), 0.06);
        tween.TweenProperty(portrait, "position", basePos + new Vector2(-4f, 0f), 0.05);
        tween.TweenProperty(portrait, "position", basePos, 0.05);
    }

    private static bool TryGetAncientKey(AncientEventModel ancient, out string ancientKey)
    {
        ancientKey = ancient switch
        {
            Neow => AncientAffectionStore.NeowKey,
            Orobas => AncientAffectionStore.OrobasKey,
            Nonupeipe => AncientAffectionStore.NonupeipeKey,
            Pael => AncientAffectionStore.PaelKey,
            Darv => AncientAffectionStore.DarvKey,
            Tezcatara => AncientAffectionStore.TezcataraKey,
            Vakuu => AncientAffectionStore.VakuuKey,
            Tanx => AncientAffectionStore.TanxKey,
            _ => "",
        };
        return ancientKey.Length > 0;
    }

    private static bool IsInsidePortraitHitZone(TextureRect portrait, Vector2 globalPos)
    {
        Rect2 rect = portrait.GetGlobalRect();
        if (!rect.HasPoint(globalPos))
        {
            return false;
        }

        if (NEventRoom.Instance?.Layout is NAncientEventLayout layout &&
            ContentContainerField?.GetValue(layout) is Control contentControl &&
            GodotObject.IsInstanceValid(contentControl) &&
            contentControl.GetGlobalRect().HasPoint(globalPos))
        {
            return false;
        }

        // Static CG backgrounds often fill 1920x1080 while the character occupies the area clear of _contentContainer.
        return globalPos.X >= rect.Position.X + rect.Size.X * 0.04f &&
               globalPos.X <= rect.End.X - rect.Size.X * 0.04f &&
               globalPos.Y >= rect.Position.Y + rect.Size.Y * 0.06f &&
               globalPos.Y <= rect.End.Y - rect.Size.Y * 0.06f;
    }

    private static bool IsOverOptionButtons(NAncientEventLayout layout, Vector2 globalPos)
    {
        foreach (NEventOptionButton button in layout.OptionButtons)
        {
            if (GodotObject.IsInstanceValid(button) &&
                button.IsVisibleInTree() &&
                button.GetGlobalRect().HasPoint(globalPos))
            {
                return true;
            }
        }

        return false;
    }

    [HarmonyPatch(typeof(NAncientEventLayout), "InitializeVisuals")]
    private static class AncientLayoutInitializeVisualsPatch
    {
        private static void Postfix(NAncientEventLayout __instance) =>
            OnAncientLayoutEntered(__instance);
    }

    [HarmonyPatch(typeof(NAncientEventLayout), "_ExitTree")]
    private static class AncientLayoutExitTreePatch
    {
        private static void Postfix()
        {
            try
            {
                AncientSpeechBubbleVfx.DismissActiveBubble(immediate: true);
                _currentVisitKey = "";
                _touchAffectionCount = 0;
            }
            catch
            {
                _currentVisitKey = "";
                _touchAffectionCount = 0;
            }
        }
    }
}
