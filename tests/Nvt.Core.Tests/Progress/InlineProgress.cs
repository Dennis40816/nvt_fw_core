// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

namespace Nvt.Core.Tests.Progress;

/// <summary>Forwards progress synchronously to the supplied callback on the reporting thread.</summary>
/// <typeparam name="T">The type of progress value.</typeparam>
/// <param name="report">The callback invoked for each report.</param>
internal sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
{
    /// <summary>Invokes the callback immediately, allowing any exception to propagate.</summary>
    public void Report(T value) => report(value);
}
