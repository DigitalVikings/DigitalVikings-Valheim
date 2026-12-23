using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using VikingLib.Configuration;
using VikingLib.UI;

namespace VikingLib.StatusEffects
{
    /// <summary>
    /// Manages optional custom status effect icon overrides loaded from disk or embedded assembly resources.
    /// Override files live under <c>assets/status-icons/&lt;StatusEffectName&gt;.png</c> (in either the plugin
    /// directory on disk or embedded inside a registered mod assembly). Any status effect without an override
    /// file keeps its original game or mod icon untouched.
    /// </summary>
    public static class StatusEffectIconOverrideRegistry
    {
        public const string DefaultRelativeFolder = "assets/status-icons";
        private const string DefaultEmbeddedPrefix = "assets.status-icons";

        private static readonly ConcurrentDictionary<string, Sprite> _explicitOverrides = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, Sprite> _originalIcons = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> _activeOverrides = new(StringComparer.OrdinalIgnoreCase);
        private static readonly List<IconSource> _sources = new();
        private static readonly object _sourceLock = new();
        private static bool _defaultSourceRegistered;

        private sealed class IconSource
        {
            public string ModName { get; }
            public Assembly Assembly { get; }
            public string RelativeFolder { get; }
            public string EmbeddedPrefix { get; }

            public IconSource(string modName, Assembly assembly, string relativeFolder, string embeddedPrefix)
            {
                ModName = modName;
                Assembly = assembly;
                RelativeFolder = relativeFolder.Trim('/', '\\');
                EmbeddedPrefix = embeddedPrefix.Trim('.');
            }
        }

        private static void EnsureDefaultSource()
        {
            lock (_sourceLock)
            {
                if (_defaultSourceRegistered) return;
                _defaultSourceRegistered = true;

                _sources.Add(new IconSource(
                    VikingLibPlugin.ModName,
                    typeof(StatusEffectIconOverrideRegistry).Assembly,
                    DefaultRelativeFolder,
                    DefaultEmbeddedPrefix));
            }
        }

        /// <summary>
        /// Registers a mod assembly and optional relative folder to search for <c>&lt;SE_Name&gt;.png</c>
        /// status effect icon overrides.
        /// </summary>
        public static void RegisterSource(
            string modName,
            Assembly assembly,
            string relativeFolder = DefaultRelativeFolder,
            string? embeddedPrefix = null)
        {
            if (assembly == null) throw new ArgumentNullException(nameof(assembly));
            if (string.IsNullOrWhiteSpace(modName)) throw new ArgumentException("Mod name cannot be empty.", nameof(modName));

            EnsureDefaultSource();

            string prefix = string.IsNullOrWhiteSpace(embeddedPrefix)
                ? relativeFolder.Trim('/', '\\').Replace('/', '.').Replace('\\', '.')
                : embeddedPrefix!;

            lock (_sourceLock)
            {
                _sources.Add(new IconSource(modName, assembly, relativeFolder, prefix));
            }
        }

        /// <summary>
        /// Explicitly registers an in-memory sprite override for a status effect name.
        /// </summary>
        public static void RegisterOverride(string effectName, Sprite sprite)
        {
            if (string.IsNullOrWhiteSpace(effectName) || sprite == null) return;
            _explicitOverrides[effectName] = sprite;
        }

        /// <summary>
        /// Returns true if the given status effect currently has an active icon override applied.
        /// </summary>
        public static bool IsOverridden(string effectName)
        {
            if (string.IsNullOrEmpty(effectName)) return false;
            lock (_sourceLock)
            {
                return _activeOverrides.Contains(effectName);
            }
        }

