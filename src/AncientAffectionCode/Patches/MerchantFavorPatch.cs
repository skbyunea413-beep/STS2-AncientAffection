using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.addons.mega_text;
using Task = System.Threading.Tasks.Task;

namespace AncientAffection;

[HarmonyPatch]
internal static class MerchantFavorPatch
{
    private const string ButtonName = "AncientAffectionMerchantFavorButton";
    private const string HitboxName = "AncientAffectionMerchantFavorHitbox";
    private const string LabelName = "AncientAffectionMerchantFavorLabel";
    private const string OverlayName = "AncientAffectionMerchantFavorOverlay";
    private const string AttemptedMeta = "AncientAffectionMerchantFavorAttempted";
    private const string EnoughGoldMeta = "AncientAffectionMerchantFavorEnoughGold";
    private const string RestartTeaseShownMeta = "AncientAffectionMerchantFavorRestartTeaseShown";
    private const string CurrentSessionAttemptMeta = "AncientAffectionMerchantFavorCurrentSessionAttempt";
    private const string RestartGoldReconciledMeta = "AncientAffectionMerchantFavorRestartGoldReconciled";
    private const string FavorResultSuccess = "success";
    private const string FavorResultFailure = "failure";
    internal const string UiHoverSfx = "event:/sfx/ui/clicks/ui_hover";
    internal const string UiClickSfx = "event:/sfx/ui/clicks/ui_click";
    private const string AncientEventButtonTexturePath = "res://images/packed/common_ui/ancient_event_option_button.png";
    private const string AncientEventButtonOutlinePath = "res://images/packed/common_ui/ancient_event_option_button_outline.png";
    private const string EventButtonTexturePath = "res://images/packed/common_ui/event_button.png";
    private const string EventButtonOutlinePath = "res://images/packed/common_ui/event_button_outline.png";
    private const int BaseFavorCost = 150;
    private const int MinigameAffectionGain = 15;
    private const int FoulPotionAffectionGain = 10;
    private static readonly Dictionary<MerchantEntry, MerchantInventory> MerchantInventories =
        new(ReferenceEqualityComparer.Instance);
    private static readonly System.Reflection.MethodInfo? MerchantDialogueShowRandom =
        AccessTools.Method(typeof(NMerchantDialogue), "ShowRandom");
    private static bool _nextGoldFailureUsesBargainLine;

    private static int FavorCost => BaseFavorCost - GetMerchantTier() * 5;

    [HarmonyPatch(typeof(NMerchantInventory), nameof(NMerchantInventory.Open))]
    [HarmonyPostfix]
    private static void AddFavorButton(NMerchantInventory __instance)
    {
        Callable.From(() =>
        {
            InstallFavorSlot(__instance);
            RefreshAffectionDiscountVisuals(__instance);
        }).CallDeferred();
    }

    [HarmonyPatch(typeof(NMerchantInventory), "Close")]
    [HarmonyPostfix]
    private static void CloseFavorButton(NMerchantInventory __instance)
    {
        if (FindFavorSlotRoot(__instance) is { } root)
        {
            root.Visible = false;
            if (root.GetNodeOrNull<NClickableControl>(HitboxName) is { } hitbox)
            {
                hitbox.SetEnabled(false);
                hitbox.MouseFilter = Control.MouseFilterEnum.Ignore;
                NHoverTipSet.Remove(hitbox);
            }
        }

        if (NGame.Instance is Node gameRoot && gameRoot.GetNodeOrNull<Node>(OverlayName) is { } overlay)
        {
            overlay.QueueFree();
        }
    }

