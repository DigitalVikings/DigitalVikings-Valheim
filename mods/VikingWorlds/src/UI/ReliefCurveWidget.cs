using System;
using System.Globalization;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VikingWorlds.WorldGen;
using VikingWorlds.WorldGen.Passes;

namespace VikingWorlds.UI
{
    /// <summary>
    /// Interactive 4-breakpoint C1 monotone spline editor with live input &amp; output
    /// height histograms for Stage 2 (<see cref="HypsometricReliefPass"/>).
    /// </summary>
    public sealed class ReliefCurveWidget : MonoBehaviour
    {
        private const int CurveTexW = 220;
        private const int CurveTexH = 156;
        private const int HistTexW = 128;
        private const int HistTexH = 156;
        private const int InputBins = 220;
        private const int OutputBins = 64;

        private WorldMapData _map = null!;
        private WorldMapConfig _config = null!;
        private Texture2D _curveTex = null!;
        private Texture2D _outHistTex = null!;
        private Color32[] _curvePixels = null!;
        private Color32[] _outPixels = null!;
        private RectTransform _curveRt = null!;
        private readonly RectTransform[] _handles = new RectTransform[4];
        private Text _readoutText = null!;
        private Text _curveYTop = null!;
        private Text _curveY75 = null!;
        private Text _curveY50 = null!;
        private Text _curveY25 = null!;
        private Text _outYTop = null!;
        private Text _outY50 = null!;
        private Text _outMaxPctText = null!;

        private readonly float[] _inputQuantileHeight = new float[InputBins];
        private readonly float[] _xs = new float[HypsometricReliefPass.KnotCount];
        private readonly float[] _ys = new float[HypsometricReliefPass.KnotCount];
        private readonly float[] _tangents = new float[HypsometricReliefPass.KnotCount];

        public static GameObject Create(Transform parent, WorldMapData map, Font font)
        {
            var root = new GameObject("ReliefCurveWidget", typeof(RectTransform), typeof(ReliefCurveWidget));
            root.transform.SetParent(parent, false);
            var rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(450f, 270f);
            rt.anchoredPosition = Vector2.zero;

            var widget = root.GetComponent<ReliefCurveWidget>();
            widget.Initialize(map, font);
            return root;
        }

