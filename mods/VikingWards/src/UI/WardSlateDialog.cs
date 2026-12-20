using System;
using System.Collections.Generic;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;
using VikingWards.Configuration;
using VikingWards.Conduits;
using VikingWards.Integration;

namespace VikingWards.UI
{
    [HarmonyPatch(typeof(Menu), "Update")]
    public static class MenuBlockPatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            return !WardSlateDialog.IsOpen();
        }
    }

    public sealed class WardSlateDialog : MonoBehaviour
    {
        private static readonly Color ObsidianBg = new Color(0.06f, 0.05f, 0.08f, 0.96f);
        private static readonly Color InnerCardBg = new Color(0.10f, 0.09f, 0.13f, 0.92f);
        private static readonly Color GoldBorder = new Color(0.84f, 0.68f, 0.34f, 0.95f);
        private static readonly Color GoldText = new Color(0.95f, 0.80f, 0.42f, 1f);
        private static readonly Color SubtleText = new Color(0.75f, 0.72f, 0.68f, 1f);

        private static WardSlateDialog? _instance;
        private static GameObject? _uiRoot;

        private PrivateArea? _targetWard;
        private Player? _player;
        private DeityType _selectedDeity = DeityType.Odin;
        private int _selectedTier = 1;
        private float _openTime;
        private float _nextRefreshTime;

        private Text? _titleText;
        private Text? _subtitleText;
        private RectTransform? _favorBarFill;
        private Image? _favorBarFillImg;
        private Text? _favorBarText;

        private Text? _tierTitleText;
        private Text? _tierDescText;
        private Text? _tierLockText;
        private GameObject? _tierProgressRoot;
        private RectTransform? _tierProgressFill;
        private Text? _tierProgressText;

        private Button? _dedicateBtn;
        private Text? _dedicateBtnText;
        private Button? _channelSafeBtn;
        private Text? _channelSafeBtnText;
        private Button? _channelAllBtn;
        private Text? _channelAllBtnText;

        private readonly List<Image> _deityBtnBorders = new();
        private readonly List<Image> _tierNodeBgs = new();
        private readonly List<Text> _tierNodeTexts = new();

        public static bool IsOpen() => _instance != null && _instance.gameObject.activeSelf;

        public static void Open(PrivateArea ward, Player player)
        {
            if (_instance == null)
            {
                CreateUI();
            }

            if (_instance != null)
            {
                _instance._targetWard = ward;
                _instance._player = player;
                var currentGod = WardConduitManager.GetActiveGod(ward);
                _instance._selectedDeity = currentGod != DeityType.None ? currentGod : DeityType.Odin;
                int unlocked = WardConduitManager.GetUnlockedCountForDeity(ward, _instance._selectedDeity);
                _instance._selectedTier = Math.Min(5, unlocked + 1);
                _instance.Show();
            }
        }

        public static void Close()
        {
            if (_instance != null)
            {
                _instance.Hide();
            }
        }

        private static void CreateUI()
        {
            Transform? parentTransform = GUIManager.CustomGUIFront != null
                ? GUIManager.CustomGUIFront.transform
                : (Menu.instance != null ? Menu.instance.transform.parent : null);

            if (parentTransform == null) return;

            _uiRoot = new GameObject("VikingWards_UI", typeof(RectTransform));
            _uiRoot.transform.SetParent(parentTransform, false);
            var rect = _uiRoot.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            _instance = _uiRoot.AddComponent<WardSlateDialog>();
            _instance.BuildVisualHierarchy();
            _instance.Hide();
        }

        private void BuildVisualHierarchy()
        {
            Font font = GUIManager.Instance.AveriaSerifBold ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            // Modal blocker
            var blocker = new GameObject("Blocker", typeof(RectTransform), typeof(Image), typeof(Button));
            blocker.transform.SetParent(transform, false);
            var bRect = blocker.GetComponent<RectTransform>();
            bRect.anchorMin = Vector2.zero;
            bRect.anchorMax = Vector2.one;
            bRect.sizeDelta = Vector2.zero;
            blocker.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.70f);
            blocker.GetComponent<Button>().onClick.AddListener(Close);

            // Outer gold border frame
            var frame = new GameObject("ObsidianFrame", typeof(RectTransform), typeof(Image));
            frame.transform.SetParent(transform, false);
            var fRect = frame.GetComponent<RectTransform>();
            fRect.sizeDelta = new Vector2(784f, 544f);
            fRect.anchorMin = new Vector2(0.5f, 0.5f);
            fRect.anchorMax = new Vector2(0.5f, 0.5f);
            frame.GetComponent<Image>().color = GoldBorder;

            // Inner obsidian panel
            var panel = new GameObject("ObsidianPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(frame.transform, false);
            var pRect = panel.GetComponent<RectTransform>();
            pRect.anchorMin = Vector2.zero;
            pRect.anchorMax = Vector2.one;
            pRect.offsetMin = new Vector2(2f, 2f);
            pRect.offsetMax = new Vector2(-2f, -2f);
            panel.GetComponent<Image>().color = ObsidianBg;

            // Title & subtitle
            _titleText = CreateText(panel.transform, "Title", font, 24, GoldText, new Vector2(0f, 232f), new Vector2(720f, 34f), TextAnchor.MiddleCenter);
            _subtitleText = CreateText(panel.transform, "Subtitle", font, 12, SubtleText, new Vector2(0f, 200f), new Vector2(720f, 24f), TextAnchor.MiddleCenter);

            // 5-Deity Selector Row
            var deities = new[] { DeityType.Odin, DeityType.Thor, DeityType.Freya, DeityType.Heimdall, DeityType.Tyr };
            float startX = -280f;
            float stepX = 140f;
            for (int i = 0; i < deities.Length; i++)
            {
                DeityType d = deities[i];
                var btnBorder = new GameObject($"DeityBorder_{d}", typeof(RectTransform), typeof(Image));
                btnBorder.transform.SetParent(panel.transform, false);
                var dbRect = btnBorder.GetComponent<RectTransform>();
                dbRect.anchoredPosition = new Vector2(startX + i * stepX, 158f);
                dbRect.sizeDelta = new Vector2(128f, 38f);
                var borderImg = btnBorder.GetComponent<Image>();
                borderImg.color = new Color(0.25f, 0.22f, 0.30f, 0.85f);
                _deityBtnBorders.Add(borderImg);

                var btnObj = new GameObject($"DeityBtn_{d}", typeof(RectTransform), typeof(Image), typeof(Button));
                btnObj.transform.SetParent(btnBorder.transform, false);
                var r = btnObj.GetComponent<RectTransform>();
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = new Vector2(2f, 2f);
                r.offsetMax = new Vector2(-2f, -2f);
                btnObj.GetComponent<Image>().color = InnerCardBg;

                var label = CreateText(btnObj.transform, "Label", font, 15, ModConfig.GetDeityColor(d), Vector2.zero, new Vector2(120f, 34f), TextAnchor.MiddleCenter);
                label.text = d.ToString();

                btnObj.GetComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedDeity = d;
                    if (_targetWard != null)
                    {
                        int u = WardConduitManager.GetUnlockedCountForDeity(_targetWard, d);
                        _selectedTier = Math.Min(5, u + 1);
                    }
                    RefreshUI();
                });
            }

            // Player Favor Bar
            var favorBg = new GameObject("FavorBarBg", typeof(RectTransform), typeof(Image));
            favorBg.transform.SetParent(panel.transform, false);
            var fbRect = favorBg.GetComponent<RectTransform>();
            fbRect.anchoredPosition = new Vector2(0f, 112f);
            fbRect.sizeDelta = new Vector2(680f, 24f);
            favorBg.GetComponent<Image>().color = new Color(0.14f, 0.12f, 0.18f, 1f);

            var favorFill = new GameObject("FavorBarFill", typeof(RectTransform), typeof(Image));
            favorFill.transform.SetParent(favorBg.transform, false);
            _favorBarFill = favorFill.GetComponent<RectTransform>();
            _favorBarFill.anchorMin = Vector2.zero;
            _favorBarFill.anchorMax = new Vector2(0f, 1f);
            _favorBarFill.offsetMin = Vector2.zero;
            _favorBarFill.offsetMax = Vector2.zero;
            _favorBarFillImg = favorFill.GetComponent<Image>();
            _favorBarFillImg.color = GoldBorder;

            _favorBarText = CreateText(favorBg.transform, "FavorText", font, 12, Color.white, Vector2.zero, new Vector2(670f, 24f), TextAnchor.MiddleCenter);

            // Horizontal T0 -> T5 Progression Bar
            float nodeStartX = -300f;
            float nodeStepX = 120f;
            string[] nodeLabels = { "T0", "T1", "T2", "T3", "T4", "T5" };
            for (int t = 0; t <= 5; t++)
            {
                int tier = t;
                var nodeObj = new GameObject($"TierNode_{t}", typeof(RectTransform), typeof(Image), typeof(Button));
                nodeObj.transform.SetParent(panel.transform, false);
                var nRect = nodeObj.GetComponent<RectTransform>();
                nRect.anchoredPosition = new Vector2(nodeStartX + t * nodeStepX, 46f);
                nRect.sizeDelta = new Vector2(106f, 58f);
                var nImg = nodeObj.GetComponent<Image>();
                nImg.color = InnerCardBg;
                _tierNodeBgs.Add(nImg);

                var nTxt = CreateText(nodeObj.transform, "NodeText", font, 13, Color.white, Vector2.zero, new Vector2(100f, 54f), TextAnchor.MiddleCenter);
                nTxt.text = nodeLabels[t];
                _tierNodeTexts.Add(nTxt);

                nodeObj.GetComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedTier = tier;
                    RefreshUI();
                });
            }

            // Selected Tier Detail Card
            var card = new GameObject("TierDetailCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(panel.transform, false);
            var cRect = card.GetComponent<RectTransform>();
            cRect.anchoredPosition = new Vector2(0f, -72f);
            cRect.sizeDelta = new Vector2(690f, 146f);
            card.GetComponent<Image>().color = InnerCardBg;

            _tierTitleText = CreateText(card.transform, "TierTitle", font, 18, GoldText, new Vector2(0f, 44f), new Vector2(660f, 28f), TextAnchor.MiddleCenter);
            _tierDescText = CreateText(card.transform, "TierDesc", font, 14, Color.white, new Vector2(0f, 6f), new Vector2(640f, 46f), TextAnchor.MiddleCenter);
            _tierDescText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tierLockText = CreateText(card.transform, "TierLock", font, 12, new Color(1f, 0.72f, 0.35f, 1f), new Vector2(0f, -28f), new Vector2(640f, 22f), TextAnchor.MiddleCenter);

            // Tier Favor Progress Bar
            _tierProgressRoot = new GameObject("TierProgressBg", typeof(RectTransform), typeof(Image));
            _tierProgressRoot.transform.SetParent(card.transform, false);
            var tpRect = _tierProgressRoot.GetComponent<RectTransform>();
            tpRect.anchoredPosition = new Vector2(0f, -50f);
            tpRect.sizeDelta = new Vector2(560f, 22f);
            _tierProgressRoot.GetComponent<Image>().color = new Color(0.16f, 0.14f, 0.20f, 1f);

            var tpFillGo = new GameObject("TierProgressFill", typeof(RectTransform), typeof(Image));
            tpFillGo.transform.SetParent(_tierProgressRoot.transform, false);
            _tierProgressFill = tpFillGo.GetComponent<RectTransform>();
            _tierProgressFill.anchorMin = Vector2.zero;
            _tierProgressFill.anchorMax = new Vector2(0f, 1f);
            _tierProgressFill.offsetMin = Vector2.zero;
            _tierProgressFill.offsetMax = Vector2.zero;
            tpFillGo.GetComponent<Image>().color = new Color(0.35f, 0.85f, 0.55f, 0.9f);

            _tierProgressText = CreateText(_tierProgressRoot.transform, "TierProgressText", font, 12, Color.white, Vector2.zero, new Vector2(550f, 22f), TextAnchor.MiddleCenter);

            // Action Buttons
            (_dedicateBtn, _dedicateBtnText) = CreateActionButton(panel.transform, "DedicateBtn", font, new Vector2(-235f, -196f), new Vector2(210f, 44f), () =>
            {
                if (_targetWard != null)
                {
                    WardConduitManager.SetActiveGod(_targetWard, _selectedDeity);
                    RefreshUI();
                }
            });

            (_channelSafeBtn, _channelSafeBtnText) = CreateActionButton(panel.transform, "ChannelSafeBtn", font, new Vector2(0f, -196f), new Vector2(220f, 44f), () =>
            {
                TryChannel(safeMode: true);
            });

            (_channelAllBtn, _channelAllBtnText) = CreateActionButton(panel.transform, "ChannelAllBtn", font, new Vector2(235f, -196f), new Vector2(210f, 44f), () =>
            {
                TryChannel(safeMode: false);
            });

            // Close button (top right)
            var (closeBtn, _) = CreateActionButton(panel.transform, "CloseBtn", font, new Vector2(360f, 240f), new Vector2(32f, 32f), Close);
            var closeTxt = closeBtn.GetComponentInChildren<Text>();
            if (closeTxt != null) closeTxt.text = "X";
        }

        private void TryChannel(bool safeMode)
        {
            if (_targetWard == null || _player == null || _selectedTier <= 0) return;
            var rites = WardRiteRegistry.GetForDeity(_selectedDeity);
            if (_selectedTier > rites.Count) return;

            var rite = rites[_selectedTier - 1];
            float current = VikingHomageBridge.GetFavor(_player, _selectedDeity);
            float threshold = VikingHomageBridge.GetDisfavorThreshold(_player);
            float available = safeMode ? Mathf.Max(0f, current - threshold) : current;
            if (available <= 0.01f) return;

            WardConduitManager.ChannelFavor(_targetWard, _player, rite, available);
            RefreshUI();
        }

        private static Text CreateText(Transform parent, string name, Font font, int size, Color color, Vector2 pos, Vector2 sizeDelta, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchoredPosition = pos;
            r.sizeDelta = sizeDelta;
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }

        private static (Button, Text) CreateActionButton(Transform parent, string name, Font font, Vector2 pos, Vector2 sizeDelta, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchoredPosition = pos;
            r.sizeDelta = sizeDelta;
            var img = go.GetComponent<Image>();
            img.color = new Color(0.18f, 0.15f, 0.22f, 0.96f);

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick());

            var txt = CreateText(go.transform, "Label", font, 13, GoldText, Vector2.zero, sizeDelta, TextAnchor.MiddleCenter);
            return (btn, txt);
        }

        private void Update()
        {
            if (!gameObject.activeSelf) return;

            if (Time.time - _openTime > 0.15f && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(VikingHomage.Configuration.ModConfig.SpellRadialHotkey.Value)))
            {
                Close();
                return;
            }

            if (Time.realtimeSinceStartup >= _nextRefreshTime)
            {
                _nextRefreshTime = Time.realtimeSinceStartup + 0.5f;
                RefreshFavorBarOnly();
            }
        }

        private void Show()
        {
            gameObject.SetActive(true);
            _openTime = Time.time;
            _nextRefreshTime = 0f;
            GUIManager.BlockInput(true);
            RefreshUI();
        }

        private void Hide()
        {
            if (gameObject.activeSelf)
            {
                GUIManager.BlockInput(false);
                gameObject.SetActive(false);
            }
            _targetWard = null;
            _player = null;
        }

        private void OnDestroy()
        {
            if (IsOpen()) GUIManager.BlockInput(false);
            if (_instance == this) _instance = null;
        }

        private void RefreshFavorBarOnly()
        {
            if (_player == null || _favorBarFill == null || _favorBarText == null || _favorBarFillImg == null) return;

            float favor = VikingHomageBridge.GetFavor(_player, _selectedDeity);
            float cap = Math.Max(1f, VikingHomageBridge.GetFavorCap(_player));
            float overflowSec = VikingHomageBridge.GetOverflowRemainingSeconds(_player, _selectedDeity);

            _favorBarFill.anchorMax = new Vector2(Mathf.Clamp01(favor / cap), 1f);
            _favorBarFillImg.color = overflowSec > 0f ? new Color(1f, 0.72f, 0.22f, 0.95f) : ModConfig.GetDeityColor(_selectedDeity);

            string text = $"{_selectedDeity} Favor: {favor:F0} / {cap:F0}";
            if (overflowSec > 0f)
            {
                text += $"   <color=#FFD766>(Overflow Grace: {Mathf.CeilToInt(overflowSec)}s)</color>";
            }
            _favorBarText.text = text;
        }

        private void RefreshUI()
        {
            if (_targetWard == null || _player == null) return;

            var activeGod = WardConduitManager.GetActiveGod(_targetWard);
            int unlockedCount = WardConduitManager.GetUnlockedCountForDeity(_targetWard, _selectedDeity);
            float radius = ModConfig.GetWardRadius(unlockedCount);

            _titleText!.text = $"Ward of {_selectedDeity}";
            string statusTag = activeGod == _selectedDeity ? "<color=#55FF55>ACTIVE PATRON</color>" : "<color=#AAAAAA>INACTIVE</color>";
            _subtitleText!.text = $"{statusTag}  |  Tier {unlockedCount}/5  |  Radius: {radius:F0}m";

            var deities = new[] { DeityType.Odin, DeityType.Thor, DeityType.Freya, DeityType.Heimdall, DeityType.Tyr };
            for (int i = 0; i < deities.Length; i++)
            {
                _deityBtnBorders[i].color = deities[i] == _selectedDeity ? ModConfig.GetDeityColor(deities[i]) : new Color(0.25f, 0.22f, 0.30f, 0.7f);
            }

            RefreshFavorBarOnly();

            // Dedicate button
            if (activeGod == _selectedDeity)
            {
                _dedicateBtnText!.text = $"<color=#55FF55>✓ Dedicated</color>";
                _dedicateBtn!.interactable = false;
            }
            else
            {
                _dedicateBtnText!.text = $"Dedicate to {_selectedDeity}";
                _dedicateBtn!.interactable = true;
            }

            // Tier nodes T0..T5
            var rites = WardRiteRegistry.GetForDeity(_selectedDeity);
            Color deityColor = ModConfig.GetDeityColor(_selectedDeity);
            for (int t = 0; t <= 5; t++)
            {
                bool isSelected = t == _selectedTier;
                if (t == 0)
                {
                    _tierNodeBgs[t].color = isSelected ? new Color(0.24f, 0.22f, 0.30f, 1f) : InnerCardBg;
                    _tierNodeTexts[t].text = $"T0\n<size=11><color=#{ColorUtility.ToHtmlStringRGB(deityColor)}>Baseline</color></size>";
                }
                else
                {
                    var r = rites[t - 1];
                    bool unlocked = WardConduitManager.IsRiteUnlocked(_targetWard, r.Id);
                    bool bossOk = WardConduitManager.IsBossRequirementMet(_player, r);
                    float prog = WardConduitManager.GetRiteProgress(_targetWard, r);
                    int pct = Mathf.Clamp(Mathf.RoundToInt(prog / Math.Max(1f, r.FavorCost) * 100f), 0, 100);

                    _tierNodeBgs[t].color = isSelected ? new Color(0.24f, 0.22f, 0.30f, 1f) : InnerCardBg;
                    if (unlocked)
                    {
                        _tierNodeTexts[t].text = $"T{t}\n<size=11><color=#55FF55>✓ Done</color></size>";
                    }
                    else if (!bossOk)
                    {
                        _tierNodeTexts[t].text = $"T{t}\n<size=11><color=#FF6666>Locked</color></size>";
                    }
                    else
                    {
                        _tierNodeTexts[t].text = $"T{t}\n<size=11><color=#FFD766>{pct}%</color></size>";
                    }
                }
            }

            // Detail card
            if (_selectedTier == 0)
            {
                _tierTitleText!.text = $"{ModConfig.GetDeityBaselineTitle(_selectedDeity)}  <color=#A0A0A0>(Tier 0)</color>";
                _tierDescText!.text = ModConfig.GetDeityBaselineDescription(_selectedDeity);
                _tierLockText!.text = "<color=#55FF55>Active immediately while dedicated to this deity.</color>";
                _tierProgressRoot!.SetActive(false);
                _channelSafeBtn!.interactable = false;
                _channelAllBtn!.interactable = false;
                _channelSafeBtnText!.text = "Channel Safe";
                _channelAllBtnText!.text = "Channel All";
                return;
            }

            var currentRite = rites[_selectedTier - 1];
            bool isUnlocked = WardConduitManager.IsRiteUnlocked(_targetWard, currentRite.Id);
            bool prevOk = WardConduitManager.IsPreviousTierUnlocked(_targetWard, currentRite);
            bool bossMet = WardConduitManager.IsBossRequirementMet(_player, currentRite);
            float progress = WardConduitManager.GetRiteProgress(_targetWard, currentRite);
            float cost = currentRite.FavorCost;
            float remaining = Mathf.Max(0f, cost - progress);

            _tierTitleText!.text = $"{currentRite.Name}  <color=#A0A0A0>(Tier {currentRite.Tier} · {cost:F0} Favor)</color>";
            _tierDescText!.text = currentRite.Description;
            _tierProgressRoot!.SetActive(true);
            _tierProgressFill!.anchorMax = new Vector2(Mathf.Clamp01(progress / Math.Max(1f, cost)), 1f);
            _tierProgressText!.text = $"{progress:F0} / {cost:F0} Favor";

            if (isUnlocked)
            {
                _tierLockText!.text = "<color=#55FF55>✓ Consecrated</color>";
                _channelSafeBtn!.interactable = false;
                _channelAllBtn!.interactable = false;
                _channelSafeBtnText!.text = "Channel Safe";
                _channelAllBtnText!.text = "Channel All";
                return;
            }

            if (!prevOk)
            {
                _tierLockText!.text = $"Consecrate Tier {currentRite.Tier - 1} first.";
                _channelSafeBtn!.interactable = false;
                _channelAllBtn!.interactable = false;
                return;
            }

            if (!bossMet)
            {
                string boss = VikingHomageBridge.GetBossDisplayName(currentRite.RequiredBossKey);
                _tierLockText!.text = $"Defeat {boss} to unlock Tier {currentRite.Tier}.";
                _channelSafeBtn!.interactable = false;
                _channelAllBtn!.interactable = false;
                return;
            }

            float favor = VikingHomageBridge.GetFavor(_player, _selectedDeity);
            float disfavor = VikingHomageBridge.GetDisfavorThreshold(_player);
            float safeAmt = Mathf.Min(remaining, Mathf.Max(0f, favor - disfavor));
            float allAmt = Mathf.Min(remaining, favor);

            _tierLockText!.text = (allAmt > safeAmt && allAmt > 0.01f)
                ? $"<color=#FFD766>Channeling all will dip below Disfavor ({disfavor:F0}).</color>"
                : string.Empty;

            _channelSafeBtn!.interactable = safeAmt > 0.01f;
            _channelSafeBtnText!.text = safeAmt > 0.01f ? $"Channel Safe ({safeAmt:F0})" : $"Keep {disfavor:F0} (0)";

            _channelAllBtn!.interactable = allAmt > 0.01f;
            _channelAllBtnText!.text = allAmt > 0.01f ? $"Channel All ({allAmt:F0})" : "No Favor";
        }
    }
}
