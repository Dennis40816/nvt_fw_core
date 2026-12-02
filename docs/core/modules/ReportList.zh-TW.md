[English](ReportList.md) | [中文](ReportList.zh-TW.md)

# ReportList

## 0.9.0 前的不相容變更

`MemoizedIndexedReadOnlyList<T>.MaterializedCount` 已改為 internal。
集合筆數、延遲建立、失敗快取與共用列參考維持不變。

沒有 Core 內部可見性的測試須自行計算 factory 呼叫次數。
在傳入的 factory 內增加測試計數器，並在存取列後驗證它。
Avalonia 分頁測試已使用此方式保留配置量上限斷言。

Frozen parent baseline: NFC (`nvt_fw_combiner`), ref `origin/1.2.x`, full commit `60e3f28e9c9f9926097e642e22e59d2a92ebc00e`. Extracted source paths:

- `src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ReportIndexedReadOnlyLists.cs`
- `src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ResettableObservableCollection.cs`
- `src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ReportWindowedListViewModel.cs`
- `src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ReportPagedListViewModel.cs`
- `src/NvtFwCombiner.Presentation.Avalonia/Resources/MainWindowReportTemplates.axaml:10-25`（僅累積分頁導覽）
- `src/NvtFwCombiner.Presentation.Avalonia/Views/HexEditorPanel.axaml:11-35`（僅固定視窗分頁導覽）

<!-- Copyright (c) 2026 Dennis Liu. All rights reserved. -->

模組位於 `src/Nvt.Core/ReportList/`。
命名空間為 `Nvt.Core.ReportList`。
目標框架為 .NET 10。
模組僅依賴 BCL。
模組統一擁有下列四個泛型集合型別與共用分頁範圍規則。
分頁模型位於 `src/Nvt.Core.Avalonia/ReportList/`，命名空間為 `Nvt.Core.Avalonia.ReportList`，目標框架為 .NET 10。
模型使用 CommunityToolkit.Mvvm 8.4.2 與共用集合，不依賴 Locale。
internal 的非複製 `ObjectReadOnlyList<T>` 轉接器來自 `ReportIndexedReadOnlyLists.cs:105-126`。
兩個模型的演算法完整擷取；NFC 保留語言對應並提供標籤。
範圍計算由 `Nvt.Core` 的 `ReportPaging` 共用。

## 分頁範圍擷取基準

凍結的父版本基準：儲存庫 `Dennis40816/nvt_fw_core`、ref `origin/main`、完整 commit `0e9214f711367103400057be3bce1ecba5dbb2f7`。
擷取的來源路徑：

- `src/Nvt.Core.Avalonia/ReportList/ReportWindowedListViewModel.cs`
- `src/Nvt.Core.Avalonia/ReportList/ReportPagedListViewModel.cs`

此紀錄補充上方原始 NFC 匯入基準。
本次僅將頁數、索引所屬頁面、固定視窗與批次邊界、剩餘與下一批筆數，以及從一開始的可見範圍移至 `Nvt.Core.ReportList.ReportPaging`。
狀態、來源列存取、集合發布、通知、命令與標籤格式化仍由兩個 ViewModel 負責。

## 公開 API

`MemoizedIndexedReadOnlyList<T>(int count, Func<int, T> factory)` 實作 `IReadOnlyList<T>`。
`T` 必須是參考型別。
`Count` 傳回宣告的筆數。
`MaterializedCount` 是計算成功建立列數的內部診斷成員。
每個索引首次存取時才配置 lazy 容器。
並行讀取者共用每個索引發布的同一列。
工廠例外依索引快取。
工廠傳回 null 時會擲出 `InvalidOperationException`。
例外訊息為 `A report row factory returned null.`。
這個例外也會快取。
建構函式先拒絕負數筆數，再檢查工廠。
無效列索引會擲出參數名稱為 `index` 的 `ArgumentOutOfRangeException`。
列舉到某列時才建立該列。
`HasMaterializedReference` 保持 internal。

`FactoryReadOnlyList<T>(int count, Func<int, T> factory)` 實作 `IReadOnlyList<T>`。
它接受參考型別與值型別。
`Count` 傳回宣告的筆數。
每次存取有效索引都會呼叫工廠。
工廠結果不會保留。
工廠可以傳回 null。
工廠失敗後，下次存取會重新呼叫。
建構函式先檢查工廠，再拒絕負數筆數。
無效列索引會擲出參數名稱為 `index` 的 `ArgumentOutOfRangeException`。
列舉到某列時才呼叫工廠。
此集合沒有固定的每頁筆數上限。

