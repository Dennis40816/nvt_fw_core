[English](Inputs.md) | [中文](Inputs.zh-TW.md)

# Inputs

`NumberScrubber` 是十進位數值文字輸入控制項，具有無圖示的拖曳邊框，並可透過 Alt 加滑鼠滾輪調整。程式碼位於 `src/Nvt.Core.Avalonia/Inputs/`，命名空間為 `Nvt.Core.Avalonia.Inputs`。支援上下限、步長吸附、唯讀輸入及混合值。拖曳區域沒有字形或圖示相依性。 提交路徑與即時編輯路徑以同一個 private 方法解析文字並寫入 `Value`。

## 公開 API 與使用方式

`LargeChange` 與 `LargeChangeProperty` 已移除，因為它們從未影響輸入行為。
目前支援的十一個樣式屬性保留型別與預設值。
`Value` 保留 `BindingMode.TwoWay`。其他屬性保留原有的預設繫結中繼資料。

| 屬性 | 型別 | 預設值 | 行為 |
| --- | --- | --- | --- |
| `Value` | `decimal` | `0m` | 目前數值；外部賦值會限制範圍，但不吸附步長。 |
| `Minimum` | `decimal` | `decimal.MinValue` | 包含端點的下限。 |
| `Maximum` | `decimal` | `decimal.MaxValue` | 包含端點的上限。 |
| `SmallChange` | `decimal` | `1m` | 文字吸附與滾輪／拖曳步長；非正值停用吸附及步進。 |
| `FormatString` | `string` | `"0.###"` | 使用不變文化的顯示格式；空字串或純空白使用不變文化的預設格式。 |
| `RequireAltForWheel` | `bool` | `true` | 滾輪調整是否需要 Alt。 |
| `SnapToStep` | `bool` | `true` | 將文字數值取整到 `SmallChange` 的倍數，滾輪／拖曳步數取整為整數，中點皆向遠離零的方向取整。 |
| `ScrubPixelsPerStep` | `double` | `6.0` | 每個拖曳步長所需的垂直像素，有效最小值為 1。 |
| `IsReadOnly` | `bool` | `false` | 文字框設為唯讀、停用拖曳區域命中測試，並拒絕滾輪及開始新拖曳。按 Enter 或失去焦點時，依 `Value` 更新顯示，不解析顯示文字或將數值吸附至步長。 |
| `IsMixed` | `bool` | `false` | 顯示 `*`；取得焦點時清空文字，不改變數值或此旗標。 |
| `ScrubHint` | `string?` | `null` | 新增屬性：拖曳區域工具提示；null 或空字串代表沒有提示，純空白則保留。 |

主程式載入原有的 Avalonia 文字框佈景主題、既有 `Theme/ThemeTokens.axaml` 資源字典及 `Inputs/InputsStyles.axaml` 樣式，使用 `avares://Nvt.Core.Avalonia/` 資源 URI。樣式只保留此控制項及其 `numberScrubber`、`numberScrubberInput`、`numberScrubberSpin`、`focused` 類別的原有基本規則。NFH 的 `panelForm`、`panelFormField`、`settingsPage` 版面情境規則保留在 NFH。不需要新增佈景主題鍵值。

`ThemeTokens.axaml` 另外提供 `Nvt.NumberScrubber.BorderThickness`（`1`，外框）與 `Nvt.NumberScrubber.SpinBorderThickness`（`1,0,0,0`，拖曳區旁的線）。兩者都是即時的 `Thickness` 資源。`inlineInput` 樣式沿用自己的 `Nvt.Input.Inline.BorderThickness`，不畫拖曳區的線。

焦點在內部的文字框。控制項會把自己的 `AutomationProperties.Name` 傳給這個文字框，螢幕閱讀器才讀得到名稱。

解析使用 `decimal.TryParse`、`NumberStyles.Float` 及 `CultureInfo.InvariantCulture`。接受前後空白、正負號及指數；拒絕千分位分隔符號及文化特定的小數逗號。空白、無效及超出 decimal 範圍的文字不改變 `Value`。編輯期間，每次可解析的文字變更都立即正規化至步長並限制範圍，同時保留輸入文字。按 Enter 或失去焦點時，只有可編輯的欄位會提交文字。兩種情況都會依目前數值更新顯示。按 Escape 會更新顯示，保留所有即時數值變更。按 Enter 或 Escape 都不結束編輯，失去焦點才結束。`IsMixed` 不會自動清除。

