// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
using System.Globalization;
using System.Text;
using Nvt.Core.Processes;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.TestProbe;

internal sealed class ProbeWorkspace : IAsyncDisposable
{
    internal static readonly TimeSpan Bound = TimeSpan.FromSeconds(5);
    private readonly List<Process> _processes = [];
    private readonly HashSet<string> _pidMarkers = new(StringComparer.Ordinal);
    private readonly Nvt.Core.TestSupport.TestWorkspace _workspace = Nvt.Core.TestSupport.TestWorkspace.Create();
    internal string Root => _workspace.RootPath;
    internal string Executable { get; private set; } = Path.Combine(AppContext.BaseDirectory, "probe",
        OperatingSystem.IsWindows() ? "Nvt.Core.TestProbe.exe" : "Nvt.Core.TestProbe");

    internal string PathFor(string name) => Path.Combine(Root, name);

    internal void WatchTree(string marker)
    {
        foreach (string suffix in new[] { "", ".root", ".child", ".middle" })
        {
            _pidMarkers.Add(marker + suffix);
        }
    }

    internal Process Start(string[] args, Action<ProcessStartInfo>? configure = null)
    {
        var info = new ProcessStartInfo
        {
            FileName = Executable,
            WorkingDirectory = Root,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string key in info.Environment.Keys.Where(key => key.StartsWith("CORE_TEST_", StringComparison.Ordinal)).ToArray())
        {
            info.Environment.Remove(key);
        }
        foreach (string argument in args)
        {
            info.ArgumentList.Add(argument);
        }
        configure?.Invoke(info);
        var process = Assert.IsType<Process>(ProcessLaunchGate.Start(info));
        _processes.Add(process);
        return process;
    }

    internal void CopyAndRename() => Executable = CopyAndRename(Executable, PathFor("renamed output"));

    internal static string CopyAndRename(string executable, string target)
    {
        string source = Path.GetDirectoryName(executable)!;
        Directory.CreateDirectory(target);
        foreach (string directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, directory)));
        }
        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            _ = new FileInfo(file).CopyTo(Path.Combine(target, Path.GetRelativePath(source, file)));
        }
        string copied = Path.Combine(target, Path.GetFileName(executable));
        string renamed = Path.Combine(target, OperatingSystem.IsWindows() ? "worker helper.exe" : "worker helper");
        TestFiles.Move(copied, renamed);
        return renamed;
    }

    internal static async Task ExitAsync(Process process, int expected, int seconds = 5)
    {
        await process.WaitForExitAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(seconds), TestContext.Current.CancellationToken);
        Assert.Equal(expected, process.ExitCode);
    }

    internal static async Task<string> ReadAsync(StreamReader reader) =>
        await reader.ReadToEndAsync(TestContext.Current.CancellationToken)
            .WaitAsync(Bound, TestContext.Current.CancellationToken);

    internal static async Task<byte[]> ReadAsync(Stream stream)
    {
        using var bytes = new MemoryStream();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(Bound);
        await stream.CopyToAsync(bytes, timeout.Token).WaitAsync(Bound, TestContext.Current.CancellationToken);
        return bytes.ToArray();
    }

    internal static async Task<string> MarkerAsync(string path)
    {
        long started = TimeProvider.System.GetTimestamp();
        while (TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(5))
        {
            try
            {
                string text = await TestFiles.ReadAllTextAsync(path, TestContext.Current.CancellationToken);
                if (text.Length != 0)
                {
                    return text;
                }
            }
            catch (IOException)
            {
                // The child can still be completing its marker write.
            }
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
        throw new TimeoutException("The child did not write its marker within five seconds.");
    }

    internal async Task<Process> ChildAsync(string marker)
    {
        string text = await MarkerAsync(marker);
        int pid = int.Parse(text, CultureInfo.InvariantCulture);
        var child = Process.GetProcessById(pid);
        _processes.Add(child);
        return child;
    }

    internal static async Task FileAsync(string path, string expected) =>
        Assert.Equal(Encoding.UTF8.GetBytes(expected), await TestFiles.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));

    internal static async Task KillAsync(Process process)
    {
        if (!process.HasExited)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException) when (process.HasExited)
            {
                // The process exited between the observation and the kill.
            }
        }
        await process.WaitForExitAsync(CancellationToken.None).WaitAsync(Bound, CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        var errors = new List<Exception>();
        foreach (var process in _processes)
        {
            Exception? error = await Record.ExceptionAsync(() => KillAsync(process));
            if (error is not null)
            {
                errors.Add(error);
            }
        }
        // An exited middle process can leave a leaf outside the root's current process tree.
        foreach (string marker in _pidMarkers)
        {
            Exception? error = await Record.ExceptionAsync(async () =>
            {
                try
                {
                    if (File.Exists(marker) && int.TryParse(await TestFiles.ReadAllTextAsync(marker, CancellationToken.None),
                        NumberStyles.None, CultureInfo.InvariantCulture, out int pid))
                    {
                        using var child = Process.GetProcessById(pid);
                        await KillAsync(child);
                    }
                }
                catch (ArgumentException)
                {
                    // The recorded process has already exited.
                }
            });
            if (error is not null)
            {
                errors.Add(error);
            }
        }
        foreach (var process in _processes)
        {
            process.Dispose();
        }
        await _workspace.DisposeAsync();
        if (errors.Count != 0)
        {
            throw new AggregateException("Probe cleanup failed.", errors);
        }
    }
}
