using PJDev.DevelopKit.Framework.StatSystem.Runtime;

using UnityEngine;

namespace PJDev.DevelopKit.Framework.AbilitySystem.Runtime
{
    /// <summary>Ability 한 번의 실행에 필요한 객체와 스탯 정보를 전달합니다.</summary>
    public readonly struct AbilityContext
    {
        public AbilityContext(
            ObjectAbilitySystem system,
            AbilitySO ability,
            UnityEngine.Object owner,
            StatCollection sourceStats,
            StatCollection targetStats)
        {
            System = system;
            Ability = ability;
            Owner = owner;
            SourceStats = sourceStats;
            TargetStats = targetStats ?? sourceStats;
        }

        public ObjectAbilitySystem System { get; }
        public AbilitySO Ability { get; }
        public UnityEngine.Object Owner { get; }

        /// <summary>Owner를 반환하거나, Owner 기준으로 같은 오브젝트, 부모, 자식 순서로 컴포넌트를 찾습니다.</summary>
        public T GetOwner<T>() where T : UnityEngine.Object
        {
            if (Owner == null)
                return null;

            if (Owner is T match)
                return match;

            Transform ownerTransform = Owner switch
            {
                Component component => component.transform,
                GameObject obj => obj.transform,
                _ => null
            };

            if (ownerTransform == null || !typeof(Component).IsAssignableFrom(typeof(T)))
                return null;

            return ownerTransform.GetComponentInParent(typeof(T), true) as T
                ?? ownerTransform.GetComponentInChildren(typeof(T), true) as T;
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
