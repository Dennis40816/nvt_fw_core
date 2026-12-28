[English](Dialogs.md) | [中文](Dialogs.zh-TW.md)

# Dialogs

## 用途與公開 API

`src/Nvt.Core.Avalonia/Dialogs/` 提供兩個小型視窗，命名空間為 `Nvt.Core.Avalonia.Dialogs`：

- `ConfirmDialog()` 與 `ConfirmDialog(string title, string message, string confirmText, string cancelText, bool emphasizeCancel = false, string? confirmTip = null, string? cancelTip = null)`。確認按鈕以 `true` 完成 `ShowDialog<bool>(owner)`；取消按鈕以 `false` 完成。強調取消時加入 `actionDanger` 並顯示關閉圖示。任一提示為 null 時，對應按鈕沒有工具提示。
- `WarningDialog()` 與 `WarningDialog(string title, string message)`。按鈕文字為 `OK`；點擊後呼叫 `Close()` 並完成 `ShowDialog(owner)`。

兩個視窗均保留可選取的標題與訊息、訊息自動換行、固定 360 × 170 尺寸（選用內容的例外見下文）、`CanResize = false` 及 `WindowStartupLocation = CenterOwner`。無參數建構函式載入相同版面，內容為空。如同凍結基準，傳入的標題是可選取的內容標題，不會設定 `Window.Title`。

每個視窗在自身樣式中載入 `DialogsStyles.axaml`。應用程式合併 `Theme/ThemeTokens.axaml` 並載入唯一的 `Theme/ButtonStyles.axaml`；使用捲軸時再載入 `Theme/ScrollStyles.axaml`。Confirm 採 `actionPrimary`、Cancel 採 `actionNeutral`，強調取消時改為 `actionDanger`；Warning 的 OK 採 `actionPrimary`。所有按鈕採共用 32 px 高度、膠囊圓角與 14,0 內距。局部樣式只保留圖示與內容排列。未新增服務或設定。

現在按 Enter 會執行預設按鈕：警告視窗是 OK，確認視窗是 Confirm，除非應用程式把 `ConfirmDialog.DefaultButton` 設為 `ConfirmDialogButton.Cancel`。預設按鈕排在最右邊，文字為 SemiBold；要記住上次選擇的應用程式自行設定這個屬性。鍵盤焦點在另一個按鈕上時，Enter 執行有焦點的那個按鈕。

兩個視窗的長訊息可以捲動。標題與按鈕留在原位。放得下的訊息外觀不變。捲動區使用宿主佈景的範本，所以要先載入 Fluent。

`ConfirmDialog.ConsequenceText` 在訊息下方加一段文字，說明這個動作的後果。`ConfirmDialog.NextStartMessage` 加一個框起來的警告，說明這個動作會改變下次啟動的什麼。它只是文字，沒有核取方塊，Core 也不儲存任何選擇。null 或空白不顯示。顯示任一段文字的對話框寬 440。高度跟隨內容，最高 480，超過後內文捲動。這兩個尺寸是 literal，因為 Core 沒有對話框尺寸鍵。之後清掉文字，視窗仍保持寬 440。警告框使用 `NfcBorderBrush`、`NfcCompactCornerRadius`、`NfcTextSecondaryBrush`、1 的邊框與 8 的內距。

`ConfirmDialog.DismissText` 設為非空白文字時，會顯示第三個按鈕，讓使用者暫不選擇。這個按鈕與 Escape 都以沒有結果的方式關閉對話框。直接關閉視窗也一樣。此時 `ShowDialog<bool?>` 回傳 null，取消按鈕則回傳 false。`ShowDialog<bool>` 對這些情況都回傳 false。除非取消是預設按鈕，否則它移到最左邊，與另外兩個按鈕分開。視窗尺寸同上。沒有設定 `DismissText` 時，確認視窗的 Escape 沒有作用。

`DismissTip` 設定第三個按鈕的提示文字。只有目前的提示是字串時，才能讀回文字。沒有提示或 [`ToolTipTextWrapping`](Focus.zh-TW.md) 已將提示轉為 `TextBlock` 時，讀取此屬性會得到 null。

變更 `DefaultButton` 時，同一個控制項會保留鍵盤焦點與焦點框狀態。按鈕在一列放不下時，頁尾會換列，按鈕文字本身不換行；若左右兩組放不下，分開的取消按鈕會獨佔一列。兩個短文字按鈕的版面不變。

`WarningDialog.CloseOnEscape` 讓 Escape 執行 OK。預設關閉。

