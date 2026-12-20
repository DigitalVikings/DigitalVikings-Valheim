using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using VikingWorlds.Configuration;
using VikingWorlds.WorldGen;

namespace VikingWorlds.Patches
{
    /// <summary>
    /// Integrates the custom <c>VikingWorlds/MapShader</c> AssetBundle into Valheim's
    /// <see cref="Minimap"/>, writes river/lake intensity into <c>_MaskTex.a</c>, and
    /// bypasses stale vanilla minimap disk caches.
    /// </summary>
    [HarmonyPatch]
    public static class MinimapPatches
    {
        private const string ShaderAssetPath = "Assets/_Staging/VikingWorlds/VikingWorlds_MapShader.shader";

        private static readonly AccessTools.FieldRef<Minimap, Material> s_mapSmallShader =
            AccessTools.FieldRefAccess<Minimap, Material>("m_mapSmallShader");

        private static readonly AccessTools.FieldRef<Minimap, Material> s_mapLargeShader =
            AccessTools.FieldRefAccess<Minimap, Material>("m_mapLargeShader");

        private static Shader? s_customMapShader;
        private static bool s_shaderLoadAttempted;

        private static Shader? GetCustomMapShader()
        {
            if (s_shaderLoadAttempted) return s_customMapShader;
            s_shaderLoadAttempted = true;

            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                string? resourceName = null;
                foreach (string name in asm.GetManifestResourceNames())
                {
                    if (name.EndsWith("vikingworlds_shaders", StringComparison.OrdinalIgnoreCase))
                    {
                        resourceName = name;
                        break;
                    }
                }

                if (resourceName == null)
                {
                    VikingWorldsPlugin.Log.LogWarning("[MinimapPatches] Embedded resource 'vikingworlds_shaders' not found.");
                    return null;
                }

                using Stream? stream = asm.GetManifestResourceStream(resourceName);
                if (stream == null)
                {
                    VikingWorldsPlugin.Log.LogWarning($"[MinimapPatches] Failed to open resource stream '{resourceName}'.");
                    return null;
                }

                AssetBundle bundle = AssetBundle.LoadFromStream(stream);
                if (bundle == null)
                {
                    VikingWorldsPlugin.Log.LogWarning("[MinimapPatches] AssetBundle.LoadFromStream returned null for 'vikingworlds_shaders'.");
                    return null;
                }

                s_customMapShader = bundle.LoadAsset<Shader>(ShaderAssetPath);
                bundle.Unload(unloadAllLoadedObjects: false);

                if (s_customMapShader != null)
                {
                    VikingWorldsPlugin.Log.LogInfo($"[MinimapPatches] Loaded custom minimap shader '{s_customMapShader.name}'.");
                }
                else
                {
                    VikingWorldsPlugin.Log.LogWarning($"[MinimapPatches] Shader '{ShaderAssetPath}' not found inside 'vikingworlds_shaders'.");
                }
            }
            catch (Exception ex)
            {
                VikingWorldsPlugin.Log.LogError($"[MinimapPatches] Failed to load custom minimap shader: {ex.Message}");
            }

            return s_customMapShader;
        }

        internal static Material? GetSmallMaterial(Minimap minimap) => s_mapSmallShader(minimap);
        internal static Material? GetLargeMaterial(Minimap minimap) => s_mapLargeShader(minimap);

        [HarmonyPatch(typeof(Minimap), "Start")]
        [HarmonyPostfix]
        private static void Minimap_Start_Postfix(Minimap __instance)
        {
            if (!ModConfig.Enabled.Value || __instance == null) return;

            Shader? customShader = GetCustomMapShader();
            if (customShader != null)
            {
                Material? smallMat = s_mapSmallShader(__instance);
                if (smallMat != null)
                {
                    smallMat.shader = customShader;
                }

                Material? largeMat = s_mapLargeShader(__instance);
                if (largeMat != null)
                {
                    largeMat.shader = customShader;
                }
            }

            if (ModConfig.MinimapDebugMenu.Value && WorldGeneratorPatches.ActiveMap != null)
            {
                UI.MinimapDebugPanel.Attach(__instance);
            }
        }

        [HarmonyPatch(typeof(Minimap), "Update")]
        [HarmonyPostfix]
        private static void Minimap_Update_Postfix(Minimap __instance)
        {
            if (!ModConfig.Enabled.Value || !ModConfig.MinimapDebugMenu.Value || __instance == null) return;
            UI.MinimapDebugPanel.UpdateCursorTelemetry(__instance);
        }

        [HarmonyPatch(typeof(Minimap), "OnDestroy")]
        [HarmonyPostfix]
        private static void Minimap_OnDestroy_Postfix()
        {
            UI.MinimapDebugPanel.Cleanup();
        }

        [HarmonyPatch(typeof(Minimap), "GetMaskColor", typeof(float), typeof(float), typeof(float), typeof(Heightmap.Biome))]
        [HarmonyPostfix]
        private static void Minimap_GetMaskColor_Postfix(float wx, float wy, ref Color __result)
        {
            if (!ModConfig.Enabled.Value) return;

            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map == null) return;

            float polarDist = map.Config.EnforcePolarMoats ? map.Config.PolarMoatDistance : map.Config.PolarStartDist;
            bool inSouthAshlands = wy < 0f &&
                WorldGen.Passes.LandmassFixups.ComputePolarCoord(wx, wy, map.WorldRadius, map.Seed, isNorth: false, map.Config.PolarMoatWarp) > polarDist - 350f;
            if (!inSouthAshlands)
            {
                __result.b = 0f;
            }

            if (Water.ZoneWaterManager.EnableRuntimeHydraulics)
            {
                float river = map.SampleRiverFlow(wx, wy);
                if (river > 0.01f)
                {
                    __result.a = river;
                }
            }
        }

        [HarmonyPatch(typeof(Minimap), "TryLoadMinimapTextureData", typeof(int))]
        [HarmonyPrefix]
        private static bool Minimap_TryLoadMinimapTextureData_Prefix(ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (ModConfig.Enabled.Value && WorldGeneratorPatches.ActiveMap != null)
            {
                __result = false;
                return false;
            }
            return true;
        }
    }
}
