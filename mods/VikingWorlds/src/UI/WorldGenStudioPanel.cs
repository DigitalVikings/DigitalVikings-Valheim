using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Jotunn.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VikingWorlds.Patches;
using VikingWorlds.Persistence;
using VikingWorlds.WorldGen;

namespace VikingWorlds.UI
{
    /// <summary>
    /// Interactive World-Gen Studio panel anchored to the right half of <c>FejdStartup.m_startGamePanel</c>.
    /// Strictly controlled by the manual Open UI / Close UI button above New.
    /// </summary>
    public sealed class WorldGenStudioPanel
    {
        public static WorldGenStudioPanel? Instance { get; private set; }

        public bool IsOpen { get; private set; }

        private readonly GameObject _root;
        private readonly GameObject _contentContainer;
        private readonly GameObject _vanillaPlaceholder;
        private readonly Text _headerText;
        private readonly Text _statusText;
        private readonly List<Image> _stepNodes = new List<Image>();
        private readonly List<Image> _stepConnectors = new List<Image>();
        private readonly List<Text> _stepLabels = new List<Text>();

        private static readonly MapPreviewView[] ViewOrder =
        {
            MapPreviewView.Regions,
            MapPreviewView.Elevation,
            MapPreviewView.Moisture,
            MapPreviewView.Temperature,
            MapPreviewView.Biomes
        };

        private readonly RawImage _previewImage;
        private readonly Texture2D _previewTexture;
        private readonly Color32[] _previewBuffer;
        private readonly Button[] _viewButtons = new Button[5];

        private readonly Text _nextStageTitle;
        private readonly Text _stageBriefText;
        private readonly Transform _slidersContainer;
        private readonly List<GameObject> _dynamicControls = new List<GameObject>();

        private readonly Button _runNextBtn;
        private readonly Text _runNextLabel;
        private readonly Button _runAllBtn;
        private readonly Button _rollbackBtn;

        private readonly Toggle _skipVegToggle;
        private readonly Toggle _skipPoisToggle;
        private readonly Toggle _skipCreaturesToggle;
        private readonly Toggle _skipClutterToggle;
        private readonly Toggle _skipAltBiomesToggle;
        private readonly Toggle _disableFogToggle;
        private readonly Toggle _disableCloudsToggle;
        private readonly Toggle _disableYggdrasilToggle;
        private readonly Toggle _microNoiseToggle;
        private readonly Slider _microNoiseSlider;
        private readonly InputField _microNoiseInput;

        private World? _currentWorld;
        private WorldMapData? _currentMap;
        private MapPreviewView _activeView = MapPreviewView.Elevation;
        private int _displayedStageIndex = 1;
        private int _stage1TabIndex = 0;
        private int _stage6TabIndex = 0;
        private bool _isBusy;
        private bool _suppressToggleEvents;

        private WorldGenStudioPanel(Transform parent)
        {
            Font font = GUIManager.Instance.AveriaSerifBold ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            Color orange = GUIManager.Instance.ValheimOrange;

            _root = GUIManager.Instance.CreateWoodpanel(
                parent,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(385f, 0f),
                width: 800f,
                height: 760f,
                draggable: false);
            _root.name = "VikingWorlds_StudioPanel";

            _headerText = CreateLabel(_root.transform, "World-Gen Studio", new Vector2(0f, 345f), 760f, 30f, font, 20, orange, TextAnchor.MiddleCenter);

            _vanillaPlaceholder = new GameObject("VanillaPlaceholder", typeof(RectTransform));
            _vanillaPlaceholder.transform.SetParent(_root.transform, false);
            var vpRt = _vanillaPlaceholder.GetComponent<RectTransform>();
            vpRt.sizeDelta = new Vector2(580f, 200f);
            CreateLabel(
                _vanillaPlaceholder.transform,
                "Vanilla World Selected\n\nSelect or create a VikingWorlds world to use the World-Gen Studio.",
                Vector2.zero,
                560f,
                160f,
                font,
                16,
                Color.white,
                TextAnchor.MiddleCenter);

            _contentContainer = new GameObject("StudioContent", typeof(RectTransform));
            _contentContainer.transform.SetParent(_root.transform, false);
            var ccRt = _contentContainer.GetComponent<RectTransform>();
            ccRt.sizeDelta = new Vector2(770f, 690f);
            ccRt.anchoredPosition = new Vector2(0f, -15f);

            // Visual Stage Stepper bar (o===o===o===o===o===o===o)
            BuildVisualStepper(_contentContainer.transform, font);

            // Left column: 512x512 Preview + View buttons + Runtime Layer Toggles
            _previewTexture = new Texture2D(MapPreviewRenderer.PreviewSize, MapPreviewRenderer.PreviewSize, TextureFormat.RGBA32, mipChain: false);
            _previewTexture.wrapMode = TextureWrapMode.Clamp;
            _previewBuffer = new Color32[MapPreviewRenderer.PreviewSize * MapPreviewRenderer.PreviewSize];

            var previewGo = new GameObject("MapPreview", typeof(RectTransform), typeof(RawImage));
            previewGo.transform.SetParent(_contentContainer.transform, false);
            var pRt = previewGo.GetComponent<RectTransform>();
            pRt.sizeDelta = new Vector2(290f, 290f);
            pRt.anchoredPosition = new Vector2(-230f, 134f);
            _previewImage = previewGo.GetComponent<RawImage>();
            _previewImage.texture = _previewTexture;

            string[] viewNames = { "Regions", "Elev", "Moist", "Temp", "Biomes" };
            for (int i = 0; i < ViewOrder.Length; i++)
            {
                MapPreviewView v = ViewOrder[i];
                float bx = -346f + i * 58f;
                GameObject btnGo = GUIManager.Instance.CreateButton(
                    viewNames[i],
                    _contentContainer.transform,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(bx, -28f),
                    54f,
                    24f);
                Text btnTxt = btnGo.GetComponentInChildren<Text>();
                if (btnTxt != null) btnTxt.fontSize = 10;
                Button btn = btnGo.GetComponent<Button>();
                btn.onClick.AddListener(() => SelectView(v));
                _viewButtons[i] = btn;
            }

            // Runtime Layer Toggles (bottom-left)
            CreateLabel(_contentContainer.transform, "Runtime Layers", new Vector2(-230f, -56f), 290f, 20f, font, 14, orange, TextAnchor.MiddleLeft);
            _skipVegToggle = CreateLabeledToggle(_contentContainer.transform, "Skip Vegetation", new Vector2(-230f, -76f), font, v => OnLayerToggleChanged(c => c.SkipVegetation = v));
            _skipPoisToggle = CreateLabeledToggle(_contentContainer.transform, "Skip POIs", new Vector2(-230f, -94f), font, v => OnLayerToggleChanged(c => c.SkipPOIs = v));
            _skipCreaturesToggle = CreateLabeledToggle(_contentContainer.transform, "Skip Creatures", new Vector2(-230f, -112f), font, v => OnLayerToggleChanged(c => c.SkipCreatures = v));
            _skipClutterToggle = CreateLabeledToggle(_contentContainer.transform, "Skip Clutter (Grass)", new Vector2(-230f, -130f), font, v => OnLayerToggleChanged(c => c.SkipClutter = v));
            _skipAltBiomesToggle = CreateLabeledToggle(_contentContainer.transform, "Skip AltBiomes", new Vector2(-230f, -148f), font, v => OnLayerToggleChanged(c => c.SkipAltBiomes = v));
            _disableFogToggle = CreateLabeledToggle(_contentContainer.transform, "No Fog / Mist", new Vector2(-230f, -166f), font, v => OnLayerToggleChanged(c => c.DisableFog = v));
            _disableCloudsToggle = CreateLabeledToggle(_contentContainer.transform, "No Clouds", new Vector2(-230f, -184f), font, v => OnLayerToggleChanged(c => c.DisableClouds = v));
            _disableYggdrasilToggle = CreateLabeledToggle(_contentContainer.transform, "No Yggdrasil Tree", new Vector2(-230f, -202f), font, v => OnLayerToggleChanged(c => c.DisableYggdrasil = v));
            _microNoiseToggle = CreateLabeledToggle(_contentContainer.transform, "1m Micro-Noise", new Vector2(-230f, -220f), font, v => OnLayerToggleChanged(c => c.EnableMicroNoise = v));
            (_microNoiseSlider, _microNoiseInput) = CreateInlineSliderControl(
                _contentContainer.transform,
                "Noise Str",
                "Amplitude of 1m 3D surface detail",
                1.0f,
                0f,
                3f,
                new Vector2(-230f, -254f),
                290f,
                font,
                v => OnLayerToggleChanged(c => c.MicroNoiseStrength = v));

            // Right column: Upcoming Pass Brief + 2-Column Stage Sliders + Run/Rollback Actions
            _nextStageTitle = CreateLabel(_contentContainer.transform, "Stage Controls", new Vector2(100f, 272f), 340f, 24f, font, 15, orange, TextAnchor.MiddleLeft);

            GameObject resetBtnGo = GUIManager.Instance.CreateButton("Reset Defaults", _contentContainer.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(329f, 272f), 102f, 22f);
            Text resetBtnTxt = resetBtnGo.GetComponentInChildren<Text>();
            if (resetBtnTxt != null) resetBtnTxt.fontSize = 11;
            resetBtnGo.GetComponent<Button>().onClick.AddListener(ResetDisplayedStageDefaults);

            var briefBgGo = new GameObject("StageBriefBox", typeof(RectTransform), typeof(Image));
            briefBgGo.transform.SetParent(_contentContainer.transform, false);
            var briefRt = briefBgGo.GetComponent<RectTransform>();
            briefRt.sizeDelta = new Vector2(450f, 56f);
            briefRt.anchoredPosition = new Vector2(155f, 228f);
            briefBgGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);
            _stageBriefText = CreateLabel(briefBgGo.transform, string.Empty, Vector2.zero, 434f, 46f, font, 12, new Color(0.88f, 0.88f, 0.88f), TextAnchor.UpperLeft);

