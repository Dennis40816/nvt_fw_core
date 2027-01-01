[English](IO.md) | [中文](IO.zh-TW.md)

# IO: AtomicOutput

[`AtomicOutput.WriteAsync`](../../../src/Nvt.Core/IO/AtomicOutput.cs) is NFU's ordinary stream-output helper, exposed in `Nvt.Core.IO` on `net10.0` with BCL dependencies only. It writes a sibling temporary file, flushes it, then moves it over the destination. **It must not replace NFC's hardened firmware output writer.** Tool adoption is a separate task.

Frozen parent baseline: NFU (`nvt-event-buffer-replay`), `origin/0.2.0`, commit `915d0c1b571a2c4a95c8c6d2d3cc6421079ff99b`. Extracted from:

- `src/Nvt.Replay.Core/AtomicOutput.cs`
- `tests/Nvt.Replay.Tests/ReplaySidecarTests.cs`: `Interrupted_atomic_write_preserves_prior_output_and_removes_temporary_file`

The executable source is unchanged apart from the namespace; Core adds the copyright header and API documentation. The existing direct helper test is ported to [`AtomicOutputTests`](../../../tests/Nvt.Core.Tests/IO/AtomicOutputTests.cs), with synthetic characterization for exact binary and UTF-8 bytes, replacement timing, cancellation, writer/flush/publication failures, cleanup, path normalization and argument validation. Replay schemas, report writers and their integration tests remain in NFU.

Current behavior is preserved: an already-cancelled token still reaches the delegate before the helper checks cancellation; successful writes overwrite the destination. Parent directories created before a failure remain. Cleanup attempts to delete the temporary file; a deletion error can supersede the original error. This helper makes no additional crash-recovery or firmware-output guarantees.

Core verification after the existing package restore:

```powershell
$env:AVALONIA_TELEMETRY_OPTOUT = '1'
dotnet build Nvt.Core.sln --no-restore
dotnet test tests/Nvt.Core.Tests/Nvt.Core.Tests.csproj --no-build
```

For NFU's later switch to Core, run the following suites before and after the change, building each version first with `--no-restore` and telemetry opt-out:

```powershell
$env:AVALONIA_TELEMETRY_OPTOUT = '1'
dotnet build tests/Nvt.Replay.Tests/Nvt.Replay.Tests.csproj --no-restore
dotnet test tests/Nvt.Replay.Tests/Nvt.Replay.Tests.csproj --no-build --filter "FullyQualifiedName~ReplaySidecarTests|FullyQualifiedName~CaptureAnalysisTests|FullyQualifiedName~ReadableCommunicationLogWriterTests|FullyQualifiedName~ReplayExportTests"
```

Use the same frozen synthetic documents, reports and render inputs, including fixed serialized metadata. Preserve the baseline outputs, regenerate at the same destinations with Core, and compare final file sets and every JSON/CSV/JSONL/PNG byte or SHA-256. Retain NFU's deterministic heatmap golden hash, cancellation assertions, prior-output preservation and temporary-file cleanup checks. Do not refresh a baseline to accept differences. NFU adoption and its packaging acceptance remain pending.

## WriteAsync replaces an existing file

`AtomicOutput.WriteAsync` publishes with `File.Move(..., overwrite: true)`, so a file that already exists at the path is replaced as a whole. [`AtomicOutputMoveTests`](../../../tests/Nvt.Core.Tests/IO/AtomicOutputMoveTests.cs) pins this.

## MoveAsync

```csharp
public static Task MoveAsync(string source, string target, CancellationToken cancellationToken = default)
```

[`AtomicOutput.MoveAsync`](../../../src/Nvt.Core/IO/AtomicOutput.cs) moves a file and replaces any file that is already at the target. It is for a host that keeps a draft in one place and publishes it to a path the user chose (the NFH unsaved-project copy).

