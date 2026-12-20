using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VikingQoL.API;
using VikingQoL.Configuration;
using VikingQoL.Core;

namespace VikingQoL.Features
{
    public static class ChestVisibilityModule
    {
        private const int MaxPreviewIcons = 8;

        private sealed class HoverIconSlot
        {
            public readonly GameObject Root;
            public readonly Image Icon;
            public readonly TMP_Text CountText;

            public HoverIconSlot(GameObject root, Image icon, TMP_Text countText)
            {
                Root = root;
                Icon = icon;
                CountText = countText;
            }
        }

        private struct ChestGlowEntry
        {
            public Container Target;
            public float ExpiresAt;
        }

        private struct TopItemEntry
        {
            public Sprite? Icon;
            public int Count;
        }

        private static readonly AccessTools.FieldRef<InventoryGui, Image?> RecipeImageRef =
            AccessTools.FieldRefAccess<InventoryGui, Image?>("m_recipeIcon");

        private static readonly FieldInfo? SelectedRecipeField = AccessTools.Field(typeof(InventoryGui), "m_selectedRecipe");
        private static readonly FieldInfo? SelectedRecipeInnerField = SelectedRecipeField?.FieldType.GetField("Recipe");

        private static readonly List<Container> SearchResultBuffer = new List<Container>(32);
        private static readonly Dictionary<Transform, string> RequirementItemNames = new Dictionary<Transform, string>(8);
        private static readonly List<ChestGlowEntry> ActiveGlows = new List<ChestGlowEntry>(16);

        private static readonly Dictionary<string, TopItemEntry> TopItemMap = new Dictionary<string, TopItemEntry>(32, StringComparer.Ordinal);
        private static readonly List<TopItemEntry> TopItemList = new List<TopItemEntry>(32);

        private static Button? _renameButton;

        // Hover icon strip UI
        private static GameObject? _hoverStripRoot;
        private static RectTransform? _hoverStripRect;
        private static readonly List<HoverIconSlot> HoverIconSlots = new List<HoverIconSlot>(MaxPreviewIcons);
        private static GameObject? _overflowBadgeGo;
        private static TMP_Text? _overflowBadgeText;
        private static Container? _lastHoveredContainer;
        private static int _lastHoveredLimit = -1;
        private static int _lastHoveredItemHash;

        private sealed class ContainerLabelReceiver : TextReceiver
        {
            private readonly Player _player;
            private readonly Container _container;

            public ContainerLabelReceiver(Player player, Container container)
            {
                _player = player;
                _container = container;
            }

            public string GetText()
            {
                return ContainerRegistry.GetChestCustomLabel(_container);
            }

            public void SetText(string text)
            {
                if (_player != null && _player && _container != null && _container)
                {
                    ContainerTransactionService.SetContainerLabel(_player, _container, text);
                }
            }
        }

        public static void ClearAllHighlights()
        {
            if (MaterialMan.instance != null)
            {
                for (int i = 0; i < ActiveGlows.Count; i++)
                {
                    Container c = ActiveGlows[i].Target;
                    if (c != null && c)
                    {
                        MaterialMan.instance.ResetValue(c.gameObject, ShaderProps._EmissionColor);
                        MaterialMan.instance.ResetValue(c.gameObject, ShaderProps._Color);
                    }
                }
            }

            ActiveGlows.Clear();
            RequirementItemNames.Clear();
        }

        public static void DestroyHoverPreviewUi()
        {
            _lastHoveredContainer = null;
            _lastHoveredLimit = -1;
            _lastHoveredItemHash = 0;
            HoverIconSlots.Clear();
            _overflowBadgeGo = null;
            _overflowBadgeText = null;
            _hoverStripRect = null;

            if (_hoverStripRoot != null)
            {
                UnityEngine.Object.Destroy(_hoverStripRoot);
                _hoverStripRoot = null;
            }
        }

        public static void EnsureButtonsCreated(InventoryGui gui)
        {
            if (gui == null || !gui || _renameButton != null || gui.m_container == null)
            {
                return;
            }

            _renameButton = InventoryUiHelper.CreateActionButton(
                gui,
                gui.m_container,
                "VQoL_RenameChestButton",
                "Rename",
                new Vector2(102f, -32f),
                88f,
                () => OpenRenameDialog(Player.m_localPlayer));
        }