`IndexedReadOnlyList<T>(IReadOnlyList<T> source, IReadOnlyList<int> indices)` 實作 `IReadOnlyList<T>` 與 `IList`。
`T` 必須是參考型別。
建構函式先檢查 `source`，再檢查 `indices`。
它會複製選取的索引。
它會保留來源清單。
索引順序與重複項目會保留。
無效來源索引會擲出參數名稱為 `indices` 的 `ArgumentOutOfRangeException`。
`Count` 傳回選取的索引數。
索引子傳回原始來源列。
無效檢視位置會擲出 `IndexOutOfRangeException`。
列舉遵循選取的順序。
`IList.IndexOf` 與 `IList.Contains` 不會建立 memoized 來源列。
Memoized 查詢採用參考身分比對。
其他來源採用 `Equals`。
`IList.IsFixedSize` 與 `IList.IsReadOnly` 為 true。
`ICollection.IsSynchronized` 為 false。
`ICollection.SyncRoot` 是檢視本身。
所有 `IList` 修改操作都會擲出 `NotSupportedException`。
例外訊息為 `The indexed report projection is read-only.`。
`ICollection.CopyTo` 拒絕 null 陣列。
它依選取順序使用 `Array.SetValue` 複製。
目的索引加法使用 checked 算術。
陣列操作失敗可能留下已複製的前綴。
空檢視不會驗證目的索引或陣列維度。

`ResettableObservableCollection<T>` 繼承 `ObservableCollection<T>`。
`ReplaceAll(IEnumerable<T> items)` 保留集合身分。
它先拒絕 null 輸入，再檢查重入。
它先清空集合，再列舉輸入。
新增輸入項目時不會發送逐項通知。
通知順序是 `Count`、`Item[]`，最後一次集合 `Reset`。
空集合或相同內容的替換也會發送這些通知。
以集合本身作為輸入會產生空集合。
列舉失敗會留下已加入的前綴。
列舉失敗時不會發送替換通知。
觀察者例外會從發生例外的通知傳出。
繼承的重入規則保持不變。

### 共用分頁範圍規則

`ReportPaging` 是兩個分頁模型共用、僅依賴 BCL 的靜態輔助類別。
它重用 `IReadOnlyCollection<T>`，不新增集合或範圍擁有者。
六個方法如下：

| 方法 | 結果 |
| --- | --- |
| `GetPageCount<T>(items, pageSize)` | 使用 checked 算術計算頁數；空來源為零頁。 |
| `GetContainingPage(index, totalCount, pageSize)` | 有效索引所屬的從零開始頁碼。 |
| `GetWindow<T>(items, pageSize, pageIndex)` | 驗證頁碼後傳回 value tuple `(Start, EndExclusive)`。 |
| `GetNextBatchEnd<T>(items, pageSize, visibleCount)` | 先 checked 計算不含結尾的上界，再以來源筆數裁切；`GetWindow` 也使用此方法。 |
| `GetRemainingBatch(totalCount, visibleCount, pageSize)` | Value tuple `(RemainingCount, NextCount)`，不執行 checked 結尾加法。 |
| `GetVisibleRange(pageIndex, pageSize, visibleCount)` | 非空視窗從一開始、包含兩端的 value tuple `(First, Last)`。 |

集合筆數必須保持穩定；數值筆數與位置參數來自有效的模型狀態。
所有方法皆拒絕非正數 `pageSize`，保留既有 BCL 例外型別、參數名稱、實際值與訊息。
集合參數拒絕 null；項目索引驗證保留 unsigned 比較，以及不記錄實際值的 `index` 例外。
模型保留原有的建構驗證順序。
空來源的頁數計算讀取一次 `Count`；非空來源讀取兩次。
有效固定視窗在驗證頁碼時讀取兩次，checked 結尾加法成功後再讀取一次。
批次在 checked 加法成功後讀取一次；批次溢位時不讀取來源筆數。
輔助方法不列舉來源，也不存取索引子。
不引入筆數委派、設定物件、新狀態或提早載入。
空視窗與延後載入的狀態分支留在固定視窗模型；可見範圍保留 `first + visibleCount - 1` 的 checked 中間運算。