    [HarmonyPatch(typeof(NMerchantInventory), nameof(NMerchantInventory.Initialize))]
    [HarmonyPrefix]
    private static void RememberMerchantInventory(MerchantInventory inventory)
    {
#if STS2_114_API
        if (inventory.IsBlitzShop)
        {
            return;
        }
#endif

        foreach (MerchantEntry entry in inventory.AllEntries)
        {
            MerchantInventories[entry] = inventory;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyMerchantPrice))]
    [HarmonyPostfix]
    private static void ApplyMerchantAffectionDiscount(MerchantEntry entry, ref decimal __result)
    {
        if (!IsOrdinaryMerchandise(entry))
        {
            return;
        }

        if (TryGetBargainPrice(entry, out int bargainPrice))
        {
            __result = Math.Min(__result, bargainPrice);
            return;
        }

        __result *= (100m - GetMerchantTier()) / 100m;
    }


    [HarmonyPatch(typeof(MerchantEntry), nameof(MerchantEntry.InvokePurchaseFailed))]
    [HarmonyPrefix]
    private static void TryOfferMaxAffectionBargain(MerchantEntry __instance, PurchaseStatus status)
    {
        if (status != PurchaseStatus.FailureGold || !IsOrdinaryMerchandise(__instance))
        {
            return;
        }

        _nextGoldFailureUsesBargainLine = TryOfferBargain(__instance);
    }

    [HarmonyPatch(typeof(NMerchantDialogue), nameof(NMerchantDialogue.ShowOnInventoryOpen))]
    [HarmonyPrefix]
    private static bool ShowAffectionWelcome(NMerchantDialogue __instance)
    {
        ShowMerchantDialogue(__instance, $"merchant_favor.speech.welcome.{GetMerchantTier()}");
        return false;
    }

    [HarmonyPatch(typeof(NMerchantDialogue), nameof(NMerchantDialogue.ShowForPurchaseAttempt))]
    [HarmonyPrefix]
    private static bool ShowAffectionPurchaseDialogue(NMerchantDialogue __instance, PurchaseStatus status)
    {
        if (status == PurchaseStatus.Success)
        {
            ShowMerchantDialogue(__instance, $"merchant_favor.speech.purchase.{GetMerchantTier()}");
            return false;
        }

        // Ordinary-item gold failures are spoken from InvokePurchaseFailed so the
        // maximum-affection concession can use its own line.
        if (status != PurchaseStatus.FailureGold)
        {
            return true;
        }

        string key = _nextGoldFailureUsesBargainLine
            ? "merchant_favor.speech.bargain"
            : "merchant_favor.speech.failure_gold";
        _nextGoldFailureUsesBargainLine = false;
        ShowMerchantDialogue(__instance, key);
        return false;
    }

    [HarmonyPatch(typeof(NMerchantRoom), nameof(NMerchantRoom.FoulPotionThrown))]
    [HarmonyPostfix]
    private static void AddFavorForFoulPotion(NMerchantRoom __instance)
    {
        AncientAffectionStore.AffectionChange change =
            AncientAffectionStore.IncrementMerchantAffection(FoulPotionAffectionGain);
        MerchantFavorToast.Show(change.Value, change.Delta);
        if (__instance.Inventory is { } inventory)
        {
            UpdateFavorSlotState(inventory, attempted: false);
        }
    }

    private static void InstallFavorSlot(NMerchantInventory inventoryNode)
    {
        if (!GodotObject.IsInstanceValid(inventoryNode))
        {
            return;
        }

        NMerchantCardRemoval? removalSlot = inventoryNode.GetAllSlots().OfType<NMerchantCardRemoval>().FirstOrDefault();
        if (removalSlot == null || !GodotObject.IsInstanceValid(removalSlot))
        {
            return;
        }

        Node? slotParent = removalSlot.GetParent();
        if (slotParent == null || !GodotObject.IsInstanceValid(slotParent))
        {
            return;
        }

        if (slotParent.GetNodeOrNull<Control>(ButtonName) != null)
        {
            ScheduleFavorSlotAfterOpen(inventoryNode);
            return;
        }

        Control root = CreateFavorSlotNode(inventoryNode, removalSlot);
        slotParent.AddChild(root);
        root.Visible = false;
        ScheduleFavorSlotAfterOpen(inventoryNode);
    }

    private static void ScheduleFavorSlotAfterOpen(NMerchantInventory inventoryNode)
    {
        if (FindFavorSlotRoot(inventoryNode) is { } root)
        {
            root.Visible = false;
        }

        TaskHelper.RunSafely(ShowFavorSlotAfterOpen(inventoryNode));
    }

    private static async Task ShowFavorSlotAfterOpen(NMerchantInventory inventoryNode)
    {
        if (!GodotObject.IsInstanceValid(inventoryNode))
        {
            return;
        }

        SceneTreeTimer timer = inventoryNode.GetTree().CreateTimer(0.72);
        await timer.AwaitSignal(SceneTreeTimer.SignalName.Timeout, inventoryNode);
        if (GodotObject.IsInstanceValid(inventoryNode) && inventoryNode.IsOpen)
        {
            UpdateFavorSlotState(inventoryNode, attempted: false);
        }
    }

    private static Control CreateFavorSlotNode(NMerchantInventory inventoryNode, NMerchantCardRemoval removalSlot)
    {
        var root = new Control
        {
            Name = ButtonName,
            // Keep this under the merchant slot so it follows the shop opening
            // and closing animation instead of remaining on the screen.
            TopLevel = false,
            Size = new Vector2(340f, 54f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            FocusMode = Control.FocusModeEnum.None,
            ZIndex = 15,
        };

        bool hasButtonTexture = TryAddFavorButtonTexture(root);
        Node marginParent = root;
        if (!hasButtonTexture)
        {
            var panel = new PanelContainer
            {
                AnchorLeft = 0f,
                AnchorTop = 0f,
                AnchorRight = 1f,
                AnchorBottom = 1f,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            panel.AddThemeStyleboxOverride("panel", ButtonStyle(new Color(0.075f, 0.058f, 0.045f, 0.94f), 1));
            root.AddChild(panel);
            marginParent = panel;
        }

        var margin = new MarginContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 2,
        };
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_top", 5);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_bottom", 5);
        marginParent.AddChild(margin);

        var label = new Label
        {
            Name = LabelName,
            Text = Loc("merchant_favor.button", ("Cost", FavorCost)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", 19);
        label.AddThemeColorOverride("font_color", new Color(1f, 0.84f, 0.50f, 1f));
        label.AddThemeColorOverride("font_outline_color", new Color(0.07f, 0.04f, 0.025f, 1f));
        label.AddThemeConstantOverride("outline_size", 5);
        margin.AddChild(label);

        var hitbox = new NClickableControl
        {
            Name = HitboxName,
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Stop,
            FocusMode = Control.FocusModeEnum.All,
        };
        hitbox.Connect(Control.SignalName.MouseEntered, Callable.From(() => OnFavorSlotFocused(root, hitbox)));
        hitbox.Connect(Control.SignalName.MouseExited, Callable.From(() => OnFavorSlotUnfocused(root, hitbox)));
        hitbox.Connect(NClickableControl.SignalName.MouseReleased, Callable.From<InputEvent>(input =>
        {
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left })
            {
                SfxCmd.Play(UiClickSfx);
                TaskHelper.RunSafely(StartFavorAttempt(inventoryNode, root));
            }
        }));
        root.AddChild(hitbox);

        return root;
    }

    private static void PositionFavorSlot(Control root)
    {
        if (!GodotObject.IsInstanceValid(root))
        {
            return;
        }

        Vector2 viewport = root.GetViewport().GetVisibleRect().Size;
        root.GlobalPosition = new Vector2(viewport.X * 0.5f - root.Size.X * 0.5f, viewport.Y - 118f);
    }

    private static void OnFavorSlotFocused(Control root, Control tipOwner)
    {
        if (!GodotObject.IsInstanceValid(root) || root.HasMeta(AttemptedMeta) && root.GetMeta(AttemptedMeta).AsBool())
        {
            return;
        }

        SfxCmd.Play(UiHoverSfx);
        root.Scale = new Vector2(1.05f, 1.05f);
        root.Modulate = new Color(1.18f, 1.10f, 0.92f, 1f);
        if (root.GetNodeOrNull<Label>(LabelName) is { } label)
        {
            label.Text = $"{Loc("merchant_favor.button", ("Cost", FavorCost))} !";
            bool enoughGold = !root.HasMeta(EnoughGoldMeta) || root.GetMeta(EnoughGoldMeta).AsBool();
            label.AddThemeColorOverride(
                "font_color",
                enoughGold ? new Color(1f, 0.92f, 0.62f, 1f) : new Color(1f, 0.36f, 0.28f, 1f));
        }

        var title = new LocString("ancients", "merchant_favor.title");
        string description = root.HasMeta(EnoughGoldMeta) && !root.GetMeta(EnoughGoldMeta).AsBool()
            ? $"{Loc("merchant_favor.prompt")}\n{Loc("merchant_favor.button", ("Cost", FavorCost))}"
            : $"{Loc("merchant_favor.prompt")}\n{Loc("merchant_favor.button", ("Cost", FavorCost))}";
        NHoverTipSet? tips = NHoverTipSet.CreateAndShow(tipOwner, new HoverTip(title, description));
        tips?.SetAlignment(tipOwner, HoverTip.GetHoverTipAlignment(tipOwner));
    }

    private static bool TryAddFavorButtonTexture(Control root)
    {
        Texture2D? buttonTexture = GD.Load<Texture2D>(AncientEventButtonTexturePath)
            ?? GD.Load<Texture2D>(EventButtonTexturePath);
        Texture2D? outlineTexture = GD.Load<Texture2D>(AncientEventButtonOutlinePath)
            ?? GD.Load<Texture2D>(EventButtonOutlinePath);
        if (buttonTexture == null)
        {
            return false;
        }

        var image = new NinePatchRect
        {
            Name = "Image",
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Texture = buttonTexture,
            Modulate = new Color(0.56f, 0.46f, 0.38f, 0.96f),
            ZIndex = 0,
        };
        SetFavorButtonPatchMargins(image, 34);
        root.AddChild(image);

        if (outlineTexture != null)
        {
            var outline = new NinePatchRect
            {
                Name = "Outline",
                AnchorLeft = 0f,
                AnchorTop = 0.5f,
                AnchorRight = 1f,
                AnchorBottom = 0.5f,
                OffsetLeft = -12f,
                OffsetTop = -34f,
                OffsetRight = 12f,
                OffsetBottom = 33f,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Texture = outlineTexture,
                Modulate = new Color(1f, 0.82f, 0.42f, 0.48f),
                ZIndex = 1,
            };
            SetFavorButtonPatchMargins(outline, 44);
            root.AddChild(outline);
        }

        return true;
    }

    private static void SetFavorButtonPatchMargins(NinePatchRect rect, int margin)
    {
        rect.PatchMarginLeft = margin;
        rect.PatchMarginTop = margin;
        rect.PatchMarginRight = margin;
        rect.PatchMarginBottom = margin;
    }

    private static void OnFavorSlotUnfocused(Control root, Control tipOwner)
    {
        if (GodotObject.IsInstanceValid(root))
        {
            root.Scale = Vector2.One;
            root.Modulate = Colors.White;
            if (root.GetNodeOrNull<Label>(LabelName) is { } label)
            {
                label.Text = Loc("merchant_favor.button", ("Cost", FavorCost));
                bool enoughGold = !root.HasMeta(EnoughGoldMeta) || root.GetMeta(EnoughGoldMeta).AsBool();
                label.AddThemeColorOverride(
                    "font_color",
                    enoughGold ? new Color(1f, 0.84f, 0.50f, 1f) : new Color(1f, 0.28f, 0.22f, 1f));
            }
        }

        NHoverTipSet.Remove(tipOwner);
    }

    internal static async Task StartFavorAttempt(NMerchantInventory inventoryNode, Control source)
    {
        if (!GodotObject.IsInstanceValid(inventoryNode) ||
            inventoryNode.Inventory?.Player is not { } player ||
            inventoryNode.Inventory is not { } inventory)
        {
            UpdateFavorSlotState(inventoryNode, attempted: false);
            return;
        }

        if (player.Gold < FavorCost)
        {
            ShowPurchaseFailure(inventoryNode, PurchaseStatus.FailureGold);
            Wiggle(source);
            UpdateFavorSlotState(inventoryNode, attempted: false);
            return;
        }

        if (inventory.RelicEntries.All(entry => !entry.IsStocked))
        {
            ShowPurchaseFailure(inventoryNode, PurchaseStatus.FailureOutOfStock);
            Wiggle(source);
            UpdateFavorSlotState(inventoryNode, attempted: false);
            return;
        }

        string attemptKey = BuildMerchantFavorAttemptKey(inventory);
        if (AncientAffectionStore.HasMerchantFavorAttempt(attemptKey))
        {
            inventoryNode.SetMeta(AttemptedMeta, true);
            UpdateFavorSlotState(inventoryNode, attempted: true);
            return;
        }

        NHoverTipSet.Remove(source.GetNodeOrNull<Control>(HitboxName) ?? source);
        inventoryNode.SetMeta(AttemptedMeta, true);
        inventoryNode.SetMeta(CurrentSessionAttemptMeta, true);
        UpdateFavorSlotState(inventoryNode, attempted: true);
        await PlayerCmd.LoseGold(FavorCost, player, GoldLossType.Spent);
        AncientAffectionStore.MarkMerchantFavorAttempt(attemptKey, Decimal.ToInt32(Math.Floor((decimal)player.Gold)));
        ShowMerchantLine(Loc("merchant_favor.speech.expensive"));

        MerchantFavorMinigame minigame = MerchantFavorMinigame.Create(async success =>
        {
            AncientAffectionStore.MarkMerchantFavorAttempt(
                attemptKey,
                result: success ? FavorResultSuccess : FavorResultFailure);

            if (success)
            {
                await AwardRandomShopRelic(inventory);
            }
            else
            {
                await OpenFreeCardRemoval(inventory);
            }

            AncientAffectionStore.AffectionChange change =
                AncientAffectionStore.IncrementMerchantAffection(MinigameAffectionGain);
            MerchantFavorToast.Show(change.Value, change.Delta);
        });

        if (NGame.Instance is Node gameRoot && gameRoot.GetNodeOrNull(OverlayName) == null)
        {
            var layer = new CanvasLayer
            {
                Name = OverlayName,
                Layer = 220,
                ProcessMode = Node.ProcessModeEnum.Always,
            };
            gameRoot.AddChild(layer);
            layer.AddChild(minigame.Root);
            minigame.Activate();
        }
    }

    internal static bool IsFavorMinigameOpen()
    {
        return NGame.Instance is Node gameRoot &&
               GodotObject.IsInstanceValid(gameRoot) &&
               gameRoot.GetNodeOrNull(OverlayName) != null;
    }

    internal static bool CanAttempt(NMerchantInventory inventoryNode, out Player? player, out MerchantInventory? inventory)
    {
        player = null;
        inventory = null;

        if (!GodotObject.IsInstanceValid(inventoryNode) || !inventoryNode.IsOpen)
        {
            return false;
        }

        inventory = inventoryNode.Inventory;
        player = inventory?.Player;
        return player != null &&
               player.Gold >= FavorCost &&
               inventory?.RelicEntries.Any(entry => entry.IsStocked) == true;
    }

    private static void UpdateFavorSlotState(NMerchantInventory inventoryNode, bool attempted)
    {
        if (!GodotObject.IsInstanceValid(inventoryNode))
        {
            return;
        }

        if (attempted)
        {
            inventoryNode.SetMeta(AttemptedMeta, true);
        }

        if (FindFavorSlotRoot(inventoryNode) is not { } root)
        {
            return;
        }

        bool hasAttempted = attempted ||
                            (inventoryNode.HasMeta(AttemptedMeta) && inventoryNode.GetMeta(AttemptedMeta).AsBool()) ||
                            (root.HasMeta(AttemptedMeta) && root.GetMeta(AttemptedMeta).AsBool());
        inventoryNode.SetMeta(AttemptedMeta, hasAttempted);
        root.SetMeta(AttemptedMeta, hasAttempted);

        bool hasRelicReward = HasStockedRelicReward(inventoryNode, out Player? player);
        bool enoughGold = player != null && player.Gold >= FavorCost;
        bool savedAttempt = inventoryNode.Inventory != null &&
                            AncientAffectionStore.HasMerchantFavorAttempt(BuildMerchantFavorAttemptKey(inventoryNode.Inventory));
        bool visible = inventoryNode.IsOpen && !hasAttempted && !savedAttempt && hasRelicReward;
        bool currentSessionAttempt =
            (inventoryNode.HasMeta(CurrentSessionAttemptMeta) && inventoryNode.GetMeta(CurrentSessionAttemptMeta).AsBool()) ||
            (root.HasMeta(CurrentSessionAttemptMeta) && root.GetMeta(CurrentSessionAttemptMeta).AsBool());
        if (savedAttempt && !currentSessionAttempt)
        {
            if (!inventoryNode.HasMeta(RestartGoldReconciledMeta) &&
                inventoryNode.Inventory is { Player: { } savedPlayer } savedInventory)
            {
                inventoryNode.SetMeta(RestartGoldReconciledMeta, true);
                Callable.From(() => TaskHelper.RunSafely(ReconcileRestartedFavorPayment(savedInventory, savedPlayer)))
                    .CallDeferred();
            }

            inventoryNode.SetMeta(RestartTeaseShownMeta, true);
        }

        PositionFavorSlot(root);
        root.SetMeta(EnoughGoldMeta, enoughGold);
        root.Visible = visible;
        root.MouseFilter = Control.MouseFilterEnum.Ignore;
        if (root.GetNodeOrNull<NClickableControl>(HitboxName) is { } hitbox)
        {
            hitbox.SetEnabled(visible);
            hitbox.MouseFilter = visible ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        }

        if (root.GetNodeOrNull<Label>(LabelName) is { } label)
        {
            label.Text = Loc("merchant_favor.button", ("Cost", FavorCost));
            label.AddThemeColorOverride(
                "font_color",
                enoughGold ? new Color(1f, 0.84f, 0.50f, 1f) : new Color(1f, 0.28f, 0.22f, 1f));
        }
    }

    private static bool HasStockedRelicReward(NMerchantInventory inventoryNode, out Player? player)
    {
        player = inventoryNode.Inventory?.Player;
        return inventoryNode.Inventory?.RelicEntries.Any(entry => entry.IsStocked) == true;
    }

    private static string BuildMerchantFavorAttemptKey(MerchantInventory inventory)
    {
        Player player = inventory.Player;
        var runState = player.RunState;
        string seed = runState.Rng.StringSeed;
        var coord = runState.CurrentMapCoord;
        string location = coord.HasValue
            ? $"coord={coord.Value.col},{coord.Value.row}"
            : $"floor={runState.TotalFloor};room={runState.CurrentRoomCount}";
        return $"{seed};player={player.NetId};act={runState.CurrentActIndex};{location}";
    }

    private static async Task ReconcileRestartedFavorPayment(MerchantInventory inventory, Player player)
    {
        string attemptKey = BuildMerchantFavorAttemptKey(inventory);
        if (!AncientAffectionStore.HasMerchantFavorAttempt(attemptKey))
        {
            return;
        }

        int currentGold = Decimal.ToInt32(Math.Floor((decimal)player.Gold));
        int? paidGoldAfter = AncientAffectionStore.GetMerchantFavorPaidGoldAfter(attemptKey);
        int goldToLose;
        int reconciledGoldAfter;

        if (paidGoldAfter.HasValue)
        {
            goldToLose = Math.Max(0, currentGold - paidGoldAfter.Value);
            reconciledGoldAfter = paidGoldAfter.Value;
        }
        else
        {
            goldToLose = Math.Min(FavorCost, currentGold);
            reconciledGoldAfter = Math.Max(0, currentGold - goldToLose);
        }

        if (goldToLose > 0)
        {
            await PlayerCmd.LoseGold(goldToLose, player, GoldLossType.Spent);
            ShowMerchantLine(Loc("merchant_favor.speech.restart_paid"));
            await ReplaySavedFavorResult(inventory, attemptKey);
        }
        else
        {
            ShowMerchantLine(Loc("merchant_favor.speech.restart_tease"));
        }

        AncientAffectionStore.MarkMerchantFavorAttempt(attemptKey, reconciledGoldAfter);
    }

    private static async Task ReplaySavedFavorResult(MerchantInventory inventory, string attemptKey)
    {
        string? result = AncientAffectionStore.GetMerchantFavorResult(attemptKey);
        if (result == FavorResultSuccess)
        {
            await AwardRandomShopRelic(inventory);
        }
        else if (result == FavorResultFailure)
        {
            await OpenFreeCardRemoval(inventory);
        }
    }

    private static Control? FindFavorSlotRoot(NMerchantInventory inventoryNode)
    {
        NMerchantCardRemoval? removalSlot = inventoryNode.GetAllSlots().OfType<NMerchantCardRemoval>().FirstOrDefault();
        Node? parent = removalSlot?.GetParent();
        return parent?.GetNodeOrNull<Control>(ButtonName);
    }

    private static void ShowPurchaseFailure(NMerchantInventory inventoryNode, PurchaseStatus status)
    {
        if (status != PurchaseStatus.Success)
        {
            SfxCmd.Play("event:/sfx/npcs/merchant/merchant_dissapointment");
        }

        NMerchantDialogue? dialogue = inventoryNode.GetNodeOrNull<NMerchantDialogue>("%Dialogue");
        dialogue?.ShowForPurchaseAttempt(status);
    }

    private static void Wiggle(Control source)
    {
        Vector2 original = source.Position;
        Tween tween = source.CreateTween();
        tween.TweenProperty(source, "position:x", original.X - 14f, 0.06);
        tween.TweenProperty(source, "position:x", original.X + 14f, 0.08);
        tween.TweenProperty(source, "position:x", original.X, 0.06);
    }

    internal static void StyleMerchantButton(Control button)
    {
        button.AddThemeFontSizeOverride("font_size", 21);
        button.AddThemeColorOverride("font_color", new Color(1f, 0.84f, 0.50f, 1f));
        button.AddThemeColorOverride("font_hover_color", new Color(1f, 0.92f, 0.62f, 1f));
        button.AddThemeColorOverride("font_pressed_color", new Color(1f, 0.78f, 0.38f, 1f));
        button.AddThemeColorOverride("font_disabled_color", new Color(0.58f, 0.53f, 0.45f, 0.80f));
        button.AddThemeColorOverride("font_outline_color", new Color(0.07f, 0.04f, 0.025f, 1f));
        button.AddThemeConstantOverride("outline_size", 6);
        button.AddThemeStyleboxOverride("normal", ButtonStyle(new Color(0.075f, 0.058f, 0.045f, 0.92f), 1));
        button.AddThemeStyleboxOverride("hover", ButtonStyle(new Color(0.13f, 0.088f, 0.052f, 0.96f), 2));
        button.AddThemeStyleboxOverride("pressed", ButtonStyle(new Color(0.18f, 0.11f, 0.055f, 0.98f), 2));
        button.AddThemeStyleboxOverride("disabled", ButtonStyle(new Color(0.055f, 0.050f, 0.045f, 0.66f), 1));
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
    }

    internal static StyleBoxFlat ButtonStyle(Color bgColor, int borderWidth)
    {
        return new StyleBoxFlat
        {
            BgColor = bgColor,
            BorderColor = new Color(0.74f, 0.50f, 0.20f, 1f),
            BorderWidthBottom = borderWidth,
            BorderWidthLeft = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthTop = borderWidth,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            ContentMarginLeft = 18f,
            ContentMarginRight = 18f,
            ContentMarginTop = 5f,
            ContentMarginBottom = 5f,
            ShadowColor = new Color(0f, 0f, 0f, 0.35f),
            ShadowSize = 4,
        };
    }

    private static async Task AwardRandomShopRelic(MerchantInventory inventory)
    {
        List<MerchantRelicEntry> stocked = inventory.RelicEntries.Where(entry => entry.IsStocked).ToList();
        if (stocked.Count == 0)
        {
            return;
        }

        MerchantRelicEntry chosen = stocked
            .OrderByDescending(entry => entry.Cost)
            .ThenBy(entry => entry.Model?.Id.Entry ?? string.Empty, StringComparer.Ordinal)
            .First();
#if STS2_114_API
        await chosen.OnTryPurchaseUnsynchronized(inventory, ignoreCost: true);
#else
        await chosen.OnTryPurchaseWrapper(inventory, ignoreCost: true);
#endif
    }

    private static async Task OpenFreeCardRemoval(MerchantInventory inventory)
    {
        if (inventory.CardRemovalEntry is not { IsStocked: true } removalEntry)
        {
            return;
        }

#if STS2_114_API
        removalEntry.SetPurchaseUncancelable();
        await removalEntry.OnTryPurchaseUnsynchronized(inventory, ignoreCost: true);
#else
        await removalEntry.OnTryPurchaseWrapper(inventory, ignoreCost: true, cancelable: false);
#endif
    }

    private static int GetMerchantTier() => Math.Clamp(
        AncientAffectionStore.GetMerchantAffection() / 100,
        0,
        5);

    private static bool IsOrdinaryMerchandise(MerchantEntry entry) =>
        entry is MerchantCardEntry or MerchantRelicEntry or MerchantPotionEntry;

    private static void RefreshAffectionDiscountVisuals(NMerchantInventory inventory)
    {
        foreach (NMerchantSlot slot in inventory.GetAllSlots())
        {
            if (slot is NMerchantCard or NMerchantRelic or NMerchantPotion)
            {
                AnimateAffectionDiscountPrice(inventory, slot);
            }
        }
    }

    private static void AnimateAffectionDiscountPrice(NMerchantInventory inventory, NMerchantSlot slot)
    {
        if (GetMerchantTier() <= 0 ||
            !IsOrdinaryMerchandise(slot.Entry) ||
            !slot.Entry.IsStocked ||
            slot.GetNodeOrNull<MegaLabel>("%CostLabel") is not { } costLabel)
        {
            return;
        }

        int finalPrice = slot.Entry.Cost;
        int initialPrice = GetPreAffectionPrice(slot.Entry, finalPrice);
        if (initialPrice <= finalPrice)
        {
            costLabel.SetTextAutoSize(finalPrice.ToString());
            costLabel.Modulate = slot.Entry.EnoughGold ? StsColors.green : StsColors.red;
            return;
        }

        // This only changes the display. MerchantEntry.Cost has already settled
        // before the shop opens, so clicking an item always uses finalPrice.
        TaskHelper.RunSafely(PlayAffectionDiscountPriceAnimation(inventory, slot, costLabel, initialPrice, finalPrice));
    }

    private static async Task PlayAffectionDiscountPriceAnimation(
        NMerchantInventory inventory,
        NMerchantSlot slot,
        MegaLabel costLabel,
        int initialPrice,
        int finalPrice)
    {
        costLabel.SetTextAutoSize(initialPrice.ToString());
        costLabel.Modulate = StsColors.cream;
        await WaitForPriceAnimation(slot, 0.20);

        int difference = initialPrice - finalPrice;
        int[] previewPrices =
        [
            initialPrice - difference / 3,
            initialPrice - difference * 2 / 3,
            initialPrice - difference / 2,
            finalPrice,
        ];
        foreach (int previewPrice in previewPrices)
        {
            if (!CanAnimatePrice(inventory, slot, costLabel))
            {
                return;
            }

            costLabel.SetTextAutoSize(Math.Max(finalPrice, previewPrice).ToString());
            await WaitForPriceAnimation(slot, 0.09);
        }

        if (CanAnimatePrice(inventory, slot, costLabel))
        {
            costLabel.SetTextAutoSize(finalPrice.ToString());
            costLabel.Modulate = slot.Entry.EnoughGold ? StsColors.green : StsColors.red;
        }
    }

    private static int GetPreAffectionPrice(MerchantEntry entry, int finalPrice)
    {
        int tier = GetMerchantTier();
        if (tier <= 0)
        {
            return finalPrice;
        }

        // Cost is truncated after all price hooks; round upward so the opening
        // price is never lower than the settled discounted price.
        return Math.Max(finalPrice, (int)Math.Ceiling(finalPrice * 100d / (100 - tier)));
    }

    private static bool CanAnimatePrice(NMerchantInventory inventory, NMerchantSlot slot, MegaLabel costLabel) =>
        GodotObject.IsInstanceValid(inventory) &&
        inventory.IsOpen &&
        GodotObject.IsInstanceValid(slot) &&
        slot.Entry.IsStocked &&
        GodotObject.IsInstanceValid(costLabel);

    private static async Task WaitForPriceAnimation(NMerchantSlot slot, double seconds)
    {
        if (!GodotObject.IsInstanceValid(slot))
        {
            return;
        }

        SceneTreeTimer timer = slot.GetTree().CreateTimer(seconds);
        await timer.AwaitSignal(SceneTreeTimer.SignalName.Timeout, slot);
    }

    private static bool TryOfferBargain(MerchantEntry entry)
    {
        if (GetMerchantTier() < 5 ||
            !MerchantInventories.TryGetValue(entry, out MerchantInventory? inventory))
        {
            return false;
        }

        string runKey = BuildMerchantBargainRunKey(inventory);
        if (AncientAffectionStore.HasMerchantBargainBeenUsed(runKey))
        {
            return false;
        }

        int currentGold = Decimal.ToInt32(Math.Floor((decimal)inventory.Player.Gold));
        if (currentGold >= entry.Cost)
        {
            return false;
        }

        AncientAffectionStore.MarkMerchantBargain(
            runKey,
            BuildMerchantBargainEntryKey(inventory, entry),
            currentGold);
        entry.OnMerchantInventoryUpdated();
        return true;
    }

    private static bool TryGetBargainPrice(MerchantEntry entry, out int price)
    {
        price = 0;
        return MerchantInventories.TryGetValue(entry, out MerchantInventory? inventory) &&
               AncientAffectionStore.GetMerchantBargainPrice(BuildMerchantBargainEntryKey(inventory, entry)) is int savedPrice &&
               (price = savedPrice) >= 0;
    }

    private static string BuildMerchantBargainRunKey(MerchantInventory inventory)
    {
        Player player = inventory.Player;
        return player.RunState.Rng.StringSeed;
    }

    private static string BuildMerchantBargainEntryKey(MerchantInventory inventory, MerchantEntry entry)
    {
        string identity = entry switch
        {
            MerchantCardEntry { CreationResult: { } result } => $"card:{result.Card.Id.Entry}",
            MerchantRelicEntry { Model: { } model } => $"relic:{model.Id.Entry}",
            MerchantPotionEntry { Model: { } model } => $"potion:{model.Id.Entry}",
            _ => entry.GetType().Name,
        };
        int slotIndex = inventory.AllEntries.ToList().IndexOf(entry);
        var runState = inventory.Player.RunState;
        var coord = runState.CurrentMapCoord;
        string location = coord.HasValue
            ? $"coord={coord.Value.col},{coord.Value.row}"
            : $"floor={runState.TotalFloor};room={runState.CurrentRoomCount}";
        return $"{BuildMerchantBargainRunKey(inventory)};act={runState.CurrentActIndex};{location};slot={slotIndex};{identity}";
    }

    private static void ShowMerchantDialogue(NMerchantDialogue dialogue, string key)
    {
        try
        {
            if (MerchantDialogueShowRandom != null)
            {
                MerchantDialogueShowRandom.Invoke(dialogue, [new[] { new LocString("ancients", key) }]);
                return;
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning($"[AncientAffection] Merchant dialogue fallback: {exception.Message}");
        }

        // The normal path uses the game's own dialogue node. Keep the existing
        // bubble only as a compatibility fallback if that private method changes.
        ShowMerchantLine(Loc(key));
    }

    internal static void ShowMerchantLine(string text)
    {
        NMerchantRoom? room = NMerchantRoom.Instance;
        if (room == null)
        {
            return;
        }

        if (!GodotObject.IsInstanceValid(room.MerchantButton))
        {
            return;
        }

        NSpeechBubbleVfx? bubble = NSpeechBubbleVfx.Create(
            text,
            DialogueSide.Right,
            room.MerchantButton.GlobalPosition + room.MerchantButton.Size.X * Vector2.Left,
            2.0,
            VfxColor.Blue);
        if (bubble != null)
        {
            room.MerchantButton.GetParent().AddChildSafely(bubble);
        }
    }

    internal static string Loc(string key, params (string Name, object Value)[] variables)
    {
        var loc = new LocString("ancients", key);
        foreach ((string name, object value) in variables)
        {
            switch (value)
            {
                case decimal decimalValue:
                    loc.Add(name, decimalValue);
                    break;
                case int intValue:
                    loc.Add(name, intValue);
                    break;
                case bool boolValue:
                    loc.Add(name, boolValue);
                    break;
                case string stringValue:
                    loc.Add(name, stringValue);
                    break;
                default:
                    loc.Add(name, value.ToString() ?? string.Empty);
                    break;
            }
        }

        return loc.GetFormattedText();
    }
}

