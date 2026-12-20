using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;
using VikingWorlds.Patches;
using VikingWorlds.WorldGen;

namespace VikingWorlds.UI
{
    public enum MinimapFilterMode
    {
        Normal = 0,
        Elevation = 1,
        Hydrology = 2,
        Moisture = 3,
        Temperature = 4,
        BiomesFlat = 5
    }

    /// <summary>
    /// In-game Minimap Filter Debug Menu attached to <see cref="Minimap.m_largeRoot"/>.
    /// Provides instant switching between Normal, Elevation, Slope, Hydrology, Moisture,
    /// Temperature, and Biomes Flat views, plus live cursor telemetry.
    /// </summary>
    public sealed class MinimapDebugPanel
    {
        private const int FilterTexSize = 1024;
        private const float PanelWidth = 220f;
        private const float ExpandedHeight = 300f;
        private const float CollapsedHeight = 40f;

        private static readonly Func<Minimap, Vector3, Vector3> s_screenToWorldPoint =
            AccessTools.MethodDelegate<Func<Minimap, Vector3, Vector3>>(
                AccessTools.Method(typeof(Minimap), "ScreenToWorldPoint", new[] { typeof(Vector3) }));

        private static MinimapDebugPanel? _instance;

        private readonly Minimap _minimap;
        private readonly WorldMapData _map;
        private readonly GameObject _root;
        private readonly RectTransform _rootRt;
        private readonly GameObject _bodyContainer;
        private readonly Text _collapseBtnLabel;
        private readonly Text _telemetryText;

        private readonly Dictionary<MinimapFilterMode, Button> _filterButtons = new Dictionary<MinimapFilterMode, Button>();
        private readonly Dictionary<MinimapFilterMode, Text> _filterButtonLabels = new Dictionary<MinimapFilterMode, Text>();
        private readonly Dictionary<MinimapFilterMode, int> _filterMinStage = new Dictionary<MinimapFilterMode, int>();
        private readonly Dictionary<MinimapFilterMode, Texture2D> _textureCache = new Dictionary<MinimapFilterMode, Texture2D>();

        private readonly Texture? _origLargeTex;

        private MinimapFilterMode _activeMode = MinimapFilterMode.Normal;
        private bool _isCollapsed;
        private Vector2 _lastPointerPos = new Vector2(-9999f, -9999f);

        private MinimapDebugPanel(Minimap minimap, WorldMapData map)
        {
            _minimap = minimap;
            _map = map;
            _origLargeTex = minimap.m_mapImageLarge != null ? minimap.m_mapImageLarge.texture : null;

            Font font = GUIManager.Instance.AveriaSerifBold ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            Color orange = GUIManager.Instance.ValheimOrange;

            _root = GUIManager.Instance.CreateWoodpanel(
                minimap.m_largeRoot.transform,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(18f, -18f),
                width: PanelWidth,
                height: ExpandedHeight,
                draggable: false);
            _root.name = "VikingWorlds_MinimapDebugPanel";

            _rootRt = _root.GetComponent<RectTransform>();
            _rootRt.pivot = new Vector2(0f, 1f);
            _rootRt.anchoredPosition = new Vector2(18f, -18f);
            _root.transform.SetAsLastSibling();

            Image? bgImg = _root.GetComponent<Image>();
            if (bgImg != null)
            {
                bgImg.raycastTarget = true;
            }

            // Header bar (always visible)
            Text titleText = CreateLabel(_root.transform, "Map Inspector", new Vector2(12f, -20f), new Vector2(0f, 1f), new Vector2(0f, 1f), 156f, 24f, font, 15, orange, TextAnchor.MiddleLeft);
            titleText.rectTransform.pivot = new Vector2(0f, 0.5f);

            GameObject collapseBtnGo = GUIManager.Instance.CreateButton(
                "-",
                _root.transform,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-12f, -20f),
                24f,
                22f);
            var collapseRt = collapseBtnGo.GetComponent<RectTransform>();
            collapseRt.pivot = new Vector2(1f, 0.5f);
            _collapseBtnLabel = collapseBtnGo.GetComponentInChildren<Text>();
            collapseBtnGo.GetComponent<Button>().onClick.AddListener(ToggleCollapse);