        /// <summary>
        /// Resolves a custom override sprite for <paramref name="effectName"/> if one is registered or present
        /// in any registered <c>assets/status-icons</c> folder (disk first, then embedded resource).
        /// </summary>
        public static Sprite? GetOverrideSprite(string effectName)
        {
            if (string.IsNullOrWhiteSpace(effectName)) return null;
            if (!ModConfig.EnableCustomStatusEffectIcons.Value) return null;

            if (_explicitOverrides.TryGetValue(effectName, out var explicitSprite) && explicitSprite != null)
            {
                return explicitSprite;
            }

            EnsureDefaultSource();

            IconSource[] snapshot;
            lock (_sourceLock)
            {
                snapshot = _sources.ToArray();
            }

            string fileName = effectName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                ? effectName
                : effectName + ".png";

            // Search in reverse registration order so downstream mods can override VikingLib/vanilla defaults.
            for (int i = snapshot.Length - 1; i >= 0; i--)
            {
                var src = snapshot[i];
                string relativePath = $"{src.RelativeFolder}/{fileName}";

                // 1) Check disk overrides (e.g. BepInEx/plugins/<ModName>/assets/status-icons/<SE_Name>.png)
                //    and exact embedded resource suffix.
                var sprite = AssetLoader.LoadSpriteFromDiskOrEmbedded(
                    src.Assembly,
                    relativePath,
                    embeddedPrefix: string.Empty,
                    src.ModName,
                    border: null,
                    pixelsPerUnit: 100f,
                    filterMode: FilterMode.Bilinear,
                    mipChain: false,
                    anisoLevel: 1,
                    markNonReadable: true);

                if (sprite != null)
                {
                    return sprite;
                }

                // 2) MSBuild converts hyphens in folder names (status-icons -> status_icons) when generating
                //    .NET manifest resource names, so also check the underscore-normalized embedded suffix.
                string normalizedFolder = src.RelativeFolder.Replace('/', '.').Replace('\\', '.').Replace('-', '_');
                string embeddedSuffix = $"{normalizedFolder}.{fileName}";
                if (!string.Equals(embeddedSuffix, relativePath.Replace('/', '.').Replace('\\', '.'), StringComparison.OrdinalIgnoreCase))
                {
                    sprite = AssetLoader.LoadEmbeddedSprite(
                        src.Assembly,
                        embeddedSuffix,
                        border: null,
                        pixelsPerUnit: 100f,
                        filterMode: FilterMode.Bilinear,
                        mipChain: false,
                        anisoLevel: 1,
                        markNonReadable: true);

                    if (sprite != null)
                    {
                        return sprite;
                    }
                }
            }

            // Also check disk override directory directly by absolute BepInEx config path for user-supplied packs:
            // <BepInEx/config>/VikingLib/status-icons/<SE_Name>.png
            var configOverride = TryLoadFromConfigOverrideDir(fileName);
            if (configOverride != null)
            {
                return configOverride;
            }

            return null;
        }

