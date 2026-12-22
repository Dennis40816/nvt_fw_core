[English](Files.md)

# Files

## 0.9.0 前的不相容變更

`RegularFileGuard.ReadUnixIdentity` 在 0.9.0 前改為 internal。0.9.13 起重新公開，讓主機比對 Unix 檔案 identity。
檔案准入請使用公開的 `RequirePath` 與 `RequireOpenHandle`。
Core 透過既有的內部測試可見性保留 Unix identity 測試。

`BoundedReadResult.Sha256` 現為 `byte[]?`。
位置建構函式的雜湊參數與 `Deconstruct` 的雜湊輸出也採用相同註記。
未初始化的預設值包含零長度、null 雜湊與 null 內容。
成功讀取在兩種擷取模式下仍提供完整 SHA-256 雜湊。
轉換或使用已儲存結果前，請先檢查雜湊：

```csharp
if (result.Sha256 is not { } hash)
{
    throw new InvalidOperationException("The read result is uninitialized.");
}
string digest = Convert.ToHexString(hash).ToLowerInvariant();
```

缺少的雜湊只會出現在未初始化的預設結果，成功讀取不會回傳它。Launcher 將缺少的雜湊視為不符：套件驗證回傳 `PackageMismatch`，執行檔測量與已安裝 launcher 檢查回傳 `Tampered`。
通過驗證的內容識別位元組維持不變。

Frozen parent baseline: NFC (`nvt_fw_combiner`), ref `origin/1.2.x`, full commit `60e3f28e9c9f9926097e642e22e59d2a92ebc00e`. Extracted source paths:

- `src/NvtFwCombiner.Infrastructure/Files/FileSystemPathGuard.cs` (complete file; renamed `RootedPathGuard`)
- `src/NvtFwCombiner.Infrastructure/Files/RegularFileGuard.cs` (complete file)
- `src/NvtFwCombiner.Infrastructure/Files/FileContentSnapshotInspector.cs` (lines 37-80: path opening; lines 86-181: existing stream read)
- `src/NvtFwCombiner.Application/Ports/ISelectedFileContentInspector.cs` (lines 26-106: existing result, mode, change-kind, and exception contracts)
- `tests/NvtFwCombiner.Infrastructure.Tests/Files/FileSystemPathGuardTests.cs` (all four methods and eight relative-path cases)
- `tests/NvtFwCombiner.Infrastructure.Tests/Files/FileContentSnapshotInspectorTests.cs` (the five file-inspection tests mapped below)
- `tests/NvtFwCombiner.Infrastructure.Tests/Files/FileContentSnapshotInspectorTests.BoundedIdentity.cs` (stream tests plus complete-file hashes and path validation/cancellation slices)
- `tests/NvtFwCombiner.TestSupport/TempWorkspace.cs` (unique workspace, byte writing, and bounded Windows disposal slices)
- `tests/NvtFwCombiner.TestSupport/RepositoryPaths.cs` (`NormalizeRelativePath` only)

- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/WindowsStablePathCustody.cs` (held identity, closed-tree capture, cloning, explicit limits and native issue mapping; product defaults replaced by required parameters)
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/WindowsStablePathCustody.Native.cs` (complete no-follow relative opens, identity, duplication, deletion and native rename primitives)
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/WindowsStablePathCustody.Promotion.cs` (complete held capture, promotion transition, exact snapshots, deletion and missing-child observations)
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/WindowsStableRelativeWriteTree.cs` (complete relative write, reservation, native promotion and exact cleanup mechanism; directory names and strict path admission supplied by the caller)
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedPathSafety.cs` (`PathComparer` only; product policy and repository helpers remain in NFC)
- `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/WindowsStablePathCustodyTests.cs` (generic custody assertions)
- `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/FileSystemManagedVersionRepositoryTests.WriteCustody.cs` (relative-write, promotion and cleanup assertions; repository and product assertions remain in NFC)

<!-- Copyright (c) 2026 Dennis Liu. All rights reserved. -->

`Nvt.Core.Files` 解析根目錄路徑、拒絕非一般檔案、依明確位元組上限開啟檔案，並以既有有界 SHA-256 串流讀取器讀取完整內容。串流迴圈、尾端位元組探測及最終長度/位置檢查未變。產品提示與模型留在 NFC。

## 公開 API

```csharp
public enum FileCaptureMode { IdentityOnly, CaptureBytes }
public enum FileChangeKind { Unspecified, ShortRead, Growth, Shrinkage, PositionChanged }
public sealed class FileSizeLimitExceededException : Exception
public sealed class FileChangedDuringReadException : IOException
public readonly record struct BoundedReadResult(long Length, byte[]? Sha256, byte[]? Bytes);
public static ValueTask<BoundedReadResult> BoundedFileReader.ReadAndHashAsync(
    Stream stream, long observedLength, FileCaptureMode mode, CancellationToken cancellationToken);
public static ValueTask<BoundedReadResult> BoundedFileReader.ReadFileAsync(
    string path, IReadOnlyList<string>? allowedRoots, long maximumBytes,
    FileCaptureMode mode, CancellationToken cancellationToken);
