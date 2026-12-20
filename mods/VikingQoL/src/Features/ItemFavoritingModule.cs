using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL.Features
{
    public static class ItemFavoritingModule
    {
        public const string FavoritesCustomDataKey = "VikingQoL_Favorites";
        private const string IndicatorChildName = "VQoL_FavoriteMark";

        private static readonly AccessTools.FieldRef<InventoryGui, GameObject?> DragGoRef =
            AccessTools.FieldRefAccess<InventoryGui, GameObject?>("m_dragGo");

        private static readonly AccessTools.FieldRef<InventoryGrid, List<InventoryElement>> GridElementsRef =
            AccessTools.FieldRefAccess<InventoryGrid, List<InventoryElement>>("m_elements");

        private static Player? _cachedPlayer;
        private static string? _cachedRaw;
        private static readonly HashSet<Vector2i> CachedFavorites = new HashSet<Vector2i>();
        private static Sprite? _favoriteSprite;

        public static bool IsSlotFavorited(Player? player, Vector2i pos)
        {
            if (player == null || !player)
            {
                return false;
            }

            if (!FeatureGate.Evaluate(QoLFeature.ItemFavoriting, player, player.transform.position).Allowed)
            {
                return false;
            }

            EnsureCache(player);
            return CachedFavorites.Contains(pos);
        }

        public static void ToggleSlotFavorite(Player player, Vector2i pos)
        {
            if (player == null || !player || pos.x < 0 || pos.y < 0)
            {
                return;
            }

            EnsureCache(player);
            if (!CachedFavorites.Add(pos))
            {
                CachedFavorites.Remove(pos);
            }

            SaveCacheToPlayer(player);
        }

        public static void ClearIndicators()
        {
            _cachedPlayer = null;
            _cachedRaw = null;
            CachedFavorites.Clear();

            if (InventoryGui.instance == null || InventoryGui.instance.m_playerGrid == null)
            {
                return;
            }

            List<InventoryElement>? elements = GridElementsRef(InventoryGui.instance.m_playerGrid);
            if (elements == null)
            {
                return;
            }

            for (int i = 0; i < elements.Count; i++)
            {
                InventoryElement element = elements[i];
                if (element == null)
                {
                    continue;
                }

                Transform? mark = element.transform.Find(IndicatorChildName);
                if (mark != null)
                {
                    UnityEngine.Object.Destroy(mark.gameObject);
                }
            }
        }

        private static void EnsureCache(Player player)
        {
            string raw = string.Empty;
            if (player.m_customData != null && player.m_customData.TryGetValue(FavoritesCustomDataKey, out string? stored))
            {
                raw = stored ?? string.Empty;
            }

            if (ReferenceEquals(player, _cachedPlayer) && string.Equals(raw, _cachedRaw, StringComparison.Ordinal))
            {
                return;
            }

            _cachedPlayer = player;
            _cachedRaw = raw;
            CachedFavorites.Clear();

            if (string.IsNullOrEmpty(raw))
            {
                return;
            }

            string[] tokens = raw.Split(';');
            for (int i = 0; i < tokens.Length; i++)
            {
                string token = tokens[i];
                if (string.IsNullOrEmpty(token))
                {
                    continue;
                }

                int comma = token.IndexOf(',');
                if (comma <= 0 || comma >= token.Length - 1)
                {
                    continue;
                }

                if (int.TryParse(token.Substring(0, comma), out int x)
                    && int.TryParse(token.Substring(comma + 1), out int y))
                {
                    CachedFavorites.Add(new Vector2i(x, y));
                }
            }
        }

        private static void SaveCacheToPlayer(Player player)
        {
            if (player.m_customData == null)
            {
                return;
            }

            var sb = new StringBuilder(CachedFavorites.Count * 6);
            bool first = true;
            foreach (Vector2i pos in CachedFavorites)
            {
                if (!first)
                {
                    sb.Append(';');
                }
                first = false;
                sb.Append(pos.x).Append(',').Append(pos.y);
            }

            string serialized = sb.ToString();
            player.m_customData[FavoritesCustomDataKey] = serialized;
            _cachedPlayer = player;
            _cachedRaw = serialized;
        }

        private static bool IsFavoriteModifierHeld()
        {
            return ModConfig.IsFavoriteShortcutHeld(ModConfig.FavoriteSlotShortcut.Value);
        }

        private static Sprite GetOrCreateFavoriteSprite()
        {
            if (_favoriteSprite != null)
            {
                return _favoriteSprite;
            }

            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "VQoL_FavoriteFrameTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color32[size * size];
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 white = new Color32(255, 255, 255, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isBorder = x < 2 || x >= size - 2 || y < 2 || y >= size - 2;
                    // Small diamond/star pip in top-right corner
                    int dx = Math.Abs(x - (size - 6));
                    int dy = Math.Abs(y - (size - 6));
                    bool isStar = dx + dy <= 2;
                    pixels[y * size + x] = (isBorder || isStar) ? white : clear;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);

            _favoriteSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            _favoriteSprite.hideFlags = HideFlags.HideAndDontSave;
            return _favoriteSprite;
        }

        [HarmonyPatch(typeof(InventoryGui), "OnSelectedItem")]
        internal static class InventoryGuiOnSelectedItemPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(
                InventoryGui __instance,
                InventoryGrid grid,
                Vector2i pos,
                bool __runOriginal)
            {
                if (!__runOriginal)
                {
                    return false;
                }

                Player? localPlayer = Player.m_localPlayer;
                if (localPlayer == null || grid == null || grid != __instance.m_playerGrid || DragGoRef(__instance) != null)
                {
                    return true;
                }

                if (!IsFavoriteModifierHeld())
                {
                    return true;
                }

                if (!FeatureGate.Evaluate(QoLFeature.ItemFavoriting, localPlayer, localPlayer.transform.position).Allowed)
                {
                    return true;
                }

                ToggleSlotFavorite(localPlayer, pos);
                return false;
            }
        }

        [HarmonyPatch(typeof(InventoryGrid), "UpdateGui")]
        internal static class InventoryGridUpdateGuiPatch
        {
            [HarmonyPostfix]
            private static void Postfix(InventoryGrid __instance, Player player)
            {
                if (player == null || player != Player.m_localPlayer || InventoryGui.instance == null || __instance != InventoryGui.instance.m_playerGrid)
                {
                    return;
                }

                bool allowed = FeatureGate.Evaluate(QoLFeature.ItemFavoriting, player, player.transform.position).Allowed;
                if (allowed)
                {
                    EnsureCache(player);
                }

                List<InventoryElement>? elements = GridElementsRef(__instance);
                if (elements == null || elements.Count == 0)
                {
                    return;
                }

                Color tint = ModConfig.FavoriteBorderColor.Value;

                for (int i = 0; i < elements.Count; i++)
                {
                    InventoryElement element = elements[i];
                    if (element == null)
                    {
                        continue;
                    }

                    bool isFav = allowed && CachedFavorites.Contains(element.Position);
                    Transform? existing = element.transform.Find(IndicatorChildName);

                    if (!isFav)
                    {
                        if (existing != null && existing.gameObject.activeSelf)
                        {
                            existing.gameObject.SetActive(false);
                        }
                        continue;
                    }

                    Image? markImage;
                    if (existing == null)
                    {
                        var go = new GameObject(IndicatorChildName, typeof(RectTransform), typeof(Image));
                        go.transform.SetParent(element.transform, worldPositionStays: false);
                        var rect = (RectTransform)go.transform;
                        rect.anchorMin = Vector2.zero;
                        rect.anchorMax = Vector2.one;
                        rect.offsetMin = new Vector2(1f, 1f);
                        rect.offsetMax = new Vector2(-1f, -1f);

                        markImage = go.GetComponent<Image>();
                        markImage.sprite = GetOrCreateFavoriteSprite();
                        markImage.type = Image.Type.Simple;
                        markImage.raycastTarget = false;
                    }
                    else
                    {
                        if (!existing.gameObject.activeSelf)
                        {
                            existing.gameObject.SetActive(true);
                        }
                        markImage = existing.GetComponent<Image>();
                    }

                    if (markImage != null)
                    {
                        markImage.color = tint;
                    }
                }
            }
        }
    }
}