        private void Initialize(WorldMapData map, Font font)
        {
            _map = map;
            _config = map.Config;
            Color orange = GUIManager.Instance.ValheimOrange;

            ComputeInputHistogram();

            // Headers
            CreateLabel(transform, "Target CDF (Area % -> Height)", new Vector2(-76f, 132f), 220f, 16f, font, 11, orange, TextAnchor.MiddleCenter);
            CreateLabel(transform, "Output Distribution", new Vector2(148f, 132f), 144f, 16f, font, 11, orange, TextAnchor.MiddleCenter);

            // Curve Graph
            var curveGo = new GameObject("CurveGraph", typeof(RectTransform), typeof(RawImage));
            curveGo.transform.SetParent(transform, false);
            _curveRt = curveGo.GetComponent<RectTransform>();
            _curveRt.sizeDelta = new Vector2(CurveTexW, CurveTexH);
            _curveRt.anchoredPosition = new Vector2(-76f, 44f);

            _curveTex = new Texture2D(CurveTexW, CurveTexH, TextureFormat.RGBA32, mipChain: false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            _curvePixels = new Color32[CurveTexW * CurveTexH];
            curveGo.GetComponent<RawImage>().texture = _curveTex;

            // Curve Left Y-axis ticks
            Color axisCol = new Color(0.82f, 0.82f, 0.82f);
            _curveYTop = CreateLabel(transform, string.Empty, new Vector2(-207f, 116f), 36f, 14f, font, 9, axisCol, TextAnchor.MiddleRight);
            _curveY75 = CreateLabel(transform, string.Empty, new Vector2(-207f, 80f), 36f, 14f, font, 9, axisCol, TextAnchor.MiddleRight);
            _curveY50 = CreateLabel(transform, string.Empty, new Vector2(-207f, 44f), 36f, 14f, font, 9, axisCol, TextAnchor.MiddleRight);
            _curveY25 = CreateLabel(transform, string.Empty, new Vector2(-207f, 8f), 36f, 14f, font, 9, axisCol, TextAnchor.MiddleRight);
            CreateLabel(transform, "0m", new Vector2(-207f, -28f), 36f, 14f, font, 9, axisCol, TextAnchor.MiddleRight);

            // Curve Bottom X-axis ticks
            CreateLabel(transform, "0%", new Vector2(-170f, -44f), 32f, 14f, font, 9, axisCol, TextAnchor.MiddleLeft);
            CreateLabel(transform, "50% Area", new Vector2(-76f, -44f), 80f, 14f, font, 9, axisCol, TextAnchor.MiddleCenter);
            CreateLabel(transform, "100%", new Vector2(18f, -44f), 36f, 14f, font, 9, axisCol, TextAnchor.MiddleRight);

            // 4 Draggable Handles
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var hGo = new GameObject($"Handle_{i}", typeof(RectTransform), typeof(Image), typeof(CurveHandleDragger));
                hGo.transform.SetParent(_curveRt, false);
                var hRt = hGo.GetComponent<RectTransform>();
                hRt.sizeDelta = new Vector2(12f, 12f);
                hRt.anchorMin = Vector2.zero;
                hRt.anchorMax = Vector2.zero;
                hGo.GetComponent<Image>().color = orange;
                hGo.GetComponent<CurveHandleDragger>().Init(this, idx);
                _handles[i] = hRt;
            }

            // Output Histogram
            var histGo = new GameObject("OutputHist", typeof(RectTransform), typeof(RawImage));
            histGo.transform.SetParent(transform, false);
            var hRtOut = histGo.GetComponent<RectTransform>();
            hRtOut.sizeDelta = new Vector2(144f, HistTexH);
            hRtOut.anchoredPosition = new Vector2(148f, 44f);

            _outHistTex = new Texture2D(HistTexW, HistTexH, TextureFormat.RGBA32, mipChain: false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            _outPixels = new Color32[HistTexW * HistTexH];
            histGo.GetComponent<RawImage>().texture = _outHistTex;

            // Output Histogram Left Y-axis ticks
            _outYTop = CreateLabel(transform, string.Empty, new Vector2(55f, 116f), 36f, 14f, font, 9, axisCol, TextAnchor.MiddleRight);
            _outY50 = CreateLabel(transform, string.Empty, new Vector2(55f, 44f), 36f, 14f, font, 9, axisCol, TextAnchor.MiddleRight);
            CreateLabel(transform, "0m", new Vector2(55f, -28f), 36f, 14f, font, 9, axisCol, TextAnchor.MiddleRight);

            // Output Histogram Bottom X-axis ticks
            CreateLabel(transform, "0%", new Vector2(92f, -44f), 32f, 14f, font, 9, axisCol, TextAnchor.MiddleLeft);
            CreateLabel(transform, "Land Share", new Vector2(148f, -44f), 68f, 14f, font, 9, axisCol, TextAnchor.MiddleCenter);
            _outMaxPctText = CreateLabel(transform, "0%", new Vector2(204f, -44f), 36f, 14f, font, 9, axisCol, TextAnchor.MiddleRight);

            // Breakpoint readout
            _readoutText = CreateLabel(transform, string.Empty, new Vector2(0f, -68f), 446f, 18f, font, 10, new Color(0.88f, 0.88f, 0.88f), TextAnchor.MiddleCenter);

            // Bottom Sliders: Peak Height + Pre-Smooth
            WorldGenStudioPanel.CreateInlineSliderControl(
                transform,
                "Peak Height",
                "Summit height at 100% (m)",
                _config.MountainMaxHeight,
                80f,
                360f,
                new Vector2(-112f, -108f),
                216f,
                font,
                v =>
                {
                    _config.MountainMaxHeight = v;
                    RefreshVisuals();
                });

            WorldGenStudioPanel.CreateInlineSliderControl(
                transform,
                "Smooth Rad",
                "Gaussian smooth radius (m)",
                _config.ReliefSmoothRadius,
                0f,
                600f,
                new Vector2(112f, -108f),
                216f,
                font,
                v => _config.ReliefSmoothRadius = v);

            RefreshVisuals();
        }

        private void ComputeInputHistogram()
        {
            float[] elev = _map.Elevation;
            float sea = _map.SeaLevel;
            float maxH = 0f;
            int totalLand = 0;
            for (int i = 0; i < elev.Length; i++)
            {
                float h = elev[i] - sea;
                if (h > 0f)
                {
                    if (h > maxH) maxH = h;
                    totalLand++;
                }
            }

            if (totalLand == 0 || maxH <= 1e-4f) return;

            const int HistBins = 1024;
            int[] counts = new int[HistBins];
            float invMax = (HistBins - 1) / maxH;
            for (int i = 0; i < elev.Length; i++)
            {
                float h = elev[i] - sea;
                if (h <= 0f) continue;
                int b = Math.Clamp((int)(h * invMax), 0, HistBins - 1);
                counts[b]++;
            }

            int accum = 0;
            int qIdx = 0;
            float binStep = maxH / (HistBins - 1);
            for (int b = 0; b < HistBins && qIdx < InputBins; b++)
            {
                accum += counts[b];
                float cdf = accum / (float)totalLand;
                while (qIdx < InputBins && cdf >= qIdx / (float)(InputBins - 1))
                {
                    _inputQuantileHeight[qIdx] = b * binStep;
                    qIdx++;
                }
            }
            while (qIdx < InputBins)
            {
                _inputQuantileHeight[qIdx++] = maxH;
            }
        }

        internal void OnHandleDragged(int idx, PointerEventData eventData)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_curveRt, eventData.position, eventData.pressEventCamera, out Vector2 localPt))
            {
                return;
            }

