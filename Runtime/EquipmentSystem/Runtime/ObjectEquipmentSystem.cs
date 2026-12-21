using System;
using PJDev.DevelopKit.BasicTemplate.Runtime;
using PJDev.DevelopKit.Framework.InventorySystem.Runtime;
using UnityEngine;

namespace PJDev.DevelopKit.Framework.EquipmentSystem.Runtime
{
    [AddComponentMenu("PJDev/Framework/Object Equipment System")]
    [DisallowMultipleComponent]
    public class ObjectEquipmentSystem : MonoBehaviour
    {
        [SerializeField] private ObjectInventorySystem inventory;
        [SerializeField] private EquipmentSetupSO setup;
        [Tooltip("Optional. Searches this character's hierarchy when Inventory is not assigned.")]
        [SerializeField] private Transform characterRoot;
        [Tooltip("Optional. Used for equipment visuals when no effect applier is supplied in code.")]
        [SerializeField] private ObjectEquipmentVisualHost visualHost;

        private EquipmentSystem equipment;
        private ObjectEquipmentVisualHost activeVisualHost;
        private bool ownsVisualEffects;

        public ObjectInventorySystem Inventory => inventory;
        public EquipmentSetupSO Setup => setup;
        public EquipmentSystem Equipment => equipment;
        public IReadOnlyEquipment ReadOnlyEquipment => equipment;
        public bool IsInitialized => equipment != null;
        public string InitializationError { get; private set; }

        public event Action<EquipmentChangeEventArgs> OnEquipmentChanged;

        /// <summary>Inventory와 장비 설정을 연결해 런타임 장비 시스템을 준비합니다.</summary>
        public void Initialize(
            ObjectInventorySystem inventorySystem = null,
            EquipmentSetupSO setupAsset = null,
            IEquipmentEffectApplier effectApplier = null)
        {
            ReleaseRuntime();
            InitializationError = null;

            ObjectInventorySystem resolvedInventory = inventorySystem != null
                ? inventorySystem
                : inventory != null ? inventory : FindInventory();
            EquipmentSetupSO resolvedSetup = setupAsset != null ? setupAsset : setup;

            if (resolvedSetup == null)
            {
                ReportInitializationError("No Equipment Setup assigned.");
                return;
            }

            if (resolvedInventory != null && !resolvedInventory.IsInitialized && resolvedInventory.Setup != null)
                resolvedInventory.Initialize();

            if (resolvedInventory == null || !resolvedInventory.IsInitialized)
            {
                ReportInitializationError(resolvedInventory == null
                    ? "No Inventory system found. Assign Inventory or Character Root."
                    : "Inventory is not initialized. Check its Inventory Setup.");
                return;
            }

            if (string.IsNullOrWhiteSpace(resolvedSetup.ContainerId))
            {
                ReportInitializationError("Equipment Setup has no Container ID.");
                return;
            }

            InventoryGroup group = resolvedInventory.Group;
            if (string.Equals(resolvedInventory.ContainerId, resolvedSetup.ContainerId, StringComparison.Ordinal))
            {
                ReportInitializationError("Equipment Container ID matches the primary Inventory. Use a separate ID.");
                return;
            }

            if (!group.TryGetContainer(resolvedSetup.ContainerId, out _))
                group.RegisterContainer(resolvedSetup.CreateContainer(group.ItemDatabase));

            activeVisualHost = visualHost != null ? visualHost : FindVisualHost();
            ownsVisualEffects = effectApplier == null && activeVisualHost != null;
            if (ownsVisualEffects)
                effectApplier = EquipmentVisualEffectApplier.ForHost(activeVisualHost);

            var service = new EquipmentSystem(
                group,
                resolvedSetup,
                effectApplier);
            service.OnEquipmentChanged += HandleEquipmentChanged;

            inventory = resolvedInventory;
            setup = resolvedSetup;
            equipment = service;
        }

        public void Clear() => ReleaseRuntime();

        /// <summary>가방을 거치지 않고 빈 장비 슬롯에 새 아이템을 하나 장착합니다.</summary>
        public InventoryChangeResult TryEquipItem(int itemId, int equipSlotIndex)
        {
            if (!TryGetRuntime(out EquipmentSystem service, out _))
                return CreateNotReadyResult(InventoryChangeType.Add);

            return Complete(service.TryEquipItem(itemId, equipSlotIndex));
        }

