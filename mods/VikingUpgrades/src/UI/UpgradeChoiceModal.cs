#nullable enable
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VikingLib.Equipment;
using VikingLib.Stats;
using VikingLib.UI;
using VikingUpgrades.Configuration;
using VikingUpgrades.Core;

namespace VikingUpgrades.UI
{
    /// <summary>
    /// Post-click modal overlay presenting upgrade trait choices after forging an item level.
    /// </summary>
    public sealed class UpgradeChoiceModal : MonoBehaviour
    {
        private static readonly Color ColBackdrop = new(0f, 0f, 0f, 0.65f);
        private static readonly Color ColPanelBg = new(0.106f, 0.082f, 0.063f, 0.96f);
        private static readonly Color ColBorder = new(0.784f, 0.659f, 0.376f, 0.90f);
        private static readonly Color ColCardBg = new(0.165f, 0.125f, 0.094f, 0.98f);
        private static readonly Color ColCardHover = new(0.245f, 0.188f, 0.133f, 1f);
        private static readonly Color ColCardPressed = new(0.125f, 0.095f, 0.070f, 1f);
        private static readonly Color ColGold = new(0.965f, 0.871f, 0.600f, 1f);
        private static readonly Color ColIvory = new(0.980f, 0.949f, 0.882f, 1f);
        private static readonly Color ColMuted = new(0.780f, 0.730f, 0.650f, 1f);
        private static readonly Color ColEffect = new(0.545f, 0.855f, 0.545f, 1f);

        private static UpgradeChoiceModal? s_instance;

        private GameObject? _root;
        private RectTransform? _panelRect;
        private TMP_Text? _titleText;
        private Image? _itemIcon;
        private TMP_Text? _itemNameText;
        private Transform? _choicesHost;
        private TMP_FontAsset? _font;

        private ItemDrop.ItemData? _item;
        private Player? _player;
        private readonly List<UpgradeTraitDefinition> _currentChoices = new();

        public static bool IsOpen => s_instance != null && s_instance._root != null && s_instance._root.activeSelf;

        public static void ShowForItem(ItemDrop.ItemData item, Player player)
        {
            if (item == null || player == null) return;
            if (ItemUpgradeData.GetPendingPicks(item) <= 0) return;

            EnsureInstance();
            s_instance!._item = item;
            s_instance._player = player;
            s_instance.RefreshUI();
        }

        public static void AcceptFirstAndClose()
        {
            if (s_instance == null || !IsOpen) return;

            var item = s_instance._item;
            var player = s_instance._player;

            if (item != null)
            {
                int guard = 0;
                while (ItemUpgradeData.GetPendingPicks(item) > 0 && guard++ < 16)
                {
                    ItemArchetype? archetype = EquipmentRegistry.Resolve(item);
                    var choices = UpgradeTraitRegistry.RollChoices(item, archetype, ModConfig.ChoiceCount.Value);
                    if (choices.Count == 0)
                    {
                        ItemUpgradeData.SetPendingPicks(item, 0);
                        break;
                    }

                    ApplyTraitChoice(item, player, choices[0]);
                }
            }

            s_instance.Hide();
        }

        public static void DestroyInstance()
        {
            if (s_instance != null)
            {
                Destroy(s_instance.gameObject);
                s_instance = null;
            }
        }

        private static void EnsureInstance()
        {
            if (s_instance != null) return;

            var go = new GameObject("VikingUpgrades_ChoiceModal");
            DontDestroyOnLoad(go);

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();

            s_instance = go.AddComponent<UpgradeChoiceModal>();
            s_instance.BuildShell();
        }

        private void BuildShell()
        {
            _font = ResolveFont();

            _root = transform.CreateChild("Backdrop", typeof(RectTransform), typeof(Image));
            var rootRect = (RectTransform)_root.transform;
            rootRect.Fill();
            var backdropImg = _root.GetComponent<Image>();
            backdropImg.color = ColBackdrop;
            backdropImg.raycastTarget = true;

            var borderImg = _root.transform.AddImage("PanelBorder", null, ColBorder);
            _panelRect = borderImg.rectTransform;
            _panelRect.SetAnchors(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 410f));

            var panelImg = borderImg.transform.AddImage("PanelBg", null, ColPanelBg);
            panelImg.rectTransform.Fill(2f, 2f, 2f, 2f);

