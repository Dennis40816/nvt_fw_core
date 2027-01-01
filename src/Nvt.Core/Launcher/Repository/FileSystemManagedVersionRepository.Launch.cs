// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using Nvt.Core.Files.Windows;
using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Windows;

namespace Nvt.Core.Launcher.Repository;

public sealed partial class FileSystemManagedVersionRepository
{
    /// <inheritdoc />
    public async ValueTask<ManagedExecutableLaunchLeaseResult> AcquireApplicationLaunchLeaseAsync(
        string managedRoot, ManagedVersionAdmission admission, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(managedRoot);
        ArgumentNullException.ThrowIfNull(admission);
        if (!Path.IsPathFullyQualified(managedRoot))
        {
            return new(null, ManagedExecutableLaunchIssue.UnsafePath);
        }
        return (await AcquireApplicationLaunchLeaseAsync(managedRoot, admission, null, cancellationToken)
            .ConfigureAwait(false)).Launch;
    }

    internal async ValueTask<(ManagedVersionInventoryReadResult? Inventory, ManagedExecutableLaunchLeaseResult Launch)>
        AcquireApplicationLaunchLeaseAsync(string managedRoot, ManagedVersionAdmission admission,
            VersionManagerState? state, CancellationToken cancellationToken)
    {
        ManagedVersionInventoryReadResult? inventory = null;
        WindowsStablePathCustody? custody = null;
        try
        {
            string versionRoot = RepositoryPathSafety.GetExactVersionDirectory(
                Path.Combine(Path.GetFullPath(managedRoot), VersionsDirectoryName), admission.Version);
            WindowsStableCustodyResult acquired = WindowsStablePathCustody.TryAcquireImmutableTree(versionRoot,
                TreeLimits, cancellationToken, operations.CustodyHook);
            custody = acquired.Custody;
            PackageManifest? manifest = null;
            if (state is not null)
            {
                // Even if custody failed, inventory must distinguish a locked request from a damaged version.
                var roles = new InventoryRoles(state.ActiveVersion, state.LastKnownGoodVersion,
                    state.FailedActivationVersion, admission.Version);
                (inventory, manifest) = await ReadInventoryAsync(
                    managedRoot, state.Admissions, roles, cancellationToken).ConfigureAwait(false);
            }
            else if (custody is not null)
            {
                manifest = (await proof.VerifyWithManifestAsync(versionRoot, admission, cancellationToken)
                    .ConfigureAwait(false)).Manifest;
            }

            if (custody is null)
            {
                return (inventory, new(null, MapCustodyIssue(acquired.Issue)));
            }
            PackageFile? application = manifest?.Files.FirstOrDefault(file =>
                string.Equals(file.Path, _descriptor.ApplicationExecutableRelativePath, StringComparison.Ordinal));
            if (application is null)
            {
                return (inventory, new(null, ManagedExecutableLaunchIssue.Tampered));
            }
            operations.BeforeLeaseCreation?.Invoke();
            WindowsStablePathCustody ownedCustody = custody;
            custody = null;
            var launch = await StableManagedExecutableLaunchLease.TryCreateFromVerifiedTreeAsync(ownedCustody,
                application.Path, application.Size, application.Sha256, _limits.MaximumExpandedBytes,
                cancellationToken).ConfigureAwait(false);
            return (inventory, launch);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            return (inventory, new(null, ManagedExecutableLaunchIssue.Unavailable));
        }
        finally
        {
            custody?.Dispose();
        }
    }

    internal static ManagedExecutableLaunchIssue MapCustodyIssue(WindowsStableCustodyIssue issue) => issue switch
    {
        WindowsStableCustodyIssue.InvalidPath or WindowsStableCustodyIssue.ReparsePoint or WindowsStableCustodyIssue.Changed
            => ManagedExecutableLaunchIssue.UnsafePath,
        WindowsStableCustodyIssue.AccessDenied or WindowsStableCustodyIssue.Contended or WindowsStableCustodyIssue.Unavailable
            => ManagedExecutableLaunchIssue.Unavailable,
        WindowsStableCustodyIssue.None => throw new InvalidOperationException("Successful custody did not return its owner."),
        _ => throw new InvalidOperationException("Stable custody returned an undefined issue."),
    };

    internal InstalledPayloadProof InstalledProof => proof;
}
