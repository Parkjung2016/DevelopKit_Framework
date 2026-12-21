using System;
using PJDev.DevelopKit.Framework.InventorySystem.Runtime;
using UnityEngine;

namespace PJDev.DevelopKit.Framework.EquipmentSystem.Runtime
{
    [Serializable]
    public struct EquipmentItemProfileEntry
    {
        public int ItemId;
        public string SlotCategory;
    }

    [CreateAssetMenu(fileName = "SO_EquipmentSetup", menuName = "PJDev/EquipmentSystem/Setup")]
    public class EquipmentSetupSO : ScriptableObject
    {
        [field: SerializeField] public string ContainerId { get; set; } = "equipment";
        [field: SerializeField] public ContainerKind Kind { get; set; } = ContainerKind.Equipment;
        [field: SerializeField] public int SlotCount { get; set; } = 6;
        [field: SerializeField] public ItemType EquipmentItemType { get; set; } = ItemType.Equipment;
        [field: SerializeField] public string EquipmentTagPrefix { get; set; } = "equip.";
        [field: SerializeField] public string[] SlotCategories { get; set; } = EquipmentSlotLayout.CreateDefaults();
        [field: SerializeField] public EquipmentItemProfileEntry[] ItemProfileOverrides { get; set; } = Array.Empty<EquipmentItemProfileEntry>();

        public int EffectiveSlotCount => EquipmentSlotLayout.GetSlotCount(SlotCount);

        public void Normalize()
        {
            SlotCount = EffectiveSlotCount;
            SlotCategories = CreateSlotCategorySnapshot();
        }

        public string[] CreateSlotCategorySnapshot() =>
            EquipmentSlotLayout.CreateSnapshot(SlotCategories, EffectiveSlotCount);

        public IEquipmentItemProfileSource CreateProfileSource(IItemDatabase itemDatabase = null)
        {
            IEquipmentItemProfileSource overrideSource = CreateOverrideProfileSource();
            IEquipmentItemProfileSource catalogSource = ItemCatalog.Resolve(itemDatabase) is IItemCatalog catalog
                ? new CatalogTagEquipmentProfileSource(catalog, EquipmentTagPrefix)
                : null;

            if (overrideSource == null)
                return catalogSource ?? NullEquipmentProfileSource.Instance;

            return catalogSource == null
                ? overrideSource
                : new CompositeEquipmentProfileSource(overrideSource, catalogSource);
        }

        public InventoryContainerDescriptor CreateDescriptor(IEquipmentItemProfileSource profileSource = null)
        {
            IEquipmentItemProfileSource resolvedProfile = profileSource ?? CreateProfileSource();
            return CreateDescriptor(resolvedProfile, CreateSlotCategorySnapshot());
        }

        public InventoryContainer CreateContainer(IEquipmentItemProfileSource profileSource = null) =>
            CreateContainer(null, profileSource);

        public InventoryContainer CreateContainer(
            IItemDatabase itemDatabase,
            IEquipmentItemProfileSource profileSource = null)
        {
            IItemDatabase resolvedDatabase = ItemCatalog.Resolve(itemDatabase);
            IEquipmentItemProfileSource resolvedProfile =
                profileSource ?? CreateProfileSource(resolvedDatabase);
            string[] slotCategories = CreateSlotCategorySnapshot();
            InventoryContainerDescriptor descriptor = CreateDescriptor(
                resolvedProfile,
                slotCategories);

            return new InventoryContainer(EffectiveSlotCount, resolvedDatabase, descriptor);
        }

        public bool TryGetSlotCategory(int equipSlotIndex, out string slotCategory) =>
            EquipmentSlotLayout.TryGetCategory(SlotCategories, EffectiveSlotCount, equipSlotIndex, out slotCategory);

        private InventoryContainerDescriptor CreateDescriptor(
            IEquipmentItemProfileSource profileSource,
            string[] slotCategories)
        {
            var slotRule = new EquipmentSlotRule(
                slotCategories,
                profileSource,
                EquipmentItemType);
            return new InventoryContainerDescriptor(ContainerId, Kind, slotRule);
        }

        private IEquipmentItemProfileSource CreateOverrideProfileSource()
        {
            if (ItemProfileOverrides == null || ItemProfileOverrides.Length == 0)
                return null;

            var categoriesByItemId = new System.Collections.Generic.Dictionary<int, string>(
                ItemProfileOverrides.Length);
            for (int i = 0; i < ItemProfileOverrides.Length; i++)
            {
                EquipmentItemProfileEntry entry = ItemProfileOverrides[i];
                if (entry.ItemId > 0 && !string.IsNullOrEmpty(entry.SlotCategory))
                    categoriesByItemId[entry.ItemId] = entry.SlotCategory;
            }

            return categoriesByItemId.Count == 0
                ? null
                : new DictionaryEquipmentProfileSource(categoriesByItemId);
        }

#if UNITY_EDITOR
        private void OnValidate() => Normalize();
#endif
    }

#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal sealed class NullEquipmentProfileSource : IEquipmentItemProfileSource
    {
        public static readonly NullEquipmentProfileSource Instance = new();

        public bool TryGetSlotCategory(
            int itemId,
            in ItemDefinition definition,
            out string slotCategory)
        {
            slotCategory = null;
            return false;
        }
    }
}