            // Body container
            _bodyContainer = new GameObject("Body", typeof(RectTransform));
            _bodyContainer.transform.SetParent(_root.transform, false);
            var bodyRt = _bodyContainer.GetComponent<RectTransform>();
            bodyRt.anchorMin = new Vector2(0f, 0f);
            bodyRt.anchorMax = new Vector2(1f, 1f);
            bodyRt.offsetMin = new Vector2(0f, 0f);
            bodyRt.offsetMax = new Vector2(0f, -CollapsedHeight);

            // Stage badge
            int stageIdx = map.CompletedStageIndex;
            int climateStage = WorldGenPipeline.GetStageIndex("climate");
            int biomeStage = WorldGenPipeline.GetStageIndex("biomes");
            string stageName = stageIdx >= 1 && stageIdx <= WorldGenPipeline.Stages.Count
                ? WorldGenPipeline.Stages[stageIdx - 1].DisplayName
                : "Initialized";
            CreateLabel(
                _bodyContainer.transform,
                $"Stage {stageIdx}/{WorldGenPipeline.Stages.Count}: {stageName}",
                new Vector2(12f, -4f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                196f,
                18f,
                font,
                12,
                new Color(0.95f, 0.82f, 0.45f),
                TextAnchor.MiddleLeft);

            // Filter buttons
            AddFilterButton(MinimapFilterMode.Normal, "Normal", 0, -28f, font);
            AddFilterButton(MinimapFilterMode.Elevation, "Elevation", 0, -55f, font);
            AddFilterButton(MinimapFilterMode.Moisture, stageIdx < climateStage ? $"Moisture [S{climateStage}]" : "Moisture", climateStage, -82f, font);
            AddFilterButton(MinimapFilterMode.Temperature, stageIdx < climateStage ? $"Temperature [S{climateStage}]" : "Temperature", climateStage, -109f, font);
            AddFilterButton(MinimapFilterMode.BiomesFlat, stageIdx < biomeStage ? $"Biomes Flat [S{biomeStage}]" : "Biomes Flat", biomeStage, -136f, font);

            // Cursor Inspector box
            var telBgGo = new GameObject("TelemetryBox", typeof(RectTransform), typeof(Image));
            telBgGo.transform.SetParent(_bodyContainer.transform, false);
            var telRt = telBgGo.GetComponent<RectTransform>();
            telRt.anchorMin = new Vector2(0f, 1f);
            telRt.anchorMax = new Vector2(0f, 1f);
            telRt.pivot = new Vector2(0f, 1f);
            telRt.anchoredPosition = new Vector2(12f, -170f);
            telRt.sizeDelta = new Vector2(196f, 76f);
            telBgGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

            _telemetryText = CreateLabel(
                telBgGo.transform,
                "Hover over map to inspect",
                new Vector2(6f, -6f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                184f,
                64f,
                font,
                11,
                Color.white,
                TextAnchor.UpperLeft);

            RefreshButtonHighlights();
        }

        public static void Attach(Minimap minimap)
        {
            if (minimap == null || minimap.m_largeRoot == null || WorldGeneratorPatches.ActiveMap == null || GUIManager.Instance == null)
            {
                return;
            }

            Cleanup();
            _instance = new MinimapDebugPanel(minimap, WorldGeneratorPatches.ActiveMap);
        }

        public static void UpdateCursorTelemetry(Minimap minimap)
        {
            if (_instance == null || minimap == null || minimap.m_mode != Minimap.MapMode.Large || _instance._isCollapsed)
            {
                return;
            }

            _instance.UpdateTelemetryInternal();
        }

        public static void Cleanup()
        {
            if (_instance == null) return;

            try
            {
                if (Minimap.instance != null)
                {
                    _instance.RestoreNormalMaterials();
                }
            }
            catch
            {
                // Ignore if Minimap is already tearing down
            }

            foreach (var kvp in _instance._textureCache)
            {
                if (kvp.Value != null)
                {
                    UnityEngine.Object.Destroy(kvp.Value);
                }
            }
            _instance._textureCache.Clear();

            if (_instance._root != null)
            {
                UnityEngine.Object.Destroy(_instance._root);
            }

            _instance = null;
        }

        private void AddFilterButton(MinimapFilterMode mode, string label, int minStage, float yPos, Font font)
        {
            GameObject btnGo = GUIManager.Instance.CreateButton(
                label,
                _bodyContainer.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, yPos),
                196f,
                24f);
            btnGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            Button btn = btnGo.GetComponent<Button>();
            Text txt = btnGo.GetComponentInChildren<Text>();
            if (txt != null)
            {
                txt.font = font;
                txt.fontSize = 12;
            }
            btn.onClick.AddListener(() => ApplyFilter(mode));

            _filterButtons[mode] = btn;
            _filterButtonLabels[mode] = txt!;
            _filterMinStage[mode] = minStage;
        }