`tests/Nvt.Core.Tests/ReportList/ReportPagingTests.cs` 描述空來源、尾頁、不建立來源列的延後範圍查詢、無效索引與大小、剩餘與下一批筆數、整數界限、筆數讀取順序及 checked 中間運算溢位。
既有 ViewModel 與機制測試保持不變，包括來源失敗前綴、來源列身分、標籤與通知序列。

### 分頁模型與標籤

`ReportListLabels` 是 sealed record，包含不可變的 `NoItems`、`PreviousPage`、`NextPage` 與 `AllItemsLoaded` 字串。
其 `WindowStatus(first, last, total)`、`PagedStatus(visible, total)` 與 `LoadMore(next, remaining)` 委派提供格式化。
主應用程式提供穩定的格式化函式。兩個模型建構時遇到 null 標籤或格式化函式，會擲出 `ArgumentNullException`。
模型沒有可變的重新本地化 API。

兩個 sealed 檢視模型皆繼承 Toolkit `ObservableObject`，並提供：

```csharp
Create<T>(IReadOnlyList<T> items, int pageSize, ReportListLabels labels,
    bool loadInitialPage = true)
```

模型保留來源清單，不複製也不列舉。
主應用程式必須保持來源筆數穩定，並在 UI 執行緒存取模型、執行命令及發送通知。
首次載入僅以索引讀取；延後建構時不讀取任何列。
`Items` 是身分固定的 `ReadOnlyObservableCollection<object>`。
參考型別列保留來源身分；值型別列會裝箱，null 元素原樣傳遞。
`TotalCount` 讀取來源筆數；`VisibleCount` 讀取可見集合筆數。
`pageSize` 必須為正數；兩個凍結模型皆沒有固定上限。
NFC 的累積報表批次使用 8、24 與 40，變更區塊視窗使用 64；這些政策仍由主應用程式透過參數決定。
建立時依序檢查 `items`、`pageSize` 與注入的 `labels` 引數。
無效大小的 `ArgumentOutOfRangeException` 保留 `pageSize` 參數名稱與實際值。

`ReportWindowedListViewModel` 使用 `ResettableObservableCollection<object>.ReplaceAll` 保留單一固定視窗。
它提供 `PageIndex`、`PageCount`、`HasPreviousPage`、`HasNextPage`、`HasMultiplePages`、`PageStatus`、`PreviousPageLabel` 與 `NextPageLabel`。
`PreviousPageCommand` 與 `NextPageCommand` 是身分固定的 `IRelayCommand`。
下一頁命令可以載入延後的第一個視窗。
空來源的頁數為零並使用 `NoItems`；延後載入的非空視窗也會使用 `NoItems`，直到載入為止。
`ShowItemAt(index)` 使用凍結來源的 unsigned 比較，拒絕 `[0, TotalCount)` 以外的索引。
例外的參數名稱為 `index`，不儲存實際值。
此方法僅選取包含該列的頁面；目前頁面已可見時不進行任何工作。
所有列建立完成後，才變更頁面與替換視窗。
新 `PageIndex` 在集合通知前指派。
通知順序是集合 `Count`、`Item[]`、一次 `Reset`；模型 `VisibleCount`、`PageIndex`、`HasPreviousPage`、`HasNextPage`、`HasMultiplePages`、`PageStatus`；上一頁命令可用性，最後下一頁命令可用性。
`PageIndex` 不使用產生的 observable setter，因為那會改變此順序。

`ReportPagedListViewModel` 累積保留所有已載入列，並提供 `RemainingCount`、`HasMoreItems`、`PageStatus`、`LoadMoreLabel` 與身分固定的 `IRelayCommand`：`LoadMoreCommand`。
`EnsureInitialPage()` 僅在 `VisibleCount == 0 && TotalCount > 0` 時載入。
任何列可見後，重複呼叫皆具冪等性。
狀態一律使用 `PagedStatus`，包括空來源。
下一批標籤使用每頁大小與剩餘筆數的較小值；結束標籤為 `AllItemsLoaded`。
每個新增列依序發送集合 `Count`、`Item[]` 與 `Add`，然後模型發送 `VisibleCount`、`RemainingCount`、`HasMoreItems`、`PageStatus`、`LoadMoreLabel`，最後命令可用性。
消費者在各次 Add 時可觀察逐步增長的前綴。
來源或觀察者失敗會保留已加入的前綴，並在後續通知前傳出例外。
Toolkit `RelayCommand.Execute` 不強制檢查 `CanExecute`：在結尾直接執行時，仍進行凍結的 checked 加法，成功後仍發送模型通知。
視窗命令保留自己的邊界判斷，在兩端不進行任何工作。

