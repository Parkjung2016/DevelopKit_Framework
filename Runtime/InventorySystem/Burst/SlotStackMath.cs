using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("PJDev.DevelopKit.Framework.InventorySystem.Runtime")]

namespace PJDev.DevelopKit.Framework.InventorySystem.Burst
{
    internal static class SlotStackMath
    {
        // 실제 추가와 시뮬레이션 모두 같은 규칙으로 슬롯을 채웁니다.
        internal static int Add(ref SlotData slot, int itemId, int amount, int maxStackSize)
        {
            if (itemId <= 0 || amount <= 0 || maxStackSize <= 0)
                return amount;

            if (slot.IsEmpty)
            {
                int added = amount < maxStackSize ? amount : maxStackSize;
                slot.ItemId = itemId;
                slot.Count = added;
                return amount - added;
            }

            if (slot.ItemId != itemId || slot.InstanceId != 0)
                return amount;

            int space = maxStackSize - slot.Count;
            if (space <= 0)
                return amount;

            int addable = amount < space ? amount : space;
            slot.Count += addable;
            return amount - addable;
        }

        internal static int Remove(ref SlotData slot, int amount)
        {
            if (slot.IsEmpty || amount <= 0)
                return 0;

            int removed = amount < slot.Count ? amount : slot.Count;
            slot.Count -= removed;
            if (slot.Count <= 0)
                slot = SlotData.Empty;

            return removed;
        }
    }
}