public static class RootedPathGuard
{
    public static string ResolveRoot(string rootDirectory);
    public static string ResolveExistingRoot(string rootDirectory);
    public static string ResolveExistingFileUnderRoots(string path, IReadOnlyList<string> allowedRoots);
    public static string ResolveFileUnderRoots(string path, IReadOnlyList<string> allowedRoots, bool mustExist);
    public static string ResolveExistingRelativeFileUnderRoot(string relativePath, string rootDirectory);
    public static string ResolveFileNameUnderRoot(string fileName, string rootDirectory);
    public static bool IsUnderRoot(string fullPath, string root);
}
public static partial class RegularFileGuard
{
    public static void RequirePath(string path);
    public static void RequireOpenHandle(Microsoft.Win32.SafeHandles.SafeFileHandle handle, string displayPath);
    public static (long Device, long Inode)? ReadUnixIdentity(string path);
}
public readonly record struct WindowsStablePathIdentity(
    ulong VolumeSerialNumber, ulong FileIdLow, ulong FileIdHigh);
public static class WindowsFileHandles
{
    public static SafeFileHandle OpenIdentityHandle(string path, out int nativeError);
    public static bool TryGetIdentity(
        SafeFileHandle handle, out WindowsStablePathIdentity identity, out int nativeError);
    public static bool TryGetAttributes(
        SafeFileHandle handle, out FileAttributes attributes, out int nativeError);
    public static int CreateRelative(
        SafeFileHandle parent, string name, uint desiredAccess, uint shareAccess,
        uint createOptions, uint createDisposition, out SafeFileHandle handle);
}
public sealed class WindowsFileLease : IDisposable
{
    public static WindowsFileLease? TryAcquire(string absolutePath);
    public FileStream Stream { get; }
    public void Dispose();
}
```

`FileSizeLimitExceededException` 提供 `(long observedBytes, long maximumBytes)` 與 `(long observedBytes, long maximumBytes, bool isCaptureStorageLimit)` 建構式，並公開唯讀屬性 `ObservedBytes`、`MaximumBytes`、`IsCaptureStorageLimit`。兩個參數的建構式將旗標設為 `false`。所有建構式都先檢查觀測長度不可為負值，再檢查上限必須大於零。

`FileChangedDuringReadException` 提供 `(FileChangeKind changeKind = FileChangeKind.Unspecified)` 建構式，以及唯讀屬性 `ChangeKind`。

既有 Core 讀取例外使用一般檔案措辭。NFC 採用轉接器保留原選取檔案例外型別、訊息及模式映射。

## 使用方式與所有權

呼叫端應提供位於內容起點的可讀串流，以及呼叫前量得的完整長度。主應用程式負責管理與釋放串流；讀取器不會重設位置或關閉串流。串流入口使用呼叫端持有的串流；下述路徑入口自行開啟及釋放串流，並檢查呼叫端明確提供的大小上限。

```csharp
BoundedReadResult result = await BoundedFileReader.ReadAndHashAsync(
        stream, observedLength, FileCaptureMode.IdentityOnly, cancellationToken)
    .ConfigureAwait(false);