        private void ToggleCollapse()
        {
            _isCollapsed = !_isCollapsed;
            _bodyContainer.SetActive(!_isCollapsed);
            _rootRt.sizeDelta = new Vector2(PanelWidth, _isCollapsed ? CollapsedHeight : ExpandedHeight);
            if (_collapseBtnLabel != null)
            {
                _collapseBtnLabel.text = _isCollapsed ? "+" : "-";
            }
        }

        private void ApplyFilter(MinimapFilterMode mode)
        {
            _activeMode = mode;
            RefreshButtonHighlights();

            if (_minimap == null) return;

            if (mode == MinimapFilterMode.Normal)
            {
                RestoreNormalMaterials();
                return;
            }

            Texture2D tex = GetOrBuildFilterTexture(mode);

            if (_minimap.m_mapImageLarge != null)
            {
                _minimap.m_mapImageLarge.material = null;
                _minimap.m_mapImageLarge.texture = tex;
            }
        }

        private void RestoreNormalMaterials()
        {
            if (_minimap.m_mapImageLarge != null)
            {
                _minimap.m_mapImageLarge.material = MinimapPatches.GetLargeMaterial(_minimap);
                _minimap.m_mapImageLarge.texture = _origLargeTex;
            }
        }

        private void RefreshButtonHighlights()
        {
            Color orange = GUIManager.Instance.ValheimOrange;
            Color muted = new Color(0.7f, 0.7f, 0.7f);

            foreach (var kvp in _filterButtonLabels)
            {
                Text txt = kvp.Value;
                if (txt == null) continue;

                if (kvp.Key == _activeMode)
                {
                    txt.color = orange;
                }
                else if (_map.CompletedStageIndex < _filterMinStage[kvp.Key])
                {
                    txt.color = muted;
                }
                else
                {
                    txt.color = Color.white;
                }
            }
        }

