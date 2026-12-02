// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using System.Text;
using Nvt.Core.Hosting;

namespace Nvt.Core.TestSupport;

internal static class ProbeCompletion
{
    // Shared by parent and child; this watchdog never determines whether a handle was released.
    internal static TimeSpan WaitBudget { get; } = ReadWaitBudget();

    internal static async Task SignalAsync(string marker, string observation, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(marker, FileMode.CreateNew, FileAccess.Write, FileShare.Read,
            bufferSize: 4096, FileOptions.Asynchronous);
        await stream.WriteAsync(Encoding.UTF8.GetBytes(observation), cancellationToken).ConfigureAwait(false);
    }

    private static TimeSpan ReadWaitBudget()
    {
        const string variable = "NVT_LINKED_PROBE_WAIT_SECONDS";
        string? raw = HostEnvironment.GetVariable(variable);
        if (raw is null) { return TimeSpan.FromMinutes(5); }
        if (int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) && seconds is > 0 and <= 86_400)
        {
            return TimeSpan.FromSeconds(seconds);
        }
        throw new InvalidOperationException($"{variable} must be an integer from 1 through 86400.");
    }
}