```

`Length` 等於傳入的觀測長度。`Sha256` 包含 32 個原始雜湊位元組。`IdentityOnly` 回傳的 `Bytes` 為 `null`；`CaptureBytes` 回傳與雜湊內容一致的位元組陣列，空內容則回傳空陣列。回傳的陣列可修改，並由呼叫端持有。雜湊描述實際讀到的位元組；長度與位置檢查無法偵測所有長度不變的內容修改。

## 讀取規則

1. 依序檢查串流不可為空、長度不可為負值，以及模式必須是已定義值。接著檢查取消要求，最後檢查擷取儲存上限。未定義模式會拋出參數名稱為 `mode` 的 `ArgumentOutOfRangeException`。
2. 當模式是 `CaptureBytes` 且觀測長度超過 `Array.MaxLength` 時，在讀取前拒絕請求。僅計算識別資訊的模式使用長整數計數器，不受此擷取儲存上限限制。
3. 建立增量 SHA-256 雜湊與 64 KiB 緩衝區。擷取模式配置 `new byte[checked((int)observedLength)]`，並直接讀入該陣列；僅計算識別資訊的模式重複使用緩衝區。
4. 在讀完觀測長度前，每次要求最多 64 KiB，且不超過剩餘長度。每次讀取前後都檢查取消要求。部分正數讀取會繼續累積；讀到零個位元組則以 `ShortRead` 拒絕。
5. 檢查取消要求，最多讀取一個尾端位元組，再次檢查取消要求。若讀到尾端內容，則以 `Growth` 拒絕。
6. 對可搜尋串流，先比較最終長度：較小為 `Shrinkage`，較大為 `Growth`。接著要求最終位置等於觀測長度，否則為 `PositionChanged`。對不可搜尋串流，絕不存取 `Length` 或 `Position`。
7. 所有檢查通過後才回傳結果。讀取器中的所有 await 都使用 `ConfigureAwait(false)`。取消要求仍以 `OperationCanceledException` 傳遞；失敗時不回傳部分雜湊或擷取位元組。

## 例外訊息

- 呼叫端上限：`File length {observedBytes} exceeds the resolved maximum {maximumBytes} bytes.`
- 擷取儲存上限：`File length {observedBytes} exceeds the capture storage limit {maximumBytes} bytes.`
- 串流變更：`File length changed during complete-content read.`

## 測試

`BoundedFileReaderStreamTests` 包含 26 個公開測試方法，共 50 個測試案例，全部使用合成資料。內部輔助類別 `GeneratedReadStream` 按需產生 `0xA5` 位元組，記錄讀取請求、支援部分讀取，並可模擬長度、位置與取消狀態的變化，不需儲存大型內容。

長整數計數器測試分別讀取 2,147,483,665 與 4,294,967,313 個產生的位元組，並比對固定 SHA-256 值。這些案例可能各需數秒。其他測試以 `(byte)(index % 251)` 產生 0 與 131,089 個位元組，驗證兩種模式的結果與 `SHA256.HashData` 一致。

### 測試對照

| 原串流測試 | Core 串流測試 |
| --- | --- |
| `HashExactLengthAsyncRejectsGrowthWithOneByteProbe` | `ReadAndHashAsyncRejectsGrowthWithOneByteProbe` |
| `HashExactLengthAsyncRejectsShortReadAsContentChange` | `ReadAndHashAsyncRejectsShortReadAsContentChange` |
| `HashExactLengthAsyncPropagatesCancellation` | `ReadAndHashAsyncPropagatesCancellationForCancelledToken` |
| `HashExactLengthAsyncAccumulatesPartialReadsAcrossBufferBoundary` | `ReadAndHashAsyncAccumulatesPartialReadsAcrossBufferBoundary` |
| `ReadAndHashExactLengthAsyncUsesLongCountersWithoutPayload` | `ReadAndHashAsyncUsesLongCountersWithoutPayload` |
| `ReadAndHashExactLengthAsyncRejectsUnrepresentableCaptureBeforeReading` | `ReadAndHashAsyncRejectsUnrepresentableCaptureBeforeReading` |
| `ReadAndHashExactLengthAsyncCapturesPartialReads` | `ReadAndHashAsyncCapturesPartialReads` |
| `ReadAndHashExactLengthAsyncRejectsFinalPositionChange` | `ReadAndHashAsyncRejectsFinalPositionChange` |
| `ReadAndHashExactLengthAsyncSupportsNonSeekableStream` | `ReadAndHashAsyncSupportsNonSeekableStream` |
| `ReadAndHashExactLengthAsyncRejectsGrowthDuringRead` | `ReadAndHashAsyncRejectsGrowthDuringRead` |
| `ReadAndHashExactLengthAsyncRejectsShortReadDuringRead` | `ReadAndHashAsyncRejectsShortReadDuringRead` |
| `ReadAndHashExactLengthAsyncRejectsFinalLengthChange` | `ReadAndHashAsyncRejectsFinalLengthChange` |
| `InspectionRejectsInvalidPayloadModeBeforeReading`（僅串流部分） | `ReadAndHashAsyncRejectsInvalidModeBeforeReading` |
| `InspectionPropagatesCancellationBeforeOpeningOrReading`（僅串流部分） | `ReadAndHashAsyncPropagatesCancellationBeforeReading` |
| `ReadAndHashExactLengthAsyncPropagatesCancellationMidRead` | `ReadAndHashAsyncPropagatesCancellationMidRead` |

新增測試方法：

- `ReadAndHashAsyncHashesCompleteStreamWithExplicitPayloadMode`
- `ReadAndHashAsyncRejectsNullStream`
- `ReadAndHashAsyncRejectsNegativeObservedLength`
- `ReadAndHashAsyncValidatesArgumentsBeforeCancellation`
- `FileSizeLimitExceededExceptionRejectsInvalidLengths`
- `FileSizeLimitExceededExceptionReportsCallerLimit`
- `FileSizeLimitExceededExceptionReportsExplicitLimit`
- `FileChangedDuringReadExceptionDefaultsToUnspecified`
- `FileChangedDuringReadExceptionExposesChangeKind`

## 根目錄與一般檔案契約

`ResolveRoot` 會建立缺少的目錄；`ResolveExistingRoot` 要求目錄已存在。兩者皆拒絕既有祖先目錄中的重新解析點，並回傳帶尾端目錄分隔符的路徑。Windows 使用 `OrdinalIgnoreCase`，其他平台使用 `Ordinal`。包含關係以尾端分隔符為界，因此名稱有相同前綴的相鄰目錄不屬於根目錄；根目錄本身也不算根目錄之下的檔案。

`ResolveFileUnderRoots` 先驗證路徑，再驗證根目錄清單；正規化路徑後，先檢查包含關係，再檢查是否存在。既有檔案必須通過重新解析點與一般檔案檢查。若目標不存在，`mustExist` 會先拋出 `FileNotFoundException`，然後才可能檢查目錄目標或父目錄。新目標必須有既有父目錄，且祖先不可為連結。空根目錄清單會拋出 `InvalidOperationException`。

`ResolveExistingRelativeFileUnderRoot` 先驗證相對路徑與根目錄參數，再拒絕完整限定路徑、反斜線、冒號、NUL，以及空白段落、目前目錄段落或父目錄段落，然後解析既有根目錄。接著依序檢查包含關係、存在性、重新解析點及一般檔案狀態。`ResolveFileNameUnderRoot` 只接受單純檔名，不會建立或要求根目錄及目標存在。這些凍結的一般防護沒有 512 字元路徑上限；更嚴格的產品或套件路徑政策留在 NFC。

`RegularFileGuard.RequirePath` 保留 Windows 裝置、目錄與重新解析點屬性遮罩，以及 Unix `lstat` 的一般檔案遮罩。`RequireOpenHandle` 依序驗證控制代碼、顯示路徑、無效或已關閉狀態，再使用 Windows `GetFileType` 或 Unix `fstat`。`ReadUnixIdentity` 是公開的非 Windows helper，透過 `stat` 跟隨連結，成功時回傳裝置及 inode，原生錯誤 2（`ENOENT`）與 20（`ENOTDIR`）回傳 null，其他原生錯誤維持例外。完整 `UnixFileStatus` 配置未變。

只改名下列防護訊息；其他訊息、例外型別、判斷式與順序保持凍結版本：

- `File paths must be relative and use forward slashes.`
- `File paths cannot contain empty, current, or parent segments.`
- `Relative file was not found.`
- `File '{displayPath}' has no valid open handle.`
- `File '{path}' must be a regular filesystem file.`
- `Could not inspect file '{path}' (native error {n}).`

`Could not inspect local file '{path}' (native error {n}).` 保持不變。相對路徑例外的參數名稱為 `relativePath`。

## 路徑讀取

呼叫端明確提供大於零且包含邊界的 `maximumBytes`。NFC 凍結的固定工作流程硬上限為 **100,000,000 位元組**，原測試以 100,000,001 位元組的稀疏檔案驗證拒絕；Core 不決定或放寬產品上限。固定機制界線仍為 64 KiB 緩衝區、一個尾端探測位元組，以及擷取儲存的 `Array.MaxLength`。`IdentityOnly` 不受陣列儲存上限限制。

`ReadFileAsync` 依序檢查正數上限、有效模式、取消要求、`Path.GetFullPath(path)` 及根目錄檔案解析。非 null 根目錄清單由呼叫端先以 `ResolveExistingRoot` 解析一次；讀取器直接使用，不會再次驗證每個根目錄的存在性。凍結的包含關係輔助函式仍會以 `Path.GetFullPath` 正規化根目錄字串。清單為 null 時，以檔案的既有父目錄作為唯一根目錄。

開啟設定為 `Open`、`Read`、`FileShare.Read`、`Asynchronous | SequentialScan` 及 64 KiB 緩衝區。讀取器以 `await using` 持有並釋放串流，量得長度後，超過呼叫端上限則拋出 `FileSizeLimitExceededException`，否則以 `ConfigureAwait(false)` 委派至未變的 `ReadAndHashAsync`。

這些是開啟前的根目錄檢查，不是持續持有的檔案系統 custody。它們無法消除路徑替換競爭，也無法偵測單次讀取期間所有長度不變的改寫。`ReadFileAsyncDetectsSameSizeMutation` 驗證兩次完整讀取之間完成的改寫。下節所述 Files Windows custody 提供更強的保證。

## 路徑測試對照與邊界

以下保留全部四個凍結路徑測試方法及八個 theory 案例。`Tests.cs` 代表 `tests/NvtFwCombiner.Infrastructure.Tests/Files/FileContentSnapshotInspectorTests.cs`，`BoundedIdentity.cs` 代表其 `.BoundedIdentity.cs` 同伴檔案。檔案測試位於 `BoundedFileReaderPathTests`。只移除產品提示欄位斷言，保留兩種模式、原始斷言與門檻。

| 凍結來源測試 | Core 測試 |
| --- | --- |
| `FileSystemPathGuardTests.ResolveExistingManifestFileUnderRootReturnsConfinedFile` | `RootedPathGuardTests.ResolveExistingRelativeFileUnderRootReturnsConfinedFile` |
| `FileSystemPathGuardTests.ResolveExistingManifestFileUnderRootRejectsPathSyntax` (all eight cases) | `RootedPathGuardTests.ResolveExistingRelativeFileUnderRootRejectsPathSyntax` |
| `FileSystemPathGuardTests.ResolveExistingManifestFileUnderRootRequiresFile` | `RootedPathGuardTests.ResolveExistingRelativeFileUnderRootRequiresFile` |
| `FileSystemPathGuardTests.ResolveExistingManifestFileUnderRootRequiresDirectoryRoot` | `RootedPathGuardTests.ResolveExistingRelativeFileUnderRootRequiresDirectoryRoot` |
| `Tests.cs:13 InspectAsyncReturnsContentAuthoritativeStampAndNonAuthoritativeHints` | `ReadFileAsyncReturnsLengthHashAndBytes` |
| `Tests.cs:34 InspectAsyncRejectsFileAboveResolvedMaximum` | `ReadFileAsyncRejectsFileAboveResolvedMaximum` |
| `Tests.cs:55 InspectAsyncRejectsHundredMegabyteOverflowBeforeMaterialization` | `ReadFileAsyncRejectsHundredMegabyteOverflowBeforeMaterialization` |
| `Tests.cs:123 InspectAsyncDetectsSameSizeMutation` | `ReadFileAsyncDetectsSameSizeMutation` |
| `Tests.cs:163 InspectAsyncRejectsPathOutsideAllowedRoot` | `ReadFileAsyncRejectsPathOutsideAllowedRoot` |
| `BoundedIdentity.cs:15 InspectAsyncHashesCompleteFileWithExplicitPayloadMode` | `ReadFileAsyncHashesCompleteFileWithExplicitPayloadMode` |
| `BoundedIdentity.cs:247 InspectionRejectsInvalidPayloadModeBeforeReading` (path half) | `ReadFileAsyncRejectsInvalidModeBeforeAccessingPath` |
| `BoundedIdentity.cs:271 InspectionPropagatesCancellationBeforeOpeningOrReading` (path half) | `ReadFileAsyncPropagatesCancellationBeforeAccessingPath` |

新增測試共 55 個公開方法、111 個案例：`RootedPathGuardTests` 為 20/42、`RegularFileGuardTests` 為 16/21、`BoundedFileReaderPathTests` 為 17/42、`BoundedFileReaderStorageBoundaryTests` 為 2/6。原有串流套件新增預設結果與空讀取識別測試，現為 26 方法、50 案例。所有資料皆為合成資料；Files 自有 `TestWorkspace` 使用系統暫存目錄，保留原 Windows 有界刪除重試（總計 450 ms，每次等待最多 50 ms）。

涵蓋建立與缺少根目錄、外部及相同前綴相鄰路徑、第二根目錄、新檔及缺少父目錄、既有目錄目標、必要檔案不存在、空/null 根目錄及空白參數、單純檔名及所有原始相對路徑語法、檔案連結及連結父目錄/根目錄、Windows 大小寫折疊及其他平台大小寫敏感、一般/目錄/不存在路徑、有效/null/無效/已關閉控制代碼、真實 Windows/Unix pipe 控制代碼，以及 Unix identity 相等與不存在時回傳 null。順序驗證使用確定的無效參數、預先取消的 token 及依序完成的改寫。

| 邊界 | 新增覆蓋 |
| --- | --- |
| 正數呼叫端上限 | 0、-1、`long.MinValue` 在模式/取消/路徑前被拒絕；最小正數上限 1 接受長度 0、1，拒絕 2 |
| NFC 明確的 100,000,000 位元組上限 | 兩種模式皆測 99,999,999、100,000,000、100,000,001，另保留原稀疏擷取拒絕案例 |
| 固定 64 KiB 緩衝區 | 兩種模式完整讀取 65,535、65,536、65,537 位元組 |
| 固定 `Array.MaxLength` 擷取上限 | 少一、精確及多一；多一在讀取前拒絕，三種長度皆另測取消優先於配置 |
| 原完整檔案雜湊案例 | 長度 0、131,089；保留原 `long.MaxValue` 上限 |

接近 `Array.MaxLength` 的成功擷取測試每次配置約 2 GiB，預設明確略過。專用 64 位元主機需設定 `NVT_CORE_TEST_LARGE_CAPTURE=1`，且執行階段可用記憶體至少約 6 GiB，才會執行少一與精確邊界案例。結果需分開記錄，略過配置證據不算通過。作業系統拒絕建立符號連結時明確略過；平台專屬案例在另一平台明確略過。不可用案例不會提早返回而算通過。

## 所有權與採用

Files 擁有根目錄解析、一般檔案防護、唯一的完整內容雜湊迴圈及 held Windows custody。NFC 保留 `ProtectedPathGuard`、`LocalFileIdentity`、強化輸出寫入器、產品上限及套件路徑政策、stamp、選取檔案模型、顯示提示、schema、信任及發行權限。

NFC 以自己的獨立 PR 採用本模組。該 PR 在建置時透過 `core-packages.json` 下載已驗證且具版本的 nupkg，並使用精確 `[x]` 版本、鎖定相依與來源映射。清單記錄每個套件的 Release 標籤與 SHA-256。共用參照與鎖定檔由 NFC 內的負責者管理。只有呼叫端已使用 Core、保留 NFC 模式與例外映射、全部 40 路徑與 12 檔案案例通過，且必要產品輸出與像素證據通過後，才刪除搬移的 NFC 一般機制。Core 測試不能單獨證明 NFC 產品或像素相等。



## 離線驗證

在方案根目錄設定 `AVALONIA_TELEMETRY_OPTOUT=1` 後執行：

```text
dotnet build Nvt.Core.sln --no-restore
dotnet test Nvt.Core.sln --no-build --filter "FullyQualifiedName~Nvt.Core.Tests.Files"
dotnet test Nvt.Core.sln --no-build
```
## Windows held custody

`WindowsSetupPathCustody` 共用唯讀 staging child 觀察的開啟流程，`WindowsStablePathCustody` 共用兩次 probe 的精確缺席觀察，並保留各項目類型的原生開啟旗標與存取權限。

`Nvt.Core.Files.Windows` 擁有唯一的 internal Windows 原生路徑、promotion 與相對寫入樹實作。這些型別供 Core 內部協作使用。公開的 Windows 介面是 `WindowsFileLease`（見下節）、`WindowsFileHandles` 與 `WindowsStablePathIdentity`：`OpenIdentityHandle` 以零存取權與完整共用開啟路徑，`TryGetIdentity` 與 `TryGetAttributes` 讀取借用的控制代碼並回傳 Win32 錯誤，`CreateRelative` 在目錄控制代碼下開啟一個子項目並回傳原始 NTSTATUS。`CreateRelative` 的四個旗標值原樣傳給 `NtCreateFile`，名稱不是單一路徑元件時回傳 `STATUS_OBJECT_NAME_INVALID` 與無效的控制代碼。這些成員只支援 Windows，其他平台的原生呼叫會擲出例外。`ReadUnixIdentity` 是對應的非 Windows 版本，在 Windows 上會擲出例外。每個方法都轉呼叫 stable custody 實作。`WindowsStablePathCustodyNativeTests` 涵蓋這些轉呼叫。原生結構、建構式、snapshot 及確定性測試 hook 均維持 internal。

不可變樹必須使用以下介面：

```csharp
internal static WindowsStableCustodyResult TryAcquireImmutableTree(
    string absoluteRoot, WindowsStableTreeLimits limits,
    CancellationToken cancellationToken,
    Action<WindowsStableCustodyStage>? testHook = null);
