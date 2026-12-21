using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using PJDev.DevelopKit.Framework.GameplayTagSystem.Runtime;
using PJDev.DevelopKit.Framework.StatSystem.Runtime;
using UnityEngine;

namespace PJDev.DevelopKit.Framework.AbilitySystem.Runtime.Tests
{
    [TestFixture]
    public sealed class AbilitySystemTests
    {
        private const string Health = "Health";
        private const string Attack = "Attack";

        private GameObject sourceObject;
        private GameObject targetObject;
        private ObjectStatSystem sourceStats;
        private ObjectStatSystem targetStats;

        [SetUp]
        public void SetUp()
        {
            var database = new InMemoryStatDatabase();
            database.Register(new StatDefinition(Health, minValue: 0f, maxValue: 100f, baseValue: 50f));
            database.Register(new StatDefinition(Attack, minValue: 0f, maxValue: 500f, baseValue: 10f));

            sourceObject = new GameObject("Ability Source");
            targetObject = new GameObject("Ability Target");
            sourceStats = sourceObject.AddComponent<ObjectStatSystem>();
            targetStats = targetObject.AddComponent<ObjectStatSystem>();
            sourceStats.Initialize(database);
            targetStats.Initialize(database);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(sourceObject);
            Object.DestroyImmediate(targetObject);
        }

        [Test]
        public void Initialize_FindsStatsOnExplicitOwnersOtherChild()
        {
            var character = new GameObject("Character");
            character.transform.SetParent(sourceObject.transform);
            var owner = character.AddComponent<ObjectGameplayTagContainer>();
            var abilityObject = new GameObject("Ability");
            abilityObject.transform.SetParent(character.transform);
            targetObject.transform.SetParent(character.transform);
            var system = abilityObject.AddComponent<ObjectAbilitySystem>();

            system.Initialize(owner);
            targetObject.transform.SetParent(null);

            Assert.AreSame(owner, system.Owner);
            Assert.AreSame(targetStats, system.Stats);
        }

        [Test]
        public void GetOwner_WhenAbilityIsOnChild_FindsParentComponent()
        {
            var child = new GameObject("Ability");
            child.transform.SetParent(sourceObject.transform);
            var system = child.AddComponent<ObjectAbilitySystem>();
            system.Initialize();
            var context = new AbilityContext(system, null, system.Owner, null, null);

            Assert.AreSame(system, context.Owner);
            Assert.AreSame(sourceStats, context.GetOwner<ObjectStatSystem>());
        }

        [Test]
        public void GetOwner_WithoutOwner_Throws()
        {
            var context = default(AbilityContext);

            Assert.Throws<System.InvalidOperationException>(() => context.GetOwner<ObjectStatSystem>());
        }

        [Test]
        public void GetOwner_WithoutMatchingComponent_ReportsRequestedType()
        {
            var context = new AbilityContext(null, null, sourceStats, null, null);

            var error = Assert.Throws<System.InvalidOperationException>(
                () => context.GetOwner<ObjectAbilitySystem>());
            StringAssert.Contains(nameof(ObjectAbilitySystem), error.Message);
        }

        [Test]
        public void Context_TryGetData_ReturnsFalseForMissingOrDifferentType()
        {
            AbilityContext empty = default;
            var context = new AbilityContext(null, null, null, null, null, data: 12);

            Assert.IsFalse(empty.TryGetData<int>(out _));
            Assert.IsFalse(context.TryGetData<string>(out _));
            Assert.IsTrue(context.TryGetData<int>(out int value));
            Assert.AreEqual(12, value);
        }

