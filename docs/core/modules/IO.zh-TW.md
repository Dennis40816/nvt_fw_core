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

- 同一磁碟：一次取代式搬移，會建立目標的上層資料夾。
- 不同磁碟：先把來源複製到目標旁的暫存檔，flush 後以 `WriteAsync` 的方式發布到目標，再刪除來源。發布前失敗或取消時，來源與原有的目標都不變。發布後刪除來源失敗時，例外會傳給呼叫端，目標已完整。
- 來源不存在時擲出 `FileNotFoundException`。來源與目標相同時什麼都不做。路徑為空白時擲出 `ArgumentException`。
- 兩個路徑的根相同（Windows 不分大小寫）時視為同一磁碟。同一個根底下的掛載點也視為同一磁碟。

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

## WriteBytes

```csharp
public static void WriteBytes(string path, ReadOnlySpan<byte> bytes)
```

[`AtomicOutput.WriteBytes`](../../../src/Nvt.Core/IO/AtomicOutput.cs) 是 `WriteBytesAsync` 的同步版本。
它供 NFH 使用，NFH 在 UI 執行緒儲存設定。
它不會阻塞等待非同步工作。
它無法取消。

- 它與 `WriteBytesAsync` 共用路徑準備、暫存檔命名、發布與清理。
- 它寫入位元組、flush 到磁碟、關閉串流，再把暫存檔移到目的地覆寫。
- 失敗時保留原有的目的地。已建立的父目錄會保留。
- 暫存檔清理會抑制 `IOException` 與 `UnauthorizedAccessException`。
- 文字由呼叫端編碼。NFH 寫入不含 BOM 的 UTF-8。

[`AtomicOutputWriteBytesSyncTests`](../../../tests/Nvt.Core.Tests/IO/AtomicOutputWriteBytesSyncTests.cs) 涵蓋以上各點。

凍結的 NFH 來源：`Dennis40816/nvt-freeform-helper`、commit `11e42130`、`src/FreeformHelper.UI/Services/AppGeneralSettingsFile.cs` 的 `WriteAtomically` 與 `WriteTemporaryFile`。
檔案已存在時，NFH 使用 `File.Replace`。Core 使用覆寫式的 `File.Move`。
下列差異在 Windows 的 NTFS 上實測。

| 情況 | NFH | Core |
|---|---|---|
| 目的地不存在 | 移動暫存檔，因為 `File.Replace` 在此會失敗 | 移動暫存檔 |
| 目的地唯讀 | `UnauthorizedAccessException`，保留目的地 | 相同 |
| 隱藏屬性、建立時間、明確的存取規則、替代資料流 | 沿用舊檔 | 以新檔為準，舊檔的設定會消失 |
| 目的地被開啟且未共享刪除 | `IOException`，保留目的地 | `UnauthorizedAccessException`，保留目的地 |
| 目的地被開啟且共享刪除 | 取代成功 | `UnauthorizedAccessException`，保留目的地 |
| 暫存檔刪除失敗 | 刪除錯誤蓋過原始錯誤 | 原始錯誤傳給呼叫端 |

NFH 採用時必須接受這些差異。
