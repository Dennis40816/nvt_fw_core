[English](Layout.md) | [中文](Layout.zh-TW.md)

# Layout

## Purpose and public API

`src/Nvt.Core/Layout/`, namespace `Nvt.Core.Layout`, owns the wrapping, last-row balancing and item placement algorithm. Core was searched for wrapping planners and numeric size/point types; none fit this contract. Numeric tuples avoid adding separate geometry types.

- `BalancedWrapLayout.Calculate(IReadOnlyList<(double Width, double Height)> itemSizes, double availableWidth, double itemSpacing, double lineSpacing, bool balanceLastRow)` returns `WrapLayoutPlan`. All arguments are supplied by the panel; there are no duplicated defaults.
- `WrapLayoutPlan.Positions` is an owned read-only list of `(double X, double Y)` in input order. `Width` and `Height` give the total size. It has no public constructor and retains neither input sizes nor rows.
- NaN and either infinite available width mean unlimited width. Negative finite widths become zero. Sizes and spacing are otherwise used as supplied, including zero sizes and negative or non-finite spacing. Empty input always returns zero size.
- Width comparisons, incremental row widths, balancing subtraction, position increments and total-height summation keep the original floating-point operation order. In particular, total height sums row heights before adding all inter-row spacing; positions add each row height and spacing incrementally.

Items wrap in input order. With balancing enabled, a single-item final row receives the preceding row's last item at its front if it fits and the preceding row has more than one item. Only the final two rows participate.

## Provenance

Numeric layout extraction baseline: repository `Dennis40816/nvt_fw_core`, ref `origin/main`, full commit `0e9214f711367103400057be3bce1ecba5dbb2f7`, extracted from `src/Nvt.Core.Avalonia/Primitives/BalancedWrapPanel.cs`.

## Verification

Seven tests moved from `tests/Nvt.Core.Avalonia.Tests/Primitives/BalancedWrapPanelTests.cs` to `tests/Nvt.Core.Tests/Layout/BalancedWrapLayoutTests.cs`, retaining their original inputs, total sizes, literal positions and method names:

`OneRowKeepsChildSizesAndHorizontalSpacing`, `SeveralRowsUseTheirOwnMaximumHeights`, `BalancedLastRowMovesPreviousLastChildAndRecalculatesHeight`, `DisabledBalancingKeepsUnbalancedLastRow`, `BalancingLeavesEarlierRowsUnchanged`, `BalancingDoesNotMoveAChildThatCannotFit`, `BalancingKeepsSingleChildPreviousRow`.

Expectations were derived from the frozen algorithm. Rectangles are `(x, y, width, height)` in input order. Unless noted, item spacing is 5, line spacing is 7 and balancing is enabled.

| Case | Available width; child sizes | Literal expected rectangles; desired size |
|---|---|---|
| One row | 100; `20x10, 30x20, 10x15` | `(0,0,20,10), (25,0,30,20), (60,0,10,15)`; `70x20` |
| Several rows, exact fit | 65; `30x10, 30x20, 30x15, 30x25, 30x12, 30x18` | `(0,0,30,10), (35,0,30,20), (0,27,30,15), (35,27,30,25), (0,59,30,12), (35,59,30,18)`; `65x77` |
| Single-child last row, balanced | 70; `20x10, 20x12, 20x30, 20x15` | `(0,0,20,10), (25,0,20,12), (0,19,20,30), (25,19,20,15)`; `45x49` |
| Same input, balancing disabled | 70; same children | `(0,0,20,10), (25,0,20,12), (50,0,20,30), (0,37,20,15)`; `70x52` |
| Only final two rows balance | 70; seven `20x10` children | `(0,0,20,10), (25,0,20,10), (50,0,20,10), (0,17,20,10), (25,17,20,10), (0,34,20,10), (25,34,20,10)`; `70x44` |
| Moved child cannot fit | 60; `20x10, 30x20, 60x15` | `(0,0,20,10), (25,0,30,20), (0,27,60,15)`; `60x42` |
| Preceding row has one child | 50; `40x10, 40x20`; line spacing 3 | `(0,0,40,10), (0,13,40,20)`; `40x33` |

For example, the four-child balanced case first produces rows `[1,2,3]` and `[4]`. Moving child 3 yields row heights 12 and 30, so the second row starts at `12 + 7 = 19` and desired height is `12 + 7 + 30 = 49`. Without balancing, row heights stay 30 and 15, so the second row starts at 37 and desired height is 52.

No test cases were dropped. The numeric tests additionally cover zero-size items, empty input, NaN/negative/zero/infinite widths, negative and non-finite spacing, floating-point addition order, input ownership and the immutable result collection. All expected positions are literals.

See [Primitives](Primitives.md) for panel integration, visibility, invalidation and NFH adoption verification.

```powershell
dotnet test tests/Nvt.Core.Tests/Nvt.Core.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~Nvt.Core.Tests.Layout"
```
