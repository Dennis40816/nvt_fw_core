[English](IO.md) | [中文](IO.zh-TW.md)

# IO：AtomicOutput

[`AtomicOutput.WriteAsync`](../../../src/Nvt.Core/IO/AtomicOutput.cs) 是 NFU 用於一般串流輸出的輔助方法，抽取至 `Nvt.Core.IO`，目標為 `net10.0`，只依賴 BCL。它在目的地目錄寫入暫存檔、完成 flush，再將暫存檔移至目的地並覆寫原檔。**不得用它取代 NFC 強化過的韌體輸出寫入器。** 工具採用屬於另一個任務。

凍結的來源基準：NFU（`nvt-event-buffer-replay`）、`origin/0.2.0`、commit `915d0c1b571a2c4a95c8c6d2d3cc6421079ff99b`。抽取來源：

- `src/Nvt.Replay.Core/AtomicOutput.cs`
- `tests/Nvt.Replay.Tests/ReplaySidecarTests.cs`：`Interrupted_atomic_write_preserves_prior_output_and_removes_temporary_file`

除了 namespace，執行程式碼維持不變；Core 加入版權標頭與 API 文件。既有直接測試移植至 [`AtomicOutputTests`](../../../tests/Nvt.Core.Tests/IO/AtomicOutputTests.cs)，並以合成資料加入二進位與 UTF-8 位元組完全一致、替換時機、取消、寫入／flush／發布失敗、清理、路徑正規化與參數驗證等行為特徵測試。Replay schema、報表寫入器及其整合測試仍留在 NFU。

保留目前行為：即使 token 已取消，delegate 仍會先被呼叫，之後輔助方法才檢查取消；成功時會覆寫目的地。失敗前建立的父目錄會保留。清理會嘗試刪除暫存檔，刪除失敗的例外可能蓋過原始例外。本方法沒有額外的崩潰復原或韌體輸出保證。

既有套件還原完成後，Core 驗證指令：

```powershell
$env:AVALONIA_TELEMETRY_OPTOUT = '1'
dotnet build Nvt.Core.sln --no-restore
dotnet test tests/Nvt.Core.Tests/Nvt.Core.Tests.csproj --no-build
```

NFU 後續改用 Core 時，須在切換前後先以 `--no-restore` 建置，停用 telemetry，並執行以下測試：

```powershell
$env:AVALONIA_TELEMETRY_OPTOUT = '1'
dotnet build tests/Nvt.Replay.Tests/Nvt.Replay.Tests.csproj --no-restore
dotnet test tests/Nvt.Replay.Tests/Nvt.Replay.Tests.csproj --no-build --filter "FullyQualifiedName~ReplaySidecarTests|FullyQualifiedName~CaptureAnalysisTests|FullyQualifiedName~ReadableCommunicationLogWriterTests|FullyQualifiedName~ReplayExportTests"
```

使用同一組凍結的合成文件、報表與繪圖輸入，包含固定的序列化中繼資料。保留基準輸出，改用 Core 後在相同目的地重新產生，比較最終檔案集合及每個 JSON／CSV／JSONL／PNG 的位元組或 SHA-256。保留 NFU 的確定性 heatmap golden hash、取消斷言、原有輸出保護與暫存檔清理檢查；不得更新基準來接受差異。NFU 採用與封裝驗收仍待後續工作。

## WriteAsync 會取代已存在的檔案

`AtomicOutput.WriteAsync` 以 `File.Move(..., overwrite: true)` 發布，路徑上已有的檔案會整份被取代。[`AtomicOutputMoveTests`](../../../tests/Nvt.Core.Tests/IO/AtomicOutputMoveTests.cs) 鎖定這個行為。

## MoveAsync

```csharp
public static Task MoveAsync(string source, string target, CancellationToken cancellationToken = default)
```

[`AtomicOutput.MoveAsync`](../../../src/Nvt.Core/IO/AtomicOutput.cs) 搬移檔案，並取代目標位置上已有的檔案。用於應用程式把草稿存在固定位置，再發布到使用者指定路徑的情況（NFH 的未存專案暫存檔）。