所有凍結的 checked 算術與運算式順序保持不變。
視窗結尾加法與累積批次加法會先做 checked 檢查，再限制至總筆數。
視窗狀態保留 `first + VisibleCount - 1` 的中間值溢位，包括 `int.MaxValue` 來源最後一列的單列視窗。
模型不儲存衍生筆數或可用性旗標；視窗頁碼是唯一獨立的可變位置。
集合內容與頁碼由單一模型擁有，僅於 UI 執行緒存取。

### 分頁範本

在呼叫端原有資源作用範圍內，以 `ResourceInclude` 載入 `avares://Nvt.Core.Avalonia/ReportList/ReportPagerTemplates.axaml`。
字典恰好包含兩個 `DataTemplate` 資源：

| Key | 模型 | 控制樹 |
| --- | --- | --- |
| `Nvt.ReportList.PagedPagerTemplate` | `ReportPagedListViewModel` | 兩欄 Grid、狀態 TextBlock 與載入更多 Button。 |
| `Nvt.ReportList.WindowedPagerTemplate` | `ReportWindowedListViewModel` | 兩列 Grid、可換行狀態 TextBlock，以及含上一頁／下一頁 Button 的兩欄 Grid。 |

範本讀取既有模型，不擁有分頁狀態或命令。
分頁範本透過 Core 資源提供完整樣式契約。
使用任一範本前，先載入下列必要資源：

- 載入 `Theme/ThemeTokens.axaml`，提供共用按鈕色盤、尺寸、既有按鈕字型與次要狀態文字色 `NfcTextMutedBrush`。
- 載入 `Theme/ButtonStyles.axaml`，提供完整的 `actionNeutral` 按鈕角色。祖先上的選用 class `reducedMotion` 只會關閉按鈕動畫，分頁器不需要它。
- 載入 `Nvt.Core.Fonts/FontRoles.axaml`，提供 `Nvt.Font.Caption.Family`、`Nvt.Font.Caption.Size` 與 `Nvt.Font.Caption.Weight`。

[Theme 模組](Theme.zh-TW.md) 說明按鈕所需資源。
[Fonts 模組](Fonts.zh-TW.md) 說明字型角色與中文字型 fallback。
在原有應用程式作用範圍合併資源，再於 Fluent 基本佈景後載入按鈕樣式：

```xml
<Application.Resources>
  <ResourceDictionary>
    <ResourceDictionary.MergedDictionaries>
      <ResourceInclude Source="avares://Nvt.Core.Avalonia/Theme/ThemeTokens.axaml" />
      <ResourceInclude Source="avares://Nvt.Core.Fonts/FontRoles.axaml" />
      <ResourceInclude Source="avares://Nvt.Core.Avalonia/ReportList/ReportPagerTemplates.axaml" />
    </ResourceDictionary.MergedDictionaries>
    <x:Double x:Key="Nvt.ReportList.WindowedSpacing">8</x:Double>
  </ResourceDictionary>
</Application.Resources>
<Application.Styles>
  <FluentTheme />
  <StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/ButtonStyles.axaml" />
</Application.Styles>
```

每個分頁按鈕使用 `actionNeutral`。
狀態文字不使用樣式 class，直接套用 Caption 的三個資源。
Caption 預設使用 `avares://Avalonia.Fonts.Inter/Assets#Inter`、11 DIP 與 Normal（400）。
按鈕保留共用佈景的既有 family、13 DIP 字級與一般字重。
移除僅供分頁使用的本地 `semanticAction`、`secondary` 與 `captionText` 樣式。
仍服務其他控制項的樣式繼續保留。
主應用程式提供 `Nvt.ReportList.WindowedSpacing`；8 DIP 保留固定視窗的兩個間距。
累積分頁保留 `0,8,0,0` 邊距、`*,Auto` 欄定義與 10 DIP 欄間距。
固定視窗保留置中且可換行的狀態、繫結 tooltip 與等寬按鈕欄。
狀態的無障礙名稱等於可見文字，`AutomationProperties.LiveSetting` 為 `Polite`。
按鈕無障礙名稱等於繫結的可見標籤；命令可用性控制有效啟用狀態。
累積分頁結尾按鈕保留可見的全部載入標籤；固定視窗兩端按鈕保留可見，無法導覽時停用。
主應用程式依凍結呼叫端的 `HasMultiplePages` 控制固定視窗分頁範本可見性。
範本不加入可見性判斷式、列 renderer、UserControl 包裝、佈景／字型匯入、schema 或匯出命令。

