// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Recovery;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Recovery.Execution;

/// <summary>Stops real executors at observable physical boundaries and reloads the surviving prefix.</summary>
public sealed class RecoveryInterruptionTests
{
    /// <summary>Each observable delete boundary preserves exactly its physical prefix after a parent hard stop.</summary>
    [Theory]
    [MemberData(nameof(PhysicalBoundaries))]
    public async Task RealExecutorHardStopReloadsPhysicalPrefix(string shape, int deletion, string side)
    {
        RecoveryEvidenceFixture.RequireNative();
        using var fixture = shape switch
        {
            "staging" => await RecoveryEvidenceFixture.CreateFullStagingAsync(),
            "root-with-staging-marker" => await RecoveryEvidenceFixture.CreatePromotedBeforeMarkerUpdateAsync(),
            _ => await RecoveryEvidenceFixture.CreateAsync(withLauncherState: shape == "root-with-launcher-state"),
        };
        string parent = Path.GetDirectoryName(fixture.ManagedRoot)!;
        var marker = RecoveryHardStopChild.Marker(fixture.Transaction);
        RecoveryHardStop.WriteJson(fixture.MarkerPath, marker);
        string scenario = Path.Combine(parent, "hard-stop-scenario.json");
        RecoveryHardStop.WriteJson(scenario, marker);
        using (var lease = await fixture.ApplicationStore.TryAcquireWriteLeaseAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken))
            Assert.True(lease.IsAcquired);
        string[] order = DeletionOrder(fixture, shape);
        Assert.Equal(shape is "root" or "root-with-staging-marker" ? 25 : 26, order.Length);
        int removed = side == "before" ? deletion - 1 : deletion;
        var expected = ExpectedPrefix(parent, order, removed);
        string signal = Path.Combine(parent, "hard-stop-ready");
        string boundary = side + ":" + deletion.ToString(System.Globalization.CultureInfo.InvariantCulture);
        await using var child = RecoveryHardStop.Start("recovery-executor", scenario, boundary, signal);
        await RecoveryHardStop.StopAsync(child, signal, boundary);
        Assert.Equal(expected, RecoveryHardStop.Snapshot(parent));
        await AssertRestartAsync(fixture, parent, scenario, shape, removed, order.Length);
    }

    private static SortedDictionary<string, string> ExpectedPrefix(string parent, string[] order, int deletion)
    {
        var expected = RecoveryHardStop.Snapshot(parent);
        foreach (string path in order.Take(deletion)) Assert.True(expected.Remove(path), path);
        return expected;
    }

    private static async Task AssertRestartAsync(RecoveryEvidenceFixture original, string parent, string scenario,
        string shape, int deletion, int total)
    {
        var marker = await RecoveryHardStop.ReadJsonAsync<ManagedSetupMarker>(scenario);
        using var restarted = RecoveryEvidenceFixture.Reopen(parent, RecoveryHardStopChild.Transaction(marker),
            shape == "root-with-launcher-state");
        var state = await restarted.ApplicationStore.LoadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(deletion == 0 || (shape == "root-with-launcher-state" && deletion == 1)
            ? Nvt.Core.Launcher.Activation.VersionManagerStateLoadIssue.None
            : Nvt.Core.Launcher.Activation.VersionManagerStateLoadIssue.Missing, state.Issue);
        if (deletion == total)
        {
            Assert.False(File.Exists(original.MarkerPath));
            Assert.False(Directory.Exists(original.ManagedRoot));
            Assert.False(Directory.Exists(FileSystemManagedInstallationRootProbe.GetStagingContainerPath(original.ManagedRoot)));
            var diagnosis = new ManagedInstallationRecoveryExperience(restarted.ApplicationStore,
                new FileSystemManagedInstallationRootProbe(),
                new FileSystemManagedSetupRecoveryProbe(new SyntheticMarkerCodec(), SetupFixture.Ceiling, SetupFixture.Ceiling),
                new RecordingRecoveryLifetimeProbe(), restarted.CreateExecutor());
            Assert.Equal(ManagedSetupRecoveryOutcome.NoRecoveryNeeded,
                (await diagnosis.DiagnoseAsync(original.ManagedRoot, TestContext.Current.CancellationToken)).Outcome);
            return;
        }
        var fact = await new FileSystemManagedSetupRecoveryProbe(new SyntheticMarkerCodec(), SetupFixture.Ceiling,
            SetupFixture.Ceiling).ObserveAsync(restarted.ManagedRoot, restarted.StatePath, TestContext.Current.CancellationToken);
        Assert.Equal(ManagedSetupRecoveryFactKind.Exact, fact.Kind);
        int remaining = 0;
        var executor = restarted.CreateExecutor(count => remaining = count);
        var evidence = await executor.ObserveAsync(fact.Transaction!, TestContext.Current.CancellationToken);
        // Between seed removal and transaction directory removal, staging no longer proves a cleanup action.
        if (shape == "staging" && deletion is >= 13 and < 24)
        {
            Assert.Equal(ManagedSetupRecoveryEvidenceIssue.StateUnavailable, evidence.Issue);
            Assert.Null(evidence.ExecutionToken);
            Assert.Equal(0, remaining);
            Assert.True(File.Exists(restarted.MarkerPath));
            return;
        }
        // An empty final root is indistinguishable from a folder that somebody else created.
        if (shape == "root-with-staging-marker" && deletion == 23)
        {
            Assert.Equal(ManagedSetupRecoveryEvidenceIssue.Invalid, evidence.Issue);
            Assert.Null(evidence.ExecutionToken);
            Assert.True(File.Exists(restarted.MarkerPath));
            return;
        }
        Assert.Equal(ManagedSetupRecoveryEvidenceIssue.None, evidence.Issue);
        using var lease = await restarted.ApplicationStore.TryAcquireWriteLeaseAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        Assert.True(lease.IsAcquired);
        var result = await executor.ExecuteAsync(new(ManagedSetupRecoveryAction.RemoveIncompleteInstallation,
            evidence.ExecutionToken!), lease, TestContext.Current.CancellationToken);
        Assert.Equal(ManagedSetupRecoveryExecutionPortOutcome.Completed, result);
        Assert.Equal(total - deletion, remaining);
        Assert.False(File.Exists(restarted.MarkerPath));
        Assert.False(File.Exists(restarted.StatePath));
        Assert.False(File.Exists(restarted.LauncherStatePath));
        Assert.False(Directory.Exists(restarted.ManagedRoot));
        Assert.False(Directory.Exists(FileSystemManagedInstallationRootProbe.GetStagingContainerPath(restarted.ManagedRoot)));
    }

    /// <summary>Each target still exists at BeforeDelete and disappears before its paired AfterDelete.</summary>
    [Theory]
    [InlineData("root")]
    [InlineData("root-with-launcher-state")]
    [InlineData("staging")]
    public async Task DeleteHooksBracketEachPhysicalDeletionInOrder(string shape)
    {
        RecoveryEvidenceFixture.RequireNative();
        using var fixture = shape == "staging" ? await RecoveryEvidenceFixture.CreateFullStagingAsync()
            : await RecoveryEvidenceFixture.CreateAsync(withLauncherState: shape == "root-with-launcher-state");
        string parent = Path.GetDirectoryName(fixture.ManagedRoot)!;
        string[] order = DeletionOrder(fixture, shape);
        var observed = new List<(string Side, int Number)>();
        var executor = fixture.CreateExecutor(beforeDelete: count =>
        {
            Assert.True(Path.Exists(Path.Combine(parent, order[count - 1])), order[count - 1]);
            observed.Add(("before", count));
        }, afterDelete: count =>
        {
            Assert.False(Path.Exists(Path.Combine(parent, order[count - 1])), order[count - 1]);
            observed.Add(("after", count));
        });
        var evidence = await executor.ObserveAsync(fixture.Transaction, TestContext.Current.CancellationToken);
        Assert.Equal(ManagedSetupRecoveryEvidenceIssue.None, evidence.Issue);
        using var lease = await fixture.ApplicationStore.TryAcquireWriteLeaseAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        Assert.True(lease.IsAcquired);

        var result = await executor.ExecuteAsync(new(ManagedSetupRecoveryAction.RemoveIncompleteInstallation,
            evidence.ExecutionToken!), lease, TestContext.Current.CancellationToken);

        Assert.Equal(ManagedSetupRecoveryExecutionPortOutcome.Completed, result);
        Assert.Equal(Enumerable.Range(1, order.Length)
            .SelectMany(count => new[] { ("before", count), ("after", count) }), observed);
    }

    private static string[] DeletionOrder(RecoveryEvidenceFixture fixture, string shape)
    {
        string parent = Path.GetDirectoryName(fixture.ManagedRoot)!;
        string tree = shape == "staging" ? "managed.managed-setup-staging/" + fixture.Transaction.TransactionId : "managed";
        string version = tree + "/versions/1.0.6";
        string[] treeSteps =
        [
            version + "/tools/worker/1.0.0/worker.exe", version + "/docs/contracts/policy.json",
            version + "/profiles/built-in/index.json", version + "/.managed-admission.v1.json",
            version + "/FixtureProduct.exe", version + "/LICENSE.txt", version + "/README.txt",
            version + "/SHA256SUMS.txt", version + "/THIRD-PARTY-NOTICES.txt",
            tree + "/Distribution.exe", tree + "/FixtureProduct.Bootstrap.exe", tree + "/seed.json",
            version + "/tools/worker/1.0.0", version + "/docs/contracts", version + "/profiles/built-in",
            version + "/tools/worker", version + "/docs", version + "/profiles", version + "/tools",
            version + "/RELEASE-MANIFEST.json", version, tree + "/versions", tree,
        ];
        string[] states = shape == "root-with-launcher-state"
            ? [Path.GetRelativePath(parent, fixture.LauncherStatePath).Replace('\\', '/'), "state/state.json"] : ["state/state.json"];
        string[] container = shape == "staging" ? ["managed.managed-setup-staging"] : [];
        return [.. states, .. treeSteps, .. container, Path.GetFileName(fixture.MarkerPath)];
    }

    /// <summary>Enumerates both sides of all 25/26 root and 26 staging deletions, including marker removal.
    /// A final root whose marker still says staging adds its first payload, seed and closing tree deletions.</summary>
    public static IEnumerable<object[]> PhysicalBoundaries()
    {
        (string Shape, int Count)[] shapes = [("root", 25), ("root-with-launcher-state", 26), ("staging", 26)];
        foreach (var shape in shapes)
            foreach (int deletion in Enumerable.Range(1, shape.Count))
                foreach (string side in new[] { "before", "after" })
                    yield return [shape.Shape, deletion, side];
        foreach (int deletion in new[] { 2, 13, 21, 22, 23, 24 })
            yield return ["root-with-staging-marker", deletion, "after"];
    }
}