            var rootLayout = panelImg.gameObject.AddComponent<VerticalLayoutGroup>();
            rootLayout.padding = new RectOffset(24, 24, 20, 18);
            rootLayout.spacing = 14f;
            rootLayout.childAlignment = TextAnchor.UpperCenter;
            rootLayout.childControlWidth = true;
            rootLayout.childControlHeight = false;
            rootLayout.childForceExpandWidth = true;
            rootLayout.childForceExpandHeight = false;

            _titleText = panelImg.transform.AddText("Title", "TEMPER UPGRADE", _font, 24f, ColGold, TextAlignmentOptions.Center);
            _titleText.fontStyle = FontStyles.Bold;
            _titleText.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;

            var itemRow = panelImg.transform.CreateChild("ItemRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            var itemRowLayout = itemRow.GetComponent<HorizontalLayoutGroup>();
            itemRowLayout.spacing = 10f;
            itemRowLayout.childAlignment = TextAnchor.MiddleCenter;
            itemRowLayout.childControlWidth = false;
            itemRowLayout.childControlHeight = false;
            itemRow.AddComponent<LayoutElement>().preferredHeight = 38f;

            _itemIcon = itemRow.transform.AddImage("Icon", null, Color.white);
            _itemIcon.preserveAspect = true;
            var iconLe = _itemIcon.gameObject.AddComponent<LayoutElement>();
            iconLe.preferredWidth = 34f;
            iconLe.preferredHeight = 34f;

            _itemNameText = itemRow.transform.AddText("ItemName", string.Empty, _font, 18f, ColIvory, TextAlignmentOptions.Left);
            var nameLe = _itemNameText.gameObject.AddComponent<LayoutElement>();
            nameLe.preferredHeight = 34f;

            var choicesHostGo = panelImg.transform.CreateChild("ChoicesHost", typeof(RectTransform));
            var hostLe = choicesHostGo.AddComponent<LayoutElement>();
            hostLe.preferredHeight = 235f;
            hostLe.flexibleHeight = 1f;
            _choicesHost = choicesHostGo.transform;

            var footerText = panelImg.transform.AddText("FooterHint", "Select a trait to temper  •  [Esc] selects first choice", _font, 14f, ColMuted, TextAlignmentOptions.Center);
            footerText.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            _root.SetActive(false);
        }

        private void RefreshUI()
        {
            if (_root == null || _item == null || _choicesHost == null) return;

            for (int i = _choicesHost.childCount - 1; i >= 0; i--)
            {
                Destroy(_choicesHost.GetChild(i).gameObject);
            }

            _currentChoices.Clear();
            ItemArchetype? archetype = EquipmentRegistry.Resolve(_item);
            var rolled = UpgradeTraitRegistry.RollChoices(_item, archetype, ModConfig.ChoiceCount.Value);
            _currentChoices.AddRange(rolled);

            if (_currentChoices.Count == 0)
            {
                ItemUpgradeData.SetPendingPicks(_item, 0);
                Hide();
                return;
            }

            int pending = ItemUpgradeData.GetPendingPicks(_item);
            if (_titleText != null)
            {
                _titleText.text = pending > 1
                    ? $"TEMPER UPGRADE ({pending} remaining)"
                    : "TEMPER UPGRADE";
            }

            if (_itemIcon != null)
            {
                _itemIcon.sprite = _item.GetIcon();
                _itemIcon.color = Color.white;
                _itemIcon.enabled = _itemIcon.sprite != null;
            }

            if (_itemNameText != null)
            {
                string rawName = _item.m_shared?.m_name ?? "Item";
                string localized = Localization.instance != null ? Localization.instance.Localize(rawName) : rawName;
                _itemNameText.text = $"{localized}  (Lv {_item.m_quality})";
            }

            bool useScrollList = _currentChoices.Count > 4;
            if (_panelRect != null)
            {
                float width = useScrollList ? 620f : Mathf.Clamp(_currentChoices.Count * 240f + 72f, 520f, 1060f);
                float height = useScrollList ? 520f : 400f;
                _panelRect.sizeDelta = new Vector2(width, height);
            }

            if (useScrollList)
            {
                BuildVerticalScrollChoices();
            }
            else
            {
                BuildHorizontalChoices();
            }

            _root.SetActive(true);
        }

