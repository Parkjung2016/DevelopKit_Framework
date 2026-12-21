using PJDev.DevelopKit.Framework.StatSystem.Runtime;
using UnityEngine;
using System;

namespace PJDev.DevelopKit.Framework.AbilitySystem.Runtime
{
    /// <summary>Ability 한 번의 실행에 필요한 객체, 스탯, 추가 데이터를 전달합니다.</summary>
    public readonly struct AbilityContext
    {
        private readonly object data;

        public AbilityContext(
            ObjectAbilitySystem system,
            AbilitySO ability,
            MonoBehaviour owner,
            StatCollection sourceStats,
            StatCollection targetStats,
            object data = null)
        {
            System = system;
            Ability = ability;
            Owner = owner;
            SourceStats = sourceStats;
            TargetStats = targetStats ?? sourceStats;
            this.data = data;
        }

        public ObjectAbilitySystem System { get; }
        public AbilitySO Ability { get; }
        public MonoBehaviour Owner { get; }

        /// <summary>추가 데이터가 요청한 타입이면 반환합니다. 없거나 타입이 다르면 false를 반환합니다.</summary>
        public bool TryGetData<T>(out T value)
        {
            if (data is T match)
            {
                value = match;
                return true;
            }

            value = default;
            return false;
        }

        /// <summary>Owner를 반환하거나, Owner 기준으로 같은 오브젝트, 부모, 자식 순서로 컴포넌트를 찾습니다.</summary>
        /// <exception cref="InvalidOperationException">Owner가 없거나 요청한 컴포넌트를 찾지 못했습니다.</exception>
        public T GetOwner<T>() where T : MonoBehaviour
        {
            if (Owner == null)
                throw new InvalidOperationException($"Cannot find Ability owner '{typeof(T).Name}': no owner is assigned.");

            if (Owner is T match)
                return match;

            T component = Owner.GetComponentInParent<T>(true);
            if (component == null)
                component = Owner.GetComponentInChildren<T>(true);
            if (component != null)
                return component;

            throw new InvalidOperationException(
                $"Ability owner '{Owner.name}' has no '{typeof(T).Name}' component in its hierarchy.");
        }
        private StatCollection SourceStats { get; }
        private StatCollection TargetStats { get; }

        public StatCollection GetStats(AbilityStatTarget target) =>
            target == AbilityStatTarget.Self ? SourceStats : TargetStats;
    }

    public enum AbilityStatTarget
    {
        Self,
        Target
    }
}
