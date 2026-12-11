using PJDev.DevelopKit.Framework.InventorySystem.Runtime;

namespace PJDev.DevelopKit.Framework.EquipmentSystem.Runtime
{
    public interface IEquipmentEffectApplier
    {
        void OnEquipped(int equipSlotIndex, in ItemStack stack, in ItemDefinition definition);

        void OnUnequipped(int equipSlotIndex, in ItemStack stack, in ItemDefinition definition);
    }

#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal sealed class NullEquipmentEffectApplier : IEquipmentEffectApplier
    {
        public static readonly NullEquipmentEffectApplier Instance = new();

        public void OnEquipped(int equipSlotIndex, in ItemStack stack, in ItemDefinition definition)
        {
        }

        public void OnUnequipped(int equipSlotIndex, in ItemStack stack, in ItemDefinition definition)
        {
        }
    }
}
