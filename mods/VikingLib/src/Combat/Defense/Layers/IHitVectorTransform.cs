#nullable enable
namespace VikingLib.Combat.Defense.Layers
{
    /// <summary>
    /// Unified composable vector transformation used by both layer Split pipelines
    /// (k = U_L(h), p = h - k) and per-layer Resistance pipelines (d = R_L(k)).
    /// </summary>
    public interface IHitVectorTransform
    {
        string Name { get; }
        HitVector Apply(in HitVector input);
        string Describe();
    }
}