            var slidersGo = new GameObject("SlidersContainer", typeof(RectTransform));
            slidersGo.transform.SetParent(_contentContainer.transform, false);
            var scRt = slidersGo.GetComponent<RectTransform>();
            scRt.sizeDelta = new Vector2(450f, 280f);
            scRt.anchoredPosition = new Vector2(155f, 45f);
            _slidersContainer = slidersGo.transform;

            // Action Buttons (bottom-right)
            GameObject runNextGo = GUIManager.Instance.CreateButton("Run Next Stage", _contentContainer.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(155f, -135f), 450f, 34f);
            _runNextBtn = runNextGo.GetComponent<Button>();
            _runNextLabel = runNextGo.GetComponentInChildren<Text>();
            _runNextBtn.onClick.AddListener(() => RunNextStageAsync());

            GameObject runAllGo = GUIManager.Instance.CreateButton("Run All Remaining", _contentContainer.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40f, -177f), 220f, 32f);
            _runAllBtn = runAllGo.GetComponent<Button>();
            _runAllBtn.onClick.AddListener(() => RunAllRemainingAsync());

            GameObject rollbackGo = GUIManager.Instance.CreateButton("Roll Back 1 Stage", _contentContainer.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(270f, -177f), 220f, 32f);
            _rollbackBtn = rollbackGo.GetComponent<Button>();
            _rollbackBtn.onClick.AddListener(RollbackOneStage);

            _statusText = CreateLabel(_contentContainer.transform, "Ready.", new Vector2(0f, -315f), 740f, 26f, font, 13, Color.white, TextAnchor.MiddleCenter);