## 來源

凍結的母專案基準：儲存庫 `Dennis40816/nvt-freeform-helper`、ref `1.3.x`、完整 commit `e01e07a361b8dc264a06b3741f40274feeeace2d`、Avalonia 11.3.12 與 xUnit 2。抽取路徑：

- `src/FreeformHelper.UI/Views/ConfirmDialog.axaml`
- `src/FreeformHelper.UI/Views/ConfirmDialog.axaml.cs`
- `src/FreeformHelper.UI/Views/WarningDialog.axaml`
- `src/FreeformHelper.UI/Views/WarningDialog.axaml.cs`
- `src/FreeformHelper.UI/Styles/Controls.Overlay.axaml` — 僅五個 `confirmDialog*` 規則，不含工具提示樣式。
- `src/FreeformHelper.UI/Styles/Tokens.axaml` — 僅這些視窗與規則參照的值，包含 `DialogWidth`、`DialogHeight` 與 `ConfirmDialog*`。

既有證據來自 `tests/FreeformHelper.Tests/UI/ViewModels/FreeformHelperViewModelTests.CommandsAndUndo.InputAndExport.cs` 的 `ExportDxfLayerImageCommand_WhenDxfMissing_ShowsWarningDialog`。此測試擷取警告請求，而非建立對話框。Core 僅移植其中的警告標題與訊息斷言，並使用 `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.DxfEditing.Export.cs` 中凍結的呼叫端文字；命令、狀態及 ViewModel 行為留在 NFH。提供的來源覆蓋範圍沒有直接對話框測試。

僅為了解情境而檢視的呼叫端：`src/FreeformHelper.UI/Views/FreeformHelperView.Pickers.cs`、`LeftDxfPanel.axaml.cs`、`NotchExportSelectionWindow.axaml.cs`、`SettingsWindow.axaml.cs` 及 `src/FreeformHelper.UI/MainWindow.axaml.cs`。最後一個是「Unsaved project」提示。它是唯一設定 `emphasizeCancel: true`、也是唯一 await `ShowDialog<bool?>` 的呼叫端。不按按鈕直接關閉視窗會回傳 null，讓應用程式保持開啟。取消回傳 false，代表不存檔就離開。

## 資源對應

以下列出所有抽取的 NFH 資源與現有 Core 資源之對應。全部 Core 參照使用 `DynamicResource`；`ThemeTokens.axaml` 提供共用色票。

| NFH token | Core token | 用途 |
| --- | --- | --- |
| `BrushBgSurface` | `NfcSurfaceBrush` | 視窗背景 |
| `BrushTextPrimary` | `NfcTextStrongBrush` | 可選取標題 |
| `BrushTextSubtle` | `NfcTextBrush` | 可選取訊息 |
| `BrushWhite` | 按鈕的實際前景色 | 取消向量圖示描邊 |
| `BrushWarning` | `NfcWarningAccentStrongBrush` | 警告向量圖示描邊 |
| `Space8` | `NfcSpace8` | 操作列／標題列間距 |
| `ConfirmDialogDangerContentSpacing` | `NfcSpace8` | 取消圖示與文字間距 |

字型形式的 `IconGlyphs.Close` 改為透過 `DynamicResource` 使用 `NfcCloseIconGeometry`。

## 驗證

Core 使用 Avalonia 12.1.1、xUnit v3 及未變更的 `ThemeTestApplication` 無介面測試宿主。`tests/Nvt.Core.Avalonia.Tests/Dialogs/` 覆蓋可選取的傳入文字（一般、空字串、Unicode、多行）、兩種實際 `ShowDialog<bool>` 結果、擁有者、強調與一般取消狀態、無參數載入、獨立的選用／null／空字串提示、凍結的視窗版面與共用操作按鈕幾何、畫刷隨佈景切換、警告內容，以及實際模態工作的 OK 關閉行為。警告內容案例是限縮範圍的既有 NFH 證據移植；其他案例刻畫凍結對話框的行為。

使用既有套件還原結果執行：

```powershell
$env:AVALONIA_TELEMETRY_OPTOUT = '1'
dotnet build Nvt.Core.sln --no-restore
dotnet test tests/Nvt.Core.Avalonia.Tests/Nvt.Core.Avalonia.Tests.csproj --no-build --filter "FullyQualifiedName~Nvt.Core.Avalonia.Tests.Dialogs"
```

NFH 採用時：

