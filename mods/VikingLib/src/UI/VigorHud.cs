using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VikingLib.Configuration;
using VikingLib.Vigor;

namespace VikingLib.UI
{
    /// <summary>
    /// Independent minimap-anchored Vigor HUD bar and stamina-bar exhausted cap overlay.
    /// </summary>
    public sealed class VigorHud : MonoBehaviour
    {
        private static VigorHud? _instance;
        private static Sprite? _whiteSprite;

        private Hud? _hud;
        private RectTransform? _rootRect;
        private RectTransform? _fillRect;
        private Image? _fillImage;
        private TMP_Text? _labelText;
        private GameObject? _promptContainer;
        private TMP_Text? _promptText;

        private static GameObject? _capOverlay;
        private static RectTransform? _capOverlayRect;

        private const float BarHeight = 20f;
        private const float DefaultBarWidth = 200f;
        private const float BorderThickness = 1.5f;

        private static readonly MethodInfo? _setStaminaBarSize =
            AccessTools.Method(typeof(Hud), "SetStaminaBarSize", new[] { typeof(float) });

        private static Sprite GetWhiteSprite()
        {
            if (_whiteSprite != null) return _whiteSprite;
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            return _whiteSprite;
        }

        public static void AttachToHud(Hud hud)
        {
            if (hud == null) return;
            if (_instance != null && _instance.gameObject != null)
            {
                if (!_instance.gameObject.activeSelf)
                {
                    _instance.gameObject.SetActive(true);
                }
                return;
            }

            Transform? parentTransform = hud.m_rootObject != null
                ? hud.m_rootObject.transform
                : (hud.transform.Find("hudroot") ?? (hud.m_gpRoot != null ? hud.m_gpRoot.parent : hud.transform));

            if (parentTransform == null) return;

            var go = new GameObject("VikingLib_VigorHud", typeof(RectTransform));
            go.transform.SetParent(parentTransform, false);
            SetLayerRecursively(go, parentTransform.gameObject.layer);

            var canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            int highestSorting = 0;
            Canvas[] allCanvases = hud.GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < allCanvases.Length; i++)
            {
                if (allCanvases[i] != null && allCanvases[i] != canvas && allCanvases[i].sortingOrder > highestSorting)
                {
                    highestSorting = allCanvases[i].sortingOrder;
                }
            }
            canvas.sortingOrder = Mathf.Max(highestSorting + 5, 45);
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 |
                                              AdditionalCanvasShaderChannels.Normal |
                                              AdditionalCanvasShaderChannels.Tangent;

            _instance = go.AddComponent<VigorHud>();
            _instance.Init(hud);
        }

