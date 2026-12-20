using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using VikingWorlds.Configuration;

namespace VikingWorlds.Patches
{
    /// <summary>
    /// Bidirectional world save compatibility safeguard for VikingWorlds (+10000 Version.World offset)
    /// and sidecar cleanup on world deletion.
    /// </summary>
    [HarmonyPatch]
    public static class WorldCompatibilityPatches
    {
        private const int VikingWorldVersionOffset = 10000;
        private const string VanillaBadge = " <color=#ff8844>[VANILLA]</color>";

        private sealed class WorldTag { }

        private static readonly ConditionalWeakTable<World, WorldTag> s_vikingWorlds =
            new ConditionalWeakTable<World, WorldTag>();

        [ThreadStatic]
        private static bool s_loadingVikingWorld;

        private static readonly AccessTools.FieldRef<FejdStartup, List<World>> s_fejdWorlds =
            AccessTools.FieldRefAccess<FejdStartup, List<World>>("m_worlds");

        private static readonly AccessTools.FieldRef<FejdStartup, List<GameObject>> s_fejdWorldListElements =
            AccessTools.FieldRefAccess<FejdStartup, List<GameObject>>("m_worldListElements");

        private static readonly AccessTools.FieldRef<FejdStartup, World?> s_fejdWorld =
            AccessTools.FieldRefAccess<FejdStartup, World?>("m_world");

        private static readonly MethodInfo? s_fejdShowStartGame =
            AccessTools.Method(typeof(FejdStartup), "ShowStartGame");

        private static readonly Type? s_tmpTextType = AccessTools.TypeByName("TMPro.TMP_Text");
        private static readonly PropertyInfo? s_tmpTextProperty =
            s_tmpTextType != null ? AccessTools.Property(s_tmpTextType, "text") : null;

        public static bool IsVikingWorld(World? world)
        {
            return world != null && s_vikingWorlds.TryGetValue(world, out _);
        }

        public static void MarkAsVikingWorld(World? world)
        {
            if (world == null) return;
            s_vikingWorlds.GetOrCreateValue(world);
        }

        private static bool IsHeadlessServer()
        {
            return Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
        }