        public static void RefreshButtons()
        {
            Player? player = Player.m_localPlayer;
            Container? open = InventoryUiHelper.GetOpenContainer(InventoryGui.instance);
            bool allowed = player != null
                && ModConfig.EnableChestRename.Value
                && open != null
                && FeatureGate.Evaluate(QoLFeature.ChestVisibility, player, player.transform.position).Allowed;

            if (allowed && InventoryGui.instance != null)
            {
                EnsureButtonsCreated(InventoryGui.instance);
            }

            if (_renameButton != null)
            {
                _renameButton.gameObject.SetActive(allowed);
            }
        }

        public static void DestroyButtons()
        {
            if (_renameButton != null)
            {
                UnityEngine.Object.Destroy(_renameButton.gameObject);
                _renameButton = null;
            }
        }

        private static void OpenRenameDialog(Player? player)
        {
            if (player == null || !player || TextInput.instance == null)
            {
                return;
            }

            Container? open = InventoryUiHelper.GetOpenContainer(InventoryGui.instance);
            if (open == null)
            {
                return;
            }

            if (!ContainerRegistry.CheckContainerAccess(open, player.GetPlayerID()))
            {
                return;
            }

            TextInput.instance.RequestText(new ContainerLabelReceiver(player, open), "Rename Chest", 40);
        }

        private static string? ResolveHoveredItemSharedName(InventoryGui gui)
        {
            Vector3 pointer = ZInput.pointerPosition;
            if (pointer == Vector3.zero)
            {
                pointer = Input.mousePosition;
            }

            var cursorPos = new Vector2i(Mathf.RoundToInt(pointer.x), Mathf.RoundToInt(pointer.y));

            if (gui.m_playerGrid != null)
            {
                ItemDrop.ItemData? playerItem = gui.m_playerGrid.GetItem(cursorPos);
                if (playerItem != null)
                {
                    return playerItem.m_shared.m_name;
                }
            }

            if (gui.m_container != null && gui.m_container.gameObject.activeSelf && gui.ContainerGrid != null)
            {
                ItemDrop.ItemData? chestItem = gui.ContainerGrid.GetItem(cursorPos);
                if (chestItem != null)
                {
                    return chestItem.m_shared.m_name;
                }
            }

            Vector2 screenPoint = new Vector2(pointer.x, pointer.y);
            foreach (KeyValuePair<Transform, string> kv in RequirementItemNames)
            {
                Transform reqTransform = kv.Key;
                if (reqTransform == null || !reqTransform.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (reqTransform is RectTransform rect && RectTransformUtility.RectangleContainsScreenPoint(rect, screenPoint))
                {
                    return kv.Value;
                }
            }

            Image? recipeIcon = RecipeImageRef(gui);
            if (recipeIcon != null && recipeIcon.enabled && recipeIcon.gameObject.activeInHierarchy)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(recipeIcon.rectTransform, screenPoint))
                {
                    if (SelectedRecipeField != null && SelectedRecipeInnerField != null)
                    {
                        object? boxedPair = SelectedRecipeField.GetValue(gui);
                        if (boxedPair != null)
                        {
                            var recipe = SelectedRecipeInnerField.GetValue(boxedPair) as Recipe;
                            if (recipe != null && recipe.m_item != null)
                            {
                                return recipe.m_item.m_itemData.m_shared.m_name;
                            }
                        }
                    }
                }
            }

            return null;
        }

        private static void HighlightChestsContainingItem(Player player, string sharedName, float range)
        {
            ClearAllHighlights();

            ContainerRegistry.QueryAccessibleContainers(
                player,
                player.transform.position,
                range,
                allowVehicles: true,
                SearchResultBuffer,
                respectIgnoreTags: false);

            float expiresAt = Time.realtimeSinceStartup + Mathf.Clamp(ModConfig.SearchHighlightDuration.Value, 2f, 60f);
            int matchChests = 0;
            int totalItems = 0;

            for (int i = 0; i < SearchResultBuffer.Count; i++)
            {
                Container container = SearchResultBuffer[i];
                if (container == null || !container || !ContainerLoadGuard.EnsureLoadedForReadOrWrite(container))
                {
                    continue;
                }

                Inventory? inv = container.GetInventory();
                if (inv == null)
                {
                    continue;
                }

                int count = inv.CountItems(sharedName);
                if (count <= 0)
                {
                    continue;
                }

                ActiveGlows.Add(new ChestGlowEntry
                {
                    Target = container,
                    ExpiresAt = expiresAt
                });

                matchChests++;
                totalItems += count;
            }

            string displayName = Localization.instance != null ? Localization.instance.Localize(sharedName) : sharedName;
            if (matchChests > 0)
            {
                player.Message(MessageHud.MessageType.TopLeft, $"Found {totalItems} {displayName} in {matchChests} container(s).");
            }
            else
            {
                player.Message(MessageHud.MessageType.TopLeft, $"No nearby containers hold {displayName}.");
            }
        }

