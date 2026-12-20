using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL.Features
{
    public static class RecipeSearchModule
    {
        private static readonly FieldInfo? AvailableRecipesField =
            AccessTools.Field(typeof(InventoryGui), "m_availableRecipes");

        private static readonly FieldInfo? RecipeListBaseSizeField =
            AccessTools.Field(typeof(InventoryGui), "m_recipeListBaseSize");

        private static readonly Action<InventoryGui, bool>? UpdateCraftingPanelDelegate =
            CreateUpdateCraftingPanelDelegate();

        private static PropertyInfo? _pairRecipeProp;
        private static PropertyInfo? _pairItemDataProp;
        private static PropertyInfo? _pairElementProp;
        private static PropertyInfo? _pairCanCraftProp;

        private static readonly List<Recipe> FilteredRecipeBuffer = new List<Recipe>(128);
        private static readonly List<object> CraftableBuffer = new List<object>(128);
        private static readonly List<object> NonCraftableBuffer = new List<object>(128);

        private static GameObject? _barRoot;
        private static GameObject? _searchInputGo;
        private static RectTransform? _searchInputRect;
        private static TMP_InputField? _searchInput;
        private static Button? _clearButton;
        private static GameObject? _craftableToggleGo;
        private static RectTransform? _craftableToggleRect;
        private static Button? _craftableToggleButton;
        private static TMP_Text? _craftableToggleLabel;
        private static Image? _craftableToggleBg;

        private static string _searchQuery = string.Empty;
        private static bool _craftableOnly;
        private static int _suppressEscapeUntilFrame = -1;
        private static bool? _incompatibleUiLoaded;

        private static Action<InventoryGui, bool>? CreateUpdateCraftingPanelDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(InventoryGui), "UpdateCraftingPanel", new[] { typeof(bool) });
            return m != null ? (Action<InventoryGui, bool>)Delegate.CreateDelegate(typeof(Action<InventoryGui, bool>), m) : null;
        }

        public static bool IsIncompatibleUiModLoaded()
        {
            if (_incompatibleUiLoaded.HasValue)
            {
                return _incompatibleUiLoaded.Value;
            }

            foreach (string key in Chainloader.PluginInfos.Keys)
            {
                if (key.IndexOf("ZenUI", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _incompatibleUiLoaded = true;
                    return true;
                }
            }

            _incompatibleUiLoaded = false;
            return false;
        }

        public static bool IsSearchFocused()
        {
            return _searchInput != null && _searchInput.gameObject.activeInHierarchy && _searchInput.isFocused;
        }

        public static void EnsureUiCreated(InventoryGui gui)
        {
            if (gui == null || !gui || _barRoot != null || gui.m_crafting == null || IsIncompatibleUiModLoaded())
            {
                return;
            }

            _barRoot = new GameObject("VQoL_RecipeSearchBar", typeof(RectTransform));
            _barRoot.transform.SetParent(gui.m_crafting, worldPositionStays: false);

            var barRect = _barRoot.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0f, 1f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(0.5f, 0f);
            barRect.anchoredPosition = new Vector2(0f, 6f);
            barRect.sizeDelta = new Vector2(0f, 30f);

            Sprite? bgSprite = gui.m_craftButton != null && gui.m_craftButton.image != null
                ? gui.m_craftButton.image.sprite
                : null;
            TMP_FontAsset? font = gui.m_recipeName != null ? gui.m_recipeName.font : null;

            Image barBg = _barRoot.AddComponent<Image>();
            barBg.sprite = bgSprite;
            barBg.type = bgSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            barBg.color = new Color(0.08f, 0.08f, 0.09f, 0.90f);

            // Search Input Field
            _searchInputGo = new GameObject("SearchInput", typeof(RectTransform));
            _searchInputGo.transform.SetParent(_barRoot.transform, worldPositionStays: false);
            _searchInputRect = _searchInputGo.GetComponent<RectTransform>();
            _searchInputRect.anchorMin = new Vector2(0f, 0f);
            _searchInputRect.anchorMax = new Vector2(0.68f, 1f);
            _searchInputRect.offsetMin = new Vector2(4f, 3f);
            _searchInputRect.offsetMax = new Vector2(-2f, -3f);

            Image inputBg = _searchInputGo.AddComponent<Image>();
            inputBg.color = new Color(0.03f, 0.03f, 0.04f, 0.85f);

            var textAreaGo = new GameObject("TextArea", typeof(RectTransform));
            textAreaGo.transform.SetParent(_searchInputGo.transform, worldPositionStays: false);
            var textAreaRect = textAreaGo.GetComponent<RectTransform>();
            textAreaRect.anchorMin = Vector2.zero;
            textAreaRect.anchorMax = Vector2.one;
            textAreaRect.offsetMin = new Vector2(8f, 2f);
            textAreaRect.offsetMax = new Vector2(-24f, -2f);
            textAreaGo.AddComponent<RectMask2D>();

            var placeholderGo = new GameObject("Placeholder", typeof(RectTransform));
            placeholderGo.transform.SetParent(textAreaGo.transform, worldPositionStays: false);
            var phRect = placeholderGo.GetComponent<RectTransform>();
            phRect.anchorMin = Vector2.zero;
            phRect.anchorMax = Vector2.one;
            phRect.offsetMin = Vector2.zero;
            phRect.offsetMax = Vector2.zero;

            TextMeshProUGUI phText = placeholderGo.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                phText.font = font;
            }
            phText.text = "Search recipes...";
            phText.fontSize = 14f;
            phText.fontStyle = FontStyles.Italic;
            phText.color = new Color(0.7f, 0.7f, 0.7f, 0.6f);
            phText.alignment = TextAlignmentOptions.MidlineLeft;
            phText.raycastTarget = false;

            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.transform.SetParent(textAreaGo.transform, worldPositionStays: false);
            var txtRect = textGo.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = Vector2.zero;
            txtRect.offsetMax = Vector2.zero;

            TextMeshProUGUI valueText = textGo.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                valueText.font = font;
            }
            valueText.text = string.Empty;
            valueText.fontSize = 14f;
            valueText.color = Color.white;
            valueText.alignment = TextAlignmentOptions.MidlineLeft;
            valueText.raycastTarget = false;

            _searchInput = _searchInputGo.AddComponent<TMP_InputField>();
            _searchInput.textViewport = textAreaRect;
            _searchInput.textComponent = valueText;
            _searchInput.placeholder = phText;
            _searchInput.characterLimit = 40;
            _searchInput.lineType = TMP_InputField.LineType.SingleLine;
            _searchInput.onValueChanged.AddListener(OnSearchTextChanged);

            // Clear button inside search field
            var clearGo = new GameObject("ClearButton", typeof(RectTransform));
            clearGo.transform.SetParent(_searchInputGo.transform, worldPositionStays: false);
            var clearRect = clearGo.GetComponent<RectTransform>();
            clearRect.anchorMin = new Vector2(1f, 0f);
            clearRect.anchorMax = new Vector2(1f, 1f);
            clearRect.pivot = new Vector2(1f, 0.5f);
            clearRect.anchoredPosition = new Vector2(-2f, 0f);
            clearRect.sizeDelta = new Vector2(20f, 0f);

            Image clearImg = clearGo.AddComponent<Image>();
            clearImg.color = new Color(0.2f, 0.2f, 0.22f, 0.6f);

            _clearButton = clearGo.AddComponent<Button>();
            _clearButton.targetGraphic = clearImg;
            _clearButton.onClick.AddListener(ClearSearchAndRefresh);

            var clearTxtGo = new GameObject("Label", typeof(RectTransform));
            clearTxtGo.transform.SetParent(clearGo.transform, worldPositionStays: false);
            var clearTxtRect = clearTxtGo.GetComponent<RectTransform>();
            clearTxtRect.anchorMin = Vector2.zero;
            clearTxtRect.anchorMax = Vector2.one;
            clearTxtRect.offsetMin = Vector2.zero;
            clearTxtRect.offsetMax = Vector2.zero;
            TextMeshProUGUI clearTxt = clearTxtGo.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                clearTxt.font = font;
            }
            clearTxt.text = "X";
            clearTxt.fontSize = 12f;
            clearTxt.color = new Color(0.9f, 0.8f, 0.7f, 1f);
            clearTxt.alignment = TextAlignmentOptions.Center;
            clearTxt.raycastTarget = false;

            // Craftable filter toggle button
            _craftableToggleGo = new GameObject("CraftableToggle", typeof(RectTransform));
            _craftableToggleGo.transform.SetParent(_barRoot.transform, worldPositionStays: false);
            _craftableToggleRect = _craftableToggleGo.GetComponent<RectTransform>();
            _craftableToggleRect.anchorMin = new Vector2(0.68f, 0f);
            _craftableToggleRect.anchorMax = new Vector2(1f, 1f);
            _craftableToggleRect.offsetMin = new Vector2(2f, 3f);
            _craftableToggleRect.offsetMax = new Vector2(-4f, -3f);

            _craftableToggleBg = _craftableToggleGo.AddComponent<Image>();
            _craftableToggleBg.sprite = bgSprite;
            _craftableToggleBg.type = bgSprite != null ? Image.Type.Sliced : Image.Type.Simple;

            _craftableToggleButton = _craftableToggleGo.AddComponent<Button>();
            _craftableToggleButton.targetGraphic = _craftableToggleBg;
            _craftableToggleButton.onClick.AddListener(OnToggleCraftableOnly);

            var toggleTxtGo = new GameObject("Label", typeof(RectTransform));
            toggleTxtGo.transform.SetParent(_craftableToggleGo.transform, worldPositionStays: false);
            var toggleTxtRect = toggleTxtGo.GetComponent<RectTransform>();
            toggleTxtRect.anchorMin = Vector2.zero;
            toggleTxtRect.anchorMax = Vector2.one;
            toggleTxtRect.offsetMin = new Vector2(4f, 0f);
            toggleTxtRect.offsetMax = new Vector2(-4f, 0f);

            _craftableToggleLabel = toggleTxtGo.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                _craftableToggleLabel.font = font;
            }
            _craftableToggleLabel.fontSize = 13f;
            _craftableToggleLabel.alignment = TextAlignmentOptions.Center;
            _craftableToggleLabel.raycastTarget = false;

            UpdateCraftableButtonVisual();
        }

        public static void RefreshUi()
        {
            Player? player = Player.m_localPlayer;
            bool notBlocked = player != null && !IsIncompatibleUiModLoaded();
            bool searchAllowed = notBlocked && FeatureGate.Evaluate(QoLFeature.RecipeSearch, player!, player!.transform.position).Allowed;
            bool filterAllowed = notBlocked && FeatureGate.Evaluate(QoLFeature.CraftableFilter, player!, player!.transform.position).Allowed;
            bool anyAllowed = searchAllowed || filterAllowed;

            if (anyAllowed && InventoryGui.instance != null)
            {
                EnsureUiCreated(InventoryGui.instance);
            }

            if (_barRoot != null)
            {
                _barRoot.SetActive(anyAllowed);
            }

            if (_searchInputGo != null && _searchInputRect != null)
            {
                _searchInputGo.SetActive(searchAllowed);
                if (searchAllowed)
                {
                    _searchInputRect.anchorMin = new Vector2(0f, 0f);
                    _searchInputRect.anchorMax = filterAllowed ? new Vector2(0.68f, 1f) : new Vector2(1f, 1f);
                    _searchInputRect.offsetMin = new Vector2(4f, 3f);
                    _searchInputRect.offsetMax = filterAllowed ? new Vector2(-2f, -3f) : new Vector2(-4f, -3f);
                }
            }

            if (_craftableToggleGo != null && _craftableToggleRect != null)
            {
                _craftableToggleGo.SetActive(filterAllowed);
                if (filterAllowed)
                {
                    _craftableToggleRect.anchorMin = searchAllowed ? new Vector2(0.68f, 0f) : new Vector2(0f, 0f);
                    _craftableToggleRect.anchorMax = new Vector2(1f, 1f);
                    _craftableToggleRect.offsetMin = searchAllowed ? new Vector2(2f, 3f) : new Vector2(4f, 3f);
                    _craftableToggleRect.offsetMax = new Vector2(-4f, -3f);
                }
            }

            if (_clearButton != null)
            {
                _clearButton.gameObject.SetActive(searchAllowed && !string.IsNullOrEmpty(_searchQuery));
            }

            UpdateCraftableButtonVisual();
        }

        public static void DestroyUi()
        {
            _searchQuery = string.Empty;
            _craftableOnly = false;
            _searchInputGo = null;
            _searchInputRect = null;
            _searchInput = null;
            _clearButton = null;
            _craftableToggleGo = null;
            _craftableToggleRect = null;
            _craftableToggleButton = null;
            _craftableToggleLabel = null;
            _craftableToggleBg = null;

            if (_barRoot != null)
            {
                UnityEngine.Object.Destroy(_barRoot);
                _barRoot = null;
            }
        }

        private static void OnSearchTextChanged(string value)
        {
            _searchQuery = (value ?? string.Empty).Trim();
            if (_clearButton != null)
            {
                _clearButton.gameObject.SetActive(!string.IsNullOrEmpty(_searchQuery));
            }

            RefreshRecipePanel();
        }

        private static void ClearSearchAndRefresh()
        {
            ResetSearchState(blur: true);
            RefreshRecipePanel();
        }

        private static void OnToggleCraftableOnly()
        {
            _craftableOnly = !_craftableOnly;
            UpdateCraftableButtonVisual();
            RefreshRecipePanel();
        }

        private static void UpdateCraftableButtonVisual()
        {
            if (_craftableToggleLabel != null)
            {
                _craftableToggleLabel.text = _craftableOnly ? "Craftable: ON" : "Craftable: OFF";
                _craftableToggleLabel.color = _craftableOnly ? new Color(1f, 0.88f, 0.45f, 1f) : new Color(0.85f, 0.85f, 0.85f, 1f);
            }

            if (_craftableToggleBg != null)
            {
                _craftableToggleBg.color = _craftableOnly
                    ? new Color(0.28f, 0.24f, 0.12f, 0.95f)
                    : new Color(0.14f, 0.14f, 0.16f, 0.88f);
            }
        }

        private static void RefreshRecipePanel()
        {
            InventoryGui? gui = InventoryGui.instance;
            if (gui != null && gui && InventoryGui.IsVisible() && Player.m_localPlayer != null)
            {
                UpdateCraftingPanelDelegate?.Invoke(gui, false);
            }
        }

        private static void ResetSearchState(bool blur)
        {
            _searchQuery = string.Empty;
            if (_searchInput != null)
            {
                _searchInput.SetTextWithoutNotify(string.Empty);
                if (blur)
                {
                    BlurInputField();
                }
            }

            if (_clearButton != null)
            {
                _clearButton.gameObject.SetActive(false);
            }
        }

        private static void BlurInputField()
        {
            if (_searchInput == null)
            {
                return;
            }

            if (_searchInput.isFocused)
            {
                _searchInput.DeactivateInputField();
            }

            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == _searchInput.gameObject)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private static void EnsurePairReflection(object pair)
        {
            if (_pairCanCraftProp != null)
            {
                return;
            }

            Type t = pair.GetType();
            _pairRecipeProp = t.GetProperty("Recipe", BindingFlags.Public | BindingFlags.Instance);
            _pairItemDataProp = t.GetProperty("ItemData", BindingFlags.Public | BindingFlags.Instance);
            _pairElementProp = t.GetProperty("InterfaceElement", BindingFlags.Public | BindingFlags.Instance);
            _pairCanCraftProp = t.GetProperty("CanCraft", BindingFlags.Public | BindingFlags.Instance);
        }

        [HarmonyPatch(typeof(InventoryGui), "Awake")]
        internal static class InventoryGuiAwakePatch
        {
            [HarmonyPostfix]
            private static void Postfix(InventoryGui __instance)
            {
                if (IsIncompatibleUiModLoaded())
                {
                    return;
                }

                DestroyUi();
                EnsureUiCreated(__instance);
                RefreshUi();
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show))]
        internal static class InventoryGuiShowPatch
        {
            [HarmonyPrefix]
            private static void Prefix()
            {
                if (IsIncompatibleUiModLoaded())
                {
                    return;
                }

                Player? player = Player.m_localPlayer;
                bool filterAllowed = player != null && FeatureGate.Evaluate(QoLFeature.CraftableFilter, player, player.transform.position).Allowed;
                _craftableOnly = filterAllowed && ModConfig.CraftableOnlyToggleDefault.Value;
                ResetSearchState(blur: true);
            }

            [HarmonyPostfix]
            private static void Postfix()
            {
                if (IsIncompatibleUiModLoaded())
                {
                    return;
                }

                RefreshUi();
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Hide))]
        internal static class InventoryGuiHidePatch
        {
            [HarmonyPostfix]
            private static void Postfix()
            {
                ResetSearchState(blur: true);
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "Update")]
        internal static class InventoryGuiUpdatePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(bool __runOriginal)
            {
                if (!__runOriginal)
                {
                    return false;
                }

                if (IsIncompatibleUiModLoaded() || !InventoryGui.IsVisible())
                {
                    return true;
                }

                if (!IsSearchFocused())
                {
                    return true;
                }

                if (ZInput.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Escape))
                {
                    BlurInputField();
                    _suppressEscapeUntilFrame = Time.frameCount + 1;
                    return false;
                }

                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    BlurInputField();
                    return false;
                }

                if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
                {
                    if (_searchInputRect != null && !RectTransformUtility.RectangleContainsScreenPoint(_searchInputRect, Input.mousePosition))
                    {
                        BlurInputField();
                        return true;
                    }
                }

                // Consume keyboard events cleanly while typing in search bar so E / Tab do not close InventoryGui.
                return false;
            }
        }

        [HarmonyPatch(typeof(Player), "TakeInput")]
        internal static class PlayerTakeInputPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Player __instance, ref bool __result)
            {
                if (__result && __instance == Player.m_localPlayer && IsSearchFocused())
                {
                    __result = false;
                }
            }
        }

        [HarmonyPatch(typeof(PlayerController), "TakeInput")]
        internal static class PlayerControllerTakeInputPatch
        {
            [HarmonyPostfix]
            private static void Postfix(ref bool __result)
            {
                if (__result && IsSearchFocused())
                {
                    __result = false;
                }
            }
        }

        [HarmonyPatch(typeof(BuildUi), nameof(BuildUi.SearchFieldFocused), MethodType.Getter)]
        internal static class BuildUiSearchFocusPatch
        {
            [HarmonyPostfix]
            private static void Postfix(ref bool __result)
            {
                if (!__result && IsSearchFocused())
                {
                    __result = true;
                }
            }
        }

        [HarmonyPatch(typeof(Chat), "Update")]
        internal static class ChatUpdatePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(bool __runOriginal)
            {
                if (!__runOriginal)
                {
                    return false;
                }

                return !IsSearchFocused();
            }
        }

        [HarmonyPatch(typeof(Menu), "Update")]
        internal static class MenuUpdatePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(bool __runOriginal)
            {
                if (!__runOriginal)
                {
                    return false;
                }

                if (IsSearchFocused() || Time.frameCount <= _suppressEscapeUntilFrame)
                {
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "UpdateRecipeList")]
        internal static class InventoryGuiUpdateRecipeListPatch
        {
            [HarmonyPrefix]
            private static void Prefix(ref List<Recipe> recipes)
            {
                if (IsIncompatibleUiModLoaded() || recipes == null || recipes.Count == 0)
                {
                    return;
                }

                Player? player = Player.m_localPlayer;
                if (player == null || !FeatureGate.Evaluate(QoLFeature.CraftableFilter, player, player.transform.position).Allowed)
                {
                    return;
                }

                if (string.IsNullOrEmpty(_searchQuery))
                {
                    return;
                }

                FilteredRecipeBuffer.Clear();
                Localization? loc = Localization.instance;
                for (int i = 0; i < recipes.Count; i++)
                {
                    Recipe recipe = recipes[i];
                    if (recipe == null || recipe.m_item == null)
                    {
                        continue;
                    }

                    string rawName = recipe.m_item.m_itemData.m_shared.m_name ?? string.Empty;
                    string displayName = loc != null ? loc.Localize(rawName) : rawName;
                    if (displayName.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        FilteredRecipeBuffer.Add(recipe);
                    }
                }

                recipes = FilteredRecipeBuffer;
            }

            [HarmonyPostfix]
            private static void Postfix(InventoryGui __instance)
            {
                if (IsIncompatibleUiModLoaded() || __instance == null || AvailableRecipesField == null)
                {
                    return;
                }

                Player? player = Player.m_localPlayer;
                if (player == null || !FeatureGate.Evaluate(QoLFeature.CraftableFilter, player, player.transform.position).Allowed)
                {
                    return;
                }

                if (AvailableRecipesField.GetValue(__instance) is not IList list || list.Count == 0)
                {
                    return;
                }

                EnsurePairReflection(list[0]!);
                if (_pairCanCraftProp == null || _pairElementProp == null)
                {
                    return;
                }

                bool modified = false;

                if (_craftableOnly)
                {
                    for (int i = list.Count - 1; i >= 0; i--)
                    {
                        object? entry = list[i];
                        if (entry == null)
                        {
                            continue;
                        }

                        bool canCraft = (bool)_pairCanCraftProp.GetValue(entry)!;
                        if (!canCraft)
                        {
                            if (_pairElementProp.GetValue(entry) is GameObject element && element != null)
                            {
                                UnityEngine.Object.Destroy(element);
                            }
                            list.RemoveAt(i);
                            modified = true;
                        }
                    }
                }

                if (ModConfig.CraftableFirstSort.Value && list.Count > 1 && _pairRecipeProp != null)
                {
                    CraftableBuffer.Clear();
                    NonCraftableBuffer.Clear();

                    for (int i = 0; i < list.Count; i++)
                    {
                        object entry = list[i]!;
                        bool canCraft = (bool)_pairCanCraftProp.GetValue(entry)!;
                        if (!canCraft && _pairRecipeProp.GetValue(entry) is Recipe recipe && recipe != null)
                        {
                            int quality = 1;
                            if (_pairItemDataProp?.GetValue(entry) is ItemDrop.ItemData itemData && itemData != null)
                            {
                                quality = itemData.m_quality + 1;
                            }
                            canCraft = player.HaveRequirements(recipe, false, quality, 1);
                        }

                        if (canCraft)
                        {
                            CraftableBuffer.Add(entry);
                        }
                        else
                        {
                            NonCraftableBuffer.Add(entry);
                        }
                    }

                    if (CraftableBuffer.Count > 0 && NonCraftableBuffer.Count > 0)
                    {
                        list.Clear();
                        for (int i = 0; i < CraftableBuffer.Count; i++)
                        {
                            list.Add(CraftableBuffer[i]);
                        }
                        for (int i = 0; i < NonCraftableBuffer.Count; i++)
                        {
                            list.Add(NonCraftableBuffer[i]);
                        }
                        modified = true;
                    }

                    CraftableBuffer.Clear();
                    NonCraftableBuffer.Clear();
                }

                if (!modified)
                {
                    return;
                }

                float baseSize = RecipeListBaseSizeField != null ? (float)RecipeListBaseSizeField.GetValue(__instance)! : 0f;
                float height = Mathf.Max(baseSize, list.Count * __instance.m_recipeListSpace);
                __instance.m_recipeListRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);

                for (int i = 0; i < list.Count; i++)
                {
                    object? entry = list[i];
                    if (entry != null && _pairElementProp.GetValue(entry) is GameObject element && element != null)
                    {
                        if (element.transform is RectTransform rt)
                        {
                            rt.anchoredPosition = new Vector2(0f, i * (0f - __instance.m_recipeListSpace));
                        }
                    }
                }
            }
        }
    }
}
