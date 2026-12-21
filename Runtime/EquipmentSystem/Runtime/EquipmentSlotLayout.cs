using System;

namespace PJDev.DevelopKit.Framework.EquipmentSystem.Runtime
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static class EquipmentSlotLayout
    {
        private static readonly string[] DefaultCategories =
        {
            EquipmentSlotCategories.Weapon,
            EquipmentSlotCategories.Head,
            EquipmentSlotCategories.Chest,
            EquipmentSlotCategories.Hands,
            EquipmentSlotCategories.Feet,
            EquipmentSlotCategories.Ring
        };

        internal static int GetSlotCount(int configuredCount) => Math.Max(1, configuredCount);

        internal static string[] CreateDefaults() => (string[])DefaultCategories.Clone();

        internal static string[] CreateSnapshot(string[] configured, int count)
        {
            string[] source = ResolveCategories(configured);
            var snapshot = new string[count];
            int copyCount = Math.Min(source.Length, count);
            Array.Copy(source, snapshot, copyCount);
            Array.Fill(snapshot, EquipmentSlotCategories.Any, copyCount, count - copyCount);
            return snapshot;
        }

        internal static bool TryGetCategory(string[] configured, int count, int index, out string category)
        {
            category = EquipmentSlotCategories.Any;
            if ((uint)index >= (uint)count)
                return false;

            string[] source = ResolveCategories(configured);
            if (index < source.Length)
                category = source[index];

            return true;
        }

        private static string[] ResolveCategories(string[] configured) =>
            configured != null && configured.Length > 0 ? configured : DefaultCategories;
    }
}