        [HarmonyPatch(typeof(World), MethodType.Constructor, typeof(string), typeof(string))]
        [HarmonyPostfix]
        private static void World_Ctor_Postfix(World __instance, string name)
        {
            if (!ModConfig.Enabled.Value || __instance == null) return;
            if (__instance.m_menu
                || string.Equals(name, "menu", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "editor", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            MarkAsVikingWorld(__instance);
        }

        [HarmonyPatch(
            typeof(World),
            nameof(World.SaveWorldFWLData),
            new[] { typeof(DateTime), typeof(FileWriter) },
            new[] { ArgumentType.Normal, ArgumentType.Out })]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> World_SaveWorldFWLData_Transpiler(
            IEnumerable<CodeInstruction> instructions)
        {
            ConstructorInfo zPackageCtor = AccessTools.Constructor(typeof(ZPackage));
            MethodInfo zPackageWriteInt = AccessTools.Method(typeof(ZPackage), nameof(ZPackage.Write), new[] { typeof(int) });
            MethodInfo encodeMethod = AccessTools.Method(typeof(WorldCompatibilityPatches), nameof(EncodeWorldVersion));

            var matcher = new CodeMatcher(instructions);

            matcher.MatchStartForward(new CodeMatch(OpCodes.Newobj, zPackageCtor));
            if (matcher.IsInvalid)
            {
                VikingWorldsPlugin.Log.LogError("[WorldCompatibility] Failed to locate ZPackage..ctor in World.SaveWorldFWLData.");
                return instructions;
            }

            matcher.Advance(1);
            matcher.MatchStartForward(new CodeMatch(OpCodes.Callvirt, zPackageWriteInt));
            if (matcher.IsInvalid)
            {
                VikingWorldsPlugin.Log.LogError("[WorldCompatibility] Failed to locate ZPackage.Write(int) in World.SaveWorldFWLData.");
                return instructions;
            }

            matcher.Insert(
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call, encodeMethod)
            );

            return matcher.InstructionEnumeration();
        }

        private static int EncodeWorldVersion(int version, World world)
        {
            if (ModConfig.Enabled.Value && IsVikingWorld(world) && version < VikingWorldVersionOffset)
            {
                return version + VikingWorldVersionOffset;
            }
            return version;
        }

        [HarmonyPatch(typeof(World), nameof(World.LoadWorld), typeof(SaveWithBackups))]
        [HarmonyPrefix]
        private static void World_LoadWorld_Prefix()
        {
            s_loadingVikingWorld = false;
        }

        [HarmonyPatch(typeof(World), nameof(World.LoadWorld), typeof(SaveWithBackups))]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> World_LoadWorld_Transpiler(
            IEnumerable<CodeInstruction> instructions)
        {
            ConstructorInfo zPackageCtor = AccessTools.Constructor(typeof(ZPackage), new[] { typeof(byte[]) });
            MethodInfo zPackageReadInt = AccessTools.Method(typeof(ZPackage), nameof(ZPackage.ReadInt));
            MethodInfo decodeMethod = AccessTools.Method(typeof(WorldCompatibilityPatches), nameof(DecodeWorldVersion));

            var matcher = new CodeMatcher(instructions);

            matcher.MatchStartForward(new CodeMatch(OpCodes.Newobj, zPackageCtor));
            if (matcher.IsInvalid)
            {
                VikingWorldsPlugin.Log.LogError("[WorldCompatibility] Failed to locate ZPackage..ctor(byte[]) in World.LoadWorld.");
                return instructions;
            }

            matcher.Advance(1);
            matcher.MatchStartForward(new CodeMatch(OpCodes.Callvirt, zPackageReadInt));
            if (matcher.IsInvalid)
            {
                VikingWorldsPlugin.Log.LogError("[WorldCompatibility] Failed to locate ZPackage.ReadInt() in World.LoadWorld.");
                return instructions;
            }

            matcher.Advance(1);
            matcher.Insert(new CodeInstruction(OpCodes.Call, decodeMethod));

            return matcher.InstructionEnumeration();
        }

        [HarmonyPatch(typeof(World), nameof(World.LoadWorld), typeof(SaveWithBackups))]
        [HarmonyPostfix]
        private static void World_LoadWorld_Postfix(World? __result)
        {
            if (s_loadingVikingWorld && __result != null && __result.m_dataError != World.SaveDataError.BadVersion)
            {
                MarkAsVikingWorld(__result);
            }
        }

        [HarmonyPatch(typeof(World), nameof(World.LoadWorld), typeof(SaveWithBackups))]
        [HarmonyFinalizer]
        private static void World_LoadWorld_Finalizer()
        {
            s_loadingVikingWorld = false;
        }

        private static int DecodeWorldVersion(int rawVersion)
        {
            if (ModConfig.Enabled.Value && rawVersion >= VikingWorldVersionOffset)
            {
                s_loadingVikingWorld = true;
                return rawVersion - VikingWorldVersionOffset;
            }
            return rawVersion;
        }

        [HarmonyPatch(typeof(World), nameof(World.RemoveWorld), typeof(string), typeof(FileHelpers.FileSource))]
        [HarmonyPostfix]
        private static void World_RemoveWorld_Postfix(string name, FileHelpers.FileSource fileSource)
        {
            WorldMapPersistence.Delete(name, fileSource);
        }

        [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.Delete), typeof(SaveFile))]
        [HarmonyPostfix]
        private static void SaveSystem_Delete_Postfix(SaveFile file, bool __result)
        {
            if (!__result || file == null) return;
            SaveWithBackups? parent = file.ParentSaveWithBackups;
            if (parent == null || parent.ParentSaveCollection.m_dataType != SaveDataType.World) return;

            if (file.IsChunked
                || parent.AllFiles.Length == 0
                || (parent.AllFiles.Length == 1 && parent.AllFiles[0].AllPaths.Length > 0 && parent.AllFiles[0].AllPaths[0].EndsWith(".vwmap", StringComparison.OrdinalIgnoreCase)))
            {
                WorldMapPersistence.Delete(file.Name, file.m_source);
                SaveSystem.InvalidateCache(SaveDataType.World);
            }
        }

