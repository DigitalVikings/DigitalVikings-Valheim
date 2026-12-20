namespace VikingWorlds.WorldGen.Passes
{
    /// <summary>
    /// Strategy interface for assigning <see cref="WorldBiome"/> IDs to a generated world grid.
    /// </summary>
    public interface IBiomeClassifier
    {
        void Classify(
            float[] elevation,
            float[] moisture,
            float[] temperature,
            byte[] biomeId,
            int seed,
            WorldMapConfig config,
            WorldGenTimings? timings = null);
    }
}
