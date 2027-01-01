# Changelog

This file lists the changes in each Core release. The GitHub Release of each `core-v*` tag carries the same notes. Core follows SemVer; 1.x makes no breaking changes.

Each `core-v*` release ships `Nvt.Core` and `Nvt.Core.Avalonia` with the same version. Starting with 0.9.9, releases also ship `Nvt.Core.TestSupport` at that version. `Nvt.Core.Fonts` starts at `0.1.0` with independent `core-fonts-v*` tags.

## Unreleased

### Changed

- Launcher now verifies the selected application files once per start or rollback attempt. When preparing a version switch, it reuses the installed-version inventory loaded under the writer lease.
- LogConsole keeps the current rows when you scroll while paused, reuses search results as messages arrive, and takes one snapshot per row or selection copy.
- A local `Soft` setting now restores CheckBox and RadioButton row fills and Expander header fills under an outer `None` setting. Open tooltips now follow the Navy and Neutral dark palettes for background, border and text colors. Application brush overrides stay in effect.
- Launcher rejects a switch to the already active version so a failed restart cannot mark it as damaged. Cancelling a switch before launch now keeps the previous failure on record.
- A new application version that hangs at startup is now rolled back within the same start. Bootstrap waits 180 seconds for each launcher READY, and Setup and entry completion wait 420 seconds. A hung launcher is rejected after 180 seconds instead of 60. `StartupHangGuard` stays 60 seconds.
- `Nvt.Core.Fonts` 0.1.2 carries the new component `LICENSE` (Part 1 grant, MIT text and third-party notices) in its package. The font files, the font license texts and the C# API are the same as in 0.1.1. The release tag will be `core-fonts-v0.1.2`.

### Fixed

- With snapping enabled, `NumberScrubber` now keeps the result of each wheel or drag adjustment, even when the value falls between steps. Small touchpad movements in the same direction now add up across wheel events. Reversing direction or editing the text clears the remainder.
- On Unix, `AtomicOutput.MoveAsync` now stages cross-device moves (`EXDEV`) in a temporary file with the source's ordinary permissions, subject to umask. A failed or cancelled copy leaves the source and any existing destination intact. When two mounts expose the same directory, matching names leave the original file in place and differing names use a local rename. This preserves the file even when the mounts report different device numbers or the names differ only in case. Rename permission errors still raise `UnauthorizedAccessException`.
- After rollback, Launcher no longer prompts you to install the version that failed activation. Manual checks still list it, and a later update can still trigger a prompt in the same session.
- `ProgressIndicator` now maps each reported fraction to the configured range. On the default 0–100 scale, completed work now fills the bar instead of showing 1%.
- After a confirmed launcher failure and successful rollback, Bootstrap starts the previous launcher even if the failed executable is now missing or damaged. The app package must still pass integrity checks. Reactivate that app version to retry its launcher on the next start. An interrupted READY commit or a missing fallback still allows a retry without reactivation.

## 0.9.20 - 2026-12-27

