#nullable enable
using HarmonyLib;
using VikingUpgrades.Configuration;
using VikingUpgrades.Core;
using VikingUpgrades.UI;

namespace VikingUpgrades.Patches
{
    /// <summary>
    /// Carries forged trait data across Valheim's item-replacement upgrade flow in
    /// <see cref="InventoryGui.DoCrafting"/> and opens the post-click trait choice modal.
    /// </summary>
    [HarmonyPatch(typeof(InventoryGui))]
    internal static class CraftingUpgradePatch
    {
        private struct CraftUpgradeState
        {
            public ItemDrop.ItemData? OldItem;
            public Vector2i GridPos;
            public int OldQuality;
        }

        [HarmonyPatch("DoCrafting")]
        [HarmonyPrefix]
        private static void PrefixDoCrafting(ItemDrop.ItemData? ___m_craftUpgradeItem, out CraftUpgradeState __state)
        {
            __state = default;
            if (!ModConfig.ModEnabled.Value || ___m_craftUpgradeItem == null) return;

            __state = new CraftUpgradeState
            {
                OldItem = ___m_craftUpgradeItem,
                GridPos = ___m_craftUpgradeItem.m_gridPos,
                OldQuality = ___m_craftUpgradeItem.m_quality
            };
        }

        [HarmonyPatch("DoCrafting")]
        [HarmonyPostfix]
        private static void PostfixDoCrafting(Player player, CraftUpgradeState __state)
        {
            if (!ModConfig.ModEnabled.Value || __state.OldItem == null || player == null) return;

            var inv = player.GetInventory();
            if (inv == null) return;

            ItemDrop.ItemData? newItem = inv.GetItemAt(__state.GridPos.x, __state.GridPos.y);
            if (newItem == null || ReferenceEquals(newItem, __state.OldItem) || newItem.m_quality <= __state.OldQuality)
            {
                return;
            }

            ItemUpgradeData.CopyUpgradeData(__state.OldItem, newItem);
            int gained = newItem.m_quality - __state.OldQuality;
            ItemUpgradeData.SetPendingPicks(newItem, ItemUpgradeData.GetPendingPicks(newItem) + gained);

            UpgradeChoiceModal.ShowForItem(newItem, player);
        }

        [HarmonyPatch(nameof(InventoryGui.Hide))]
        [HarmonyPrefix]
        private static bool PrefixHide()
        {
            if (UpgradeChoiceModal.IsOpen)
            {
                UpgradeChoiceModal.AcceptFirstAndClose();
                return false;
            }
            return true;
        }
    }
}