範本本身不匯入任何佈景或字型字典。
呼叫端保留資源作用範圍，並載入文件列出的必要資源。
狀態文字改用已選定的共用 Caption 字型角色。
既有按鈕字型資源保持不變。

## 測試與來源

模型測試位於 `tests/Nvt.Core.Tests/ReportList/`。
所有測試資料皆為合成資料。
`tests/NvtFwCombiner.UiSmoke.Tests/ReportIndexedReadOnlyListsTests.cs` 的三個 fact 均已移植。
配置量上限保持不變。
確定性的並行讀取同步保持不變。
單次 Reset 斷言來自 `tests/NvtFwCombiner.UiSmoke.Tests/ReportWindowedListViewModelTests.cs`。
合成視窗保留每頁 64 筆的邊界。
最後一頁保留兩筆資料。
Reset 次數上限來自 `tests/NvtFwCombiner.UiSmoke.Tests/MemoryCoveragePublicationTests.cs`。
觀察狀態身分斷言來自 `tests/NvtFwCombiner.UiSmoke.Tests/MemoryCoverageStatePublicationTests.cs`。
僅改寫其中的集合斷言。
產品模型與 golden fixture 不會匯入。
新增測試涵蓋空清單與單筆資料。
新增測試涵蓋索引邊界與無效引數。
新增測試涵蓋 64 筆與 65 筆。
工廠測試涵蓋 `int.MaxValue`，且不配置各列。
測試涵蓋 null 失敗快取。
測試涵蓋不建立列的查詢。
測試涵蓋所有 `IList` 修改拒絕行為。
測試涵蓋 `CopyTo` 失敗行為。
測試涵蓋替換通知順序與重入。
測試涵蓋列舉失敗與觀察者失敗。

分頁測試位於 `tests/Nvt.Core.Avalonia.Tests/ReportList/`，使用合成列與字面注入標籤。

| 凍結來源斷言 | Core 對應 |
| --- | --- |
| `ReportWindowedListViewModelTests.NavigationReplacesTheCurrentFixedSizeWindow` | 同名類別與方法；保留 64 列視窗、共 130 列、最後兩列視窗、標籤、命令與單次 Reset。 |
| `ReportWindowedListViewModelTests.DirectItemNavigationShowsOnlyTheContainingWindow` | 同名類別與方法；保留 10,000 列、直接索引 9,999、最後 16 列視窗、80 次工廠呼叫及重選時不進行工作。 |
| `ReportWindowedListViewModelTests.NavigationLabelsFollowTheSelectedShellLanguage` | `ReportWindowedListViewModelTests.NavigationLabelsFollowTheInjectedLabels`；精確的雙語斷言改用注入值。 |
| `ReportProjectionConcurrencyTests.ReportPerformance.cs:105-172` | `ReportListMechanismTests.LargeIndexedProjectionUsesBoundedDeferredAndMemoizedPages`；1,000 列、40 群組、8 列摘要、延後載入 25 列中的 24 列明細、快取身分與累積載入 16 群組。報表 JSON 與產品判定斷言保留在 NFC。 |
| 共用記憶體 Reset 發布與觀察狀態身分 | 既有 `Nvt.Core.Tests.ReportList.ResettableObservableCollectionTests` 保留集合斷言與通知次數界線。 |

直接的 `ReportPagedListViewModelTests` 涵蓋空來源、延後載入、每頁一列、完整與部分頁面、多次載入、結尾命令、冪等性、來源身分及失敗。
兩個模型測試類別皆涵蓋零與負每頁大小、正數下界、`int.MaxValue` 與相鄰值，以及引數驗證順序。
視窗測試涵蓋無效索引、兩個有效索引邊界、頁面邊界相鄰值與空清單索引。
筆數案例涵蓋主應用程式大小 8、24、40 與 64 的上下邊界，包括第二頁邊界。
溢位測試涵蓋中間加法低於、等於與高於 `int.MaxValue`，且不配置龐大清單。
測試斷言完整通知軌跡、每次 Add 的狀態、每次替換單次 Reset、重選不進行工作、命令與集合身分，以及來源零列舉。
`ReportListMechanismTests` 另涵蓋 null 元素、memoized 視窗重訪、不可變標籤選擇及 null 標籤成員。
自訂標籤與兩種凍結語言皆不同。