        private void Init(Hud hud)
        {
            _hud = hud;
            _rootRect = GetComponent<RectTransform>();
            _rootRect.anchorMin = new Vector2(1f, 1f);
            _rootRect.anchorMax = new Vector2(1f, 1f);
            _rootRect.pivot = new Vector2(1f, 1f);
            _rootRect.sizeDelta = new Vector2(DefaultBarWidth, BarHeight);
            _rootRect.anchoredPosition = new Vector2(-30f, -242f);

            // Outer dark iron/oak border
            var borderImg = gameObject.AddComponent<Image>();
            borderImg.sprite = GetWhiteSprite();
            borderImg.color = new Color(0.10f, 0.085f, 0.07f, 0.92f);
            borderImg.raycastTarget = false;

            // Inner dark recessed cavity
            var cavityGo = new GameObject("Cavity", typeof(RectTransform), typeof(Image));
            cavityGo.transform.SetParent(transform, false);
            var cavityRect = cavityGo.GetComponent<RectTransform>();
            cavityRect.anchorMin = Vector2.zero;
            cavityRect.anchorMax = Vector2.one;
            cavityRect.offsetMin = new Vector2(BorderThickness, BorderThickness);
            cavityRect.offsetMax = new Vector2(-BorderThickness, -BorderThickness);
            var cavityImg = cavityGo.GetComponent<Image>();
            cavityImg.sprite = GetWhiteSprite();
            cavityImg.color = new Color(0.055f, 0.047f, 0.039f, 0.94f);
            cavityImg.raycastTarget = false;

            // Horizontal fill bar
            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(cavityGo.transform, false);
            _fillRect = fillGo.GetComponent<RectTransform>();
            _fillRect.anchorMin = new Vector2(0f, 0f);
            _fillRect.anchorMax = new Vector2(1f, 1f);
            _fillRect.offsetMin = Vector2.zero;
            _fillRect.offsetMax = Vector2.zero;
            _fillImage = fillGo.GetComponent<Image>();
            _fillImage.sprite = GetWhiteSprite();
            _fillImage.color = new Color(0.306f, 0.722f, 0.478f, 1f);
            _fillImage.raycastTarget = false;

            // Centered bold readout
            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(cavityGo.transform, false);
            var labelRect = labelGo.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            var tmp = labelGo.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset? font = hud.m_staminaText != null ? hud.m_staminaText.font : null;
            if (font != null) tmp.font = font;
            tmp.fontSize = 12f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.outlineWidth = 0.25f;
            tmp.outlineColor = new Color32(15, 12, 10, 230);
            tmp.raycastTarget = false;
            _labelText = tmp;

            // Compact bed-rest prompt pill underneath the bar
            _promptContainer = new GameObject("BedPrompt", typeof(RectTransform), typeof(Image));
            _promptContainer.transform.SetParent(transform, false);
            var promptRect = _promptContainer.GetComponent<RectTransform>();
            promptRect.anchorMin = new Vector2(0f, 0f);
            promptRect.anchorMax = new Vector2(1f, 0f);
            promptRect.pivot = new Vector2(0.5f, 1f);
            promptRect.anchoredPosition = new Vector2(0f, -4f);
            promptRect.sizeDelta = new Vector2(0f, 20f);
            var promptBg = _promptContainer.GetComponent<Image>();
            promptBg.sprite = GetWhiteSprite();
            promptBg.color = new Color(0.08f, 0.07f, 0.06f, 0.85f);
            promptBg.raycastTarget = false;

            var promptTextGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            promptTextGo.transform.SetParent(_promptContainer.transform, false);
            var ptRect = promptTextGo.GetComponent<RectTransform>();
            ptRect.anchorMin = Vector2.zero;
            ptRect.anchorMax = Vector2.one;
            ptRect.offsetMin = new Vector2(4f, 0f);
            ptRect.offsetMax = new Vector2(-4f, 0f);
            var ptmp = promptTextGo.GetComponent<TextMeshProUGUI>();
            if (font != null) ptmp.font = font;
            ptmp.fontSize = 10.5f;
            ptmp.alignment = TextAlignmentOptions.Center;
            ptmp.color = new Color(0.96f, 0.88f, 0.65f, 1f);
            ptmp.textWrappingMode = TextWrappingModes.NoWrap;
            ptmp.raycastTarget = false;
            _promptText = ptmp;

            _promptContainer.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_rootRect == null || _fillRect == null || _fillImage == null || _labelText == null) return;

            var player = Player.m_localPlayer;
            bool visible =
                VigorManager.IsActive &&
                ModConfig.ShowVigorHud != null && ModConfig.ShowVigorHud.Value &&
                player != null &&
                _hud != null && _hud.m_rootObject != null && _hud.m_rootObject.activeSelf &&
                (Minimap.instance == null || Minimap.instance.m_mode != Minimap.MapMode.Large);

            if (!visible)
            {
                if (_fillRect.gameObject.activeInHierarchy || (_promptContainer != null && _promptContainer.activeSelf))
                {
                    SetChildrenVisible(false);
                }
                return;
            }

            SetChildrenVisible(true);