- 在 Unix 上，`MoveAsync` 會建立目標路徑中缺少的上層資料夾，再呼叫原生 `rename`。來源是符號連結時，`rename` 成功會搬移連結本身。權限錯誤（`EACCES`、`EPERM`）會擲出 `UnauthorizedAccessException`。其餘錯誤除了 `EXDEV` 都會擲出 `IOException`。
- Unix 只在收到 `EXDEV` 時才開始複製。暫存檔沿用已開啟來源檔案的讀、寫、執行權限，仍受程序的 umask 限制，並排除特殊權限位元。
- 在 Windows 上，`MoveAsync` 比較路徑的根目錄，不分大小寫。根目錄相同時，先建立目標路徑中缺少的上層資料夾，再一次搬移並取代目標檔案。根目錄不同時，先開啟來源，再建立缺少的目標資料夾。
- `MoveAsync` 在目標旁寫完暫存檔並完成 flush 後，會在來源目錄查找這個暫存檔的唯一檔名。若找得到，即使掛載點回報的裝置號不同，也能確認兩條路徑指向同一目錄。此時會先刪除暫存檔。檔名完全相同就保留原檔，檔名不同則在來源目錄內直接重新命名，包括只變更大小寫的情況。
- 若目錄不同，`MoveAsync` 會以 `WriteAsync` 的方式發布暫存檔，再刪除來源。若 Unix 來源是符號連結，會複製連結所指檔案的內容，最後只刪除連結。發布前失敗或取消時，來源與原有的目標都不變。發布後刪除來源失敗時，例外會傳給呼叫端，目標已完整。
- 來源不存在時擲出 `FileNotFoundException`。來源與目標相同時什麼都不做。路徑為空白時擲出 `ArgumentException`。

### 已知限制

- 複製期間若改寫來源，可能影響複製出的內容。Windows 以 `FileShare.Read` 阻擋寫入與刪除直到發布完成，但若在關閉控制代碼後、刪除來源前替換檔案，新檔仍可能被刪除。
- 若來源符號連結指向目標，發布副本會取代該連結所指的檔案。
- 副本的修改時間會更新。在 Unix 上，umask 可能移除部分權限。
- 遇到少見的錯誤時，例外型別可能與 `File.Move` 不同。
- CI 只在 Windows 執行。測試會模擬 `EXDEV` 和共用目錄，實際的 Unix 掛載與權限仍需在 Unix 上驗證。

## WriteBytesAsync

```csharp
public static Task WriteBytesAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
```

[`AtomicOutput.WriteBytesAsync`](../../../src/Nvt.Core/IO/AtomicOutput.cs) 用於發布 NFC Launcher 狀態檔的位元組。
NFC 在呼叫前驗證狀態路徑。
NFC 在呼叫前完成位元組編碼。
工具採用屬於另一個任務。
不得用此方法取代 NFC 的韌體輸出寫入器。

此方法沿用 `WriteAsync` 的路徑驗證與正規化。
它會建立缺少的父目錄。
它使用與 `WriteAsync` 相同的命名格式與串流參數建立同目錄暫存檔。
寫入位元組後，直接呼叫 `FlushAsync(token)`，中間不檢查取消。
接著呼叫 `Flush(flushToDisk: true)`。
關閉串流後，才檢查取消並移動暫存檔以覆寫目的地。
寫入與 `FlushAsync` 的 await 使用 `ConfigureAwait(false)`，與 NFC 迴圈相同。
暫存檔清理會抑制 `IOException` 與 `UnauthorizedAccessException`。
其他清理例外仍會傳出。
`WriteAsync` 保留 writer 與 `FlushAsync` 之間的取消檢查。
`WriteAsync` 保留擷取原有 context 的 await。
`WriteAsync` 保留清理錯誤可能蓋過原始錯誤的行為。
兩個方法共用一個私有發布引擎。

凍結的 NFC 來源：`Dennis40816/nvt_fw_combiner`、`origin/1.2.x`、commit `60e3f28e9c9f9926097e642e22e59d2a92ebc00e`。
私有方法 `WriteAtomicallyAsync(string destination, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)` 在以下兩個檔案中有相同的實作：

- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/JsonVersionManagerStateStore.cs`
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/JsonLauncherBootstrapStateStore.cs`

[`AtomicOutputWriteBytesTests`](../../../tests/Nvt.Core.Tests/IO/AtomicOutputWriteBytesTests.cs) 包含該凍結迴圈的私有副本。
每個可比較的情境都在兩個全新的資料夾中分別執行來源迴圈與 Core。
測試比較例外型別與訊息、目的地位元組及暫存檔數量。
訊息比較會正規化新資料夾與產生的暫存檔識別碼。
測試只使用合成檔名與位元組。
涵蓋資料大小、覆寫、缺少目錄、取消、flush 失敗、移動失敗與清理失敗。
下一次成功寫入會保留崩潰後遺留的暫存檔。
行為特徵測試保留 `WriteAsync` 的清理錯誤行為。
真正終止子程序的測試，由 NFC 的 launcher 任務 L04 與 L11 以共用測試 probe 進行。

使用已還原的套件驗證：

```powershell
dotnet build Nvt.Core.sln --no-restore
dotnet test Nvt.Core.sln --no-build
```

## TextExportWriter

