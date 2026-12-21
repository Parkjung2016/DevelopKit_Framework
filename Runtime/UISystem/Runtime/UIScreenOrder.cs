using System.Collections.Generic;

namespace PJDev.DevelopKit.Framework.UISystem.Runtime
{
    internal readonly struct UIScreenOrder<T> where T : class
    {
        private readonly List<T> screens;

        internal UIScreenOrder(List<T> screens) => this.screens = screens;

        internal int Count => screens.Count;
        internal T Top => Count > 0 ? screens[^1] : null;
        internal T this[int index] => screens[index];

        internal void MoveToTop(T screen)
        {
            screens.Remove(screen);
            screens.Add(screen);
        }

        internal bool Contains(T screen) => screens.Contains(screen);
        internal void Remove(T screen) => screens.Remove(screen);
        internal void RemoveTop() => screens.RemoveAt(Count - 1);
        internal void Clear() => screens.Clear();

        internal void CopyTo(List<T> buffer)
        {
            buffer.Clear();
            buffer.AddRange(screens);
        }
    }
}