internal sealed class MerchantFavorMinigame
{
    private const string CoinMarkerTexturePath = "res://images/vfx/vfx_coin_explosion/coin_explosion_coin.png";
    private const float BarWidth = 560f;

    private readonly Func<bool, Task> _onComplete;
    public Control Root { get; }
    private ColorRect? _target;
    private Control? _marker;
    private Button? _hitButton;
    private Label? _status;
    private float _progress;
    private float _markerPosition;
    private float _direction = 1f;
    private float _targetStart;
    private float _targetWidth;
    private bool _completed;

    private MerchantFavorMinigame(Control root, Func<bool, Task> onComplete)
    {
        Root = root;
        _onComplete = onComplete;
    }

    public static MerchantFavorMinigame Create(Func<bool, Task> onComplete)
    {
        var root = new Control
        {
            Name = "AncientAffectionMerchantFavorOverlayControl",
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Stop,
            ZIndex = 100,
            ProcessMode = Node.ProcessModeEnum.Always,
        };
        var minigame = new MerchantFavorMinigame(root, onComplete);
        minigame.Build();
        return minigame;
    }

    public void Activate()
    {
        if (!GodotObject.IsInstanceValid(Root))
        {
            return;
        }

        ResizeToViewport();
        Root.FocusMode = Control.FocusModeEnum.All;
        Root.GrabFocus();
        Tick();
    }