`TextExportWriter.WriteAsync(path, text, includeBom, cancellationToken)` 以 UTF-8 編碼，僅在要求時加上 BOM，並重用 `AtomicOutput.WriteBytesAsync`。父資料夾不存在時拋出 `DirectoryNotFoundException`，不建立任何內容。錯誤訊息與 NFH 相同。存取錯誤只指出目標路徑。IO 錯誤保留原始原因（其中可能提到暫存檔），再附加 `(export target '<path>')`。原始例外保留為內層例外。取消會傳給呼叫端；null 文字及空白路徑會被拒絕。

來源：NFH（`nvt-freeform-helper`），凍結 `origin/main` 提交 `d5b5d131bb8b9a6d6aee37294c1c26226884b7c1`，`src/FreeformHelper.UI/Services/TextExportWriter.cs`。指定的五個輔助檔在後來的 `origin/main`（`f1dde24182db8690fb7bea0cec4c613d5526fe12`）沒有變更。[`TextExportWriterTests`](../../../tests/Nvt.Core.Tests/IO/TextExportWriterTests.cs) 移植 NFH 的 UTF-8/BOM、覆寫、缺少資料夾案例，以 `TestWorkspace` 補上確定性的錯誤路徑與取消測試。未新增第二套原子寫入。NFH 採用後可刪除原寫入器；工具採用及產品輸出比對尚未執行。

## AtomicFileWriteScope

[`AtomicFileWriteScope`](../../../src/Nvt.Core/IO/AtomicFileWriteScope.cs) 用於目的地的父資料夾必須已存在、且不得被重新導向的寫入（NFC 的本機檔案儲存）。`AtomicFileWriteScope.Open(path)` 驗證父資料夾並持有到 `Dispose`，不會建立父資料夾。Windows 上持有目錄 handle 與不可刪除的 `.{name}.{guid:N}.lease` 錨點檔，scope 開啟期間資料夾不能被搬移或換成 reparse point。Linux 與 macOS 持有目錄描述子。父資料夾被重新導向時拋出 `IOException`，其 `HResult` 為 `0x8007112B`。

`WriteAsync(bytes, cancellationToken)` 在目的地旁寫入 `.{name}.{guid:N}.tmp`、flush 到磁碟、再次檢查父資料夾，然後取代目的地；flush 之後不再檢查取消。`WriteAsync(bytes, overwrite, cancellationToken)` 在提交邊界多一次取消檢查，`overwrite: false` 只在目的地不存在時發布，否則拋出 `IOException`。失敗時會移除暫存檔。`HasExactDirectoryPath(path)` 回報該路徑上是否恰有一個資料夾，不建立任何檔案。

此類別沒有 callback 多載；需要發布前檢查的呼叫端以 token 取消。Windows 實作為非取代式發布使用一次被禁用的 `File.Move`，已登記於 `eng/code-health/seam-owners.json`。原生呼叫重用 `WindowsStablePathCustody` 與 `ManagedLifetimeNativePath`；Unix 實作只宣告一次所需的 libc 呼叫。

已知限制皆承襲自 NFC 的程式。目錄不存在時，`Open` 與 `HasExactDirectoryPath` 會拋出 `IOException`；`HasExactDirectoryPath` 只在路徑被重新導向時回傳 `false`。Linux 與 macOS 上，父路徑中的符號連結可能拋出 `UnauthorizedAccessException`。Linux 與 macOS 的僅建立模式使用硬連結，在不支援硬連結的檔案系統上會失敗。macOS 沿用 NFC 的 `fcntl(F_GETPATH)` 與 `openat`，這兩者在 libc 是變參函式，Apple arm64 上未經測試，`/var` 對應 `/private/var` 的路徑可能被判為「已改變」。Core CI 只在 Windows 上執行，Unix 實作不在其中執行。

Windows 或 Unix 的實作只由一個 internal factory `AtomicFileWriteScope.OpenPlatform` 挑選。scope 本身和測試都經由它。

來源：NFC `NvtFwCombiner.Infrastructure.Files`（`AtomicFileWriteScope`、`WindowsAtomicFileWriteScope`、`UnixAtomicFileWriteScope`）。[`AtomicFileWriteScopeTests`](../../../tests/Nvt.Core.Tests/IO/AtomicFileWriteScopeTests.cs) 涵蓋發布、僅建立、取消、清理、同層檔名、缺少或連結的父資料夾與 lease；[`WindowsAtomicFileWriteScopeTests`](../../../tests/Nvt.Core.Tests/IO/WindowsAtomicFileWriteScopeTests.cs) 涵蓋 NTSTATUS 對應。NFC 採用 Core 0.9.17 後即可刪除自己的副本。孤兒同層檔的解析器留在 NFC，因為 Core 沒有使用者。
