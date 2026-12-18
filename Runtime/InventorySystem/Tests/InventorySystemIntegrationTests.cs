using NUnit.Framework;
using PJDev.DevelopKit.Framework.InventorySystem.Runtime;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace PJDev.DevelopKit.Framework.InventorySystem.Tests
{
    [TestFixture]
    public sealed class InventorySystemIntegrationTests
    {
        private GameObject host;
        private readonly List<ScriptableObject> setupAssets = new();

        [TearDown]
        public void TearDown()
        {
            if (host != null)
            {
                if (host.TryGetComponent(out ObjectInventorySystem system))
                {
                    // Edit Mode에서는 런타임 OnDestroy가 실행되지 않을 수 있습니다.
                    typeof(ObjectInventorySystem).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(system, null);
                }
                Object.DestroyImmediate(host);
            }

            foreach (ScriptableObject asset in setupAssets)
                Object.DestroyImmediate(asset);
            setupAssets.Clear();
        }

        [Test]
        public void Initialize_FromSetup_RegistersAllContainerConfigs()
        {
            InventorySetupSO setup = CreateSetupAsset<InventorySetupSO>();
            InventoryConfigSO mainConfig = CreateSetupAsset<InventoryConfigSO>();
            mainConfig.ContainerId = "main";
            mainConfig.SlotCount = 8;

            InventoryConfigSO equipmentConfig = CreateSetupAsset<InventoryConfigSO>();
            equipmentConfig.ContainerId = "equipment";
            equipmentConfig.Kind = (ContainerKind)InventoryTestValues.EquipmentKind;
            equipmentConfig.SlotCount = 4;

            setup.ContainerConfigs = new[] { mainConfig, equipmentConfig };

            host = new GameObject("InventorySystemTest");
            var system = host.AddComponent<ObjectInventorySystem>();
            system.Initialize(setup);

            Assert.IsNotNull(system.Group);
            Assert.AreEqual(2, system.Group.Containers.Count);
            Assert.IsTrue(system.TryGetContainer("main", out IInventoryContainer main));
            Assert.IsTrue(system.TryGetContainer("equipment", out IInventoryContainer equipment));
            Assert.AreEqual(8, main.SlotCount);
            Assert.AreEqual(4, equipment.SlotCount);
            Assert.AreEqual("main", system.ContainerId);
        }

        [Test]
        public void Awake_AfterExplicitInitialize_KeepsExistingGroup()
        {
            InventorySetupSO setup = CreateSetupAsset<InventorySetupSO>();
            setup.ContainerConfigs = new[] { CreateSetupAsset<InventoryConfigSO>() };
            host = new GameObject("InventorySystemTest");
            var system = host.AddComponent<ObjectInventorySystem>();
            system.Initialize(setup, registerGlobalCatalogs: false);
            InventoryGroup originalGroup = system.Group;

            typeof(ObjectInventorySystem).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(system, null);

            Assert.AreSame(originalGroup, system.Group);
        }

        [Test]
        public void Initialize_FromSetupWithEmptyConfigs_UsesDefaultMainContainer()
        {
            InventorySetupSO setup = CreateSetupAsset<InventorySetupSO>();
            setup.ContainerConfigs = System.Array.Empty<InventoryConfigSO>();

            host = new GameObject("InventorySystemTest");
            var system = host.AddComponent<ObjectInventorySystem>();
            system.Initialize(setup);

            Assert.AreEqual(1, system.Group.Containers.Count);
            Assert.AreEqual("main", system.ContainerId);
            Assert.AreEqual(20, system.SlotCount);
        }

        private T CreateSetupAsset<T>() where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            setupAssets.Add(asset);
            return asset;
        }
    }
}