        private static void EnsureHoverStripCreated(Hud hud)
        {
            if (_hoverStripRoot != null || hud == null || hud.m_hoverName == null)
            {
                return;
            }

            TMP_FontAsset? font = hud.m_hoverName.font;

            _hoverStripRoot = new GameObject("VQoL_ChestHoverIcons", typeof(RectTransform));
            _hoverStripRoot.transform.SetParent(hud.m_hoverName.transform, worldPositionStays: false);

            _hoverStripRect = _hoverStripRoot.GetComponent<RectTransform>();
            _hoverStripRect.anchorMin = new Vector2(0.5f, 0.5f);
            _hoverStripRect.anchorMax = new Vector2(0.5f, 0.5f);
            _hoverStripRect.pivot = new Vector2(0f, 1f);

            HorizontalLayoutGroup layout = _hoverStripRoot.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.spacing = 6f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = _hoverStripRoot.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            for (int i = 0; i < MaxPreviewIcons; i++)
            {
                var slotGo = new GameObject($"Slot_{i}", typeof(RectTransform));
                slotGo.transform.SetParent(_hoverStripRoot.transform, worldPositionStays: false);
                var slotRect = slotGo.GetComponent<RectTransform>();
                slotRect.sizeDelta = new Vector2(36f, 36f);

                Image bg = slotGo.AddComponent<Image>();
                bg.color = new Color(0.06f, 0.06f, 0.08f, 0.78f);
                bg.raycastTarget = false;

                var iconGo = new GameObject("Icon", typeof(RectTransform));
                iconGo.transform.SetParent(slotGo.transform, worldPositionStays: false);
                var iconRect = iconGo.GetComponent<RectTransform>();
                iconRect.anchorMin = Vector2.zero;
                iconRect.anchorMax = Vector2.one;
                iconRect.offsetMin = new Vector2(3f, 3f);
                iconRect.offsetMax = new Vector2(-3f, -3f);

                Image iconImg = iconGo.AddComponent<Image>();
                iconImg.color = Color.white;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                var countGo = new GameObject("Count", typeof(RectTransform));
                countGo.transform.SetParent(slotGo.transform, worldPositionStays: false);
                var countRect = countGo.GetComponent<RectTransform>();
                countRect.anchorMin = Vector2.zero;
                countRect.anchorMax = Vector2.one;
                countRect.offsetMin = new Vector2(2f, 1f);
                countRect.offsetMax = new Vector2(-2f, -2f);

                TextMeshProUGUI countTmp = countGo.AddComponent<TextMeshProUGUI>();
                if (font != null)
                {
                    countTmp.font = font;
                }
                countTmp.fontSize = 11f;
                countTmp.fontStyle = FontStyles.Bold;
                countTmp.color = new Color(1f, 0.92f, 0.65f, 1f);
                countTmp.alignment = TextAlignmentOptions.BottomRight;
                countTmp.outlineWidth = 0.22f;
                countTmp.outlineColor = Color.black;
                countTmp.raycastTarget = false;

                slotGo.SetActive(false);
                HoverIconSlots.Add(new HoverIconSlot(slotGo, iconImg, countTmp));
            }

            // Overflow badge (+N)
            _overflowBadgeGo = new GameObject("OverflowBadge", typeof(RectTransform));
            _overflowBadgeGo.transform.SetParent(_hoverStripRoot.transform, worldPositionStays: false);
            var badgeRect = _overflowBadgeGo.GetComponent<RectTransform>();
            badgeRect.sizeDelta = new Vector2(28f, 36f);

            Image badgeBg = _overflowBadgeGo.AddComponent<Image>();
            badgeBg.color = new Color(0.06f, 0.06f, 0.08f, 0.72f);
            badgeBg.raycastTarget = false;

            var badgeTxtGo = new GameObject("Text", typeof(RectTransform));
            badgeTxtGo.transform.SetParent(_overflowBadgeGo.transform, worldPositionStays: false);
            var badgeTxtRect = badgeTxtGo.GetComponent<RectTransform>();
            badgeTxtRect.anchorMin = Vector2.zero;
            badgeTxtRect.anchorMax = Vector2.one;
            badgeTxtRect.offsetMin = Vector2.zero;
            badgeTxtRect.offsetMax = Vector2.zero;

            TextMeshProUGUI badgeTmp = badgeTxtGo.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                badgeTmp.font = font;
            }
            badgeTmp.fontSize = 12f;
            badgeTmp.fontStyle = FontStyles.Bold;
            badgeTmp.color = new Color(0.85f, 0.85f, 0.85f, 1f);
            badgeTmp.alignment = TextAlignmentOptions.Center;
            badgeTmp.raycastTarget = false;
            _overflowBadgeText = badgeTmp;
            _overflowBadgeGo.SetActive(false);