滾輪使用實際垂直差值，可要求 Alt。垂直差值為零時忽略。
啟用 `SnapToStep` 時，若下一次滾動方向相同，控制項會沿用取整後的餘量。觸控板連續送出十次 `0.1`，數值合計增加一個 `SmallChange`。第五次達到半步就會調整，後五次補足同一步。
反向滾動、編輯文字、變更 `SmallChange` 或切換 `SnapToStep` 都會清除餘量。停用吸附時，每次都直接依垂直差值調整。
符合條件的非零滾輪事件會標記為已處理，即使取整後差值為零或 `SmallChange` 非正。

左鍵按下開始拖曳、擷取指標並讓文字框取得焦點。
向上移動會從拖曳起始數值增加。水平移動無影響。
放開或失去指標擷取會結束拖曳。文字框仍有焦點時保留 focused 類別。
Page Up 與 Page Down 仍不會標記為已處理，也不會改變數值。

啟用吸附時，滾輪與拖曳會先將步數取整，再把結果限制在上下限內。控制項不會把自己更新的顯示文字當成新輸入重新解析。
例如，起始值為 `99`、`SmallChange = 3`、`Maximum = 100` 時，向上調整一步後，畫面與繫結值都會維持在 `100`。手動輸入 `100` 時，數值仍會吸附到 `99`。

### 大步長遷移

升級時移除下列參照：

- `LargeChange` 的 XAML 屬性、繫結、賦值及讀取。
- 樣式屬性程式碼中的 `LargeChangeProperty` 參照。
- 反射程式碼中的 `get_LargeChange` 與 `set_LargeChange` 參照。

`SmallChange` 仍控制文字吸附、滾輪步進及拖曳步進。
需要的大步長行為應保留在主程式配接器或既有的主程式控制項。

### 範圍更新

呼叫端必須在每次賦值後維持 `Minimum <= Maximum`。
CLR setter、`SetValue`、XAML 與繫結保留既有的不驗證範圍契約。
每次上下限變更都立即限制 `Value`，但不吸附步長。
屬性儲存仍接受顛倒的上下限。
限制範圍時先檢查下限，再檢查上限。
顛倒的上下限可能使數值在兩端點之間反覆限制。呼叫端不得提供顛倒的上下限。
控制項沒有原子範圍更新方法。
在驗證回呼中拒絕顛倒範圍的做法已撤回：回呼沒有控制項實例，且被拒絕的繫結更新會使來源與目標分離。強制回呼（coerce）有實例，`RangeBase` 就用它讓 `Maximum` 不小於 `Minimum`。這個做法尚未評估。它改變行為但不改變 API，所以 1.x 仍可加入。

向上移動範圍時，先擴大 `Maximum`，再提高 `Minimum`：

```csharp
var input = new NumberScrubber { Minimum = 0m, Maximum = 10m, Value = 4m };
input.Maximum = 20m;
input.Minimum = 15m;
// Value 現在為 15。
```

將此範圍向下移動時，先降低 `Minimum`，再降低 `Maximum`：

```csharp
input.Minimum = -20m;
input.Maximum = -10m;
// Value 現在為 -10。
```

`SetValue` 呼叫與繫結來源更新也使用相同順序。
獨立繫結必須依有效順序發布上下限。更新兩個來源屬性不會讓目標更新成為原子操作。
XAML 可以初始化有效的有限範圍：

```xml
<inputs:NumberScrubber Minimum="0" Maximum="10" Value="4" />
```

已評估並撤回範圍拒絕規則，因為尚未證明繫結一致性。
無視窗的拋出例外強制轉換探針，在拒絕 CLR 與 `SetValue` 賦值後保留有效上下限。
被拒絕的繫結來源更新卻保留來源 `11` 與目標 `0`，而且沒有向外傳遞例外。
擴大另一端上下限並呼叫 `CoerceValue` 後，兩者仍不相同。
後續有效來源更新可以恢復。這些證據無法建立一致的拒絕契約。
探針沒有改變正式範圍行為，也不屬於函式庫的一部分。

## Core 數值規則

`src/Nvt.Core/Inputs/` 的 `Nvt.Core.Inputs.DecimalInputRules` 持有不相依於 Avalonia 的數值決策。控制項保留公開 API 與 UI 生命週期，將文字、數值設定及向上拖曳距離傳給以下五個靜態方法：

