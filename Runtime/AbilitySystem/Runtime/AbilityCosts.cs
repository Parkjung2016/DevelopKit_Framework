using System;
using System.Collections.Generic;
using PJDev.DevelopKit.Framework.StatSystem.Runtime;

namespace PJDev.DevelopKit.Framework.AbilitySystem.Runtime
{
    internal static class AbilityCosts
    {
        internal static bool CanPay(IReadOnlyList<Group> costGroups, StatCollection statCollection, out string failureReason)
        {
            for (int i = 0; i < costGroups.Count; i++)
            {
                Group cost = costGroups[i];
                if (statCollection == null || !statCollection.TryGetStat(cost.StatId, out Stat stat))
                {
                    failureReason = $"Cost Stat '{cost.StatId.Value}' was not found.";
                    return false;
                }

                if (stat.BaseValue - cost.Calculate(stat) < stat.MinValue)
                {
                    failureReason = $"Not enough {stat.Id.Value}.";
                    return false;
                }
            }

            failureReason = null;
            return true;
        }

        internal static void Pay(IReadOnlyList<Group> costGroups, StatCollection statCollection)
        {
            for (int i = 0; i < costGroups.Count; i++)
            {
                Group cost = costGroups[i];
                if (statCollection != null && statCollection.TryGetStat(cost.StatId, out Stat stat))
                    stat.AddBaseValue(-cost.Calculate(stat));
            }
        }

        internal static IReadOnlyList<Group> Build(IReadOnlyList<AbilityStatCost> statCosts)
        {
            int capacity = statCosts?.Count ?? 0;
            List<Group> groups = null;

            for (int i = 0; i < capacity; i++)
            {
                AbilityStatCost cost = statCosts[i];
                if (cost == null || !cost.HasCost)
                    continue;

                groups ??= new List<Group>(capacity);
                int groupIndex = -1;
                for (int j = 0; j < groups.Count; j++)
                {
                    if (groups[j].StatId.Equals(cost.StatId))
                    {
                        groupIndex = j;
                        break;
                    }
                }

                Group group = groupIndex >= 0
                    ? groups[groupIndex]
                    : new Group(cost.StatId);
                group.Add(cost);

                if (groupIndex >= 0)
                    groups[groupIndex] = group;
                else
                    groups.Add(group);
            }

            return groups != null ? groups : Array.Empty<Group>();
        }

        internal static float Calculate(float amount, float value, float percent) =>
            Math.Max(0f, amount + value * percent * 0.01f);

        internal struct Group
        {
            private float amount;
            private float baseValuePercent;
            private float maxValuePercent;

            public Group(StatId statId)
            {
                StatId = statId;
                amount = 0f;
                baseValuePercent = 0f;
                maxValuePercent = 0f;
            }

            public StatId StatId { get; }

            public void Add(AbilityStatCost cost)
            {
                amount += cost.Amount;
                if (cost.PercentBase == StatCostPercentBase.MaxValue)
                    maxValuePercent += cost.Percent;
                else
                    baseValuePercent += cost.Percent;
            }

            public float Calculate(Stat stat) =>
                AbilityCosts.Calculate(amount + stat.BaseValue * baseValuePercent * 0.01f, stat.MaxValue, maxValuePercent);
        }
    }
}
