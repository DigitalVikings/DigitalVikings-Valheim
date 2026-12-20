namespace VikingWorlds.WorldGen.Passes
{
    internal static class BiomePass
    {
        private static readonly IBiomeClassifier DefaultClassifier = new SuperpixelBiomeClassifier();

        public static void Execute(
            float[] elevation,
            float[] moisture,
            float[] temperature,
            byte[] biomeId,
            int seed,
            WorldMapConfig config,
            WorldGenTimings? timings = null)
        {
            IBiomeClassifier classifier = config.BiomeClassifier ?? DefaultClassifier;
            classifier.Classify(elevation, moisture, temperature, biomeId, seed, config, timings);
        }
    }
}
