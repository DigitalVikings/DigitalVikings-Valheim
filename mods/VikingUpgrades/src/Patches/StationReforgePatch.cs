#nullable enable
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VikingLib.Stats;
using VikingUpgrades.Configuration;
using VikingUpgrades.Core;
using VikingUpgrades.UI;

namespace VikingUpgrades.Patches
{
    /// <summary>
    /// Adds a station-based Reforge button to <see cref="InventoryGui"/> when inspecting an upgraded
    /// item at a crafting station, allowing players to reset and re-temper its traits.
    /// </summary>
    [HarmonyPatch(typeof(InventoryGui), "UpdateRecipe")]
    internal static class StationReforgePatch
    {
        private sealed class ReforgeButtonState
        {
            public Button? Button;
            public TMP_Text? Label;
            public UITooltip? Tooltip;
            public Player? Player;
            public Recipe? Recipe;
            public ItemDrop.ItemData? ItemData;
            public bool IsResume;
        }

        private static readonly ConditionalWeakTable<InventoryGui, ReforgeButtonState> s_states = new();

        private static readonly FieldInfo? s_selectedRecipeField =
            AccessTools.Field(typeof(InventoryGui), "m_selectedRecipe");
        private static readonly PropertyInfo? s_pairRecipeProp =
            s_selectedRecipeField?.FieldType.GetProperty("Recipe", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo? s_pairRecipeField =
            s_selectedRecipeField?.FieldType.GetField("Recipe", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly PropertyInfo? s_pairItemProp =
            s_selectedRecipeField?.FieldType.GetProperty("ItemData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo? s_pairItemField =
            s_selectedRecipeField?.FieldType.GetField("ItemData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        [HarmonyPostfix]
        private static void PostfixUpdateRecipe(InventoryGui __instance, Player player)
        {
            if (__instance == null) return;

            var state = s_states.GetOrCreateValue(__instance);
            if (state.Button == null)
            {
                TryCreateReforgeButton(__instance, state);
                if (state.Button == null) return;
            }

            if (!ModConfig.ModEnabled.Value || !ModConfig.AllowReforge.Value || player == null)
            {
                state.Button.gameObject.SetActive(false);
                return;
            }

            ExtractSelectedRecipe(__instance, out Recipe? recipe, out ItemDrop.ItemData? itemData);
            CraftingStation? currentStation = player.GetCurrentCraftingStation();

            if (recipe == null ||
                itemData == null ||
                itemData.m_quality < 2 ||
                currentStation == null ||
                currentStation.m_upgrader ||
                !ReforgeService.HasAnyEligibleTrait(itemData))
            {
                state.Button.gameObject.SetActive(false);
                return;
            }

            bool isResume = ItemUpgradeData.GetPendingPicks(itemData) > 0 &&
                            ItemUpgradeData.GetTraits(itemData).Count == 0;

            CraftingStation? requiredStation = recipe.GetRequiredStation(itemData.m_quality);
            bool stationUsable = requiredStation == null || currentStation.CheckUsable(player, showMessage: false);

            state.Player = player;
            state.Recipe = recipe;
            state.ItemData = itemData;
            state.IsResume = isResume;

            state.Button.gameObject.SetActive(true);
            if (state.Label != null)
            {
                state.Label.text = isResume ? "Resume" : "Reforge";
            }

            state.Button.interactable = stationUsable &&
                                        (isResume || ReforgeService.CanAffordReforge(player, recipe)) &&
                                        !UpgradeChoiceModal.IsOpen;

            if (state.Tooltip != null)
            {
                if (isResume)
                {
                    state.Tooltip.m_text = "Resume choosing pending upgrade traits for this item (free).";
                }
                else
                {
                    string tip = "Resets all forged traits while keeping item level, letting you pick them again.\n" +
                                 ReforgeService.FormatCostSummary(player, recipe);
                    if (!stationUsable)
                    {
                        tip += "\n<color=red>Requires matching crafting station.</color>";
                    }
                    state.Tooltip.m_text = tip;
                }
            }
        }

        private static void TryCreateReforgeButton(InventoryGui gui, ReforgeButtonState state)
        {
            Transform? parent = gui.m_variantButton != null ? gui.m_variantButton.transform.parent : null;
            if (parent == null && gui.m_craftButton != null)
            {
                parent = gui.m_craftButton.transform.parent;
            }
            if (parent == null) return;

            var btnGo = new GameObject("ReforgeButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGo.transform.SetParent(parent, false);
            if (gui.m_variantButton != null)
            {
                btnGo.transform.SetSiblingIndex(gui.m_variantButton.transform.GetSiblingIndex() + 1);
            }

            var le = btnGo.GetComponent<LayoutElement>();
            le.preferredWidth = 96f;
            le.preferredHeight = 40f;
            le.minWidth = 88f;
            le.minHeight = 40f;

            var img = btnGo.GetComponent<Image>();
            img.color = new Color(0.28f, 0.20f, 0.12f, 0.96f);

            var btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.colors = new ColorBlock
            {
                normalColor = new Color(0.28f, 0.20f, 0.12f, 0.96f),
                highlightedColor = new Color(0.42f, 0.30f, 0.18f, 1f),
                pressedColor = new Color(0.20f, 0.14f, 0.08f, 1f),
                selectedColor = new Color(0.42f, 0.30f, 0.18f, 1f),
                disabledColor = new Color(0.18f, 0.15f, 0.12f, 0.65f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f
            };
            btn.onClick.AddListener(() => OnReforgeClicked(gui, state));

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(btnGo.transform, false);
            var textRect = (RectTransform)textGo.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            var tmp = textGo.GetComponent<TextMeshProUGUI>();
            if (gui.m_recipeName != null && gui.m_recipeName.font != null)
            {
                tmp.font = gui.m_recipeName.font;
            }
            tmp.text = "Reforge";
            tmp.fontSize = 16f;
            tmp.color = new Color(0.965f, 0.871f, 0.600f, 1f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;

            var tooltip = btnGo.AddComponent<UITooltip>();
            tooltip.m_topic = "Reforge";
            if (gui.m_craftButton != null)
            {
                var craftTip = gui.m_craftButton.GetComponent<UITooltip>();
                if (craftTip != null)
                {
                    tooltip.m_tooltipPrefab = craftTip.m_tooltipPrefab;
                }
            }

            btnGo.SetActive(false);

            state.Button = btn;
            state.Label = tmp;
            state.Tooltip = tooltip;
        }

        private static void OnReforgeClicked(InventoryGui gui, ReforgeButtonState state)
        {
            Player? player = state.Player;
            Recipe? recipe = state.Recipe;
            ItemDrop.ItemData? itemData = state.ItemData;

            if (!ModConfig.ModEnabled.Value || !ModConfig.AllowReforge.Value) return;
            if (player == null || recipe == null || itemData == null || itemData.m_quality < 2) return;
            if (UpgradeChoiceModal.IsOpen) return;

            var inv = player.GetInventory();
            if (inv == null || !inv.ContainsItem(itemData)) return;

            CraftingStation? currentStation = player.GetCurrentCraftingStation();
            if (currentStation == null || currentStation.m_upgrader) return;

            CraftingStation? requiredStation = recipe.GetRequiredStation(itemData.m_quality);
            if (requiredStation != null && !currentStation.CheckUsable(player, showMessage: false)) return;

            if (!state.IsResume)
            {
                if (!ReforgeService.CanAffordReforge(player, recipe)) return;

                ReforgeService.ConsumeReforgeCosts(player, recipe);
                ItemUpgradeData.BeginReforge(itemData);
                currentStation.m_craftItemDoneEffects.Create(player.transform.position, Quaternion.identity);
                VanillaEquipmentAdapter.SyncEquipment(player);
            }

            UpgradeChoiceModal.ShowForItem(itemData, player);
            AccessTools.Method(typeof(InventoryGui), "UpdateCraftingPanel")?.Invoke(gui, null);
        }

        private static void ExtractSelectedRecipe(InventoryGui gui, out Recipe? recipe, out ItemDrop.ItemData? itemData)
        {
            recipe = null;
            itemData = null;
            if (s_selectedRecipeField == null) return;

            object? pair = s_selectedRecipeField.GetValue(gui);
            if (pair == null) return;

            recipe = s_pairRecipeProp != null
                ? s_pairRecipeProp.GetValue(pair) as Recipe
                : s_pairRecipeField?.GetValue(pair) as Recipe;

            itemData = s_pairItemProp != null
                ? s_pairItemProp.GetValue(pair) as ItemDrop.ItemData
                : s_pairItemField?.GetValue(pair) as ItemDrop.ItemData;
        }
    }
}