| 方法 | 結果與行為 |
| --- | --- |
| `TryParseText(text, step, snapToStep, minimum, maximum, out value)` | 以不變文化的 Float 語法解析，依設定吸附至最近的步長倍數，中點向遠離零方向取整，再限制範圍。空白、無效或超出 decimal 範圍的文字回傳 false。非正步長略過吸附。 |
| `Clamp(value, minimum, maximum)` | 不取整，只限制範圍，先檢查下限。外部 `Value` 及上下限變更使用此方法。 |
| `ApplySteps(startValue, steps, step, snapToStep, minimum, maximum)` | 依設定取整步數、乘以步長、加至起始值，再限制範圍。回傳 `decimal?`；非正步長或差值為零時回傳 null，表示不發布結果。 |
| `ApplyDrag(startValue, deltaPixels, pixelsPerStep, step, snapToStep, minimum, maximum)` | 以 `Math.Max(1.0, pixelsPerStep)` 將向上位移轉為步數，再使用同一套步進運算。非正步長回傳 null；差值為零仍回傳限制後的起始值，讓控制項更新文字。 |
| `Format(value, format)` | 使用不變文化格式化；null、空字串與純空白格式使用 decimal 預設格式。 |

文字提交與即時編輯共用 `TryParseText`。啟用吸附時，控制項會用內部方法 `RoundSteps` 算出要傳給 `ApplySteps` 的滾輪步數，並將差額存為滾輪餘量。文字輸入和 `ApplyDrag` 也使用相同的取整規則。鍵盤 Enter 使用文字提交；沒有鍵盤步進路徑，Page Up／Down 仍不處理。decimal 除法、乘法與加法仍在限制範圍前溢位。拖曳距離轉換仍在非正步長檢查之前，包含轉換溢位。不新增飽和運算、範圍驗證、設定物件或獨立公開吸附方法。

本次重構的基準為 `Dennis40816/nvt_fw_core`，參照 `origin/main`，完整提交 `0e9214f711367103400057be3bce1ecba5dbb2f7`。數值來源路徑為 `src/Nvt.Core.Avalonia/Inputs/NumberScrubber.ValueFormatting.cs`，以及同目錄的 `NumberScrubber.Input.cs`、`NumberScrubber.Scrub.cs`。`NumberScrubber.Properties.cs` 改由 Core 處理外部裁切。

純 xUnit 案例位於 `tests/Nvt.Core.Tests/Inputs/DecimalInputRulesTests.cs` 與 `DecimalInputRulesSteppingTests.cs`。測試遷移如下：

- `FormattingKeepsLiteralDisplay` 從 UI 專案移至 `DecimalInputRulesTests`，保留 `de-DE` 下六種格式及精確顯示：`0.###`、`0.00`、`+0.0;-0.0;0`、`0.00E+00`、空字串與兩個空白。UI 專案保留 `0.00` 與兩個空白兩個顯示案例，確認控制項有傳入格式字串。
- `SnapAndClampKeepLiteralBoundaries` 的全部 14 個數值案例都位於 Core 同名測試。UI 測試保留步長 `0.5` 下的 `1.25`、`1.26`、`-1.26`，以及步長 `0` 下的 `1.25` 四例，檢查尚未提交的文字及 Enter 提交。其餘 10 筆 UI 資料移至 Core：步長 `0.5` 下的 `1.24`、`-1.24`、`-1.25`、`0.25`、`-0.25`；步長 `1` 下的 `999`、`-999`；步長 `-1` 下的 `1.25`；步長 `1` 下的 decimal 兩端點。
- 不刪除其他 UI 測試。解析／編輯回饋、端點發布與溢位後保留狀態仍有 UI 測試。焦點、指標擷取、滾輪處理狀態、拖曳起點、事件順序及格式化回饋保留 UI 涵蓋。新增兩個 UI 測試，鎖定取整後差值為零與非正步長時尚未提交文字的發布行為。Core 另涵蓋上述數值矩陣、零差值差異、停用吸附、先檢查下限及轉換／乘法／加法溢位。

變更的 UI 邊界測試將初始化賦值分行，修正既有的 `FORMAT:WHITESPACE` finding（`cee42239...`）。另外三個 NumberScrubber baseline 成員的陳述式保持不變。未修改 `eng/code-health/` 下任何檔案。

## 內部狀態

可為 null 的 `ScrubSession` 保存拖曳起始座標與起始數值。放開或失去指標擷取時清除該工作階段。
拖曳期間第二個指標按下會取代目前工作階段，從目前座標與數值重新開始，並擷取該指標。
停用、焦點變更及外部數值或範圍變更仍保留已擷取的拖曳，與既有行為相同。
控制項參照、編輯狀態與拖曳狀態皆由 UI 執行緒持有。

編輯旗標仍保留，因為失焦時先提交，再結束編輯。數值觀察者必須在格式化前看到尚待提交的文字。
路由焦點事件控制此旗標。改由 `IsFocused` 推導會改變提交通知及路由事件的行為。