            // Positioning & scale
            float scale = ModConfig.VigorHudScale != null ? Mathf.Clamp(ModConfig.VigorHudScale.Value, 0.5f, 2.0f) : 1.0f;
            _rootRect.localScale = new Vector3(scale, scale, 1f);

            if (ModConfig.VigorHudUseCustomPosition != null && ModConfig.VigorHudUseCustomPosition.Value)
            {
                float x = ModConfig.VigorHudPosX != null ? ModConfig.VigorHudPosX.Value : -30f;
                float y = ModConfig.VigorHudPosY != null ? ModConfig.VigorHudPosY.Value : -242f;
                _rootRect.sizeDelta = new Vector2(DefaultBarWidth, BarHeight);
                _rootRect.anchoredPosition = new Vector2(x, y);
            }
            else if (Minimap.instance != null && Minimap.instance.m_smallRoot != null)
            {
                var mmRect = Minimap.instance.m_smallRoot.GetComponent<RectTransform>();
                if (mmRect != null && mmRect.gameObject.activeInHierarchy && mmRect.rect.width > 20f)
                {
                    float mmWidth = mmRect.rect.width;
                    float mmRight = mmRect.anchoredPosition.x + mmRect.rect.width * (1f - mmRect.pivot.x);
                    float mmBottom = mmRect.anchoredPosition.y - mmRect.rect.height * mmRect.pivot.y;
                    _rootRect.sizeDelta = new Vector2(mmWidth, BarHeight);
                    _rootRect.anchoredPosition = new Vector2(mmRight, mmBottom - 10f);
                }
            }

            // Fill & color interpolation
            float vigor = VigorManager.GetVigor(player);
            _fillRect.anchorMax = new Vector2(Mathf.Clamp01(vigor), 1f);

            Color fullColor = new Color(0.306f, 0.722f, 0.478f, 1f);  // #4EB87A emerald-green
            Color midColor = new Color(0.851f, 0.643f, 0.220f, 1f);   // #D9A438 warm amber-gold
            Color lowColor = new Color(0.769f, 0.243f, 0.196f, 1f);   // #C43E32 crimson-rust
            _fillImage.color = vigor >= 0.5f
                ? Color.Lerp(midColor, fullColor, (vigor - 0.5f) * 2f)
                : Color.Lerp(lowColor, midColor, vigor * 2f);

            bool resting = VigorManager.IsLyingInBed(player);
            string arrow = resting ? " ▲" : string.Empty;
            _labelText.text = $"VIGOR {Mathf.RoundToInt(vigor * 100f)}%{arrow}";

