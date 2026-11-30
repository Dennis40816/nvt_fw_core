// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Files.Windows;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Setup;
using Nvt.Core.Launcher.Verification;

namespace Nvt.Core.Launcher.Repository;

public sealed partial class FileSystemManagedVersionRepository
{
    /// <inheritdoc />
    public async ValueTask<ManagedVersionInstallResult> InstallAsync(string managedRoot, string sourceRoot,
        UpdateCatalogVersionSnapshot package, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(managedRoot);
        ArgumentNullException.ThrowIfNull(package);
        WindowsStableRelativeWriteRoot? ownedRoot = null;
        try
        {
            WindowsStableCustodyIssue acquired = WindowsStableRelativeWriteRoot.TryAcquire(managedRoot, out ownedRoot);
            if (acquired != WindowsStableCustodyIssue.None || ownedRoot is null)
            {
                Observe("AcquireManagedRoot", acquired);
                return Failure(ManagedVersionInstallIssue.PromotionFailed);
            }
            return await MaterializeVerifiedPayloadWithinHeldRootAsync(ownedRoot, sourceRoot, package,
                requireNew: false, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            ownedRoot?.Dispose();
        }
    }

    internal async ValueTask<ManagedVersionInstallResult> MaterializeVerifiedPayloadWithinHeldRootAsync(
        WindowsStableRelativeWriteRoot writeRoot, string sourceRoot, UpdateCatalogVersionSnapshot package,
        bool requireNew, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(writeRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceRoot);
        ArgumentNullException.ThrowIfNull(package);
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            if (!TryResolvePackagePath(sourceRoot, package, out string packagePath))
            {
                return Failure(ManagedVersionInstallIssue.PackageUnavailable);
            }
            await using FileStream packageStream = OpenStablePackage(packagePath, package.PackageSize);
            ManagedPackagePlanResult result = await ProgressVerifier().CreatePlanAsync(packageStream, package,
                cancellationToken, propagateReadFailures: true).ConfigureAwait(false);
            using ManagedPackagePlan? plan = result.Plan;
            if (!result.IsSuccess)
            {
                return Failure(result.Issue);
            }
            var admission = new ManagedVersionAdmission(package.Version, package.Identity, package.ReleaseManifestSha256);
            ReadOnlyMemory<byte> admissionBytes = EncodeAdmission(plan!, admission);
            string target = RepositoryPathSafety.GetExactVersionDirectory(
                Path.Combine(writeRoot.RootPath, VersionsDirectoryName), package.Version);
            if (Directory.Exists(target))
            {
                return requireNew ? Failure(ManagedVersionInstallIssue.IdentityConflict)
                    : await VerifyExistingPayloadAsync(target, admission, wasAlreadyInstalled: true,
                        heldCustody: null, cancellationToken).ConfigureAwait(false);
            }
            var reservation = new WindowsStableTreeReservation(checked(plan!.FileCount + 1), plan.ImplicitDirectoryCount,
                checked(plan.ExpandedBytes + admissionBytes.Length), TreeLimits);
            WindowsStableRelativeWriteTree? ownedTree = null;
            try
            {
                WindowsStableCustodyIssue created = writeRoot.TryCreateVersionTree(package.Version.ToString(),
                    StagingDirectoryName, VersionsDirectoryName, reservation, ContractValidation.MaximumRelativePathCharacters,
                    policy.IsSafeRelativePayloadPath, operations.AfterPackageDirectoryCreated, out ownedTree);
                if (created != WindowsStableCustodyIssue.None || ownedTree is null)
                {
                    Observe("CreateVersionTree", created);
                    ManagedVersionInstallIssue issue = created == WindowsStableCustodyIssue.InvalidPath
                        ? ManagedVersionInstallIssue.UnsafeArchive : ManagedVersionInstallIssue.PromotionFailed;
                    return ownedTree is null ? Failure(issue) : FailureAfterCleanup(ownedTree, issue);
                }
                ManagedVersionInstallResult verified = await PopulateAndPromoteAsync(plan, ownedTree, admission,
                    admissionBytes, target, cancellationToken).ConfigureAwait(false);
                if (!verified.IsSuccess)
                {
                    return verified;
                }
                ownedTree.Dispose();
                ownedTree = null;
                return verified;
            }
            catch (Exception exception) when (exception is OperationCanceledException or IOException
                or UnauthorizedAccessException or InvalidDataException)
            {
                if (ownedTree is not null && ownedTree.RollbackPromotionAndCleanup() != WindowsStableCustodyIssue.None)
                {
                    return Failure(ManagedVersionInstallIssue.CleanupIncomplete);
                }
                throw;
            }
            finally
            {
                ownedTree?.Dispose();
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return FailureAfterException(exception);
        }
    }

    private ManagedVersionInstallResult FailureAfterException(Exception exception)
    {
        Observe(exception.GetType().Name, exception);
        return Failure(MapInstallException(exception));
    }

    private static bool TryResolvePackagePath(string sourceRoot, UpdateCatalogVersionSnapshot package,
        out string packagePath)
    {
        packagePath = string.Empty;
        string source = Path.GetFullPath(sourceRoot);
        return RepositoryPathSafety.IsSafeExistingDirectory(source) &&
            package.PackagePath.Value is { } relativePath &&
            RepositoryPathSafety.TryResolveRelativeFile(source, relativePath, out packagePath);
    }

    private ReadOnlyMemory<byte> EncodeAdmission(ManagedPackagePlan plan, ManagedVersionAdmission admission)
    {
        ReadOnlyMemory<byte> admissionBytes = admissionCodec.Encode(admission);
        if (!plan.AdmitsAdmissionLength(admissionBytes.Length))
        {
            throw new InvalidDataException("Managed admission metadata exceeded its declared bound.");
        }
        return admissionBytes.ToArray();
    }

    // Fills the owned tree, promotes it and verifies the promoted payload.
    // A failure cleans up or rolls back the tree. The caller keeps ownership and disposes it.
    private async ValueTask<ManagedVersionInstallResult> PopulateAndPromoteAsync(ManagedPackagePlan plan,
        WindowsStableRelativeWriteTree ownedTree, ManagedVersionAdmission admission,
        ReadOnlyMemory<byte> admissionBytes, string target, CancellationToken cancellationToken)
    {
        operations.BeforeExtraction?.Invoke();
        await RepositoryExtraction.ExtractAsync(plan, ownedTree, operations.WrapExtractionDestination,
            cancellationToken, StageProgress(ManagedFirstInstallationProgressStage.InstallingPackage))
            .ConfigureAwait(false);
        await using (FileStream destination = ownedTree.CreateFile(AdmissionFileName))
        {
            await destination.WriteAsync(admissionBytes, cancellationToken).ConfigureAwait(false);
            await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        WindowsStableCustodyIssue prepared = ownedTree.PrepareForPromotion(operations.BeforePackagePromotion);
        if (prepared != WindowsStableCustodyIssue.None)
        {
            Observe("PrepareForPromotion", prepared);
            return FailureAfterCleanup(ownedTree, ManagedVersionInstallIssue.InvalidPayload);
        }
        WindowsStableCustodyIssue promoted = ownedTree.Promote();
        if (promoted != WindowsStableCustodyIssue.None)
        {
            Observe("Promote", promoted);
            return FailureAfterCleanup(ownedTree, promoted == WindowsStableCustodyIssue.Changed
                ? ManagedVersionInstallIssue.IdentityConflict : ManagedVersionInstallIssue.PromotionFailed);
        }
        operations.AfterPromotion?.Invoke(target);
        WindowsStableCustodyResult captured = ownedTree.CapturePromotedImmutableTree(target, cancellationToken);
        if (!captured.IsAcquired)
        {
            Observe("CapturePromotedTree", captured.Issue);
            return FailureAfterRollback(ownedTree, ManagedVersionInstallIssue.IdentityConflict);
        }
        ManagedVersionInstallResult verified;
        using (WindowsStablePathCustody custody = captured.Custody!)
        {
            verified = await VerifyExistingPayloadAsync(target, admission, wasAlreadyInstalled: false,
                custody, cancellationToken).ConfigureAwait(false);
        }
        return verified.IsSuccess ? verified : FailureAfterRollback(ownedTree, verified.Issue);
    }

    // FileNotFoundException is an IOException, so it is matched first.
    private static ManagedVersionInstallIssue MapInstallException(Exception exception) => exception switch
    {
        FileNotFoundException => ManagedVersionInstallIssue.PackageUnavailable,
        InvalidDataException => ManagedVersionInstallIssue.InvalidPayload,
        _ => ManagedVersionInstallIssue.PromotionFailed,
    };

    private async ValueTask<ManagedVersionInstallResult> VerifyExistingPayloadAsync(string target,
        ManagedVersionAdmission admission, bool wasAlreadyInstalled, WindowsStablePathCustody? heldCustody,
        CancellationToken cancellationToken)
    {
        WindowsStablePathCustody? acquiredCustody = null;
        if (heldCustody is null)
        {
            WindowsStableCustodyResult acquired = WindowsStablePathCustody.TryAcquireImmutableTree(target,
                TreeLimits, cancellationToken);
            if (!acquired.IsAcquired)
            {
                Observe("AcquireInstalledTree", acquired.Issue);
                return Failure(ManagedVersionInstallIssue.IdentityConflict);
            }
            acquiredCustody = acquired.Custody!;
            heldCustody = acquiredCustody;
        }
        try
        {
            if (await ReadAdmissionAsync(target, cancellationToken).ConfigureAwait(false) != admission)
            {
                Observe("ReadAdmission", "differs");
                return Failure(ManagedVersionInstallIssue.IdentityConflict);
            }
            var damage = await proof.VerifyAsync(target, admission, cancellationToken,
                StageProgress(ManagedFirstInstallationProgressStage.VerifyingInstallation)).ConfigureAwait(false);
            if (damage is null && heldCustody.RevalidateClosedTree())
            {
                return new(admission, ManagedVersionInstallIssue.None, wasAlreadyInstalled);
            }
            Observe("VerifyInstalledPayload", (object?)damage ?? "tree changed");
            return Failure(ManagedVersionInstallIssue.IdentityConflict);
        }
        finally
        {
            acquiredCustody?.Dispose();
        }
    }

    private static ManagedVersionInstallResult FailureAfterCleanup(WindowsStableRelativeWriteTree tree,
        ManagedVersionInstallIssue issue) => Failure(tree.Cleanup() == WindowsStableCustodyIssue.None
            ? issue : ManagedVersionInstallIssue.CleanupIncomplete);

    private static ManagedVersionInstallResult FailureAfterRollback(WindowsStableRelativeWriteTree tree,
        ManagedVersionInstallIssue issue) => Failure(tree.RollbackPromotionAndCleanup() == WindowsStableCustodyIssue.None
            ? issue : ManagedVersionInstallIssue.CleanupIncomplete);

    private static ManagedVersionInstallResult Failure(ManagedVersionInstallIssue issue) => new(null, issue, false);

    private void Observe(string step, object detail) => operations.InstallFailed?.Invoke(step, detail);

    // Each held-root operation creates its own stage counters, so a percentage never carries over between calls.
    private ManagedPackageVerifier ProgressVerifier() => verifier.WithProgress(
        StageProgress(ManagedFirstInstallationProgressStage.ReadingPackage),
        StageProgress(ManagedFirstInstallationProgressStage.VerifyingPackage));

    private Action<long, long>? StageProgress(ManagedFirstInstallationProgressStage stage) =>
        MeasuredFirstInstallationStageProgress.Create(_installationProgress, stage);
}

internal static class RepositoryExtraction
{
    internal static ValueTask ExtractAsync(ManagedPackagePlan plan, WindowsStableRelativeWriteTree tree,
        Func<string, Stream, Stream>? wrapDestination, CancellationToken cancellationToken,
        Action<long, long>? progress = null) =>
        plan.ExtractAsync(path =>
        {
            FileStream stream = tree.CreateFile(path);
            try
            {
                return wrapDestination?.Invoke(path, stream) ?? stream;
            }
            catch
            {
                stream.Dispose();
                throw;
            }
        }, cancellationToken, progress);
}