        [Test]
        public void ActivationData_IsAvailableToConditionAndExistingActivationCallback()
        {
            var system = sourceObject.AddComponent<ObjectAbilitySystem>();
            system.Initialize();
            var ability = ScriptableObject.CreateInstance<DataAbility>();
            var abilities = (Dictionary<GameplayTag, AbilitySO>)typeof(ObjectAbilitySystem)
                .GetField("abilities", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(system);
            abilities.Add(ability.AbilityTag, ability);
            try
            {
                Assert.IsFalse(system.CanActivateAbility(ability));
                Assert.IsFalse(system.TryActivateAbility(ability, data: "wrong type"));
                Assert.IsTrue(system.CanActivateAbility(ability, data: 12));
                Assert.IsFalse(ability.IsActive);

                Assert.IsTrue(system.TryActivateAbility(ability, data: 12));
                Assert.AreEqual(12, ability.ActivatedWith);
                Assert.IsTrue(system.EndAbility(ability));
                Assert.IsFalse(system.CanActivateAbility(ability));

                Assert.IsTrue(system.TryActivateAbility(ability.AbilityTag, data: 24));
                Assert.AreEqual(24, ability.ActivatedWith);
            }
            finally
            {
                system.EndAbility(ability);
                abilities.Clear();
                Object.DestroyImmediate(ability);
            }
        }

        [Test]
        public void CopyAbilitiesTo_ClearsPreviousResults()
        {
            var system = sourceObject.AddComponent<ObjectAbilitySystem>();
            var destination = new List<AbilitySO> { null };

            system.CopyAbilitiesTo(destination);

            Assert.IsEmpty(destination);
        }

        [Test]
        public void EndAllAbilities_WhenCallbackEndsAnotherAbility_EndsEachOnce()
        {
            var system = sourceObject.AddComponent<ObjectAbilitySystem>();
            var first = ScriptableObject.CreateInstance<TestAbility>();
            var second = ScriptableObject.CreateInstance<TestAbility>();
            var abilities = (Dictionary<GameplayTag, AbilitySO>)typeof(ObjectAbilitySystem)
                .GetField("abilities", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(system);
            FieldInfo tagField = typeof(AbilitySO).GetField("abilityTag", BindingFlags.Instance | BindingFlags.NonPublic);
            tagField.SetValue(first, GameplayTagManager.RequestTag("Test.Ability.First", logWarningIfNotFound: false));
            tagField.SetValue(second, GameplayTagManager.RequestTag("Test.Ability.Second", logWarningIfNotFound: false));
            try
            {
                abilities.Add(first.AbilityTag, first);
                abilities.Add(second.AbilityTag, second);
                first.ActivateInternal(default, null);
                second.ActivateInternal(default, null);
                int ended = 0;
                first.OnEnded += _ => system.EndAbility(second);
                system.OnAbilityEnded += _ => ended++;

                system.EndAllAbilities();

                Assert.IsFalse(first.IsActive);
                Assert.IsFalse(second.IsActive);
                Assert.AreEqual(2, ended);
            }
            finally
            {
                abilities.Clear();
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(second);
            }
        }

        [Test]
        public void StatEffect_AddsTargetBaseValue()
        {
            var effect = new StatAbilityEffect(Health, StatEffectMode.BaseValue, -15f);
            var context = new AbilityContext(null, null, null, sourceStats.Stats, targetStats.Stats);

            Assert.IsTrue(effect.CanApply(context, out _));
            effect.Apply(context);

            Assert.AreEqual(35f, targetStats.GetBaseValue(Health));
            Assert.AreEqual(50f, sourceStats.GetBaseValue(Health));
        }

        [Test]
        public void Modifier_IsRemovedWhenAbilityEnds()
        {
            TestAbility ability = ScriptableObject.CreateInstance<TestAbility>();
            var effect = new StatAbilityEffect(
                Attack,
                StatEffectMode.Modifier,
                amount: 10f,
                percent: 50f,
                target: AbilityStatTarget.Self);
            SetList(ability, "effects", new List<AbilityEffect> { effect });
            var context = new AbilityContext(null, ability, null, sourceStats.Stats, targetStats.Stats);

            ability.ActivateInternal(context, null);
            Assert.AreEqual(30f, sourceStats.GetStat(Attack).Value);

            ability.EndInternal();
            Assert.AreEqual(10f, sourceStats.GetStat(Attack).Value);
            Object.DestroyImmediate(ability);
        }

        [Test]
        public void ActivationRules_RejectsAnActiveAbility()
        {
            Assert.IsFalse(AbilityActivationRules.CanAttempt(true, null, null));
            Assert.IsTrue(AbilityActivationRules.CanAttempt(false, null, null));
        }

        [Test]
        public void Costs_UseBothPercentBasesAndAllowExactBalance()
        {
            var costs = AbilityCosts.Build(new[]
            {
                new AbilityStatCost(Health, amount: 5f, percent: 10f),
                new AbilityStatCost(Health, amount: 0f, percent: 40f, percentBase: StatCostPercentBase.MaxValue)
            });

            Assert.AreEqual(1, costs.Count);
            Assert.IsTrue(AbilityCosts.CanPay(costs, sourceStats.Stats, out _));
            Assert.AreEqual(50f, sourceStats.GetBaseValue(Health));
            AbilityCosts.Pay(costs, sourceStats.Stats);
            Assert.AreEqual(0f, sourceStats.GetBaseValue(Health));
        }

        [Test]
        public void Costs_AreCombinedBeforeActivationAndPaidOnce()
        {
            TestAbility ability = ScriptableObject.CreateInstance<TestAbility>();
            SetList(
                ability,
                "statCosts",
                new List<AbilityStatCost>
                {
                    new(Health, 20f),
                    new(Health, 20f)
                });
            var context = new AbilityContext(null, ability, null, sourceStats.Stats, targetStats.Stats);

            Assert.IsTrue(ability.CanStart(context, out _));
            ability.ActivateInternal(context, null);

            Assert.AreEqual(10f, sourceStats.GetBaseValue(Health));
            Object.DestroyImmediate(ability);
        }

        [Test]
        public void Cost_CombinesAmountAndBaseValuePercent()
        {
            TestAbility ability = ScriptableObject.CreateInstance<TestAbility>();
            SetList(
                ability,
                "statCosts",
                new List<AbilityStatCost>
                {
                    new(Health, amount: 5f, percent: 10f),
                    new(Health, amount: 0f, percent: 10f)
                });
            var context = new AbilityContext(null, ability, null, sourceStats.Stats, targetStats.Stats);

            Assert.IsTrue(ability.CanStart(context, out _));
            ability.ActivateInternal(context, null);

            Assert.AreEqual(35f, sourceStats.GetBaseValue(Health));
            Object.DestroyImmediate(ability);
        }
        [Test]
        public void Costs_BlockActivationWhenCombinedAmountIsTooHigh()
        {
            TestAbility ability = ScriptableObject.CreateInstance<TestAbility>();
            SetList(
                ability,
                "statCosts",
                new List<AbilityStatCost>
                {
                    new(Health, 30f),
                    new(Health, 30f)
                });
            var context = new AbilityContext(null, ability, null, sourceStats.Stats, targetStats.Stats);

            Assert.IsFalse(ability.CanStart(context, out string reason));
            Assert.IsNotEmpty(reason);
            Assert.AreEqual(50f, sourceStats.GetBaseValue(Health));
            Object.DestroyImmediate(ability);
        }

        private static void SetList<T>(AbilitySO ability, string fieldName, List<T> value)
        {
            FieldInfo field = typeof(AbilitySO).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            field.SetValue(ability, value);
        }

        private sealed class TestAbility : AbilitySO
        {
        }

        private sealed class DataAbility : AbilitySO
        {
            public int ActivatedWith { get; private set; }

            protected override bool CanActivate(in AbilityContext context, out string failureReason)
            {
                bool valid = context.TryGetData<int>(out _);
                failureReason = valid ? null : "Expected an integer.";
                return valid;
            }

            protected override void OnActivate(in AbilityContext context)
            {
                context.TryGetData<int>(out int value);
                ActivatedWith = value;
            }
        }
    }
}
