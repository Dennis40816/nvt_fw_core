[English](Layout.md) | [中文](Layout.zh-TW.md)

# Layout

## 用途與公開 API

`src/Nvt.Core/Layout/`（命名空間 `Nvt.Core.Layout`）負責換行、末列平衡與項目位置計算。已搜尋 Core 的換行規劃器及數值尺寸／座標型別，沒有符合此契約的既有型別，因此使用數值 tuple，避免另增幾何型別。

- `BalancedWrapLayout.Calculate(IReadOnlyList<(double Width, double Height)> itemSizes, double availableWidth, double itemSpacing, double lineSpacing, bool balanceLastRow)` 回傳 `WrapLayoutPlan`。所有參數由面板傳入，不重複定義預設值。
- `WrapLayoutPlan.Positions` 是依輸入順序排列、自有儲存空間的唯讀 `(double X, double Y)` 清單；`Width` 與 `Height` 為總尺寸。計畫沒有公開建構函式，也不保留輸入尺寸或列資料。
- 可用寬度為 NaN、正無限或負無限時皆視為無限寬；有限負值視為零。其他尺寸與間距直接使用輸入值，包含零尺寸、負間距與非有限間距。空輸入一律回傳零尺寸。
- 寬度比較、列寬逐次累加、平衡時的減法、位置遞增與總高度加總，都保留原本的浮點運算順序。總高度先加總列高再加入所有列間距；位置則逐列累加列高與間距。

依輸入順序換行；啟用平衡時，若末列只有一項、前列不只一項，且移入後放得下，便將前列最後一項移到末列最前方。只處理最後兩列。

## 來源

純數值排列擷取基準：儲存庫 `Dennis40816/nvt_fw_core`、ref `origin/main`、完整 commit `0e9214f711367103400057be3bce1ecba5dbb2f7`，擷取自 `src/Nvt.Core.Avalonia/Primitives/BalancedWrapPanel.cs`。

## 驗證

以下七個測試從 `tests/Nvt.Core.Avalonia.Tests/Primitives/BalancedWrapPanelTests.cs` 搬至 `tests/Nvt.Core.Tests/Layout/BalancedWrapLayoutTests.cs`，保留原輸入、總尺寸、固定位置與方法名稱：

`OneRowKeepsChildSizesAndHorizontalSpacing`, `SeveralRowsUseTheirOwnMaximumHeights`, `BalancedLastRowMovesPreviousLastChildAndRecalculatesHeight`, `DisabledBalancingKeepsUnbalancedLastRow`, `BalancingLeavesEarlierRowsUnchanged`, `BalancingDoesNotMoveAChildThatCannotFit`, `BalancingKeepsSingleChildPreviousRow`.

預期值依凍結演算法推導；下表格式為 `(x, y, width, height)`，依輸入順序排列。除另有註明外，項目間距為 5、列間距為 7，且啟用平衡。

| 情境 | 可用寬度；子項目尺寸 | 固定預期矩形；期望尺寸 |
|---|---|---|
| 單列 | 100；`20x10, 30x20, 10x15` | `(0,0,20,10), (25,0,30,20), (60,0,10,15)`；`70x20` |
| 多列，寬度恰好符合 | 65；`30x10, 30x20, 30x15, 30x25, 30x12, 30x18` | `(0,0,30,10), (35,0,30,20), (0,27,30,15), (35,27,30,25), (0,59,30,12), (35,59,30,18)`；`65x77` |
| 最後一列只有一項，啟用平衡 | 70；`20x10, 20x12, 20x30, 20x15` | `(0,0,20,10), (25,0,20,12), (0,19,20,30), (25,19,20,15)`；`45x49` |
| 相同輸入，停用平衡 | 70；相同子項目 | `(0,0,20,10), (25,0,20,12), (50,0,20,30), (0,37,20,15)`；`70x52` |
| 只平衡最後兩列 | 70；七個 `20x10` 子項目 | `(0,0,20,10), (25,0,20,10), (50,0,20,10), (0,17,20,10), (25,17,20,10), (0,34,20,10), (25,34,20,10)`；`70x44` |
| 欲移動的子項目放不下 | 60；`20x10, 30x20, 60x15` | `(0,0,20,10), (25,0,30,20), (0,27,60,15)`；`60x42` |
| 前一列只有一項 | 50；`40x10, 40x20`；列間距 3 | `(0,0,40,10), (0,13,40,20)`；`40x33` |

例如四個子項目的平衡情境，先形成 `[1,2,3]` 與 `[4]` 兩列。移動子項目 3 後，列高度變成 12 與 30，因此第二列從 `12 + 7 = 19` 開始，期望高度為 `12 + 7 + 30 = 49`。停用平衡時，列高度保持 30 與 15，因此第二列從 37 開始，期望高度為 52。

沒有刪除任何測試案例。數值測試另涵蓋零尺寸、空輸入、NaN／負值／零／無限寬度、負值與非有限間距、浮點加法順序、輸入所有權及結果集合不可變性。所有位置預期值皆使用字面值。

面板整合、可見性、失效與 NFH 採用驗證見 [Primitives](Primitives.zh-TW.md)。

```powershell
dotnet test tests/Nvt.Core.Tests/Nvt.Core.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~Nvt.Core.Tests.Layout"
```
