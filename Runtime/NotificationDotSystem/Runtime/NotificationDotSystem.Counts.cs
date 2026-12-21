using System;
using System.Collections.Generic;

namespace PJDev.DevelopKit.Framework.NotificationDotSystem.Runtime
{
    internal sealed partial class NotificationDotSystem
    {
        private struct Counts
        {
            private int manualCount;
            private long dependencyCount;
            private int? countOverride;
            private long acknowledgedCount;
            public long TotalCount;

            private readonly long RawDirectCount => manualCount + dependencyCount;
            public readonly long DirectCount => countOverride ?? Math.Max(0, RawDirectCount - acknowledgedCount);
            public readonly bool HasOverride => countOverride.HasValue;

            public long SetOverride(int? count)
            {
                long previous = DirectCount;
                countOverride = count.HasValue ? Math.Max(0, count.Value) : null;
                return DirectCount - previous;
            }

            public long AddManual(int amount) => SetManual(ToPublicCount((long)manualCount + amount));

            public long SetManual(int count)
            {
                count = Math.Max(0, count);
                bool startsNewOccurrence = manualCount == count && count > 0 && acknowledgedCount > 0;
                if (manualCount == count && !startsNewOccurrence)
                    return 0;

                long previous = DirectCount;
                manualCount = count;
                if (startsNewOccurrence)
                    acknowledgedCount = 0;
                else
                    ClampAcknowledged();
                return DirectCount - previous;
            }

            public long Visit()
            {
                long previous = DirectCount;
                countOverride = null;
                acknowledgedCount = RawDirectCount;
                return DirectCount - previous;
            }

            public long ResetManual()
            {
                long previous = DirectCount;
                manualCount = 0;
                countOverride = null;
                acknowledgedCount = 0;
                return DirectCount - previous;
            }

            public long AddDependency(long delta)
            {
                if (delta == 0)
                    return 0;

                long previous = DirectCount;
                dependencyCount += delta;
                ClampAcknowledged();
                return DirectCount - previous;
            }

            private void ClampAcknowledged()
            {
                if (acknowledgedCount > RawDirectCount)
                    acknowledgedCount = Math.Max(0, RawDirectCount);
            }
        }

        private void ChangeDependencyCount(Node node, long previous, long count) =>
            ApplyDelta(node, node.Counts.AddDependency(count - previous));

        private void ApplyDelta(Node node, long delta)
        {
            if (delta == 0)
                return;

            for (Node current = node; current != null && current != root; current = current.Parent)
            {
                int previous = ToPublicCount(current.Counts.TotalCount);
                if (batchDepth > 0)
                {
                    batchPreviousCounts ??= new Dictionary<Node, int>();
                    if (!batchPreviousCounts.ContainsKey(current))
                        batchPreviousCounts.Add(current, previous);
                }

                current.Counts.TotalCount += delta;
                if (current.Counts.TotalCount < 0)
                    current.Counts.TotalCount = 0;

                int count = ToPublicCount(current.Counts.TotalCount);
                UpdateDependencyLinks(current, count);
            }

            if (batchDepth > 0)
                return;

            for (Node current = node; current != null && current != root; current = current.Parent)
            {
                int count = ToPublicCount(current.Counts.TotalCount);
                int previous = ToPublicCount(current.Counts.TotalCount - delta);
                Publish(current, previous, count);
            }
        }

        private void UpdateDependencyLinks(Node source, int count)
        {
            if (!linksBySource.TryGetValue(source, out List<DependencyLink> links))
                return;

            for (int i = 0; i < links.Count; i++)
            {
                DependencyLink link = links[i];
                long previous = link.Contribution;
                long next = GetDependencyContribution(count, link.Mode);
                link.Contribution = next;
                ChangeDependencyCount(link.Target, previous, next);
            }
        }

        private void EndBatch()
        {
            if (batchDepth <= 0)
                return;

            batchDepth--;
            if (batchDepth > 0 || batchPreviousCounts == null)
                return;

            foreach (KeyValuePair<Node, int> pair in batchPreviousCounts)
                Publish(pair.Key, pair.Value, ToPublicCount(pair.Key.Counts.TotalCount));

            batchPreviousCounts.Clear();
        }

        private void Publish(Node node, int previous, int count)
        {
            if (previous == count)
                return;

            var change = new NotificationDotChange(node.Key, previous, count);
            node.Changed?.Invoke(change);
            Changed?.Invoke(change);
        }

        private static long GetDependencyContribution(
            long count,
            NotificationDotDependencyMode mode) =>
            mode == NotificationDotDependencyMode.Count
                ? Math.Max(0, count)
                : count > 0 ? 1 : 0;

        private static int ToPublicCount(long count) =>
            count <= 0 ? 0 : count >= int.MaxValue ? int.MaxValue : (int)count;
    }
}
