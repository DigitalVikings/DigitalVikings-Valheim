using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using UnityEngine;

namespace VikingLib.StatusEffects
{
    /// <summary>
    /// Exports all status effects currently loaded in <see cref="ObjectDB.instance"/> along with their
    /// localized display names, tooltips, source metadata, and extracted PNG icons.
    /// Default output directory is <c>BepInEx/config/VikingLib/status-icons-dump</c> so vanilla baseline
    /// icons never get auto-embedded into mod assemblies or accidentally packaged into releases.
    /// </summary>
    public static class StatusEffectIconExporter
    {
        private static readonly Regex InvalidFileNameRegex = new Regex(
            $"[{Regex.Escape(new string(Path.GetInvalidFileNameChars()))}]",
            RegexOptions.Compiled);

        public sealed class CatalogDocument
        {
            public string ExportedAtUtc { get; set; } = string.Empty;
            public string GameVersion { get; set; } = string.Empty;
            public string OverrideDirectory { get; set; } = string.Empty;
            public int TotalCount { get; set; }
            public int IconCount { get; set; }
            public List<CatalogEntry> Entries { get; set; } = new();
        }

        public sealed class CatalogEntry
        {
            public string Name { get; set; } = string.Empty;
            public string DisplayName { get; set; } = string.Empty;
            public string RawNameKey { get; set; } = string.Empty;
            public string Tooltip { get; set; } = string.Empty;
            public string Category { get; set; } = string.Empty;
            public string Source { get; set; } = string.Empty;
            public bool IsVikingStatusEffect { get; set; }
            public bool IsOverridden { get; set; }
            public bool HasIcon { get; set; }
            public string? IconFile { get; set; }
            public int IconWidth { get; set; }
            public int IconHeight { get; set; }
        }

        public sealed class ExportResult
        {
            public bool Success { get; set; }
            public string OutputDirectory { get; set; } = string.Empty;
            public string CatalogPath { get; set; } = string.Empty;
            public int TotalEffects { get; set; }
            public int ExportedIcons { get; set; }
            public int SkippedIcons { get; set; }
            public string? ErrorMessage { get; set; }
        }

        public static string GetDefaultOutputDirectory()
        {
            string baseDir = !string.IsNullOrEmpty(BepInEx.Paths.ConfigPath)
                ? Path.Combine(BepInEx.Paths.ConfigPath, VikingLibPlugin.ModName)
                : Path.Combine(Directory.GetCurrentDirectory(), "VikingLib");

            return Path.Combine(baseDir, "status-icons-dump");
        }

        public static ExportResult ExportAll(string? outputDirectory = null)
        {
            var result = new ExportResult();
            var db = ObjectDB.instance;
            if (db == null || db.m_StatusEffects == null || db.m_StatusEffects.Count == 0)
            {
                result.ErrorMessage = "ObjectDB.instance is not ready or contains no status effects. Load into the game first.";
                return result;
            }

            string outDir = string.IsNullOrWhiteSpace(outputDirectory)
                ? GetDefaultOutputDirectory()
                : outputDirectory!.Trim().Trim('"');

            string iconsDir = Path.Combine(outDir, "icons");

            try
            {
                Directory.CreateDirectory(outDir);
                Directory.CreateDirectory(iconsDir);
            }
            catch (Exception ex)
            {
                result.ErrorMessage = $"Failed to create export directory '{outDir}': {ex.Message}";
                return result;
            }

            var doc = new CatalogDocument
            {
                ExportedAtUtc = DateTime.UtcNow.ToString("O"),
                GameVersion = SafeGetGameVersion(),
                OverrideDirectory = StatusEffectIconOverrideRegistry.GetConfigOverrideDirectory() ?? string.Empty
            };

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var effects = db.m_StatusEffects
                .Where(se => se != null && !string.IsNullOrWhiteSpace(se.name))
                .OrderBy(se => se.name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var se in effects)
            {
                if (!seen.Add(se.name)) continue;

                string safeFileStem = SanitizeFileName(se.name);
                string rawName = se.m_name ?? string.Empty;
                string displayName = LocalizeSafe(rawName);
                if (string.IsNullOrWhiteSpace(displayName))
                {
                    displayName = se.name;
                }

                string tooltip = GetTooltipSafe(se);
                string source = InferSource(se);

                var entry = new CatalogEntry
                {
                    Name = se.name,
                    DisplayName = displayName,
                    RawNameKey = rawName,
                    Tooltip = tooltip,
                    Category = se.m_category ?? string.Empty,
                    Source = source,
                    IsVikingStatusEffect = se is VikingStatusEffect,
                    IsOverridden = StatusEffectIconOverrideRegistry.IsOverridden(se.name)
                };

                if (se.m_icon != null)
                {
                    string fileName = safeFileStem + ".png";
                    string filePath = Path.Combine(iconsDir, fileName);

                    if (TryExportSpriteToPng(se.m_icon, filePath, out int w, out int h))
                    {
                        entry.HasIcon = true;
                        entry.IconFile = $"icons/{fileName}";
                        entry.IconWidth = w;
                        entry.IconHeight = h;
                        result.ExportedIcons++;
                    }
                    else
                    {
                        result.SkippedIcons++;
                    }
                }

                doc.Entries.Add(entry);
            }

            doc.TotalCount = doc.Entries.Count;
            doc.IconCount = result.ExportedIcons;

            string catalogPath = Path.Combine(outDir, "status-effects-catalog.json");
            try
            {
                string json = JsonConvert.SerializeObject(doc, Formatting.Indented);
                File.WriteAllText(catalogPath, json);
            }
            catch (Exception ex)
            {
                result.ErrorMessage = $"Failed to write catalog JSON '{catalogPath}': {ex.Message}";
                return result;
            }

            result.Success = true;
            result.OutputDirectory = outDir;
            result.CatalogPath = catalogPath;
            result.TotalEffects = doc.TotalCount;
            return result;
        }