        private void UpdateTelemetryInternal()
        {
            Vector2 pointerPos = ZInput.pointerPosition;
            if ((pointerPos - _lastPointerPos).sqrMagnitude <= 0.25f)
            {
                return;
            }
            _lastPointerPos = pointerPos;

            if (_minimap.m_mapImageLarge == null)
            {
                _telemetryText.text = "Hover over map to inspect";
                return;
            }

            RectTransform? mapRt = _minimap.m_mapImageLarge.transform as RectTransform;
            if (mapRt == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(mapRt, pointerPos, null, out Vector2 localPt))
            {
                _telemetryText.text = "Hover over map to inspect";
                return;
            }

            if (!mapRt.rect.Contains(localPt))
            {
                _telemetryText.text = "Hover over map to inspect";
                return;
            }

            Vector3 worldPos = s_screenToWorldPoint(_minimap, pointerPos);
            float wx = worldPos.x;
            float wz = worldPos.z;

            float r = Mathf.Sqrt(wx * wx + wz * wz);
            if (r > _map.WorldRadius)
            {
                _telemetryText.text = "Hover over map to inspect";
                return;
            }

            float elev = WorldGenerator.instance != null
                ? WorldGenerator.instance.GetHeight(wx, wz) - 30.0f
                : _map.SampleElevation(wx, wz) - _map.SeaLevel;
            WorldBiome biome = _map.SampleBiome(wx, wz);

            string text = string.Format(
                CultureInfo.InvariantCulture,
                "Pos: {0:0}, {1:0} (R={2:0}m)\nElev: {3:0}m\nBiome: {4}",
                wx, wz, r, elev, biome);

            if (_map.CompletedStageIndex >= WorldGenPipeline.GetStageIndex("climate"))
            {
                text += string.Format(
                    CultureInfo.InvariantCulture,
                    "\nMoisture: {0:0}%  Temp: {1:0}%",
                    _map.SampleMoisture(wx, wz) * 100f,
                    _map.SampleTemperature(wx, wz) * 100f);
            }

            _telemetryText.text = text;
        }

        private Color32 RenderHydrologyWatershed(float wx, float wz, float shade)
        {
            _map.WorldToGrid(wx, wz, out float fgx, out float fgz);
            int maxIdx = _map.Resolution - 1;
            int gx = Mathf.Clamp(Mathf.RoundToInt(fgx), 0, maxIdx);
            int gz = Mathf.Clamp(Mathf.RoundToInt(fgz), 0, maxIdx);
            return MapPreviewRenderer.RenderWatershedHydrologyPixel(_map, gx, gz, shade);
        }