            _hoverStripRoot.SetActive(false);
        }

        private static string FormatCompactCount(int count)
        {
            if (count >= 10000)
            {
                return $"{count / 1000}k";
            }

            if (count >= 1000)
            {
                return $"{count / 1000f:0.#}k";
            }

            return count.ToString();
        }

        private static int ComputeInventoryHash(Inventory inv)
        {
            List<ItemDrop.ItemData> items = inv.GetAllItems();
            int hash = items.Count * 397;
            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData item = items[i];
                if (item == null || item.m_stack <= 0)
                {
                    continue;
                }

                hash = unchecked(hash * 31 + (item.m_shared.m_name?.GetHashCode() ?? 0));
                hash = unchecked(hash * 31 + item.m_stack);
            }

            return hash;
        }

        private static void HideHoverStrip()
        {
            if (_hoverStripRoot != null && _hoverStripRoot.activeSelf)
            {
                _hoverStripRoot.SetActive(false);
            }
        }

        [HarmonyPatch(typeof(Container), nameof(Container.GetHoverText))]
        internal static class ContainerGetHoverTextPatch
        {
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Container __instance, ref string __result)
            {
                Player? localPlayer = Player.m_localPlayer;
                if (localPlayer == null || __instance == null || !__instance)
                {
                    return;
                }

                if (!FeatureGate.Evaluate(QoLFeature.ChestVisibility, localPlayer, __instance.transform.position).Allowed)
                {
                    return;
                }

                if (!ContainerRegistry.CheckContainerAccess(__instance, localPlayer.GetPlayerID())
                    || !PrivateArea.CheckAccess(__instance.transform.position, 0f, false, false))
                {
                    return;
                }

                string customLabel = ContainerRegistry.GetChestCustomLabel(__instance);
                ContainerLoadGuard.EnsureLoadedForReadOrWrite(__instance);

                Inventory? inv = __instance.GetInventory();
                if (inv == null)
                {
                    return;
                }

                var sb = new StringBuilder(128);
                if (!string.IsNullOrWhiteSpace(customLabel))
                {
                    sb.Append("<color=#FFD766><b>").Append(customLabel).Append("</b></color>\n");
                }

                sb.Append(__result);

                int usedSlots = inv.NrOfItems();
                int totalSlots = Math.Max(1, inv.GetWidth() * inv.GetHeight());
                sb.Append("\n<color=#CCCCCC>Slots: ").Append(usedSlots).Append('/').Append(totalSlots).Append("</color>");

                __result = sb.ToString();
            }
        }

        [HarmonyPatch(typeof(Hud), "UpdateCrosshair")]
        internal static class HudUpdateCrosshairPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Hud __instance, Player player)
            {
                if (__instance == null || player == null || player != Player.m_localPlayer)
                {
                    HideHoverStrip();
                    return;
                }

                int limit = Mathf.Clamp(ModConfig.HoverTopItemsCount.Value, 0, MaxPreviewIcons);
                if (limit <= 0 || TextViewer.instance.IsVisible() || InventoryGui.IsVisible())
                {
                    HideHoverStrip();
                    return;
                }

                GameObject? hoverGo = player.GetHoverObject();
                Container? container = hoverGo != null ? hoverGo.GetComponentInParent<Container>() : null;
                if (container == null || !container)
                {
                    HideHoverStrip();
                    return;
                }

                if (!FeatureGate.Evaluate(QoLFeature.ChestVisibility, player, container.transform.position).Allowed)
                {
                    HideHoverStrip();
                    return;
                }

                if (!ContainerRegistry.CheckContainerAccess(container, player.GetPlayerID())
                    || !PrivateArea.CheckAccess(container.transform.position, 0f, false, false))
                {
                    HideHoverStrip();
                    return;
                }

                ContainerLoadGuard.EnsureLoadedForReadOrWrite(container);
                Inventory? inv = container.GetInventory();
                if (inv == null || inv.NrOfItems() == 0)
                {
                    HideHoverStrip();
                    return;
                }

                EnsureHoverStripCreated(__instance);
                if (_hoverStripRoot == null || _hoverStripRect == null)
                {
                    return;
                }

                int hash = ComputeInventoryHash(inv);
                if (!ReferenceEquals(container, _lastHoveredContainer) || limit != _lastHoveredLimit || hash != _lastHoveredItemHash)
                {
                    _lastHoveredContainer = container;
                    _lastHoveredLimit = limit;
                    _lastHoveredItemHash = hash;

                    TopItemMap.Clear();
                    TopItemList.Clear();

                    List<ItemDrop.ItemData> items = inv.GetAllItems();
                    for (int i = 0; i < items.Count; i++)
                    {
                        ItemDrop.ItemData item = items[i];
                        if (item == null || item.m_stack <= 0 || item.m_shared == null)
                        {
                            continue;
                        }

                        string key = item.m_shared.m_name ?? string.Empty;
                        if (TopItemMap.TryGetValue(key, out TopItemEntry existing))
                        {
                            existing.Count += item.m_stack;
                            if (existing.Icon == null)
                            {
                                existing.Icon = item.GetIcon();
                            }
                            TopItemMap[key] = existing;
                        }
                        else
                        {
                            TopItemMap[key] = new TopItemEntry
                            {
                                Icon = item.GetIcon(),
                                Count = item.m_stack
                            };
                        }
                    }

                    foreach (TopItemEntry entry in TopItemMap.Values)
                    {
                        TopItemList.Add(entry);
                    }

                    TopItemList.Sort((a, b) => b.Count.CompareTo(a.Count));

                    int showCount = Math.Min(limit, TopItemList.Count);
                    for (int i = 0; i < HoverIconSlots.Count; i++)
                    {
                        HoverIconSlot slot = HoverIconSlots[i];
                        if (i < showCount)
                        {
                            TopItemEntry entry = TopItemList[i];
                            slot.Icon.sprite = entry.Icon;
                            slot.Icon.enabled = entry.Icon != null;
                            slot.CountText.text = FormatCompactCount(entry.Count);
                            slot.Root.SetActive(true);
                        }
                        else
                        {
                            slot.Root.SetActive(false);
                        }
                    }

                    if (_overflowBadgeGo != null && _overflowBadgeText != null)
                    {
                        int overflow = TopItemList.Count - showCount;
                        if (overflow > 0)
                        {
                            _overflowBadgeText.text = $"+{overflow}";
                            _overflowBadgeGo.SetActive(true);
                        }
                        else
                        {
                            _overflowBadgeGo.SetActive(false);
                        }
                    }
                }

                // Position cleanly below hover text, flush with its left edge
                if (__instance.m_hoverName != null)
                {
                    __instance.m_hoverName.ForceMeshUpdate(false, false);
                    Bounds tb = __instance.m_hoverName.textBounds;
                    _hoverStripRect.localPosition = new Vector3(tb.min.x, tb.min.y - 6f, 0f);
                }

                if (!_hoverStripRoot.activeSelf)
                {
                    _hoverStripRoot.SetActive(true);
                }
            }
        }

        [HarmonyPatch(typeof(Hud), "OnDestroy")]
        internal static class HudOnDestroyPatch
        {
            [HarmonyPrefix]
            private static void Prefix()
            {
                DestroyHoverPreviewUi();
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "Awake")]
        internal static class InventoryGuiAwakePatch
        {
            [HarmonyPostfix]
            private static void Postfix(InventoryGui __instance)
            {
                DestroyButtons();
                EnsureButtonsCreated(__instance);
                RefreshButtons();
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show))]
        internal static class InventoryGuiShowPatch
        {
            [HarmonyPostfix]
            private static void Postfix()
            {
                RefreshButtons();
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "UpdateContainer")]
        internal static class InventoryGuiUpdateContainerPatch
        {
            [HarmonyPostfix]
            private static void Postfix(InventoryGui __instance, Player player)
            {
                if (__instance == null || !__instance.m_container.gameObject.activeSelf || player == null)
                {
                    return;
                }

                Container? open = InventoryUiHelper.GetOpenContainer(__instance);
                if (open == null)
                {
                    return;
                }

                if (!FeatureGate.Evaluate(QoLFeature.ChestVisibility, player, player.transform.position).Allowed)
                {
                    return;
                }

                string label = ContainerRegistry.GetChestCustomLabel(open);
                if (!string.IsNullOrWhiteSpace(label) && __instance.m_containerName != null)
                {
                    __instance.m_containerName.text = $"{label} <size=75%><color=#AAAAAA>({__instance.m_containerName.text})</color></size>";
                }
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.SetupRequirement))]
        internal static class InventoryGuiSetupRequirementPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Transform elementRoot, Piece.Requirement req, bool __result)
            {
                if (__result && elementRoot != null && req != null && req.m_resItem != null)
                {
                    RequirementItemNames[elementRoot] = req.m_resItem.m_itemData.m_shared.m_name;
                }
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "Update")]
        internal static class InventoryGuiUpdateRenameGuardPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(bool __runOriginal)
            {
                if (!__runOriginal)
                {
                    return false;
                }

                // Prevent InventoryGui from consuming Esc/E/Tab while TextInput modal is active for renaming a chest
                if (TextInput.IsVisible() && InventoryGui.IsVisible())
                {
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "Update")]
        internal static class InventoryGuiUpdateSearchHighlightPatch
        {
            [HarmonyPostfix]
            private static void Postfix(InventoryGui __instance)
            {
                if (!InventoryGui.IsVisible() || TextInput.IsVisible() || Console.IsVisible() || Menu.IsVisible())
                {
                    return;
                }

                if ((Chat.instance != null && Chat.instance.HasFocus()) || RecipeSearchModule.IsSearchFocused())
                {
                    return;
                }

                BepInEx.Configuration.KeyboardShortcut shortcut = ModConfig.SearchHighlightShortcut.Value;
                if (shortcut.MainKey == KeyCode.None || !shortcut.IsDown())
                {
                    return;
                }

                Player? player = Player.m_localPlayer;
                if (player == null)
                {
                    return;
                }

                FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.ChestSearchHighlight, player, player.transform.position);
                if (!allowance.Allowed)
                {
                    return;
                }

                string? sharedName = ResolveHoveredItemSharedName(__instance);
                if (string.IsNullOrEmpty(sharedName))
                {
                    return;
                }

                HighlightChestsContainingItem(player, sharedName!, allowance.Range);
            }
        }

        [HarmonyPatch(typeof(Player), "Update")]
        internal static class PlayerUpdateHighlightPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Player __instance)
            {
                if (ActiveGlows.Count == 0 || __instance == null || __instance != Player.m_localPlayer)
                {
                    return;
                }

                MaterialMan? matMan = MaterialMan.instance;
                if (matMan == null)
                {
                    return;
                }

                float now = Time.realtimeSinceStartup;
                float pulse = 0.45f + 0.55f * Mathf.Sin(Time.time * 5.0f);
                Color glowColor = Color.Lerp(new Color(1.0f, 0.78f, 0.15f), new Color(1.0f, 0.96f, 0.55f), pulse);
                Color emission = glowColor * (0.55f + 0.55f * pulse);
                Color tint = Color.Lerp(Color.white, glowColor, 0.35f + 0.25f * pulse);

                for (int i = ActiveGlows.Count - 1; i >= 0; i--)
                {
                    ChestGlowEntry entry = ActiveGlows[i];
                    Container c = entry.Target;
                    if (c == null || !c)
                    {
                        ActiveGlows.RemoveAt(i);
                        continue;
                    }

                    if (now >= entry.ExpiresAt)
                    {
                        matMan.ResetValue(c.gameObject, ShaderProps._EmissionColor);
                        matMan.ResetValue(c.gameObject, ShaderProps._Color);
                        ActiveGlows.RemoveAt(i);
                        continue;
                    }

                    matMan.SetValue(c.gameObject, ShaderProps._EmissionColor, emission);
                    matMan.SetValue(c.gameObject, ShaderProps._Color, tint);
                }
            }
        }

        [HarmonyPatch(typeof(ZNetScene), nameof(ZNetScene.Shutdown))]
        internal static class ZNetSceneShutdownPatch
        {
            [HarmonyPrefix]
            private static void Prefix()
            {
                ClearAllHighlights();
            }
        }
    }
}