    private void Tick()
    {
        if (_completed || _marker == null || !GodotObject.IsInstanceValid(Root))
        {
            return;
        }

        ResizeToViewport();
        _progress += _direction * 0.018f;
        if (_progress >= 1f)
        {
            _progress = 1f;
            _direction = -1f;
        }
        else if (_progress <= 0f)
        {
            _progress = 0f;
            _direction = 1f;
        }

        _markerPosition = SmoothTease(_progress);
        UpdateMarker();
    }

    private static float SmoothTease(float value)
    {
        value = Mathf.Clamp(value, 0f, 1f);
        return value * value * (3f - 2f * value);
    }

    private void ResizeToViewport()
    {
        if (!GodotObject.IsInstanceValid(Root))
        {
            return;
        }

        Vector2 viewport = Root.GetViewport().GetVisibleRect().Size;
        Root.Position = Vector2.Zero;
        Root.Size = viewport;
    }

    private void Build()
    {
        _targetWidth = 0.18f;
        _targetStart = Rng.Chaotic.NextFloat(0.12f, 0.88f - _targetWidth);

        var backstop = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.54f),
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        backstop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        backstop.GuiInput += input =>
        {
            backstop.AcceptEvent();
            backstop.GetViewport().SetInputAsHandled();
        };
        Root.AddChild(backstop);

