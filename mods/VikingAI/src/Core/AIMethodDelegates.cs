using HarmonyLib;
using UnityEngine;

namespace VikingAI.Core
{
    /// <summary>
    /// High-performance zero-allocation open delegates for protected and internal BaseAI locomotion routines.
    /// Completely eliminates per-frame 'new object[]' heap allocations and reflection invoke overhead.
    /// </summary>
    public static class AIMethodDelegates
    {
        public delegate bool MoveToFn(BaseAI ai, float dt, Vector3 point, float dist, bool run);
        public delegate bool HavePathFn(BaseAI ai, Vector3 point);
        public delegate void LookAtFn(BaseAI ai, Vector3 point);
        public delegate void RandomMovementFn(BaseAI ai, float dt, Vector3 point, bool run);

        public static readonly MoveToFn? MoveTo =
            AccessTools.MethodDelegate<MoveToFn>(AccessTools.Method(typeof(BaseAI), "MoveTo", new[] { typeof(float), typeof(Vector3), typeof(float), typeof(bool) }));

        public static readonly HavePathFn? HavePath =
            AccessTools.MethodDelegate<HavePathFn>(AccessTools.Method(typeof(BaseAI), "HavePath", new[] { typeof(Vector3) }));

        public static readonly LookAtFn? LookAt =
            AccessTools.MethodDelegate<LookAtFn>(AccessTools.Method(typeof(BaseAI), "LookAt", new[] { typeof(Vector3) }));

        public static readonly RandomMovementFn? RandomMovement =
            AccessTools.MethodDelegate<RandomMovementFn>(AccessTools.Method(typeof(BaseAI), "RandomMovement", new[] { typeof(float), typeof(Vector3), typeof(bool) }));
    }
}