## 凍結來源

父儲存庫：`Dennis40816/nvt-freeform-helper`；參照：`1.3.x`；完整提交：`e01e07a361b8dc264a06b3741f40274feeeace2d`。來源使用 Avalonia 11.3.12 與 xUnit 2；Core 使用 Avalonia 12.1.1 與 xUnit v3。所有來源讀取都取自此提交。

擷取檔案：

- `src/FreeformHelper.UI/Controls/NumberScrubber.axaml`
- `src/FreeformHelper.UI/Controls/NumberScrubber.axaml.cs`
- `src/FreeformHelper.UI/Controls/NumberScrubber.Properties.cs`
- `src/FreeformHelper.UI/Controls/NumberScrubber.Input.cs`
- `src/FreeformHelper.UI/Controls/NumberScrubber.Scrub.cs`
- `src/FreeformHelper.UI/Controls/NumberScrubber.ValueFormatting.cs`
- `src/FreeformHelper.UI/Styles/Controls.Form.axaml` — 僅 NumberScrubber 及其組成部分的基本規則。其 `panelForm`、`panelFormField` 情境規則保留在 NFH。
- `src/FreeformHelper.UI/Styles/Controls.Settings.axaml` — 不擷取。其 `settingsPage` 情境規則保留在 NFH。

輔助證據：`src/FreeformHelper.UI/Styles/Tokens.axaml` 提供凍結的字面 token 值；`tests/FreeformHelper.Tests/UI/Smoke/HeadlessUiSmokeTests.cs` 提供既有工具提示涵蓋。已搜尋完整凍結測試樹中的 `NumberScrubber`，唯一引用位於 `RightWorkflowStep3View_TargetCapTooltipUsesCurrentNotchAndEmsCaps`。此測試檢查整個控制項的產品工具提示，並非拖曳區域提示。Core 使用合成文字移植通用的文字／型別／開啟斷言，另行測試 `ScrubHint`。

## 樣式 token 對應

以下列出所有從 NFH token 對應到既有 Core token 的項目。所有 Core 資源參照都使用 `DynamicResource`。

| NFH token | Core token |
| --- | --- |
| `BrushBgSurface` | `NfcSurfaceBrush` |
| `BrushBorderMuted` | `NfcBorderMutedBrush` |
| `BrushBgInteractivePressed` | `NfcSelectionSurfaceBrush` |
| `BrushAccent` | `NfcAccentBrush` |
| `BrushBorderStrong` | `NfcBorderBrush` |

`NumberScrubber` 的外框使用 `NfcBorderBrush`。它對頁面底色的對比在 Light 為 3.6:1 以上，在 Dark 為 3.9:1 以上，欄位邊界因此達到非文字 3:1 的下限。拖曳區前方的分隔線仍使用 `NfcBorderMutedBrush`。

`NumberScrubber` 也支援 `InlineInputStyles.axaml` 的選用 class `inlineInput`。沒有這個 class 時外觀不變。狀態、握把與必要的載入順序見 [Theme](Theme.zh-TW.md)。

## 驗證與 NFH 採用

`tests/Nvt.Core.Tests/Inputs/` 的純 xUnit 測試不需要 UI 工作階段，鎖定解析、格式化、吸附、上下限、步進／拖曳運算與溢位。`tests/Nvt.Core.Avalonia.Tests/Inputs/` 的無視窗特徵測試重用既有 `ThemeTestApplication`，保留 `en-US`、`de-DE`、`zh-TW` 下的解析與編輯回饋、即時數值變更序列、Enter／Escape 的處理狀態、實際失焦、混合值焦點、滾輪修飾鍵／小數差值、拖曳像素步數、實際指標擷取／失去擷取、唯讀行為、獨立工具提示，以及編譯後的明暗基本樣式。

設定 `AVALONIA_TELEMETRY_OPTOUT=1` 後執行：

```text
dotnet build Nvt.Core.sln --no-restore
dotnet test tests/Nvt.Core.Tests/Nvt.Core.Tests.csproj --no-build --filter "FullyQualifiedName~Nvt.Core.Tests.Inputs"
dotnet test tests/Nvt.Core.Avalonia.Tests/Nvt.Core.Avalonia.Tests.csproj --no-build --filter "FullyQualifiedName~Nvt.Core.Avalonia.Tests.Inputs"
```