        var tickTimer = new Godot.Timer
        {
            WaitTime = 1.0 / 60.0,
            OneShot = false,
            Autostart = true,
            ProcessMode = Node.ProcessModeEnum.Always,
        };
        tickTimer.Timeout += Tick;
        Root.AddChild(tickTimer);

        var panel = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorTop = 0.5f,
            AnchorRight = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = -320f,
            OffsetTop = -132f,
            OffsetRight = 320f,
            OffsetBottom = 132f,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        panel.AddThemeStyleboxOverride("panel", PanelStyle(new Color(0.07f, 0.055f, 0.05f, 0.95f)));
        Root.AddChild(panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 28);
        margin.AddThemeConstantOverride("margin_top", 24);
        margin.AddThemeConstantOverride("margin_right", 28);
        margin.AddThemeConstantOverride("margin_bottom", 24);
        panel.AddChild(margin);

        var box = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        box.AddThemeConstantOverride("separation", 18);
        margin.AddChild(box);

        var title = new Label
        {
            Text = MerchantFavorPatch.Loc("merchant_favor.title"),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        title.AddThemeFontSizeOverride("font_size", 28);
        title.AddThemeColorOverride("font_color", new Color(1f, 0.86f, 0.50f, 1f));
        box.AddChild(title);

        var bar = new Control
        {
            CustomMinimumSize = new Vector2(560f, 48f),
            ClipContents = false,
        };
        box.AddChild(bar);

        var baseBar = new ColorRect
        {
            Color = new Color(0.18f, 0.16f, 0.15f, 1f),
            OffsetLeft = 0f,
            OffsetTop = 13f,
            OffsetRight = 560f,
            OffsetBottom = 35f,
        };
        bar.AddChild(baseBar);

        _target = new ColorRect
        {
            Color = new Color(0.86f, 0.51f, 0.18f, 1f),
            OffsetTop = 9f,
            OffsetBottom = 39f,
        };
        bar.AddChild(_target);

        _marker = CreateMarker();
        bar.AddChild(_marker);

        _status = new Label
        {
            Text = MerchantFavorPatch.Loc("merchant_favor.prompt"),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _status.AddThemeFontSizeOverride("font_size", 20);
        _status.AddThemeColorOverride("font_color", new Color(0.94f, 0.90f, 0.82f, 1f));
        box.AddChild(_status);

        _hitButton = new Button
        {
            Text = MerchantFavorPatch.Loc("merchant_favor.hit"),
            TooltipText = string.Empty,
            CustomMinimumSize = new Vector2(190f, 48f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        StyleMinigameButton(_hitButton);
        _hitButton.Pressed += () =>
        {
            SfxCmd.Play(MerchantFavorPatch.UiClickSfx);
            TaskHelper.RunSafely(Complete());
        };
        box.AddChild(_hitButton);

        UpdateTarget();
        UpdateMarker();
    }

    private Task Complete()
    {
        if (_completed)
        {
            return Task.CompletedTask;
        }

        _completed = true;
        if (_hitButton != null)
        {
            _hitButton.Disabled = true;
            _hitButton.MouseFilter = Control.MouseFilterEnum.Ignore;
        }

        bool success = _markerPosition >= _targetStart && _markerPosition <= _targetStart + _targetWidth;
        if (_status != null)
        {
            _status.Text = success
                ? MerchantFavorPatch.Loc("merchant_favor.success")
                : MerchantFavorPatch.Loc("merchant_favor.failure");
            _status.AddThemeColorOverride(
                "font_color",
                success ? new Color(1f, 0.86f, 0.46f, 1f) : new Color(1f, 0.58f, 0.42f, 1f));
        }

        if (!GodotObject.IsInstanceValid(Root))
        {
            TaskHelper.RunSafely(FinishAfterFade(success));
            return Task.CompletedTask;
        }

        Tween tween = Root.CreateTween();
        tween.TweenInterval(0.80f);
        tween.TweenProperty(Root, "modulate:a", 0f, 0.30f);
        tween.TweenCallback(Callable.From(() => TaskHelper.RunSafely(FinishAfterFade(success))));
        return Task.CompletedTask;
    }

    private async Task FinishAfterFade(bool success)
    {
        QueueOverlay();
        await _onComplete(success);
    }

    private void QueueOverlay()
    {
        if (!GodotObject.IsInstanceValid(Root))
        {
            return;
        }

        Node? parent = Root.GetParent();
        if (parent is CanvasLayer && GodotObject.IsInstanceValid(parent))
        {
            parent.QueueFree();
            return;
        }

        Root.QueueFree();
    }

    private void UpdateTarget()
    {
        if (_target == null)
        {
            return;
        }

        _target.OffsetLeft = BarWidth * _targetStart;
        _target.OffsetRight = BarWidth * (_targetStart + _targetWidth);
    }

    private void UpdateMarker()
    {
        if (_marker == null)
        {
            return;
        }

        _marker.Position = new Vector2((BarWidth - _marker.Size.X) * _markerPosition, _marker.Position.Y);
    }

    private static Control CreateMarker()
    {
        Texture2D? coinTexture = GD.Load<Texture2D>(CoinMarkerTexturePath);
        if (coinTexture == null)
        {
            return new ColorRect
            {
                Color = new Color(1f, 0.94f, 0.72f, 1f),
                Size = new Vector2(18f, 44f),
                Position = new Vector2(0f, 2f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
        }

        var marker = new Control
        {
            Size = new Vector2(42f, 48f),
            Position = new Vector2(0f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        var needleShadow = new ColorRect
        {
            Color = new Color(0.04f, 0.025f, 0.015f, 0.82f),
            Size = new Vector2(6f, 44f),
            Position = new Vector2(18f, 2f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        marker.AddChild(needleShadow);

        var needle = new ColorRect
        {
            Color = new Color(1f, 0.78f, 0.30f, 0.95f),
            Size = new Vector2(3f, 42f),
            Position = new Vector2(19.5f, 3f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        marker.AddChild(needle);

        float frameWidth = coinTexture.GetWidth() / 4f;
        float frameHeight = coinTexture.GetHeight();
        var atlas = new AtlasTexture
        {
            Atlas = coinTexture,
            Region = new Rect2(0f, 0f, frameWidth, frameHeight),
        };

        float coinScale = 0.58f;
        var coin = new TextureRect
        {
            Texture = atlas,
            Size = new Vector2(frameWidth, frameHeight),
            Scale = new Vector2(coinScale, coinScale),
            Position = new Vector2((marker.Size.X - frameWidth * coinScale) * 0.5f, -6f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        marker.AddChild(coin);

        return marker;
    }

    private static StyleBoxFlat PanelStyle(Color color)
    {
        var style = new StyleBoxFlat
        {
            BgColor = color,
            BorderColor = new Color(0.86f, 0.63f, 0.26f, 1f),
            BorderWidthBottom = 2,
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            BorderWidthTop = 2,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
        };
        return style;
    }

    private static void StyleMinigameButton(Button button)
    {
        button.AddThemeFontSizeOverride("font_size", 22);
        button.AddThemeColorOverride("font_color", new Color(1f, 0.84f, 0.50f, 1f));
        button.AddThemeColorOverride("font_hover_color", new Color(1f, 0.92f, 0.62f, 1f));
        button.AddThemeColorOverride("font_pressed_color", new Color(1f, 0.78f, 0.38f, 1f));
        button.AddThemeColorOverride("font_disabled_color", new Color(0.58f, 0.53f, 0.45f, 0.80f));
        button.AddThemeColorOverride("font_outline_color", new Color(0.07f, 0.04f, 0.025f, 1f));
        button.AddThemeConstantOverride("outline_size", 6);
        button.AddThemeStyleboxOverride("normal", MiniButtonStyle(new Color(0.075f, 0.058f, 0.045f, 0.94f), 1));
        button.AddThemeStyleboxOverride("hover", MiniButtonStyle(new Color(0.13f, 0.088f, 0.052f, 0.97f), 2));
        button.AddThemeStyleboxOverride("pressed", MiniButtonStyle(new Color(0.18f, 0.11f, 0.055f, 0.98f), 2));
        button.AddThemeStyleboxOverride("disabled", MiniButtonStyle(new Color(0.055f, 0.050f, 0.045f, 0.70f), 1));
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
    }

    private static StyleBoxFlat MiniButtonStyle(Color bgColor, int borderWidth)
    {
        return new StyleBoxFlat
        {
            BgColor = bgColor,
            BorderColor = new Color(0.74f, 0.50f, 0.20f, 1f),
            BorderWidthBottom = borderWidth,
            BorderWidthLeft = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthTop = borderWidth,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            ContentMarginLeft = 18f,
            ContentMarginRight = 18f,
            ContentMarginTop = 5f,
            ContentMarginBottom = 5f,
            ShadowColor = new Color(0f, 0f, 0f, 0.35f),
            ShadowSize = 4,
        };
    }
}

internal static class MerchantFavorToast
{
    private static readonly string HeartTexturePath = $"{MainFile.ResPath}/images/ui/ancient_affection_heart.webp";
    private static Texture2D? _heartTexture;
    private static CanvasLayer? _layer;
    private static Control? _host;
    private static Tween? _tween;

    public static void Show(int value, int delta)
    {
        if (NGame.Instance is not Node root || !GodotObject.IsInstanceValid(root))
        {
            return;
        }

        Clear();

        _layer = new CanvasLayer
        {
            Layer = 145,
            Name = "AncientAffectionMerchantFavorToast",
        };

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

            heartBox.AddChild(CreateHeartTextureRect(texture));
        }

        var valueLabel = new Label
        {
            Text = $"{value}/{AncientAffectionStore.MerchantMaxAffection}",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 5,
        };
        valueLabel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        valueLabel.AddThemeFontSizeOverride("font_size", 18);
        valueLabel.AddThemeColorOverride("font_color", new Color(1f, 0.96f, 0.82f, 1f));
        valueLabel.AddThemeColorOverride("font_outline_color", new Color(0.22f, 0.03f, 0.08f, 1f));
        valueLabel.AddThemeConstantOverride("outline_size", 8);
        heartBox.AddChild(valueLabel);

        var deltaLabel = new Label
        {
            Text = MerchantFavorPatch.Loc(
                "merchant_favor.toast",
                ("Delta", delta >= 0 ? $"+{delta}" : delta.ToString()),
                ("Value", value),
                ("Max", AncientAffectionStore.MerchantMaxAffection)),
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetLeft = 92f,
            OffsetTop = 19f,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        deltaLabel.AddThemeFontSizeOverride("font_size", 24);
        deltaLabel.AddThemeColorOverride("font_color", delta >= 0 ? new Color(1f, 0.88f, 0.42f, 1f) : new Color(1f, 0.36f, 0.32f, 1f));
        deltaLabel.AddThemeColorOverride("font_outline_color", new Color(0.12f, 0.035f, 0.06f, 1f));
        deltaLabel.AddThemeConstantOverride("outline_size", 8);

        root.AddChild(_layer);
        _layer.AddChild(_host);
        _host.AddChild(heartBox);
        _host.AddChild(deltaLabel);
        _host.Modulate = new Color(1f, 1f, 1f, 0f);
        _host.Scale = Vector2.One;
        _host.Position += new Vector2(18f, 0f);

        _tween = _host.CreateTween();
        _tween.TweenProperty(_host, "modulate:a", 1f, 0.22f);
        _tween.Parallel().TweenProperty(_host, "position:x", _host.Position.X - 18f, 0.26f);
        _tween.TweenProperty(_host, "scale", Vector2.One * 1.05f, 0.10f);
        _tween.TweenProperty(_host, "scale", Vector2.One, 0.14f);
        _tween.TweenInterval(2.2f);
        _tween.TweenProperty(_host, "modulate:a", 0f, 0.36f);
        _tween.TweenCallback(Callable.From(Clear));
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
}

[HarmonyPatch(typeof(NInputManager), "_UnhandledInput")]
internal static class MerchantFavorInputBlockUnhandledPatch
{
    private static bool Prefix(InputEvent inputEvent)
    {
        if (!MerchantFavorPatch.IsFavorMinigameOpen())
        {
            return true;
        }

        NGame.Instance?.GetViewport().SetInputAsHandled();
        return false;
    }
}

[HarmonyPatch(typeof(NInputManager), "_UnhandledKeyInput")]
internal static class MerchantFavorInputBlockUnhandledKeyPatch
{
    private static bool Prefix(InputEvent inputEvent)
    {
        if (!MerchantFavorPatch.IsFavorMinigameOpen())
        {
            return true;
        }

        NGame.Instance?.GetViewport().SetInputAsHandled();
        return false;
    }
}

[HarmonyPatch(typeof(NHotkeyManager), "_UnhandledInput")]
internal static class MerchantFavorHotkeyBlockPatch
{
    private static bool Prefix(InputEvent inputEvent)
    {
        if (!MerchantFavorPatch.IsFavorMinigameOpen())
        {
            return true;
        }

        NGame.Instance?.GetViewport().SetInputAsHandled();
        return false;
    }
}