        private void BuildHorizontalChoices()
        {
            if (_choicesHost == null || _item == null) return;

            var rowGo = _choicesHost.CreateChild("HorizontalChoices", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            ((RectTransform)rowGo.transform).Fill();
            var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            for (int i = 0; i < _currentChoices.Count; i++)
            {
                CreateChoiceCard(rowGo.transform, _currentChoices[i], width: 220f, height: 215f);
            }
        }

        private void BuildVerticalScrollChoices()
        {
            if (_choicesHost == null || _item == null) return;

            var scrollGo = _choicesHost.CreateChild("ScrollView", typeof(RectTransform), typeof(ScrollRect), typeof(Image), typeof(Mask));
            ((RectTransform)scrollGo.transform).Fill();
            var maskImg = scrollGo.GetComponent<Image>();
            maskImg.color = new Color(0f, 0f, 0f, 0.15f);
            scrollGo.GetComponent<Mask>().showMaskGraphic = true;

            var contentGo = scrollGo.transform.CreateChild("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            var contentRect = (RectTransform)contentGo.transform;
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0f, 0f);

            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.content = contentRect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 28f;

            for (int i = 0; i < _currentChoices.Count; i++)
            {
                CreateChoiceCard(contentGo.transform, _currentChoices[i], width: 540f, height: 92f);
            }
        }

        private void CreateChoiceCard(Transform parent, UpgradeTraitDefinition def, float width, float height)
        {
            if (_item == null) return;

            var cardImg = parent.AddImage($"Choice_{def.Id}", null, ColCardBg);
            var le = cardImg.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;

            var btn = cardImg.gameObject.AddComponent<Button>();
            btn.targetGraphic = cardImg;
            btn.colors = new ColorBlock
            {
                normalColor = ColCardBg,
                highlightedColor = ColCardHover,
                pressedColor = ColCardPressed,
                selectedColor = ColCardHover,
                disabledColor = ColCardBg,
                colorMultiplier = 1f,
                fadeDuration = 0.08f
            };
            btn.onClick.AddListener(() => OnChoiceClicked(def));

            var vlg = cardImg.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 12, 12);
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            int nextStacks = ItemUpgradeData.GetTraitStacks(_item, def.Id) + 1;
            string title = def.MaxStacks > 1
                ? $"{def.DisplayName} ({nextStacks}/{def.MaxStacks})"
                : def.DisplayName;

            var nameTxt = cardImg.transform.AddText("Name", title, _font, 17f, ColGold, TextAlignmentOptions.Center);
            nameTxt.fontStyle = FontStyles.Bold;
            nameTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            var effectTxt = cardImg.transform.AddText("Effect", def.FormatEffect(_item, nextStacks), _font, 15f, ColEffect, TextAlignmentOptions.Center);
            effectTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            var descTxt = cardImg.transform.AddText("Desc", def.Description, _font, 13f, ColMuted, TextAlignmentOptions.Top);
            descTxt.textWrappingMode = TextWrappingModes.Normal;
            var descLe = descTxt.gameObject.AddComponent<LayoutElement>();
            descLe.flexibleHeight = 1f;
        }

        private void OnChoiceClicked(UpgradeTraitDefinition chosen)
        {
            if (_item == null)
            {
                Hide();
                return;
            }

            ApplyTraitChoice(_item, _player, chosen);

            if (ItemUpgradeData.GetPendingPicks(_item) > 0)
            {
                RefreshUI();
            }
            else
            {
                Hide();
            }
        }

        private static void ApplyTraitChoice(ItemDrop.ItemData item, Player? player, UpgradeTraitDefinition chosen)
        {
            ItemUpgradeData.AddTrait(item, chosen.Id);
            ItemUpgradeData.DecrementPendingPicks(item);
            ItemUpgradeData.AdvanceSeed(item);

            if (item.m_shared != null && item.m_shared.m_useDurability)
            {
                item.m_durability = item.GetMaxDurability();
            }

            if (player != null)
            {
                VanillaEquipmentAdapter.SyncEquipment(player);
            }

            if (InventoryGui.instance != null)
            {
                AccessTools.Method(typeof(InventoryGui), "UpdateCraftingPanel")?.Invoke(InventoryGui.instance, null);
            }
        }

        private void Hide()
        {
            _item = null;
            _player = null;
            _currentChoices.Clear();
            if (_root != null)
            {
                _root.SetActive(false);
            }
        }

        private void Update()
        {
            if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                AcceptFirstAndClose();
            }
        }

        private static TMP_FontAsset? ResolveFont()
        {
            if (InventoryGui.instance != null && InventoryGui.instance.m_recipeName != null && InventoryGui.instance.m_recipeName.font != null)
            {
                return InventoryGui.instance.m_recipeName.font;
            }
            return TMP_Settings.defaultFontAsset;
        }
    }
}
