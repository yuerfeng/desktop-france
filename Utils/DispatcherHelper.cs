using System;
using Microsoft.UI.Dispatching;

namespace DesktopFrance.Utils
{
    public static class DispatcherHelper
    {
        private static DispatcherQueue? _dispatcherQueue;

        public static DispatcherQueue? DispatcherQueue => _dispatcherQueue;

        public static void Initialize(DispatcherQueue dispatcherQueue)
        {
            _dispatcherQueue = dispatcherQueue;
        }

        public static void InvokeOnUIThread(Action action)
        {
            if (_dispatcherQueue == null)
            {
                action();
                return;
            }

            if (_dispatcherQueue.HasThreadAccess)
                action();
            else
                _dispatcherQueue.TryEnqueue(() => action());
        }

        public static void BeginInvokeOnUIThread(Action action)
        {
            if (_dispatcherQueue == null)
            {
                action();
                return;
            }
            _dispatcherQueue.TryEnqueue(() => action());
        }
    }
}
