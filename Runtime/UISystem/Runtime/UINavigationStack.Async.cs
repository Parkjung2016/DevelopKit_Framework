#if UNITASK_INSTALLED
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PJDev.DevelopKit.Framework.UISystem.Runtime
{
    internal sealed partial class UINavigationStack
    {
        public async UniTask PushAsync(UIScreenBase screen, object context, CancellationToken cancellationToken)
        {
            if (screen == null)
                return;

            UIScreenBase current = Peek;
            if (current != null && current != screen)
                await current.Hide(false, cancellationToken);

            screens.MoveToTop(screen);

            await screen.Show(context, cancellationToken);
        }
    }
}
#endif
