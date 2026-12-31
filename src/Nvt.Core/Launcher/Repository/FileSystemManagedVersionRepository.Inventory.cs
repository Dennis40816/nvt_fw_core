// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;

namespace Nvt.Core.Launcher.Repository;

public sealed partial class FileSystemManagedVersionRepository
{
    /// <inheritdoc />
    public async ValueTask<ManagedVersionInventoryReadResult> InventoryAsync(
        string managedRoot,
        IReadOnlyList<ManagedVersionAdmission> admissions,
        ManagedAppVersion? activeVersion,
        ManagedAppVersion? lastKnownGoodVersion,
        ManagedAppVersion? failedActivationVersion,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(managedRoot);
        ArgumentNullException.ThrowIfNull(admissions);
        var roles = new InventoryRoles(activeVersion, lastKnownGoodVersion, failedActivationVersion, null);
        return (await ReadInventoryAsync(managedRoot, admissions, roles, cancellationToken).ConfigureAwait(false)).Inventory;
    }

    private async ValueTask<(ManagedVersionInventoryReadResult Inventory, PackageManifest? LaunchManifest)> ReadInventoryAsync(
        string managedRoot, IReadOnlyList<ManagedVersionAdmission> admissions, InventoryRoles roles,
        CancellationToken cancellationToken)
    {
        try
        {
            string versionsRoot = Path.Combine(Path.GetFullPath(managedRoot), VersionsDirectoryName);
            if (!ReadVersionsRoot(versionsRoot, out bool versionsRootExists))
            {
                return (ManagedVersionInventoryReadResult.Unavailable(), null);
            }
            var rows = new List<InstalledVersionSnapshot>();
            PackageManifest? manifest = await AddAdmittedRowsAsync(
                versionsRoot, admissions, roles, rows, cancellationToken).ConfigureAwait(false);
            if (versionsRootExists && !await AddUnadmittedRowsAsync(
                versionsRoot, admissions, roles, rows, cancellationToken).ConfigureAwait(false))
            {
                return (ManagedVersionInventoryReadResult.Unavailable(), null);
            }

            return (ManagedVersionInventoryReadResult.Success(ManagedVersionInventory.Create(rows)), manifest);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (ManagedVersionInventoryReadResult.Unavailable(), null);
        }
    }

    private static bool ReadVersionsRoot(string versionsRoot, out bool versionsRootExists)
    {
        try
        {
            FileAttributes attributes = File.GetAttributes(versionsRoot);
            versionsRootExists = (attributes & FileAttributes.Directory) != 0;
            return versionsRootExists;
        }
        catch (FileNotFoundException)
        {
            versionsRootExists = false;
        }
        catch (DirectoryNotFoundException)
        {
            versionsRootExists = false;
        }
        return true;
    }

    private async ValueTask<PackageManifest?> AddAdmittedRowsAsync(string versionsRoot,
        IReadOnlyList<ManagedVersionAdmission> admissions, InventoryRoles roles,
        List<InstalledVersionSnapshot> rows, CancellationToken cancellationToken)
    {
        PackageManifest? launchManifest = null;
        foreach (ManagedVersionAdmission admission in admissions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string target = RepositoryPathSafety.GetExactVersionDirectory(versionsRoot, admission.Version);
            bool hasLockedFile = false;
            (ManagedVersionDamageReason? damage, PackageManifest? manifest) = roles.FailedActivationVersion == admission.Version
                ? (ManagedVersionDamageReason.FailedActivation, null)
                : await proof.VerifyWithManifestAsync(target, admission, cancellationToken,
                    onFileLocked: () => hasLockedFile = true).ConfigureAwait(false);
            if (roles.LaunchVersion == admission.Version)
            {
                launchManifest = manifest;
            }
            rows.Add(new(
                admission.Version,
                admission.AdmissionIdentity,
                damage is null ? ManagedVersionIntegrity.Healthy : ManagedVersionIntegrity.Damaged,
                damage,
                roles.ActiveVersion == admission.Version,
                roles.LastKnownGoodVersion == admission.Version,
                ManagedVersionAdmissionState.Admitted,
                admission)
            {
                HasLockedFile = hasLockedFile,
            });
        }
        return launchManifest;
    }