        private static string FormatArea(float areaSqM)
        {
            if (areaSqM >= 1_000_000f)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:0.00} km²", areaSqM / 1_000_000f);
            }
            return string.Format(CultureInfo.InvariantCulture, "{0:0.0} ha", areaSqM / 10_000f);
        }

        private Texture2D GetOrBuildFilterTexture(MinimapFilterMode mode)
        {
            if (_textureCache.TryGetValue(mode, out Texture2D cached) && cached != null)
            {
                return cached;
            }

            Texture2D tex = BuildFilterTexture(mode);
            _textureCache[mode] = tex;
            return tex;
        }

        private Texture2D BuildFilterTexture(MinimapFilterMode mode)
        {
            var tex = new Texture2D(FilterTexSize, FilterTexSize, TextureFormat.RGBA32, mipChain: false)
            {
                name = $"VikingWorlds_Filter_{mode}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] pixels = new Color32[FilterTexSize * FilterTexSize];

            // Align pixel-for-pixel with Minimap UV [0, 1] -> m_textureSize * m_pixelSize
            float worldSpan = _minimap.m_textureSize * _minimap.m_pixelSize;
            float halfWorld = worldSpan * 0.5f;
            float worldRadiusSq = _map.WorldRadius * _map.WorldRadius;
            float sea = _map.SeaLevel;
            float step = _map.CellSize;
            float inv2Step = 1f / (2f * step);

            Color32 rimAbyss = new Color32(12, 20, 30, 255);

            for (int py = 0; py < FilterTexSize; py++)
            {
                float wz = ((py + 0.5f) / FilterTexSize) * worldSpan - halfWorld;
                int row = py * FilterTexSize;

                for (int px = 0; px < FilterTexSize; px++)
                {
                    float wx = ((px + 0.5f) / FilterTexSize) * worldSpan - halfWorld;
                    if (wx * wx + wz * wz > worldRadiusSq)
                    {
                        pixels[row + px] = rimAbyss;
                        continue;
                    }

                    float elev = _map.SampleElevation(wx, wz);
                    float hL = _map.SampleElevation(wx - step, wz);
                    float hR = _map.SampleElevation(wx + step, wz);
                    float hD = _map.SampleElevation(wx, wz - step);
                    float hU = _map.SampleElevation(wx, wz + step);

                    float dx = (hR - hL) * inv2Step;
                    float dz = (hU - hD) * inv2Step;
                    float shade = ComputeHillshade(dx, dz);

                    pixels[row + px] = mode switch
                    {
                        MinimapFilterMode.Elevation => RenderElevation(elev, sea, shade),
                        MinimapFilterMode.Hydrology => RenderHydrologyWatershed(wx, wz, shade),
                        MinimapFilterMode.Moisture => RenderMoisture(elev, sea, _map.SampleMoisture(wx, wz), shade),
                        MinimapFilterMode.Temperature => RenderTemperature(elev, sea, _map.SampleTemperature(wx, wz), shade),
                        MinimapFilterMode.BiomesFlat => RenderBiomeFlat(_map.SampleBiome(wx, wz), elev, sea),
                        _ => rimAbyss
                    };
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        private static float ComputeHillshade(float dx, float dz)
        {
            float nx = -dx * 2.2f;
            float nz = -dz * 2.2f;
            float ny = 1f;
            float invLen = 1f / Mathf.Sqrt(nx * nx + ny * ny + nz * nz);
            float dot = (nx * -0.55f + ny * 0.65f + nz * 0.52f) * invLen;
            return Mathf.Clamp01(dot * 0.85f + 0.25f);
        }

        private static Color32 RenderElevation(float elev, float sea, float shade)
        {
            if (Mathf.Abs(elev - sea) < 0.8f)
            {
                return new Color32(28, 36, 44, 255);
            }

            float r, g, b;
            if (elev <= sea)
            {
                float t = Mathf.Clamp01((sea - elev) / 90f);
                r = Mathf.Lerp(62f, 12f, t);
                g = Mathf.Lerp(135f, 34f, t);
                b = Mathf.Lerp(185f, 78f, t);
            }
            else
            {
                float h = elev - sea;
                if (h < 35f)
                {
                    float t = h / 35f;
                    r = Mathf.Lerp(76f, 138f, t);
                    g = Mathf.Lerp(148f, 168f, t);
                    b = Mathf.Lerp(68f, 84f, t);
                }
                else if (h < 95f)
                {
                    float t = (h - 35f) / 60f;
                    r = Mathf.Lerp(138f, 140f, t);
                    g = Mathf.Lerp(168f, 108f, t);
                    b = Mathf.Lerp(84f, 76f, t);
                }
                else
                {
                    float t = Mathf.Clamp01((h - 95f) / 85f);
                    r = Mathf.Lerp(140f, 245f, t);
                    g = Mathf.Lerp(108f, 248f, t);
                    b = Mathf.Lerp(76f, 252f, t);
                }

                float factor = 0.72f + shade * 0.45f;
                float phase = Mathf.Abs((h / 20f) - Mathf.Floor(h / 20f) - 0.5f);
                if (phase > 0.45f)
                {
                    factor *= 0.86f;
                }

                r *= factor;
                g *= factor;
                b *= factor;
            }

            return new Color32(ClampByte(r), ClampByte(g), ClampByte(b), 255);
        }

        private static Color32 RenderHydrology(float elev, float sea, float river, float shade)
        {
            if (elev <= sea)
            {
                float t = Mathf.Clamp01((sea - elev) / 90f);
                return new Color32(ClampByte(Mathf.Lerp(32f, 12f, t)), ClampByte(Mathf.Lerp(72f, 28f, t)), ClampByte(Mathf.Lerp(120f, 68f, t)), 255);
            }

            float factor = 0.70f + shade * 0.42f;
            float r = 92f * factor;
            float g = 112f * factor;
            float b = 82f * factor;

            if (river > 0.02f)
            {
                float blend = Mathf.Max(0.45f, Mathf.Clamp01(river * 1.45f));
                r = Mathf.Lerp(r, 42f, blend);
                g = Mathf.Lerp(g, 148f, blend);
                b = Mathf.Lerp(b, 225f, blend);
            }

            return new Color32(ClampByte(r), ClampByte(g), ClampByte(b), 255);
        }

        private static Color32 RenderMoisture(float elev, float sea, float moist, float shade)
        {
            if (elev <= sea) return new Color32(22, 48, 82, 255);

            float r, g, b;
            if (moist < 0.5f)
            {
                float t = moist * 2f;
                r = Mathf.Lerp(212f, 118f, t);
                g = Mathf.Lerp(166f, 168f, t);
                b = Mathf.Lerp(88f, 82f, t);
            }
            else
            {
                float t = (moist - 0.5f) * 2f;
                r = Mathf.Lerp(118f, 32f, t);
                g = Mathf.Lerp(168f, 142f, t);
                b = Mathf.Lerp(82f, 172f, t);
            }

            float factor = 0.75f + shade * 0.38f;
            return new Color32(ClampByte(r * factor), ClampByte(g * factor), ClampByte(b * factor), 255);
        }

        private static Color32 RenderTemperature(float elev, float sea, float temp, float shade)
        {
            if (elev <= sea) return new Color32(22, 48, 82, 255);

            float r, g, b;
            if (temp < 0.5f)
            {
                float t = temp * 2f;
                r = Mathf.Lerp(165f, 118f, t);
                g = Mathf.Lerp(215f, 178f, t);
                b = Mathf.Lerp(248f, 112f, t);
            }
            else
            {
                float t = (temp - 0.5f) * 2f;
                r = Mathf.Lerp(118f, 224f, t);
                g = Mathf.Lerp(178f, 82f, t);
                b = Mathf.Lerp(112f, 44f, t);
            }

            float factor = 0.75f + shade * 0.38f;
            return new Color32(ClampByte(r * factor), ClampByte(g * factor), ClampByte(b * factor), 255);
        }

        private static Color32 RenderBiomeFlat(WorldBiome biome, float elev, float sea)
        {
            if (Mathf.Abs(elev - sea) < 0.8f)
            {
                return new Color32(24, 30, 38, 255);
            }

            byte r, g, b;
            switch (biome)
            {
                case WorldBiome.Ocean:       r = 38;  g = 92;  b = 148; break;
                case WorldBiome.Meadows:     r = 112; g = 166; b = 68;  break;
                case WorldBiome.BlackForest: r = 56;  g = 104; b = 52;  break;
                case WorldBiome.Swamp:       r = 96;  g = 94;  b = 64;  break;
                case WorldBiome.Mountain:    r = 224; g = 230; b = 238; break;
                case WorldBiome.Plains:      r = 188; g = 164; b = 82;  break;
                case WorldBiome.Mistlands:   r = 98;  g = 86;  b = 118; break;
                case WorldBiome.AshLands:    r = 146; g = 52;  b = 42;  break;
                case WorldBiome.DeepNorth:   r = 208; g = 226; b = 240; break;
                default:                     r = 255; g = 0;   b = 255; break;
            }

            if (biome == WorldBiome.Ocean)
            {
                float depthNorm = Mathf.Clamp01((sea - elev) / 85f);
                float factor = 1.05f - depthNorm * 0.45f;
                return new Color32(ClampByte(r * factor), ClampByte(g * factor), ClampByte(b * factor), 255);
            }

            return new Color32(r, g, b, 255);
        }

        private static byte ClampByte(float v) => v <= 0f ? (byte)0 : (v >= 255f ? (byte)255 : (byte)v);

        private static Text CreateLabel(
            Transform parent,
            string text,
            Vector2 pos,
            Vector2 anchorMin,
            Vector2 anchorMax,
            float width,
            float height,
            Font font,
            int fontSize,
            Color color,
            TextAnchor align)
        {
            GameObject go = GUIManager.Instance.CreateText(
                text,
                parent,
                anchorMin,
                anchorMax,
                pos,
                font,
                fontSize,
                color,
                outline: true,
                Color.black,
                width,
                height,
                addContentSizeFitter: false);
            var rt = go.GetComponent<RectTransform>();
            rt.pivot = new Vector2(0f, 1f);
            Text t = go.GetComponent<Text>();
            t.alignment = align;
            return t;
        }
    }
}
