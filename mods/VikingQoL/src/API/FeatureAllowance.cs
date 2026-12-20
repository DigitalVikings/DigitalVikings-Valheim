namespace VikingQoL.API
{
    /// <summary>
    /// Immutable evaluation result describing whether a QoL feature is permitted at an origin and with what constraints.
    /// </summary>
    public readonly struct FeatureAllowance
    {
        public readonly bool Allowed;
        public readonly float Range;
        public readonly bool AllowVehicles;
        public readonly int Priority;
        public readonly bool LeaveOneInChest;

        public FeatureAllowance(bool allowed, float range, bool allowVehicles, int priority = 0)
            : this(allowed, range, allowVehicles, priority, false)
        {
        }

        public FeatureAllowance(bool allowed, float range, bool allowVehicles, int priority, bool leaveOneInChest)
        {
            Allowed = allowed;
            Range = range;
            AllowVehicles = allowVehicles;
            Priority = priority;
            LeaveOneInChest = leaveOneInChest;
        }

        public static FeatureAllowance Denied => default;

        public static FeatureAllowance Grant(float range, bool allowVehicles = false)
        {
            return new FeatureAllowance(true, range, allowVehicles, 0, false);
        }

        public static FeatureAllowance Grant(float range, bool allowVehicles, int priority)
        {
            return new FeatureAllowance(true, range, allowVehicles, priority, false);
        }

        public static FeatureAllowance Grant(float range, bool allowVehicles, int priority, bool leaveOneInChest)
        {
            return new FeatureAllowance(true, range, allowVehicles, priority, leaveOneInChest);
        }
    }
}
