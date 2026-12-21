using NUnit.Framework;
using PJDev.DevelopKit.Framework.EquipmentSystem.Runtime;
using PJDev.DevelopKit.Framework.InventorySystem.Runtime;
using PJDev.DevelopKit.Framework.SocketSystem.Runtime;
using UnityEditor;
using UnityEngine;
using EquipmentService = PJDev.DevelopKit.Framework.EquipmentSystem.Runtime.EquipmentSystem;

namespace PJDev.DevelopKit.Framework.EquipmentSystem.Tests
{
    [TestFixture]
    public sealed class EquipmentSystemTests
    {
        private InventoryGroup group;
        private InventoryContainer main;
        private InventoryContainer equipment;
        private EquipmentService equipmentSystem;
        private EquipmentSetupSO setup;
        private RecordingEffectApplier effectApplier;

        [SetUp]
        public void SetUp()
        {
            group = EquipmentTestFixtures.CreateGroup();
            group.TryGetContainer("main", out main);
            group.TryGetContainer("equipment", out equipment);

            setup = UnityEngine.ScriptableObject.CreateInstance<EquipmentSetupSO>();
            setup.ContainerId = "equipment";
            setup.SlotCount = 6;

            effectApplier = new RecordingEffectApplier();
            equipmentSystem = new EquipmentService(group, setup, effectApplier);
        }