        /// <summary>슬롯 카테고리로 새 아이템을 장착합니다. 같은 카테고리가 여러 개면 occurrence로 구분합니다.</summary>
        public InventoryChangeResult TryEquipItem(int itemId, string slotCategory, int occurrence = 0)
        {
            if (!TryGetRuntime(out EquipmentSystem service, out _))
                return CreateNotReadyResult(InventoryChangeType.Add);

            if (!TryGetEquipSlotIndex(slotCategory, out int index, occurrence))
                return InventoryChangeResult.Fail(InventoryChangeType.Add, InventoryFailReason.InvalidSlotIndex, itemId, 1);

            return Complete(service.TryEquipItem(itemId, index));
        }

        /// <summary>설정에서 같은 카테고리의 슬롯을 찾습니다. occurrence는 0부터 시작합니다.</summary>
        public bool TryGetEquipSlotIndex(string slotCategory, out int index, int occurrence = 0)
        {
            index = -1;
            if (equipment == null || setup == null || slotCategory == null || occurrence < 0)
                return false;

            int slotCount = equipment.SlotCount;
            for (int i = 0; i < slotCount; i++)
            {
                if (!setup.TryGetSlotCategory(i, out string category) ||
                    !string.Equals(category, slotCategory, StringComparison.Ordinal) || occurrence-- != 0)
                    continue;

                index = i;
                return true;
            }

            return false;
        }

        private void ReportInitializationError(string message)
        {
            InitializationError = message;
            CDebug.LogWarning($"ObjectEquipmentSystem : {message}");
        }

        public InventoryChangeResult TryEquipFromInventory(int inventorySlotIndex, int equipSlotIndex)
        {
            if (!TryGetRuntime(out EquipmentSystem service, out ObjectInventorySystem currentInventory))
                return CreateNotReadyResult(InventoryChangeType.Move);

            return Complete(service.TryEquipFromContainer(
                currentInventory.ContainerId,
                inventorySlotIndex,
                equipSlotIndex));
        }

        /// <summary>가방의 지정 슬롯에서 카테고리로 찾은 장비 슬롯에 장착합니다.</summary>
        public InventoryChangeResult TryEquipFromInventory(int inventorySlotIndex, string slotCategory, int occurrence = 0)
        {
            if (!TryGetRuntime(out _, out _))
                return CreateNotReadyResult(InventoryChangeType.Move);

            return TryGetEquipSlotIndex(slotCategory, out int index, occurrence)
                ? TryEquipFromInventory(inventorySlotIndex, index)
                : InventoryChangeResult.Fail(InventoryChangeType.Move, InventoryFailReason.InvalidSlotIndex,
                    primarySlotIndex: inventorySlotIndex);
        }

        /// <summary>장비를 가방에 돌려보내지 않고 슬롯에서 제거합니다.</summary>
        public InventoryChangeResult TryUnequip(int equipSlotIndex)
        {
            if (!TryGetRuntime(out EquipmentSystem service, out _))
                return CreateNotReadyResult(InventoryChangeType.Clear);

            return Complete(service.TryUnequip(equipSlotIndex));
        }

        /// <summary>카테고리로 찾은 슬롯에서 장비를 제거하고 가방에는 넣지 않습니다.</summary>
        public InventoryChangeResult TryUnequip(string slotCategory, int occurrence = 0)
        {
            if (!TryGetRuntime(out _, out _))
                return CreateNotReadyResult(InventoryChangeType.Clear);

            return TryGetEquipSlotIndex(slotCategory, out int index, occurrence)
                ? TryUnequip(index)
                : InventoryChangeResult.Fail(InventoryChangeType.Clear, InventoryFailReason.InvalidSlotIndex);
        }

        public InventoryChangeResult TryUnequipToInventory(int equipSlotIndex, int inventorySlotIndex)
        {
            if (!TryGetRuntime(out EquipmentSystem service, out ObjectInventorySystem currentInventory))
                return CreateNotReadyResult(InventoryChangeType.Move);

            return Complete(service.TryUnequipToContainer(
                equipSlotIndex,
                currentInventory.ContainerId,
                inventorySlotIndex));
        }