```

`WindowsStableTreeLimits(maximumFiles, maximumDirectories, maximumBytes)` 依檔案、目錄、位元組順序要求正值。取得 custody 時也拒絕 default limits struct。reservation 數量可以為零，但不可為負值。`ForInstalledVersion(maximumFiles, maximumDirectories, maximumExpandedBytes, maximumAdmissionBytes)` 依此順序檢查每個正值，並以 checked 算術相加展開量與 admission allowance。不提供套件專屬預設值。

| Reservation | 凍結 NFC 值 | 呼叫端提供的合約 |
| --- | ---: | --- |
| 檔案 | 4,097 | `MaximumFiles` |
| 子目錄，不含 held root | 4,096 | `MaximumDirectories` |
| 展開 payload 位元組 | 536,870,912 | `maximumExpandedBytes` |
| Admission allowance 位元組 | 4,096 | `maximumAdmissionBytes` |
| 已安裝總位元組 | 536,875,008 | 展開量與 admission 的 checked 加總；`MaximumBytes` |
| 相對路徑字元 | 512 | `maximumRelativePathCharacters` 與必要的嚴格 NFC admission |

Core 不會自行擴大上限。admission allowance 保留整棵樹的總空間；admission 文件解析及個別讀取上限由安裝 consumer 負責。剩餘位元組預算先減後加。子項目列舉 allowance 保留 checked 算術及多一項的 overflow sentinel。

取得 custody 會正規化本機 fixed-volume 絕對路徑，拒絕相對、UNC、device、extended 與 alternate-stream authority。開啟 volume 與每個祖先時不跟隨 reparse point，再相對於保留的 parent handle 開啟子項目。祖先拒絕刪除；不可變樹的檔案及目錄拒絕寫入與刪除。每個項目都檢查預期型別與 reparse 屬性。完整封閉 topology 以 ordinal 排序名稱捕捉兩次；最終驗證逐一比對 held volume/file identity 與每個目錄的精確子項目清單。即使原內容仍被鎖定，新增子項目也會使 proof 失效。路徑及 held identity 缺一不可；正規化本身不提供 custody。

`TryAcquireFile`、`TryAcquireWritableParent`、`TryAcquirePromotableTree` 與 delete-capable 方法保留不同 sharing 合約。缺少子項目的證據須在同一 held parent 下觀察兩次，不能把無法存取的祖先或建立競態視為缺少。`TryClone` 複製現有 handle，不重新依路徑取得；sharing 不變，每份複本有獨立所有權。取得失敗、取消、中斷 clone 與 hook 故障均釋放部分所有權。借用的 held root 仍屬呼叫端。

`OpenReadOnlyFile` 將複製的 handle 交給呼叫端擁有的串流，固定串流緩衝區為 4,096 位元組。完整讀取使用 `BoundedFileReader.ReadAndHashAsync`，保留其 65,536 位元組緩衝區、尾端一位元組 probe 與最後長度／位置檢查；custody 不新增私有雜湊迴圈。

### 唯讀檔案租約

`WindowsFileLease.TryAcquire(absolutePath)` 包住 `TryAcquireFile`。主機在另一個程序讀檔期間要保持檔案不變時使用。

```csharp
using WindowsFileLease? lease = WindowsFileLease.TryAcquire(scriptPath);
if (lease is null)
{
    return false;
}
// 讀取 lease.Stream，並保留租約直到子程序結束。
```

- 路徑必須是本機固定磁碟上的完整絕對路徑。UNC 與裝置路徑、磁碟根目錄、alternate data stream、資料夾與不存在的檔案都會拒絕。
- 每一層開啟時都不跟隨連結。任何一層是連結或其他 reparse point 都會拒絕。
- 釋放前，檔案不可寫入、刪除或改名，上層資料夾不可刪除或改名。這些資料夾裡的其他檔案仍可寫入。
- 回傳租約前，會再以路徑核對每一層持有的識別。
- 上述任一拒絕情況 `TryAcquire` 都回傳 null，包含其他控制代碼仍可寫入的檔案。它不說明原因。無法用持有的控制代碼建立 stream 時會丟出 `IOException`，此時不留下任何鎖定。Windows 以外的平台一律回傳 null。
- `Stream` 由租約擁有。只釋放 stream 不會解除鎖定，要釋放租約。重複釋放沒有影響。

此租約的凍結來源：NFC `origin/1.3.0`，commit `1599130b6d8569dd431628788a24fcfbe33c221a`，`src/NvtFwCombiner.Infrastructure/ExternalTools/StagedArtifactFileLease.cs` 的 `OpenWindowsFile`，以及 `src/NvtFwCombiner.Platform/Files/WindowsNoFollowPath*.cs`。路徑限制、存取與共用旗標、識別核對都相同。已知差異：stream 讀取的是持有控制代碼的複本，所以只釋放 stream 時檔案仍保持鎖定；開啟路徑期間的 I/O 或存取例外改為回傳 null，不再往外丟；NFC 的測試 hook 是 internal。`WindowsFileLeaseTests` 的 `RejectsFileSwappedForLinkDuringAcquisition` 與 `LocksFileAndAncestorsUntilDisposed` 移植自 `StagedArtifactFileLeaseTests` 的兩個 NFC 案例。

### Promotion 與相對寫入合約

`WindowsStableRelativeWriteRoot.TryAcquire(root, out writeRoot)` 持有可寫 root 及其祖先。`FromHeldDirectory(root, heldRoot)` 以複製 handle 借用既有目錄身分，兩者均不自行建立 installation root。

```csharp
internal WindowsStableCustodyIssue TryCreateVersionTree(
    string versionName, string stagingDirectoryName, string versionsDirectoryName,
    WindowsStableTreeReservation reservation, int maximumRelativePathCharacters,
    Func<string, bool> isSafeRelativePayloadPath,
    Action<string>? afterDirectoryCreated,
    out WindowsStableRelativeWriteTree? tree);
