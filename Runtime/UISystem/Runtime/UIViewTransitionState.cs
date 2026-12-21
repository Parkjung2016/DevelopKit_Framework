namespace PJDev.DevelopKit.Framework.UISystem.Runtime
{
    internal struct UIViewTransitionState
    {
        private int version;

        private UIViewState state;

        internal readonly UIViewState State => state;
        internal readonly bool IsVisible => State is UIViewState.Showing or UIViewState.Shown;
        internal readonly bool CanHide => State is not (UIViewState.Hidden or UIViewState.Hiding);

        internal int Begin(UIViewState next)
        {
            state = next;
            return ++version;
        }

        internal readonly bool IsCurrent(int candidate) => candidate == version;

        internal void Complete(UIViewState next) => state = next;
    }
}
