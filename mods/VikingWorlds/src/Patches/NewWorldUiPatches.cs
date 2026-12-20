using System;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;
using VikingWorlds.Configuration;
using VikingWorlds.Persistence;
using VikingWorlds.UI;
using VikingWorlds.WorldGen;

namespace VikingWorlds.Patches
{
    /// <summary>
    /// Integrates the minimal <c>Advanced Setup</c> toggle into <c>New World</c> and the
    /// manual <c>Open UI / Close UI</c> Studio button into <c>Select World</c>.
    /// </summary>
    [HarmonyPatch]
    public static class NewWorldUiPatches
    {
        private static readonly AccessTools.FieldRef<FejdStartup, GameObject> s_createWorldPanel =
            AccessTools.FieldRefAccess<FejdStartup, GameObject>("m_createWorldPanel");

        private static readonly AccessTools.FieldRef<FejdStartup, GameObject> s_startGamePanel =
            AccessTools.FieldRefAccess<FejdStartup, GameObject>("m_startGamePanel");

        private static readonly AccessTools.FieldRef<FejdStartup, World?> s_fejdWorld =
            AccessTools.FieldRefAccess<FejdStartup, World?>("m_world");

        private static Toggle? s_advancedSetupToggle;
        private static Text? s_openUiButtonText;
        private static float s_lastStudioEnterTime = -10f;

        [HarmonyPatch(typeof(FejdStartup), "Awake")]
        [HarmonyPostfix]
        private static void FejdStartup_Awake_Postfix(FejdStartup __instance)
        {
            if (!ModConfig.Enabled.Value || __instance == null) return;

            try
            {
                SetupNewWorldToggle(__instance);
                SetupStudioPanelAndButton(__instance);
            }
            catch (Exception ex)
            {
                VikingWorldsPlugin.Log.LogError($"[NewWorldUi] Failed to inject FejdStartup UI: {ex}");
            }
        }

        private static void SetupNewWorldToggle(FejdStartup fejd)
        {
            GameObject createPanel = s_createWorldPanel(fejd);
            if (createPanel == null || createPanel.transform.Find("VikingWorlds_AdvancedSetup") != null) return;

            Font font = GUIManager.Instance.AveriaSerifBold ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            // Hide any oversized vanilla wood background frame inside m_createWorldPanel
            // (excluding InputFields and Buttons) and replace with a clean 520x340 Jötunn wood panel.
            Image[] images = createPanel.GetComponentsInChildren<Image>(includeInactive: true);
            for (int i = 0; i < images.Length; i++)
            {
                Image img = images[i];
                if (img == null) continue;
                if (img.GetComponent<Button>() != null || img.GetComponent<InputField>() != null || img.GetComponent<TMPro.TMP_InputField>() != null)
                {
                    continue;
                }
                RectTransform? imgRt = img.GetComponent<RectTransform>();
                if (imgRt != null && imgRt.rect.width >= 260f && imgRt.rect.height >= 160f)
                {
                    img.enabled = false;
                }
            }

            GameObject woodBg = GUIManager.Instance.CreateWoodpanel(
                createPanel.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                width: 520f,
                height: 340f,
                draggable: false);
            woodBg.name = "VikingWorlds_CreateWorldBg";
            woodBg.transform.SetAsFirstSibling();

            // Shift upper content slightly up (+24 px) and place bottom buttons cleanly at y = -122 inside [-170, +170]
            for (int i = 0; i < createPanel.transform.childCount; i++)
            {
                Transform child = createPanel.transform.GetChild(i);
                if (child == woodBg.transform) continue;

                RectTransform? cRt = child as RectTransform;
                if (cRt == null) continue;

                bool hasButton = child.GetComponent<Button>() != null;
                if (hasButton && cRt.anchoredPosition.y < -35f)
                {
                    cRt.anchoredPosition = new Vector2(cRt.anchoredPosition.x, -122f);
                }
                else
                {
                    cRt.anchoredPosition += new Vector2(0f, 24f);
                }
            }

            // Compute exact local Y of Seed input and bottom Cancel/Done buttons in createPanel space
            // regardless of their anchors/pivots/nested parents.
            float seedLocalY = 20f;
            TMPro.TMP_InputField[] inputs = createPanel.GetComponentsInChildren<TMPro.TMP_InputField>(includeInactive: true);
            for (int i = 0; i < inputs.Length; i++)
            {
                Vector3 localPos = createPanel.transform.InverseTransformPoint(inputs[i].transform.position);
                if (localPos.y < seedLocalY)
                {
                    seedLocalY = localPos.y;
                }
            }

            float buttonLocalY = -122f;
            Button[] buttons = createPanel.GetComponentsInChildren<Button>(includeInactive: true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Vector3 localPos = createPanel.transform.InverseTransformPoint(buttons[i].transform.position);
                if (localPos.y < -20f && localPos.y > buttonLocalY)
                {
                    buttonLocalY = localPos.y;
                }
            }

            float toggleY = (seedLocalY + buttonLocalY) * 0.5f + 4f;

            var row = new GameObject("VikingWorlds_AdvancedSetup", typeof(RectTransform));
            row.transform.SetParent(createPanel.transform, false);
            var rt = row.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(280f, 28f);
            rt.anchoredPosition = new Vector2(0f, toggleY);

            GameObject toggleGo = GUIManager.Instance.CreateToggle(row.transform, 24f, 24f);
            toggleGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(-115f, 0f);
            s_advancedSetupToggle = toggleGo.GetComponent<Toggle>();
            s_advancedSetupToggle.isOn = false;

            GameObject labelGo = GUIManager.Instance.CreateText(
                "Advanced Setup (Studio)",
                row.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(18f, 0f),
                font,
                14,
                Color.white,
                outline: true,
                Color.black,
                225f,
                26f,
                addContentSizeFitter: false);
            labelGo.GetComponent<Text>().alignment = TextAnchor.MiddleLeft;
        }

