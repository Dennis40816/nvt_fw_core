// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using System.Collections.ObjectModel;

namespace Nvt.Core.Processes;

/// <summary>Process launch request prepared by the host.</summary>
public sealed class ExternalProcessStartInfo
{
    /// <summary>Creates a process launch request with an argument list, not a shell command line.</summary>
    public ExternalProcessStartInfo(
        string executablePath,
        string workingDirectory,
        IEnumerable<string> arguments,
        TimeSpan timeout)
        : this(executablePath, workingDirectory, arguments, timeout, null)
    {
    }

    /// <summary>Creates a launch request with a snapshot of the complete child environment.</summary>
    /// <exception cref="ArgumentException">On Windows, two environment names differ only by case.</exception>
    public ExternalProcessStartInfo(
        string executablePath,
        string workingDirectory,
        IEnumerable<string> arguments,
        TimeSpan timeout,
        IReadOnlyDictionary<string, string>? environment)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        ArgumentNullException.ThrowIfNull(arguments);
        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), timeout, "Timeout must be positive.");
        }

        ExecutablePath = executablePath;
        WorkingDirectory = workingDirectory;
        Arguments = (string[])[.. arguments];
        Timeout = timeout;
        EnvironmentOverride = environment is null ? null : new ReadOnlyDictionary<string, string>(
            new Dictionary<string, string>(environment,
                OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal));
    }

    /// <summary>Resolved executable path.</summary>
    public string ExecutablePath { get; }

    /// <summary>Directory used as the process working directory.</summary>
    public string WorkingDirectory { get; }

    /// <summary>Expanded arguments passed through ProcessStartInfo.ArgumentList.</summary>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>Maximum process execution time.</summary>
    public TimeSpan Timeout { get; }

    /// <summary>Complete child environment. Null inherits the host environment and an empty snapshot clears it.</summary>
    /// <remarks>Keys use ordinal comparison, ignoring case on Windows.</remarks>
    public IReadOnlyDictionary<string, string>? EnvironmentOverride { get; }
}
