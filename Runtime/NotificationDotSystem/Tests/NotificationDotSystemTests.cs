using System;
using NUnit.Framework;
using PJDev.DevelopKit.BasicTemplate.Runtime.PoolSystem;
using PJDev.DevelopKit.Framework.NotificationDotSystem.Runtime;
using PJDev.DevelopKit.Framework.NotificationDotSystem.UI;
using UnityEngine;
using DotSystem = PJDev.DevelopKit.Framework.NotificationDotSystem.Runtime.NotificationDotSystem;

namespace PJDev.DevelopKit.Framework.NotificationDotSystem.Tests
{
    internal enum TestNotification
    {
        Mail,

        [NotificationDot(Parent = nameof(Mail))]
        Inbox,

        [NotificationDot(Parent = nameof(Mail))]
        Reward
    }

    internal enum OtherNotification
    {
        Source
    }

    internal enum MetadataNotification
    {
        [NotificationDot(ClearOnVisit = true, ViewKey = "RewardBadge")]
        OneShot,

        [NotificationDot(OtherNotification.Source)]
        ActiveDependency,

        [NotificationDot(
            typeof(OtherNotification),
            nameof(OtherNotification.Source),
            NotificationDotDependencyMode.Count)]
        CountDependency
    }
    [NotificationDot]
    internal enum CrossEnumParentNotification
    {
        CrossEnumUniqueReward
    }

    [NotificationDot]
    internal enum CrossEnumChildNotification
    {
        [NotificationDot(Parent = nameof(CrossEnumParentNotification.CrossEnumUniqueReward))]
        FreeItem
    }
    [NotificationDot]
    internal enum TypedParentNotification
    {
        SharedReward
    }

    [NotificationDot]
    internal enum TypedChildNotification
    {
        SharedReward,

        [NotificationDot(
            TypedParentNotification.SharedReward,
            Relation = NotificationDotRelation.Parent)]
        FreeItem
    }
    public sealed class NotificationDotSystemTests
    {
        private DotSystem system;

        [SetUp]
        public void SetUp()
        {
            system = new DotSystem();
        }

        [TearDown]
        public void TearDown()
        {
            NotificationDotViews.Clear();
            NotificationDots.Reset();
            PrefabPool.Clear();
        }

        [Test]
        public void ChildCounts_AreAggregatedIntoParents()
        {
            system.SetCount("Menu/Mail/Inbox", 2);
            system.SetCount("Menu/Mail/Rewards", 3);

            Assert.That(system.GetCount("Menu/Mail"), Is.EqualTo(5));
            Assert.That(system.GetCount("Menu"), Is.EqualTo(5));
            Assert.That(system.GetDirectCount("Menu/Mail"), Is.Zero);
        }

        [Test]
        public void ParentCount_RecoversFromSaturationWhenAChildIsCleared()
        {
            system.SetCount("Menu/Inbox", int.MaxValue);
            system.SetCount("Menu/Rewards", 3);
            Assert.That(system.GetCount("Menu"), Is.EqualTo(int.MaxValue));

            system.Clear("Menu/Inbox");

            Assert.That(system.GetCount("Menu"), Is.EqualTo(3));
            Assert.That(system.GetDirectCount("Menu"), Is.Zero);
        }

        [Test]
        public void EnumValues_AreAggregatedByEnumType()
        {
            system.SetCount(TestNotification.Inbox, 2);
            system.SetCount(TestNotification.Reward, 3);

            Assert.That(system.GetCount(TestNotification.Inbox), Is.EqualTo(2));
            Assert.That(system.GetCount(TestNotification.Mail), Is.EqualTo(5));
            Assert.That(system.IsActive(TestNotification.Mail), Is.True);
            Assert.That(system.GetDirectCount(TestNotification.Mail), Is.Zero);
            Assert.That(system.GetCount<TestNotification>(), Is.EqualTo(5));
            Assert.That(system.GetCount(NotificationDotEnum.GetKey(TestNotification.Mail)), Is.EqualTo(5));
        }