- On Unix, `MoveAsync` creates missing target directories and calls native `rename`. A successful rename moves a source symbolic link itself. Permission errors (`EACCES` and `EPERM`) raise `UnauthorizedAccessException`. Other errors except `EXDEV` raise `IOException`.
- Only `EXDEV` starts a Unix copy. The temporary file inherits the open source file's read, write and execute permissions, subject to the process umask. Special mode bits are excluded.
- On Windows, `MoveAsync` compares path roots without regard to case. If they match, it creates missing target directories and replaces the target with one move. If they differ, it opens the source before creating missing target directories.
- After writing and flushing the temporary file beside the target, `MoveAsync` checks for its unique name in the source directory. If it is visible there, both paths lead to the same directory even if the mounts report different device numbers. The method deletes the temporary file. Identical names leave the original in place. For different names, including case-only changes, it renames the original within the source directory.
- For separate directories, `MoveAsync` publishes the temporary file as `WriteAsync` does, then deletes the source. For a Unix source symbolic link, it copies the linked file's contents and deletes only the link. Failure or cancellation before publication leaves the source and any existing target unchanged. If source deletion fails, the exception reaches the caller and the target is complete.
- A missing source throws `FileNotFoundException`. A move onto the same path does nothing. Blank paths throw `ArgumentException`.

### Known limits

- Rewriting the source during a copy can change the bytes copied. On Windows, `FileShare.Read` blocks writes and deletion through publication, but a replacement between closing the handle and deleting the source can still be lost.
- If a source symbolic link points at the target, publishing the copy replaces the very file the link refers to.
- A copy gets a new modification time. On Unix, the umask can remove permission bits.
- Unusual errors can produce different exception types from `File.Move`.
- CI runs only on Windows. Tests simulate `EXDEV` and shared directories there. Native Unix mounts and permissions need a Unix host.

## WriteBytesAsync

```csharp
public static Task WriteBytesAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
```

[`AtomicOutput.WriteBytesAsync`](../../../src/Nvt.Core/IO/AtomicOutput.cs) publishes bytes for NFC launcher state files.
NFC validates its state path before the call.
NFC encodes its bytes before the call.
Tool adoption is a separate task.
This method must not replace NFC's firmware output writer.

The method uses the same path validation and normalization as `WriteAsync`.
It creates missing parent directories.
It writes a sibling temporary file with the same name pattern and stream arguments as `WriteAsync`.
It writes the bytes without a cancellation check before `FlushAsync(token)`.
It then calls `Flush(flushToDisk: true)`.
It closes the stream before checking cancellation and moving the temporary file over the destination.
The write and `FlushAsync` awaits use `ConfigureAwait(false)`, as in the NFC loop.
Temporary-file cleanup suppresses `IOException` and `UnauthorizedAccessException`.
Other cleanup exceptions propagate.
`WriteAsync` retains its cancellation check between the writer and `FlushAsync`.
`WriteAsync` retains its captured-context awaits.
`WriteAsync` retains cleanup errors that can replace the original error.
Both methods share one private publication engine.

Frozen NFC source: `Dennis40816/nvt_fw_combiner`, `origin/1.2.x`, commit `60e3f28e9c9f9926097e642e22e59d2a92ebc00e`.
The private `WriteAtomicallyAsync(string destination, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)` has identical copies in:

- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/JsonVersionManagerStateStore.cs`
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/JsonLauncherBootstrapStateStore.cs`

[`AtomicOutputWriteBytesTests`](../../../tests/Nvt.Core.Tests/IO/AtomicOutputWriteBytesTests.cs) contains a private copy of that frozen loop.
Each comparable scenario runs the loop and Core in separate fresh folders.
The tests compare exception types and messages, destination bytes and temporary-file counts.
Message comparison normalizes the fresh folder and generated temporary-file identifier.
The tests use synthetic names and bytes.
They cover payload sizes, replacement, missing folders, cancellation, flush failures, move failure and cleanup failure.
An abandoned temporary file remains untouched by the next successful write.
A characterization test preserves `WriteAsync`'s cleanup-error behavior.
NFC's launcher tasks L04 and L11 test a real process kill with the shared test probe.

Verification uses the restored packages:

```powershell
dotnet build Nvt.Core.sln --no-restore
dotnet test Nvt.Core.sln --no-build
```

## TextExportWriter

