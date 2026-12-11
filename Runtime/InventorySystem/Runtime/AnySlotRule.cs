namespace PJDev.DevelopKit.Framework.InventorySystem.Runtime
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public sealed class AnySlotRule : ISlotRule
    {
        public static readonly AnySlotRule Instance = new();

        public bool CanAccept(int slotIndex, in ItemDefinition definition) => true;
    }
}
