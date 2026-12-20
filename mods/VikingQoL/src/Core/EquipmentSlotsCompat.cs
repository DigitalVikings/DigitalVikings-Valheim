using System;
using System.Reflection;

namespace VikingQoL.Core
{
    internal static class EquipmentSlotsCompat
    {
        private delegate bool IsSlotCellDelegate(int x, int y, ref string slotId);

        private static bool _initialized;
        private static Func<int>? _getVisibleRows;
        private static IsSlotCellDelegate? _isSlotCell;

        public static int GetRegularInventoryHeight(Inventory inv)
        {
            int height = Math.Max(1, inv.GetHeight());
            EnsureInitialized();

            if (_getVisibleRows != null)
            {
                try
                {
                    int visible = _getVisibleRows();
                    if (visible > 0 && visible < height)
                    {
                        return visible;
                    }
                }
                catch
                {
                    // Ignore external API errors.
                }
            }

            return height;
        }

        public static bool IsProtectedSpecialSlot(Inventory inv, Vector2i pos)
        {
            if (pos.x < 0 || pos.y < 0)
            {
                return false;
            }

            if (pos.y >= GetRegularInventoryHeight(inv))
            {
                return true;
            }

            EnsureInitialized();
            if (_isSlotCell != null)
            {
                try
                {
                    string slotId = string.Empty;
                    return _isSlotCell(pos.x, pos.y, ref slotId);
                }
                catch
                {
                    return false;
                }
            }

            return false;
        }

        private static void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Assembly asm = assemblies[i];
                if (!string.Equals(asm.GetName().Name, "EquipmentAndQuickSlots", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Type? apiType = asm.GetType("EquipmentAndQuickSlots.API", throwOnError: false);
                if (apiType == null)
                {
                    break;
                }

                MethodInfo? visibleRowsMethod = apiType.GetMethod("GetVisibleRows", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                if (visibleRowsMethod != null && visibleRowsMethod.ReturnType == typeof(int))
                {
                    _getVisibleRows = (Func<int>)Delegate.CreateDelegate(typeof(Func<int>), visibleRowsMethod);
                }

                MethodInfo? isSlotCellMethod = apiType.GetMethod("IsSlotCell", BindingFlags.Public | BindingFlags.Static);
                if (isSlotCellMethod != null && isSlotCellMethod.ReturnType == typeof(bool))
                {
                    _isSlotCell = (IsSlotCellDelegate)Delegate.CreateDelegate(typeof(IsSlotCellDelegate), isSlotCellMethod);
                }

                break;
            }
        }
    }
}