編譯後分頁範本斷言位於 `ReportPagerTemplateTests`：

| 凍結來源斷言 | Core 對應 |
| --- | --- |
| `XamlControlStyleContractTests.Report.cs:101-106` | `PagedBindingsUpdateThroughTheBoundCommandAndKeepTheEndButtonVisible`：實際載入的狀態／標籤繫結、無障礙名稱、Polite 狀態，以及可見且停用的結尾按鈕。 |
| `XamlControlStyleContractTests.HexEditor.cs`、`HexViewport.cs`：固定視窗範本、頁面內容、命令與呼叫端可見性 | `WindowedBindingsKeepWrappingTooltipNavigationAndDisabledEndpoints`、`WindowedPagerVisibilityBelongsToTheHost`：實際載入的固定視窗導覽、標籤、tooltip、等寬欄、間距及呼叫端 `HasMultiplePages` 判斷式。產品 viewport、inspector 與列斷言保留在 NFC。 |
| `ReportChangesLayoutTests`：同佈景／語言下的渲染版面比較方法 | 片段比較使用獨立凍結的分頁來源及合成列。產品 range-card、scrollbar、byte viewport 與報表載入斷言保留在 NFC。 |
| `AvaloniaHeadlessTestApplication.cs` | 既有共用 `AvaloniaTestHost` 與唯一測試組件註冊提供 Inter、Skia 及 `UseHeadlessDrawing=false`，不新增啟動器。 |

`DictionaryContainsExactlyTheTwoModelTemplates` 檢查資源數量與模型配對。
`LoadedControlsFollowCountBoundaries` 涵蓋空與單列輸入、每頁大小一，以及大小 8、24、40、64 的第一與第二頁邊界上下筆數。
`DeferredModelsLoadThroughTheCompiledCommandBinding` 檢查延後載入的狀態與首次命令。
`WindowedSpacingUsesTheHostResourceWithoutOwningADefault` 檢查兩個動態間距與主應用程式資源替換。
凍結比較字典直接複製兩段來源，保留原始 key 與 `NfcSpace8`，僅改寫模型命名空間以供編譯。
其來源獨立於新範本，且不包含產品列控制樹。

`PagerStylesResolveWithoutHostClasses` 在應用程式與視窗均未定義三個舊主應用程式 class 時載入兩個範本。
它檢查角色控制範本、色盤 brush、停用狀態與 Caption 的三個資源。
執行時替換 Caption 資源，family、字級與字重皆會更新。

`ReportPagerGeometryTests` 與 `ReportPagerCoreThemeGeometryTests` 保留未修改的凍結來源字典，作為獨立證據。
測試僅在記憶體中遷移凍結控制項的按鈕 class 與 Caption 屬性。
隨後每個視覺屬性與量測值都必須與編譯後的 Core 控制樹完全相同。
比較不略過幾何、字型、class 或任何子控制項。
這證明範本幾何在核准的樣式遷移後保持不變。
此比較不將未套用角色的 Fluent 按鈕與 Core 角色按鈕視為相同。

Core Theme 檢查載入 `ThemeTokens.axaml`、`ButtonStyles.axaml`、`ScrollStyles.axaml` 與 `FontRoles.axaml`。
Fluent 提供基本控制項佈景。
每次檢查使用 960 × 180 DIP 視窗、scaling 1.0、手動視窗大小與版面取整。
分頁寬度涵蓋 240 與 960 DIP。
邊界輸入在同一視窗中使用 336 DIP。
斷言保留兩個 8 DIP 視窗間距、累積分頁邊距、10 DIP 欄間距與等寬 star 欄。
Neutral 按鈕保留既有角色的 32 DIP 高度、`14,0` padding、1 DIP 框線與佈景圓角。
短、長拉丁標籤使用內嵌 Inter，不使用字型模擬且不得缺少 glyph。
解析後字型 stream 的 SHA-256 必須與內嵌 `Inter-Regular.ttf` 相同。
雙語繫結與無障礙檢查仍保留英文及繁體中文標籤。
導覽檢查涵蓋首頁、中間頁、末頁、停用端點與反向導覽。
邊界檢查涵蓋空來源、單列、完整、相鄰與最大批次輸入。