```

呼叫端必須提供兩個目錄名稱、精確檔案／目錄／位元組 reservation、正值路徑上限及嚴格產品路徑 callback。單純目錄名稱解析使用 `RootedPathGuard`；更強的寫入 custody 仍由 held native parent 提供。NFC 保留受保護的 `ManagedRelativePathRules` 並提供更嚴格的 callback，沒有接受所有輸入的預設或 fallback。

`CreateFile` 相對於保留的 no-follow parent 建立每個目錄及 leaf，使用 create-new 語意並持有原始 handle。巢狀 junction 競態會失敗，不能將寫入導向樹外。`PrepareForPromotion` 檢查精確檔案與目錄數、先減後加的實際位元組、兩次精確 topology，再記錄 owned identity snapshot 並釋放 descendant handle。`Promote` 在 held destination parent 下執行原生 same-volume 相對 rename，禁止 replacement，不以一般依路徑 move 取代。

`CapturePromotedImmutableTree` 捕捉相同 held root 並逐一比對 snapshot identity。`TryTransitionPromotedTreeToImmutableCustody` 以 read bridge 保留同一身分，將 delete-capable promotion custody 轉換為 immutable custody。rename 結構保留 32-bit 與 64-bit layout，filename offset 分別為 12 與 20。`Cleanup` 與 `RollbackPromotionAndCleanup` 只移除 owned identity；foreign child 或被替換的 descendant 會保留並回傳 `Changed`。重用的 staging 名稱不會被當成 promoted tree。cleanup 具冪等性，取消不能免除精確 rollback 責任。 `TryDeleteHeldEntry` 另接受一個可省略的 internal 測試 callback，在最後的身分核對之後、設定 delete disposition 之前執行；Launcher recovery 測試使用它，未設定時行為不變。

write tree 只儲存一個封閉的生命週期 phase：`Writing`、`Prepared`、`Promoted`、`CleanedUp` 或 `Disposed`。owned snapshot 屬於 `Prepared` 與 `Promoted`；快取的 cleanup 結果屬於 `CleanedUp`。準備成功時由 `Writing` 轉為 `Prepared`，promotion 成功時由 `Prepared` 轉為 `Promoted`；準備或 promotion 失敗時維持原 phase。cleanup（含 rollback）將仍持有樹的 phase 轉為 `CleanedUp`，重複 cleanup 回傳快取結果。Dispose 先清理 `Writing` 或 `Prepared` 的樹，再進入 `Disposed`；對 `Promoted` 只釋放 handle，不刪除樹；對 `CleanedUp` 釋放 parent handle。重複 Dispose 不產生副作用。有效呼叫順序的原生呼叫次序、reservation 檢查、結果值與既有 IO 錯誤訊息均不變。

| 成員 | 允許的 phase |
| --- | --- |
| `StagingPath` | 除 `Disposed` 外的所有 phase |
| `CreateFile`、`PrepareForPromotion` | `Writing` |
| `Promote` | `Prepared` |
| `CapturePromotedImmutableTree` | `Promoted` |
| `Cleanup`、`RollbackPromotionAndCleanup` | `Writing`、`Prepared`、`Promoted`、`CleanedUp` |
| `Dispose` | 所有 phase；在 `Disposed` 具冪等性 |

所有操作均先檢查 phase，才存取 handle 或呼叫 callback。尚未 Dispose 但 phase 不符時，擲出 `InvalidOperationException`，訊息指出目前 phase 與嘗試的操作。Dispose 後除 `Dispose` 外的所有成員均擲出 `ObjectDisposedException`，包含 `StagingPath` 與兩個 cleanup 方法。

### Setup custody

`WindowsSetupPathCustody` 為 internal，供 Launcher 首次安裝的 setup 使用（見 [Launcher](Launcher.zh-TW.md)）。
它持有一個可寫入的 parent、一個 staging container 與一個可 promote 的 child。
所有原生操作都使用上述的 stable custody primitive。
它不解讀 Launcher 的 marker。兩個 staging-child 觀察方法在 private `ObserveEmptyDirectory` 步驟共用目錄枚舉與 I/O 例外映射。

- `ObserveEntry` 回報 parent 的某個直接子項目的狀態，不跟隨連結。
- `CreateMarker` 與 `CreateStaging` 建立 marker 檔與 staging child。`Promote` 將 staging child 移到最終名稱，且不會取代既有項目。
- `ProbeWriteAccess(string prefix, out bool residue)` 在持有的父目錄中建立探測檔。Launcher 從 `ManagedSetupLayout` 取得檔名前綴。前綴後接 32 位十六進位 GUID 和 `.tmp`。探測程序寫入一個位元組並同步到磁碟。檔案設為關閉時刪除。關閉後，方法會回報檔案是否仍存在。
- `ObserveEmptyStagingChild` 與 `DeleteObservedEmptyStagingChild` 只處理 staging child 之下一個直接、空的子項目。刪除呼叫需要觀察時取得的 identity。identity 改變時回傳 `ChangedOrUnsafe`，且不刪除任何東西。
- `ObserveOwnedStagingDeletion` 只觀察已在等待中的刪除，不會再發出另一次刪除。
- 每個清理方法在回傳前都會關閉自己開啟的 handle。該次開啟的 internal 狀態 hook 擲出例外時也一樣。

`ManagedSetupCleanupTests` 涵蓋 handle 釋放（`ThrowingStatusHookReleasesTheOpenedDirectoryHandle`）、二十次嘗試的上限（`StagingCleanupStopsAfterTwentyContendedAttempts`）、不再次刪除的觀察（`PendingOwnedDeletionIsObservedAndNotDeletedAgain`）與 identity 改變（`ReplacedStagingChildIsRejectedAsChanged`）。

### Custody 測試對照

來源檔案均位於 `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/`；Core Files 測試位於 `tests/Nvt.Core.Tests/Files/Windows/`。

| 凍結來源案例 | Core 案例 |
| --- | --- |
| `WindowsStablePathCustodyTests:102 ImmutableTreeLocksContentAndDetectsAddedChildUntilDisposed` | `WindowsStablePathCustodyTests` 同名方法 |
| `WindowsStablePathCustodyTests:136 FileCustodyCannotMixAnAncestorReplacementWithTheOriginalLeaf` | `WindowsStablePathCustodyTests` 同名方法 |
| `WindowsStablePathCustodyTests:274 ImmutableTreeRejectsReparseChild` | `WindowsStablePathCustodyTests` 同名方法 |
| `WindowsStablePathCustodyTests:325 ImmutableTreeEnforcesPackageEntryBoundAndReleasesPartialCustody` | `WindowsStablePathCustodyTests` 同名方法，保留 4,098 個實體項目 |
| `WindowsStablePathCustodyTests` 其他通用案例 | 同名方法，含凍結檔案／位元組精確上限、獨立目錄上限、取消、missing-child 競態與長 descendant 身分 |
| `WriteCustody.cs: PreparedTreePromotesWithHeldParentAndDeletesExactFinalTree` | `WindowsStableRelativeWriteTreeTests` 同名方法 |
| `WriteCustody.cs: PromotedTreeCancellationCleansHeldRootAndPreservesForeignStagingReplacement` | `WindowsStableRelativeWriteTreeTests` 同名方法 |
| `WriteCustody.cs: PreparedTreeRejectsAndPreservesSubstitutedDescendant` | `WindowsStableRelativeWriteTreeTests` 同名方法 |
| `WriteCustody.cs: InstallRejectsNestedJunctionRaceWithoutOutsideWriteOrPromotion` | `WindowsStableRelativeWriteTreeEdgesTests.NestedJunctionRaceNeverWritesOutsideAndPreservesForeignResidue` |
| `WriteCustody.cs: InstallBlocksVerifiedFileRewriteAndRejectsLateChildBeforePromotion`、`InstallReportsCleanupIncompleteWhenForeignChildPreventsExactCleanup` | `HeldRewriteIsDeniedAndLateChildPreventsPromotionAndExactCleanup` 保留通用實體斷言 |
| `WriteCustody.cs: InstallPromotionNeverReplacesLateDestination` | `WindowsStableRelativeWriteTreeEdgesTests.PromotionNeverReplacesLateDestination` |

`WindowsStableTreeLimitsTests` 涵蓋各上限零／負值、default struct、精確 NFC reservation 與相鄰值、展開量／admission allowance 輸入及 checked 加總 overflow。`WindowsStablePathCustodyEdgesTests` 使用實際 Windows handle 測試凍結檔案、目錄及 sparse installed-byte 邊界的少一／精確／多一，也涵蓋 linked ancestor、native open 失敗、stage fault、中斷複製及 clone 釋放後 sharing。`WindowsStablePromotionAcquisitionTests` 涵蓋每種 acquisition mode 的 capture 失敗、借用所有權、missing-child observation fault 、每種 mode 的 checked enumeration overflow cleanup、null-root 例外順序，以及 checked 原生 UTF-16 名稱 32,767 字元上限的 32,766／32,767／32,768 邊界。write-tree edge 測試涵蓋 511／512／513 字元、必要 policy、非正值路徑上限、獨立檔案／目錄 reservation 及精確實際位元組 reservation。

fixture 僅含合成位元組，位於唯一的暫存目錄。不支援的作業系統明確略過 native 案例；缺少 link 建立權限時明確略過 link 案例。repository 安裝結果、產品 schema 與發行權限仍由 NFC 提供證據。只有 Core consumer 在採用期間保留相同 held identity、原產品斷言保留原值與輸出，且獨立審查的版本化套件採用符合產品與 UI 相容規則後，NFC 才刪除已搬移的原生 owner。此抽取不授權 Bootstrap 套件 wiring。