            _root.SetActive(false);
            IsOpen = false;
        }

        public static WorldGenStudioPanel GetOrCreate(Transform startGamePanelTransform)
        {
            if (Instance != null && Instance._root != null)
            {
                return Instance;
            }
            Instance = new WorldGenStudioPanel(startGamePanelTransform);
            return Instance;
        }

        public void SetOpen(bool open, World? selectedWorld)
        {
            IsOpen = open;
            _root.SetActive(open);
            if (open)
            {
                RefreshForWorld(selectedWorld);
            }
        }

        public void RefreshForWorld(World? world)
        {
            _currentWorld = world;
            if (!IsOpen) return;

            if (world == null || world.m_menu || !WorldCompatibilityPatches.IsVikingWorld(world))
            {
                _currentMap = null;
                _headerText.text = "World-Gen Studio";
                _contentContainer.SetActive(false);
                _vanillaPlaceholder.SetActive(true);
                return;
            }

            _vanillaPlaceholder.SetActive(false);
            _contentContainer.SetActive(true);
            _headerText.text = $"World-Gen Studio — {world.m_name}";

            _currentMap = WorldProjectStorage.LoadProject(world.m_name);
            if (_currentMap == null)
            {
                _currentMap = WorldMapData.CreateInitialized(world.m_seed, WorldMapConfig.CreateDefault());
                WorldProjectStorage.SaveProjectMetadata(world.m_name, world.m_seed, 0, _currentMap.Config);
            }

            SyncUiFromMap();
        }

        private void BuildVisualStepper(Transform parent, Font font)
        {
            int totalNodes = WorldGenPipeline.Stages.Count + 1; // 0..N
            float totalWidth = 680f;
            float stepX = totalNodes > 1 ? totalWidth / (totalNodes - 1) : 0f;
            float startX = -totalWidth * 0.5f;
            float barY = 324f;

            for (int i = 0; i < totalNodes; i++)
            {
                float x = startX + i * stepX;

                if (i > 0)
                {
                    var connGo = new GameObject($"StepConn_{i}", typeof(RectTransform), typeof(Image));
                    connGo.transform.SetParent(parent, false);
                    var cRt = connGo.GetComponent<RectTransform>();
                    cRt.sizeDelta = new Vector2(stepX - 18f, 4f);
                    cRt.anchoredPosition = new Vector2(x - stepX * 0.5f, barY);
                    _stepConnectors.Add(connGo.GetComponent<Image>());
                }

                var nodeGo = new GameObject($"StepNode_{i}", typeof(RectTransform), typeof(Image));
                nodeGo.transform.SetParent(parent, false);
                var nRt = nodeGo.GetComponent<RectTransform>();
                nRt.sizeDelta = new Vector2(18f, 18f);
                nRt.anchoredPosition = new Vector2(x, barY);
                _stepNodes.Add(nodeGo.GetComponent<Image>());

                string labelStr = i == 0 ? "0. Init" : $"{i}. {WorldGenPipeline.Stages[i - 1].DisplayName}";
                Text lbl = CreateLabel(parent, labelStr, new Vector2(x, barY - 18f), stepX + 8f, 18f, font, 10, Color.white, TextAnchor.MiddleCenter);
                _stepLabels.Add(lbl);
            }
        }

        private void SyncUiFromMap()
        {
            if (_currentMap == null) return;

            int completed = _currentMap.CompletedStageIndex;
            int totalStages = WorldGenPipeline.Stages.Count;

            // Update visual o===o===o stepper
            Color doneColor = GUIManager.Instance.ValheimOrange;
            Color activeColor = new Color(1f, 0.88f, 0.45f, 1f);
            Color pendingColor = new Color(0.24f, 0.21f, 0.18f, 0.95f);

            for (int i = 0; i < _stepNodes.Count; i++)
            {
                if (i <= completed)
                {
                    _stepNodes[i].color = doneColor;
                    _stepLabels[i].color = Color.white;
                }
                else if (i == completed + 1)
                {
                    _stepNodes[i].color = activeColor;
                    _stepLabels[i].color = activeColor;
                }
                else
                {
                    _stepNodes[i].color = pendingColor;
                    _stepLabels[i].color = new Color(0.65f, 0.65f, 0.65f, 1f);
                }

                if (i > 0 && i - 1 < _stepConnectors.Count)
                {
                    _stepConnectors[i - 1].color = i <= completed ? doneColor : pendingColor;
                }
            }

            // Gate view buttons
            for (int i = 0; i < ViewOrder.Length; i++)
            {
                bool unlocked = WorldGenPipeline.IsViewUnlocked(completed, ViewOrder[i]);
                _viewButtons[i].interactable = unlocked;
            }
            if (!WorldGenPipeline.IsViewUnlocked(completed, _activeView))
            {
                _activeView = MapPreviewView.Elevation;
            }

            MapPreviewRenderer.RenderToTexture(_currentMap, _activeView, _previewTexture, _previewBuffer);

            // Sync runtime layer toggles
            _suppressToggleEvents = true;
            _skipVegToggle.isOn = _currentMap.Config.SkipVegetation;
            _skipPoisToggle.isOn = _currentMap.Config.SkipPOIs;
            _skipCreaturesToggle.isOn = _currentMap.Config.SkipCreatures;
            _skipClutterToggle.isOn = _currentMap.Config.SkipClutter;
            _skipAltBiomesToggle.isOn = _currentMap.Config.SkipAltBiomes;
            _disableFogToggle.isOn = _currentMap.Config.DisableFog;
            _disableCloudsToggle.isOn = _currentMap.Config.DisableClouds;
            _disableYggdrasilToggle.isOn = _currentMap.Config.DisableYggdrasil;
            _microNoiseToggle.isOn = _currentMap.Config.EnableMicroNoise;
            _microNoiseSlider.SetValueWithoutNotify(_currentMap.Config.MicroNoiseStrength);
            _microNoiseInput.SetTextWithoutNotify(_currentMap.Config.MicroNoiseStrength.ToString("0.##", CultureInfo.InvariantCulture));
            _suppressToggleEvents = false;

            // Update action buttons
            bool hasNext = completed < totalStages;
            _runNextBtn.interactable = !_isBusy && hasNext;
            _runAllBtn.interactable = !_isBusy && hasNext;
            _rollbackBtn.interactable = !_isBusy && completed > 0;
            _runNextLabel.text = hasNext
                ? $"Run Stage {completed + 1}: {WorldGenPipeline.Stages[completed].DisplayName}"
                : "All Stages Complete";

            RebuildStageSliders(hasNext ? completed + 1 : totalStages, !hasNext);
        }

        private void RebuildStageSliders(int stageIndex, bool allComplete)
        {
            for (int i = 0; i < _dynamicControls.Count; i++)
            {
                UnityEngine.Object.Destroy(_dynamicControls[i]);
            }
            _dynamicControls.Clear();

            if (_currentMap == null || stageIndex < 1 || stageIndex > WorldGenPipeline.Stages.Count) return;

            _displayedStageIndex = stageIndex;
            string stageId = WorldGenPipeline.Stages[stageIndex - 1].Id;
            _nextStageTitle.text = allComplete
                ? "All Stages Complete"
                : $"Upcoming Stage {stageIndex}: {WorldGenPipeline.Stages[stageIndex - 1].DisplayName}";
            _stageBriefText.text = GetStageBrief(stageId, allComplete);

            WorldMapConfig cfg = _currentMap.Config;
            int slotIndex = 0;

            switch (stageId)
            {
                case "regions":
                    BuildRegionsControls(cfg);
                    break;
                case "landmass":
                    BuildLandmassTabControls(cfg);
                    break;
                case "relief":
                    if (_currentMap != null)
                    {
                        Font font = GUIManager.Instance.AveriaSerifBold ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
                        _dynamicControls.Add(ReliefCurveWidget.Create(_slidersContainer, _currentMap, font));
                    }
                    break;
                case "fixups":
                    BuildFixupsControls(cfg);
                    break;
                case "erosion":
                    AddStageSlider("Droplets (k)", "Hydraulic erosion droplet count", cfg.ErosionDroplets / 1000f, 20f, 350f, v => cfg.ErosionDroplets = (int)(v * 1000f), ref slotIndex);
                    AddStageSlider("Erode Speed", "Rate of soil removal on slopes", cfg.ErodeSpeed, 0.05f, 0.70f, v => cfg.ErodeSpeed = v, ref slotIndex);
                    AddStageSlider("Deposit Speed", "Rate of sediment buildup in basins", cfg.DepositSpeed, 0.05f, 0.70f, v => cfg.DepositSpeed = v, ref slotIndex);
                    break;
                case "hydrology":
                    Font hydroFont = GUIManager.Instance.AveriaSerifBold ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
                    AddCompactStageToggle("Continental Only", cfg.ContinentalWatershedsOnly, new Vector2(-148f, 122f), hydroFont, v => cfg.ContinentalWatershedsOnly = v);
                    AddCompactStageToggle("Enable Lakes", cfg.EnableLakes, new Vector2(0f, 122f), hydroFont, v => cfg.EnableLakes = v);
                    AddCompactStageToggle("Enable Estuaries", cfg.EnableEstuaries, new Vector2(148f, 122f), hydroFont, v => cfg.EnableEstuaries = v);
                    AddStageSliderAt("Min Basin km²", "Minimum drainage area to keep a watershed", cfg.MinWatershedAreaKm2, 0.05f, 4.0f, v => cfg.MinWatershedAreaKm2 = v, ref slotIndex, startY: 84f, stride: 42f);
                    AddStageSliderAt("Max / Cont.", "Max watersheds kept per continental region", cfg.MaxWatershedsPerContinent, 1f, 8f, v => cfg.MaxWatershedsPerContinent = (int)Math.Round(v), ref slotIndex, startY: 84f, stride: 42f);
                    AddStageSliderAt("Min Riv Flow", "Drainage needed to form a river", cfg.MinRiverFlow, 10f, 80f, v => cfg.MinRiverFlow = v, ref slotIndex, startY: 84f, stride: 42f);
                    AddStageSliderAt("Carve Depth", "Max river valley depth for major rivers (m)", cfg.RiverCarveDepth, 2.0f, 28.0f, v => cfg.RiverCarveDepth = v, ref slotIndex, startY: 84f, stride: 42f);
                    if (_currentMap.CompletedStageIndex >= WorldGenPipeline.GetStageIndex("hydrology"))
                    {
                        BuildWatershedSummary(_currentMap, hydroFont);
                    }
                    break;
                case "climate":
                    AddStageSlider("Moisture Bias", "Global wet/dry moisture offset", cfg.MoistureBias, -0.30f, 0.30f, v => cfg.MoistureBias = v, ref slotIndex);
                    AddStageSlider("Temp Bias", "Global warm/cold temp offset", cfg.TemperatureBias, -0.30f, 0.30f, v => cfg.TemperatureBias = v, ref slotIndex);
                    AddStageSlider("Orog. Rain", "Mountain windward rain strength", cfg.OrographicRainStrength, 0.0f, 0.60f, v => cfg.OrographicRainStrength = v, ref slotIndex);
                    break;
                case "biomes":
                    BuildBiomesControls(cfg, _currentMap, allComplete);
                    break;
                case "sculpt":
                    AddStageSlider("Swamp Depress", "How strongly Swamp interiors are sunk to marshland", cfg.SwampDepressStrength, 0.0f, 1.0f, v => cfg.SwampDepressStrength = v, ref slotIndex);
                    break;
            }
        }

        private static string GetStageBrief(string stageId, bool allComplete)
        {
            if (allComplete)
            {
                return $"All {WorldGenPipeline.Stages.Count} worldgen stages are complete. Roll back a stage to re-tune parameters, or enter the world to inspect it in 3D.";
            }

            return stageId switch
            {
                "regions" => "Partitions the world disc into warped Voronoi sectors with deterministic cardinal edges (N/S/E/W), ocean channels, and terrain presets.",
                "landmass" => "Generates per-region warped fBm terrain calibrated to each preset's target land fraction, separated by warped ocean channels.",
                "relief" => "Pre-smooths land, then remaps land percentiles to your Target CDF curve (Area % -> Height). Blue = Stage 1 CDF; right panel = output distribution.",
                "fixups" => "Topology fixups: safe spawn, warped polar moats, tiny-island removal (preserves coastlines), and sea connectivity.",
                "erosion" => "Simulates hydraulic droplet erosion to carve natural valleys, foothills, and alluvial fans.",
                "hydrology" => "Partitions land into watersheds, computes exact upstream drainage area, and maps river networks.",
                "climate" => "Models prevailing-wind moisture transport, orographic rain shadows, and latitude/altitude temperature fields.",
                "biomes" => "Clusters physical terrain and climate fields into coherent SLIC superpixel biome regions.",
                "sculpt" => "Post-biome terrain sculpting: depresses Swamp interiors into flooded marshland with organic hummocks.",
                _ => string.Empty
            };
        }

        private void BuildWatershedSummary(WorldMapData map, Font font)
        {
            WorldWatershed[] watersheds = map.Watersheds ?? Array.Empty<WorldWatershed>();

            int totalLand = 0;
            int keptCells = 0;
            int[] wsIds = map.WatershedId;
            for (int i = 0; i < wsIds.Length; i++)
            {
                if (wsIds[i] != 0)
                {
                    totalLand++;
                    if (wsIds[i] > 0) keptCells++;
                }
            }

            float keptPct = totalLand > 0 ? (keptCells * 100f) / totalLand : 0f;
            double totalBasinArea = 0d;
            float maxKm2 = 0f;
            for (int i = 0; i < watersheds.Length; i++)
            {
                totalBasinArea += watersheds[i].AreaSqM;
                float km2 = watersheds[i].AreaSqM / 1_000_000f;
                if (km2 > maxKm2) maxKm2 = km2;
            }
            float avgKm2 = watersheds.Length > 0 ? (float)(totalBasinArea / watersheds.Length) / 1_000_000f : 0f;

            var boxGo = new GameObject("WatershedSummaryBox", typeof(RectTransform), typeof(Image));
            boxGo.transform.SetParent(_slidersContainer, false);
            var boxRt = boxGo.GetComponent<RectTransform>();
            boxRt.sizeDelta = new Vector2(446f, 84f);
            boxRt.anchoredPosition = new Vector2(0f, -62f);
            boxGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);
            _dynamicControls.Add(boxGo);

            Color orange = GUIManager.Instance.ValheimOrange;
            CreateLabel(
                boxGo.transform,
                string.Format(CultureInfo.InvariantCulture, "Watershed Summary (Min {0:0.00} km², <= {1}/cont.)", map.Config.MinWatershedAreaKm2, map.Config.MaxWatershedsPerContinent),
                new Vector2(0f, 26f),
                430f,
                20f,
                font,
                12,
                orange,
                TextAnchor.MiddleCenter);
            CreateLabel(
                boxGo.transform,
                string.Format(CultureInfo.InvariantCulture, "Kept Basins: {0}  |  Coverage: {1:0.0}% of land", watersheds.Length, keptPct),
                new Vector2(0f, 4f),
                430f,
                18f,
                font,
                11,
                Color.white,
                TextAnchor.MiddleCenter);
            CreateLabel(
                boxGo.transform,
                string.Format(CultureInfo.InvariantCulture, "Largest: {0:0.00} km²  |  Avg: {1:0.00} km²", maxKm2, avgKm2),
                new Vector2(0f, -18f),
                430f,
                18f,
                font,
                11,
                new Color(0.84f, 0.90f, 0.95f),
                TextAnchor.MiddleCenter);
        }

        private void BuildBiomesControls(WorldMapConfig cfg, WorldMapData map, bool allComplete)
        {
            Font font = GUIManager.Instance.AveriaSerifBold ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            Color orange = GUIManager.Instance.ValheimOrange;

            string[] tabLabels = { "Rings", "Weights", "Summary" };
            if (_stage6TabIndex < 0 || _stage6TabIndex >= tabLabels.Length) _stage6TabIndex = 0;
            for (int t = 0; t < tabLabels.Length; t++)
            {
                int tabIdx = t;
                float tx = -148f + t * 148f;
                GameObject btnGo = GUIManager.Instance.CreateButton(
                    tabLabels[t],
                    _slidersContainer,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(tx, 124f),
                    138f,
                    24f);
                _dynamicControls.Add(btnGo);

                Text txt = btnGo.GetComponentInChildren<Text>();
                if (txt != null)
                {
                    txt.font = font;
                    txt.fontSize = 11;
                    txt.color = _stage6TabIndex == tabIdx ? orange : Color.white;
                }

                btnGo.GetComponent<Button>().onClick.AddListener(() =>
                {
                    _stage6TabIndex = tabIdx;
                    RebuildStageSliders(_displayedStageIndex, allComplete);
                });
            }

            if (_stage6TabIndex == 0)
            {
                AddCompactStageToggle("Quota Control", cfg.EnableQuotaControl, new Vector2(-115f, 92f), font, v => cfg.EnableQuotaControl = v);
                int slot = 0;
                AddStageSliderAt("Superpixel", "Biome cluster cell spacing", cfg.SuperpixelSpacing, 10f, 34f, v => cfg.SuperpixelSpacing = (int)Math.Round(v), ref slot, startY: 54f, stride: 42f);
                AddStageSliderAt("Polar Start", "Latitude where Ashlands/DeepNorth begin (m)", cfg.PolarStartDist, 5200f, 8800f, v => cfg.PolarStartDist = v, ref slot, startY: 54f, stride: 42f);
                AddStageSliderAt("Mistlands Dist", "Min radius from spawn for Mistlands (m)", cfg.MistlandsMinDist, 3800f, 8200f, v => cfg.MistlandsMinDist = v, ref slot, startY: 54f, stride: 42f);
                AddStageSliderAt("Plains Dist", "Min radius from spawn for Plains (m)", cfg.PlainsMinDist, 1600f, 5000f, v => cfg.PlainsMinDist = v, ref slot, startY: 54f, stride: 42f);
                AddStageSliderAt("Swamp Dist", "Min radius from spawn for Swamp (m)", cfg.SwampMinDist, 1000f, 4000f, v => cfg.SwampMinDist = v, ref slot, startY: 54f, stride: 42f);
            }
            else if (_stage6TabIndex == 1)
            {
                int slot = 0;
                AddStageSliderAt("Meadows", "Relative share weight for Meadows", cfg.BiomeWeights[0], 0.15f, 2.5f, v => cfg.BiomeWeights[0] = v, ref slot, startY: 82f, stride: 44f);
                AddStageSliderAt("Black Forest", "Relative share weight for Black Forest", cfg.BiomeWeights[1], 0.15f, 2.5f, v => cfg.BiomeWeights[1] = v, ref slot, startY: 82f, stride: 44f);
                AddStageSliderAt("Swamp", "Relative share weight for Swamp", cfg.BiomeWeights[2], 0.15f, 2.5f, v => cfg.BiomeWeights[2] = v, ref slot, startY: 82f, stride: 44f);
                AddStageSliderAt("Mountain", "Relative share weight for Mountain", cfg.BiomeWeights[3], 0.15f, 2.5f, v => cfg.BiomeWeights[3] = v, ref slot, startY: 82f, stride: 44f);
                AddStageSliderAt("Plains", "Relative share weight for Plains", cfg.BiomeWeights[4], 0.15f, 2.5f, v => cfg.BiomeWeights[4] = v, ref slot, startY: 82f, stride: 44f);
                AddStageSliderAt("Mistlands", "Relative share weight for Mistlands", cfg.BiomeWeights[5], 0.15f, 2.5f, v => cfg.BiomeWeights[5] = v, ref slot, startY: 82f, stride: 44f);
            }
            else
            {
                if (map.CompletedStageIndex >= WorldGenPipeline.GetStageIndex("biomes"))
                {
                    BuildBiomeDistributionSummary(map);
                }
                else
                {
                    GameObject lbl = CreateLabel(_slidersContainer, "Run Stage 6 (Biomes) to view distribution.", new Vector2(0f, 0f), 430f, 30f, font, 12, Color.white, TextAnchor.MiddleCenter).gameObject;
                    _dynamicControls.Add(lbl);
                }
            }
        }

        private void BuildBiomeDistributionSummary(WorldMapData map)
        {
            int res = map.Resolution;
            float radius = map.WorldRadius;
            float radiusSq = radius * radius;
            float cellSize = map.CellSize;
            byte[] biomeIds = map.BiomeId;

            int[] counts = new int[9];
            int totalDisc = 0;
            int totalLand = 0;

            for (int gz = 0; gz < res; gz++)
            {
                float wz = -radius + gz * cellSize;
                float wz2 = wz * wz;
                int row = gz * res;
                for (int gx = 0; gx < res; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    if (wx * wx + wz2 > radiusSq) continue;

                    totalDisc++;
                    byte b = biomeIds[row + gx];
                    if (b < counts.Length)
                    {
                        counts[b]++;
                        if (b != (byte)WorldBiome.Ocean)
                        {
                            totalLand++;
                        }
                    }
                }
            }

            if (totalDisc == 0) return;

            Font font = GUIManager.Instance.AveriaSerifBold ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            Color orange = GUIManager.Instance.ValheimOrange;

            var boxGo = new GameObject("BiomeSummaryBox", typeof(RectTransform), typeof(Image));
            boxGo.transform.SetParent(_slidersContainer, false);
            var boxRt = boxGo.GetComponent<RectTransform>();
            boxRt.sizeDelta = new Vector2(446f, 192f);
            boxRt.anchoredPosition = new Vector2(0f, -32f);
            boxGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);
            _dynamicControls.Add(boxGo);

            float landPct = (totalLand * 100f) / totalDisc;
            float oceanPct = 100f - landPct;
            CreateLabel(
                boxGo.transform,
                string.Format(CultureInfo.InvariantCulture, "Biome Distribution   (Land: {0:0}%  |  Ocean: {1:0}%)", landPct, oceanPct),
                new Vector2(0f, 76f),
                430f,
                20f,
                font,
                12,
                orange,
                TextAnchor.MiddleCenter);

            var entries = new (WorldBiome biome, string name, Color32 color)[]
            {
                (WorldBiome.Meadows,     "Meadows",      new Color32(112, 166, 68,  255)),
                (WorldBiome.BlackForest, "Black Forest", new Color32(56,  104, 52,  255)),
                (WorldBiome.Swamp,       "Swamp",        new Color32(96,  94,  64,  255)),
                (WorldBiome.Mountain,    "Mountain",     new Color32(224, 230, 238, 255)),
                (WorldBiome.Plains,      "Plains",       new Color32(188, 164, 82,  255)),
                (WorldBiome.Mistlands,   "Mistlands",    new Color32(98,  86,  118, 255)),
                (WorldBiome.AshLands,    "Ashlands",     new Color32(146, 52,  42,  255)),
                (WorldBiome.DeepNorth,   "Deep North",   new Color32(208, 226, 240, 255))
            };

            float denomLand = Math.Max(1, totalLand);
            for (int i = 0; i < entries.Length; i++)
            {
                int col = i / 4;
                int rowIdx = i % 4;
                float x = col == 0 ? -108f : 108f;
                float y = 44f - rowIdx * 30f;

                var swatchGo = new GameObject($"Swatch_{entries[i].biome}", typeof(RectTransform), typeof(Image));
                swatchGo.transform.SetParent(boxGo.transform, false);
                var sRt = swatchGo.GetComponent<RectTransform>();
                sRt.sizeDelta = new Vector2(10f, 10f);
                sRt.anchoredPosition = new Vector2(x - 92f, y);
                Image swImg = swatchGo.GetComponent<Image>();
                swImg.color = entries[i].color;
                swImg.raycastTarget = false;

                float share = (counts[(int)entries[i].biome] * 100f) / denomLand;
                CreateLabel(
                    boxGo.transform,
                    string.Format(CultureInfo.InvariantCulture, "{0}: {1:0}% land", entries[i].name, share),
                    new Vector2(x + 8f, y),
                    188f,
                    20f,
                    font,
                    11,
                    Color.white,
                    TextAnchor.MiddleLeft);
            }

            CreateLabel(
                boxGo.transform,
                "Percentages show share of total land area inside world radius.",
                new Vector2(0f, -78f),
                430f,
                16f,
                font,
                10,
                new Color(0.76f, 0.76f, 0.76f),
                TextAnchor.MiddleCenter);
        }

        private void BuildRegionsControls(WorldMapConfig cfg)
        {
            int slot = 0;
            AddStageSliderAt("Mid Regions", "Mid-ring sectors around spawn", cfg.MidRegionCount, 4f, 24f, v => cfg.MidRegionCount = (int)Math.Round(v), ref slot, startY: 118f, stride: 42f);
            AddStageSliderAt("Cardinal Cnt", "Regions per cardinal edge (N/S/E/W)", cfg.CardinalRegionCount, 2f, 4f, v => cfg.CardinalRegionCount = (int)Math.Round(v), ref slot, startY: 118f, stride: 42f);
            AddStageSliderAt("Sub-Cells", "Sub-cells merged per region (shape)", cfg.RegionSubCells, 2f, 40f, v => cfg.RegionSubCells = (int)Math.Round(v), ref slot, startY: 118f, stride: 42f);
            AddStageSliderAt("Region Warp", "Gentle border wiggle (0=polygonal, m)", cfg.RegionWarpStrength, 0f, 700f, v => cfg.RegionWarpStrength = v, ref slot, startY: 118f, stride: 42f);
            AddStageSliderAt("Channel Width", "Navigable open-water channel width (m)", cfg.RegionChannelWidth, 0f, 1000f, v => cfg.RegionChannelWidth = v, ref slot, startY: 118f, stride: 42f);
            AddStageSliderAt("Size Var.", "Organic size variation between regions", cfg.RegionSizeVariation, 0f, 1f, v => cfg.RegionSizeVariation = v, ref slot, startY: 118f, stride: 42f);
            AddStageSliderAt("Archip. Share", "Mid-ring share assigned Archipelago", cfg.RegionArchipelagoShare, 0f, 1.0f, v => cfg.RegionArchipelagoShare = v, ref slot, startY: 118f, stride: 42f);

            Font font = GUIManager.Instance.AveriaSerifBold ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            var legendGo = new GameObject("RegionPresetLegend", typeof(RectTransform), typeof(Image));
            legendGo.transform.SetParent(_slidersContainer, false);
            var lRt = legendGo.GetComponent<RectTransform>();
            lRt.sizeDelta = new Vector2(446f, 46f);
            lRt.anchoredPosition = new Vector2(0f, -88f);
            legendGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);
            _dynamicControls.Add(legendGo);

            var items = new (string label, Color32 color)[]
            {
                ("Starter",     new Color32(156, 182, 74,  255)),
                ("Continental", new Color32(192, 134, 72,  255)),
                ("Archipelago", new Color32(66,  162, 130, 255)),
                ("Channel",     new Color32(16,  48,  88,  255))
            };

            for (int i = 0; i < items.Length; i++)
            {
                float x = -156f + i * 104f;
                var swGo = new GameObject($"LegendSwatch_{items[i].label}", typeof(RectTransform), typeof(Image));
                swGo.transform.SetParent(legendGo.transform, false);
                var swRt = swGo.GetComponent<RectTransform>();
                swRt.sizeDelta = new Vector2(10f, 10f);
                swRt.anchoredPosition = new Vector2(x - 32f, 8f);
                Image swImg = swGo.GetComponent<Image>();
                swImg.color = items[i].color;
                swImg.raycastTarget = false;

                CreateLabel(legendGo.transform, items[i].label, new Vector2(x + 8f, 8f), 70f, 16f, font, 10, Color.white, TextAnchor.MiddleLeft);
            }

            int total = 1 + cfg.MidRegionCount + 4 * cfg.CardinalRegionCount;
            CreateLabel(
                legendGo.transform,
                $"Total Regions: {total} (1 Core + {cfg.MidRegionCount} Mid + {4 * cfg.CardinalRegionCount} Cardinal)",
                new Vector2(0f, -11f),
                430f,
                16f,
                font,
                10,
                new Color(0.76f, 0.76f, 0.76f),
                TextAnchor.MiddleCenter);
        }

        private void BuildFixupsControls(WorldMapConfig cfg)
        {
            Font font = GUIManager.Instance.AveriaSerifBold ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            AddCompactStageToggle("Safe Spawn", cfg.EnforceSafeSpawn, new Vector2(-168f, 122f), font, v => cfg.EnforceSafeSpawn = v);
            AddCompactStageToggle("Polar Moats", cfg.EnforcePolarMoats, new Vector2(-56f, 122f), font, v => cfg.EnforcePolarMoats = v);
            AddCompactStageToggle("Drop Islets", cfg.SplitLargeContinents, new Vector2(56f, 122f), font, v => cfg.SplitLargeContinents = v);
            AddCompactStageToggle("Connect Seas", cfg.EnforceOceanConnectivity, new Vector2(168f, 122f), font, v => cfg.EnforceOceanConnectivity = v);

            int slot = 0;
            AddStageSliderAt("Strait Width", "Half-width of carved channels (m)", cfg.StraitHalfWidth, 40f, 160f, v => cfg.StraitHalfWidth = v, ref slot, startY: 82f, stride: 44f);
            AddStageSliderAt("Strait Depth", "Centerline depth of carved channels (m)", cfg.StraitDepth, 4f, 20f, v => cfg.StraitDepth = v, ref slot, startY: 82f, stride: 44f);
            AddStageSliderAt("Min Island", "Remove islands smaller than N cells", cfg.MinIslandCells, 0f, 600f, v => cfg.MinIslandCells = (int)Math.Round(v), ref slot, startY: 82f, stride: 44f);
            AddStageSliderAt("Spawn Radius", "Dry land radius around (0, 0) (m)", cfg.SpawnSafeRadius, 120f, 600f, v => cfg.SpawnSafeRadius = v, ref slot, startY: 82f, stride: 44f);
            AddStageSliderAt("Polar Dist", "Center distance of N/S polar seas (m)", cfg.PolarMoatDistance, 4500f, 8500f, v => cfg.PolarMoatDistance = v, ref slot, startY: 82f, stride: 44f);
            AddStageSliderAt("Polar Width", "Width of warped polar sea arc (m)", cfg.PolarMoatWidth, 300f, 1400f, v => cfg.PolarMoatWidth = v, ref slot, startY: 82f, stride: 44f);
            AddStageSliderAt("Polar Warp", "Organic meander of polar sea arcs (m)", cfg.PolarMoatWarp, 0f, 1500f, v => cfg.PolarMoatWarp = v, ref slot, startY: 82f, stride: 44f);
        }

        private void AddCompactStageToggle(string label, bool initial, Vector2 pos, Font font, Action<bool> onChanged)
        {
            var holder = new GameObject($"StageToggle_{label}", typeof(RectTransform));
            holder.transform.SetParent(_slidersContainer, false);
            var rt = holder.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(140f, 22f);
            rt.anchoredPosition = pos;
            _dynamicControls.Add(holder);

            GameObject toggleGo = GUIManager.Instance.CreateToggle(holder.transform, 18f, 18f);
            var tRt = toggleGo.GetComponent<RectTransform>();
            tRt.anchoredPosition = new Vector2(-56f, 0f);
            Toggle toggle = toggleGo.GetComponent<Toggle>();
            toggle.isOn = initial;
            toggle.onValueChanged.AddListener(v => onChanged(v));

            CreateLabel(holder.transform, label, new Vector2(14f, 0f), 110f, 20f, font, 12, Color.white, TextAnchor.MiddleLeft);
        }

        private void BuildLandmassTabControls(WorldMapConfig cfg)
        {
            Font font = GUIManager.Instance.AveriaSerifBold ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            Color orange = GUIManager.Instance.ValheimOrange;

            string[] tabLabels = { "Global", "Starter", "Cont.", "Archip." };
            if (_stage1TabIndex < 0 || _stage1TabIndex >= tabLabels.Length) _stage1TabIndex = 0;
            for (int t = 0; t < tabLabels.Length; t++)
            {
                int tabIdx = t;
                float tx = -168f + t * 112f;
                GameObject btnGo = GUIManager.Instance.CreateButton(
                    tabLabels[t],
                    _slidersContainer,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(tx, 124f),
                    108f,
                    24f);
                _dynamicControls.Add(btnGo);

                Text txt = btnGo.GetComponentInChildren<Text>();
                if (txt != null)
                {
                    txt.font = font;
                    txt.fontSize = 11;
                    txt.color = _stage1TabIndex == tabIdx ? orange : Color.white;
                }

                btnGo.GetComponent<Button>().onClick.AddListener(() =>
                {
                    _stage1TabIndex = tabIdx;
                    RebuildStageSliders(_displayedStageIndex, _currentMap != null && _currentMap.CompletedStageIndex >= WorldGenPipeline.Stages.Count);
                });
            }

            if (_stage1TabIndex == 0)
            {
                int slot = 0;
                AddStageSliderAt("Height Scale", "Base elevation amplitude before Relief (m)", cfg.BaseElevationScale, 20f, 140f, v => cfg.BaseElevationScale = v, ref slot, startY: 82f, stride: 44f);
                AddStageSliderAt("Shore Shelf", "Shoreline rise band outside channel (m)", cfg.RegionCoastFeather, 40f, 600f, v => cfg.RegionCoastFeather = v, ref slot, startY: 82f, stride: 44f);
                AddStageSliderAt("Channel Depth", "Seabed depth inside ocean channels (m)", cfg.RegionChannelDepth, 4f, 60f, v => cfg.RegionChannelDepth = v, ref slot, startY: 82f, stride: 44f);
            }
            else
            {
                int p = _stage1TabIndex - 1;
                if (p < 0 || p > 3) p = 0;
                int slot = 0;
                AddStageSliderAt("Land Fraction", "Target land share inside this preset", cfg.PresetLandFraction[p], 0.02f, 0.90f, v => cfg.PresetLandFraction[p] = v, ref slot, startY: 82f, stride: 44f);
                AddStageSliderAt("Feature Scale", "Base noise wavelength (m)", cfg.PresetFeatureScale[p], 200f, 4000f, v => cfg.PresetFeatureScale[p] = v, ref slot, startY: 82f, stride: 44f);
                AddStageSliderAt("Warp Strength", "Domain warp coastline curvature (m)", cfg.PresetWarpStrength[p], 0f, 1500f, v => cfg.PresetWarpStrength[p] = v, ref slot, startY: 82f, stride: 44f);
                AddStageSliderAt("Roughness", "fBm octave persistence (coast detail)", cfg.PresetRoughness[p], 0.25f, 0.80f, v => cfg.PresetRoughness[p] = v, ref slot, startY: 82f, stride: 44f);
            }
        }

        private void AddStageSlider(string label, string description, float initial, float min, float max, Action<float> onChanged, ref int slotIndex)
        {
            AddStageSliderAt(label, description, initial, min, max, onChanged, ref slotIndex, startY: 114f, stride: 44f);
        }

        private void AddStageSliderAt(string label, string description, float initial, float min, float max, Action<float> onChanged, ref int slotIndex, float startY, float stride)
        {
            Font font = GUIManager.Instance.AveriaSerifBold ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            int col = slotIndex % 2;
            int row = slotIndex / 2;
            float x = col == 0 ? -115f : 115f;
            float y = startY - row * stride;
            slotIndex++;

            var (slider, _) = CreateInlineSliderControl(
                _slidersContainer,
                label,
                description,
                initial,
                min,
                max,
                new Vector2(x, y),
                220f,
                font,
                onChanged);
            _dynamicControls.Add(slider.transform.parent.gameObject);
        }

        private static void CreateCompactControl(Transform parent, float initial, float min, float max, Vector2 pos, float width, Font font, Action<float> onChanged)
        {
            var holder = new GameObject("CompactCtrl", typeof(RectTransform));
            holder.transform.SetParent(parent, false);
            var hRt = holder.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(width, 22f);
            hRt.anchoredPosition = pos;

            float inputW = 46f;
            float sliderW = width - inputW - 6f;
            float sliderX = -width * 0.5f + sliderW * 0.5f;
            float inputX = width * 0.5f - inputW * 0.5f;

            var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Image), typeof(Slider));
            sliderGo.transform.SetParent(holder.transform, false);
            var sRt = sliderGo.GetComponent<RectTransform>();
            sRt.sizeDelta = new Vector2(sliderW, 14f);
            sRt.anchoredPosition = new Vector2(sliderX, 0f);
            sliderGo.GetComponent<Image>().color = new Color(0.12f, 0.10f, 0.08f, 0.92f);

            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(sliderGo.transform, false);
            var hHandleRt = handle.GetComponent<RectTransform>();
            hHandleRt.sizeDelta = new Vector2(10f, 0f);
            Image handleImg = handle.GetComponent<Image>();
            handleImg.color = GUIManager.Instance.ValheimOrange;
            handleImg.raycastTarget = false;

            Slider slider = sliderGo.GetComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = initial;
            slider.targetGraphic = handleImg;
            slider.handleRect = hHandleRt;

            var inputGo = new GameObject("ValueInput", typeof(RectTransform), typeof(Image), typeof(InputField));
            inputGo.transform.SetParent(holder.transform, false);
            var iRt = inputGo.GetComponent<RectTransform>();
            iRt.sizeDelta = new Vector2(inputW, 20f);
            iRt.anchoredPosition = new Vector2(inputX, 0f);
            inputGo.GetComponent<Image>().color = new Color(0.10f, 0.08f, 0.06f, 0.95f);

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(inputGo.transform, false);
            var tRt = textGo.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(2f, 1f);
            tRt.offsetMax = new Vector2(-2f, -1f);
            Text inputText = textGo.GetComponent<Text>();
            inputText.font = font;
            inputText.fontSize = 11;
            inputText.color = Color.white;
            inputText.alignment = TextAnchor.MiddleCenter;
            inputText.supportRichText = false;

            InputField input = inputGo.GetComponent<InputField>();
            input.textComponent = inputText;
            input.contentType = InputField.ContentType.Standard;
            input.characterLimit = 8;
            input.text = initial.ToString("0.##", CultureInfo.InvariantCulture);

            bool updating = false;
            slider.onValueChanged.AddListener(v =>
            {
                if (updating) return;
                updating = true;
                input.text = v.ToString("0.##", CultureInfo.InvariantCulture);
                onChanged(v);
                updating = false;
            });

            input.onEndEdit.AddListener(raw =>
            {
                if (updating) return;
                updating = true;
                if (float.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
                {
                    float clamped = Mathf.Clamp(parsed, min, max);
                    slider.value = clamped;
                    input.text = clamped.ToString("0.##", CultureInfo.InvariantCulture);
                    onChanged(clamped);
                }
                else
                {
                    input.text = slider.value.ToString("0.##", CultureInfo.InvariantCulture);
                }
                updating = false;
            });
        }

        private void ResetDisplayedStageDefaults()
        {
            if (_isBusy || _currentMap == null || _currentWorld == null) return;
            if (_displayedStageIndex < 1 || _displayedStageIndex > WorldGenPipeline.Stages.Count) return;

            string stageId = WorldGenPipeline.Stages[_displayedStageIndex - 1].Id;
            WorldMapConfig def = WorldMapConfig.CreateDefault();
            WorldMapConfig cfg = _currentMap.Config;

            switch (stageId)
            {
                case "regions":
                    cfg.MidRegionCount = def.MidRegionCount;
                    cfg.CardinalRegionCount = def.CardinalRegionCount;
                    cfg.RegionSubCells = def.RegionSubCells;
                    cfg.RegionWarpStrength = def.RegionWarpStrength;
                    cfg.RegionChannelWidth = def.RegionChannelWidth;
                    cfg.RegionSizeVariation = def.RegionSizeVariation;
                    cfg.RegionSeaShare = def.RegionSeaShare;
                    cfg.RegionArchipelagoShare = def.RegionArchipelagoShare;
                    break;
                case "landmass":
                    cfg.BaseElevationScale = def.BaseElevationScale;
                    cfg.RegionCoastFeather = def.RegionCoastFeather;
                    cfg.RegionChannelDepth = def.RegionChannelDepth;
                    Array.Copy(def.PresetLandFraction, cfg.PresetLandFraction, 4);
                    Array.Copy(def.PresetFeatureScale, cfg.PresetFeatureScale, 4);
                    Array.Copy(def.PresetWarpStrength, cfg.PresetWarpStrength, 4);
                    Array.Copy(def.PresetRoughness, cfg.PresetRoughness, 4);
                    break;
                case "relief":
                    cfg.ReliefSmoothPasses = def.ReliefSmoothPasses;
                    cfg.ReliefSmoothRadius = def.ReliefSmoothRadius;
                    Array.Copy(def.ReliefCurveX, cfg.ReliefCurveX, 4);
                    Array.Copy(def.ReliefCurveY, cfg.ReliefCurveY, 4);
                    cfg.MountainMaxHeight = def.MountainMaxHeight;
                    break;
                case "fixups":
                    cfg.EnforceSafeSpawn = def.EnforceSafeSpawn;
                    cfg.EnforceOceanConnectivity = def.EnforceOceanConnectivity;
                    cfg.EnforcePolarMoats = def.EnforcePolarMoats;
                    cfg.SplitLargeContinents = def.SplitLargeContinents;
                    cfg.MaxContinentLandShare = def.MaxContinentLandShare;
                    cfg.OpeningRadius = def.OpeningRadius;
                    cfg.MinIslandCells = def.MinIslandCells;
                    cfg.SpawnSafeRadius = def.SpawnSafeRadius;
                    cfg.StraitHalfWidth = def.StraitHalfWidth;
                    cfg.StraitDepth = def.StraitDepth;
                    cfg.PolarMoatDistance = def.PolarMoatDistance;
                    cfg.PolarMoatWidth = def.PolarMoatWidth;
                    cfg.PolarMoatWarp = def.PolarMoatWarp;
                    break;
                case "erosion":
                    cfg.ErosionDroplets = def.ErosionDroplets;
                    cfg.ErodeSpeed = def.ErodeSpeed;
                    cfg.DepositSpeed = def.DepositSpeed;
                    break;
                case "hydrology":
                    cfg.MinRiverFlow = def.MinRiverFlow;
                    cfg.RiverCarveDepth = def.RiverCarveDepth;
                    cfg.EnableLakes = def.EnableLakes;
                    cfg.EnableEstuaries = def.EnableEstuaries;
                    cfg.MinWatershedAreaKm2 = def.MinWatershedAreaKm2;
                    cfg.MaxWatershedsPerContinent = def.MaxWatershedsPerContinent;
                    cfg.ContinentalWatershedsOnly = def.ContinentalWatershedsOnly;
                    break;
                case "climate":
                    cfg.MoistureBias = def.MoistureBias;
                    cfg.TemperatureBias = def.TemperatureBias;
                    cfg.OrographicRainStrength = def.OrographicRainStrength;
                    break;
                case "biomes":
                    cfg.SuperpixelSpacing = def.SuperpixelSpacing;
                    cfg.EnableQuotaControl = def.EnableQuotaControl;
                    cfg.PolarStartDist = def.PolarStartDist;
                    cfg.MistlandsMinDist = def.MistlandsMinDist;
                    cfg.PlainsMinDist = def.PlainsMinDist;
                    cfg.SwampMinDist = def.SwampMinDist;
                    Array.Copy(def.BiomeWeights, cfg.BiomeWeights, 6);
                    break;
                case "sculpt":
                    cfg.SwampDepressStrength = def.SwampDepressStrength;
                    break;
            }

            WorldProjectStorage.SaveProjectMetadata(_currentWorld.m_name, _currentMap.Seed, _currentMap.CompletedStageIndex, cfg);
            RebuildStageSliders(_displayedStageIndex, _currentMap.CompletedStageIndex >= WorldGenPipeline.Stages.Count);
            _statusText.text = $"Reset Stage {_displayedStageIndex} parameters to defaults.";
        }

        private void SelectView(MapPreviewView view)
        {
            if (_currentMap == null) return;
            if (!WorldGenPipeline.IsViewUnlocked(_currentMap.CompletedStageIndex, view)) return;

            _activeView = view;
            MapPreviewRenderer.RenderToTexture(_currentMap, _activeView, _previewTexture, _previewBuffer);
        }

        private void OnLayerToggleChanged(Action<WorldMapConfig> apply)
        {
            if (_suppressToggleEvents || _currentMap == null || _currentWorld == null) return;
            apply(_currentMap.Config);
            WorldProjectStorage.SaveProjectMetadata(_currentWorld.m_name, _currentMap.Seed, _currentMap.CompletedStageIndex, _currentMap.Config);
            _statusText.text = "Saved runtime layer toggles to project.yaml.";
        }

        private async void RunNextStageAsync()
        {
            if (_isBusy || _currentMap == null || _currentWorld == null) return;
            int nextIdx = _currentMap.CompletedStageIndex + 1;
            if (nextIdx > WorldGenPipeline.Stages.Count) return;

            await ExecuteStagesAsync(_currentWorld.m_name, _currentMap, nextIdx);
        }

        private async void RunAllRemainingAsync()
        {
            if (_isBusy || _currentMap == null || _currentWorld == null) return;
            await ExecuteStagesAsync(_currentWorld.m_name, _currentMap, WorldGenPipeline.Stages.Count);
        }

        private async Task ExecuteStagesAsync(string worldName, WorldMapData map, int targetStageIndex)
        {
            _isBusy = true;
            _runNextBtn.interactable = false;
            _runAllBtn.interactable = false;
            _rollbackBtn.interactable = false;
            _statusText.text = $"Running up to Stage {targetStageIndex}...";

            var timings = new WorldGenTimings();
            try
            {
                await Task.Run(() =>
                {
                    for (int s = map.CompletedStageIndex + 1; s <= targetStageIndex; s++)
                    {
                        WorldMapGenerator.RunStage(map, s, timings);
                        WorldProjectStorage.SaveStageSnapshot(worldName, s, map);
                    }
                    WorldProjectStorage.SaveProjectMetadata(worldName, map.Seed, map.CompletedStageIndex, map.Config);
                });

                _statusText.text = $"Completed Stage {map.CompletedStageIndex}: {WorldGenPipeline.GetStageId(map.CompletedStageIndex)}.";
                if (map.CompletedStageId == "regions")
                {
                    _activeView = MapPreviewView.Regions;
                }
                else if (WorldGenPipeline.IsViewUnlocked(map.CompletedStageIndex, MapPreviewView.Biomes))
                {
                    _activeView = MapPreviewView.Biomes;
                }
                else if (WorldGenPipeline.IsViewUnlocked(map.CompletedStageIndex, MapPreviewView.Hydrology))
                {
                    _activeView = MapPreviewView.Hydrology;
                }
                else
                {
                    _activeView = MapPreviewView.Elevation;
                }
            }
            catch (Exception ex)
            {
                _statusText.text = $"Stage failed: {ex.Message}";
                VikingWorldsPlugin.Log.LogError($"[WorldGenStudio] {ex}");
            }
            finally
            {
                _isBusy = false;
                SyncUiFromMap();
            }
        }

        private void RollbackOneStage()
        {
            if (_isBusy || _currentMap == null || _currentWorld == null || _currentMap.CompletedStageIndex <= 0) return;

            int target = _currentMap.CompletedStageIndex - 1;
            _currentMap = WorldProjectStorage.RollbackToStage(_currentWorld.m_name, target)
                ?? WorldMapData.CreateInitialized(_currentMap.Seed, _currentMap.Config);
            _statusText.text = $"Rolled back to Stage {target}: {WorldGenPipeline.GetStageId(target)}.";
            SyncUiFromMap();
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

        private static Toggle CreateLabeledToggle(Transform parent, string label, Vector2 pos, Font font, Action<bool> onChanged)
        {
            var row = new GameObject($"Toggle_{label}", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var rt = row.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(290f, 24f);
            rt.anchoredPosition = pos;

            GameObject toggleGo = GUIManager.Instance.CreateToggle(row.transform, 22f, 22f);
            var tRt = toggleGo.GetComponent<RectTransform>();
            tRt.anchoredPosition = new Vector2(-125f, 0f);
            Toggle toggle = toggleGo.GetComponent<Toggle>();
            toggle.onValueChanged.AddListener(v => onChanged(v));

            CreateLabel(row.transform, label, new Vector2(18f, 0f), 245f, 22f, font, 13, Color.white, TextAnchor.MiddleLeft);
            return toggle;
        }

        internal static (Slider, InputField) CreateInlineSliderControl(
            Transform parent,
            string label,
            string description,
            float initial,
            float min,
            float max,
            Vector2 pos,
            float totalWidth,
            Font font,
            Action<float> onChanged)
        {
            var row = new GameObject($"InlineSlider_{label}", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var rt = row.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(totalWidth, 38f);
            rt.anchoredPosition = pos;

            float labelWidth = totalWidth >= 260f ? 74f : 80f;
            float inputWidth = 46f;
            float sliderWidth = totalWidth - labelWidth - inputWidth - 10f;

            float leftEdge = -totalWidth * 0.5f;
            float labelX = leftEdge + labelWidth * 0.5f;
            float sliderX = leftEdge + labelWidth + 5f + sliderWidth * 0.5f;
            float inputX = totalWidth * 0.5f - inputWidth * 0.5f;

            CreateLabel(row.transform, label, new Vector2(labelX, 7f), labelWidth, 20f, font, 11, Color.white, TextAnchor.MiddleLeft);

            // Slider track IS the exact 14px clickable hitbox
            var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Image), typeof(Slider));
            sliderGo.transform.SetParent(row.transform, false);
            var sRt = sliderGo.GetComponent<RectTransform>();
            sRt.sizeDelta = new Vector2(sliderWidth, 14f);
            sRt.anchoredPosition = new Vector2(sliderX, 7f);
            sliderGo.GetComponent<Image>().color = new Color(0.12f, 0.10f, 0.08f, 0.92f);

            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(sliderGo.transform, false);
            var hRt = handle.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(10f, 0f);
            Image handleImg = handle.GetComponent<Image>();
            handleImg.color = GUIManager.Instance.ValheimOrange;
            handleImg.raycastTarget = false;

            Slider slider = sliderGo.GetComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = initial;
            slider.targetGraphic = handleImg;
            slider.handleRect = hRt;

            // Writable InputField
            var inputGo = new GameObject("ValueInput", typeof(RectTransform), typeof(Image), typeof(InputField));
            inputGo.transform.SetParent(row.transform, false);
            var iRt = inputGo.GetComponent<RectTransform>();
            iRt.sizeDelta = new Vector2(inputWidth, 20f);
            iRt.anchoredPosition = new Vector2(inputX, 7f);
            inputGo.GetComponent<Image>().color = new Color(0.10f, 0.08f, 0.06f, 0.95f);

            CreateLabel(row.transform, description, new Vector2(0f, -11f), totalWidth, 14f, font, 10, new Color(0.76f, 0.76f, 0.76f), TextAnchor.MiddleLeft);

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(inputGo.transform, false);
            var tRt = textGo.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(3f, 1f);
            tRt.offsetMax = new Vector2(-3f, -1f);
            Text inputText = textGo.GetComponent<Text>();
            inputText.font = font;
            inputText.fontSize = 11;
            inputText.color = Color.white;
            inputText.alignment = TextAnchor.MiddleCenter;
            inputText.supportRichText = false;

            InputField input = inputGo.GetComponent<InputField>();
            input.textComponent = inputText;
            input.contentType = InputField.ContentType.Standard;
            input.characterLimit = 8;
            input.text = initial.ToString("0.##", CultureInfo.InvariantCulture);

            bool updating = false;
            slider.onValueChanged.AddListener(v =>
            {
                if (updating) return;
                updating = true;
                input.text = v.ToString("0.##", CultureInfo.InvariantCulture);
                onChanged(v);
                updating = false;
            });

            input.onEndEdit.AddListener(raw =>
            {
                if (updating) return;
                updating = true;
                if (float.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
                {
                    float clamped = Mathf.Clamp(parsed, min, max);
                    slider.value = clamped;
                    input.text = clamped.ToString("0.##", CultureInfo.InvariantCulture);
                    onChanged(clamped);
                }
                else
                {
                    input.text = slider.value.ToString("0.##", CultureInfo.InvariantCulture);
                }
                updating = false;
            });

            return (slider, input);
        }
    }
}
