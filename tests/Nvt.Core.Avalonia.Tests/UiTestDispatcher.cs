// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Threading;
using Nvt.Core.Avalonia.Threading;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Avalonia.Tests;

/// <summary>Keeps the dispatcher captured at the start of each headless test or window.</summary>
internal static class UiTestDispatcher
{
    private static readonly ConditionalWeakTable<object, Dispatcher> _dispatchers = new();

    internal static void WaitForCallback(Dispatcher dispatcher, SignalWait callback, CancellationToken cancellationToken)
    {
        Assert.False(dispatcher.CheckAccess());
        dispatcher.Post(() => callback.Set());
        TaskBlock.UntilComplete(callback.WaitAsync(cancellationToken));
    }

    internal static Dispatcher Capture(object owner)
    {
        if (owner is Window window)
        {
            window.VerifyAccess();
        }
        return _dispatchers.GetValue(owner, static _ =>
        {
            if (SynchronizationContext.Current is not AvaloniaSynchronizationContext)
            {
                throw new InvalidOperationException("Capture the test dispatcher on the UI thread.");
            }
            return UiThread.RegisterCurrentDispatcher();
        });
    }
}
