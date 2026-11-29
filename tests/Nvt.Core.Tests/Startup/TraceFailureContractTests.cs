// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Startup;
using Nvt.Core.TestSupport;
using Xunit;
using SharedWorkspace = Nvt.Core.TestSupport.TestWorkspace;

namespace Nvt.Core.Tests.Startup;

public sealed class TraceFailureContractTests
{
    [Theory]
    [InlineData("io")]
    [InlineData("access")]
    [InlineData("unsupported")]
    [InlineData("argument")]
    public void HandledHostCallbackFailureSealsCompletionAndClosesFile(string kind)
    {
        using var workspace = SharedWorkspace.Create();
        string path = workspace.GetPath("trace.json");
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        StartupTrace trace = StartupTrace.Create(path, time, () => 0);
        Exception failure = CreateFailure(kind);
        int calls = 0;

        bool written = trace.Complete("ready", "test-v1", _ =>
        {
            calls++;
            throw failure;
        });

        Assert.False(written);
        Assert.Equal(1, calls);
        Assert.False(trace.Complete("again", "test-v1", _ => calls++));
        Assert.Equal(1, calls);
        using var exclusive = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.True(exclusive.CanWrite);
    }

    private static Exception CreateFailure(string kind) => kind switch
    {
        "io" => new IOException("Synthetic write failure."),
        "access" => new UnauthorizedAccessException("Synthetic access failure."),
        "unsupported" => new NotSupportedException("Synthetic unsupported output."),
        "argument" => new ArgumentException("Synthetic invalid output."),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
