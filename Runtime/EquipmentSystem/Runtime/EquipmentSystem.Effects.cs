using PJDev.DevelopKit.Framework.InventorySystem.Runtime;

namespace PJDev.DevelopKit.Framework.EquipmentSystem.Runtime
{
    public sealed partial class EquipmentSystem
    {
        private void ApplyMoveResult(
            InventoryContainer container,
            int equipSlotIndex,
            in ItemStack previousStack,
            string otherContainerId,
            int otherSlotIndex,
            in InventoryChangeResult result,
            bool equipping)
        {
            if (!result.Success || !container.TryGetSlot(equipSlotIndex, out InventorySlot currentSlot))
                return;

            ItemStack currentStack = currentSlot.Stack;
            EquipmentChangeType change = equipping
                ? (previousStack.IsEmpty ? EquipmentChangeType.Equip : EquipmentChangeType.Swap)
                : (currentStack.IsEmpty ? EquipmentChangeType.Unequip : EquipmentChangeType.Swap);
            ApplySlotTransition(equipSlotIndex, previousStack, currentStack);
            RaiseChanged(change, equipSlotIndex, previousStack, currentStack, otherContainerId, otherSlotIndex, result);
        }

        private void ApplySlotTransition(
            int equipSlotIndex,
            in ItemStack previousStack,
            in ItemStack currentStack)
        {
            if (!previousStack.IsEmpty)
                ApplyUnequipEffect(equipSlotIndex, previousStack);

            if (!currentStack.IsEmpty
                && group.ItemDatabase.TryGetDefinition(currentStack.ItemId, out ItemDefinition definition))
            {
                effectApplier.OnEquipped(equipSlotIndex, currentStack, definition);
            }
        }

        private void ApplyUnequipEffect(int equipSlotIndex, in ItemStack previousStack)
        {
            if (previousStack.IsEmpty)
                return;

            if (!group.ItemDatabase.TryGetDefinition(previousStack.ItemId, out ItemDefinition definition))
                definition = new ItemDefinition(previousStack.ItemId);

            effectApplier.OnUnequipped(equipSlotIndex, previousStack, definition);
        }

        private void RaiseChanged(
            EquipmentChangeType changeType,
            int equipSlotIndex,
            in ItemStack previousStack,
            in ItemStack currentStack,
            string sourceContainerId,
            int sourceSlotIndex,
            in InventoryChangeResult inventoryResult)
        {
            OnEquipmentChanged?.Invoke(new EquipmentChangeEventArgs(
                changeType,
                equipSlotIndex,
                previousStack,
                currentStack,
                equipmentContainerId,
                sourceContainerId,
                sourceSlotIndex,
                inventoryResult));
        }
    }
}
