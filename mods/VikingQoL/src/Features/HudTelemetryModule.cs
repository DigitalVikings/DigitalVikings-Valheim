using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL.Features
{
    public static class HudTelemetryModule
    {
        private static GameObject? _clockPanel;
        private static TMP_Text? _clockText;
        private static RectTransform? _clockRect;

        private static GameObject? _inventoryPanel;
        private static TMP_Text? _inventoryText;
        private static RectTransform? _inventoryRect;

        private static int _lastDay = -1;
        private static int _lastMinute = -1;
        private static int _lastWeight = -1;
        private static int _lastMaxWeight = -1;
        private static int _lastFreeSlots = -1;
        private static bool _lastOverweight;

        private static TMP_FontAsset? GetHudFont()
        {
            if (Minimap.instance != null && Minimap.instance.m_biomeNameSmall != null)
            {
                return Minimap.instance.m_biomeNameSmall.font;
            }

            if (Hud.instance != null && Hud.instance.m_healthText != null)
            {
                return Hud.instance.m_healthText.font;
            }

            return null;
        }

        private static void EnsureUiCreated()
        {
            if (Minimap.instance == null || Minimap.instance.m_smallRoot == null)
            {
                return;
            }

            Transform parent = Minimap.instance.m_smallRoot.transform;
            TMP_FontAsset? font = GetHudFont();

            if (_clockPanel == null)
            {
                CreateTelemetryPill(
                    parent,
                    "VQoL_HudClockTelemetry",
                    new Vector2(0f, -4f),
                    font,
                    out _clockPanel,
                    out _clockRect,
                    out _clockText);
            }

            if (_inventoryPanel == null)
            {
                CreateTelemetryPill(
                    parent,
                    "VQoL_HudInventoryTelemetry",
                    new Vector2(0f, -28f),
                    font,
                    out _inventoryPanel,
                    out _inventoryRect,
                    out _inventoryText);
            }
        }

        private static void CreateTelemetryPill(
            Transform parent,
            string name,
            Vector2 anchoredPos,
            TMP_FontAsset? font,
            out GameObject panel,
            out RectTransform rect,
            out TMP_Text text)
        {
            panel = new GameObject(name, typeof(RectTransform));
            panel.transform.SetParent(parent, worldPositionStays: false);

            rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = new Vector2(186f, 22f);

            Image bg = panel.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.05f, 0.06f, 0.55f);
            bg.raycastTarget = false;

            var textGo = new GameObject("Label", typeof(RectTransform));
            textGo.transform.SetParent(panel.transform, worldPositionStays: false);

            RectTransform textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(6f, 1f);
            textRect.offsetMax = new Vector2(-6f, -1f);

            TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
            }
            tmp.fontSize = 13f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.95f, 0.91f, 0.80f, 1f);
            tmp.raycastTarget = false;

            text = tmp;
        }

        public static void DestroyUi()
        {
            if (_clockPanel != null)
            {
                Object.Destroy(_clockPanel);
                _clockPanel = null;
                _clockRect = null;
                _clockText = null;
            }

            if (_inventoryPanel != null)
            {
                Object.Destroy(_inventoryPanel);
                _inventoryPanel = null;
                _inventoryRect = null;
                _inventoryText = null;
            }

            _lastDay = -1;
            _lastMinute = -1;
            _lastWeight = -1;
            _lastMaxWeight = -1;
            _lastFreeSlots = -1;
            _lastOverweight = false;
        }

        private static void UpdateClockReadout(bool show)
        {
            if (_clockPanel == null || _clockText == null)
            {
                return;
            }

            if (!show || EnvMan.instance == null)
            {
                if (_clockPanel.activeSelf)
                {
                    _clockPanel.SetActive(false);
                }
                return;
            }

            if (!_clockPanel.activeSelf)
            {
                _clockPanel.SetActive(true);
            }

            int day = EnvMan.instance.GetDay() + 1;
            float frac = Mathf.Repeat(EnvMan.instance.GetDayFraction(), 1f);
            int totalMinutes = Mathf.FloorToInt(frac * 1440f);
            int hour = (totalMinutes / 60) % 24;
            int minute = totalMinutes % 60;

            if (day != _lastDay || totalMinutes != _lastMinute)
            {
                _lastDay = day;
                _lastMinute = totalMinutes;
                _clockText.text = $"Day {day}  -  {hour:00}:{minute:00}";
            }
        }

        private static void UpdateInventoryReadout(Player player, bool show, bool clockVisible)
        {
            if (_inventoryPanel == null || _inventoryText == null || _inventoryRect == null)
            {
                return;
            }

            Inventory? inv = player.GetInventory();
            if (!show || inv == null)
            {
                if (_inventoryPanel.activeSelf)
                {
                    _inventoryPanel.SetActive(false);
                }
                return;
            }

            if (!_inventoryPanel.activeSelf)
            {
                _inventoryPanel.SetActive(true);
            }

            float targetY = clockVisible ? -28f : -4f;
            if (!Mathf.Approximately(_inventoryRect.anchoredPosition.y, targetY))
            {
                _inventoryRect.anchoredPosition = new Vector2(0f, targetY);
            }

            int weight = Mathf.CeilToInt(inv.GetTotalWeight());
            int maxWeight = Mathf.CeilToInt(player.GetMaxCarryWeight());
            int freeSlots = inv.GetEmptySlots();
            bool overweight = weight > maxWeight;

            if (weight != _lastWeight
                || maxWeight != _lastMaxWeight
                || freeSlots != _lastFreeSlots
                || overweight != _lastOverweight)
            {
                _lastWeight = weight;
                _lastMaxWeight = maxWeight;
                _lastFreeSlots = freeSlots;
                _lastOverweight = overweight;

                _inventoryText.text = overweight
                    ? $"<color=#FF6868>{weight}</color>/{maxWeight}  |  {freeSlots} Free"
                    : $"{weight}/{maxWeight}  |  {freeSlots} Free";
            }
        }

        [HarmonyPatch(typeof(Hud), "Update")]
        internal static class HudUpdatePatch
        {
            [HarmonyPostfix]
            private static void Postfix(Hud __instance)
            {
                if (__instance == null || !__instance)
                {
                    return;
                }

                Player? player = Player.m_localPlayer;
                bool hudVisible = __instance.IsVisible() && player != null && !player.IsDead();

                if (!hudVisible || player == null)
                {
                    if (_clockPanel != null && _clockPanel.activeSelf)
                    {
                        _clockPanel.SetActive(false);
                    }
                    if (_inventoryPanel != null && _inventoryPanel.activeSelf)
                    {
                        _inventoryPanel.SetActive(false);
                    }
                    return;
                }

                if (!FeatureGate.Evaluate(QoLFeature.HudTelemetry, player, player.transform.position).Allowed)
                {
                    if (_clockPanel != null && _clockPanel.activeSelf)
                    {
                        _clockPanel.SetActive(false);
                    }
                    if (_inventoryPanel != null && _inventoryPanel.activeSelf)
                    {
                        _inventoryPanel.SetActive(false);
                    }
                    return;
                }

                EnsureUiCreated();

                bool showClock = ModConfig.ShowClockTelemetry.Value && EnvMan.instance != null;
                bool showInventory = ModConfig.ShowInventoryTelemetry.Value;

                UpdateClockReadout(showClock);
                UpdateInventoryReadout(player, showInventory, showClock);
            }
        }

        [HarmonyPatch(typeof(Hud), "OnDestroy")]
        internal static class HudOnDestroyPatch
        {
            [HarmonyPrefix]
            private static void Prefix()
            {
                DestroyUi();
            }
        }
    }
}
