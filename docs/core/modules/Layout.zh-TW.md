[English](Layout.md) | [中文](Layout.zh-TW.md)

# Layout

## 用途與公開 API

`src/Nvt.Core/Layout/`（命名空間 `Nvt.Core.Layout`）負責換行、末列平衡與項目位置計算。已搜尋 Core 的換行規劃器及數值尺寸／座標型別，沒有符合此契約的既有型別，因此使用數值 tuple，避免另增幾何型別。

- `BalancedWrapLayout.Calculate(IReadOnlyList<(double Width, double Height)> itemSizes, double availableWidth, double itemSpacing, double lineSpacing, bool balanceLastRow)` 回傳 `WrapLayoutPlan`。所有參數由面板傳入，不重複定義預設值。
- `WrapLayoutPlan.Positions` 是依輸入順序排列、自有儲存空間的唯讀 `(double X, double Y)` 清單；`Width` 與 `Height` 為總尺寸。計畫沒有公開建構函式，也不保留輸入尺寸或列資料。
- 可用寬度為 NaN、正無限或負無限時皆視為無限寬；有限負值視為零。其他尺寸與間距直接使用輸入值，包含零尺寸、負間距與非有限間距。空輸入一律回傳零尺寸。
- 寬度比較、列寬逐次累加、平衡時的減法、位置遞增與總高度加總，都保留原本的浮點運算順序。總高度先加總列高再加入所有列間距；位置則逐列累加列高與間距。

唯一的使用者是 [Primitives](Primitives.zh-TW.md) 的 `BalancedWrapPanel`。面板量測子項目、傳入其尺寸，再依回傳的計畫排列。

## 來源

擷取基準：儲存庫 `Dennis40816/nvt_fw_core`、ref `origin/main`、完整 commit `0e9214f711367103400057be3bce1ecba5dbb2f7`，擷取自 `src/Nvt.Core.Avalonia/Primitives/BalancedWrapPanel.cs`。

## 驗證

[`BalancedWrapLayoutTests`](../../../tests/Nvt.Core.Tests/Layout/BalancedWrapLayoutTests.cs) 以一般 xUnit 測試與合成尺寸檢查排列計畫。從面板測試搬來的案例與執行指令列在 [Primitives](Primitives.zh-TW.md#驗證)。