    private async ValueTask<bool> AddUnadmittedRowsAsync(string versionsRoot,
        IReadOnlyList<ManagedVersionAdmission> admissions, InventoryRoles roles,
        List<InstalledVersionSnapshot> rows, CancellationToken cancellationToken)
    {
        if (!RepositoryPathSafety.IsSafeExistingDirectory(versionsRoot))
        {
            return false;
        }

        string[] directories = [.. operations.EnumerateDirectories(versionsRoot)];
        HashSet<ManagedAppVersion> known = [.. admissions.Select(admission => admission.Version)];
        foreach (string directory in directories)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string name = Path.GetFileName(directory);
            if (ManagedAppVersion.TryParse(name, out ManagedAppVersion version) && known.Add(version))
            {
                ManagedVersionAdmission? observed = await ReadAdmissionAsync(
                    directory,
                    cancellationToken).ConfigureAwait(false);
                if (observed is null && !operations.DirectoryExists(directory))
                {
                    return false;
                }
                bool hasMatchingSelfAdmission = observed?.Version == version;
                ManagedVersionDamageReason? damage = hasMatchingSelfAdmission
                    ? await proof.VerifyAsync(
                        directory,
                        observed!,
                        cancellationToken).ConfigureAwait(false)
                    : ManagedVersionDamageReason.UnexpectedPath;
                if (!operations.DirectoryExists(directory))
                {
                    return false;
                }
                rows.Add(new(
                    version,
                    observed?.AdmissionIdentity ?? $"unadmitted:{version}",
                    damage is null ? ManagedVersionIntegrity.Healthy : ManagedVersionIntegrity.Damaged,
                    damage,
                    roles.ActiveVersion == version,
                    roles.LastKnownGoodVersion == version,
                    ManagedVersionAdmissionState.Unadmitted,
                    observed));
            }
        }
        return true;
    }

    private readonly record struct InventoryRoles(
        ManagedAppVersion? ActiveVersion,
        ManagedAppVersion? LastKnownGoodVersion,
        ManagedAppVersion? FailedActivationVersion,
        ManagedAppVersion? LaunchVersion);

    /// <inheritdoc />
    public async ValueTask<ManagedVersionDeleteIssue> DeleteAsync(
        string managedRoot,
        ManagedVersionAdmission admission,
        ManagedAppVersion? activeVersion,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(managedRoot);
        ArgumentNullException.ThrowIfNull(admission);
        cancellationToken.ThrowIfCancellationRequested();
        if (activeVersion == admission.Version)
        {
            return ManagedVersionDeleteIssue.ActiveVersion;
        }

        try
        {
            string versionsRoot = Path.Combine(Path.GetFullPath(managedRoot), VersionsDirectoryName);
            string target = RepositoryPathSafety.GetExactVersionDirectory(versionsRoot, admission.Version);
            if (!Directory.Exists(target))
            {
                return ManagedVersionDeleteIssue.NotInstalled;
            }
            if (!RepositoryPathSafety.IsSafeOwnedTree(target))
            {
                return ManagedVersionDeleteIssue.UnsafeTarget;
            }

            ManagedVersionAdmission? installed = await ReadAdmissionAsync(target, cancellationToken).ConfigureAwait(false);
            if (installed != admission && Directory.EnumerateFileSystemEntries(target).Any())
            {
                return ManagedVersionDeleteIssue.UnsafeTarget;
            }

            DeleteAdmissionLast(target);
            return ManagedVersionDeleteIssue.None;
        }
        catch (UnauthorizedAccessException)
        {
            return ManagedVersionDeleteIssue.DeleteFailed;
        }
        catch (IOException)
        {
            return ManagedVersionDeleteIssue.DeleteFailed;
        }
    }

    // The admission file goes last, so a delete that stops half way is still recognized and can be retried.
    private static void DeleteAdmissionLast(string target)
    {
        string admissionPath = Path.Combine(target, AdmissionFileName);
        foreach (string directory in Directory.GetDirectories(target))
        {
            Directory.Delete(directory, recursive: true);
        }
        foreach (string file in Directory.GetFiles(target))
        {
            if (!file.Equals(admissionPath, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(file);
            }
        }
        File.Delete(admissionPath);
        Directory.Delete(target);
    }
}
