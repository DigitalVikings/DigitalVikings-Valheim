namespace VikingWorlds.WorldGen
{
    /// <summary>
    /// Vanilla Valheim biome identifiers used by the Smarter Vanilla WorldGen prototype.
    /// </summary>
    public enum WorldBiome : byte
    {
        Ocean = 0,
        Meadows = 1,
        BlackForest = 2,
        Swamp = 3,
        Mountain = 4,
        Plains = 5,
        Mistlands = 6,
        AshLands = 7,
        DeepNorth = 8
    }

    public static class WorldBiomeExtensions
    {
        public static string GetDisplayName(this WorldBiome biome) => biome switch
        {
            WorldBiome.Ocean => "Ocean",
            WorldBiome.Meadows => "Meadows",
            WorldBiome.BlackForest => "BlackForest",
            WorldBiome.Swamp => "Swamp",
            WorldBiome.Mountain => "Mountain",
            WorldBiome.Plains => "Plains",
            WorldBiome.Mistlands => "Mistlands",
            WorldBiome.AshLands => "AshLands",
            WorldBiome.DeepNorth => "DeepNorth",
            _ => "Unknown"
        };
    }
}