            // Bed prompt pill
            if (_promptContainer != null && _promptText != null)
            {
                _promptContainer.SetActive(resting);
                if (resting)
                {
                    if (VigorManager.IsTryingToSleep(player))
                    {
                        _promptText.text = "Waiting to sleep... (Move to stand)";
                    }
                    else if (EnvMan.CanSleep())
                    {
                        _promptText.text = "Resting — [E] Sleep • Move to stand";
                    }
                    else
                    {
                        _promptText.text = "Resting — Recovering Vigor (Move to stand)";
                    }
                }
            }
        }

        private void SetChildrenVisible(bool show)
        {
            var img = GetComponent<Image>();
            if (img != null) img.enabled = show;
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i).gameObject;
                if (child == _promptContainer && show) continue; // Managed by resting state
                child.SetActive(show);
            }
        }

        internal static void UpdateStaminaCapOverlay(Hud hud, Player player)
        {
            if (hud == null || player == null) return;

            bool show = VigorManager.IsActive &&
                        ModConfig.ShowStaminaCapOverlay != null &&
                        ModConfig.ShowStaminaCapOverlay.Value;

            float capMult = show ? VigorManager.GetMaxStaminaMultiplier(player) : 1f;

            if (!show || capMult >= 0.999f)
            {
                if (_capOverlay != null && _capOverlay.activeSelf)
                {
                    _capOverlay.SetActive(false);
                }
                return;
            }

            if (hud.m_staminaBar2Fast == null || hud.m_staminaBar2Slow == null) return;

            float stamina = player.GetStamina();
            float effectiveMax = Mathf.Max(1f, player.GetMaxStamina());
            float unpenalizedMax = effectiveMax / Mathf.Max(0.05f, capMult);
            float fullWidth = unpenalizedMax / 25f * 32f;

            _setStaminaBarSize?.Invoke(hud, new object[] { fullWidth });
            hud.m_staminaBar2Slow.SetValue(stamina / unpenalizedMax);
            hud.m_staminaBar2Fast.SetValue(stamina / unpenalizedMax);

            Transform? barParent = hud.m_staminaBar2Fast.transform.parent;
            if (barParent == null) return;

            if (_capOverlay == null || _capOverlay.transform.parent != barParent)
            {
                if (_capOverlay != null) Destroy(_capOverlay);

                _capOverlay = new GameObject("VigorCapOverlay", typeof(RectTransform), typeof(Image));
                _capOverlay.transform.SetParent(barParent, false);
                _capOverlayRect = _capOverlay.GetComponent<RectTransform>();
                _capOverlayRect.anchorMin = new Vector2(1f, 0.5f);
                _capOverlayRect.anchorMax = new Vector2(1f, 0.5f);
                _capOverlayRect.pivot = new Vector2(1f, 0.5f);

                var overlayImg = _capOverlay.GetComponent<Image>();
                overlayImg.sprite = GetWhiteSprite();
                overlayImg.color = new Color(0.16f, 0.06f, 0.06f, 0.80f);
                overlayImg.raycastTarget = false;

                var markerGo = new GameObject("CapMarker", typeof(RectTransform), typeof(Image));
                markerGo.transform.SetParent(_capOverlay.transform, false);
                var markerRect = markerGo.GetComponent<RectTransform>();
                markerRect.anchorMin = new Vector2(0f, 0f);
                markerRect.anchorMax = new Vector2(0f, 1f);
                markerRect.pivot = new Vector2(0.5f, 0.5f);
                markerRect.sizeDelta = new Vector2(2f, 0f);
                markerRect.anchoredPosition = Vector2.zero;

                var markerImg = markerGo.GetComponent<Image>();
                markerImg.sprite = GetWhiteSprite();
                markerImg.color = new Color(0.95f, 0.45f, 0.25f, 0.95f);
                markerImg.raycastTarget = false;
            }

            if (_capOverlayRect != null)
            {
                float barHeight = 14f;
                if (hud.m_staminaBar2Fast.m_bar != null && hud.m_staminaBar2Fast.m_bar.rect.height > 2f)
                {
                    barHeight = hud.m_staminaBar2Fast.m_bar.rect.height;
                }
                float cappedWidth = fullWidth * (1f - Mathf.Clamp01(capMult));
                _capOverlayRect.anchoredPosition = Vector2.zero;
                _capOverlayRect.sizeDelta = new Vector2(cappedWidth, barHeight);
            }

            _capOverlay.transform.SetAsLastSibling();
            if (!_capOverlay.activeSelf)
            {
                _capOverlay.SetActive(true);
            }
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            for (int i = 0; i < go.transform.childCount; i++)
            {
                SetLayerRecursively(go.transform.GetChild(i).gameObject, layer);
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }
    }

    [HarmonyPatch]
    internal static class VigorHudPatches
    {
        [HarmonyPatch(typeof(Hud), "Awake")]
        [HarmonyPostfix]
        private static void PostfixHudAwake(Hud __instance)
        {
            VigorHud.AttachToHud(__instance);
        }

        [HarmonyPatch(typeof(Hud), "UpdateStamina")]
        [HarmonyPostfix]
        private static void PostfixUpdateStamina(Hud __instance, Player player)
        {
            VigorHud.UpdateStaminaCapOverlay(__instance, player);
        }
    }
}
