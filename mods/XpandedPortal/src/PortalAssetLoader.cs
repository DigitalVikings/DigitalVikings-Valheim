using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace XpandedPortal
{
    /// <summary>
    /// Handles loading and caching of sprite and texture assets for XpandedPortal.
    /// Supports embedded assembly resources, BepInEx plugin folders, and local assets directory.
    /// </summary>
    public static class PortalAssetLoader
    {
        private static readonly Dictionary<string, Sprite> s_spriteCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture2D> s_textureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Loads or retrieves a cached Sprite for the given asset name or relative path.
        /// </summary>
        public static Sprite? LoadSprite(string assetName)
        {
            if (string.IsNullOrEmpty(assetName))
                return null;

            if (s_spriteCache.TryGetValue(assetName, out var cached) && cached != null)
                return cached;

            var tex = LoadTexture(assetName);
            if (tex == null)
                return null;

            var sprite = Sprite.Create(
                tex,
                new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f
            );
            sprite.name = Path.GetFileNameWithoutExtension(assetName);

            s_spriteCache[assetName] = sprite;
            return sprite;
        }

        /// <summary>
        /// Loads or retrieves a cached Texture2D for the given asset name or relative path.
        /// </summary>
        public static Texture2D? LoadTexture(string assetName)
        {
            if (string.IsNullOrEmpty(assetName))
                return null;

            if (s_textureCache.TryGetValue(assetName, out var cached) && cached != null)
                return cached;

            byte[]? data = null;
            string normalizedName = assetName.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            if (!normalizedName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                normalizedName += ".png";
            }

            // 1. Try disk path in plugin directory
            try
            {
                string pluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "";
                if (!string.IsNullOrEmpty(pluginDir))
                {
                    string diskPath = Path.Combine(pluginDir, "assets", normalizedName);
                    if (File.Exists(diskPath))
                    {
                        data = File.ReadAllBytes(diskPath);
                    }
                    else
                    {
                        string directPath = Path.Combine(pluginDir, normalizedName);
                        if (File.Exists(directPath))
                        {
                            data = File.ReadAllBytes(directPath);
                        }
                    }
                }

                if (data == null && !string.IsNullOrEmpty(BepInEx.Paths.PluginPath))
                {
                    string bepPath = Path.Combine(BepInEx.Paths.PluginPath, "XpandedPortal", "assets", normalizedName);
                    if (File.Exists(bepPath))
                    {
                        data = File.ReadAllBytes(bepPath);
                    }
                }
            }
            catch (Exception ex)
            {
                XpandedPortalPlugin.Log?.LogWarning($"[PortalAssetLoader] Error reading asset '{assetName}' from disk: {ex.Message}");
            }

            // 2. Try embedded resource in assembly
            if (data == null)
            {
                try
                {
                    var asm = Assembly.GetExecutingAssembly();
                    string resBase = assetName.Replace('/', '.').Replace('\\', '.');
                    if (resBase.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    {
                        resBase = resBase.Substring(0, resBase.Length - 4);
                    }

                    // Look for common embedded naming conventions:
                    // DigitalVikings.XpandedPortal.assets.<name>.png
                    // XpandedPortal.assets.<name>.png
                    string[] candidates = new[]
                    {
                        $"XpandedPortal.assets.{resBase}.png",
                        $"XpandedPortal.{resBase}.png",
                        $"DigitalVikings.XpandedPortal.assets.{resBase}.png",
                        $"DigitalVikings.XpandedPortal.{resBase}.png"
                    };

                    foreach (var candidate in candidates)
                    {
                        using var stream = asm.GetManifestResourceStream(candidate);
                        if (stream != null)
                        {
                            using var ms = new MemoryStream();
                            stream.CopyTo(ms);
                            data = ms.ToArray();
                            break;
                        }
                    }

                    if (data == null)
                    {
                        // Fallback: search all resource names
                        foreach (var name in asm.GetManifestResourceNames())
                        {
                            if (name.EndsWith($"{resBase}.png", StringComparison.OrdinalIgnoreCase))
                            {
                                using var stream = asm.GetManifestResourceStream(name);
                                if (stream != null)
                                {
                                    using var ms = new MemoryStream();
                                    stream.CopyTo(ms);
                                    data = ms.ToArray();
                                    break;
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    XpandedPortalPlugin.Log?.LogWarning($"[PortalAssetLoader] Error reading embedded resource for '{assetName}': {ex.Message}");
                }
            }

            if (data == null || data.Length == 0)
            {
                XpandedPortalPlugin.Log?.LogWarning($"[PortalAssetLoader] Failed to locate asset '{assetName}'.");
                return null;
            }

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (tex.LoadImage(data))
            {
                tex.name = Path.GetFileNameWithoutExtension(assetName);
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                s_textureCache[assetName] = tex;
                return tex;
            }

            XpandedPortalPlugin.Log?.LogWarning($"[PortalAssetLoader] Texture2D.LoadImage failed for '{assetName}'.");
            return null;
        }
    }
}
