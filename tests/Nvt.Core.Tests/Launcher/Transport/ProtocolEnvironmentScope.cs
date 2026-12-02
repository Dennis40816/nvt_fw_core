// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Hosting;

namespace Nvt.Core.Tests.Launcher.Transport;

/// <summary>Restores process environment after a test in the shared serial process collection.</summary>
internal sealed class ProtocolEnvironmentScope : IDisposable
{
    private readonly (string Key, string? Value)[] _originals;
    private readonly List<ProtocolEnvironmentScope> _changes = [];

    internal ProtocolEnvironmentScope(params (string Key, string? Value)[] values)
    {
        _originals = values.Select(static value =>
            (value.Key, HostEnvironment.GetVariable(value.Key))).ToArray();
        int applied = 0;
        try
        {
            foreach ((string key, string? value) in values)
            {
                Environment.SetEnvironmentVariable(key, value);
                applied++;
            }
        }
        catch
        {
            _originals = _originals[..applied];
            Dispose();
            throw;
        }
    }

    /// <summary>Changes one more variable. Disposal undoes these changes first, newest first.</summary>
    internal void Set(string key, string? value) => _changes.Add(new ProtocolEnvironmentScope((key, value)));

    public void Dispose()
    {
        for (int index = _changes.Count - 1; index >= 0; index--)
        {
            _changes[index].Dispose();
        }
        _changes.Clear();
        foreach ((string key, string? value) in _originals)
        {
            Environment.SetEnvironmentVariable(key, value);
        }
    }
}
