using UnityEngine;

namespace VikingQoL.API
{
    /// <summary>
    /// Extension point allowing progression mods (e.g. VikingWards) to enforce custom container access boundaries.
    /// </summary>
    public interface IContainerAccessFilter
    {
        bool CanAccess(Player player, Container container, Vector3 origin);
    }
}