1. 在 `FreeformHelperView.Pickers.cs` 的 Embed DXF 呼叫點傳入 `confirmTip: "Embed DXF into the project file."` 與 `cancelTip: "Cancel and keep external DXF reference."`。其他呼叫端選擇自己的提示或保留 null。凍結對話框將這兩個產品提示套用至每個實例；Core 明確改由呼叫端提供。
2. 採用 Core 的色彩。僅在應用程式範圍覆寫核准的 `NfcAccent*` 鍵；其他 Core 鍵均不可覆寫。取消圖示採用按鈕的實際前景色，因此在任何使用端與按鈕狀態下都與取消文字同色。導入圖片呈現強調取消按鈕的一般與滑鼠移上狀態。
3. 執行上述 Core Dialogs 測試群組，以及 NFH 完整既有測試專案：`dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-build`。尤其保留 `FreeformHelper.Tests.FreeformHelperViewModelTests.ExportDxfLayerImageCommand_WhenDxfMissing_ShowsWarningDialog`，包含其命令／狀態斷言。診斷採用問題時，可加上 `--filter "FullyQualifiedName~ExportDxfLayerImageCommand_WhenDxfMissing_ShowsWarningDialog"` 單獨執行。
4. 比較傳入的標題／訊息／按鈕文字、兩個 DXF 提示、`actionDanger` 與圖示可見性、視窗尺寸（360 × 170；用到新選用內容時寬 440）、縮放／啟動位置設定、確認 = true、取消 = false 及 OK 關閉。檢查 Embed DXF、重設 DXF 編輯、重設設定、未存檔專案與警告呼叫端。未存檔專案提示另須確認：不按按鈕直接關閉對話框仍回傳 null，應用程式保持開啟。這些對話框結果維持相同。
5. 使用凍結基準，在相同作業系統、字型、DPI 及佈景下擷取前後圖片。NFH UI 快照可能改變，包含圖示與對應色彩。採用 PR 附上兩組圖片並說明這些已知視覺差異；保留行為預期，不以更新預期來接受結果變更。
6. 要保留 NFH `main` 的行為，處理下列與 Core 的差異。NFH 用標題設定 `Window.Title`，視窗標題有需要時自行設定 `Title`。它的 Confirm 按鈕不是預設按鈕，不該用 Enter 確認的地方（例如重設設定），把 `DefaultButton` 設為 `Cancel`。它的警告視窗按 Escape 會關閉，所以把 `CloseOnEscape` 設為 `true`。

NFH 採用與產品圖片比對不在本次抽取範圍內。

## 已知差異

- 命名空間、版權標頭及 XML API 文件遵循 Core 慣例。Avalonia 11.3.12 → 12.1.1 無須調整對話框執行期 API；XAML 載入、`ShowDialog` 及 `Close` 維持原有行為。測試使用 xUnit v3 與既有 Core 無介面應用程式。
- 兩個寫死的 DXF 提示改為選用建構函式參數，預設 null。原本四個字串的建構函式呼叫及選用的強調參數仍保持原始碼相容。
- 取消字型圖示改為描邊 `Path`，使用 `NfcCloseIconGeometry`、24 × 24 方框與 2 單位圓頭描邊，取代粗體字型圖示。警告字型圖示改為外框 `Path`，使用 literal geometry `M10 1L19 18H1Z M10 6V11 M10 14V15`、20 × 20 方框、2 單位圓頭描邊及 `NfcWarningAccentStrongBrush`。未抽取圖示字型、`FontIcon` 或 `IconGlyphs`。
- Core 預設色盤與 NFH 不同。尤其 NFH 以固定的 `BrushWhite` 繪製取消圖示。Core 將描邊繫結到圖示繼承的 `TextElement.Foreground`，也就是按鈕的實際前景色，因此圖示在任何 danger 底色與按鈕狀態下都跟隨文字顏色。NFH 採用 Core 的色彩並檢視圖片。純量間距改用動態資源，取代 NFH 的靜態資源。
- 選用內容另有沒有對應 Core key 的 literal：寬 440、最高 480，以及下次啟動警告框的邊框 1 與內距 8。
- 下列 NFH 值沒有相符型別／語意的 Core 鍵，保留完全相同的 literal。Core 有純量間距鍵，但沒有對應 inset 的 `Thickness` 資源。按鈕尺寸改由 `NfcControlHeight` 提供；原本 36／40 px 操作尺寸與 14,8 內距改採共用角色。