            Vector2 norm = Rect.PointToNormalized(_curveRt.rect, localPt);
            float prevX = idx == 0 ? 0f : _config.ReliefCurveX[idx - 1];
            float nextX = idx == 3 ? 1f : _config.ReliefCurveX[idx + 1];
            float prevY = idx == 0 ? 0f : _config.ReliefCurveY[idx - 1];
            float nextY = idx == 3 ? 1f : _config.ReliefCurveY[idx + 1];

            _config.ReliefCurveX[idx] = Mathf.Clamp(norm.x, prevX + 0.04f, nextX - 0.04f);
            _config.ReliefCurveY[idx] = Mathf.Clamp(norm.y, prevY, nextY);

            RefreshVisuals();
        }

        public void RefreshVisuals()
        {
            HypsometricReliefPass.PrepareKnots(_config, _xs, _ys, _tangents);

            for (int i = 0; i < 4; i++)
            {
                _handles[i].anchoredPosition = new Vector2(_xs[i + 1] * CurveTexW, _ys[i + 1] * CurveTexH);
            }

            DrawCurveTexture();
            DrawOutputHistogram();

            float peak = Math.Max(10f, _config.MountainMaxHeight);
            _curveYTop.text = $"{peak:0}m";
            _curveY75.text = $"{peak * 0.75f:0}m";
            _curveY50.text = $"{peak * 0.50f:0}m";
            _curveY25.text = $"{peak * 0.25f:0}m";
            _outYTop.text = $"{peak:0}m";
            _outY50.text = $"{peak * 0.50f:0}m";
            _readoutText.text = string.Format(
                CultureInfo.InvariantCulture,
                "P1:{0:0}%->{1:0}m   P2:{2:0}%->{3:0}m   P3:{4:0}%->{5:0}m   P4:{6:0}%->{7:0}m",
                _xs[1] * 100f, _ys[1] * peak,
                _xs[2] * 100f, _ys[2] * peak,
                _xs[3] * 100f, _ys[3] * peak,
                _xs[4] * 100f, _ys[4] * peak);
        }

        private void DrawCurveTexture()
        {
            Color32 bg = new Color32(18, 16, 14, 240);
            Color32 grid = new Color32(42, 38, 34, 255);
            Color32 diag = new Color32(58, 54, 48, 255);
            Color32 histCol = new Color32(54, 96, 138, 255);
            Color32 curveCol = new Color32(235, 145, 42, 255);

            for (int i = 0; i < _curvePixels.Length; i++) _curvePixels[i] = bg;

            for (int g = 1; g < 4; g++)
            {
                int gx = (g * CurveTexW) / 4;
                int gy = (g * CurveTexH) / 4;
                for (int y = 0; y < CurveTexH; y++) _curvePixels[y * CurveTexW + gx] = grid;
                for (int x = 0; x < CurveTexW; x++) _curvePixels[gy * CurveTexW + x] = grid;
            }

            float invPeak = 1f / Math.Max(10f, _config.MountainMaxHeight);
            for (int x = 0; x < CurveTexW; x++)
            {
                int dy = (x * (CurveTexH - 1)) / (CurveTexW - 1);
                _curvePixels[dy * CurveTexW + x] = diag;

                int inCdfY = Math.Clamp((int)(_inputQuantileHeight[x] * invPeak * (CurveTexH - 1)), 0, CurveTexH - 1);
                for (int y = 0; y <= inCdfY; y++)
                {
                    _curvePixels[y * CurveTexW + x] = histCol;
                }
            }

            for (int x = 0; x < CurveTexW; x++)
            {
                float u = x / (float)(CurveTexW - 1);
                float val = HypsometricReliefPass.Evaluate(u, _xs, _ys, _tangents);
                int cy = Math.Clamp((int)(val * (CurveTexH - 1)), 0, CurveTexH - 1);
                for (int dy = -1; dy <= 1; dy++)
                {
                    int py = cy + dy;
                    if ((uint)py < (uint)CurveTexH)
                    {
                        _curvePixels[py * CurveTexW + x] = curveCol;
                    }
                }
            }

            _curveTex.SetPixels32(_curvePixels);
            _curveTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        }

        private void DrawOutputHistogram()
        {
            const int Samples = 256;
            int[] outBins = new int[OutputBins];
            int maxOut = 1;
            for (int i = 0; i < Samples; i++)
            {
                float p = i / (float)(Samples - 1);
                float val = HypsometricReliefPass.Evaluate(p, _xs, _ys, _tangents);
                int ob = Math.Clamp((int)(val * (OutputBins - 1)), 0, OutputBins - 1);
                outBins[ob]++;
                if (outBins[ob] > maxOut) maxOut = outBins[ob];
            }

            Color32 bg = new Color32(18, 16, 14, 240);
            Color32 barCol = new Color32(218, 162, 54, 255);
            for (int i = 0; i < _outPixels.Length; i++) _outPixels[i] = bg;

            float invMax = 1f / maxOut;
            for (int y = 0; y < HistTexH; y++)
            {
                int ob = (y * (OutputBins - 1)) / (HistTexH - 1);
                int barW = (int)(outBins[ob] * invMax * (HistTexW - 6));
                int row = y * HistTexW;
                for (int x = 0; x < barW; x++)
                {
                    _outPixels[row + x] = barCol;
                }
            }

            _outHistTex.SetPixels32(_outPixels);
            _outHistTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);

            float maxSharePct = (maxOut / (float)Samples) * 100f;
            _outMaxPctText.text = string.Format(CultureInfo.InvariantCulture, "{0:0.#}%", maxSharePct);
        }

        private void OnDestroy()
        {
            if (_curveTex != null) Destroy(_curveTex);
            if (_outHistTex != null) Destroy(_outHistTex);
        }

        private static Text CreateLabel(
            Transform parent,
            string text,
            Vector2 pos,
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
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                pos,
                font,
                fontSize,
                color,
                outline: true,
                Color.black,
                width,
                height,
                addContentSizeFitter: false);
            Text t = go.GetComponent<Text>();
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        private sealed class CurveHandleDragger : MonoBehaviour, IPointerDownHandler, IDragHandler
        {
            private ReliefCurveWidget _owner = null!;
            private int _index;

            public void Init(ReliefCurveWidget owner, int index)
            {
                _owner = owner;
                _index = index;
            }

            public void OnPointerDown(PointerEventData eventData) => _owner.OnHandleDragged(_index, eventData);
            public void OnDrag(PointerEventData eventData) => _owner.OnHandleDragged(_index, eventData);
        }
    }
}