        /// <summary>카테고리로 찾은 슬롯의 장비를 가방의 지정 슬롯으로 옮깁니다.</summary>
        public InventoryChangeResult TryUnequipToInventory(string slotCategory, int inventorySlotIndex, int occurrence = 0)
        {
            if (!TryGetRuntime(out _, out _))
                return CreateNotReadyResult(InventoryChangeType.Move);

            return TryGetEquipSlotIndex(slotCategory, out int index, occurrence)
                ? TryUnequipToInventory(index, inventorySlotIndex)
                : InventoryChangeResult.Fail(InventoryChangeType.Move, InventoryFailReason.InvalidSlotIndex,
                    secondarySlotIndex: inventorySlotIndex);
        }

        public InventoryChangeResult TryUnequipToFirstInventorySlot(int equipSlotIndex)
        {
            if (!TryGetRuntime(out EquipmentSystem service, out ObjectInventorySystem currentInventory))
                return CreateNotReadyResult(InventoryChangeType.Move);

            return Complete(service.TryUnequipToFirstAvailable(
                equipSlotIndex,
                currentInventory.ContainerId));
        }

        /// <summary>카테고리로 찾은 슬롯의 장비를 가방의 첫 빈 슬롯으로 옮깁니다.</summary>
        public InventoryChangeResult TryUnequipToFirstInventorySlot(string slotCategory, int occurrence = 0)
        {
            if (!TryGetRuntime(out _, out _))
                return CreateNotReadyResult(InventoryChangeType.Move);

            return TryGetEquipSlotIndex(slotCategory, out int index, occurrence)
                ? TryUnequipToFirstInventorySlot(index)
                : InventoryChangeResult.Fail(InventoryChangeType.Move, InventoryFailReason.InvalidSlotIndex);
        }

        public InventoryChangeResult TrySwapEquippedSlots(int equipSlotA, int equipSlotB)
        {
            if (!TryGetRuntime(out EquipmentSystem service, out _))
                return CreateNotReadyResult(InventoryChangeType.Swap);

            return Complete(service.TrySwapEquippedSlots(equipSlotA, equipSlotB));
        }

        private void Start()
        {
            if (setup != null && equipment == null)
                Initialize();
        }

        private ObjectInventorySystem FindInventory()
        {
            if (TryGetComponent(out ObjectInventorySystem local))
                return local;

            return characterRoot != null
                ? characterRoot.GetComponentInChildren<ObjectInventorySystem>(true)
                : this.GetComponentInHierarchy<ObjectInventorySystem>(true);
        }

        private ObjectEquipmentVisualHost FindVisualHost()
        {
            if (TryGetComponent(out ObjectEquipmentVisualHost local))
                return local;

            return characterRoot != null
                ? characterRoot.GetComponentInChildren<ObjectEquipmentVisualHost>(true)
                : this.GetComponentInHierarchy<ObjectEquipmentVisualHost>(true);
        }

        private InventoryChangeResult Complete(InventoryChangeResult result)
        {
            if (result.Success)
                inventory.NotifyChangeResult(result);

            return result;
        }

        private bool TryGetRuntime(
            out EquipmentSystem service,
            out ObjectInventorySystem currentInventory)
        {
            service = equipment;
            currentInventory = inventory;
            return service != null && currentInventory != null;
        }

        private static InventoryChangeResult CreateNotReadyResult(InventoryChangeType changeType)
        {
            CDebug.LogWarning("ObjectEquipmentSystem : not initialized.");
            return InventoryChangeResult.Fail(changeType, InventoryFailReason.DatabaseNotReady);
        }

        private void HandleEquipmentChanged(EquipmentChangeEventArgs args)
        {
            if (!ownsVisualEffects && args.ChangeType == EquipmentChangeType.Unequip &&
                args.CurrentStack.IsEmpty && activeVisualHost != null)
                activeVisualHost.Controller?.Unequip(args.EquipSlotIndex);

            OnEquipmentChanged?.Invoke(args);
        }

        private void ReleaseRuntime()
        {
            if (equipment != null)
                equipment.OnEquipmentChanged -= HandleEquipmentChanged;

            equipment = null;
            if (ownsVisualEffects && activeVisualHost != null)
                activeVisualHost.Controller?.ClearAll();
            activeVisualHost = null;
            ownsVisualEffects = false;
        }

        private void OnDestroy() => ReleaseRuntime();
    }
}