`CaptionTypographyRecordsBeforeAndAfterMeasurements` 記錄預期的 13 至 11 DIP 狀態字級變更。
它在相同 neutral 按鈕角色下，量測未改寫的凍結狀態文字及 Core Caption。
兩者皆使用相同內嵌 Inter Regular bytes 與 Normal（400）字重。
工具採用時，依[字型流程](Fonts.zh-TW.md)與[佈景流程](Theme.zh-TW.md)記錄前後影像。

下列量測使用短英文標籤、960 DIP 分頁寬度、內嵌 Inter Regular 與版面取整。
凍結狀態文字繼承既有 family，字級為 13 DIP。
Core 使用 Caption family，字級為 11 DIP。
兩者字重皆為 Normal（400）。
Caption family 資源值為 `avares://Avalonia.Fonts.Inter/Assets#Inter`。

| 狀態文字 | 變更前 DesiredSize | 變更後 DesiredSize | 變更前 baseline | 變更後 baseline | 變更前分頁高度 | 變更後分頁高度 |
| --- | --- | --- | ---: | ---: | ---: | ---: |
| `Showing 4/9` | 78 × 16 DIP | 66 × 14 DIP | 12.59375 DIP | 10.65625 DIP | 32 DIP | 32 DIP |
| `Showing 1-4 of 9` | 105 × 16 DIP | 89 × 14 DIP | 12.59375 DIP | 10.65625 DIP | 56 DIP | 54 DIP |

兩個量測控制樹皆使用 neutral 按鈕角色，以單獨比較 Caption 變更。
原始凍結控制項在此 headless 應用程式中沒有相符的主應用程式 selector。
其 Fluent 按鈕高度為 29 DIP，padding 為 `8,5,8,6`，圓角為 3 DIP，最小高度為零。
角色遷移使用既有 `actionNeutral` 幾何：32 DIP 高度、`14,0` padding、佈景圓角與 32 DIP 最小高度。
角色本身保持不變。
範本邊距、間距、對齊與欄定義保持不變。

執行量測測試時設定 `NVT_PAGER_IMAGES_DIR`，即可儲存六張 960 × 180 PNG 畫面，並輸出 SHA-256。
`before` 畫面保留沒有主應用程式 selector 的原始凍結控制項。
`before-caption` 畫面僅遷移 neutral 按鈕角色。
`after` 畫面渲染實際發布的 Core 範本。
比較 `before-caption` 與 `after`，即可檢視預期的字型變更。

套件還原完成後，於儲存庫根目錄執行：

```text
dotnet build Nvt.Core.sln --no-restore
dotnet test Nvt.Core.sln --no-build
```

## 已知差異

命名空間改為 `Nvt.Core.ReportList`。
四個型別改為 public。
其建構函式與必要成員改為 public。
實作拆成四個來源檔案。
加入著作權標頭與 XML API 文件。
判斷式、常值、訊息與方法主體保留凍結來源的行為。
`ObjectReadOnlyList<T>` 是 Avalonia 分頁模型的 internal 型別，不新增公開集合擁有者。
兩個模型及其建立／導覽成員在 `Nvt.Core.Avalonia.ReportList` 改為 public。
語言分支改為不可變注入標籤與格式化函式；null 標籤與標籤內的 null 成員，都在凍結的來源與每頁大小驗證後拒絕。
凍結模型的通知順序與 Toolkit 命令行為保持不變。
分頁範本與這些模型分開。
分頁擷取重新命名兩個範本 key、模型命名空間與固定視窗間距資源 key。
樣式遷移以 `actionNeutral` 按鈕、明確的 Caption 字型資源與次要狀態文字色 `NfcTextMutedBrush`，取代三個主應用程式 class。
原始延後載入資源作用範圍仍由呼叫端擁有，Core 不主動載入資源。
範本不新增 C# 狀態欄位，也不要求分頁模型變更。

## NFC 擁有範圍與採用

