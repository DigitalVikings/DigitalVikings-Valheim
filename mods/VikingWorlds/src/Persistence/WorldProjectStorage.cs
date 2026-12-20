using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using VikingWorlds.WorldGen;

namespace VikingWorlds.Persistence
{
    /// <summary>
    /// Unified per-world project storage under <c>&lt;LocalSaveRoot&gt;/VikingWorldsMaps/&lt;WorldName&gt;/</c>
    /// with human-readable <c>project.yaml</c> and per-stage GZip <c>stages/*.bin</c> snapshots.
    /// </summary>
    public static class WorldProjectStorage
    {
        private const int ProjectFormatVersion = 2;
        private const uint StageMagic = 0x53544756u; // "VGTS"

        [Flags]
        private enum LayerMask : byte
        {
            None = 0,
            Elevation = 1 << 0,
            RiverFlow = 1 << 1,
            Moisture = 1 << 2,
            Temperature = 1 << 3,
            BiomeId = 1 << 4,
            Regions = 1 << 5,
            WaterDepth = 1 << 6,
            RiverSprings = 1 << 7
        }

        public sealed class ProjectMetadata
        {
            public int FormatVersion { get; set; } = ProjectFormatVersion;
            public int Seed { get; set; }
            public int CompletedStageIndex { get; set; }
            public string CompletedStageId { get; set; } = "init";
            public WorldMapConfig Config { get; set; } = WorldMapConfig.CreateDefault();
        }

        public static string GetMapsRootDirectory()
        {
            return Path.Combine(Utils.GetSaveDataPath(FileHelpers.FileSource.Local), "VikingWorldsMaps");
        }

        public static string GetProjectDirectory(string worldName)
        {
            return Path.Combine(GetMapsRootDirectory(), SanitizeName(worldName));
        }

        public static string GetProjectYamlPath(string worldName)
        {
            return Path.Combine(GetProjectDirectory(worldName), "project.yaml");
        }

        public static string GetStagesDirectory(string worldName)
        {
            return Path.Combine(GetProjectDirectory(worldName), "stages");
        }

        public static string GetStageSnapshotPath(string worldName, int stageIndex, string stageId)
        {
            return Path.Combine(GetStagesDirectory(worldName), $"{stageIndex}_{stageId}.bin");
        }

        public static bool ProjectExists(string worldName)
        {
            return !string.IsNullOrEmpty(worldName) && File.Exists(GetProjectYamlPath(worldName));
        }