Tag `core-v0.9.20` on commit `<pending>` (#<pending>).

This release adds update catalog and registry readers, launcher owner protection and strict JSON readers. It also lets you retry a version deletion that an open file stopped. The packages are `Nvt.Core`, `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport`.
All public C# API changes are additions to `Nvt.Core`. `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport` have no code change. Only their documentation and version change.

### Added

- `Nvt.Core.Launcher.Integration.UpdateSources.Catalog` reads a named catalog in a configured folder or an exact catalog path selected by a registry. `FileRegistry` reads a registry from an absolute local or UNC path. Both readers enforce the supplied byte limit and reject reparse points. The product decoder receives the exact document bytes and their lowercase SHA-256.
- `Nvt.Core.Launcher.Integration.UpdateSources.HttpsRegistry` reads a registry over HTTPS. It follows up to five redirects within one 45-second deadline, including the response body. It checks the supplied byte limit while reading and recognizes HTTP 401, HTTP 403 and HTML sign-in responses. A blank registry locator returns `NotConfigured`.
- `Nvt.Core.Launcher.Activation.JsonLauncherMutationFence` reads launcher ownership from the product's `ILauncherBootstrapStateStore`. The caller must hold the application writer lease. It protects active and pending owners. Before retiring a last-known-good-only owner, it reads the state again and checks the exact admission. A successful save makes the active launcher the fallback and preserves the failed launcher record.
- `Nvt.Core.Persistence.LocalJsonDocument.DeserializeStrict<T>` reads one complete UTF-8 JSON value and rejects unknown or repeated object members and trailing data. The `DeserializeStrict` overload that returns a `JsonDocument` enforces byte and depth limits and rejects duplicate keys. It copies the input by default. A caller that owns an unchanged snapshot can pass `useOwnedSnapshot: true` to avoid a second copy. The existing JSON readers and serializer options are unchanged.

### Fixed

- `Nvt.Core` `FileSystemManagedVersionRepository.DeleteAsync` now removes the admission file after the payload. On Windows, an open payload file could stop deletion after the admission file was gone, so a retry could no longer recognize the installed version. The admission file now survives that failure and deletion can be retried after the file is released. A retry can also remove an empty version directory left by an interrupted deletion. A nonempty directory still requires matching admission.

## 0.9.19 - 2026-12-23

Tag `core-v0.9.19` on commit `5f099c41` (#546).

This release adds a file lease, a process-run resource hold, outline thickness tokens, new dialog options and an opt-in neutral black Dark palette. The packages are `Nvt.Core`, `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport`.
`PublicAPI.Unshipped.txt` records the C# API changes. All of them are additions. `Nvt.Core.TestSupport` changes only its version.
It also includes the 0.9.18 fix.

### Added

- `Nvt.Core.Files.Windows.WindowsFileLease` holds one file on a local fixed drive open for reading. Until disposal, the file cannot be written, deleted or renamed, and its ancestor folders cannot be deleted or renamed. `TryAcquire` returns null when the path is not accepted, a level is a link or another reparse point, or the file cannot be held. It is Windows only and returns null elsewhere.
- `Nvt.Core.Processes.SystemExternalProcessRunner.RunAsync(ExternalProcessStartInfo, IDisposable, CancellationToken)` keeps a resource, for example file locks, until the direct child exits. The resource and the invocation slot stay held even when the run returns earlier after a timeout or cancellation. If no process starts, the runner disposes the resource at once.
- `Nvt.Core.Avalonia` adds six live `Thickness` tokens for button, status chip and soft toggle outlines: `Nvt.Button.BorderThickness` (1), `Nvt.Button.PrimaryPressedBorderThickness` (2), `Nvt.Button.MarkedBorderThickness` (2), `Nvt.ChipStatus.BorderThickness` (1), `Nvt.Toggle.SoftCheckedBorderThickness` (1) and `Nvt.Toggle.SoftCheckedPointerOverBorderThickness` (2). Application and window resources can override them, including after controls are shown. Defaults preserve the existing outlines.
- `Nvt.Core.Avalonia` adds four more live `Thickness` tokens for the frames of `CollapsiblePanel`, `WorkspaceShell` and `NumberScrubber`: `Nvt.Panel.BorderThickness` (1), `Nvt.Panel.DividerThickness` (0,1,0,0), `Nvt.NumberScrubber.BorderThickness` (1) and `Nvt.NumberScrubber.SpinBorderThickness` (1,0,0,0). They live in `ThemeTokens.axaml`. Defaults preserve the existing outlines.
- `Nvt.Core.Avalonia` `ConfirmDialog` adds `ConsequenceText`, `NextStartMessage`, `DismissText` and `DismissTip`. A dismiss button closes the dialog without a result, and so does Escape while the button is shown. A dialog that shows one of them is 440 wide and follows its content up to 480 high.
- `Nvt.Core.Avalonia` `WarningDialog` adds `CloseOnEscape`, which lets Escape run OK. It is off by default.
- `Nvt.Core.Avalonia` adds an opt-in neutral black Dark palette. An application calls `ThemeDarkPalettes.SetDarkPalette(resources, ThemeDarkPalette.Neutral)`; `ThemeDarkPalette.Navy` is the default. In the neutral palette:
  - Surfaces, text, borders and state layers are neutral. Accent keys stay with the application.
  - A selected item stands out more than a hovered one, also in greyscale. Selected tabs, segment cells and toggles take one grey, `#45464A`, with a near-white label. It does not follow the accent. `marked` flat and rail toggles are the exception: they keep an accent tint.
  - A selected toggle that a second click turns off lightens on hover and press. A selected tab or segment cell does not change.
  - A segmented control has a grey track, and an unselected cell hovers lighter than the track. An unselected `actionGhost` toggle has no ring.
  - A resting borderless icon button is grey, not the accent color.
  - A pressed filled primary button is darker than at rest and on hover.

  Without the call, every resource and control looks as before, and Light does not change in either case. The styles gain rules that match only when the new token `Nvt.Controls.PaletteMode` is `Neutral`. New tokens: `Nvt.Button.PrimaryPressedFillBrush`, which follows the application accent by default, and the greys `Nvt.Controls.ToggledPointerOverFillBrush`, `ToggledPressedFillBrush`, `SegmentTrackBrush` and `SegmentHoverFillBrush`.

### Changed

- `Nvt.Core.Avalonia` `ConfirmDialog` and `WarningDialog` now scroll a long message instead of clipping it. `ConfirmDialog` moves buttons that do not fit on one row to more rows; a label itself does not wrap. A message and labels that fit look as before.

### Fixed

- `Nvt.Core.Avalonia` `NumberScrubber` now passes `AutomationProperties.Name` to its inner text box, so a screen reader reads the name of the focused field.

## 0.9.18 - 2026-12-22

Tag `core-v0.9.18` on commit `e4154df50c1dd6bd2aadb049626f220176035089` of branch `fix/processes/exit-signaled-0.9.17` (#533).

This release is 0.9.17 plus one fix that NFC needs for 1.3.0. The packages are `Nvt.Core`, `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport`.
The public C# API does not change. `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport` change only their version.

### Fixed

- `Nvt.Core` `SystemExternalProcessRunner` no longer treats a child that is still being torn down as exited. On Windows the exit code can be readable before the process object is signaled, while the child still holds its output pipes. A busy machine then could report `OutputStreamHeldOpen` or `TerminationUnconfirmed` for a child that had finished normally. The runner now waits for the process object, within the same timeout and cancellation. The public API does not change.

### Known limitations

- On a very busy machine `Nvt.Core` `SystemExternalProcessRunner` can report `TerminationUnconfirmed`. A run has one 5 s cleanup deadline. When a child exits while a descendant still holds its output, the runner first waits 2 s and then ends the process tree, so `Process.Kill(entireProcessTree: true)` has about 3 s. If it has not returned by the deadline, the result is `TerminationUnconfirmed` instead of `OutputStreamHeldOpen`. 0.9.17 does the same. This release does not change the product time limits; a later release will evaluate them.

## 0.9.17 - 2026-12-19

Tag `core-v0.9.17` on commit `1398c9f2e291dd2e649aa709d20ad558fe2c6a56` (#458).

This release adds two public APIs that NFC needs to delete its own copies (#457). The packages are `Nvt.Core`, `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport`.
`PublicAPI.Unshipped.txt` records the C# API changes. All of them are additions. `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport` change only their version.

### Added

- `Nvt.Core.IO.AtomicFileWriteScope` publishes bytes through a sibling temporary file below a parent folder that must already exist and must not be redirected. It has `Open`, `HasExactDirectoryPath` and two `WriteAsync` overloads (replace, and an explicit overwrite choice that adds a cancellation check before the publish). It has no callback overload.
- `Nvt.Core.Launcher.Contracts.ContractValidation.IsLowerHex(string?, int)` is public. The behavior is unchanged.

## 0.9.16 - 2026-12-16

Tag `core-v0.9.16` on commit `c1caf61f09de30d41b5db909f7448dd7b848c9c6` (#451).

This release lets the NFC infrastructure tests use the existing Launcher repository test hooks (#450). The packages are `Nvt.Core`, `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport`.
The public C# API and the behavior do not change. `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport` change only their version.

### Changed

- `Nvt.Core` grants `NvtFwCombiner.Infrastructure.Tests` access to its internals so NFC can reuse the existing Launcher repository hooks for cancellation and version-folder changes before lease creation. The public C# API and behavior are unchanged.

## 0.9.15 - 2026-12-16

Tag `core-v0.9.15` on commit `9ef5320845f58629db70e3faa8e3d5b5ccd383e3` (#447).

This release makes existing Launcher types and members public, so that a tool can delete its own copies of them (#442, #446). The packages are `Nvt.Core`, `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport`.
`PublicAPI.Unshipped.txt` records the C# API changes. All of them are additions. Behavior does not change. `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport` change only their version.

### Added

- `Nvt.Core` makes `UpdateCatalogSnapshot.FindNewestNewerThan` and `UpdateCatalogSnapshot.FindNewestNotifyNewerThan` public. Each returns the newest admitted entry that is newer than the given version, or null. The second one returns only entries that ask for a notification.
- `Nvt.Core` makes `VersionManagerState.CreateDurableSnapshotToken` public, with `VersionManagerState.DurableSnapshotToken` and its `Matches` method. A host can check whether two states have the same durable fields.
- `Nvt.Core` makes `ManagedProcessLifetimeLease` public, with `TryAcquire`, `Acquire`, `GetStatus`, `ApplyInheritedContext`, `InheritedHandleValue`, `TerminateTreeAndConfirmEmpty`, `TryReleaseAcceptedTree` and `Dispose`. `ManagedProcessLifetimeLeaseAcquisitionOutcome` and the constructor of `ManagedLifetimeProtocol` are public too.
- `Nvt.Core` makes `InheritedManagedBootstrapIdentityContext` public, with its constructor, `MaximumSerializedCharacters`, `Apply` and the `CaptureAndClear` overload that takes read and clear accessors.
- `Nvt.Core` makes `StableManagedExecutableLaunchLease` public, with the `TryAcquireAsync` overload that takes the path, size, SHA-256 and size limit. `ExecutablePath`, `WorkingDirectory`, `TryValidateForStart` and `Dispose` are public too.

## 0.9.14 - 2026-12-15

Tag `core-v0.9.14` on commit `0e44d8b99abd3589373f009105c7a0d605961842` (#438).

This release bounds the Launcher Bootstrap writer wait (#437). The packages are `Nvt.Core`, `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport`. No public C# API changes. `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport` change only their version.

### Changed

- `Nvt.Core` Launcher Bootstrap now waits at most `ManagedLauncherEntryCoordinator.StartupHangGuard` (60 s) for the application-state writer. Before, `LauncherBootstrapRuntime` and `LauncherBootstrapCoordinator` waited until the writer was free or the caller cancelled, and Bootstrap passes no cancellation. A writer that stays busy now ends Bootstrap with `Busy` or `StateUnavailable`, and the recorded launcher state stays as it was. Setup's first writer wait and the App reload after READY still wait until acquisition or cancellation. `LauncherBootstrapCoordinator.StartupWriterLeaseTimeout` keeps its name and value for those two waits. The public API does not change.

## 0.9.13 - 2026-12-12

Tag `core-v0.9.13` on commit `251e72c394c94b5056be929d4c4375619e2bb55e` (#432).

This release adds a history tree, theme seeds and APIs for layout, RuntimeQuery, processes and files. It also changes Launcher startup and setup. The three packages are `Nvt.Core`, `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport`.
`PublicAPI.Unshipped.txt` records the C# API changes. `Nvt.Core` changes public Launcher constructor signatures and removes Launcher deadline members. Breaking changes lists each one. `Nvt.Core.TestSupport` has no public API changes. The default palette stays the same. Hosts that override accent or surface colors should review the derived colors in Light and Dark.

### Added

- `Nvt.Core` adds `HistoryNode(id, parentId = null)` with read-only `Id` and `ParentId` properties. `HistoryLayout.Create` maps nodes in newest-first order to one `HistoryRowLayout` per node. Each row exposes `Lane`, `Up`, `Down`, `PassingLanes` and `JoiningLanes`.
- `HistoryEntry(id, parentId, title, meta, details)` holds the content for one history row. It exposes `Id`, `ParentId`, `Title`, `Meta` and `Details` as read-only properties.
- `Nvt.Core.Avalonia` adds `HistoryTreeView()` with independently expandable rows. Hosts can read and set `Entries`, `CurrentId`, `CurrentLabel` and `DetailsTemplate`. The control exposes `EntriesProperty`, `CurrentIdProperty`, `CurrentLabelProperty` and `DetailsTemplateProperty`. Load `ExpanderStyles.axaml` and `HistoryStyles.axaml` after Fluent. `HistoryTokens.axaml` defines `Nvt.History.LaneWidth`, `Nvt.History.NodeSize` and `Nvt.History.LineThickness`.
- `Nvt.Core` adds `BalancedWrapLayout.Calculate` for wrapping items with optional last-row balancing. The resulting `WrapLayoutPlan` reports the total `Width` and `Height`. `Positions` follows the input order.
- `Nvt.Core` adds `RuntimeQueryCommandDecisions.Page` for listing and switching pages. `RuntimeQueryCommandDecisions.Exit` returns `Response` and `ShouldClose`. `RuntimeQueryCommandDecision` defines `Accepted = 0`, `NeedsConfirmation = 1` and `Rejected = 2`.
- `Nvt.Core` adds `ColorSeed.Derive` to adapt token colors to a new seed. `ColorMix.Blend` mixes sRGB colors. `ColorContrast.Ratio` measures WCAG contrast. `ColorContrast.EnsureRatio` adjusts foreground lightness to improve contrast.
- `Nvt.Core.Avalonia` adds `ThemeSeeds()` with the `HasResources` getter and `TryGetResource` method. Hosts can read and set `LightAccent`, `LightNeutral`, `LightDanger`, `LightSuccess` and `LightWarning`. Hosts can also read and set `DarkAccent`, `DarkNeutral`, `DarkDanger`, `DarkSuccess` and `DarkWarning`. Merge `ThemeSeeds` after `ThemeTokens.axaml`. Set the seeds before the first resource lookup.
- `Nvt.Core.Avalonia` adds the optional `PopupSurfaceTokens.axaml` dictionary for Fluent `ComboBox` drop-downs, `MenuFlyout`, `ContextMenu` and `Flyout`. It uses `NfcSurfaceBrush` and `NfcBorderBrush` from application resources. Fluent keeps its templates and item styles.
- `Nvt.Core` adds an `ExternalProcessStartInfo` constructor overload that takes the complete child environment as its fifth argument. `EnvironmentOverride` exposes a read-only copy. A null value inherits the host environment. An empty dictionary clears all variables.
- `WindowsFileHandles.OpenIdentityHandle` opens a Windows file or directory for identification. `TryGetIdentity` and `TryGetAttributes` read an open handle. `CreateRelative` opens or creates one child relative to a directory handle. It returns the native NTSTATUS.
- `WindowsStablePathIdentity` provides a parameterless constructor and a constructor that takes `VolumeSerialNumber`, `FileIdLow` and `FileIdHigh`. Each property supports `get` and `init`. On Unix, `RegularFileGuard.ReadUnixIdentity` returns the device and inode.
- `ContractValidation.IsSafeRelativePath` lets hosts apply the Launcher rules for relative paths. `RepositoryPathSafety.TryNormalizeExactAbsolutePath` accepts only fully qualified paths that already match their normalized form. `RepositoryPathSafety.HasReparseComponent` checks an entry and its ancestors for reparse points.
- `StableLauncherHandoff` now implements `IImmutableBootstrapHandoff`. `StableLauncherHandoff.StartAsync(managedRoot, expectedIdentity, cancellationToken)` starts the installed Bootstrap from the absolute root the caller supplies. It verifies the executable name, length and SHA-256 before launch.

### Changed

- Six `NfcAccent*` brushes now follow `NfcAccentBrush`. Explicit application overrides still win. Hosts can override individual brushes to keep their previous colors.
- `BoundedFileReader` now allows read, write and delete sharing in `IdentityOnly` mode. Hosts can identify a file while another process writes it. `CaptureBytes` keeps read-only sharing.
- Setup recovery reports `HealthUnavailable` when a staging directory lacks its seed. It offers no cleanup action in that case.
- If a delete stops after rechecking inventory, `VersionManagementExperience.DeleteAsync` returns that inventory without publishing it.
- `VersionManagementExperience` now cancels a superseded check before restoring the source status.

### Fixed

- Each supervised Launcher startup operation now gets one 60-second hang guard, `ManagedLauncherEntryCoordinator.StartupHangGuard`, in place of nine separate deadlines. Slow first launches can finish after READY without leaving Setup in recovery. Setup's first writer acquisition and the application's reload after READY wait for the writer or cancellation.
- Launcher startup no longer fails because time passed. It waits for local health checks and the startup state writer until they finish, fail with a typed error, or the caller cancels. The 250 ms threshold only signals progress. Bootstrap admission gets its full budget after local checks pass.
- Launcher now finishes writing a claimed ADMITTED receipt even if the caller cancels the operation.
- Application and Launcher starts now report `TerminationUnconfirmed` when the lifetime lease remains busy at the deadline.
- If the caller cancels before process creation, Launcher waits up to the cleanup limit before reporting cancellation.
- Launcher now finishes Bootstrap process tree cleanup when the final custody check rejects the launch.
- `ManagedVersionInstallResult.FailureDetail` now reports `version-tree-creation:Contended` when a sharing violation blocks the staging or versions directory. It previously reported `version-tree-creation:ReparsePoint`.
- Core now frees the native attribute list buffer after a contained Windows process start with inherited handles. Core also frees the buffer if initialization fails. The caller receives the original Windows error.
- Retrying a queued write in the Log Console no longer duplicates the entry. If a write fails after changing stored entries, the next writer pass publishes a reset with all retained entries.

### Breaking changes

- The `ManagedSetupLayout` constructor now requires a fourth argument, `writeProbePrefix`. Pass a safe filename prefix for the product's temporary write probes. Setup uses it for both destination checks.
- The `ManagedApplicationStartupCoordinator` constructor now requires `IVersionManagementExperience` in place of `IManagedApplicationInitialization`. Pass the host's version management experience.
- The `ManagedApplicationStartupResult` constructor now takes `VersionManagementSnapshot` in place of `ManagedMutationSnapshot`. `ManagedApplicationStartupResult.Snapshot` now returns `VersionManagementSnapshot`. After READY, the snapshot includes inventory, catalog and source status. Recompile hosts that use the changed Launcher APIs.
- `ManagedLauncherEntryCoordinator` no longer has `DefaultHealthObservationDeadline` or the constructor parameter `healthObservationDeadline`. Local health observation has no time limit. Remove the argument. Use the new `RunAsync(Action?, CancellationToken)` overload to show progress.
- Launcher startup deadlines are removed: `LauncherBootstrapCoordinator.DefaultReadyDeadline` and its constructor parameter `readyDeadline`, `ManagedActivationCoordinator.DefaultReadyDeadline` and `DefaultWriterLeaseTimeout`, `ManagedLauncherEntryCoordinator.DefaultAdmissionOperationCutoff`, `DefaultAdmissionDeadline`, `DefaultCompletionOperationCutoff` and `DefaultCompletionDeadline`, and `ManagedFirstInstallationExperience.DefaultAdmissionOperationCutoff` and `WriterLeaseTimeout`. The `ManagedLauncherEntryCoordinator` and `ManagedFirstInstallationExperience` constructors no longer take `admissionOperationCutoff` or `completionOperationCutoff`. Remove those arguments. Supervised startup uses `ManagedLauncherEntryCoordinator.StartupHangGuard`. `ManagedActivationCoordinator` still accepts `readyDeadline`.

## 0.9.12 - 2026-12-04

Tag `core-v0.9.12` on commit `eeea66735a8ea4cf81b6fa29efcda1fb97497338` (#361).

This release adds adoption APIs and changes the button appearance. It also fixes Log Console interaction. The three packages are `Nvt.Core`, `Nvt.Core.Avalonia` and `Nvt.Core.TestSupport`.
The C# API additions stay in `PublicAPI.Unshipped.txt`. No existing public C# API is removed or changed. `Nvt.Core.TestSupport` has no public API change. The appearance and keyboard changes below require host review before adoption.

### Added

- `Nvt.Core`: `CsvQuoting.QuoteAlways(string)` encloses every field in double quotes. It doubles embedded double quotes. It rejects null with `ArgumentNullException`. `Quote` reuses it when quoting is needed.
- `Nvt.Core`: `InheritedManagedProcessLifetime.CaptureAndClearBootstrapIdentity(ProductDescriptor, int)` reads and removes the inherited Bootstrap identity variable. It returns null for absent, invalid or oversized values. It also returns null if the variable cannot be read and removed. The application calls it only after lifetime capture reports `Captured`. The method does not enforce that order.
- `Nvt.Core`: `ManagedAppVersion.FromAssembly(Assembly)` reads the single `VersionCore` assembly metadata value. It uses the canonical stable version parser. Missing or duplicate metadata throws `InvalidOperationException`. Invalid version text throws `FormatException`. It does not use the informational or file version.
- `Nvt.Core.Avalonia`: `ButtonTone` exposes the attached `ToneProperty`, `GetTone(Button)` and `SetTone(Button, ButtonToneKind)`. `ButtonToneKind` has `Default`, `Accent`, `Danger` and `Neutral` values. `Default` lets the role classes choose the tone. An explicit tone changes enabled, unselected toned buttons.
- `Nvt.Core.Avalonia`: `ConfirmDialog.DefaultButton` has a getter and setter. `ConfirmDialogButton` has `Confirm = 0` and `Cancel = 1`. The chosen button becomes the default and moves to the rightmost position. Undefined values throw `ArgumentOutOfRangeException`. The host stores any remembered choice.
- Theme: `ButtonToneTokens.axaml` supplies 15 derived brushes through `ThemeTokens.axaml`. The keys are `Nvt.Button.<Tone>.RestBrush`, `HoverFillBrush`, `HoverBorderBrush`, `PressedFillBrush` and `PressedBorderBrush`. `<Tone>` is `Accent`, `Danger` or `Neutral`. Accent brushes follow the application accent. The `small` icon modifier uses `Nvt.Button.SmallIconSize` (26 DIP). The `backed` icon modifier adds `NfcSurfaceBrush` at rest. The `floating` modifier retains the previous role colors and ignores tone colors, `small`, `backed` and compact icon corners.
- `Nvt.Core`: `Nvt.Core.Inputs.DecimalInputRules` holds invariant decimal parsing, step snapping, clamping, step and drag arithmetic and formatting.
- `Nvt.Core`: `ManagedVersionInstallResult.FailureDetail` can name the step that failed an install. It is a stable diagnostic string without paths, exception messages or UI text. It is null on success and when the failure records no step.
- `Nvt.Core`: `TextExportWriter.WriteAsync` writes UTF-8 text through `AtomicOutput`, with a BOM only on request. A missing parent folder throws `DirectoryNotFoundException`. `AppBuildChannel.IsDevelopmentVersion` classifies an informational version.
- `Nvt.Core.Avalonia`: `StoragePickerPaths` returns the local path of a picker result. `FilePickerOptionFactory` builds open and save options from caller-supplied labels and patterns. `TextExportHost` writes text to the clipboard and saves it through the save picker, with the outcome `Unavailable`, `Cancelled` or `Saved`.
- `Nvt.Core.Avalonia`: the attached property `FocusOnRevealBehavior.KeepsFocus` marks a surface that keeps the keyboard. While the surface is visible and enabled, reveals outside it do not take focus.
- `Nvt.Core`: `MemoizedIndexedReadOnlyList<T>.MaterializedCount` is public again. It returns the number of rows created.

### Changed

- `Nvt.Core.Avalonia`: `NumberScrubber` takes its numeric decisions from `DecimalInputRules`. Its public API and behavior are unchanged.
- `Nvt.Core.Avalonia`: a `ComboBox` drop-down now shows ten standard rows before it scrolls. The new token `Nvt.ComboBox.DropDownMaxHeight` is 330. Before, the drop-down used the Avalonia default of 200 DIP, about six rows. A `MaxDropDownHeight` set on a control still wins.
- Theme: toolbar and header actions in the Log Console use button tones. The list's Jump to latest button keeps its filled primary appearance through `floating`.
- Theme: toned Danger buttons use the red focus ring. An explicit Accent or Neutral tone on a toned danger text button uses the blue ring. Selected chips keep the blue ring.
- `FocusOnRevealBehavior` moves focus without showing a keyboard focus ring. Tab and arrow-key navigation still show the ring.
- `Nvt.Core`: native imports on Windows now use an assembly-wide System32 search path.

### Fixed

- Log Console: keyboard navigation finds the target row again after revealing it. Selection and focus stay on that entry when revealing changes the projection.
- Log Console: clearing a paused view resumes following. A later pause counts new events from the new pause point.
- Log Console: copied text no longer ends with a lone high surrogate when the 65,536-character limit splits a surrogate pair.

### Breaking changes

- Theme: enabled, unselected `actionPrimary`, `actionNeutral`, `actionDanger`, non-flat `actionGhost`, `actionIconButton` and `chipAction` buttons now have no visible fill or border at rest. Hover and open flyouts use tone fills and borders. Press uses stronger tone fills and borders. Disabled, unselected toned buttons also have no fill or border. The primary pressed inner edge is absent on unselected toned buttons. Add `floating` where a host needs the previous role colors.
- Theme: `actionIconButton` now defaults to Accent, including with `actionNeutral` or `actionGhost`. `actionDanger` selects Danger. Set `ButtonTone.Tone="Neutral"` where an icon must remain neutral. Toned icon corners change from pill corners to 6 DIP. Text buttons and chips keep pill corners.
- Theme: checked toggles and `chipAction.active` keep their selected colors. `actionGhost.flat`, toggle roles, `floating` buttons and the Console search flag keep their previous colors. `ButtonTone.Tone` does not override those colors.
- Dialogs: Enter now invokes OK in `WarningDialog`. It invokes Confirm in `ConfirmDialog` by default. Enter invokes another button when that button has keyboard focus. `emphasizeCancel` does not change the default. Set `DefaultButton = ConfirmDialogButton.Cancel` for a destructive confirmation. Role buttons with `IsDefault="True"` now have a SemiBold label. Being the default adds no filled appearance.

## 0.9.11 - 2026-11-30

Tag `core-v0.9.11` on commit `f5cb893215e20a770a468bac9c9968e3d48dd5ad` (#323).

This release changes the time that the Log Console writes on copy and export. The C# API of the three packages has no change since 0.9.10.

### Changed

- Log Console: Copy and Save as `.log` (`ConsoleExportFormatter` and the row copy commands) now write the time in the local time zone of the system. Before, they wrote UTC. The screen still uses the app's `AbsoluteTimeZone`, which is UTC by default.

## 0.9.10 - 2026-11-29

Tag `core-v0.9.10` on commit `3e4ddf0dc9dcfc438b28d69db467b28b93300d67` (#316).

This release adds an opt-in input style for property panels and fixes one loading surface state in `Nvt.Core`. The C# API of the three packages has no change since 0.9.9. Controls without the new `inlineInput` class look as before.

### Added

- `Nvt.Core.Avalonia`: opt-in `inlineInput` class for `TextBox`, `ComboBox` (also editable), `NumericUpDown` and `NumberScrubber` in property panels. At rest it has a soft fill and no frame. While editing it shows a frame, and only keyboard focus adds the focus ring. A unit is a separate `TextBlock` with class `inlineInputUnit`. Load `InlineInputStyles.axaml` after `FormStyles.axaml` and `InputsStyles.axaml`; the `Nvt.Input.Inline.*` tokens come with `ThemeTokens.axaml`.
- With that class, `NumberScrubber` shows a 4 × 12 DIP grip in its 6 DIP drag area and shows a validation error as a red frame only. The spinner arrows of `NumericUpDown` align with the `ComboBox` chevron.

### Changed

- `Nvt.Core.Avalonia`: the content of `NumberScrubber` now sits in a wrapper `Grid` with a focus ring element and a grip element. Without the `inlineInput` class they paint nothing.

### Fixed

- `Nvt.Core`: `LoadingScopeCoordinator.Begin` no longer keeps a scope open when the show callback throws. Before, later scopes neither showed nor hid the surface.

## 0.9.9 - 2026-11-29

Tag `core-v0.9.9` on commit `f4df55d745061c41bb4cf3d1a30a3f684c8b4bc1` (#306).

This release adds shared test helpers for NFU and fixes one data loss in `Nvt.Core` persistence. The C# API of `Nvt.Core` and `Nvt.Core.Avalonia` has no change since 0.9.8. `Nvt.Core.Avalonia` has no change in behavior.

### Added

- The Core release now publishes `Nvt.Core.TestSupport` for test projects only. It has the same version as `Nvt.Core` and depends on it. It provides deterministic manual time, temporary workspaces, signals with watchdogs and child process fixtures. Earlier Core releases do not contain this package.

### Fixed

- `Nvt.Core`: `LatestSnapshotPersistenceCoordinator` keeps the newer snapshot when a cancellation callback of a superseded save throws. Before, `Queue` and `TryRetry` threw and the newer snapshot was not queued. If the superseded save honored the cancellation, neither snapshot was saved. Now they do not throw for this reason, and the `AggregateException` is recorded in `LastFailure`.

## 0.9.8 - 2026-11-28

Tag `core-v0.9.8` on commit `871616baf2b447f6993a68c68194a405ba55ff59` (#294).

Theme additions for the NFH 1.0.0 layout work: flat disclosure rows, side-rail items, an opt-in compact switch and a Core surface for plain flyout panels. Plain flyouts, text inside role button flyouts and, under `FluentTheme`, check box and radio button labels look different as described below. No API change.

### Added

- `Nvt.Core.Avalonia`: opt-in `Expander.flat` disclosure rows with transparent headers, the standard 12 DIP header inset and no divider; `Button` and `ToggleButton` with `actionGhost flat rail` provide a 56 DIP icon-and-caption item, including existing `marked` selection, interaction states and keyboard focus. No control types or C# API are added.
- `Nvt.Core.Avalonia`: opt-in `compact` class for `ToggleSwitch` and `ToggleButton.toggleSwitch`: a 40 × 20 track in a 46 × 32 click area for narrow panels, with seven `Nvt.Toggle.CompactSwitch*` tokens. Colors, states, focus and disabled appearance are unchanged, and the default 58 × 40 switch does not change.

### Fixed

- `Nvt.Core.Avalonia`: under FluentTheme, `CheckBox` and `RadioButton` labels now use the Core label color in every state. Before, checked labels turned black or white and disabled labels used the Fluent gray.
- `Nvt.Core.Avalonia`: inside the flyout of a role button (`action*`, `chipAction`), list items, combo box values and other `TextBlock` text now take the color of their own control or container. Before, they turned black, also in Dark.

### Changed

- `MenuStyles.axaml` now styles plain `FlyoutPresenter` panels: the Core menu surface, border, corner radius and UI font with 12 DIP padding. This changes existing plain flyouts in every application that loads this file, including through `LogConsoleStyles.axaml`. The host template, size limits and scrolling stay. Menu flyouts, Dialogs and MessageCenter keep their surfaces.

## 0.9.7 - 2026-11-27

Tag `core-v0.9.7` on commit `7ff5882b47336aa57b56f12a1079e0ba49d0a50b` (#289).

Theme, panel and icon additions for NFH 1.0.0: selection colors follow the application accent, an opt-in `marked` selection for flat controls, `CollapsiblePanel.UseGhostHeader` and four icon names. The default look of selected controls changes as described under Changed. It comes before the 1.0.0 API freeze.
As in 0.9.5 and 0.9.6, the new public API stays in `PublicAPI.Unshipped.txt` of `Nvt.Core` and `Nvt.Core.Avalonia`, so a later 0.9.x version can still change its shape. `PublicAPI.Shipped.txt` of every published project is unchanged. The new members are source and binary compatible with 0.9.6.

### Added

- `CollapsiblePanel.UseGhostHeader` lets hosts style `ToggleButton.panelBlockHeader` without Core's `actionGhost` role. The default is `true`, so the existing look and behavior are unchanged.
- `Nvt.Core.Avalonia`: opt-in `marked` selection for flat ghost buttons, list and dropdown items, and tabs. Selection keeps an accent frame or indicator without a block fill; hover and pressed use neutral overlays. Application accent overrides update the mark and selected text. Defaults do not change.
- `NvtIcons.DarkMode`, `LightMode`, `Link` and `LinkOff`, with matching `Nvt.Icon.<Name>` resources, for theme and aspect-ratio lock toggles (76 icon names in total).

### Changed

- Theme: selection follows the application accent at the existing strength. Lists, tabs, soft toggles and choice rows blend surface and accent colors, keeping the default NFC look nearly unchanged; selected text blends strong accent and strong text. Choice labels retain their existing text color. Filled toggles, checked indicators and switch tracks use the accent/primary-label pair, with a distinct blended pressed fill (`#113EA0` Light / `#A4CBFB` Dark). In Dark, filled selections change from deep blue with white content to the accent fill with dark content. Tools override only the seven `NfcAccent*` application keys in Light and Dark; existing public brush keys, progress and splitter previews follow them. Danger, disabled, focus and neutral interaction colors stay unchanged, and existing contrast floors are preserved.

## 0.9.6 - 2026-11-09

Tag `core-v0.9.6` on commit `7e049ff4fca2be44516ef9a702a16923e3117322` (#276).

Four small host APIs for the NFH rewrite (#275): `UiThread.RegisterCurrentDispatcher()`, `KnownFolders.GetLocalApplicationData()`, `HostEnvironment.GetVariable(string)` and `AtomicOutput.MoveAsync(...)`. The release also carries the interaction state layers and the three contrast fixes of the theme (#271). NFH moves from 0.9.5 to this version to use the new API. It comes before the 1.0.0 API freeze, which still waits for the owner to confirm the screens of all three tools.
As in 0.9.5, the new public API stays in `PublicAPI.Unshipped.txt` of `Nvt.Core` and `Nvt.Core.Avalonia`, so a later 0.9.x version can still change its shape. `PublicAPI.Shipped.txt` of every published project is unchanged. The four additions are source and binary compatible with 0.9.5.

### Added

- `Nvt.Core.Hosting`: new `KnownFolders.GetLocalApplicationData()` and `HostEnvironment.GetVariable(string)`. A host reads the per-user local application data folder and a process environment variable through them, so that its own code never calls `Environment.GetFolderPath` or `Environment.GetEnvironmentVariable`. `GetVariable` returns null for an unset variable and throws for a null or empty name. Both readers are permanent seams in `eng/code-health/seam-owners.json`.
- `Nvt.Core.Avalonia`: new `UiThread.RegisterCurrentDispatcher()` reads `Dispatcher.UIThread`, registers it as the running dispatcher and returns it. It is a permanent seam.
- `Nvt.Core`: new `AtomicOutput.MoveAsync(source, target, cancellationToken)` moves a file over an existing target. On one volume it is a replacing move. Across volumes it copies to a sibling temporary file, publishes it and deletes the source. `AtomicOutput.WriteAsync` already replaced an existing file; a test now pins this.

### Changed

- `Nvt.Core.Avalonia`: three non-text contrast gaps are closed. The `NumberScrubber` outer border uses `NfcBorderBrush` (was `NfcBorderMutedBrush`, 1.36:1 in Light), so the field boundary is 3:1 or more on every page surface. In the dark theme the switch track `Nvt.Toggle.SwitchOnBrush` / `SwitchPointerOverBrush` / `SwitchPressedBrush` is `#2F6BEE` / `#2C68E8` / `#2965E2` (was `#2563EB` / `#1D4ED8` / `#1E40AF`, down to 1.80:1 when pressed), and the danger fill `Nvt.Toggle.DangerFillBrush` / `DangerFillPointerOverBrush` / `DangerFillPressedBrush` is `#CC3F54` / `#C8384D` / `#C8384D` (was `#A82035` / `#861B2C`, down to 1.65:1). Every one of these fills keeps 3:1 against the page and 4.5:1 against its white knob or label. The light theme values do not change. The switch tokens now live in the Light and Dark theme dictionaries, so a host override of either theme still works.
- `Nvt.Core.Avalonia`: hover, checked and pressed states are easier to see, and the hover fade no longer flashes white. The hover fill is `#DCE5EF` / `#26364D`, ghost, toggle, list and menu items rest on a zero-alpha hover colour (`Nvt.Interaction.RestBrush`), and the checked fill `Nvt.Controls.SelectedBrush` is a fixed blue in every tool. Checked menu rows show only the check mark. Context menus and menu flyouts stop at `Nvt.Menu.PopupMaxHeight` (368) and scroll. The idle console link underline reads `Nvt.Console.LinkUnderlineBrush` (`NfcBorderBrush`). The contrast tables in `Theme.md` carry the new minima.
- `Nvt.Core.Avalonia`: hover and pressed fills are state layers. Tab, Expander header, CheckBox, RadioButton row, toggle segment and icon, ComboBox and the NumericUpDown spinner buttons now press to a stronger fill, and the tab and the rest-fill mode `None` rows no longer flash white when the hover fade starts. Ghost, toggle, tab, list and menu items read the translucent layers `Nvt.Interaction.HoverBrush` (`#331E293B` / `#33E2E8F0`) and `Nvt.Interaction.PressedBrush` (`#3D1E293B` / `#3DE2E8F0`), and rest on `Nvt.Interaction.RestBrush` (`#001E293B` / `#00E2E8F0`). Neutral, chip and icon buttons, checked buttons, Choice rows and Expander headers read the opaque composites `Nvt.Interaction.HoverFillBrush` (`#D2D4D8` / `#3B424F`) and `Nvt.Interaction.PressedFillBrush` (`#C9CCD0` / `#434A57`). `Nvt.Form.PressedFillBrush` is `#D3DDE8` / `#2A3B53` and fills ComboBox and the spinner buttons. TextBox and the NumericUpDown text area never receive `:pressed`, so Core has no pressed rule for them. New `Nvt.Toggle.SegmentRestBrush` is the segment group surface at alpha 0, so segment, icon and flyout fades stay between their end colours. New `Nvt.Controls.SelectedRestBrush` is the rest fill of a checked Choice row in rest-fill mode `None`. `Nvt.Tab.FillBrush`, `Nvt.Tab.HoverFillBrush` and `Nvt.Tab.PressedFillBrush` alias the layers. `Nvt.Controls.ExpanderPressedBrush` aliases `Nvt.Interaction.PressedFillBrush`. Menu rows show the input gesture text in `NfcTextBrush` while a state fill shows, and the text fades with the row background. `.reducedMotion` stops that fade too. `NfcSelectionSurfaceBrush` keeps its value and stays the Soft-mode hover fill of Choice rows, Expander headers and form fields. No Core style reads `NfcSecondaryActionPressedBrush` any more. NFH and NFU receive all of this when they upgrade Nvt.Core.Avalonia. The contrast tables in `Theme.md` carry the new minima. In Light, the standard focus ring on the pressed layer over `NfcSurfaceSubtleBrush` measures 2.939:1.
- `tools/gh-app`: new `Get-GhAppPullRequestReadiness` lists a PR's checks as PASS or FAIL before it goes to the owner. It judges the latest run of each workflow, so an old failed run that the App cannot re-run no longer blocks a PR. `Request-GhAppOwnerReview` can run it first (`-CheckReadiness`) and can pin the head (`-ExpectedHeadSha`). New `Update-GhAppPullRequestBranch` updates a branch with an expected-head guard and refuses a PR that was sent to the owner. `Set-GhAppPullRequestBody` takes an optional `-ExpectedHeadSha`. `Remove-GhAppMergedBranch` is now public, and a merge without `-DeleteBranchPrefix` prints a warning for each kept branch. The README states that the App cannot re-run workflows.

## 0.9.5 - 2026-10-28

Tag `core-v0.9.5` on commit `0eca3f8713ff64a1d3fe5438f911e329d3c97390` (#261).

Launcher steps L09 to L12, moved from NFC, so that NFC and NFH can pin them before 1.0.0, and the flatter LogConsole header (#251). This version comes before the 1.0.0 API freeze.
Unlike earlier versions, it does not move the new public API to `PublicAPI.Shipped.txt`. The 673 entries stay in `src/Nvt.Core/PublicAPI.Unshipped.txt`, so a later 0.9.x version can still change their shape.
`PublicAPI.Shipped.txt` of every published project keeps all of its 0.9.4 entries.

### Added

- Launcher entry and first-install use cases (#243), moved from NFC. `ManagedLauncherEntryCoordinator` and `ManagedFirstInstallationExperience` live in `Nvt.Core.Launcher.Setup`, with their plan, result, progress and port types. The host supplies the adapters: candidate source, payload source, root probe and root materializer. This adds 34 public types and 254 entries to `src/Nvt.Core/PublicAPI.Unshipped.txt`. No existing API changes.
- Launcher setup materialization and read-only recovery diagnosis (L10, #250), moved from NFC. `ManagedInstallationRecoveryExperience`, with its plan and policy, lives in `Nvt.Core.Launcher.Recovery`. So do the adapters for the setup marker and descriptor, the embedded capture, the closed-root verifier, the root materializer, and the root, marker and lifetime probes. Setup custody operations are added to the internal Windows stable-path custody. Core provides no default adapter; the host supplies them. This adds 171 entries to `src/Nvt.Core/PublicAPI.Unshipped.txt`. No existing API changes.
- Launcher recovery execution (L11), moved from NFC. `ManagedSetupRecoveryExecutionCoordinator` and the filesystem executor `FileSystemManagedSetupRecoveryExecution` live in `Nvt.Core.Launcher.Recovery`. Only Core's own probe creates the success evidence, so an adapter outside Core can report failure but never success. This adds 7 public types and 36 entries to `src/Nvt.Core/PublicAPI.Unshipped.txt`. No existing API changes.
- Launcher engine composition (L12), moved from NFC, in two parts. Part 1 (#256) adds the update-catalog, update-source registry and replica contracts in `Nvt.Core.Launcher.Integration`, the replicated registry, and `ManagedMutationCoordinator.RunSourceTransactionAsync`, which lets one gated operation reload state, hold the writer lease once and save. It adds 142 entries to `src/Nvt.Core/PublicAPI.Unshipped.txt`. Part 2 (#257) adds `VersionManagementExperience`: discovery generations, the registry check and commit order, anti-rollback, candidate readmission, publication, the environment self-test and resume. It also implements `IFreshInstallationCandidateSource`, so the first-install experience can take its candidate from the registry. It adds 70 entries. The deliberate differences from the NFC source are listed in `docs/core/modules/Launcher.md`; the main one is that a superseding operation restores the interrupted source status before it cancels the running check. No existing API changes.

### Changed

- Licensing: the repository root `LICENSE` now states the copyright only and grants no license. 36 files (`src/Nvt.Core.Avalonia/Theme`, `src/Nvt.Core.Avalonia/Icons` and `src/Nvt.Core.Fonts/FontRoles.axaml`) carry an `SPDX-License-Identifier: MIT` header and a folder `LICENSE`. The other files stay under the grant in Part 1 of the new `LICENSE-COMPONENTS.txt`, which the packages carry as `LICENSE`. `THIRD-PARTY-NOTICES.md` is new. No C# API, resource URI or namespace changes.
- Licensing: 34 more files carry an `SPDX-License-Identifier: MIT` header in place of "All rights reserved". They are `AtomicOutput` and its tests, six `Nvt.Core.TestSupport` helpers and their tests (not `ChildProcessFixture`), the six external-process contract types and the six background-job and progress types, with their tests. Each of the eight folders has a `LICENSE` file for the scope. No C# API, namespace or behavior changes.
- Launcher API clean-up before the 1.0.0 freeze (#259): the `VersionManagementExperience` constructor no longer takes `packagePolicy` and `admissionCodec`. Their entry in `src/Nvt.Core/PublicAPI.Unshipped.txt` changes with it. The type is new in this version, so no 0.9.4 code is affected.
- Launcher API clean-up before the 1.0.0 freeze (#259): the zero value of `ManagedSetupRecoveryAction` is now `ConvergeReady` (`ConvergeReady = 0`, `RemoveIncompleteInstallation = 1`; it was the other way round). So `default(ManagedSetupRecoveryAction)` never selects the removal of an incomplete installation. The type is new in this version, so no 0.9.4 code is affected.
- LogConsole look (#251): the header is one `NfcControlHeight` row (32 DIP, was 40 DIP) with no vertical padding, and the toolbar's zoom group (zoom out, zoom value, zoom in) has no border. The toolbar stays 40 DIP. The owner asked for both on 2026-10-18. No C# API, resource key or token changes.

## 0.9.4 - 2026-10-14

Tag `core-v0.9.4` on commit `f6f44e02a8ff79417709a3fd8c23aa22f594f2cf` (#237).

A style addition for the NFU Settings tab list, and for any host that needs a selected control without a rounded border.
It changes no C# API and no existing role, so `PublicAPI.Shipped.txt` of every published project keeps all of its 0.9.3 entries.

### Added

- `actionGhost.flat`: a borderless (`BorderThickness` 0), rectangular `actionGhost` for selected controls that must not show a rounded border, such as a Settings tab list.
  `Button.actionGhost.flat.active` and `ToggleButton.actionGhost.flat:checked` show the accent surface and accent text with a transparent border. Hover uses the neutral selection surface and press uses the neutral pressed surface. The keyboard focus ring stays and follows the square corners.
  The bordered `ToggleButton.actionGhost:checked` pill is unchanged. This is a style addition only. No public C# API changes.

## 0.9.3 - 2026-10-14

Tag `core-v0.9.3` on commit `869644adb183df93ddbc46bff2538316e5e74404` (#232).

The Console toolbar rework that the owner chose in #226 (direction C), for the NFH adoption.
It breaks one breakpoint default and three resource names, listed below. `PublicAPI.Shipped.txt` of every published project keeps all of its 0.9.2 entries.

### Changed

- Console toolbar rework (owner direction C of #226). The toolbar has four regions: level filter, search, actions and zoom. The level filter shows one text label such as `All levels` or `Debug and above`.
  Hovering the label for 300 ms opens the six level toggles to the right on the same row. A click pins the row open. Escape, a second click, a press outside or focus leaving closes a pinned row. A hover-opened row also closes 500 ms after the pointer leaves the toolbar. Touch never opens it by hover.
  One visibility rule decides every part: it shows when the width tier allows it and the host did not hide it. The toolbar uses three width tiers: below 700 DIP (compact), 700 to 1179 DIP and from 1180 DIP (wide).
  While the row is open below 1180 DIP, the search field and the action buttons hide. A hint shows the count of hidden Error and Fatal entries, only when such entries exist.
  The search field keeps the Only matches button inside it. On is a funnel, off is a funnel with a slash, and neither draws a filled disc. Its tooltip reads `Only matches: on` or `Only matches: off`.
  A disabled console action no longer draws the shared disabled fill and ring.
- Console header and toolbar rows are 40 DIP high. The header has the title, a `Display` menu (time format and dedupe) and a `More` menu (copy selected, copy visible, save log, include time and level, clear).
  The Time and Export buttons of the header are gone.
- The level toggles use the standard focus ring.

### Added

- `ConsoleToolbar.List` and `ConsoleToolbar.CopyVisibleCommand` (public API, with their styled properties). The zoom out, zoom value, zoom in and jump to latest buttons are disabled until `List` is set. `NvtIcons.CopyAll` is a new icon (72 icons in total).
- Resource keys: `Nvt.Console.WideBreakpoint`, `Nvt.Console.ZoomValueWidth`, `Nvt.Console.Levels.All`, `Levels.AndAbove`, `Levels.FatalOnly`, `Levels.Some`, `Levels.None`, `Levels.Name`, `Levels.NameHidden`, `Levels.ErrorsHidden`,
  `Levels.Group`, `Zoom.Value`, `Zoom.Name`, `Zoom.Out`, `Zoom.In`, `Zoom.Reset`, `Jump`, `OnlyMatches.On` and `OnlyMatches.Off`.

### Breaking changes

- `Nvt.Console.NarrowBreakpoint` changes from 960 to 700. A host that overrides it keeps its own value.
- The resource keys `Nvt.Console.Export`, `Nvt.Console.Export.Name` and `Nvt.Console.Time.Name` are removed. The header no longer has a Time button or an Export button.

## 0.9.2 - 2026-10-13

Tag `core-v0.9.2` on commit `12bb7f6375e154f530caa4bdaf816707ea9839d3` (#227).

A release after the feature freeze of 0.9.0, at the request of the owner. It adds font zoom to the Console list for the NFH adoption.
No breaking change since 0.9.1. `PublicAPI.Shipped.txt` of every published project keeps all of its 0.9.1 entries.

### Added

- Console font zoom. The Console list zooms the rows from 80 to 300 percent in steps of 10 percent. Ctrl+Plus, Ctrl+Minus and Ctrl+0 change the zoom while the list has focus. Ctrl with the mouse wheel over the list zooms too.
  The zoom scales the row height, the column widths and the row font sizes. A paused list keeps its first visible row. Public API (10 entries in `Nvt.Core.Avalonia`, nine names because `Zoom` has a getter and a setter):
  `ConsoleListView.Zoom`, `ZoomProperty`, `ZoomChanged`, `ZoomIn()`, `ZoomOut()`, `ResetZoom()`, `MinimumZoom`, `MaximumZoom` and `ZoomStep`.
  The list does not store the value. A host saves it in the `ZoomChanged` handler.

## 0.9.1 - 2026-10-13

Tag `core-v0.9.1` on commit `26f4230a683ef7d300afc085502ca2121369d06f` (#222).

A release after the feature freeze of 0.9.0. It adds the interaction, accessibility and lifecycle parts of the Console that NFH needs for its K2e adoption.
No breaking change since 0.9.0. `PublicAPI.Shipped.txt` of every published project keeps all of its 0.9.0 entries.

### Added

- Console row interaction (K2c, #188). The Console list opens links through `IConsoleLinkOpener`, has a row menu, selection and copy, and takes the keyboard.
  An application supplies the link opener and the clipboard adapter. Public API (13 entries in `Nvt.Core.Avalonia`): `IConsoleLinkOpener` (`GetUnavailableReason`, `Open`),
  `IConsoleClipboard` (`SetText`), `ConsoleController.LinkOpener`, `ConsoleController.Clipboard` (init properties), `ConsoleController.CopySelectionCommand`,
  `ConsoleListView.Controller` and `ConsoleListView.ControllerProperty`.
- Console accessibility (K2d, #205). The list exposes a List peer with the realized rows, and each row a ListItem peer with selection and expand patterns.
  New resource keys: `Nvt.Console.List.Name`, `Nvt.Console.List.Row.NameFormat`, `Nvt.Console.List.Row.RepeatFormat`,
  `Nvt.Console.List.Row.LinkOneFormat` and `Nvt.Console.List.Row.LinksFormat`. It adds no public API.
- Console lifecycle and documents (K2e, #221). A hosted `ConsoleController` stops observing the log store when the last Console control detaches. It observes again from the latest snapshot when a control attaches. A page switch leaves no store subscription and no queued refresh. A controller that never had a hosted control observes until `Dispose()`, as before. The Console documents in English and Traditional Chinese list a hosting checklist and the Avalonia public API, and a guard test keeps that table in step with the public API. It adds no public API.

### Fixed

- Console scrolling repeats less work. The projection order is cached instead of copied on every paused scroll, row configuration and height geometry are reused,
  and scroll, theme change and small scrolls have measure-count bounds (#188).
- Console: following the end during a measure keeps the end, deferred delivery clears its pending state when it throws, and Resume clears ignored Pause requests (#188).
- Console: a recycled row restores its focus fallback, and the focus ring of the first and last row stays inside the viewport (#205).
- Tests: the Console scroll gate counts work (row visits, host measure passes per step and row presenter measures of one full traversal) instead of timing it against a calibration unit, so the load of a solution-level parallel run does not change it (#206, #220). The 10,000 and 20,000 row tests drop from about 4.5 minutes each to under one minute. The scale gate counts one traversal per size. The gate no longer reads a clock, so a cost per row that grows without changing a count is not caught.

## 0.9.0 - 2026-10-11

Tag `core-v0.9.0` on commit `fb18767fab03b0eaef2547dc62fdaaa3f96fef91` (#191).

Feature freeze. After this release only fixes follow until 1.0.0. The breaking changes below are all breaking changes since 0.5.0.

### Breaking changes

- ReportList: pager buttons now use the shared `actionNeutral` role.
  Status captions apply `Nvt.Font.Caption.Family`, `Nvt.Font.Caption.Size`, and `Nvt.Font.Caption.Weight` directly.
  They keep the muted text color `NfcTextMutedBrush`, so keep `Theme/ThemeTokens.axaml` loaded.
  Load `Theme/ButtonStyles.axaml` and `Nvt.Core.Fonts/FontRoles.axaml` before using the pager templates.
  Keep `Theme/ThemeTokens.axaml` loaded for the button resources.
  Remove local `semanticAction`, `secondary`, and `captionText` styles that existed only for the pager.
- `Nvt.Core` targets `net10.0` only. It no longer ships a `net8.0` assembly. NFC, NFH and NFU already target `net10.0`. The SDK pin in `global.json` moves to `10.0.303`. No source change is needed in a `net10.0` consumer.
- Launcher: `InstalledApplicationCoordinator`, `InstalledApplicationPresentation`, `InstalledApplicationInfo`, `IInstalledApplicationPresentation` and `ManagedPackageVerifier` are internal. Use `IManagedVersionRepository.VerifyPackageAsync` instead of `ManagedPackageVerifier`. Use `FileSystemManagedVersionRepository.ReadInstalledApplicationAsync` instead of `InstalledApplicationCoordinator`. The caller now supplies the exact installed admission and display values, and resolves the active version itself (`IVersionManagerStateReader.LoadAsync`). No Core consumer of these types is known. NFC references no Core type, and its own copies of the verifier and activation policy are not Core consumers.
- `RegularFileGuard.ReadUnixIdentity` is internal. Use the public `RequirePath` and `RequireOpenHandle` guards.
- `BoundedReadResult.Sha256` changes to `byte[]?`. Its positional constructor hash parameter and `Deconstruct` hash output become nullable. Guard uninitialized hashes. Successful reads retain complete hashes.
- `UndoService.TryPop` changes to `[NotNullWhen(true)] out UndoAction? action`. Use the success branch. Empty stacks still return false and null.
- `LocalJsonDocument.Options` is removed. Call `LocalJsonDocument.CreateOptions()` for an independent mutable copy. The codec uses private frozen defaults.
- `ProgressUpdate.StepText` changes to `string?`. Its positional constructor text parameter and `Deconstruct` text output become nullable. Guard absent text or apply the tool's existing presentation fallback.
- `MemoizedIndexedReadOnlyList<T>.MaterializedCount` is internal. Count factory calls in external allocation tests.
- `UiThread.IsUiThreadThatRunsALoop` is removed. Use `TryGetRunningDispatcher`, `IsCurrent`, or a local test predicate.
- `NvtCoreFonts.CjkFallback` returns a fresh `FontFallback` per access. Retrieve one instance per builder or owned font options.
- `ProcessInheritedHandle.EnvironmentVariable` changes to `string?`. Guard uninitialized bindings. Both `ProcessLaunchGate.StartContained` overloads reject defaults before callbacks or native work.
- `UpdateCatalogPackagePath.Value` changes to `string?`. Its positional constructor parameter and `Deconstruct` output become nullable. Guard raw paths. `UpdateCatalogVersionSnapshot.Create` still rejects default paths and preserves validated identities.

**RuntimeQuery cancellation.** RuntimeQuery carries cancellation through one execution handler.
Shared protocol defaults are read-only before first use.
Confirmation delivery, startup eligibility, command order, response defaults, and wire bytes remain unchanged.

The table lists changed members and new migration factories.
`Response` below means `Task<RuntimeQueryResponseEnvelope>`.
`Args` means `IReadOnlyDictionary<string, string>?`.

| Public member | Before | After |
| --- | --- | --- |
| `RuntimeQueryCommand` constructor | `Handler: Func<Args, Response>` | `Handler: Func<RuntimeQueryInvocation, Args, CancellationToken, Response>` |
| `RuntimeQueryCommand.Handler`, including get/init accessors | `Func<Args, Response>` | `Func<RuntimeQueryInvocation, Args, CancellationToken, Response>` |
| `RuntimeQueryCommand.Deconstruct` | Third output: `Func<Args, Response>` | Third output: `Func<RuntimeQueryInvocation, Args, CancellationToken, Response>` |
| `RuntimeQueryCommand.InvocationHandler`, including get/init accessors | Optional invocation-aware delegate replacing `Handler` | Removed. Supply `Handler` directly. |
| `RuntimeQueryCommand.FromArgs` | Absent | Factory accepting `Func<Args, CancellationToken, Response>` and existing startup metadata |
| `RuntimeQueryCommandRouter(handlers)` | Dictionary values: `Func<Args, Response>` | Dictionary values: `Func<Args, CancellationToken, Response>` |
| `RuntimeQueryCommandRouter.ExecuteAsync` | `(request, expectedVersion)` | `(request, expectedVersion, cancellationToken = default)` |
| `RuntimeQueryCommandRouter.RouteAsync` | `(commandText, args)` | `(commandText, args, cancellationToken = default)` |
| `RuntimeQueryCommandRouter.ExecuteStartupPhaseAsync` | `(calls, phase)` | `(calls, phase, cancellationToken = default)` |
| `RuntimeQueryProtocol.CompactJsonOptions` | Mutable before first serialization | Always read-only. Exact transport defaults remain unchanged. |
| `RuntimeQueryProtocol.PrettyJsonOptions` | Mutable before first serialization | Always read-only. Exact pretty-output defaults remain unchanged. |
| `RuntimeQueryProtocol.CreateCompactJsonOptions` | Absent | Independent mutable copy of compact defaults |
| `RuntimeQueryProtocol.CreatePrettyJsonOptions` | Absent | Independent mutable copy of pretty defaults |
| `RuntimeQueryUiThread.Wrap` | Dispatches already cancelled requests | Checks cancellation before dispatch and before queued work begins |
| `RuntimeQueryGenericCommandOptions.CaptureScreenshot` | Receives `CancellationToken.None` | Receives the invocation token. The delegate signature stays unchanged. |
| `RuntimeQueryGenericCommands.Create` | Handlers omit cancellation | Handlers check cancellation before effects and forward it to screenshot capture |
| `RuntimeQueryIpcServer.DisposeAsync` | Bounded shutdown can detach its handler wait | Bounded shutdown signals cancellation. Started handlers retain their cooperative execution and cleanup. A diagnostic event can arrive after `DisposeAsync` returns, and `Stopped` is not reported while a handler that ignores its token is still running. |

Tool migration steps:

- Update every RuntimeQuery consumer: the `DesktopRuntimeQuery` factories and the router wrappers, with the new signatures.
- Supply one invocation-aware handler, or use `RuntimeQueryCommand.FromArgs` for commands that ignore invocation timing.
- Forward the token that your entry point receives to `Router.ExecuteAsync(request, version, token)`. It comes from the IPC server handler, or from your own entry point when you have no server. Passing a startup token to `ExecuteStartupPhaseAsync` is optional. A cancel during startup throws `OperationCanceledException` and the results of commands that already ran are lost. A tool that wants the old result when the window closes during startup passes no startup token.
- Update `AppearanceLaunchCommands` and handler tests while preserving command results, confirmation delivery, and transport bytes.
- Customize JSON through the copy factories. Keep the shared options for transport and default output.
- The other two inspected consumers need no source migration.
- The integrator pins the accepted release, updates package hashes, regenerates locks, and restores in locked mode.

See the [RuntimeQuery migration examples](docs/core/modules/RuntimeQuery.md#cancellation-and-migration)
and the [Traditional Chinese examples](docs/core/modules/RuntimeQuery.zh-TW.md#取消與遷移).

Tool migration: NFH must update `CadLoadOverlayFrameYieldPolicyTests` before upgrading its Core package.
Replace the removed conjunction helper with a local predicate or real dispatcher evidence.
Rebuild its existing `UiThread` consumers.
NFC has no inspected direct calls to these changed members.
Future adoption must guard defaults and replace `Options` reads with `CreateOptions()`.
NFU has no inspected source migration.
Rebuild its CSV, AtomicOutput, and SourceFileNavigation consumers against the accepted package.
Integrators must pin the accepted release, update package-download hashes, regenerate locks, and restore in locked mode.

Inputs removes the inert large-step API from `NumberScrubber` before the public contract freeze.

| Member | Before | After |
| --- | --- | --- |
| `NumberScrubber.LargeChange` | Read/write `decimal`, default `10m`, with no input behavior. | Removed. |
| `NumberScrubber.LargeChangeProperty` | Public static readonly `StyledProperty<decimal>` identifier. | Removed. |
| `NumberScrubber.get_LargeChange()` | Public `decimal` getter. | Removed. |
| `NumberScrubber.set_LargeChange(decimal)` | Public `void` setter. | Removed. |

Remove `LargeChange` attributes, bindings, assignments, and reads.
Remove styled identifier and accessor references. Keep `SmallChange` for text snapping, wheel steps, and scrub steps.
NFC, NFH, and NFU have no inspected dependency on Core `NumberScrubber`.
NFC keeps its local large-step behavior in `HexEditorPanel` on future adoption.
Range rejection is withdrawn because binding coherence was not proved. The existing range contract remains unchanged.
Both Inputs documents describe valid bound-update order and the retained reversed-range hazard.

### Added

- Public API review: `PublicAPI.Shipped.txt` of `Nvt.Core` (1,616 entries), `Nvt.Core.Avalonia` (477), `Nvt.Core.Fonts` (3) and `Nvt.Core.TestSupport` (50) lists every public member that this release commits to. The analyzer gate (RS0016 and RS0017 as errors) is on for these four projects, so a change to a listed member needs a `*REMOVED*` line and a CHANGELOG entry. See the [API inventory](docs/core/api-inventory.md).
- LogConsole: `Nvt.Core.LogConsole` adds a bounded log store and an immutable projection with level and source filters, literal search, grouping of duplicates and time modes. `Nvt.Core.Avalonia.LogConsole` adds the controller, header, toolbar, empty state and a recycling list view that keeps the reading position. Apps own the store, the source registry and the file export ([#140](https://github.com/Dennis40816/nvt_fw_core/pull/140), [#169](https://github.com/Dennis40816/nvt_fw_core/pull/169), [#170](https://github.com/Dennis40816/nvt_fw_core/pull/170)).
- Added the public API inventory for `Nvt.Core.Avalonia` (477 entries), `Nvt.Core.Fonts` (3) and `Nvt.Core.TestSupport` (50), and switched the analyzer gate on for the four published projects. A new public member now needs an entry in `PublicAPI.Unshipped.txt`, or the build fails with RS0016.
- Added the public API inventory for the Launcher coordination, transport and repository namespaces (`PublicAPI.Unshipped.txt`, 394 entries). Every public `Nvt.Core` API is now listed. Enforcement follows in the last inventory step.
- Added the public API inventory for the Launcher contracts, persistence and activation namespaces (`PublicAPI.Unshipped.txt`, 477 entries). Enforcement follows in the last inventory step.
- `Nvt.Core.TestSupport` gains `TestFiles`: `WriteAllBytes` and `ReadLinesAsync` for plain fixture files, through streams, because the `File.ReadAll*` and `File.WriteAll*` shortcuts are banned.
- `Nvt.Core.TestSupport` gains `TaskBlock`: the one way to block on a task in a test hook that cannot await. It rethrows the original fault and does not use the caller's synchronization context.
- `Nvt.Core.TestSupport` gains `RelativePerf`: performance thresholds that follow the machine (a calibration unit, a scale ratio, an allocation count) with a warm-up and a median of at least seven samples. Testing rule 3 and convention T1 now ask for such a test on hot paths and forbid absolute wall-clock limits.
- Add Nvt.Core.TestSupport, a test-only net10.0 package sharing the Core version, with deterministic manual time, bounded temporary workspace cleanup, `SignalWait` (a signal with a watchdog that only prevents a hang), and `ChildProcessFixture` (a child process with an output limit, a watchdog and process-tree cleanup). Core Processes and Launcher Transport tests now consume the shared helpers. Deliberate behavior differences from the old Processes helpers are listed in the project README. It is not packed or published by the `core-v*` release; publishing is a follow-up.
- Threading: `UiEventRunner` observes UI event operation failures on the calling context, handles operation-token cancellation, and contains primary and fallback reporter failures. NFC can compile the canonical source as internal with `NVT_CORE_SOURCE_CONSUMPTION` and verify its LF-byte SHA-256 using `tools/source-consumption/manifest.json`.
- `Nvt.Core.Fonts` package 0.1.0: independent version and `core-fonts-v*` releases with font roles, Chinese fallback, Material Symbols, and font licenses.
- Added the public API inventory for the non-Launcher `Nvt.Core` namespaces (`PublicAPI.Unshipped.txt`, 745 entries) and the consumer table in `docs/core/api-inventory.md`. The analyzer gate follows in a later change.
- `Nvt.Core.Fonts` 0.1.1 adds the Inter font license (SIL Open Font License 1.1, version 3.19 text) as `licenses/Inter/LICENSE`. Package 0.1.0 did not carry it. The release tag is `core-fonts-v0.1.1`.

### Fixed

- Tests: the test probe's 30-second waiting modes now end when the test creates a release file, and the managed-start cleanup test runs on a manual clock. `ManagedStartDeadline` takes an internal `TimeProvider`. The scanner oracle and corpus tests run their independent cases in parallel. Production behavior and the public API do not change. Summed test time drops by about 5 minutes, and Issue #175 no longer depends on a real-time bound.
- MessageCenter: `ActivityItems`, `HasActivityItems` and `HasNoActivityItems` share one lazy provider capture and row projection per revision. Filter, debug disclosure, activity/diagnostic signals and language changes invalidate the cache before changed notifications, keeping rows and presence flags coherent while preserving notification order and observer isolation.

## 0.5.0 - 2026-10-08

No breaking changes since 0.4.0.

### New modules and features

- Theme: add FluentPill toggle roles, danger states, and shared runtime Pill/Square shapes with token-based colors and corners (#120).
- Theme: add `toggleSoft` for tonal filters with shared color tokens, runtime shapes, and keyboard focus (#124).

### Internal

- Launcher: add the four frozen handoff tests that the READY transport was missing (#121).
- Inputs and Progress: hold each drag in one ScrubSession and derive cancellation requests from job status (#122).

## 0.4.0 - 2026-10-08

Tag `core-v0.4.0` on commit `7bd42ce33eea26f3bd2eeacce958aa1cf701ccae` (#118). No breaking changes since 0.3.0.

### New modules and features

- Icons: `NvtIcons` names 68 Material Symbols glyphs, with one `Nvt.Icon.<Name>` resource each and one shared icon style (#111).
- RuntimeQuery: generic exit gains `DecideExitRequest` and `RuntimeQueryExitRequest`. `ReceivesConfirmation` lets handlers receive `--confirm` without changing legacy behavior (#115).
- RuntimeQuery: `BeforeFirstFrameAndRuntime` runs one command before the first layout and at runtime. `InvocationHandler` tells the handler which timing called it (#117).

### Tools

- `tools/repo-checks`: C# health enforcement checks fresh build/SARIF and format fingerprints, policy drift and evaluated project coverage. Core enrollment records existing debt; new occurrences fail and fixes lower the ledger.

- `tools/gh-app`: the review ledger records the head sent to the owner. Merges check that the owner's approval came after it, and that any later changes come only from clean merges of the base branch (#108).
- `tools/gh-app`: reads retry up to three attempts on unknown, 429 and 5xx failures. Writes never retry, except for the App token request, which runs before gh starts. `Push-GhAppBranch` refuses a `LocalBase` that HEAD does not contain (#116).
- `tools/nvt-sched`: tasks run under `conhost.exe --headless`, so no terminal window opens. `list`, `status` and the audit read run results from the runner state, because the headless console hides exit codes (#114).

### Docs

- `ROADMAP.md` records 0.3.0, the version rules and the NFC 1.0.0 condition (#110).

## 0.3.0 - 2026-10-07

Tag `core-v0.3.0` on commit `dfdf61c461a3132c120d99f3bd41b5abc45d45bf` (#109). No breaking changes since 0.2.0.

### Dependencies

- `Nvt.Core.Avalonia` depends on `CommunityToolkit.Mvvm` 8.4.2, the version NFC uses (#91).

### New modules and features

- Shell: page host helpers (#77).
- Files and Launcher: stable Windows read and launch custody (#78).
- Message Center: refresh coordinator (#81), export workflow (#83).
- Launcher: launch and change coordination (#84), installation and inventory (#89).
- Processes: external process runner with bounded cleanup (#88).
- ReportList: windowed and load-more paging models with host-supplied labels (#96), and the two pager templates (#103).
- Message Center: Avalonia presentation view model (#100).
- RuntimeQuery: one pipe per window and `--pid` (#99), and generic commands for Avalonia tools: help, ping, focus, page, screenshot and exit (#102).

### Fixes

- Files: the stable write tree uses one phase value. Wrong-order calls fail with `InvalidOperationException` instead of an unrelated exception (#94, issue #85).

### Tests

- RuntimeQuery: the disconnected-peer client test reads one byte before it disconnects, so it no longer fails under load (#80).
- Test probe: `orphan-chain-exit` mode (#95).
- Processes: 25 of NFC's 26 runner lifetime tests (#97).
- Core-linked test child for Launcher process tests, with a self-check mode (#105).

### Tools

- `tools/gh-app`: one PowerShell module for every GitHub write as the repository's GitHub App (#104).

### Docs

- Theme adoption uses two steps: a package PR with no visual change, then one look PR approved by the owner.
- Conventions gain "State management".
- State management gains "When to group state into one type".
- This changelog.
- Message Center documents the refresh coordinator (#90). Shell records its boundary and the seams NFC keeps (#92).
- `ROADMAP.md` holds the fix lane, product features and tool adoption.

## 0.2.0 - 2026-10-07

Tag `core-v0.2.0` on commit `15562adf08fbda5fedea93220720cc8885b053f4` (#79).

### Breaking changes

- `PackageVerificationLimits` gains a seventh required constructor parameter, `MaximumInstalledDirectories` (#67).
- Button roles: the global `Button` rule and the 0.1.0 role classes are removed. Roles use NFH's names, such as `actionPrimary`. "Breaking changes since core-v0.1.0" in `docs/core/modules/Theme.md` lists every removed class and its replacement (#74).

### New modules and features

- RuntimeQuery: pipe limited to the same user (#58), command router and argument helpers (#59), risk levels and the `--confirm` guard (#64), UI-thread step and server host (#65), query command line (#69), startup entry (#70).
- Launcher: activation state contracts (#60), bounded package verification (#67), durable state files and the exact writer lease (#75).
- Processes: contained process launch gate (#76).
- Fonts project with font roles and the Chinese fallback (#47), test probe for process lifetime tests (#48), rooted path and regular-file guards (#49), process contracts and bounded output reader (#50), common text (#51), report lists (#52), UI resource resolver (#53), navigation history (#54), Message Center display contract (#57), progress UI and loading surface (#46).
- Theme: shared scroll styles (#68), one shared palette and one button style file (#74).
- Tools: build-time Core package download (#61), doc-sync and handoff checks (#72).

### Docs

- #43, #55, #56, #66, #73.

## 0.1.0 - 2026-10-06

Tag `core-v0.1.0` on commit `c9774d4c16e33463db980208f707dc285cb27cc9`. First release.

- Library skeleton and packaging on tags (#12, #35). Avalonia 12.1.1 (#40).
- Theme, Focus and IO (#13), NFC's eight legacy font resources (#17).
- Lifecycle: CoalescedRefresh and UndoService (#14).
- Persistence (#15), startup trace (#16), Time (#34).
- RuntimeQuery named-pipe JSON transport (#18).
- Testing: headless Avalonia test host (#19).
- Files: bounded stream read (#20). IO: `AtomicOutput.WriteBytesAsync` (#45).
- Threading: UiThread dispatcher registry (#21).
- Primitives (#22), NumberScrubber input (#28), collapsible panel and workspace shell (#30), confirm and warning dialogs (#31).
- Csv quoting (#36), source file navigation (#37).
- Progress data, background job service and progress throttle (#39), loading scope coordinator (#44).
- Launcher contracts (#41).
- Shared CI: approval check (#1, #23, #25, #38), path guard (#24), repository checkers (#26), codex dispatch queue and scheduler (#33).
