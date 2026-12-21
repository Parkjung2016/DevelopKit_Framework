using System;
using PJDev.DevelopKit.Framework.InventorySystem.Runtime;

namespace PJDev.DevelopKit.Framework.EquipmentSystem.Runtime
{
    public sealed partial class EquipmentSystem
    {
        /// <summary>가방을 거치지 않고 빈 장비 슬롯에 새 아이템을 하나 장착합니다.</summary>
        public InventoryChangeResult TryEquipItem(int itemId, int equipSlotIndex)
        {
            if (!TryGetEquipmentContainer(out InventoryContainer container))
                return InventoryChangeResult.Fail(InventoryChangeType.Add, InventoryFailReason.ContainerNotFound,
                    itemId, 1, primarySlotIndex: equipSlotIndex);

            if (!container.TryGetSlot(equipSlotIndex, out InventorySlot slot))
                return InventoryChangeResult.Fail(InventoryChangeType.Add, InventoryFailReason.InvalidSlotIndex,
                    itemId, 1, primarySlotIndex: equipSlotIndex);

            if (!slot.IsEmpty)
                return InventoryChangeResult.Fail(InventoryChangeType.Add, InventoryFailReason.NoSpace,
                    itemId, 1, primarySlotIndex: equipSlotIndex);

            InventoryChangeResult result = container.TryAddItemToSlot(equipSlotIndex, itemId, 1);
            ApplySlotResult(container, equipSlotIndex, slot.Stack, null, -1, result, equipping: true);
            return result;
        }

        public InventoryChangeResult TryEquipFromContainer(
            string sourceContainerId,
            int sourceSlotIndex,
            int equipSlotIndex)
        {
            if (string.Equals(sourceContainerId, equipmentContainerId, StringComparison.Ordinal))
                return TrySwapEquippedSlots(sourceSlotIndex, equipSlotIndex);

            if (!TryGetEquipmentContainer(out InventoryContainer equipmentContainer))
                return InventoryChangeResult.Fail(InventoryChangeType.Move, InventoryFailReason.ContainerNotFound, secondarySlotIndex: equipSlotIndex);

            if (!equipmentContainer.TryGetSlot(equipSlotIndex, out InventorySlot equipSlot))
                return InventoryChangeResult.Fail(InventoryChangeType.Move, InventoryFailReason.InvalidSlotIndex, secondarySlotIndex: equipSlotIndex);

            InventoryChangeResult result = group.TryMoveBetween(sourceContainerId, sourceSlotIndex, equipmentContainerId, equipSlotIndex);
            ApplySlotResult(equipmentContainer, equipSlotIndex, equipSlot.Stack, sourceContainerId, sourceSlotIndex, result, equipping: true);
            return result;
        }

        /// <summary>장비를 가방에 돌려보내지 않고 슬롯에서 제거합니다.</summary>
        public InventoryChangeResult TryUnequip(int equipSlotIndex)
        {
            if (!TryGetEquipmentContainer(out InventoryContainer container))
                return InventoryChangeResult.Fail(InventoryChangeType.Clear, InventoryFailReason.ContainerNotFound,
                    primarySlotIndex: equipSlotIndex);

            if (!container.TryGetSlot(equipSlotIndex, out InventorySlot slot))
                return InventoryChangeResult.Fail(InventoryChangeType.Clear, InventoryFailReason.InvalidSlotIndex,
                    primarySlotIndex: equipSlotIndex);

            InventoryChangeResult result = container.ClearSlot(equipSlotIndex);
            ApplySlotResult(container, equipSlotIndex, slot.Stack, null, -1, result, equipping: false);
            return result;
        }

        public InventoryChangeResult TryUnequipToContainer(
            int equipSlotIndex,
            string targetContainerId,
            int targetSlotIndex)
        {
            if (string.Equals(targetContainerId, equipmentContainerId, StringComparison.Ordinal))
                return TrySwapEquippedSlots(equipSlotIndex, targetSlotIndex);

            if (!TryGetEquipmentContainer(out InventoryContainer equipmentContainer))
                return InventoryChangeResult.Fail(InventoryChangeType.Move, InventoryFailReason.ContainerNotFound, primarySlotIndex: equipSlotIndex);

            if (!equipmentContainer.TryGetSlot(equipSlotIndex, out InventorySlot equipSlot) || equipSlot.IsEmpty)
                return InventoryChangeResult.Fail(InventoryChangeType.Move, InventoryFailReason.NoChange, primarySlotIndex: equipSlotIndex);

            InventoryChangeResult result = group.TryMoveBetween(
                equipmentContainerId,
                equipSlotIndex,
                targetContainerId,
                targetSlotIndex);
            ApplySlotResult(equipmentContainer, equipSlotIndex, equipSlot.Stack, targetContainerId, targetSlotIndex, result, equipping: false);
            return result;
        }

        public InventoryChangeResult TryUnequipToFirstAvailable(int equipSlotIndex, string targetContainerId)
        {
            if (!group.TryGetContainer(targetContainerId, out InventoryContainer targetContainer))
                return InventoryChangeResult.Fail(InventoryChangeType.Move, InventoryFailReason.ContainerNotFound, primarySlotIndex: equipSlotIndex);

            int emptySlot = targetContainer.GetFirstEmptySlotIndex();
            if (emptySlot < 0)
                return InventoryChangeResult.Fail(InventoryChangeType.Move, InventoryFailReason.NoSpace, primarySlotIndex: equipSlotIndex);

            return TryUnequipToContainer(equipSlotIndex, targetContainerId, emptySlot);
        }

        public InventoryChangeResult TrySwapEquippedSlots(int equipSlotA, int equipSlotB)
        {
            if (!TryGetEquipmentContainer(out InventoryContainer equipmentContainer))
                return InventoryChangeResult.Fail(InventoryChangeType.Swap, InventoryFailReason.ContainerNotFound);

            if (!equipmentContainer.TryGetSlot(equipSlotA, out InventorySlot slotA))
                return InventoryChangeResult.Fail(InventoryChangeType.Swap, InventoryFailReason.InvalidSlotIndex, primarySlotIndex: equipSlotA, secondarySlotIndex: equipSlotB);

            if (!equipmentContainer.TryGetSlot(equipSlotB, out InventorySlot slotB))
                return InventoryChangeResult.Fail(InventoryChangeType.Swap, InventoryFailReason.InvalidSlotIndex, primarySlotIndex: equipSlotA, secondarySlotIndex: equipSlotB);

            ItemStack previousA = slotA.Stack;
            ItemStack previousB = slotB.Stack;

            InventoryChangeResult result = group.TrySwapBetween(equipmentContainerId, equipSlotA, equipmentContainerId, equipSlotB);
            if (!result.Success)
                return result;

            if (!equipmentContainer.TryGetSlot(equipSlotA, out slotA)
                || !equipmentContainer.TryGetSlot(equipSlotB, out slotB))
                return result;

            ApplySlotTransition(equipSlotA, previousA, slotA.Stack);
            ApplySlotTransition(equipSlotB, previousB, slotB.Stack);
            RaiseChanged(
                EquipmentChangeType.Swap,
                equipSlotA,
                previousA,
                slotA.Stack,
                equipmentContainerId,
                equipSlotB,
                result);

            return result;
        }

    }
}
