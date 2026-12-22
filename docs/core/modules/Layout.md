[English](Layout.md) | [中文](Layout.zh-TW.md)

# Layout

## Purpose and public API

`src/Nvt.Core/Layout/`, namespace `Nvt.Core.Layout`, owns the wrapping, last-row balancing and item placement algorithm. Core was searched for wrapping planners and numeric size/point types; none fit this contract. Numeric tuples avoid adding separate geometry types.

- `BalancedWrapLayout.Calculate(IReadOnlyList<(double Width, double Height)> itemSizes, double availableWidth, double itemSpacing, double lineSpacing, bool balanceLastRow)` returns `WrapLayoutPlan`. All arguments are supplied by the panel; there are no duplicated defaults.
- `WrapLayoutPlan.Positions` is an owned read-only list of `(double X, double Y)` in input order. `Width` and `Height` give the total size. It has no public constructor and retains neither input sizes nor rows.
- NaN and either infinite available width mean unlimited width. Negative finite widths become zero. Sizes and spacing are otherwise used as supplied, including zero sizes and negative or non-finite spacing. Empty input always returns zero size.
- Width comparisons, incremental row widths, balancing subtraction, position increments and total-height summation keep the original floating-point operation order. In particular, total height sums row heights before adding all inter-row spacing; positions add each row height and spacing incrementally.

`BalancedWrapPanel` in [Primitives](Primitives.md) is the only consumer. It measures its children, passes their sizes and arranges them from the returned plan.

## Provenance

Extraction baseline: repository `Dennis40816/nvt_fw_core`, ref `origin/main`, full commit `0e9214f711367103400057be3bce1ecba5dbb2f7`, extracted from `src/Nvt.Core.Avalonia/Primitives/BalancedWrapPanel.cs`.

## Verification

[`BalancedWrapLayoutTests`](../../../tests/Nvt.Core.Tests/Layout/BalancedWrapLayoutTests.cs) checks the plan with plain xUnit tests and synthetic sizes. [Primitives](Primitives.md#verification) lists the cases that moved there from the panel tests and the command that runs them.