        [Test]
        public void EnumTypeApi_ProducesTheSameKeys()
        {
            string typeKey = typeof(TestNotification).FullName.Replace('+', '.');
            Assert.That(NotificationDotEnum.GetTypeKey<TestNotification>(), Is.EqualTo(typeKey));
            Assert.That(
                NotificationDotEnum.GetKey(typeof(TestNotification), TestNotification.Inbox),
                Is.EqualTo(NotificationDotEnum.GetKey(TestNotification.Inbox)));
        }

        [Test]
        public void UndefinedEnumValue_IsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                system.SetCount((TestNotification)999, 1));
        }

        [Test]
        public void ClearOnVisit_HidesCurrentOccurrenceAndCanAppearAgain()
        {
            system.SetActive(MetadataNotification.OneShot, true);

            Assert.That(system.GetViewKey(MetadataNotification.OneShot), Is.EqualTo("RewardBadge"));
            Assert.That(system.Visit(MetadataNotification.OneShot), Is.True);
            Assert.That(system.IsActive(MetadataNotification.OneShot), Is.False);

            system.SetActive(MetadataNotification.OneShot, true);
            Assert.That(system.IsActive(MetadataNotification.OneShot), Is.True);
        }

        [Test]
        public void ClearOnVisit_ShowsOnlyValuesAddedAfterVisit()
        {
            system.SetCount(MetadataNotification.OneShot, 3);

            Assert.That(system.Visit(MetadataNotification.OneShot), Is.True);
            Assert.That(system.GetCount(MetadataNotification.OneShot), Is.Zero);

            system.Add(MetadataNotification.OneShot);

            Assert.That(system.GetCount(MetadataNotification.OneShot), Is.EqualTo(1));
        }
        [Test]
        public void Dependencies_CanFollowAnotherEnumAsActiveOrCount()
        {
            Assert.That(system.GetCount(MetadataNotification.ActiveDependency), Is.Zero);
            system.SetCount(OtherNotification.Source, 3);

            Assert.That(system.GetCount(MetadataNotification.ActiveDependency), Is.EqualTo(1));
            Assert.That(system.GetCount(MetadataNotification.CountDependency), Is.EqualTo(3));

            system.Clear(OtherNotification.Source);
            Assert.That(system.IsActive(MetadataNotification.ActiveDependency), Is.False);
            Assert.That(system.IsActive(MetadataNotification.CountDependency), Is.False);
        }

        [Test]
        public void RuntimeDefinition_CanBeInjectedAndRemoved()
        {
            using IDisposable registration = system.Register(
                new NotificationDotDefinition("Runtime/Target")
                    .ClearOnVisit()
                    .UseView("RuntimeBadge")
                    .DependsOn("Runtime/Source"));

            system.SetActive("Runtime/Source", true);

            Assert.That(system.IsActive("Runtime/Target"), Is.True);
            Assert.That(system.GetViewKey("Runtime/Target"), Is.EqualTo("RuntimeBadge"));
            Assert.That(system.Visit("Runtime/Target"), Is.True);
            Assert.That(system.IsActive("Runtime/Target"), Is.False);

            system.SetActive("Runtime/Source", false);
            system.SetActive("Runtime/Source", true);
            Assert.That(system.IsActive("Runtime/Target"), Is.True);

            registration.Dispose();
            Assert.That(system.IsActive("Runtime/Target"), Is.False);
            Assert.That(system.TryGetDefinition("Runtime/Target", out _), Is.False);
        }

        [Test]
        public void AddAndRemove_ChangeTheCurrentCount()
        {
            system.SetCount("Quest/Daily", 2);
            system.Add("Quest/Daily", 4);
            system.Remove("Quest/Daily", 3);

            Assert.That(system.GetCount("Quest/Daily"), Is.EqualTo(3));

            system.Remove("Quest/Daily", 10);
            Assert.That(system.GetCount("Quest/Daily"), Is.Zero);
        }

        [Test]
        public void CountOverride_ChangesDisplayedValueWithoutChangingCount()
        {
            system.SetCount("Quest/Daily", 3);

            system.SetCountOverride("Quest/Daily", 1);
            Assert.That(system.GetCount("Quest/Daily"), Is.EqualTo(1));

            system.SetCountOverride("Quest/Daily", 0);
            Assert.That(system.IsActive("Quest/Daily"), Is.False);

            system.Add("Quest/Daily", 2);
            Assert.That(system.IsActive("Quest/Daily"), Is.False);

            system.ClearCountOverride("Quest/Daily");
            Assert.That(system.GetCount("Quest/Daily"), Is.EqualTo(5));
        }
        [Test]
        public void Batch_NotifiesEachAffectedKeyOnce()
        {
            int calls = 0;
            NotificationDotChange last = default;
            using var subscription = system.Subscribe("Menu", change =>
            {
                calls++;
                last = change;
            }, notifyImmediately: false);

            using (system.BeginBatch())
            {
                system.SetCount("Menu/Mail", 2);
                system.SetCount("Menu/Quest", 3);
            }

            Assert.That(calls, Is.EqualTo(1));
            Assert.That(last.PreviousCount, Is.Zero);
            Assert.That(last.Count, Is.EqualTo(5));
        }

        [Test]
        public void Reset_ClearsAllValues()
        {
            system.SetCount("Shop/Free", 3);
            system.SetCount("Mail/Inbox", 2);

            system.Reset();

            Assert.That(system.GetCount("Shop/Free"), Is.Zero);
            Assert.That(system.GetCount("Mail/Inbox"), Is.Zero);
        }

        [Test]
        public void TypedParent_UsesExternalEnumWhenNamesOverlap()
        {
            system.SetCount(TypedChildNotification.FreeItem, 3);

            string externalParent = NotificationDotEnum.GetKey(TypedParentNotification.SharedReward);
            string localValue = NotificationDotEnum.GetKey(TypedChildNotification.SharedReward);
            string child = NotificationDotEnum.GetKey(TypedChildNotification.FreeItem);

            Assert.That(child, Is.EqualTo($"{externalParent}/FreeItem"));
            Assert.That(child, Does.Not.StartWith(localValue));
            Assert.That(system.GetCount(TypedParentNotification.SharedReward), Is.EqualTo(3));
            Assert.That(system.GetCount(TypedChildNotification.SharedReward), Is.Zero);
        }
        [Test]
        public void ParentName_FromAnotherEnum_AggregatesAndKeepsChildTypeCount()
        {
            system.SetCount(CrossEnumChildNotification.FreeItem, 2);

            string parentKey = NotificationDotEnum.GetKey(CrossEnumParentNotification.CrossEnumUniqueReward);
            string childKey = NotificationDotEnum.GetKey(CrossEnumChildNotification.FreeItem);
            Assert.That(childKey, Is.EqualTo($"{parentKey}/FreeItem"));
            Assert.That(system.GetCount(CrossEnumParentNotification.CrossEnumUniqueReward), Is.EqualTo(2));
            Assert.That(system.GetCount(CrossEnumChildNotification.FreeItem), Is.EqualTo(2));
            Assert.That(system.GetCount<CrossEnumChildNotification>(), Is.EqualTo(2));
        }
        [Test]
        public void PresenterTarget_UsesEnumTypeAndValue()
        {
            NotificationDotTarget target =
                NotificationDotTarget.Create(TestNotification.Inbox, priority: 25);

            Assert.That(target.EnumType, Is.EqualTo(typeof(TestNotification)));
            Assert.That(target.EnumValue, Is.EqualTo(TestNotification.Inbox));
            Assert.That(target.Key, Is.EqualTo(NotificationDotEnum.GetKey(TestNotification.Inbox)));
            Assert.That(target.DisplayName, Is.EqualTo("TestNotification.Inbox"));
            Assert.That(target.Priority, Is.EqualTo(25));
        }

        [Test]
        public void Presenter_ShowsOnlyHighestPriorityActiveTarget()
        {
            NotificationDots.Reset();
            NotificationDotViews.Clear();

            var root = new GameObject("Presenter");
            var spawnPoint = new GameObject("Spawn Point").transform;
            spawnPoint.SetParent(root.transform);
            var lowPrefab = new GameObject("Low Priority View");
            var highPrefab = new GameObject("High Priority View");
            IDisposable lowRegistration = null;
            IDisposable highRegistration = null;

            try
            {
                lowRegistration = NotificationDotViews.Register(TestNotification.Inbox, lowPrefab);
                highRegistration = NotificationDotViews.Register(TestNotification.Reward, highPrefab);
                NotificationDots.SetActive(TestNotification.Inbox, true);
                NotificationDots.SetActive(TestNotification.Reward, true);

                NotificationDotPresenter presenter = CreatePresenter(root, spawnPoint);
                presenter.SetTargets(new[]
                {
                    NotificationDotTarget.Create(TestNotification.Inbox, priority: 10),
                    NotificationDotTarget.Create(TestNotification.Reward, priority: 100)
                });

                Assert.That(presenter.CurrentKey, Is.EqualTo(NotificationDotEnum.GetKey(TestNotification.Reward)));
                Assert.That(presenter.CurrentCount, Is.EqualTo(1));
                Assert.That(spawnPoint.childCount, Is.EqualTo(1));
            }
            finally
            {
                DisablePresenter(root);
                highRegistration?.Dispose();
                lowRegistration?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(lowPrefab);
                UnityEngine.Object.DestroyImmediate(highPrefab);
                NotificationDotViews.Clear();
                NotificationDots.Reset();
            }
        }
        [Test]
        public void Presenter_ReusesViewAfterItBecomesActiveAgain()
        {
            var root = new GameObject("Presenter");
            var spawnPoint = new GameObject("Spawn Point").transform;
            spawnPoint.SetParent(root.transform);
            var prefab = new GameObject("Notification View");
            IDisposable registration = null;

            try
            {
                registration = NotificationDotViews.Register(TestNotification.Inbox, prefab);
                NotificationDotPresenter presenter = CreatePresenter(root, spawnPoint);
                presenter.SetTargets(new[]
                {
                    NotificationDotTarget.Create(TestNotification.Inbox)
                });

                NotificationDots.SetActive(TestNotification.Inbox, true);
                GameObject firstInstance = spawnPoint.GetChild(0).gameObject;

                NotificationDots.SetActive(TestNotification.Inbox, false);
                Assert.That(spawnPoint.childCount, Is.Zero);
                Assert.That(presenter.HasVisibleDot, Is.False);

                NotificationDots.SetActive(TestNotification.Inbox, true);
                Assert.That(spawnPoint.childCount, Is.EqualTo(1));
                Assert.That(spawnPoint.GetChild(0).gameObject, Is.SameAs(firstInstance));

                root.SetActive(false);
                Assert.DoesNotThrow(() => InvokePresenterLifecycle(presenter, "OnDisable"));
                Assert.That(presenter.HasVisibleDot, Is.False);
                root.SetActive(true);
                Assert.DoesNotThrow(() => InvokePresenterLifecycle(presenter, "OnEnable"));
                Assert.That(spawnPoint.GetChild(0).gameObject, Is.SameAs(firstInstance));
                Assert.That(presenter.HasVisibleDot, Is.True);
            }
            finally
            {
                DisablePresenter(root);
                registration?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(prefab);
            }
        }

        [Test]
        public void Keys_AreNormalized()
        {
            system.SetCount(" /Menu\\Mail//Inbox/ ", 2);

            Assert.That(system.GetCount("Menu/Mail/Inbox"), Is.EqualTo(2));
            Assert.That(system.GetCount("Menu/Mail"), Is.EqualTo(2));
        }

        private static NotificationDotPresenter CreatePresenter(GameObject root, Transform spawnPoint)
        {
            var presenter = root.AddComponent<NotificationDotPresenter>();
            using var serialized = new UnityEditor.SerializedObject(presenter);
            serialized.FindProperty("spawnPoint").objectReferenceValue = spawnPoint;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return presenter;
        }

        private static void InvokePresenterLifecycle(NotificationDotPresenter presenter, string method)
        {
            // Edit Mode 테스트에서는 런타임 MonoBehaviour 콜백이 자동으로 실행되지 않습니다.
            typeof(NotificationDotPresenter).GetMethod(method,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(presenter, null);
        }

        private static void DisablePresenter(GameObject root)
        {
            if (root.TryGetComponent(out NotificationDotPresenter presenter))
                InvokePresenterLifecycle(presenter, "OnDisable");
        }
    }
}