`TextExportWriter.WriteAsync(path, text, includeBom, cancellationToken)` encodes UTF-8 with a BOM only when requested and reuses `AtomicOutput.WriteBytesAsync`. Missing parent folders throw `DirectoryNotFoundException` without creating anything. The messages match NFH. An access error names only the target. An IO error keeps the original reason, which can mention the staging file, and appends `(export target '<path>')`. The original exception is retained as the inner exception. Cancellation propagates. Null text and blank paths are rejected.

Source: NFH (`nvt-freeform-helper`), frozen `origin/main` commit `d5b5d131bb8b9a6d6aee37294c1c26226884b7c1`, `src/FreeformHelper.UI/Services/TextExportWriter.cs`. The five specified helper files are unchanged at the later `origin/main` (`f1dde24182db8690fb7bea0cec4c613d5526fe12`). [`TextExportWriterTests`](../../../tests/Nvt.Core.Tests/IO/TextExportWriterTests.cs) ports NFH's UTF-8/BOM, replacement and missing-folder cases and adds deterministic error-path and cancellation coverage using `TestWorkspace`. No second atomic writer was added. NFH can delete its writer after adoption; adoption and product output comparisons remain pending.

## AtomicFileWriteScope

[`AtomicFileWriteScope`](../../../src/Nvt.Core/IO/AtomicFileWriteScope.cs) is the writer for a destination whose parent folder must already exist and must not be redirected (NFC local file stores). `AtomicFileWriteScope.Open(path)` verifies the parent and holds it until `Dispose`. It never creates the parent folder. On Windows it holds a directory handle and an undeletable `.{name}.{guid:N}.lease` anchor file, so the folder cannot be moved or replaced by a reparse point while the scope is open. On Linux and macOS it holds a directory descriptor. A redirected parent fails with an `IOException` whose `HResult` is `0x8007112B`.

`WriteAsync(bytes, cancellationToken)` writes `.{name}.{guid:N}.tmp` beside the destination, flushes it to disk, checks the parent again, then replaces the destination. It does not check cancellation after the flush. `WriteAsync(bytes, overwrite, cancellationToken)` adds one cancellation check at the commit boundary, and `overwrite: false` publishes only when the destination is absent, failing with an `IOException` otherwise. A failure removes the temporary file. `HasExactDirectoryPath(path)` reports whether a directory exists at exactly that path, without creating a file.

The scope has no callback overload; a caller that needs a pre-publish check cancels through the token. The Windows file uses one banned `File.Move` call for the non-replacing publish, registered in `eng/code-health/seam-owners.json`. Native calls reuse `WindowsStablePathCustody` and `ManagedLifetimeNativePath`; the Unix file declares the libc calls it needs once.

Known limits, all inherited from the NFC code. A missing directory makes `Open` and `HasExactDirectoryPath` throw `IOException`; `HasExactDirectoryPath` returns `false` only for a redirected path. On Linux and macOS a symbolic link in the parent path can raise `UnauthorizedAccessException` instead. Create-only on Linux and macOS uses a hard link, so it fails on a file system without hard links. macOS keeps the NFC `fcntl(F_GETPATH)` and `openat` calls, which are variadic in libc; they are untested on Apple arm64, and `/var` to `/private/var` paths can read as "changed". Core CI runs on Windows only, so the Unix scope is not exercised there.

One internal factory, `AtomicFileWriteScope.OpenPlatform`, picks the Windows or the Unix implementation. The scope and its tests both use it.

Source: NFC `NvtFwCombiner.Infrastructure.Files` (`AtomicFileWriteScope`, `WindowsAtomicFileWriteScope`, `UnixAtomicFileWriteScope`). [`AtomicFileWriteScopeTests`](../../../tests/Nvt.Core.Tests/IO/AtomicFileWriteScopeTests.cs) covers publication, create-only, cancellation, cleanup, sibling names, missing and linked parents and the lease; [`WindowsAtomicFileWriteScopeTests`](../../../tests/Nvt.Core.Tests/IO/WindowsAtomicFileWriteScopeTests.cs) covers the NTSTATUS mapping. NFC step 9 can delete its copy after it adopts Core 0.9.17. The orphan sibling-file parser stays in NFC because Core has no consumer for it.
