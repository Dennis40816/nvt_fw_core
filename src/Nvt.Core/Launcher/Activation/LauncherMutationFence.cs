// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Contracts;

namespace Nvt.Core.Launcher.Activation;

/// <summary>Stable launcher-journal read category used by app mutation policy.</summary>
public enum LauncherMutationFenceIssue
{
    /// <summary>The journal is readable or absent and the typed projection is available.</summary>
    None,
    /// <summary>The journal is malformed or violates its protocol contract.</summary>
    Invalid,
    /// <summary>The journal cannot be read or durably changed.</summary>
    Unavailable,
}

/// <summary>Exact launcher-owner admissions that app mutation must protect.</summary>
public sealed record LauncherMutationProtection(
    LauncherMutationFenceIssue Issue,
    bool HasPendingActivation,
    ManagedVersionAdmission? ActiveOwner,
    ManagedVersionAdmission? LastKnownGoodOwner,
    IReadOnlyList<ManagedVersionAdmission> PendingOwners)
{
    internal static LauncherMutationProtection Project(LauncherBootstrapState? state)
    {
        ManagedVersionAdmission?[] owners = state?.Pending is { } p
            ? [p.Candidate.Owner, p.PreviousActive?.Owner, p.PreviousLastKnownGood?.Owner] : [];
        return new(LauncherMutationFenceIssue.None, state?.Pending is not null, state?.Active?.Owner,
            state?.LastKnownGood?.Owner, Array.AsReadOnly(owners.OfType<ManagedVersionAdmission>().Distinct().ToArray()));
    }

    /// <summary>Gets whether ordinary app mutation may proceed.</summary>
    public bool IsClear => Issue == LauncherMutationFenceIssue.None && !HasPendingActivation;

    /// <summary>Gets whether an exact admission owns active or pending launcher authority.</summary>
    public bool IsHardProtected(ManagedVersionAdmission admission)
    {
        ArgumentNullException.ThrowIfNull(admission);
        return admission == ActiveOwner || PendingOwners.Contains(admission);
    }

    /// <summary>Gets whether an exact admission owns only rollback authority.</summary>
    public bool IsLastKnownGoodOnly(ManagedVersionAdmission admission)
    {
        ArgumentNullException.ThrowIfNull(admission);
        return admission == LastKnownGoodOwner && !IsHardProtected(admission);
    }
}

/// <summary>Port projecting and retiring launcher ownership under the caller-held app-state lease.</summary>
public interface ILauncherMutationFence
{
    /// <summary>Loads one complete fail-closed launcher protection snapshot.</summary>
    ValueTask<LauncherMutationProtection> LoadAsync(CancellationToken cancellationToken);

    /// <summary>Durably rehomes a last-known-good-only owner to the current active launcher.</summary>
    ValueTask<LauncherMutationFenceIssue> RetireLastKnownGoodOwnerAsync(
        ManagedVersionAdmission expectedOwner,
        CancellationToken cancellationToken);
}

/// <summary>Projects the product's decoded launcher journal under the caller's application-state writer lease.</summary>
/// <param name="store">The store responsible for validating and persisting launcher state.</param>
public sealed class JsonLauncherMutationFence(ILauncherBootstrapStateStore store) : ILauncherMutationFence
{
    private readonly ILauncherBootstrapStateStore _store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public async ValueTask<LauncherMutationProtection> LoadAsync(CancellationToken cancellationToken = default)
    {
        LauncherBootstrapStateLoadResult loaded = await _store.LoadAsync(cancellationToken).ConfigureAwait(false);
        return loaded.IsSuccess || loaded.Issue == LauncherBootstrapStateLoadIssue.Missing
            ? LauncherMutationProtection.Project(loaded.State) : new(Failure(loaded), false, null, null, []);
    }

    /// <inheritdoc />
    public async ValueTask<LauncherMutationFenceIssue> RetireLastKnownGoodOwnerAsync(
        ManagedVersionAdmission expectedOwner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expectedOwner);
        LauncherBootstrapStateLoadResult loaded = await _store.LoadAsync(cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess || loaded.State is not { Pending: null } state ||
            !LauncherMutationProtection.Project(state).IsLastKnownGoodOnly(expectedOwner))
        {
            return Failure(loaded);
        }
        LauncherBootstrapState retired = LauncherBootstrapState.Create(state.ManagedRootIdentity, state.Active, state.Active, null, state.Failed);
        LauncherBootstrapStateSaveResult saved = await _store.TrySaveAsync(retired, cancellationToken).ConfigureAwait(false);
        return saved.IsSuccess ? LauncherMutationFenceIssue.None : LauncherMutationFenceIssue.Unavailable;
    }

    private static LauncherMutationFenceIssue Failure(LauncherBootstrapStateLoadResult loaded)
    {
        return loaded.Issue == LauncherBootstrapStateLoadIssue.Unavailable
            ? LauncherMutationFenceIssue.Unavailable : LauncherMutationFenceIssue.Invalid;
    }
}
