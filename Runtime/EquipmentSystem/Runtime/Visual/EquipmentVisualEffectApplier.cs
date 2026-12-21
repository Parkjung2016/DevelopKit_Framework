using PJDev.DevelopKit.Framework.InventorySystem.Runtime;

namespace PJDev.DevelopKit.Framework.EquipmentSystem.Runtime
{
    /// <summary><see cref="EquipmentVisualController"/>를 <see cref="IEquipmentEffectApplier"/>에 연결합니다.</summary>
    public sealed class EquipmentVisualEffectApplier : IEquipmentEffectApplier
    {
        private readonly EquipmentVisualController visualController;
        private readonly ObjectEquipmentVisualHost visualHost;

        public EquipmentVisualEffectApplier(EquipmentVisualController visualController)
        {
            this.visualController = visualController;
        }

        private EquipmentVisualEffectApplier(ObjectEquipmentVisualHost visualHost) =>
            this.visualHost = visualHost;

        internal static EquipmentVisualEffectApplier ForHost(ObjectEquipmentVisualHost host) => new(host);

        private EquipmentVisualController Controller => visualHost != null ? visualHost.Controller : visualController;

        public void OnEquipped(int equipSlotIndex, in ItemStack stack, in ItemDefinition definition) =>
            Controller?.Equip(equipSlotIndex, stack, definition);

        public void OnUnequipped(int equipSlotIndex, in ItemStack stack, in ItemDefinition definition) =>
            Controller?.Unequip(equipSlotIndex);
    }
}