NFC 保留報表列模型與視窗導覽政策。
NFC 保留記憶體涵蓋投影與互動狀態建構。
共用的替換集合供 `MergeCoverageSegments` 使用。
共用的替換集合也供 `ReplaceCoverageSegments` 使用。
共用的替換集合也供 `CtrlRamOverview` 使用。
MessageCenter 的被動活動投影不屬於此模組。
後續使用者必須共用同一個替換集合實作。
NFC 採用時必須鎖定確切 Core revision 或套件版本。
NFC 於建置時透過 `core-packages.json` 下載經驗證的版本化套件。
使用精確 `[x]` 版本、locked restore，以及限制至套件下載資料夾的來源對應。
Manifest 記錄各套件的 Release tag 與 SHA-256；Core 與 NFC 保持各自版本化發布。
所有呼叫端使用已鎖定的套件，且等效可執行檢查保留凍結的值、身分、具現化與通知後，才刪除 NFC 的本地泛型集合、分頁模型與 object 轉接器。
所有報表與共用記憶體 Reset 消費者皆須改用同一個集合擁有者。
NFC 保留獨立標籤工廠、ShellLanguage 對應、列工廠、報表 DTO、schema、匯出、非同步提供者、報表歷史與產品導覽政策。
MessageCenter 保留獨立報表歷史表格。
NFC 既有功能與發布測試須對照凍結基準執行。
比對內容須包含完整值、列身分、具現化數量與通知。
Core 分頁範本測試涵蓋編譯後結構、繫結、命令、無障礙及 Core Theme 下的幾何。
NFC 採用時依 UI snapshot 零差異規則取得像素證據：NFC 畫面採用前後的解碼後像素差異必須為零。
Core 片段測試無法證明產品 UI 的像素結果，也不載入 NFC 樣式或比較解碼後的 NFC 像素。
比對時固定 OS、實際字型、DPI、佈景、renderer、viewport、motion、input、time 與 IDs，並記錄各產物的 SHA-256。
適用時比較完整值、事件軌跡與輸出 bytes，並保留八個既有字型值。
NFC 既有的產品影像產生測試位於 `tests/NvtFwCombiner.UiSmoke.Tests/`，設定 `NFC_VISUAL_OUTPUT_DIR` 時會儲存畫面：

| NFC 測試 | 凍結基準擷取的畫面 |
| --- | --- |
| `ReportChangesLayoutTests.ChangedRangeCardsReserveAStableScrollbarGutter` | 1440 × 900 的 Report modal Changes 工作區，涵蓋明／暗佈景與英文／繁體中文；另擷取明色英文的 CRC-cause 畫面。 |
| `ReportHistoryControlTests.DpWarningHistoryShowsRecordedLengths` | 1536 × 864、明色英文的報表歷史與開啟後的報表檢視。 |
| `ReportHistoryControlTests.HistoryTrashDeletesOnlyTargetAndPersists` | 寬度 1920 與 1024、高度 850 的報表歷史列，涵蓋來源宣告的佈景／語言配對。 |
| `RunReportsListTests.RunReportsShowsDirectListAndFullWidthNavigation` | Message Center Run Reports 清單：1635 × 962 的明色英文與 1024 × 768 的暗色繁體中文。 |

分頁採用時，NFC 的前後 snapshot 配對比較實際 Report modal 的累積分頁集合（輸出差異摘要與 Audit 清單，包含載入更多及全部載入狀態），以及 Hex Editor 變更區塊固定視窗清單（首頁、中間頁、末頁、兩端停用狀態，以及主應用程式隱藏零頁／單頁分頁導覽的情況）。
各配對須使用相同佈景／語言及環境，並要求解碼後像素差異為零。
凍結 NFC 來源沒有針對這兩個分頁狀態矩陣的專用影像產生測試；上列較廣的畫面擷取不能證明其像素一致性。
NFC 統一擁有這些採用擷取，以及 `XamlControlStyleContractTests.ReportDetailCollectionsUseBoundedPagerBindings`、`XamlControlStyleContractTests.HexEditorInspectorUsesCompactTopAlignedLayout`、`ReportWindowedListViewModelTests` 與 `RunAndHexEditorTests.HexEditorBoundsFragmentedChangedBlockProjection`。
後者提供呼叫端／模型契約，並非儲存的 UI snapshot。

NFC 保留報表字典中的 `ReportPagerTemplate` 別名與 Hex Editor 資源作用範圍中的 `HexEditorChangedBlockPagerTemplate` 別名，直到所有呼叫端能在原有延後載入作用範圍使用共用 keyed 範本。
NFC 完成最終共用 UI 匯入後，必須實際載入別名，確認控制樹、量測、無障礙、命令行為及解碼後像素零差異，才刪除兩個本地分頁控制樹。
來源列範本與全部產品呼叫端繫結保留在 NFC。
記錄比較產物 SHA-256 與共用環境 manifest；片段測試不代表完整產品一致性。