        [HarmonyPatch(typeof(FejdStartup), "UpdateWorldList", typeof(bool))]
        [HarmonyPostfix]
        private static void FejdStartup_UpdateWorldList_Postfix(FejdStartup __instance)
        {
            if (!ModConfig.Enabled.Value || __instance == null || s_tmpTextType == null || s_tmpTextProperty == null)
            {
                return;
            }

            List<World>? worlds = s_fejdWorlds(__instance);
            List<GameObject>? elements = s_fejdWorldListElements(__instance);
            if (worlds == null || elements == null) return;

            // Purge any legacy Cloud .vwmap entries that were left behind in SaveSystem
            bool purgedCloudLegacy = false;
            for (int w = 0; w < worlds.Count; w++)
            {
                World? cand = worlds[w];
                if (cand == null) continue;
                if (SaveSystem.TryGetSaveByName(cand.m_name, SaveDataType.World, out SaveWithBackups swb)
                    && swb.AllFiles.Length == 1
                    && swb.AllFiles[0].AllPaths.Length > 0
                    && swb.AllFiles[0].AllPaths[0].EndsWith(".vwmap", StringComparison.OrdinalIgnoreCase))
                {
                    if (SaveSystem.Delete(swb.AllFiles[0]))
                    {
                        purgedCloudLegacy = true;
                        VikingWorldsPlugin.Log.LogInfo($"[WorldMapPersistence] Purged legacy Cloud .vwmap entry '{cand.m_name}'.");
                    }
                }
            }
            if (purgedCloudLegacy)
            {
                SaveSystem.InvalidateCache(SaveDataType.World);
            }

            int count = Math.Min(worlds.Count, elements.Count);
            for (int i = 0; i < count; i++)
            {
                World? world = worlds[i];
                if (world == null || world.m_dataError != World.SaveDataError.None || IsVikingWorld(world))
                {
                    continue;
                }

                GameObject? element = elements[i];
                if (element == null) continue;

                Transform? seedTransform = element.transform.Find("seed");
                if (seedTransform == null) continue;

                Component? seedText = seedTransform.GetComponent(s_tmpTextType);
                if (seedText == null) continue;

                string current = s_tmpTextProperty.GetValue(seedText) as string ?? string.Empty;
                if (!current.Contains("[VANILLA]"))
                {
                    s_tmpTextProperty.SetValue(seedText, current + VanillaBadge);
                }
            }
        }

        [HarmonyPatch(typeof(FejdStartup), nameof(FejdStartup.OnWorldStart))]
        [HarmonyPrefix]
        private static bool FejdStartup_OnWorldStart_Prefix(FejdStartup __instance, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (!ModConfig.Enabled.Value || __instance == null) return true;

            World? world = s_fejdWorld(__instance);
            if (world != null && world.m_dataError == World.SaveDataError.None && !IsVikingWorld(world))
            {
                UnifiedPopup.Push(new WarningPopup(
                    "Incompatible World",
                    "This world was not created with VikingWorlds.\n\nLoading a vanilla world with VikingWorlds enabled would corrupt terrain and bases.\nCreate a new world, or disable VikingWorlds to load this world.",
                    UnifiedPopup.Pop,
                    localizeText: false));
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(FejdStartup), nameof(FejdStartup.OnServerOptionsDone))]
        [HarmonyPrefix]
        private static bool FejdStartup_OnServerOptionsDone_Prefix(FejdStartup __instance, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (!ModConfig.Enabled.Value || __instance == null) return true;

            World? world = s_fejdWorld(__instance);
            if (world != null && world.m_dataError == World.SaveDataError.None && !IsVikingWorld(world))
            {
                s_fejdShowStartGame?.Invoke(__instance, null);
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(World), nameof(World.GetCreateWorld), typeof(string), typeof(FileHelpers.FileSource))]
        [HarmonyPostfix]
        private static void World_GetCreateWorld_Postfix(World? __result)
        {
            if (!ModConfig.Enabled.Value || __result == null || __result.m_menu) return;

            if (__result.m_dataError == World.SaveDataError.None && !IsVikingWorld(__result))
            {
                ZLog.LogError($"[VikingWorlds] Refusing to load existing vanilla world '{__result.m_name}' while VikingWorlds is enabled.");
                if (IsHeadlessServer()) Application.Quit();
            }
        }

        [HarmonyPatch(typeof(ZNet), "Awake")]
        [HarmonyPrefix]
        private static bool ZNet_Awake_Prefix(bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (!ModConfig.Enabled.Value) return true;

            World? hostWorld = ZNet.GetWorldIfIsHost();
            if (hostWorld != null && !hostWorld.m_menu && !IsVikingWorld(hostWorld))
            {
                ZLog.LogError($"[VikingWorlds] Aborting ZNet.Awake before WorldGenerator.Initialize: world '{hostWorld.m_name}' was not created with VikingWorlds.");
                if (IsHeadlessServer()) Application.Quit();
                else SceneManager.LoadScene("start");
                return false;
            }
            return true;
        }
    }
}
