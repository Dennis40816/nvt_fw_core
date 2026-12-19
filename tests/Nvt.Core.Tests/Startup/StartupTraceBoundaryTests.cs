// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using Nvt.Core.Startup;
using Nvt.Core.TestSupport;
using Xunit;
using SharedWorkspace = Nvt.Core.TestSupport.TestWorkspace;

namespace Nvt.Core.Tests.Startup;

public sealed class StartupTraceBoundaryTests
{
    [Fact]
    public async Task StagesAtTheSameTimestampKeepInsertionOrderAndRepeatedNames()
    {
        using var workspace = SharedWorkspace.Create();
        string path = workspace.GetPath("trace.json");
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        StartupTrace trace = StartupTrace.Create(path, time, () => 0);

        trace.Mark("load");
        trace.Mark("configure");
        trace.Mark("load");
        bool written = trace.Complete("ready", "test-v1");

        Assert.True(written);
        using JsonDocument document = JsonDocument.Parse(
            await TestFiles.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        JsonElement[] stages = [.. document.RootElement.GetProperty("stages").EnumerateArray()];
        Assert.Equal(["managed-entry", "load", "configure", "load", "ready"],
            stages.Select(stage => stage.GetProperty("name").GetString()));
        Assert.Equal([0d, 0d, 0d, 0d, 0d],
            stages.Select(stage => stage.GetProperty("deltaMilliseconds").GetDouble()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void InvalidFinalStageAllowsCompletionWithACorrectedStage(string? stage)
    {
        using var workspace = SharedWorkspace.Create();
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        StartupTrace trace = StartupTrace.Create(workspace.GetPath("trace.json"), time, () => 0);

        var error = Assert.ThrowsAny<ArgumentException>(() => trace.Complete(stage!, "test-v1"));

        Assert.Equal("stage", error.ParamName);
        Assert.True(trace.Complete("ready", "test-v1"));
    }

    [Fact]
    public void FailedCompletionRemainsFinalAfterTheDestinationBecomesWritable()
    {
        using var workspace = SharedWorkspace.Create();
        string directory = workspace.GetPath("output");
        string path = workspace.GetPath("output/trace.json");
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        StartupTrace trace = StartupTrace.Create(path, time, () => 0);
        Assert.False(trace.Complete("ready", "test-v1"));
        Directory.CreateDirectory(directory);

        bool retried = trace.Complete("retry", "test-v1");

        Assert.False(retried);
        Assert.False(File.Exists(path));
    }
}