        private static void SetupStudioPanelAndButton(FejdStartup fejd)
        {
            GameObject startPanel = s_startGamePanel(fejd);
            if (startPanel == null || startPanel.transform.Find("VikingWorlds_OpenStudioBtn") != null) return;

            WorldGenStudioPanel studio = WorldGenStudioPanel.GetOrCreate(startPanel.transform);

            // Anchor Open UI / Close UI cleanly in the top-right header area of m_startGamePanel
            // so it never overlaps WorldList, Server Password, New, Start, or Back.
            GameObject btnGo = GUIManager.Instance.CreateButton(
                "Open UI",
                startPanel.transform,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-105f, -36f),
                145f,
                34f);
            btnGo.name = "VikingWorlds_OpenStudioBtn";
            s_openUiButtonText = btnGo.GetComponentInChildren<Text>();

            btnGo.GetComponent<Button>().onClick.AddListener(() =>
            {
                bool next = !studio.IsOpen;
                studio.SetOpen(next, s_fejdWorld(fejd));
                if (s_openUiButtonText != null)
                {
                    s_openUiButtonText.text = next ? "Close UI" : "Open UI";
                }
            });
        }

        [HarmonyPatch(typeof(FejdStartup), "UpdateKeyboard")]
        [HarmonyPrefix]
        private static bool FejdStartup_UpdateKeyboard_Prefix(bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (ModConfig.Enabled.Value && WorldGenStudioPanel.Instance != null && WorldGenStudioPanel.Instance.IsOpen)
            {
                if (ZInput.GetKeyDown(KeyCode.Return) || ZInput.GetKeyDown(KeyCode.KeypadEnter) ||
                    ZInput.GetKey(KeyCode.Return) || ZInput.GetKey(KeyCode.KeypadEnter))
                {
                    s_lastStudioEnterTime = Time.unscaledTime;
                }
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(UIGamePad), nameof(UIGamePad.ButtonPressed))]
        [HarmonyPrefix]
        private static bool UIGamePad_ButtonPressed_Prefix(ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (ModConfig.Enabled.Value && WorldGenStudioPanel.Instance != null && WorldGenStudioPanel.Instance.IsOpen)
            {
                __result = false;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(FejdStartup), nameof(FejdStartup.OnWorldStart))]
        [HarmonyPrefix]
        private static bool FejdStartup_OnWorldStart_Prefix(bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (ModConfig.Enabled.Value && WorldGenStudioPanel.Instance != null && WorldGenStudioPanel.Instance.IsOpen)
            {
                if (Time.unscaledTime - s_lastStudioEnterTime < 0.35f ||
                    ZInput.GetKeyDown(KeyCode.Return) || ZInput.GetKeyDown(KeyCode.KeypadEnter) ||
                    ZInput.GetKey(KeyCode.Return) || ZInput.GetKey(KeyCode.KeypadEnter))
                {
                    return false;
                }
            }
            return true;
        }

        [HarmonyPatch(typeof(FejdStartup), nameof(FejdStartup.OnWorldNew))]
        [HarmonyPostfix]
        private static void FejdStartup_OnWorldNew_Postfix()
        {
            if (s_advancedSetupToggle != null)
            {
                s_advancedSetupToggle.isOn = false;
            }
        }

        [HarmonyPatch(typeof(FejdStartup), nameof(FejdStartup.OnNewWorldDone))]
        [HarmonyPostfix]
        private static void FejdStartup_OnNewWorldDone_Postfix(FejdStartup __instance)
        {
            if (!ModConfig.Enabled.Value || __instance == null) return;

            World? world = s_fejdWorld(__instance);
            if (world == null || world.m_menu || !WorldCompatibilityPatches.IsVikingWorld(world)) return;

            if (WorldProjectStorage.ProjectExists(world.m_name)) return;

            bool advanced = s_advancedSetupToggle != null && s_advancedSetupToggle.isOn;
            if (advanced)
            {
                WorldProjectStorage.SaveProjectMetadata(world.m_name, world.m_seed, 0, WorldMapConfig.CreateDefault());
                VikingWorldsPlugin.Log.LogInfo($"[NewWorldUi] Initialized Stage 0 Studio project for '{world.m_name}'.");
            }
            else
            {
                var timings = new WorldGenTimings();
                WorldMapData map = WorldMapGenerator.Generate(world.m_seed, WorldMapConfig.CreateDefault(), timings);
                WorldProjectStorage.SaveFullProject(world.m_name, map);
                VikingWorldsPlugin.Log.LogInfo($"[NewWorldUi] Auto-generated full project (Stages 1..{map.CompletedStageIndex}) for '{world.m_name}' in {timings.TotalMs:F1} ms.");
            }
        }

        [HarmonyPatch(typeof(FejdStartup), "UpdateWorldList", typeof(bool))]
        [HarmonyPostfix]
        private static void FejdStartup_UpdateWorldList_Postfix(FejdStartup __instance)
        {
            if (!ModConfig.Enabled.Value || __instance == null) return;
            WorldGenStudioPanel? studio = WorldGenStudioPanel.Instance;
            if (studio != null && studio.IsOpen)
            {
                studio.RefreshForWorld(s_fejdWorld(__instance));
            }
        }
    }
}
