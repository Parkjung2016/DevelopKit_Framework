using System;
using System.Collections.Generic;

namespace PJDev.DevelopKit.Framework.GameplayTagSystem.Runtime
{
    internal static class GameplayTagIndexSet
    {
        internal static bool Add(List<int> indices, int value)
        {
            int index = BinarySearchUtility.Search(indices, value);
            if (index >= 0)
                return false;

            indices.Insert(~index, value);
            return true;
        }

        internal static bool Remove(List<int> indices, int value)
        {
            int index = BinarySearchUtility.Search(indices, value);
            if (index < 0)
                return false;

            indices.RemoveAt(index);
            return true;
        }

        internal static void Intersect(List<int> a, List<int> b, List<int> dst)
        {
            int i = 0, j = 0;
            while (i < a.Count && j < b.Count)
            {
                int aElement = a[i], bElement = b[j];
                if (aElement == bElement)
                {
                    dst.Add(aElement);
                    i++;
                    j++;
                    continue;
                }

                if (aElement < bElement)
                {
                    i++;
                    continue;
                }

                j++;
            }
        }

        internal static void Union(List<int> a, List<int> b, List<int> dst)
        {
            dst.Capacity = Math.Max(dst.Capacity, a.Count + b.Count);

            int i = 0, j = 0;
            while (i < a.Count && j < b.Count)
            {
                int aElement = a[i], bElement = b[j];
                if (aElement == bElement)
                {
                    dst.Add(aElement);
                    i++;
                    j++;
                    continue;
                }

                if (aElement < bElement)
                {
                    dst.Add(aElement);
                    i++;
                    continue;
                }

                dst.Add(bElement);
                j++;
            }

            for (; i < a.Count; i++)
                dst.Add(a[i]);

            for (; j < b.Count; j++)
                dst.Add(b[j]);
        }
    }
}
