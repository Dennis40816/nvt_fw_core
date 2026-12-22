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
                return Failure(ManagedVersionInstallIssue.PromotionFailed,
                    Observe("AcquireManagedRoot", acquired, $"managed-root-capture:{acquired}"));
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
                return requireNew ? Failure(ManagedVersionInstallIssue.IdentityConflict, Observe("RequireNew", "target exists", "require-new"))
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
                    _policy.IsSafeRelativePayloadPath, operations.AfterPackageDirectoryCreated, out ownedTree);
                if (created != WindowsStableCustodyIssue.None || ownedTree is null)
                {
                    string detail = Observe("CreateVersionTree", (object?)writeRoot.LastFailure ?? created,
                        $"version-tree-creation:{created}");
                    ManagedVersionInstallIssue issue = created == WindowsStableCustodyIssue.InvalidPath
                        ? ManagedVersionInstallIssue.UnsafeArchive : ManagedVersionInstallIssue.PromotionFailed;
                    return ownedTree is null ? Failure(issue, detail) : FailureAfterCleanup(ownedTree, issue, detail);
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
                    return Failure(ManagedVersionInstallIssue.CleanupIncomplete, ObserveException(exception));
                }
                throw;
            }
            finally
            {
                ownedTree?.Dispose();
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return FailureAfterException(exception);
        }
    }

    private ManagedVersionInstallResult FailureAfterException(Exception exception)
    {
        return Failure(MapInstallException(exception), ObserveException(exception));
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
        ReadOnlyMemory<byte> admissionBytes = _admissionCodec.Encode(admission);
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
            return FailureAfterCleanup(ownedTree, ManagedVersionInstallIssue.InvalidPayload,
                Observe("PrepareForPromotion", prepared, $"promotion-preparation:{prepared}"));
        }
        WindowsStableCustodyIssue promoted = ownedTree.Promote();
        if (promoted != WindowsStableCustodyIssue.None)
        {
            return FailureAfterCleanup(ownedTree, promoted == WindowsStableCustodyIssue.Changed
                ? ManagedVersionInstallIssue.IdentityConflict : ManagedVersionInstallIssue.PromotionFailed,
                Observe("Promote", promoted, $"promotion-rename:{promoted}"));
        }
        operations.AfterPromotion?.Invoke(target);
        WindowsStableCustodyResult captured = ownedTree.CapturePromotedImmutableTree(target, cancellationToken);
        if (!captured.IsAcquired)
        {
            return FailureAfterRollback(ownedTree, ManagedVersionInstallIssue.IdentityConflict,
                Observe("CapturePromotedTree", captured.Issue, $"promoted-capture:{captured.Issue}"));
        }
        ManagedVersionInstallResult verified;
        using (WindowsStablePathCustody custody = captured.Custody!)
        {
            verified = await VerifyExistingPayloadAsync(target, admission, wasAlreadyInstalled: false,
                custody, cancellationToken).ConfigureAwait(false);
        }
        return verified.IsSuccess ? verified : FailureAfterRollback(ownedTree, verified.Issue, verified.FailureDetail);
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
                return Failure(ManagedVersionInstallIssue.IdentityConflict,
                    Observe("AcquireInstalledTree", (object?)acquired.OpenFailure ?? acquired.Issue,
                        $"existing-capture:{acquired.Issue}"));
            }
            acquiredCustody = acquired.Custody!;
            heldCustody = acquiredCustody;
        }
        try
        {
            if (await ReadAdmissionAsync(target, cancellationToken).ConfigureAwait(false) != admission)
            {
                return Failure(ManagedVersionInstallIssue.IdentityConflict,
                    Observe("ReadAdmission", "differs", "admission-comparison"));
            }
            var damage = await proof.VerifyAsync(target, admission, cancellationToken,
                StageProgress(ManagedFirstInstallationProgressStage.VerifyingInstallation)).ConfigureAwait(false);
            if (damage is null && heldCustody.RevalidateClosedTree())
            {
                return new(admission, ManagedVersionInstallIssue.None, wasAlreadyInstalled);
            }
            return Failure(ManagedVersionInstallIssue.IdentityConflict, Observe("VerifyInstalledPayload",
                (object?)damage ?? "tree changed", damage is null ? "topology-recheck" : $"installed-verification:{damage}"));
        }
        finally
        {
            acquiredCustody?.Dispose();
        }
    }

    private static ManagedVersionInstallResult FailureAfterCleanup(WindowsStableRelativeWriteTree tree,
        ManagedVersionInstallIssue issue, string? failureDetail) => Failure(tree.Cleanup() == WindowsStableCustodyIssue.None
            ? issue : ManagedVersionInstallIssue.CleanupIncomplete, failureDetail);

    private static ManagedVersionInstallResult FailureAfterRollback(WindowsStableRelativeWriteTree tree,
        ManagedVersionInstallIssue issue, string? failureDetail) => Failure(tree.RollbackPromotionAndCleanup() == WindowsStableCustodyIssue.None
            ? issue : ManagedVersionInstallIssue.CleanupIncomplete, failureDetail);

    private static ManagedVersionInstallResult Failure(ManagedVersionInstallIssue issue, string? failureDetail = null) =>
        new(null, issue, false) { FailureDetail = failureDetail };

    // Reports one failing step to the internal hook and returns the stable detail for the public result.
    private string Observe(string step, object detail, string failureDetail)
    {
        operations.InstallFailed?.Invoke(step, detail);
        return failureDetail;
    }

    private string ObserveException(Exception exception) =>
        Observe(exception.GetType().Name, exception, $"exception:{exception.GetType().Name}");

    // Each held-root operation creates its own stage counters, so a percentage never carries over between calls.
    private ManagedPackageVerifier ProgressVerifier() => _verifier.WithProgress(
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
