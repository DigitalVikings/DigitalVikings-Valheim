namespace VikingLib.Combat.Telemetry
{
    /// <summary>
    /// Controls how much detail is emitted per combat hit log entry.
    /// </summary>
    public enum DamageLogVerbosity
    {
        /// <summary>Header, final taken damage, and triggered effects only.</summary>
        Minimal = 0,

        /// <summary>Weapon roll summary, per-layer Absorbed/Taken/Passed vectors, and effects.</summary>
        Standard = 1,

        /// <summary>Full roll pipeline steps and per-layer Kept vectors in addition to Standard.</summary>
        Detailed = 2
    }
}
