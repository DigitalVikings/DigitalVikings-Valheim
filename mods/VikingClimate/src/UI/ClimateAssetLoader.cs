using System;
using System.Collections.Generic;
using UnityEngine;
using VikingLib.UI;

namespace VikingClimate.UI
{
    /// <summary>
    /// Manages loading, caching, and fallback synthesis for VikingClimate textures and sprites.
    /// Delegates runtime disk-loading (BepInEx/dev) and embedded assembly resource loading to <see cref="AssetLoader"/>.
    /// </summary>
    public static class ClimateAssetLoader
    {
        private const string EmbeddedPrefix = "VikingClimate.assets";
        private const string PluginFolderName = "VikingClimate";

        private static readonly Dictionary<string, Sprite> s_spriteCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture2D> s_textureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        public static Sprite? GetIcon(string iconName)
        {
            return LoadSprite("icons/" + iconName);
        }

        public static Sprite? GetUISprite(string spriteName)
        {
            return LoadSprite("ui/" + spriteName);
        }

        public static Sprite? LoadSprite(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return null;

            if (s_spriteCache.TryGetValue(relativePath, out var cached) && cached != null)
            {
                return cached;
            }

            var sprite = AssetLoader.LoadSpriteFromDiskOrEmbedded(
                typeof(ClimateAssetLoader).Assembly,
                relativePath,
                EmbeddedPrefix,
                PluginFolderName);

            if (sprite == null)
            {
                VikingClimatePlugin.Log.LogWarning($"[ClimateAssetLoader] Failed to locate sprite data for '{relativePath}'.");
                return null;
            }

            s_spriteCache[relativePath] = sprite;
            return sprite;
        }

        public static Texture2D? LoadTexture(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return null;

            if (s_textureCache.TryGetValue(relativePath, out var cached) && cached != null)
            {
                return cached;
            }

            var tex = AssetLoader.LoadTextureFromDiskOrEmbedded(
                typeof(ClimateAssetLoader).Assembly,
                relativePath,
                EmbeddedPrefix,
                PluginFolderName);

            if (tex == null)
            {
                VikingClimatePlugin.Log.LogWarning($"[ClimateAssetLoader] Failed to locate texture data for '{relativePath}'.");
                return null;
            }

            s_textureCache[relativePath] = tex;
            return tex;
        }
    }
}