採用時，NFH 設定 `ScrubHint="Drag or Alt + mouse wheel to adjust"`，並採用 Core 的色彩。NFH 只保留自己的 `panelForm`、`panelFormField`、`settingsPage` 情境樣式，並附上前後對照圖片。執行 NFH 的 `HeadlessUiSmokeTests` 測試組，特別是 `RightWorkflowStep3View_TargetCapTooltipUsesCurrentNotchAndEmsCaps`、`SharedTooltipStyle_CanOpen_Headless`、`SharedTooltipStyle_StringTooltipUsesTooltipForegroundTextBlock_Headless` 及兩個 `FreeformHelperView` 版面測試。對凍結 NFH 控制項及採用後的 Core 控制項重現 Core 特徵測試案例。

每次編輯及事件派送後，比較字面 `Value`、顯示文字與有序 `ValueProperty` 變更。包含步長 `0.5` 下的 `1.24`、`1.25`、`-1.25`、上下限 `-1.3..1.3`、格式 `0.###` 下的 `12.3456`、步長 `1`、`0.1`、`10` 下的 decimal 兩端點、無效分隔符號、混合值焦點、空輸入、Enter、Escape 及失焦。比較滾輪差值 `0`、`0.49`、`0.5`、`-0.5`、`1`、`-1`，含有／沒有 Alt 及兩種 Alt 政策；比較每步六像素下的 `±3`、`±6`、`±12` 像素拖曳、失去擷取、放開、唯讀及擷取期間變更唯讀。比較已處理旗標、焦點／類別、擷取目標、唯讀／命中測試狀態及保持不變的混合值旗標，包含保留的溢位例外。

數值及事件行為必須與凍結版 NFH 一致，只有啟用 `SnapToStep` 時有兩項例外。

1. 連續滾動方向相同時，Core 會累積滾輪的小數步數。
2. 無論是否觸及上下限，Core 都會保留每次滾輪或拖曳調整的結果，不會再將顯示值吸附到步長的整數倍。例如，宿主設定 `Value = 10` 和 `SmallChange = 3`，控制項取得焦點後向上調整一步，`Value` 會維持在 `13`。

NFH UI 快照可能因佈景主題／字型對應及選用提示而改變。採用 PR 附上相同作業系統、字型、DPI、佈景主題及控制項狀態的前後圖片；圖片補充行為證據。本次擷取不包含 NFH 採用。

## 已知差異

- 命名空間、版權標頭及公開 XML 文件屬於 Core。控制項保留 partial 檔案切分，數值運算改置於 `Nvt.Core.Inputs.DecimalInputRules`。
- Avalonia 12 以 `FocusChangedEventArgs` 取代 `GotFocusEventArgs`，只調整焦點處理函式的參數型別。繫結模式參照匯入 `Avalonia.Data` 命名空間，避免與 `Nvt.Core.Avalonia` 衝突。
- 硬編碼的產品工具提示改為唯一選用屬性 `ScrubHint`。省略來源 XAML 未使用的命名空間，不匯入 NFH 圖示資源。
- 透過上表以 Core 既有色彩取代 NFH token，因此視覺快照可能不同。以下型別值沒有合適的既有 Core token，保留字面值，不新增鍵值：

| NFH token | 保留字面值 |
| --- | --- |
| `FormControlHeight` | `30` |
| `BorderThin` | `1` |
| `RadiusMd` | `10` |
| `Inset6_2` | `6,2` |
| `BorderRightThin` | `1,0,0,0` |
| `SpinButtonWidth` | `6` |
| `RadiusRightMd` | `0,10,10,0` |

保留而超出任務摘要的來源細節：正規化及滾輪／拖曳 decimal 運算可能在限制範圍前拋出 `OverflowException`，不新增飽和運算。已擷取拖曳期間變更唯讀不會取消拖曳，且程式變更已取得焦點的唯讀輸入文字仍會更新數值。唯讀輸入不理會只是顯示控制項自己最後寫入文字的佇列變更。可編輯欄位仍在編輯時，格式化可排入另一次即時解析：停用吸附且格式為 `0.###` 時，對 `12.3456` 按 Enter 或 Escape，佇列文字事件處理完後數值／文字為 `12.346`；失焦在這些事件前結束編輯，保留數值 `12.3456`，文字為 `12.346`。不新增上下限與步長選項驗證。

## 保留於 NFH 的內容

產品文字、產品專用工具提示、`panelForm`、`panelFormField` 與 `settingsPage` 情境樣式、UI 快照基準、其他全部控制項及圖示、設定與 view-model 繫結皆保留於 NFH。本模組不新增設定抽象、圖示系統、其他可設定文字或採用變更。沒有未解決的 API 問題；NFH 採用證據仍需由其自己的 PR 提供。