        public static ProjectMetadata? LoadMetadata(string worldName)
        {
            if (string.IsNullOrEmpty(worldName)) return null;
            string yamlPath = GetProjectYamlPath(worldName);
            if (!File.Exists(yamlPath)) return null;

            try
            {
                string[] lines = File.ReadAllLines(yamlPath, Encoding.UTF8);
                var meta = new ProjectMetadata();
                bool inConfig = false;

                for (int i = 0; i < lines.Length; i++)
                {
                    string raw = lines[i];
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string trimmed = raw.TrimStart();
                    if (trimmed.StartsWith("#")) continue;

                    int colon = trimmed.IndexOf(':');
                    if (colon <= 0) continue;

                    string key = trimmed.Substring(0, colon).Trim();
                    string val = trimmed.Substring(colon + 1).Trim();
                    if (val.StartsWith("\"") && val.EndsWith("\"") && val.Length >= 2)
                    {
                        val = val.Substring(1, val.Length - 2);
                    }

                    if (!raw.StartsWith("  ") && key == "config")
                    {
                        inConfig = true;
                        continue;
                    }
                    if (!raw.StartsWith("  "))
                    {
                        inConfig = false;
                    }

                    if (!inConfig)
                    {
                        switch (key)
                        {
                            case "formatVersion":
                                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fv))
                                    meta.FormatVersion = fv;
                                break;
                            case "seed":
                                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed))
                                    meta.Seed = seed;
                                break;
                            case "completedStageIndex":
                                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int csi))
                                    meta.CompletedStageIndex = csi;
                                break;
                            case "completedStageId":
                                meta.CompletedStageId = val;
                                break;
                        }
                    }
                    else
                    {
                        ApplyConfigField(meta.Config, key, val);
                    }
                }

                if (!string.IsNullOrEmpty(meta.CompletedStageId))
                {
                    int byId = WorldGenPipeline.GetStageIndex(meta.CompletedStageId);
                    if (byId > 0 || meta.CompletedStageId == "init")
                    {
                        meta.CompletedStageIndex = byId;
                    }
                }
                else
                {
                    meta.CompletedStageId = WorldGenPipeline.GetStageId(meta.CompletedStageIndex);
                }

                return meta;
            }
            catch (Exception ex)
            {
                VikingWorldsPlugin.Log.LogWarning($"[WorldProjectStorage] Failed to parse '{yamlPath}': {ex.Message}");
                return null;
            }
        }

        public static void SaveProjectMetadata(string worldName, int seed, int completedStageIndex, WorldMapConfig config)
        {
            if (string.IsNullOrEmpty(worldName)) return;

            string dir = GetProjectDirectory(worldName);
            string yamlPath = GetProjectYamlPath(worldName);
            string tmpPath = yamlPath + ".tmp";
            string stageId = WorldGenPipeline.GetStageId(completedStageIndex);

            try
            {
                Directory.CreateDirectory(dir);
                var sb = new StringBuilder(1024);
                sb.AppendLine($"formatVersion: {ProjectFormatVersion}");
                sb.AppendLine($"seed: {seed.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"completedStageIndex: {completedStageIndex.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"completedStageId: \"{stageId}\"");
                sb.AppendLine("config:");
                sb.AppendLine($"  preset: \"{config.Preset}\"");
                sb.AppendLine($"  resolution: {config.Resolution.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"  worldRadius: {F(config.WorldRadius)}");
                sb.AppendLine($"  seaLevel: {F(config.SeaLevel)}");
                sb.AppendLine($"  midRegionCount: {config.MidRegionCount.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"  cardinalRegionCount: {config.CardinalRegionCount.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"  regionSubCells: {config.RegionSubCells.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"  regionWarpStrength: {F(config.RegionWarpStrength)}");
                sb.AppendLine($"  regionChannelWidth: {F(config.RegionChannelWidth)}");
                sb.AppendLine($"  regionSizeVariation: {F(config.RegionSizeVariation)}");
                sb.AppendLine($"  regionSeaShare: {F(config.RegionSeaShare)}");
                sb.AppendLine($"  regionArchipelagoShare: {F(config.RegionArchipelagoShare)}");
                sb.AppendLine($"  regionCoastFeather: {F(config.RegionCoastFeather)}");
                sb.AppendLine($"  regionChannelDepth: {F(config.RegionChannelDepth)}");
                for (int i = 0; i < 4; i++)
                {
                    sb.AppendLine($"  pLand{i}: {F(config.PresetLandFraction[i])}");
                    sb.AppendLine($"  pScale{i}: {F(config.PresetFeatureScale[i])}");
                    sb.AppendLine($"  pWarp{i}: {F(config.PresetWarpStrength[i])}");
                    sb.AppendLine($"  pRough{i}: {F(config.PresetRoughness[i])}");
                }
                sb.AppendLine($"  plateCount: {config.PlateCount.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"  macroScale: {F(config.MacroScale)}");
                sb.AppendLine($"  macroWeight: {F(config.MacroWeight)}");
                sb.AppendLine($"  targetLandFraction: {F(config.TargetLandFraction)}");
                sb.AppendLine($"  islandScale: {F(config.IslandScale)}");
                sb.AppendLine($"  landRoughness: {F(config.LandRoughness)}");
                sb.AppendLine($"  landWarpStrength: {F(config.LandWarpStrength)}");
                sb.AppendLine($"  coastDetailStrength: {F(config.CoastDetailStrength)}");
                sb.AppendLine($"  baseElevationScale: {F(config.BaseElevationScale)}");
                sb.AppendLine($"  seaLaneScale: {F(config.SeaLaneScale)}");
                sb.AppendLine($"  seaLaneWidth: {F(config.SeaLaneWidth)}");
                sb.AppendLine($"  seaLaneStrength: {F(config.SeaLaneStrength)}");
                sb.AppendLine($"  seaLaneMergeChance: {F(config.SeaLaneMergeChance)}");
                sb.AppendLine($"  lowlandShare: {F(config.LowlandShare)}");
                sb.AppendLine($"  lowlandMaxHeight: {F(config.LowlandMaxHeight)}");
                sb.AppendLine($"  highlandShare: {F(config.HighlandShare)}");
                sb.AppendLine($"  highlandMaxHeight: {F(config.HighlandMaxHeight)}");
                sb.AppendLine($"  mountainMaxHeight: {F(config.MountainMaxHeight)}");
                sb.AppendLine($"  mountainSlopePower: {F(config.MountainSlopePower)}");
                sb.AppendLine($"  reliefSmoothPasses: {config.ReliefSmoothPasses.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"  reliefSmoothRadius: {F(config.ReliefSmoothRadius)}");
                for (int i = 0; i < 4; i++)
                {
                    sb.AppendLine($"  reliefX{i}: {F(config.ReliefCurveX[i])}");
                    sb.AppendLine($"  reliefY{i}: {F(config.ReliefCurveY[i])}");
                }
                for (int i = 0; i < 4; i++)
                {
                    sb.AppendLine($"  vScale{i}: {F(config.VoronoiScales[i])}");
                    sb.AppendLine($"  vWeight{i}: {F(config.VoronoiWeights[i])}");
                    sb.AppendLine($"  vSparsity{i}: {F(config.VoronoiSparsities[i])}");
                    sb.AppendLine($"  fScale{i}: {F(config.FbmScales[i])}");
                    sb.AppendLine($"  fWeight{i}: {F(config.FbmWeights[i])}");
                }
                sb.AppendLine($"  continentWeight: {F(config.ContinentWeight)}");
                sb.AppendLine($"  channelCarveStrength: {F(config.ChannelCarveStrength)}");
                sb.AppendLine($"  mountainPeakHeight: {F(config.MountainPeakHeight)}");
                sb.AppendLine($"  polarRidgeMultiplier: {F(config.PolarRidgeMultiplier)}");
                sb.AppendLine($"  starterIslandRadius: {F(config.StarterIslandRadius)}");
                sb.AppendLine($"  enforceLandFraction: {B(config.EnforceLandFraction)}");
                sb.AppendLine($"  enforceOceanConnectivity: {B(config.EnforceOceanConnectivity)}");
                sb.AppendLine($"  enforcePolarMoats: {B(config.EnforcePolarMoats)}");
                sb.AppendLine($"  enforceSafeSpawn: {B(config.EnforceSafeSpawn)}");
                sb.AppendLine($"  splitLargeContinents: {B(config.SplitLargeContinents)}");
                sb.AppendLine($"  maxContinentLandShare: {F(config.MaxContinentLandShare)}");
                sb.AppendLine($"  openingRadius: {F(config.OpeningRadius)}");
                sb.AppendLine($"  minIslandCells: {config.MinIslandCells.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"  spawnSafeRadius: {F(config.SpawnSafeRadius)}");
                sb.AppendLine($"  straitHalfWidth: {F(config.StraitHalfWidth)}");
                sb.AppendLine($"  straitDepth: {F(config.StraitDepth)}");
                sb.AppendLine($"  polarMoatDistance: {F(config.PolarMoatDistance)}");
                sb.AppendLine($"  polarMoatWidth: {F(config.PolarMoatWidth)}");
                sb.AppendLine($"  polarMoatWarp: {F(config.PolarMoatWarp)}");
                sb.AppendLine($"  erosionDroplets: {config.ErosionDroplets.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"  erodeSpeed: {F(config.ErodeSpeed)}");
                sb.AppendLine($"  depositSpeed: {F(config.DepositSpeed)}");
                sb.AppendLine($"  maxDropletSteps: {config.MaxDropletSteps.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"  minRiverFlow: {F(config.MinRiverFlow)}");
                sb.AppendLine($"  riverCarveDepth: {F(config.RiverCarveDepth)}");
                sb.AppendLine($"  enableLakes: {B(config.EnableLakes)}");
                sb.AppendLine($"  enableEstuaries: {B(config.EnableEstuaries)}");
                sb.AppendLine($"  minWatershedAreaKm2: {F(config.MinWatershedAreaKm2)}");
                sb.AppendLine($"  maxWatershedsPerContinent: {config.MaxWatershedsPerContinent.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"  continentalWatershedsOnly: {B(config.ContinentalWatershedsOnly)}");
                sb.AppendLine($"  windAngleDegrees: {F(config.WindAngleDegrees)}");
                sb.AppendLine($"  moistureBias: {F(config.MoistureBias)}");
                sb.AppendLine($"  temperatureBias: {F(config.TemperatureBias)}");
                sb.AppendLine($"  orographicRainStrength: {F(config.OrographicRainStrength)}");
                sb.AppendLine($"  superpixelSpacing: {config.SuperpixelSpacing.ToString(CultureInfo.InvariantCulture)}");
                sb.AppendLine($"  enableQuotaControl: {B(config.EnableQuotaControl)}");
                sb.AppendLine($"  polarStartDist: {F(config.PolarStartDist)}");
                sb.AppendLine($"  mistlandsMinDist: {F(config.MistlandsMinDist)}");
                sb.AppendLine($"  plainsMinDist: {F(config.PlainsMinDist)}");
                sb.AppendLine($"  swampMinDist: {F(config.SwampMinDist)}");
                for (int i = 0; i < 6; i++)
                {
                    sb.AppendLine($"  biomeWeight{i}: {F(config.BiomeWeights[i])}");
                }
                sb.AppendLine($"  swampDepressStrength: {F(config.SwampDepressStrength)}");
                sb.AppendLine($"  skipVegetation: {B(config.SkipVegetation)}");
                sb.AppendLine($"  skipPOIs: {B(config.SkipPOIs)}");
                sb.AppendLine($"  skipCreatures: {B(config.SkipCreatures)}");
                sb.AppendLine($"  skipClutter: {B(config.SkipClutter)}");
                sb.AppendLine($"  skipAltBiomes: {B(config.SkipAltBiomes)}");
                sb.AppendLine($"  disableFog: {B(config.DisableFog)}");
                sb.AppendLine($"  disableClouds: {B(config.DisableClouds)}");
                sb.AppendLine($"  disableYggdrasil: {B(config.DisableYggdrasil)}");
                sb.AppendLine($"  enableMicroNoise: {B(config.EnableMicroNoise)}");
                sb.AppendLine($"  microNoiseStrength: {F(config.MicroNoiseStrength)}");
                sb.AppendLine($"  autoRetryOnFail: {B(config.AutoRetryOnFail)}");

                File.WriteAllText(tmpPath, sb.ToString(), Encoding.UTF8);
                if (File.Exists(yamlPath)) File.Delete(yamlPath);
                File.Move(tmpPath, yamlPath);
            }
            catch (Exception ex)
            {
                VikingWorldsPlugin.Log.LogError($"[WorldProjectStorage] Failed to save '{yamlPath}': {ex.Message}");
                try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
            }
        }

        public static void SaveStageSnapshot(string worldName, int stageIndex, WorldMapData map)
        {
            if (string.IsNullOrEmpty(worldName) || stageIndex < 1 || stageIndex > WorldGenPipeline.Stages.Count) return;

            string stageId = WorldGenPipeline.Stages[stageIndex - 1].Id;
            string stagesDir = GetStagesDirectory(worldName);
            string binPath = GetStageSnapshotPath(worldName, stageIndex, stageId);
            string tmpPath = binPath + ".tmp";

            LayerMask mask = GetStageLayerMask(stageId);
            if (mask == LayerMask.None) return;

            try
            {
                Directory.CreateDirectory(stagesDir);

                byte[] compressed;
                using (var ms = new MemoryStream())
                {
                    using (var gzip = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true))
                    using (var bw = new BinaryWriter(gzip))
                    {
                        bw.Write(StageMagic);
                        bw.Write(ProjectFormatVersion);
                        bw.Write(map.Resolution);
                        bw.Write((byte)mask);

                        int count = map.Resolution * map.Resolution;
                        if ((mask & LayerMask.Elevation) != 0) WriteFloatArray(bw, map.Elevation, count);
                        if ((mask & LayerMask.RiverFlow) != 0) WriteFloatArray(bw, map.RiverFlow, count);
                        if ((mask & LayerMask.WaterDepth) != 0) WriteFloatArray(bw, map.WaterDepth, count);
                        if ((mask & LayerMask.RiverSprings) != 0)
                        {
                            WorldRiverSpring[] springs = map.RiverSprings ?? Array.Empty<WorldRiverSpring>();
                            bw.Write(springs.Length);
                            for (int i = 0; i < springs.Length; i++)
                            {
                                bw.Write(springs[i].X);
                                bw.Write(springs[i].Z);
                                bw.Write(springs[i].Flow);
                            }

                            WorldRiverSegment[] segs = map.RiverSegments ?? Array.Empty<WorldRiverSegment>();
                            bw.Write(segs.Length);
                            for (int i = 0; i < segs.Length; i++)
                            {
                                bw.Write(segs[i].Ax);
                                bw.Write(segs[i].Az);
                                bw.Write(segs[i].Bx);
                                bw.Write(segs[i].Bz);
                                bw.Write(segs[i].BedA);
                                bw.Write(segs[i].BedB);
                                bw.Write(segs[i].InnerWA);
                                bw.Write(segs[i].InnerWB);
                                bw.Write(segs[i].BankWA);
                                bw.Write(segs[i].BankWB);
                                bw.Write(segs[i].WaterDA);
                                bw.Write(segs[i].WaterDB);
                            }

                            int[] wsIds = map.WatershedId;
                            for (int i = 0; i < count; i++) bw.Write(wsIds[i]);
                            WriteFloatArray(bw, map.UpstreamArea, count);

                            WorldWatershed[] watersheds = map.Watersheds ?? Array.Empty<WorldWatershed>();
                            bw.Write(watersheds.Length);
                            for (int i = 0; i < watersheds.Length; i++)
                            {
                                bw.Write(watersheds[i].Id);
                                bw.Write(watersheds[i].OutletX);
                                bw.Write(watersheds[i].OutletZ);
                                bw.Write(watersheds[i].CellCount);
                                bw.Write(watersheds[i].AreaSqM);
                            }
                        }
                        if ((mask & LayerMask.Moisture) != 0) WriteFloatArray(bw, map.Moisture, count);
                        if ((mask & LayerMask.Temperature) != 0) WriteFloatArray(bw, map.Temperature, count);
                        if ((mask & LayerMask.BiomeId) != 0) bw.Write(map.BiomeId, 0, count);
                        if ((mask & LayerMask.Regions) != 0)
                        {
                            bw.Write(map.RegionId, 0, count);
                            WriteFloatArray(bw, map.RegionBorderDist, count);
                            WorldRegion[] regions = map.Regions ?? Array.Empty<WorldRegion>();
                            bw.Write(regions.Length);
                            for (int i = 0; i < regions.Length; i++)
                            {
                                bw.Write(regions[i].Id);
                                bw.Write((byte)regions[i].Role);
                                bw.Write((byte)regions[i].Preset);
                                bw.Write(regions[i].CenterX);
                                bw.Write(regions[i].CenterZ);
                                bw.Write(regions[i].SizeBias);
                                bw.Write(regions[i].SeedOffset);
                            }
                        }
                    }
                    compressed = ms.ToArray();
                }

                File.WriteAllBytes(tmpPath, compressed);
                if (File.Exists(binPath)) File.Delete(binPath);
                File.Move(tmpPath, binPath);
            }
            catch (Exception ex)
            {
                VikingWorldsPlugin.Log.LogError($"[WorldProjectStorage] Failed to save stage snapshot '{binPath}': {ex.Message}");
                try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
            }
        }

        public static void SaveFullProject(string worldName, WorldMapData map)
        {
            for (int i = 1; i <= map.CompletedStageIndex; i++)
            {
                SaveStageSnapshot(worldName, i, map);
            }
            SaveProjectMetadata(worldName, map.Seed, map.CompletedStageIndex, map.Config);
        }

        public static WorldMapData? LoadProject(string worldName)
        {
            ProjectMetadata? meta = LoadMetadata(worldName);
            if (meta == null) return null;

            WorldMapData map = WorldMapData.CreateInitialized(meta.Seed, meta.Config);
            int highestLoaded = 0;

            for (int i = 1; i <= meta.CompletedStageIndex && i <= WorldGenPipeline.Stages.Count; i++)
            {
                string stageId = WorldGenPipeline.Stages[i - 1].Id;
                string binPath = GetStageSnapshotPath(worldName, i, stageId);
                if (!File.Exists(binPath))
                {
                    break;
                }

                if (!TryApplyStageSnapshot(binPath, map))
                {
                    break;
                }

                highestLoaded = i;
            }

            map.CompletedStageIndex = highestLoaded;
            map.CompletedStageId = WorldGenPipeline.GetStageId(highestLoaded);

            if (highestLoaded < WorldGenPipeline.Stages.Count)
            {
                WorldGenPipeline.SyncFallbackBiomes(map);
            }

            return map;
        }

        public static WorldMapData? RollbackToStage(string worldName, int targetStageIndex)
        {
            ProjectMetadata? meta = LoadMetadata(worldName);
            if (meta == null) return null;

            int clamped = Math.Max(0, Math.Min(targetStageIndex, WorldGenPipeline.Stages.Count));
            for (int i = clamped + 1; i <= WorldGenPipeline.Stages.Count; i++)
            {
                string stageId = WorldGenPipeline.Stages[i - 1].Id;
                string binPath = GetStageSnapshotPath(worldName, i, stageId);
                try { if (File.Exists(binPath)) File.Delete(binPath); } catch { }
            }

            SaveProjectMetadata(worldName, meta.Seed, clamped, meta.Config);
            return LoadProject(worldName);
        }

        public static void DeleteProject(string worldName)
        {
            if (string.IsNullOrEmpty(worldName)) return;

            string dir = GetProjectDirectory(worldName);
            try
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, recursive: true);
                    VikingWorldsPlugin.Log.LogInfo($"[WorldProjectStorage] Deleted project '{worldName}'.");
                }
            }
            catch (Exception ex)
            {
                VikingWorldsPlugin.Log.LogWarning($"[WorldProjectStorage] Failed to delete project '{dir}': {ex.Message}");
            }
        }

        private static bool TryApplyStageSnapshot(string binPath, WorldMapData map)
        {
            try
            {
                byte[] compressed = File.ReadAllBytes(binPath);
                using var ms = new MemoryStream(compressed);
                using var gzip = new GZipStream(ms, CompressionMode.Decompress);
                using var br = new BinaryReader(gzip);

                uint magic = br.ReadUInt32();
                int version = br.ReadInt32();
                int res = br.ReadInt32();
                if (magic != StageMagic || version < 1 || version > ProjectFormatVersion || res != map.Resolution)
                {
                    return false;
                }

                var mask = (LayerMask)br.ReadByte();
                int count = res * res;

                if ((mask & LayerMask.Elevation) != 0) ReadFloatArrayInto(br, map.Elevation, count);
                if ((mask & LayerMask.RiverFlow) != 0) ReadFloatArrayInto(br, map.RiverFlow, count);
                if ((mask & LayerMask.WaterDepth) != 0) ReadFloatArrayInto(br, map.WaterDepth, count);
                if ((mask & LayerMask.RiverSprings) != 0)
                {
                    int springCount = br.ReadInt32();
                    if (springCount < 0 || springCount > 8192) return false;
                    var springs = new WorldRiverSpring[springCount];
                    for (int i = 0; i < springCount; i++)
                    {
                        springs[i] = new WorldRiverSpring
                        {
                            X = br.ReadSingle(),
                            Z = br.ReadSingle(),
                            Flow = br.ReadSingle()
                        };
                    }
                    map.RiverSprings = springs;

                    int segCount = br.ReadInt32();
                    if (segCount < 0 || segCount > 200000) return false;
                    var segs = new WorldRiverSegment[segCount];
                    for (int i = 0; i < segCount; i++)
                    {
                        segs[i] = new WorldRiverSegment
                        {
                            Ax = br.ReadSingle(),
                            Az = br.ReadSingle(),
                            Bx = br.ReadSingle(),
                            Bz = br.ReadSingle(),
                            BedA = br.ReadSingle(),
                            BedB = br.ReadSingle(),
                            InnerWA = br.ReadSingle(),
                            InnerWB = br.ReadSingle(),
                            BankWA = br.ReadSingle(),
                            BankWB = br.ReadSingle(),
                            WaterDA = br.ReadSingle(),
                            WaterDB = br.ReadSingle()
                        };
                    }
                    map.SetRiverSegments(segs);

                    if (version >= 2)
                    {
                        int[] wsIds = map.WatershedId;
                        for (int i = 0; i < count; i++) wsIds[i] = br.ReadInt32();
                        ReadFloatArrayInto(br, map.UpstreamArea, count);

                        int wsCount = br.ReadInt32();
                        if (wsCount < 0 || wsCount > 100000) return false;
                        var watersheds = new WorldWatershed[wsCount];
                        for (int i = 0; i < wsCount; i++)
                        {
                            watersheds[i] = new WorldWatershed
                            {
                                Id = br.ReadInt32(),
                                OutletX = br.ReadInt32(),
                                OutletZ = br.ReadInt32(),
                                CellCount = br.ReadInt32(),
                                AreaSqM = br.ReadSingle()
                            };
                        }
                        map.Watersheds = watersheds;
                    }
                }
                if ((mask & LayerMask.Moisture) != 0) ReadFloatArrayInto(br, map.Moisture, count);
                if ((mask & LayerMask.Temperature) != 0) ReadFloatArrayInto(br, map.Temperature, count);
                if ((mask & LayerMask.BiomeId) != 0)
                {
                    byte[] bytes = br.ReadBytes(count);
                    if (bytes.Length != count) return false;
                    Buffer.BlockCopy(bytes, 0, map.BiomeId, 0, count);
                }
                if ((mask & LayerMask.Regions) != 0)
                {
                    byte[] rBytes = br.ReadBytes(count);
                    if (rBytes.Length != count) return false;
                    Buffer.BlockCopy(rBytes, 0, map.RegionId, 0, count);
                    ReadFloatArrayInto(br, map.RegionBorderDist, count);
                    int regCount = br.ReadInt32();
                    if (regCount < 0 || regCount > 256) return false;
                    var regs = new WorldRegion[regCount];
                    for (int i = 0; i < regCount; i++)
                    {
                        regs[i] = new WorldRegion
                        {
                            Id = br.ReadByte(),
                            Role = (RegionRole)br.ReadByte(),
                            Preset = (RegionPreset)br.ReadByte(),
                            CenterX = br.ReadSingle(),
                            CenterZ = br.ReadSingle(),
                            SizeBias = br.ReadSingle(),
                            SeedOffset = br.ReadInt32()
                        };
                    }
                    map.Regions = regs;
                }

                return true;
            }
            catch (Exception ex)
            {
                VikingWorldsPlugin.Log.LogWarning($"[WorldProjectStorage] Failed to load snapshot '{binPath}': {ex.Message}");
                return false;
            }
        }

        private static LayerMask GetStageLayerMask(string stageId) => stageId switch
        {
            "regions" => LayerMask.Regions,
            "landmass" => LayerMask.Elevation,
            "relief" => LayerMask.Elevation,
            "fixups" => LayerMask.Elevation,
            "erosion" => LayerMask.Elevation,
            "hydrology" => LayerMask.Elevation | LayerMask.RiverFlow | LayerMask.WaterDepth | LayerMask.RiverSprings,
            "climate" => LayerMask.Moisture | LayerMask.Temperature,
            "biomes" => LayerMask.BiomeId,
            "sculpt" => LayerMask.Elevation,
            _ => LayerMask.Elevation | LayerMask.RiverFlow | LayerMask.Moisture | LayerMask.Temperature | LayerMask.BiomeId
        };

        private static void ApplyConfigField(WorldMapConfig c, string key, string val)
        {
            switch (key)
            {
                case "preset":
                    if (Enum.TryParse(val, true, out WorldGenPreset preset)) c.Preset = preset;
                    break;
                case "resolution":
                    if (TryInt(val, out int res)) c.Resolution = res;
                    break;
                case "worldRadius":
                    if (TryFloat(val, out float wr)) c.WorldRadius = wr;
                    break;
                case "seaLevel":
                    if (TryFloat(val, out float sl)) c.SeaLevel = sl;
                    break;
                case "midRegionCount":
                    if (TryInt(val, out int mrc)) c.MidRegionCount = mrc;
                    break;
                case "cardinalRegionCount":
                    if (TryInt(val, out int crc)) c.CardinalRegionCount = crc;
                    break;
                case "regionSubCells":
                    if (TryInt(val, out int rsc)) c.RegionSubCells = rsc;
                    break;
                case "regionWarpStrength":
                    if (TryFloat(val, out float rws)) c.RegionWarpStrength = rws;
                    break;
                case "regionChannelWidth":
                    if (TryFloat(val, out float rcw)) c.RegionChannelWidth = rcw;
                    break;
                case "regionSizeVariation":
                    if (TryFloat(val, out float rsv)) c.RegionSizeVariation = rsv;
                    break;
                case "regionSeaShare":
                    if (TryFloat(val, out float rss)) c.RegionSeaShare = rss;
                    break;
                case "regionArchipelagoShare":
                    if (TryFloat(val, out float ras)) c.RegionArchipelagoShare = ras;
                    break;
                case "regionCoastFeather":
                    if (TryFloat(val, out float rcf)) c.RegionCoastFeather = rcf;
                    break;
                case "regionChannelDepth":
                    if (TryFloat(val, out float rcd2)) c.RegionChannelDepth = rcd2;
                    break;
                case "pLand0": if (TryFloat(val, out float pl0)) c.PresetLandFraction[0] = pl0; break;
                case "pLand1": if (TryFloat(val, out float pl1)) c.PresetLandFraction[1] = pl1; break;
                case "pLand2": if (TryFloat(val, out float pl2)) c.PresetLandFraction[2] = pl2; break;
                case "pLand3": if (TryFloat(val, out float pl3)) c.PresetLandFraction[3] = pl3; break;
                case "pScale0": if (TryFloat(val, out float ps0)) c.PresetFeatureScale[0] = ps0; break;
                case "pScale1": if (TryFloat(val, out float ps1)) c.PresetFeatureScale[1] = ps1; break;
                case "pScale2": if (TryFloat(val, out float ps2)) c.PresetFeatureScale[2] = ps2; break;
                case "pScale3": if (TryFloat(val, out float ps3)) c.PresetFeatureScale[3] = ps3; break;
                case "pWarp0": if (TryFloat(val, out float pw0)) c.PresetWarpStrength[0] = pw0; break;
                case "pWarp1": if (TryFloat(val, out float pw1)) c.PresetWarpStrength[1] = pw1; break;
                case "pWarp2": if (TryFloat(val, out float pw2)) c.PresetWarpStrength[2] = pw2; break;
                case "pWarp3": if (TryFloat(val, out float pw3)) c.PresetWarpStrength[3] = pw3; break;
                case "pRough0": if (TryFloat(val, out float pr0)) c.PresetRoughness[0] = pr0; break;
                case "pRough1": if (TryFloat(val, out float pr1)) c.PresetRoughness[1] = pr1; break;
                case "pRough2": if (TryFloat(val, out float pr2)) c.PresetRoughness[2] = pr2; break;
                case "pRough3": if (TryFloat(val, out float pr3)) c.PresetRoughness[3] = pr3; break;
                case "plateCount":
                    if (TryInt(val, out int pc)) c.PlateCount = pc;
                    break;
                case "macroScale":
                    if (TryFloat(val, out float ms)) c.MacroScale = ms;
                    break;
                case "macroWeight":
                    if (TryFloat(val, out float mw)) c.MacroWeight = mw;
                    break;
                case "targetLandFraction":
                    if (TryFloat(val, out float tlf)) c.TargetLandFraction = tlf;
                    break;
                case "islandScale":
                    if (TryFloat(val, out float isc)) c.IslandScale = isc;
                    break;
                case "landRoughness":
                    if (TryFloat(val, out float lr)) c.LandRoughness = lr;
                    break;
                case "landWarpStrength":
                    if (TryFloat(val, out float lws)) c.LandWarpStrength = lws;
                    break;
                case "coastDetailStrength":
                    if (TryFloat(val, out float cds)) c.CoastDetailStrength = cds;
                    break;
                case "baseElevationScale":
                    if (TryFloat(val, out float bes)) c.BaseElevationScale = bes;
                    break;
                case "seaLaneScale":
                    if (TryFloat(val, out float sls)) c.SeaLaneScale = sls;
                    break;
                case "seaLaneWidth":
                    if (TryFloat(val, out float slw)) c.SeaLaneWidth = slw;
                    break;
                case "seaLaneStrength":
                    if (TryFloat(val, out float slstr)) c.SeaLaneStrength = slstr;
                    break;
                case "seaLaneMergeChance":
                    if (TryFloat(val, out float slmc)) c.SeaLaneMergeChance = slmc;
                    break;
                case "lowlandShare":
                    if (TryFloat(val, out float ls)) c.LowlandShare = ls;
                    break;
                case "lowlandMaxHeight":
                    if (TryFloat(val, out float lmh)) c.LowlandMaxHeight = lmh;
                    break;
                case "highlandShare":
                    if (TryFloat(val, out float hs)) c.HighlandShare = hs;
                    break;
                case "highlandMaxHeight":
                    if (TryFloat(val, out float hmh)) c.HighlandMaxHeight = hmh;
                    break;
                case "mountainMaxHeight":
                    if (TryFloat(val, out float mmh)) c.MountainMaxHeight = mmh;
                    break;
                case "mountainSlopePower":
                    if (TryFloat(val, out float msp)) c.MountainSlopePower = msp;
                    break;
                case "reliefSmoothPasses":
                    if (TryInt(val, out int rsp)) c.ReliefSmoothPasses = rsp;
                    break;
                case "reliefSmoothRadius":
                    if (TryFloat(val, out float rsr)) c.ReliefSmoothRadius = rsr;
                    break;
                case "reliefX0": if (TryFloat(val, out float rx0)) c.ReliefCurveX[0] = rx0; break;
                case "reliefX1": if (TryFloat(val, out float rx1)) c.ReliefCurveX[1] = rx1; break;
                case "reliefX2": if (TryFloat(val, out float rx2)) c.ReliefCurveX[2] = rx2; break;
                case "reliefX3": if (TryFloat(val, out float rx3)) c.ReliefCurveX[3] = rx3; break;
                case "reliefY0": if (TryFloat(val, out float ry0)) c.ReliefCurveY[0] = ry0; break;
                case "reliefY1": if (TryFloat(val, out float ry1)) c.ReliefCurveY[1] = ry1; break;
                case "reliefY2": if (TryFloat(val, out float ry2)) c.ReliefCurveY[2] = ry2; break;
                case "reliefY3": if (TryFloat(val, out float ry3)) c.ReliefCurveY[3] = ry3; break;
                case "vScale0": if (TryFloat(val, out float vs0)) c.VoronoiScales[0] = vs0; break;
                case "vScale1": if (TryFloat(val, out float vs1)) c.VoronoiScales[1] = vs1; break;
                case "vScale2": if (TryFloat(val, out float vs2)) c.VoronoiScales[2] = vs2; break;
                case "vScale3": if (TryFloat(val, out float vs3)) c.VoronoiScales[3] = vs3; break;
                case "vWeight0": if (TryFloat(val, out float vw0)) c.VoronoiWeights[0] = vw0; break;
                case "vWeight1": if (TryFloat(val, out float vw1)) c.VoronoiWeights[1] = vw1; break;
                case "vWeight2": if (TryFloat(val, out float vw2)) c.VoronoiWeights[2] = vw2; break;
                case "vWeight3": if (TryFloat(val, out float vw3)) c.VoronoiWeights[3] = vw3; break;
                case "vSparsity0": if (TryFloat(val, out float vsp0)) c.VoronoiSparsities[0] = vsp0; break;
                case "vSparsity1": if (TryFloat(val, out float vsp1)) c.VoronoiSparsities[1] = vsp1; break;
                case "vSparsity2": if (TryFloat(val, out float vsp2)) c.VoronoiSparsities[2] = vsp2; break;
                case "vSparsity3": if (TryFloat(val, out float vsp3)) c.VoronoiSparsities[3] = vsp3; break;
                case "fScale0": if (TryFloat(val, out float fs0)) c.FbmScales[0] = fs0; break;
                case "fScale1": if (TryFloat(val, out float fs1)) c.FbmScales[1] = fs1; break;
                case "fScale2": if (TryFloat(val, out float fs2)) c.FbmScales[2] = fs2; break;
                case "fScale3": if (TryFloat(val, out float fs3)) c.FbmScales[3] = fs3; break;
                case "fWeight0": if (TryFloat(val, out float fw0)) c.FbmWeights[0] = fw0; break;
                case "fWeight1": if (TryFloat(val, out float fw1)) c.FbmWeights[1] = fw1; break;
                case "fWeight2": if (TryFloat(val, out float fw2)) c.FbmWeights[2] = fw2; break;
                case "fWeight3": if (TryFloat(val, out float fw3)) c.FbmWeights[3] = fw3; break;
                case "continentWeight":
                    if (TryFloat(val, out float cw)) c.ContinentWeight = cw;
                    break;
                case "channelCarveStrength":
                    if (TryFloat(val, out float ccs)) c.ChannelCarveStrength = ccs;
                    break;
                case "mountainPeakHeight":
                    if (TryFloat(val, out float mph)) c.MountainPeakHeight = mph;
                    break;
                case "polarRidgeMultiplier":
                    if (TryFloat(val, out float prm)) c.PolarRidgeMultiplier = prm;
                    break;
                case "starterIslandRadius":
                    if (TryFloat(val, out float sir)) c.StarterIslandRadius = sir;
                    break;
                case "enforceLandFraction":
                    if (TryBool(val, out bool elf)) c.EnforceLandFraction = elf;
                    break;
                case "enforceOceanConnectivity":
                    if (TryBool(val, out bool eoc)) c.EnforceOceanConnectivity = eoc;
                    break;
                case "enforcePolarMoats":
                    if (TryBool(val, out bool epm)) c.EnforcePolarMoats = epm;
                    break;
                case "enforceSafeSpawn":
                    if (TryBool(val, out bool ess)) c.EnforceSafeSpawn = ess;
                    break;
                case "splitLargeContinents":
                    if (TryBool(val, out bool slc)) c.SplitLargeContinents = slc;
                    break;
                case "maxContinentLandShare":
                    if (TryFloat(val, out float mcls)) c.MaxContinentLandShare = mcls;
                    break;
                case "openingRadius":
                    if (TryFloat(val, out float orad)) c.OpeningRadius = orad;
                    break;
                case "minIslandCells":
                    if (TryInt(val, out int mic)) c.MinIslandCells = mic;
                    break;
                case "spawnSafeRadius":
                    if (TryFloat(val, out float ssr)) c.SpawnSafeRadius = ssr;
                    break;
                case "straitHalfWidth":
                    if (TryFloat(val, out float shw)) c.StraitHalfWidth = shw;
                    break;
                case "straitDepth":
                    if (TryFloat(val, out float sd)) c.StraitDepth = sd;
                    break;
                case "polarMoatDistance":
                    if (TryFloat(val, out float pmd)) c.PolarMoatDistance = pmd;
                    break;
                case "polarMoatWidth":
                    if (TryFloat(val, out float pmw)) c.PolarMoatWidth = pmw;
                    break;
                case "polarMoatWarp":
                    if (TryFloat(val, out float pmwa)) c.PolarMoatWarp = pmwa;
                    break;
                case "erosionDroplets":
                    if (TryInt(val, out int ed)) c.ErosionDroplets = ed;
                    break;
                case "erodeSpeed":
                    if (TryFloat(val, out float es)) c.ErodeSpeed = es;
                    break;
                case "depositSpeed":
                    if (TryFloat(val, out float ds)) c.DepositSpeed = ds;
                    break;
                case "maxDropletSteps":
                    if (TryInt(val, out int mds)) c.MaxDropletSteps = mds;
                    break;
                case "minRiverFlow":
                    if (TryFloat(val, out float mrf)) c.MinRiverFlow = mrf;
                    break;
                case "riverCarveDepth":
                    if (TryFloat(val, out float rcd)) c.RiverCarveDepth = rcd;
                    break;
                case "enableLakes":
                    if (TryBool(val, out bool el)) c.EnableLakes = el;
                    break;
                case "enableEstuaries":
                    if (TryBool(val, out bool ee)) c.EnableEstuaries = ee;
                    break;
                case "minWatershedAreaKm2":
                    if (TryFloat(val, out float mwa)) c.MinWatershedAreaKm2 = mwa;
                    break;
                case "maxWatershedsPerContinent":
                    if (TryInt(val, out int mwpc)) c.MaxWatershedsPerContinent = mwpc;
                    break;
                case "continentalWatershedsOnly":
                    if (TryBool(val, out bool cwo)) c.ContinentalWatershedsOnly = cwo;
                    break;
                case "windAngleDegrees":
                    if (TryFloat(val, out float wad)) c.WindAngleDegrees = wad;
                    break;
                case "moistureBias":
                    if (TryFloat(val, out float mb)) c.MoistureBias = mb;
                    break;
                case "temperatureBias":
                    if (TryFloat(val, out float tb)) c.TemperatureBias = tb;
                    break;
                case "orographicRainStrength":
                    if (TryFloat(val, out float ors)) c.OrographicRainStrength = ors;
                    break;
                case "superpixelSpacing":
                    if (TryInt(val, out int sps)) c.SuperpixelSpacing = sps;
                    break;
                case "enableQuotaControl":
                    if (TryBool(val, out bool eqc)) c.EnableQuotaControl = eqc;
                    break;
                case "polarStartDist":
                    if (TryFloat(val, out float psd)) c.PolarStartDist = psd;
                    break;
                case "mistlandsMinDist":
                    if (TryFloat(val, out float mmd)) c.MistlandsMinDist = mmd;
                    break;
                case "plainsMinDist":
                    if (TryFloat(val, out float plMinD)) c.PlainsMinDist = plMinD;
                    break;
                case "swampMinDist":
                    if (TryFloat(val, out float smd)) c.SwampMinDist = smd;
                    break;
                case "biomeWeight0": if (TryFloat(val, out float bw0)) c.BiomeWeights[0] = bw0; break;
                case "biomeWeight1": if (TryFloat(val, out float bw1)) c.BiomeWeights[1] = bw1; break;
                case "biomeWeight2": if (TryFloat(val, out float bw2)) c.BiomeWeights[2] = bw2; break;
                case "biomeWeight3": if (TryFloat(val, out float bw3)) c.BiomeWeights[3] = bw3; break;
                case "biomeWeight4": if (TryFloat(val, out float bw4)) c.BiomeWeights[4] = bw4; break;
                case "biomeWeight5": if (TryFloat(val, out float bw5)) c.BiomeWeights[5] = bw5; break;
                case "swampDepressStrength":
                    if (TryFloat(val, out float sds)) c.SwampDepressStrength = sds;
                    break;
                case "skipVegetation":
                    if (TryBool(val, out bool sv)) c.SkipVegetation = sv;
                    break;
                case "skipPOIs":
                    if (TryBool(val, out bool sp)) c.SkipPOIs = sp;
                    break;
                case "skipCreatures":
                    if (TryBool(val, out bool sc)) c.SkipCreatures = sc;
                    break;
                case "skipClutter":
                    if (TryBool(val, out bool scl)) c.SkipClutter = scl;
                    break;
                case "skipAltBiomes":
                    if (TryBool(val, out bool sab)) c.SkipAltBiomes = sab;
                    break;
                case "disableFog":
                    if (TryBool(val, out bool df)) c.DisableFog = df;
                    break;
                case "disableClouds":
                    if (TryBool(val, out bool dc)) c.DisableClouds = dc;
                    break;
                case "disableYggdrasil":
                    if (TryBool(val, out bool dy)) c.DisableYggdrasil = dy;
                    break;
                case "enableMicroNoise":
                    if (TryBool(val, out bool emn)) c.EnableMicroNoise = emn;
                    break;
                case "microNoiseStrength":
                    if (TryFloat(val, out float mns)) c.MicroNoiseStrength = mns;
                    break;
                case "autoRetryOnFail":
                    if (TryBool(val, out bool arof)) c.AutoRetryOnFail = arof;
                    break;
            }
        }

        private static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
        private static string B(bool v) => v ? "true" : "false";
        private static bool TryFloat(string s, out float v) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        private static bool TryInt(string s, out int v) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
        private static bool TryBool(string s, out bool v) => bool.TryParse(s, out v);

        private static string SanitizeName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            char[] chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (Array.IndexOf(invalid, chars[i]) >= 0) chars[i] = '_';
            }
            return new string(chars);
        }

        private static void ReadFloatArrayInto(BinaryReader br, float[] dst, int count)
        {
            byte[] raw = br.ReadBytes(count * sizeof(float));
            if (raw.Length != count * sizeof(float))
            {
                throw new EndOfStreamException("Unexpected end of stage snapshot float array.");
            }
            Buffer.BlockCopy(raw, 0, dst, 0, raw.Length);
        }

        private static void WriteFloatArray(BinaryWriter bw, float[] src, int count)
        {
            byte[] raw = new byte[count * sizeof(float)];
            Buffer.BlockCopy(src, 0, raw, 0, raw.Length);
            bw.Write(raw, 0, raw.Length);
        }
    }
}
