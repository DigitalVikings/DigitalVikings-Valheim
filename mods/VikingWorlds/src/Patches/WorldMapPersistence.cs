using System;
using System.IO;
using VikingWorlds.Persistence;
using VikingWorlds.WorldGen;

namespace VikingWorlds.Patches
{
    /// <summary>
    /// Bridges legacy <c>.vwmap</c> cleanup and delegates unified per-world project persistence
    /// to <see cref="WorldProjectStorage"/>.
    /// </summary>
    internal static class WorldMapPersistence
    {
        public static bool TryLoad(World world, out WorldMapData? map)
        {
            map = null;
            if (world == null || world.m_menu || string.IsNullOrEmpty(world.m_name))
            {
                return false;
            }

            map = WorldProjectStorage.LoadProject(world.m_name);
            return map != null;
        }

        public static void Save(World world, WorldMapData map)
        {
            if (world == null || world.m_menu || string.IsNullOrEmpty(world.m_name))
            {
                return;
            }

            WorldProjectStorage.SaveFullProject(world.m_name, map);
        }

        public static void Delete(string worldName, FileHelpers.FileSource _)
        {
            if (string.IsNullOrEmpty(worldName)) return;

            WorldProjectStorage.DeleteProject(worldName);

            // Also remove any legacy monolithic .vwmap file
            try
            {
                string legacy = Path.Combine(WorldProjectStorage.GetMapsRootDirectory(), worldName + ".vwmap");
                if (File.Exists(legacy)) File.Delete(legacy);
            }
            catch { }
        }

        /// <summary>
        /// One-time cleanup of any legacy .vwmap / .vwmap.old files inside Valheim's worlds_local/worlds
        /// folders so they never block reusing deleted world names in SaveSystem / World.HaveWorld.
        /// </summary>
        public static void CleanupLegacySaveFolderMaps()
        {
            try
            {
                string localSaveRoot = Utils.GetSaveDataPath(FileHelpers.FileSource.Local);
                string[] folders =
                {
                    Path.Combine(localSaveRoot, "worlds_local"),
                    Path.Combine(localSaveRoot, "worlds")
                };

                foreach (string folder in folders)
                {
                    if (!Directory.Exists(folder)) continue;

                    foreach (string file in Directory.GetFiles(folder, "*.vwmap*"))
                    {
                        try
                        {
                            File.Delete(file);
                            VikingWorldsPlugin.Log.LogInfo($"[WorldMapPersistence] Cleaned up legacy save-folder sidecar '{Path.GetFileName(file)}'.");
                        }
                        catch (Exception ex)
                        {
                            VikingWorldsPlugin.Log.LogWarning($"[WorldMapPersistence] Could not delete legacy sidecar '{file}': {ex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                VikingWorldsPlugin.Log.LogWarning($"[WorldMapPersistence] Legacy cleanup failed: {ex.Message}");
            }
        }
    }
}
