// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless;
using Nvt.Core.Avalonia.Testing;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Icons;

/// <summary>Starts one headless icon session for the whole icon collection and disposes it once at the end.</summary>
public sealed class IconSessionFixture : IAsyncLifetime
{
    private HeadlessUnitTestSession? _session;

    /// <summary>Gets the running session.</summary>
    public HeadlessUnitTestSession Session =>
        this._session ?? throw new InvalidOperationException("The icon session is not started.");

    /// <inheritdoc />
    public ValueTask InitializeAsync()
    {
        this._session = HeadlessUnitTestSession.StartNew(typeof(IconsTestApplication));
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (this._session is { } started)
        {
            this._session = null;
            await AvaloniaTestHost.DisposeSessionAsync(started);
        }
    }
}
