namespace PJDev.DevelopKit.Framework.GameplayTagSystem.Runtime
{
    internal struct GameplayTagCounts
    {
        private int explicitCount;
        private int totalCount;

        internal readonly int Explicit => explicitCount;
        internal readonly int Total => totalCount;
        internal readonly bool IsEmpty => Explicit == 0 && Total == 0;

        internal bool AddExplicit() => explicitCount++ == 0;
        internal bool AddTotal(int count = 1)
        {
            bool wasEmpty = totalCount == 0;
            totalCount += count;
            return wasEmpty;
        }

        internal bool TryRemoveExplicit(out bool becameEmpty) =>
            TryDecrement(ref explicitCount, out becameEmpty);

        internal bool TryRemoveTotal(out bool becameEmpty) =>
            TryDecrement(ref totalCount, out becameEmpty);

        internal void ClearExplicit() => explicitCount = 0;
        internal void ClearTotal() => totalCount = 0;

        private static bool TryDecrement(ref int count, out bool becameEmpty)
        {
            becameEmpty = false;
            if (count <= 0)
                return false;

            becameEmpty = --count == 0;
            return true;
        }
    }
}
