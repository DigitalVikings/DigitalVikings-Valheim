using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL.Features
{
    public static class GridFarmingModule
    {
        private sealed class GridMarker
        {
            public readonly GameObject Root;
            public readonly Renderer DiscRenderer;
            public readonly Renderer PinRenderer;

            public GridMarker(GameObject root, Renderer discRenderer, Renderer pinRenderer)
            {
                Root = root;
                DiscRenderer = discRenderer;
                PinRenderer = pinRenderer;
            }
        }

        private static readonly AccessTools.FieldRef<Player, GameObject?>? PlacementGhostRef =
            CreatePlayerFieldRef<GameObject?>("m_placementGhost");

        private static readonly AccessTools.FieldRef<Player, Player.PlacementStatus>? PlacementStatusRef =
            CreatePlayerFieldRef<Player.PlacementStatus>("m_placementStatus");

        private static readonly AccessTools.FieldRef<Player, PieceTable?>? BuildPiecesRef =
            CreatePlayerFieldRef<PieceTable?>("m_buildPieces");

        private static readonly AccessTools.FieldRef<Player, int>? PlaceRotationRef =
            CreatePlayerFieldRef<int>("m_placeRotation");

        private static readonly AccessTools.FieldRef<Player, float>? PlaceRotationDegreesRef =
            CreatePlayerFieldRef<float>("m_placeRotationDegrees");

        private static readonly AccessTools.FieldRef<Player, int>? PlaceRayMaskRef =
            CreatePlayerFieldRef<int>("m_placeRayMask");

        private static readonly AccessTools.FieldRef<Player, int>? PlaceWaterRayMaskRef =
            CreatePlayerFieldRef<int>("m_placeWaterRayMask");

        private static readonly AccessTools.FieldRef<Player, bool>? NoPlacementCostRef =
            CreatePlayerFieldRef<bool>("m_noPlacementCost");

        private static readonly AccessTools.FieldRef<Humanoid, ItemDrop.ItemData?>? RightItemRef =
            CreateRightItemRef();

        private static readonly Func<Player, float>? GetBuildStaminaDelegate =
            CreateGetBuildStaminaDelegate();

        private static readonly Func<Player, ItemDrop.ItemData, float>? GetPlaceDurabilityDelegate =
            CreateGetPlaceDurabilityDelegate();

        private static readonly Collider[] SpaceOverlapBuffer = new Collider[16];
        private static readonly List<GridMarker> MarkerPool = new List<GridMarker>(25);
        private static readonly List<Vector3> PlacedPositionsBuffer = new List<Vector3>(25);
        private static readonly List<Vector3> PendingSlotPositions = new List<Vector3>(25);

        private static int _spaceMask;
        private static int _waterLayer = -1;
        private static bool? _incompatibleModLoaded;
        private static bool _loggedYield;
        private static bool _isPlacingGrid;
        private static Quaternion _pendingGridRotation = Quaternion.identity;

        private static Material? _validMaterial;
        private static Material? _invalidMaterial;

        private static AccessTools.FieldRef<Player, T>? CreatePlayerFieldRef<T>(string fieldName)
        {
            FieldInfo? f = AccessTools.Field(typeof(Player), fieldName);
            return f != null ? AccessTools.FieldRefAccess<Player, T>(fieldName) : null;
        }

        private static AccessTools.FieldRef<Humanoid, ItemDrop.ItemData?>? CreateRightItemRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(Humanoid), "m_rightItem");
            return f != null ? AccessTools.FieldRefAccess<Humanoid, ItemDrop.ItemData?>("m_rightItem") : null;
        }

        private static Func<Player, float>? CreateGetBuildStaminaDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(Player), "GetBuildStamina");
            return m != null ? (Func<Player, float>)Delegate.CreateDelegate(typeof(Func<Player, float>), m) : null;
        }

        private static Func<Player, ItemDrop.ItemData, float>? CreateGetPlaceDurabilityDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(Player), "GetPlaceDurability", new[] { typeof(ItemDrop.ItemData) });
            return m != null ? (Func<Player, ItemDrop.ItemData, float>)Delegate.CreateDelegate(typeof(Func<Player, ItemDrop.ItemData, float>), m) : null;
        }

        public static bool IsIncompatibleFarmingModLoaded()
        {
            if (_incompatibleModLoaded.HasValue)
            {
                return _incompatibleModLoaded.Value;
            }

            foreach (string key in Chainloader.PluginInfos.Keys)
            {
                if (key.IndexOf("PlantEasily", StringComparison.OrdinalIgnoreCase) >= 0
                    || key.IndexOf("MassFarming", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _incompatibleModLoaded = true;
                    if (!_loggedYield)
                    {
                        _loggedYield = true;
                        VikingQoLPlugin.Log.LogInfo($"[VikingQoL] Detected external farming mod '{key}'; yielding GridFarming hooks.");
                    }
                    return true;
                }
            }

            _incompatibleModLoaded = false;
            return false;
        }

        private static bool IsGridModifierHeld()
        {
            return ModConfig.IsShortcutHeld(ModConfig.GridFarmingShortcut.Value, ModConfig.GridFarmingRequireModifier.Value);
        }

        private static void EnsureMasks()
        {
            if (_spaceMask == 0)
            {
                _spaceMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "piece_nonsolid");
            }

            if (_waterLayer < 0)
            {
                _waterLayer = LayerMask.NameToLayer("Water");
            }
        }

        private static Material GetMarkerMaterial(bool valid)
        {
            if (valid && _validMaterial != null)
            {
                return _validMaterial;
            }

            if (!valid && _invalidMaterial != null)
            {
                return _invalidMaterial;
            }

            Shader? shader = Shader.Find("Sprites/Default")
                ?? Shader.Find("Unlit/Color")
                ?? Shader.Find("Standard");

            var mat = new Material(shader)
            {
                color = valid ? new Color(0.22f, 0.92f, 0.36f, 0.55f) : new Color(0.95f, 0.25f, 0.22f, 0.55f),
                hideFlags = HideFlags.HideAndDontSave
            };

            if (valid)
            {
                _validMaterial = mat;
            }
            else
            {
                _invalidMaterial = mat;
            }

            return mat;
        }

        private static GridMarker GetOrCreateMarker(int index)
        {
            while (MarkerPool.Count <= index)
            {
                var root = new GameObject($"VQoL_GridPlantMarker_{MarkerPool.Count}");
                root.hideFlags = HideFlags.HideAndDontSave;

                GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Collider? discCol = disc.GetComponent<Collider>();
                if (discCol != null)
                {
                    UnityEngine.Object.Destroy(discCol);
                }
                disc.transform.SetParent(root.transform, worldPositionStays: false);
                disc.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                disc.transform.localScale = new Vector3(0.45f, 0.015f, 0.45f);

                Renderer discRenderer = disc.GetComponent<Renderer>();
                discRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                discRenderer.receiveShadows = false;

                GameObject pin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Collider? pinCol = pin.GetComponent<Collider>();
                if (pinCol != null)
                {
                    UnityEngine.Object.Destroy(pinCol);
                }
                pin.transform.SetParent(root.transform, worldPositionStays: false);
                pin.transform.localPosition = new Vector3(0f, 0.22f, 0f);
                pin.transform.localScale = new Vector3(0.06f, 0.2f, 0.06f);

                Renderer pinRenderer = pin.GetComponent<Renderer>();
                pinRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pinRenderer.receiveShadows = false;

                root.SetActive(false);
                MarkerPool.Add(new GridMarker(root, discRenderer, pinRenderer));
            }

            return MarkerPool[index];
        }

        private static void HideUnusedMarkers(int startIndex)
        {
            for (int i = startIndex; i < MarkerPool.Count; i++)
            {
                if (MarkerPool[i].Root != null && MarkerPool[i].Root.activeSelf)
                {
                    MarkerPool[i].Root.SetActive(false);
                }
            }
        }

        public static void ClearGhosts()
        {
            for (int i = MarkerPool.Count - 1; i >= 0; i--)
            {
                if (MarkerPool[i].Root != null)
                {
                    UnityEngine.Object.Destroy(MarkerPool[i].Root);
                }
            }
            MarkerPool.Clear();
            PlacedPositionsBuffer.Clear();
        }

        private static bool TryGetPlantContext(
            Player player,
            out Piece? piece,
            out Plant? plant,
            out ItemDrop.ItemData? tool,
            out GameObject? ghost)
        {
            piece = null;
            plant = null;
            tool = null;
            ghost = null;

            if (player == null || player != Player.m_localPlayer || !player.InPlaceMode() || player.IsDead())
            {
                return false;
            }

            if (PlacementGhostRef == null || BuildPiecesRef == null)
            {
                return false;
            }

            ghost = PlacementGhostRef(player);
            if (ghost == null || !ghost.activeInHierarchy)
            {
                return false;
            }

            tool = RightItemRef != null ? RightItemRef(player) : player.GetCurrentWeapon();
            if (tool == null)
            {
                return false;
            }

            PieceTable? table = BuildPiecesRef(player);
            if (table == null)
            {
                return false;
            }

            piece = table.GetSelectedPiece();
            if (piece == null || piece.m_repairPiece || piece.m_removePiece)
            {
                return false;
            }

            plant = piece.GetComponent<Plant>();
            return plant != null;
        }

        private static Quaternion GetGridRotation(GameObject ghost)
        {
            return Quaternion.Euler(0f, ghost.transform.eulerAngles.y, 0f);
        }

        private static bool TryResolvePlantSlot(
            Player player,
            Piece piece,
            Plant plant,
            GameObject ghost,
            Vector3 targetXZ,
            out Vector3 slotPos)
        {
            slotPos = targetXZ;
            EnsureMasks();

            int rayMask = PlaceRayMaskRef != null ? PlaceRayMaskRef(player) : LayerMask.GetMask("terrain", "Default", "static_solid", "piece");
            Vector3 rayOrigin = new Vector3(targetXZ.x, targetXZ.y + 4f, targetXZ.z);

            if (!Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 12f, rayMask))
            {
                return false;
            }

            if (hit.collider == null || hit.collider.attachedRigidbody != null)
            {
                return false;
            }

            slotPos = hit.point;

            if (piece.m_noInWater && PlaceWaterRayMaskRef != null)
            {
                int waterMask = PlaceWaterRayMaskRef(player);
                if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit waterHit, 12f, waterMask)
                    && waterHit.collider != null
                    && waterHit.collider.gameObject.layer == _waterLayer
                    && waterHit.point.y >= slotPos.y - 0.05f)
                {
                    return false;
                }
            }

            Heightmap? hmap = hit.collider.GetComponent<Heightmap>();
            if (piece.m_groundOnly && hmap == null)
            {
                return false;
            }

            if (piece.m_cultivatedGroundOnly && (hmap == null || !hmap.IsCultivated(slotPos)))
            {
                return false;
            }

            if (piece.m_vegetationGroundOnly)
            {
                if (hmap == null)
                {
                    return false;
                }

                Heightmap.Biome vegBiome = hmap.GetBiome(slotPos);
                float mask = hmap.GetVegetationMask(slotPos);
                bool validDirt = vegBiome == Heightmap.Biome.AshLands ? mask <= 0.1f : mask >= 0.25f;
                if (!validDirt)
                {
                    return false;
                }
            }

            if (piece.m_notOnTiltingSurface && hit.normal.y < 0.8f)
            {
                return false;
            }

            Heightmap.Biome biome = hmap != null ? hmap.GetBiome(slotPos) : Heightmap.FindBiome(slotPos);
            if (piece.m_onlyInBiome != 0 && (biome & piece.m_onlyInBiome) == 0)
            {
                return false;
            }

            if (plant.m_biome != 0 && (biome & plant.m_biome) == 0)
            {
                return false;
            }

            if (Location.IsInsideNoBuildLocation(slotPos))
            {
                return false;
            }

            if (!PrivateArea.CheckAccess(slotPos, 0f, false))
            {
                return false;
            }

            if (!piece.m_allowedInDungeons && player.InInterior())
            {
                return false;
            }

            float checkRadius = Mathf.Max(0.15f, plant.m_growRadius);
            int overlapCount = Physics.OverlapSphereNonAlloc(slotPos, checkRadius, SpaceOverlapBuffer, _spaceMask);
            for (int i = 0; i < overlapCount; i++)
            {
                Collider col = SpaceOverlapBuffer[i];
                if (col == null || col.transform.IsChildOf(ghost.transform))
                {
                    continue;
                }

                if (!col.isTrigger || col.GetComponentInParent<Plant>() != null)
                {
                    return false;
                }
            }

            float minDistSq = checkRadius * checkRadius;
            for (int i = 0; i < PlacedPositionsBuffer.Count; i++)
            {
                if ((PlacedPositionsBuffer[i] - slotPos).sqrMagnitude < minDistSq)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool HasResourcesForExtraCount(Player player, Piece piece, int requiredMultiplier, bool freeBuild)
        {
            if (freeBuild)
            {
                return true;
            }

            Inventory? inv = player.GetInventory();
            if (inv == null)
            {
                return false;
            }

            Piece.Requirement[] resources = piece.m_resources;
            for (int i = 0; i < resources.Length; i++)
            {
                Piece.Requirement req = resources[i];
                if (req.m_resItem == null || req.m_amount <= 0)
                {
                    continue;
                }

                int needed = req.m_amount * requiredMultiplier;
                if (inv.CountItems(req.m_resItem.m_itemData.m_shared.m_name) < needed)
                {
                    return false;
                }
            }

            return true;
        }

        [HarmonyPatch(typeof(Player), "UpdatePlacementGhost")]
        internal static class PlayerUpdatePlacementGhostPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Player __instance)
            {
                if (!IsGridModifierHeld() || !TryGetPlantContext(__instance, out Piece? piece, out Plant? plant, out ItemDrop.ItemData? tool, out GameObject? ghost))
                {
                    HideUnusedMarkers(0);
                    return;
                }

                if (piece == null || plant == null || tool == null || ghost == null)
                {
                    HideUnusedMarkers(0);
                    return;
                }

                FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.GridFarming, __instance, ghost.transform.position);
                if (!allowance.Allowed)
                {
                    HideUnusedMarkers(0);
                    return;
                }

                int cols = Mathf.Clamp(ModConfig.GridColumns.Value, 1, 5);
                int rows = Mathf.Clamp(ModConfig.GridRows.Value, 1, 5);
                if (cols <= 1 && rows <= 1)
                {
                    HideUnusedMarkers(0);
                    return;
                }

                Quaternion rot = GetGridRotation(ghost);
                Vector3 right = rot * Vector3.right;
                Vector3 forward = rot * Vector3.forward;
                float spacing = Mathf.Max(0.25f, plant.m_growRadius * 2f) * Mathf.Max(1.0f, ModConfig.GridSpacingMultiplier.Value);

                int centerCol = cols / 2;
                int centerRow = rows / 2;
                Vector3 centerPos = ghost.transform.position;

                PlacedPositionsBuffer.Clear();
                if (PlacementStatusRef != null && PlacementStatusRef(__instance) == Player.PlacementStatus.Valid)
                {
                    PlacedPositionsBuffer.Add(centerPos);
                }

                int markerIdx = 0;

                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        if (c == centerCol && r == centerRow)
                        {
                            continue;
                        }

                        Vector3 target = centerPos
                            + right * ((c - centerCol) * spacing)
                            + forward * ((r - centerRow) * spacing);

                        bool validTerrain = TryResolvePlantSlot(__instance, piece, plant, ghost, target, out Vector3 slotPos);
                        if (validTerrain)
                        {
                            PlacedPositionsBuffer.Add(slotPos);
                        }

                        GridMarker marker = GetOrCreateMarker(markerIdx++);
                        marker.Root.transform.position = validTerrain ? slotPos : target;
                        marker.Root.transform.rotation = rot;

                        float radiusScale = Mathf.Clamp(plant.m_growRadius * 0.65f, 0.22f, 0.9f);
                        marker.DiscRenderer.transform.localScale = new Vector3(radiusScale, 0.015f, radiusScale);

                        Material mat = GetMarkerMaterial(validTerrain);
                        marker.DiscRenderer.sharedMaterial = mat;
                        marker.PinRenderer.sharedMaterial = mat;

                        if (!marker.Root.activeSelf)
                        {
                            marker.Root.SetActive(true);
                        }
                    }
                }

                PlacedPositionsBuffer.Clear();
                HideUnusedMarkers(markerIdx);
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.TryPlacePiece))]
        internal static class PlayerTryPlacePiecePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Player __instance, Piece piece, bool __runOriginal, ref bool __result)
            {
                PendingSlotPositions.Clear();
                if (!__runOriginal || _isPlacingGrid || !IsGridModifierHeld())
                {
                    return true;
                }

                if (!TryGetPlantContext(__instance, out Piece? selectedPiece, out Plant? plant, out ItemDrop.ItemData? tool, out GameObject? ghost))
                {
                    return true;
                }

                if (selectedPiece == null || plant == null || tool == null || ghost == null || selectedPiece != piece)
                {
                    return true;
                }

                FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.GridFarming, __instance, ghost.transform.position);
                if (!allowance.Allowed)
                {
                    return true;
                }

                int cols = Mathf.Clamp(ModConfig.GridColumns.Value, 1, 5);
                int rows = Mathf.Clamp(ModConfig.GridRows.Value, 1, 5);
                if (cols <= 1 && rows <= 1)
                {
                    return true;
                }

                if (PlacementStatusRef != null && PlacementStatusRef(__instance) != Player.PlacementStatus.Valid)
                {
                    return true;
                }

                Quaternion rot = GetGridRotation(ghost);
                Vector3 right = rot * Vector3.right;
                Vector3 forward = rot * Vector3.forward;
                float spacing = Mathf.Max(0.25f, plant.m_growRadius * 2f) * Mathf.Max(1.0f, ModConfig.GridSpacingMultiplier.Value);

                int centerCol = cols / 2;
                int centerRow = rows / 2;
                Vector3 centerPos = ghost.transform.position;

                PlacedPositionsBuffer.Clear();
                PlacedPositionsBuffer.Add(centerPos);

                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        if (c == centerCol && r == centerRow)
                        {
                            continue;
                        }

                        Vector3 target = centerPos
                            + right * ((c - centerCol) * spacing)
                            + forward * ((r - centerRow) * spacing);

                        if (!TryResolvePlantSlot(__instance, piece, plant, ghost, target, out Vector3 slotPos))
                        {
                            PlacedPositionsBuffer.Clear();
                            PendingSlotPositions.Clear();
                            __instance.Message(MessageHud.MessageType.Center, "Not enough space for full planting grid");
                            __result = false;
                            return false;
                        }

                        PlacedPositionsBuffer.Add(slotPos);
                        PendingSlotPositions.Add(slotPos);
                    }
                }

                PlacedPositionsBuffer.Clear();

                int totalPlants = PendingSlotPositions.Count + 1;
                bool freeBuild = (NoPlacementCostRef != null && NoPlacementCostRef(__instance))
                    || (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(piece.FreeBuildKey()));

                if (!HasResourcesForExtraCount(__instance, piece, totalPlants, freeBuild))
                {
                    PendingSlotPositions.Clear();
                    __instance.Message(MessageHud.MessageType.Center, "$msg_missingrequirement");
                    __result = false;
                    return false;
                }

                float staminaPerCrop = GetBuildStaminaDelegate != null
                    ? GetBuildStaminaDelegate(__instance)
                    : tool.m_shared.m_attack.m_attackStamina;
                if (staminaPerCrop > 0f && !__instance.HaveStamina(staminaPerCrop * totalPlants))
                {
                    PendingSlotPositions.Clear();
                    __instance.Message(MessageHud.MessageType.Center, "$msg_nostamina");
                    Hud.instance?.StaminaBarEmptyFlash();
                    __result = false;
                    return false;
                }

                float durabilityPerCrop = tool.m_shared.m_useDurability
                    ? (GetPlaceDurabilityDelegate != null ? GetPlaceDurabilityDelegate(__instance, tool) : tool.m_shared.m_useDurabilityDrain) * Game.m_durabilityRate
                    : 0f;
                if (durabilityPerCrop > 0f && tool.m_durability < durabilityPerCrop * totalPlants)
                {
                    PendingSlotPositions.Clear();
                    __instance.Message(MessageHud.MessageType.Center, "Not enough tool durability for full planting grid");
                    __result = false;
                    return false;
                }

                _pendingGridRotation = rot;
                return true;
            }

            [HarmonyPostfix]
            private static void Postfix(Player __instance, Piece piece, ref bool __result)
            {
                if (!__result || _isPlacingGrid || PendingSlotPositions.Count == 0)
                {
                    PendingSlotPositions.Clear();
                    return;
                }

                if (!TryGetPlantContext(__instance, out Piece? selectedPiece, out Plant? plant, out ItemDrop.ItemData? tool, out GameObject? ghost)
                    || selectedPiece == null || plant == null || tool == null || ghost == null || selectedPiece != piece)
                {
                    PendingSlotPositions.Clear();
                    return;
                }

                bool freeBuild = (NoPlacementCostRef != null && NoPlacementCostRef(__instance))
                    || (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(piece.FreeBuildKey()));
                bool cheated = !freeBuild && __instance.GetInventory() != null && __instance.GetInventory().ItemCheated(piece.m_resources);
                if (NoPlacementCostRef != null && NoPlacementCostRef(__instance) && !PlayerProfile.s_bypassCheatChecks)
                {
                    cheated = true;
                }

                float staminaPerCrop = GetBuildStaminaDelegate != null
                    ? GetBuildStaminaDelegate(__instance)
                    : tool.m_shared.m_attack.m_attackStamina;
                float durabilityPerCrop = tool.m_shared.m_useDurability
                    ? (GetPlaceDurabilityDelegate != null ? GetPlaceDurabilityDelegate(__instance, tool) : tool.m_shared.m_useDurabilityDrain) * Game.m_durabilityRate
                    : 0f;

                PieceTable? buildPieces = BuildPiecesRef != null ? BuildPiecesRef(__instance) : null;
                Skills.SkillType buildSkill = buildPieces != null ? buildPieces.m_skill : Skills.SkillType.None;

                _isPlacingGrid = true;
                try
                {
                    for (int i = 0; i < PendingSlotPositions.Count; i++)
                    {
                        __instance.PlacePiece(piece, PendingSlotPositions[i], _pendingGridRotation, doAttack: false, cheated);

                        if (!freeBuild)
                        {
                            __instance.ConsumeResources(piece.m_resources, 0);
                        }

                        if (staminaPerCrop > 0f)
                        {
                            __instance.UseStamina(staminaPerCrop);
                        }

                        if (durabilityPerCrop > 0f)
                        {
                            tool.m_durability = Mathf.Max(0f, tool.m_durability - durabilityPerCrop);
                        }

                        if (buildSkill != Skills.SkillType.None)
                        {
                            if (buildSkill == Skills.SkillType.Crafting)
                            {
                                Game.instance.IncrementPlayerStat(PlayerStatType.BuiltPieces, 1f, cheated);
                            }
                            __instance.RaiseSkill(buildSkill);
                        }
                    }
                }
                finally
                {
                    _isPlacingGrid = false;
                    PendingSlotPositions.Clear();
                }
            }
        }
    }
}
