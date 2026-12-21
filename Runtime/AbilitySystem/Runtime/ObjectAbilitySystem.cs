using System;
using System.Collections.Generic;
using PJDev.DevelopKit.BasicTemplate.Runtime;
using PJDev.DevelopKit.BasicTemplate.Runtime.PoolSystem;
using PJDev.DevelopKit.Framework.GameplayTagSystem.Runtime;
using PJDev.DevelopKit.Framework.StatSystem.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PJDev.DevelopKit.Framework.AbilitySystem.Runtime
{
    [AddComponentMenu("PJDev/Framework/Object Ability System")]
    public sealed class ObjectAbilitySystem : MonoBehaviour
    {
        [Header("Setup")] [SerializeField] private AbilitySetupSO abilitySetup = null;
        [SerializeField] private AbilityInputBridgeSO inputBridge = null;

        [Header("Owner Components")] [SerializeField]
        private ObjectGameplayTagContainer tags = null;

        [SerializeField] private ObjectStatSystem stats = null;
        [SerializeField] private MonoBehaviour owner = null;

        private readonly Dictionary<GameplayTag, AbilitySO> abilities = new();
        private MonoBehaviour runtimeOwner;
        private IInputActionCollection2 inputActions;
        private AbilityInputBridgeSO runtimeInputBridge;
        private bool isShuttingDown;

        public event Action<AbilityContext> OnAbilityActivated;
        public event Action<AbilityContext> OnAbilityEnded;

        public ObjectGameplayTagContainer Tags => tags;
        public ObjectStatSystem Stats => stats;
        public MonoBehaviour Owner => runtimeOwner;
        public int AbilityCount => abilities.Count;
        public bool IsInitialized { get; private set; }
        

        private void Start()
        {
            if (!IsInitialized)
                Initialize();
        }

        private void OnEnable()
        {
            if (IsInitialized)
                runtimeInputBridge?.Bind();
        }

        private void OnDisable()
        {
            runtimeInputBridge?.Unbind();
            EndAllAbilities();
        }

        private void OnDestroy()
        {
            Shutdown();
        }

        /// <summary>Ability를 등록합니다. Owner를 지정하지 않으면 Inspector에 연결한 컴포넌트나 이 시스템을 사용합니다.</summary>
        public void Initialize(MonoBehaviour abilityOwner = null)
        {
            if (IsInitialized)
                return;

            runtimeOwner = abilityOwner != null ? abilityOwner : owner != null ? owner : this;
            if (tags == null)
                tags = FindOwnerComponent<ObjectGameplayTagContainer>();
            if (stats == null)
                stats = FindOwnerComponent<ObjectStatSystem>();
            if (stats != null && !stats.IsInitialized)
                stats.Initialize();

            IsInitialized = true;
            GiveSetupAbilities();

            if (inputBridge != null)
            {
                runtimeInputBridge = inputBridge.CreateRuntimeInstance();
                runtimeInputBridge.Initialize(this, inputActions);
                if (isActiveAndEnabled)
                    runtimeInputBridge.Bind();
            }
        }

        private T FindOwnerComponent<T>() where T : Component
        {
            if (TryGetComponent(out T local))
                return local;

            return runtimeOwner.gameObject != gameObject
                ? runtimeOwner.GetComponentInChildren<T>(true)
                : this.GetComponentInHierarchy<T>(true);
        }

        public void Shutdown()
        {
            if (!IsInitialized || isShuttingDown)
                return;

            isShuttingDown = true;
            try
            {
                runtimeInputBridge?.Unbind();

                if (abilities.Count > 0)
                {
                    using (ListPool<AbilitySO>.Rent(out List<AbilitySO> snapshot))
                    {
                        snapshot.AddRange(abilities.Values);
                        EndAbilities(snapshot);
                        for (int i = 0; i < snapshot.Count; i++)
                            TryRemoveAbility(snapshot[i]);
                    }
                }

                if (runtimeInputBridge != null)
                    Destroy(runtimeInputBridge);

                runtimeInputBridge = null;
                runtimeOwner = null;
                IsInitialized = false;
                OnAbilityActivated = null;
                OnAbilityEnded = null;
            }
            finally
            {
                isShuttingDown = false;
            }
        }

        /// <summary>
        /// 외부에서 생성하고 관리하는 Input Actions 컬렉션을 연결합니다.
        /// <code>abilitySystem.SetInputActions(inputManager.Input);</code>
        /// </summary>
        public void SetInputActions(IInputActionCollection2 actions)
        {
            if (ReferenceEquals(inputActions, actions))
                return;

            inputActions = actions;
            runtimeInputBridge?.SetInputActions(actions);
        }

        public bool TryGiveAbility(AbilitySO abilityAsset)
        {
            if (isShuttingDown || abilityAsset == null || !abilityAsset.AbilityTag.IsValid)
                return false;
            if (abilities.ContainsKey(abilityAsset.AbilityTag))
                return false;

            AbilitySO ability = abilityAsset.CreateRuntimeInstance();
            abilities.Add(ability.AbilityTag, ability);
            ability.Register(this, runtimeOwner);

            if (ability.ActivateWhenGranted)
                TryActivateInternal(ability, stats?.Stats, null);

            return true;
        }

        public bool TryRemoveAbility(GameplayTag abilityTag)
        {
            if (!abilities.TryGetValue(abilityTag, out AbilitySO ability))
                return false;

            if (ability.IsActive)
            {
                EndAbility(ability);
                if (!abilities.TryGetValue(abilityTag, out AbilitySO current) || !ReferenceEquals(current, ability))
                    return true;
            }

            abilities.Remove(abilityTag);
            ability.Unregister();
            Destroy(ability);
            return true;
        }

        public bool TryRemoveAbility(AbilitySO ability) =>
            ability != null && TryRemoveAbility(ability.AbilityTag);

        public bool TryActivateAbility(AbilitySO ability, ObjectStatSystem targetStats = null, object data = null)
        {
            if (!TryGetAbility(ability, out AbilitySO runtimeAbility))
                return false;

            return TryActivateInternal(runtimeAbility, targetStats?.Stats, null, data);
        }

        public bool TryActivateAbility(
            AbilitySO ability,
            InputAction.CallbackContext inputContext,
            StatCollection targetStatCollection = null,
            object data = null)
        {
            if (!TryGetAbility(ability, out AbilitySO runtimeAbility))
                return false;

            return TryActivateInternal(runtimeAbility, targetStatCollection, inputContext, data);
        }

        public bool TryActivateAbility(GameplayTag abilityTag, StatCollection targetStatCollection = null, object data = null)
        {
            return abilities.TryGetValue(abilityTag, out AbilitySO ability) &&
                   TryActivateInternal(ability, targetStatCollection, null, data);
        }

        public bool EndAbility(AbilitySO ability)
        {
            if (ability == null || !ability.IsActive ||
                !abilities.TryGetValue(ability.AbilityTag, out AbilitySO registered))
                return false;
            if (!ReferenceEquals(ability, registered))
                return false;

            AbilityContext context = ability.ActiveContext;
            if (ability.AbilityTag.IsValid && tags != null)
                tags.Container.RemoveTag(ability.AbilityTag);

            ability.EndInternal();
            OnAbilityEnded?.Invoke(context);
            return true;
        }

        public void EndAllAbilities()
        {
            if (abilities.Count == 0)
                return;

            // 종료 콜백에서 다른 Ability를 제거해도 순회가 끊기지 않도록 복사합니다.
            using (ListPool<AbilitySO>.Rent(out List<AbilitySO> snapshot))
            {
                foreach (AbilitySO ability in abilities.Values)
                {
                    if (ability.IsActive)
                        snapshot.Add(ability);
                }

                EndAbilities(snapshot);
            }
        }

        private void EndAbilities(List<AbilitySO> snapshot)
        {
            for (int i = 0; i < snapshot.Count; i++)
                EndAbility(snapshot[i]);
        }

        public bool CanActivateAbility(AbilitySO ability, StatCollection targetStatCollection = null, object data = null)
        {
            if (!TryGetAbility(ability, out AbilitySO runtimeAbility))
                return false;

            return CanActivateInternal(runtimeAbility, targetStatCollection, data, out _);
        }

        public bool HasAbility(AbilitySO ability) =>
            ability != null && abilities.ContainsKey(ability.AbilityTag);

        public bool HasAbility(GameplayTag abilityTag) =>
            abilities.ContainsKey(abilityTag);

        /// <summary>등록된 런타임 Ability를 목록에 복사합니다. 기존 목록 내용은 지웁니다.</summary>
        public void CopyAbilitiesTo(List<AbilitySO> destination)
        {
            if (destination == null)
                throw new ArgumentNullException(nameof(destination));

            destination.Clear();
            destination.AddRange(abilities.Values);
        }

        public bool TryGetAbility(GameplayTag abilityTag, out AbilitySO ability) =>
            abilities.TryGetValue(abilityTag, out ability);

        public bool TryGetAbility<T>(GameplayTag abilityTag, out T ability) where T : AbilitySO
        {
            if (abilities.TryGetValue(abilityTag, out AbilitySO found) && found is T typed)
            {
                ability = typed;
                return true;
            }

            ability = null;
            return false;
        }

        public bool TryGetAbility(AbilitySO abilityAsset, out AbilitySO ability)
        {
            ability = null;
            return abilityAsset != null &&
                   abilities.TryGetValue(abilityAsset.AbilityTag, out ability);
        }

        private bool TryActivateInternal(
            AbilitySO ability,
            StatCollection targetStatCollection,
            InputAction.CallbackContext? inputContext,
            object data = null)
        {
            if (!CanActivateInternal(ability, targetStatCollection, data, out AbilityContext context))
                return false;

            if (ability.AbilityTag.IsValid && tags != null)
                tags.Container.AddTag(ability.AbilityTag);

            ability.ActivateInternal(context, inputContext);
            OnAbilityActivated?.Invoke(context);
            return true;
        }

        private bool CanActivateInternal(
            AbilitySO ability,
            StatCollection targetStatCollection,
            object data,
            out AbilityContext context)
        {
            context = default;
            if (!IsInitialized || isShuttingDown || ability == null)
                return false;

            if (!AbilityActivationRules.CanAttempt(ability.IsActive, tags != null ? tags.Container : null, ability.BlockedByTags))
                return false;

            StatCollection sourceStats = stats?.Stats;
            context = new AbilityContext(this, ability, runtimeOwner, sourceStats,
                targetStatCollection ?? sourceStats, data);
            return ability.CanStart(context, out _);
        }

        private void GiveSetupAbilities()
        {
            if (abilitySetup == null)
                return;

            foreach (AbilitySO ability in abilitySetup)
                TryGiveAbility(ability);
        }
    }
}
