using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using VikingWorlds.Configuration;
using VikingWorlds.WorldGen;

namespace VikingWorlds.Patches
{
    /// <summary>
    /// Honors per-world <c>DisableFog</c>, <c>DisableClouds</c>, and <c>DisableYggdrasil</c>
    /// atmosphere debug toggles without disturbing world lighting.
    /// </summary>
    [HarmonyPatch]
    public static class EnvManPatches
    {
        private static readonly AccessTools.FieldRef<EnvMan, MeshRenderer?> s_clouds =
            AccessTools.FieldRefAccess<EnvMan, MeshRenderer?>("m_clouds");

        private static GameObject? s_yggdrasilBranch;
        private static readonly List<Renderer> s_cloudRenderers = new List<Renderer>();
        private static readonly Dictionary<string, float> s_skyboxCloudDefaults = new Dictionary<string, float>();
        private static Material? s_cachedSkybox;

        [HarmonyPatch(typeof(EnvMan), "Awake")]
        [HarmonyPostfix]
        private static void EnvMan_Awake_Postfix(EnvMan __instance)
        {
            s_yggdrasilBranch = GameObject.Find("YggdrasilBranch");

            s_cloudRenderers.Clear();
            if (__instance != null)
            {
                Renderer[] renderers = __instance.GetComponentsInChildren<Renderer>(includeInactive: true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null && renderers[i].name.IndexOf("cloud", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        s_cloudRenderers.Add(renderers[i]);
                    }
                }
            }

            CacheSkyboxCloudDefaults();

            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (ModConfig.Enabled.Value && map != null)
            {
                ApplyAtmosphereToggles(__instance, map.Config);
            }
        }

        [HarmonyPatch(typeof(EnvMan), "SetParticleArrayEnabled", typeof(GameObject[]), typeof(bool))]
        [HarmonyPrefix]
        private static void EnvMan_SetParticleArrayEnabled_Prefix(GameObject[] psystems, ref bool enabled)
        {
            if (!ModConfig.Enabled.Value) return;
            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map == null || !map.Config.DisableFog) return;

            enabled = false;
            if (psystems == null) return;
            for (int i = 0; i < psystems.Length; i++)
            {
                if (psystems[i] == null) continue;
                ParticleSystem[] particles = psystems[i].GetComponentsInChildren<ParticleSystem>();
                for (int j = 0; j < particles.Length; j++)
                {
                    particles[j].Clear();
                }
            }
        }

        [HarmonyPatch(typeof(MistEmitter), "Update")]
        [HarmonyPrefix]
        private static bool MistEmitter_Update_Prefix(bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (!ModConfig.Enabled.Value) return true;

            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map != null && map.Config.DisableFog)
            {
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(EnvMan), "SetEnv")]
        [HarmonyPostfix]
        private static void EnvMan_SetEnv_Postfix(EnvMan __instance)
        {
            if (!ModConfig.Enabled.Value || __instance == null) return;

            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map == null) return;

            ApplyAtmosphereToggles(__instance, map.Config);
        }

        private static void ApplyAtmosphereToggles(EnvMan? envMan, WorldMapConfig cfg)
        {
            if (cfg.DisableFog)
            {
                RenderSettings.fog = false;
                RenderSettings.fogDensity = 0f;
            }

            bool showClouds = !cfg.DisableClouds;
            if (envMan != null)
            {
                MeshRenderer? clouds = s_clouds(envMan);
                if (clouds != null)
                {
                    clouds.enabled = showClouds;
                    if (!showClouds && clouds.material != null)
                    {
                        clouds.material.SetFloat("_Opacity", 0f);
                        clouds.material.SetFloat("_Rain", 0f);
                    }
                    if (clouds.gameObject.activeSelf != showClouds)
                    {
                        clouds.gameObject.SetActive(showClouds);
                    }
                }
            }

            for (int i = 0; i < s_cloudRenderers.Count; i++)
            {
                if (s_cloudRenderers[i] != null)
                {
                    s_cloudRenderers[i].enabled = showClouds;
                }
            }

            ApplySkyboxCloudOverride(cfg.DisableClouds);

            if (s_yggdrasilBranch != null)
            {
                bool showTree = !cfg.DisableYggdrasil;
                if (s_yggdrasilBranch.activeSelf != showTree)
                {
                    s_yggdrasilBranch.SetActive(showTree);
                }
            }
        }

        private static void CacheSkyboxCloudDefaults()
        {
            Material? skybox = RenderSettings.skybox;
            if (skybox == null || skybox == s_cachedSkybox) return;

            s_cachedSkybox = skybox;
            s_skyboxCloudDefaults.Clear();

            Shader shader = skybox.shader;
            if (shader == null) return;

            int propCount = shader.GetPropertyCount();
            for (int i = 0; i < propCount; i++)
            {
                if (shader.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Float
                    && shader.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Range)
                {
                    continue;
                }

                string propName = shader.GetPropertyName(i);
                if (propName.IndexOf("cloud", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    s_skyboxCloudDefaults[propName] = skybox.GetFloat(propName);
                }
            }
        }

        private static void ApplySkyboxCloudOverride(bool disableClouds)
        {
            Material? skybox = RenderSettings.skybox;
            if (skybox == null) return;
            if (skybox != s_cachedSkybox) CacheSkyboxCloudDefaults();

            foreach (KeyValuePair<string, float> kvp in s_skyboxCloudDefaults)
            {
                skybox.SetFloat(kvp.Key, disableClouds ? 0f : kvp.Value);
            }
        }
    }
}