        private static Sprite? TryLoadFromConfigOverrideDir(string fileName)
        {
            try
            {
                string? dir = GetConfigOverrideDirectory();
                if (string.IsNullOrEmpty(dir)) return null;

                string fullPath = Path.Combine(dir, fileName);
                if (!File.Exists(fullPath)) return null;

                byte[] bytes = File.ReadAllBytes(fullPath);
                if (bytes.Length == 0) return null;

                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = Path.GetFileNameWithoutExtension(fileName)
                };

                if (!ImageConversion.LoadImage(tex, bytes, markNonReadable: true))
                {
                    UnityEngine.Object.Destroy(tex);
                    return null;
                }

                var sprite = AssetLoader.CreateSprite(tex, border: null, pixelsPerUnit: 100f);
                if (sprite != null)
                {
                    sprite.name = tex.name;
                    _explicitOverrides[tex.name] = sprite;
                }
                return sprite;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Returns the optional user-editable config override directory:
        /// <c>BepInEx/config/VikingLib/status-icons</c>.
        /// </summary>
        public static string? GetConfigOverrideDirectory()
        {
            try
            {
                if (string.IsNullOrEmpty(BepInEx.Paths.ConfigPath)) return null;
                return Path.Combine(BepInEx.Paths.ConfigPath, VikingLibPlugin.ModName, "status-icons");
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Applies (or restores, when disabled) custom status effect icons across all prefabs in
        /// <paramref name="db"/> and all active status effect clones on live characters.
        /// </summary>
        public static int ApplyOverrides(ObjectDB? db)
        {
            bool enabled = ModConfig.EnableCustomStatusEffectIcons.Value;
            int appliedCount = 0;
            int restoredCount = 0;

            if (db != null && db.m_StatusEffects != null && db.m_StatusEffects.Count > 0)
            {
                for (int i = 0; i < db.m_StatusEffects.Count; i++)
                {
                    ApplyToInstance(db.m_StatusEffects[i], enabled, ref appliedCount, ref restoredCount, updateActiveSet: true);
                }
            }

            if (appliedCount > 0)
            {
                VikingLibPlugin.Log?.LogInfo($"[VikingLib] Applied {appliedCount} custom status effect icon override(s).");
            }
            else if (restoredCount > 0)
            {
                VikingLibPlugin.Log?.LogInfo($"[VikingLib] Restored {restoredCount} original status effect icon(s).");
            }

            return appliedCount;
        }

        private static void ApplyToInstance(
            StatusEffect? se,
            bool enabled,
            ref int appliedCount,
            ref int restoredCount,
            bool updateActiveSet)
        {
            if (se == null || string.IsNullOrEmpty(se.name)) return;

            if (!enabled)
            {
                if (_originalIcons.TryGetValue(se.name, out var original))
                {
                    if (se.m_icon != original)
                    {
                        se.m_icon = original;
                        restoredCount++;
                    }
                    if (updateActiveSet)
                    {
                        lock (_sourceLock)
                        {
                            _activeOverrides.Remove(se.name);
                        }
                    }
                }
                return;
            }

            var overrideSprite = GetOverrideSprite(se.name);
            if (overrideSprite == null)
            {
                if (_originalIcons.TryGetValue(se.name, out var original) && se.m_icon != original)
                {
                    se.m_icon = original;
                    restoredCount++;
                }
                if (updateActiveSet)
                {
                    lock (_sourceLock)
                    {
                        _activeOverrides.Remove(se.name);
                    }
                }
                return;
            }

            if (!_originalIcons.ContainsKey(se.name) && se.m_icon != null)
            {
                _originalIcons[se.name] = se.m_icon;
            }

            if (se.m_icon != overrideSprite)
            {
                se.m_icon = overrideSprite;
                appliedCount++;
            }

            if (updateActiveSet)
            {
                lock (_sourceLock)
                {
                    _activeOverrides.Add(se.name);
                }
            }
        }

        /// <summary>
        /// Reapplies custom status effect icons across <see cref="ObjectDB.instance"/> and all
        /// currently active status effect instances on live characters.
        /// </summary>
        public static void ReapplyLive()
        {
            bool enabled = ModConfig.EnableCustomStatusEffectIcons.Value;
            int appliedCount = 0;
            int restoredCount = 0;

            if (ObjectDB.instance != null && ObjectDB.instance.m_StatusEffects != null)
            {
                var list = ObjectDB.instance.m_StatusEffects;
                for (int i = 0; i < list.Count; i++)
                {
                    ApplyToInstance(list[i], enabled, ref appliedCount, ref restoredCount, updateActiveSet: true);
                }
            }

            // SEMan clones StatusEffect ScriptableObjects when applied, so active instances on
            // live characters must also be updated when toggling the setting at runtime.
            var characters = Character.GetAllCharacters();
            if (characters != null)
            {
                for (int c = 0; c < characters.Count; c++)
                {
                    var ch = characters[c];
                    if (ch == null) continue;
                    var seman = ch.GetSEMan();
                    if (seman == null) continue;
                    var active = seman.GetStatusEffects();
                    if (active == null) continue;
                    for (int i = 0; i < active.Count; i++)
                    {
                        ApplyToInstance(active[i], enabled, ref appliedCount, ref restoredCount, updateActiveSet: false);
                    }
                }
            }

            if (appliedCount > 0)
            {
                VikingLibPlugin.Log?.LogInfo($"[VikingLib] Applied {appliedCount} custom status effect icon override(s) live.");
            }
            else if (restoredCount > 0)
            {
                VikingLibPlugin.Log?.LogInfo($"[VikingLib] Restored {restoredCount} original status effect icon(s) live.");
            }
        }
    }
}
