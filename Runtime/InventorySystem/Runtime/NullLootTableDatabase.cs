namespace PJDev.DevelopKit.Framework.InventorySystem.Runtime
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public sealed class NullLootTableDatabase : ILootTableDatabase
    {
        public static readonly NullLootTableDatabase Instance = new();

        private NullLootTableDatabase() { }

        public bool TryGetTable(string tableId, out LootTableDefinition table)
        {
            table = default;
            return false;
        }
    }
}