        private static string InferSource(StatusEffect se)
        {
            if (se is VikingStatusEffect)
            {
                return StatusEffectRegistry.GetDefinition(se.name) != null
                    ? "VikingLib"
                    : "VikingSuite";
            }

            var type = se.GetType();
            var asmName = type.Assembly.GetName().Name ?? string.Empty;
            if (string.Equals(asmName, "assembly_valheim", StringComparison.OrdinalIgnoreCase))
            {
                return "Vanilla";
            }

            return string.IsNullOrWhiteSpace(asmName) ? "Unknown" : asmName;
        }

        private static string SafeGetGameVersion()
        {
            try
            {
                return global::Version.GetVersionString();
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string LocalizeSafe(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            try
            {
                return Localization.instance != null ? Localization.instance.Localize(text) : text;
            }
            catch
            {
                return text;
            }
        }

        private static string GetTooltipSafe(StatusEffect se)
        {
            try
            {
                string raw = se.GetTooltipString() ?? string.Empty;
                return LocalizeSafe(raw).Trim();
            }
            catch
            {
                return LocalizeSafe(se.m_tooltip ?? string.Empty).Trim();
            }
        }

        private static string SanitizeFileName(string name)
        {
            string cleaned = InvalidFileNameRegex.Replace(name.Trim(), "_");
            return string.IsNullOrEmpty(cleaned) ? "unnamed_se" : cleaned;
        }

        /// <summary>
        /// Renders a <see cref="Sprite"/> (including GPU-only / non-readable textures, SpriteAtlas-packed
        /// sprites, and trimmed <c>textureRectOffset</c> sprites) into an RGBA32 PNG file via a temporary
        /// <see cref="RenderTexture"/>.
        /// </summary>
        private static bool TryExportSpriteToPng(Sprite sprite, string filePath, out int width, out int height)
        {
            width = 0;
            height = 0;

            var srcTex = sprite.texture;
            if (srcTex == null) return false;

            // For SpriteAtlas-packed sprites, sprite.rect is always (0, 0, w, h) — the actual atlas region
            // is in sprite.textureRect (or bounded by sprite.uv when tightly packed).
            Rect logicalRect = sprite.rect;
            Rect texRect;
            try
            {
                texRect = sprite.textureRect;
            }
            catch
            {
                texRect = logicalRect;
            }

            if (texRect.width <= 0f || texRect.height <= 0f)
            {
                texRect = logicalRect;
            }

            int fullW = Mathf.Max(1, Mathf.RoundToInt(logicalRect.width > 0f ? logicalRect.width : texRect.width));
            int fullH = Mathf.Max(1, Mathf.RoundToInt(logicalRect.height > 0f ? logicalRect.height : texRect.height));

            // Compute exact pixel region in the source texture using UV bounds when packed,
            // because Unity's SpriteAtlas can tighten or remap textureRect relative to sprite.texture.
            int rx = Mathf.Clamp(Mathf.RoundToInt(texRect.x), 0, srcTex.width - 1);
            int ry = Mathf.Clamp(Mathf.RoundToInt(texRect.y), 0, srcTex.height - 1);
            int rw = Mathf.Clamp(Mathf.RoundToInt(texRect.width), 1, srcTex.width - rx);
            int rh = Mathf.Clamp(Mathf.RoundToInt(texRect.height), 1, srcTex.height - ry);

            bool hasUvBounds = false;
            try
            {
                var uvs = sprite.uv;
                if (uvs != null && uvs.Length > 0)
                {
                    float minU = 1f, minV = 1f, maxU = 0f, maxV = 0f;
                    for (int i = 0; i < uvs.Length; i++)
                    {
                        var uv = uvs[i];
                        if (uv.x < minU) minU = uv.x;
                        if (uv.y < minV) minV = uv.y;
                        if (uv.x > maxU) maxU = uv.x;
                        if (uv.y > maxV) maxV = uv.y;
                    }

                    if (maxU > minU && maxV > minV)
                    {
                        int ux = Mathf.Clamp(Mathf.FloorToInt(minU * srcTex.width), 0, srcTex.width - 1);
                        int uy = Mathf.Clamp(Mathf.FloorToInt(minV * srcTex.height), 0, srcTex.height - 1);
                        int ux2 = Mathf.Clamp(Mathf.CeilToInt(maxU * srcTex.width), ux + 1, srcTex.width);
                        int uy2 = Mathf.Clamp(Mathf.CeilToInt(maxV * srcTex.height), uy + 1, srcTex.height);
                        rx = ux;
                        ry = uy;
                        rw = ux2 - ux;
                        rh = uy2 - uy;
                        hasUvBounds = true;
                    }
                }
            }
            catch
            {
                // Fall back to textureRect bounds.
            }

            RenderTexture? rt = null;
            Texture2D? atlasReadTex = null;
            Texture2D? outTex = null;
            RenderTexture? prev = RenderTexture.active;

            try
            {
                rt = RenderTexture.GetTemporary(srcTex.width, srcTex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(srcTex, rt);
                RenderTexture.active = rt;

                bool isFullTexture = !hasUvBounds && rx == 0 && ry == 0 && rw == srcTex.width && rh == srcTex.height;
                if (isFullTexture)
                {
                    outTex = new Texture2D(rw, rh, TextureFormat.RGBA32, false);
                    outTex.ReadPixels(new Rect(0, 0, rw, rh), 0, 0);
                    outTex.Apply();
                    fullW = rw;
                    fullH = rh;
                }
                else
                {
                    // Note: ReadPixels on a RenderTexture after Graphics.Blit uses bottom-left origin on D3D/OpenGL
                    // matching Unity texture coordinates (v=0 at bottom).
                    atlasReadTex = new Texture2D(srcTex.width, srcTex.height, TextureFormat.RGBA32, false);
                    atlasReadTex.ReadPixels(new Rect(0, 0, srcTex.width, srcTex.height), 0, 0);
                    atlasReadTex.Apply();

                    var croppedPixels = atlasReadTex.GetPixels(rx, ry, rw, rh);

                    bool trimmed = sprite.packed && (rw != fullW || rh != fullH);
                    if (trimmed)
                    {
                        Vector2 offset;
                        try
                        {
                            offset = sprite.textureRectOffset;
                        }
                        catch
                        {
                            offset = new Vector2((fullW - rw) * 0.5f, (fullH - rh) * 0.5f);
                        }

                        outTex = new Texture2D(fullW, fullH, TextureFormat.RGBA32, false);
                        var clear = new Color32[fullW * fullH];
                        outTex.SetPixels32(clear);

                        int dstX = Mathf.Clamp(Mathf.RoundToInt(offset.x), 0, Mathf.Max(0, fullW - rw));
                        int dstY = Mathf.Clamp(Mathf.RoundToInt(offset.y), 0, Mathf.Max(0, fullH - rh));
                        int copyW = Mathf.Min(rw, fullW - dstX);
                        int copyH = Mathf.Min(rh, fullH - dstY);

                        if (copyW == rw && copyH == rh)
                        {
                            outTex.SetPixels(dstX, dstY, rw, rh, croppedPixels);
                        }
                        else
                        {
                            for (int y = 0; y < copyH; y++)
                            {
                                for (int x = 0; x < copyW; x++)
                                {
                                    outTex.SetPixel(dstX + x, dstY + y, croppedPixels[y * rw + x]);
                                }
                            }
                        }
                        outTex.Apply();
                    }
                    else
                    {
                        outTex = new Texture2D(rw, rh, TextureFormat.RGBA32, false);
                        outTex.SetPixels(croppedPixels);
                        outTex.Apply();
                        fullW = rw;
                        fullH = rh;
                    }
                }

                byte[] png = outTex.EncodeToPNG();
                if (png == null || png.Length == 0) return false;

                File.WriteAllBytes(filePath, png);
                width = fullW;
                height = fullH;
                return true;
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogDebug($"[VikingLib] Failed to export icon for sprite '{sprite.name}': {ex.Message}");
                return false;
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (atlasReadTex != null) UnityEngine.Object.Destroy(atlasReadTex);
                if (outTex != null) UnityEngine.Object.Destroy(outTex);
            }
        }
    }
}