        [TearDown]
        public void TearDown()
        {
            group?.Dispose();
            group = null;
            main = null;
            equipment = null;
            equipmentSystem = null;
            effectApplier = null;
            UnityEngine.Object.DestroyImmediate(setup);
            setup = null;
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Initialize_FindsInventoryOnParentOrChild(bool inventoryOnParent)
        {
            var parent = new GameObject("Character");
            var child = new GameObject("Systems");
            child.transform.SetParent(parent.transform);
            var inventorySetup = ScriptableObject.CreateInstance<InventorySetupSO>();
            var config = ScriptableObject.CreateInstance<InventoryConfigSO>();
            inventorySetup.ContainerConfigs = new[] { config };
            try
            {
                var inventory = (inventoryOnParent ? parent : child).AddComponent<ObjectInventorySystem>();
                inventory.Initialize(inventorySetup, registerGlobalCatalogs: false);
                var system = (inventoryOnParent ? child : parent).AddComponent<ObjectEquipmentSystem>();

                system.Initialize(setupAsset: setup);

                Assert.IsTrue(system.IsInitialized);
                Assert.AreSame(inventory, system.Inventory);
                Assert.IsTrue(inventory.Group.TryGetContainer(setup.ContainerId, out InventoryContainer registered));
                Assert.AreEqual(setup.EffectiveSlotCount, registered.SlotCount);

                system.Initialize(setupAsset: setup);

                Assert.IsTrue(inventory.Group.TryGetContainer(setup.ContainerId, out InventoryContainer reused));
                Assert.AreSame(registered, reused);
            }
            finally
            {
                Object.DestroyImmediate(parent);
                Object.DestroyImmediate(inventorySetup);
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void ReadOnlyEquipment_ReportsSlotState()
        {
            IReadOnlyEquipment readOnly = equipmentSystem;

            Assert.AreEqual(6, readOnly.SlotCount);
            Assert.IsFalse(readOnly.IsEquipped(0));

            equipment.TryAddItemToSlot(0, EquipmentTestValues.WeaponItemId, 1);

            Assert.IsTrue(readOnly.IsEquipped(0));
            Assert.IsTrue(readOnly.TryGetEquippedSlot(0, out InventorySlot slot));
            Assert.AreEqual(EquipmentTestValues.WeaponItemId, slot.Stack.ItemId);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EquipAndUnequip_UsesVisualHostWithoutExplicitEffect(bool useSlotCategory)
        {
            var character = new GameObject("Character");
            var socketObject = new GameObject("Hand");
            socketObject.transform.SetParent(character.transform);
            var inventorySetup = ScriptableObject.CreateInstance<InventorySetupSO>();
            var mainConfig = ScriptableObject.CreateInstance<InventoryConfigSO>();
            IItemCatalog previousCatalog = ItemCatalog.IsReady ? ItemCatalog.Current : null;
            try
            {
                ItemCatalog.Set(EquipmentTestItemDatabase.Shared);
                inventorySetup.ContainerConfigs = new[] { mainConfig };
                var inventory = character.AddComponent<ObjectInventorySystem>();
                inventory.Initialize(inventorySetup, registerGlobalCatalogs: false);
                inventory.Group.RegisterContainer(EquipmentTestFixtures.CreateCategorizedEquipmentContainer());

                var socket = socketObject.AddComponent<ObjectSocket>();
                var sockets = character.AddComponent<ObjectSocketSystem>();
                sockets.RebuildSocketCache();
                var host = character.AddComponent<ObjectEquipmentVisualHost>();
                using (var serialized = new SerializedObject(host))
                {
                    serialized.FindProperty("socketSystem").objectReferenceValue = sockets;
                    SerializedProperty bindings = serialized.FindProperty("slotSocketBindings");
                    bindings.arraySize = 1;
                    SerializedProperty binding = bindings.GetArrayElementAtIndex(0);
                    binding.FindPropertyRelative("EquipSlotIndex").intValue = 0;
                    binding.FindPropertyRelative("SocketKey").stringValue = socketObject.name;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                var system = character.AddComponent<ObjectEquipmentSystem>();
                system.Initialize(inventory, setup);
                host.Initialize(setup,
                    new DelegateEquipmentVisualResolver((_, _, _, _) => EquipmentVisualDefinition.FromModelKey("weapon")),
                    new DelegateEquipmentVisualSpawner((in EquipmentVisualSpawnRequest _, EquipmentVisualSpawnCompletedHandler complete) =>
                        complete(SocketItemUtility.FromGameObject(new GameObject("Weapon")))));

                Assert.IsTrue(inventory.TryAddItemToSlot(0, EquipmentTestValues.WeaponItemId, 1).Success);
                const string weapon = EquipmentSlotCategories.Weapon;
                Assert.AreEqual(InventoryFailReason.InvalidSlotIndex,
                    system.TryEquipFromInventory(0, weapon, occurrence: 1).Reason);
                Assert.IsTrue((useSlotCategory
                    ? system.TryEquipFromInventory(0, weapon)
                    : system.TryEquipFromInventory(0, 0)).Success);
                Assert.IsTrue(socket.HasItem);
                Assert.AreEqual(1, socket.transform.childCount);

                if (useSlotCategory)
                {
                    Assert.IsTrue(system.TryUnequipToInventory(weapon, inventorySlotIndex: 2).Success);
                    Assert.AreEqual(EquipmentTestValues.WeaponItemId, inventory.GetSlot(2).Stack.ItemId);
                    Assert.IsTrue(system.TryEquipFromInventory(2, weapon).Success);
                    Assert.IsTrue(system.TryUnequipToFirstInventorySlot(weapon).Success);
                }
                else
                {
                    Assert.IsTrue(system.TryUnequipToFirstInventorySlot(0).Success);
                }
                Assert.IsFalse(socket.HasItem);
                Assert.AreEqual(0, socket.transform.childCount);
            }
            finally
            {
                Object.DestroyImmediate(character);
                Object.DestroyImmediate(inventorySetup);
                Object.DestroyImmediate(mainConfig);
                if (previousCatalog == null)
                    ItemCatalog.Clear();
                else
                    ItemCatalog.Set(previousCatalog);
            }
        }
        [Test]
        public void Unequip_ClearsAnAlreadyAttachedVisualEvenWhenReleaseIsDeferred()
        {
            var character = new GameObject("Character");
            var hand = new GameObject("Hand");
            hand.transform.SetParent(character.transform);
            var weapon = new GameObject("Weapon");
            try
            {
                var socket = hand.AddComponent<ObjectSocket>();
                var sockets = character.AddComponent<ObjectSocketSystem>();
                sockets.RebuildSocketCache();
                using var controller = new EquipmentVisualController(sockets,
                    new[] { new EquipmentVisualSlotSocketBinding { EquipSlotIndex = 0, SocketKey = hand.name } });
                int releaseCount = 0;
                controller.Initialize(setup, null, new DelegateEquipmentVisualSpawner(
                    (in EquipmentVisualSpawnRequest _, EquipmentVisualSpawnCompletedHandler complete) => complete(null),
                    _ => releaseCount++));
                socket.ChangeItem(SocketItemUtility.FromGameObject(weapon), Vector3.zero, Quaternion.identity);

                controller.Unequip(0);
                controller.Unequip(0);

                Assert.IsFalse(socket.HasItem);
                Assert.IsFalse(weapon.activeSelf);
                Assert.IsNull(weapon.transform.parent);
                Assert.AreEqual(1, releaseCount);
            }
            finally
            {
                Object.DestroyImmediate(weapon);
                Object.DestroyImmediate(character);
            }
        }

        [Test]
        public void Constructor_NullSetup_ThrowsArgumentNullException()
        {
            Assert.Throws<System.ArgumentNullException>(() =>
                new EquipmentService(group, (EquipmentSetupSO)null));
        }

        [Test]
        public void TryEquipFromEquipmentContainer_UsesSlotSwapTransition()
        {
            equipment.TryAddItemToSlot(0, EquipmentTestValues.WeaponItemId, 1);

            InventoryChangeResult result = equipmentSystem.TryEquipFromContainer(
                "equipment",
                0,
                5);

            Assert.IsTrue(result.Success);
            Assert.IsTrue(equipment.GetSlot(0).IsEmpty);
            Assert.AreEqual(EquipmentTestValues.WeaponItemId, equipment.GetSlot(5).Stack.ItemId);
            Assert.AreEqual(1, effectApplier.UnequipCount);
            Assert.AreEqual(1, effectApplier.EquipCount);
        }
        [Test]
        public void TryEquipItem_UsesSlotRulesAndPublishesEquipWithoutChangingTheBag()
        {
            int itemId = EquipmentTestValues.WeaponItemId;
            var changes = new System.Collections.Generic.List<EquipmentChangeType>();
            equipmentSystem.OnEquipmentChanged += args => changes.Add(args.ChangeType);
            main.TryAddItemToSlot(0, itemId, 1);

            Assert.AreEqual(InventoryFailReason.SlotRuleDenied, equipmentSystem.TryEquipItem(itemId, 1).Reason);
            Assert.IsTrue(equipmentSystem.TryEquipItem(itemId, 0).Success);
            long equippedInstance = equipment.GetSlot(0).Stack.InstanceId;
            Assert.AreEqual(InventoryFailReason.NoSpace, equipmentSystem.TryEquipItem(itemId, 0).Reason);

            Assert.AreEqual(1, main.GetItemCount(itemId));
            Assert.AreEqual(itemId, equipment.GetSlot(0).Stack.ItemId);
            Assert.AreEqual(equippedInstance, equipment.GetSlot(0).Stack.InstanceId);
            Assert.AreEqual(1, effectApplier.EquipCount);
            CollectionAssert.AreEqual(new[] { EquipmentChangeType.Equip }, changes);
        }

        [Test]
        public void MoveBetweenEquipmentAndInventory_PublishesEffectsBeforeChangeEvent()
        {
            main.TryAddItemToSlot(0, EquipmentTestValues.WeaponItemId, 1);
            var changes = new System.Collections.Generic.List<EquipmentChangeType>();
            equipmentSystem.OnEquipmentChanged += args =>
            {
                Assert.AreEqual(1, effectApplier.EquipCount);
                Assert.AreEqual(changes.Count, effectApplier.UnequipCount);
                changes.Add(args.ChangeType);
            };

            Assert.IsTrue(equipmentSystem.TryEquipFromContainer("main", 0, 0).Success);
            Assert.IsTrue(equipmentSystem.TryUnequipToFirstAvailable(0, "main").Success);

            CollectionAssert.AreEqual(new[] { EquipmentChangeType.Equip, EquipmentChangeType.Unequip }, changes);
        }

        [Test]
        public void TryEquipFromContainer_PlacesItemInMatchingSlot()
        {
            main.TryAddItemToSlot(0, EquipmentTestValues.WeaponItemId, 1);

            InventoryChangeResult result = equipmentSystem.TryEquipFromContainer("main", 0, 0);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(EquipmentTestValues.WeaponItemId, equipment.GetSlot(0).Stack.ItemId);
            Assert.IsTrue(main.GetSlot(0).IsEmpty);
            Assert.AreEqual(1, effectApplier.EquipCount);
        }

        [Test]
        public void TryEquipFromContainer_WrongSlotCategory_ReturnsSlotRuleDenied()
        {
            main.TryAddItemToSlot(0, EquipmentTestValues.HeadItemId, 1);

            InventoryChangeResult result = equipmentSystem.TryEquipFromContainer("main", 0, 0);

            Assert.IsFalse(result.Success);
            Assert.AreEqual(InventoryFailReason.SlotRuleDenied, result.Reason);
        }

        [Test]
        public void TryEquipFromContainer_OccupiedSlot_SwapsWithInventoryItem()
        {
            main.TryAddItemToSlot(0, EquipmentTestValues.WeaponItemId, 1);
            equipment.TryAddItemToSlot(0, EquipmentTestValues.WeaponItemId, 1);
            long previousInstance = equipment.GetSlot(0).Stack.InstanceId;

            main.TryAddItemToSlot(1, EquipmentTestValues.WeaponItemId, 1);

            InventoryChangeResult result = equipmentSystem.TryEquipFromContainer("main", 1, 0);

            Assert.IsTrue(result.Success);
            Assert.AreNotEqual(previousInstance, equipment.GetSlot(0).Stack.InstanceId);
            Assert.AreEqual(previousInstance, main.GetSlot(1).Stack.InstanceId);
        }

        [Test]
        public void TryUnequip_RemovesEquipmentWithoutMovingItAndFiresEffectsOnce()
        {
            int itemId = EquipmentTestValues.WeaponItemId;
            Assert.IsTrue(main.TryAddItemToSlot(0, itemId, 1).Success);
            Assert.IsTrue(equipmentSystem.TryEquipItem(itemId, 0).Success);
            var changes = new System.Collections.Generic.List<EquipmentChangeEventArgs>();
            equipmentSystem.OnEquipmentChanged += changes.Add;

            Assert.IsTrue(equipmentSystem.TryUnequip(0).Success);
            Assert.AreEqual(InventoryFailReason.NoChange, equipmentSystem.TryUnequip(0).Reason);

            Assert.IsFalse(equipmentSystem.IsEquipped(0));
            Assert.AreEqual(1, main.GetItemCount(itemId));
            Assert.AreEqual(1, effectApplier.UnequipCount);
            Assert.AreEqual(1, changes.Count);
            Assert.AreEqual(EquipmentChangeType.Unequip, changes[0].ChangeType);
            Assert.AreEqual(itemId, changes[0].PreviousStack.ItemId);
            Assert.IsTrue(changes[0].CurrentStack.IsEmpty);
        }

        [Test]
        public void TryUnequipToFirstAvailable_MovesItemToMain()
        {
            equipment.TryAddItemToSlot(0, EquipmentTestValues.WeaponItemId, 1);

            InventoryChangeResult result = equipmentSystem.TryUnequipToFirstAvailable(0, "main");

            Assert.IsTrue(result.Success);
            Assert.IsTrue(equipment.GetSlot(0).IsEmpty);
            Assert.AreEqual(EquipmentTestValues.WeaponItemId, main.GetSlot(0).Stack.ItemId);
            Assert.AreEqual(1, effectApplier.UnequipCount);
        }

        [Test]
        public void TryUnequipToOccupiedSlot_AppliesIncomingEquipmentAndReportsSwap()
        {
            equipment.TryAddItemToSlot(0, EquipmentTestValues.WeaponItemId, 1);
            main.TryAddItemToSlot(0, EquipmentTestValues.WeaponItemId, 1);
            long incomingInstanceId = main.GetSlot(0).Stack.InstanceId;
            EquipmentChangeEventArgs change = default;
            int eventCount = 0;
            equipmentSystem.OnEquipmentChanged += args =>
            {
                change = args;
                eventCount++;
            };

            InventoryChangeResult result = equipmentSystem.TryUnequipToContainer(0, "main", 0);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(incomingInstanceId, equipment.GetSlot(0).Stack.InstanceId);
            Assert.AreEqual(1, effectApplier.UnequipCount);
            Assert.AreEqual(1, effectApplier.EquipCount);
            Assert.AreEqual(1, eventCount);
            Assert.AreEqual(EquipmentChangeType.Swap, change.ChangeType);
            Assert.AreEqual(incomingInstanceId, change.CurrentStack.InstanceId);
        }

        [Test]
        public void TrySwapEquippedSlots_InvalidCategorySwap_ReturnsSlotRuleDenied()
        {
            equipment.TryAddItemToSlot(0, EquipmentTestValues.WeaponItemId, 1);
            equipment.TryAddItemToSlot(1, EquipmentTestValues.HeadItemId, 1);

            InventoryChangeResult result = equipmentSystem.TrySwapEquippedSlots(0, 1);

            Assert.IsFalse(result.Success);
            Assert.AreEqual(InventoryFailReason.SlotRuleDenied, result.Reason);
        }

        [Test]
        public void TrySwapEquippedSlots_AllowsSwap_WhenTargetSlotAcceptsItem()
        {
            equipment.TryAddItemToSlot(0, EquipmentTestValues.WeaponItemId, 1);
            equipment.TryAddItemToSlot(5, EquipmentTestValues.WeaponItemId, 1);

            InventoryChangeResult result = equipmentSystem.TrySwapEquippedSlots(0, 5);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(EquipmentTestValues.WeaponItemId, equipment.GetSlot(0).Stack.ItemId);
            Assert.AreEqual(EquipmentTestValues.WeaponItemId, equipment.GetSlot(5).Stack.ItemId);
            Assert.AreNotEqual(equipment.GetSlot(0).Stack.InstanceId, equipment.GetSlot(5).Stack.InstanceId);
            Assert.AreEqual(2, effectApplier.UnequipCount);
            Assert.AreEqual(2, effectApplier.EquipCount);
        }

        [Test]
        public void PrefabVisualSpawner_CreatesAnInstance()
        {
            var prefab = new UnityEngine.GameObject("EquipmentVisualPrefab");
            var prefabs = new System.Collections.Generic.Dictionary<string, UnityEngine.GameObject>
            {
                ["weapon"] = prefab
            };
            var spawner = new PrefabEquipmentVisualSpawner(prefabs);
            PJDev.DevelopKit.Framework.SocketSystem.Runtime.ISocketItem spawned = null;

            spawner.Spawn(
                new EquipmentVisualSpawnRequest(EquipmentTestValues.WeaponItemId, "weapon", 0),
                item => spawned = item);

            Assert.IsNotNull(spawned);
            Assert.AreNotSame(prefab.transform, spawned.SocketTransform);
            Assert.IsTrue(prefab != null);

            UnityEngine.Object.DestroyImmediate(spawned.SocketTransform.gameObject);
            UnityEngine.Object.DestroyImmediate(prefab);
        }
        [Test]
        public void CompositeEffectApplier_ForwardsToAllAppliers()
        {
            var applierA = new RecordingEffectApplier();
            var applierB = new RecordingEffectApplier();
            var composite = new CompositeEquipmentEffectApplier(applierA, applierB);

            group.ItemDatabase.TryGetDefinition(EquipmentTestValues.WeaponItemId, out ItemDefinition definition);
            var stack = new ItemStack(EquipmentTestValues.WeaponItemId, 1);

            composite.OnEquipped(0, stack, definition);
            composite.OnUnequipped(0, stack, definition);

            Assert.AreEqual(1, applierA.EquipCount);
            Assert.AreEqual(1, applierB.EquipCount);
            Assert.AreEqual(1, applierA.UnequipCount);
            Assert.AreEqual(1, applierB.UnequipCount);
        }

        [Test]
        public void CompositeEffectApplier_IgnoresNullEntries()
        {
            var recorder = new RecordingEffectApplier();
            var composite = new CompositeEquipmentEffectApplier(null, recorder);
            group.ItemDatabase.TryGetDefinition(
                EquipmentTestValues.WeaponItemId,
                out ItemDefinition definition);
            var stack = new ItemStack(EquipmentTestValues.WeaponItemId, 1);

            composite.OnEquipped(0, stack, definition);
            composite.OnUnequipped(0, stack, definition);

            Assert.AreEqual(1, recorder.EquipCount);
            Assert.AreEqual(1, recorder.UnequipCount);
        }

        private sealed class RecordingEffectApplier : IEquipmentEffectApplier
        {
            public int EquipCount { get; private set; }
            public int UnequipCount { get; private set; }

            public void OnEquipped(int equipSlotIndex, in ItemStack stack, in ItemDefinition definition) => EquipCount++;

            public void OnUnequipped(int equipSlotIndex, in ItemStack stack, in ItemDefinition definition) => UnequipCount++;
        }
    }
}