| NFH token | 保留的 literal |
| --- | --- |
| `DialogWidth` | `360` |
| `DialogHeight` | `170` |
| `Inset16` | `16`（四邊 padding） |
| `InsetTop8` | `0,8,0,0` |
| `InsetTop14` | `0,14,0,0` |
| `FontSizeLg` | `15` |
| `IconSizeLg` | `20`（警告向量方框） |
| `ConfirmDialogDangerIconSize` | `24`（取消向量方框） |

## 留在 NFH 的部分

DXF 用語、命令決策、設定／重設／匯出行為、ViewModel、應用程式佈景／基本控制項樣式、工具提示樣式、產品快照及採用工作留在 NFH。`CadPadDialog`、`RegularPadDialog`、所有其他檢視／控制項、圖示字型、`FontIcon` 及 `IconGlyphs` 均不屬於此模組。未變更來源儲存庫中的任何檔案。

## 平台檔案與剪貼簿輔助功能

來源：NFH（`nvt-freeform-helper`），凍結 `origin/main` 提交 `d5b5d131bb8b9a6d6aee37294c1c26226884b7c1`，位於 `src/FreeformHelper.UI/Services/`：`StoragePickerPaths.cs`、`TextExportHost.cs`，以及 `FilePickerOptionFactory.cs` 的通用選項組裝和 `NormalizeExtension`。BCL 部分見 [IO](IO.zh-TW.md#textexportwriter) 及 [Hosting](Hosting.zh-TW.md#appbuildchannel)。[`PlatformFileDialogs.cs`](../../../src/Nvt.Core.Avalonia/Dialogs/PlatformFileDialogs.cs) 公開：

- `StoragePickerPaths.FirstLocalPath`、`LocalPath`：使用 `Uri.LocalPath`，包含非 file URI；null／空的開啟結果及 null 儲存結果回傳 null，多選時取第一筆。
- `FilePickerOptionFactory.Open`、`Save`、`NormalizeExtension`：標題、類型名稱、樣式、副檔名及建議檔名均由宿主提供。選填的所有檔案名稱會在最後加入 `*`。開啟選單只允許單選；儲存保留傳入副檔名。正規化會去空白、移除一個前置點、轉小寫，空值則原樣回傳備用值。樣式清單會複製；必要參考參數拒絕 null。
- `TextExportHost.TrySetClipboardTextAsync(IClipboard?, string)`：沒有剪貼簿回傳 false，寫入後回傳 true，平台例外直接傳遞。`SaveTextFileAsync(IStorageProvider?, FilePickerSaveOptions, string, bool includeBom = true, CancellationToken = default)` 原樣傳入選項；沒有提供者為 Unavailable、沒有選擇為 Cancelled，透過 `TextExportWriter` 發布完成才是 Saved。選檔視窗在 UI 執行緒上執行。背景執行緒負責檢查目的地、編碼文字與發布檔案。選檔與寫入錯誤直接傳遞。取消僅適用於寫入。

宿主直接提供剪貼簿及儲存介面，取代 NFH 的 `TopLevel`。單次呼叫的內部委派可測試 Avalonia 不允許客戶端實作的介面。[`PlatformFileDialogsTests`](../../../tests/Nvt.Core.Avalonia.Tests/Dialogs/PlatformFileDialogsTests.cs) 移植適用的 NFH 選檔案例，涵蓋路徑、篩選、剪貼簿、三種結果、精確位元組及錯誤傳遞。產品標題、格式清單、組件查詢及 UI 訊息留在 NFH。採用後 NFH 可刪除 `StoragePickerPaths.cs`、`TextExportHost.cs`；產品選項工廠保留並呼叫 Core。

NFC 比對來源：`nvt_fw_combiner`，`origin/1.3.0` 提交 `5723cb914fc8dfb1cbe0e263beeb6ce3618944bb`，`src/NvtFwCombiner.Presentation.Avalonia/FirmwareFilePickerDialogs.cs` 及 `Behaviors/ReportCopyAction.cs`。NFC 使用 `TryGetLocalPath`、要求恰好一筆、包含 MIME／Apple 類型資料、本地化名稱及資料夾選擇；會略過空白剪貼簿文字並捕捉錯誤顯示提示。這些策略留在 NFC；較豐富的篩選仍可直接放入儲存選項。未加入 NFC 產品行為，未修改來源工具。每個機制新增一份共用實作，唯讀工具中未刪除任何副本。工具採用及原生選單／剪貼簿驗證尚未執行。[元件索引](../../components.md) 已記錄本次抽取。
