[English](Inputs.md) | [中文](Inputs.zh-TW.md)

# Inputs

`NumberScrubber` is a decimal text input with a plain draggable border and optional Alt-wheel adjustment. Code is in `src/Nvt.Core.Avalonia/Inputs/`, namespace `Nvt.Core.Avalonia.Inputs`. It supports bounds, step snapping, read-only input and mixed values. The drag area has no glyph or icon dependency.

## Public API and use

`LargeChange` and `LargeChangeProperty` are removed because they never affected input behavior.
The existing styled properties keep their types and defaults; the two adoption options below default to false.
`Value` keeps `BindingMode.TwoWay`. The other properties keep their default binding metadata.

| Property | Type | Default | Behavior |
| --- | --- | --- | --- |
| `Value` | `decimal` | `0m` | Current value; external assignments clamp without snapping. |
| `Minimum` | `decimal` | `decimal.MinValue` | Inclusive lower bound. |
| `Maximum` | `decimal` | `decimal.MaxValue` | Inclusive upper bound. |
| `SmallChange` | `decimal` | `1m` | Text snapping and wheel/drag step size; nonpositive values disable snapping and stepping. |
| `FormatString` | `string` | `"0.###"` | Invariant-culture display format; empty or whitespace uses invariant default formatting. |
| `RequireAltForWheel` | `bool` | `true` | Requires Alt for wheel adjustment. |
| `SnapToStep` | `bool` | `true` | Rounds text values to a multiple of `SmallChange`, and wheel/drag step counts to integers, away from zero at midpoints. |
| `WholeDragSteps` | `bool` | `false` | Rounds only drag step counts independently of text/wheel snapping. |
| `ScrubPixelsPerStep` | `double` | `6.0` | Vertical pixels per drag step, with an effective minimum of 1. |
| `IsReadOnly` | `bool` | `false` | Makes the text box read-only, disables drag-area hit testing and rejects wheel input/new drags. |
| `IsMixed` | `bool` | `false` | Displays `*`; focus clears text without changing the value or this flag. |
| `ScrubHint` | `string?` | `null` | New property: drag-area tooltip; null or empty means no tooltip. Whitespace is retained. |

The host includes its normal Avalonia text-box theme, the existing `Theme/ThemeTokens.axaml` resource dictionary, and `Inputs/InputsStyles.axaml` styles, using `avares://Nvt.Core.Avalonia/` resource URIs. The styles retain the original base rules for the control and its `numberScrubber`, `numberScrubberInput`, `numberScrubberSpin` and `focused` classes. NFH's layout-context rules for `panelForm`, `panelFormField` and `settingsPage` stay in NFH. No additional theme keys are required.

Parsing uses `decimal.TryParse` with `NumberStyles.Float` and `CultureInfo.InvariantCulture`. Leading/trailing whitespace, signs and exponents are accepted; thousands separators and culture-specific decimal commas are rejected. Empty, invalid and decimal-out-of-range text leave `Value` unchanged. During editing, each parsable text change normalizes to the step and clamps immediately while keeping the typed text. Enter commits and refreshes text. Escape refreshes text from the current value and keeps all live value updates. Neither key ends editing. Lost focus commits, ends editing and refreshes text. `IsMixed` is never cleared automatically.

Wheel input uses the actual vertical delta, with optional Alt gating. It ignores zero vertical delta.
Eligible nonzero wheel events are handled even when the rounded delta is zero or `SmallChange` is nonpositive.
Dragging starts on left press, captures the pointer and focuses the text box.
Upward motion increases the value from the drag's starting value. Horizontal motion has no effect.
Release or capture loss ends dragging. The focused class remains if the text box is focused.
Page Up and Page Down remain unhandled and do not change the value.

### Large-step migration

Remove these references when upgrading:

- `LargeChange` attributes, bindings, assignments, and reads.
- `LargeChangeProperty` references in styled-property code.
- `get_LargeChange` and `set_LargeChange` references in reflection code.

`SmallChange` still controls text snapping, wheel steps, and scrub steps.
Keep any required large-step behavior in a host adapter or an existing host control.

### Range updates

Callers must keep `Minimum <= Maximum` after every assignment.
CLR setters, `SetValue`, XAML, and bindings retain the existing unvalidated range contract.
Each bound change immediately reclamps `Value` without step snapping.
Reversed bounds remain accepted by property storage.
Clamping checks the lower bound first, then the upper bound.
Reversed bounds can repeatedly reclamp between competing endpoints. Callers must never supply them.
The control provides no atomic range update.
Rejecting a reversed range in a validation callback was withdrawn: the callback has no instance, and a rejected binding update left the source and the target apart. A coerce callback has the instance, as `RangeBase` uses to keep `Maximum` at or above `Minimum`. That option was not evaluated. It would change behavior without changing the API, so a 1.x release could still add it.

Move a range upward by widening `Maximum` before raising `Minimum`:

```csharp
var input = new NumberScrubber { Minimum = 0m, Maximum = 10m, Value = 4m };
input.Maximum = 20m;
input.Minimum = 15m;
// Value is now 15.
```

Move that range downward by lowering `Minimum` before lowering `Maximum`:

```csharp
input.Minimum = -20m;
input.Maximum = -10m;
// Value is now -10.
```

Use the same order for `SetValue` calls and binding-source updates.
Independent bindings must publish ordered bounds. Updating two source properties does not make their target updates atomic.
XAML can initialize a valid finite range:

```xml
<inputs:NumberScrubber Minimum="0" Maximum="10" Value="4" />
```

Range rejection was evaluated and withdrawn because binding coherence was not proved.
A headless throwing-coercion probe preserved effective bounds after rejected CLR and `SetValue` assignments.
A rejected binding-source update instead retained source `11` and target `0` without propagating the exception.
Widening the other bound and calling `CoerceValue` still left those values different.
Later valid source updates recovered. This evidence does not establish a uniform rejection contract.
The probe changed no production range behavior and is not part of the library.

## Value rules in Core

`Nvt.Core.Inputs.DecimalInputRules` in `src/Nvt.Core/Inputs/` owns the numeric decisions without Avalonia dependencies. The control keeps its public API and UI lifecycle. It passes text, numeric settings and upward drag distance to these five static methods:

| Method | Result and behavior |
| --- | --- |
| `TryParseText(text, step, snapToStep, minimum, maximum, out value)` | Parses invariant Float syntax, optionally rounds to the nearest step with midpoints away from zero, then clamps. Returns false for empty, invalid or out-of-range text. Nonpositive steps skip snapping. |
| `Clamp(value, minimum, maximum)` | Clamps without rounding, lower bound first. Used for external `Value` and bound changes. |
| `ApplySteps(startValue, steps, step, snapToStep, minimum, maximum)` | Rounds the step count when requested, multiplies by the step, adds to the start value and clamps. Returns `decimal?`; null means no publication for a nonpositive step or zero delta. |
| `ApplyDrag(startValue, deltaPixels, pixelsPerStep, step, snapToStep, minimum, maximum)` | Converts upward distance to steps with `Math.Max(1.0, pixelsPerStep)`, then uses the same step arithmetic. Returns null for a nonpositive step. A zero delta still returns the clamped start value so the control refreshes its text. |
| `Format(value, format)` | Formats with invariant culture; null, empty and whitespace formats use default decimal formatting. |

Text commit and live edits share `TryParseText`. Wheel input uses `ApplySteps`; dragging uses `ApplyDrag`, which shares the private step calculation. Keyboard Enter uses text commit; there is no keyboard step path, and Page Up/Down remain unhandled. Decimal division, multiplication and addition still overflow before clamping. Drag-distance conversion still precedes the nonpositive-step check, including conversion overflow. No saturation, range validation, settings object or separate public snapping method is added.

The refactor baseline is `Dennis40816/nvt_fw_core`, ref `origin/main`, full commit `0e9214f711367103400057be3bce1ecba5dbb2f7`. Numeric source paths are `src/Nvt.Core.Avalonia/Inputs/NumberScrubber.ValueFormatting.cs`, `NumberScrubber.Input.cs` and `NumberScrubber.Scrub.cs` in the same directory. `NumberScrubber.Properties.cs` delegates external clamping to Core.

Pure xUnit cases now live in `tests/Nvt.Core.Tests/Inputs/DecimalInputRulesTests.cs` and `DecimalInputRulesSteppingTests.cs`. Test migration:

- `FormattingKeepsLiteralDisplay` moves from the UI project to `DecimalInputRulesTests`, retaining all six formats and exact displays under `de-DE`: `0.###`, `0.00`, `+0.0;-0.0;0`, `0.00E+00`, empty and two spaces. The UI project keeps two display cases, `0.00` and two spaces, to check that the control passes its format string.
- All 14 numeric cases of `SnapAndClampKeepLiteralBoundaries` are in the identically named Core test. The UI test retains four cases (`1.25`, `1.26`, `-1.26` at step `0.5`, and `1.25` at step `0`) to check pending text and Enter commit. The other 10 UI data rows move to Core: `1.24`, `-1.24`, `-1.25`, `0.25`, `-0.25` at step `0.5`; `999` and `-999` at step `1`; `1.25` at step `-1`; both decimal endpoints at step `1`.
- No other UI test is deleted. Parsing/edit feedback, endpoint publication and overflow retention stay covered in UI tests. Focus, pointer capture, wheel handling, drag origin, event order and formatting feedback retain their UI coverage. Two new UI tests pin pending-text publication for rounded-zero deltas and nonpositive steps. Core additionally covers those numeric matrices, no-op differences, disabled snapping, lower-first clamping and conversion/multiplication/addition overflow.

The changed UI boundary test fixes its existing `FORMAT:WHITESPACE` finding (`cee42239...`) by putting initializer assignments on separate lines. The other three NumberScrubber baseline members keep their statements unchanged. No file under `eng/code-health/` is changed.

## NFH adoption gaps (d5b5d131)

Source record: `Dennis40816/nvt-freeform-helper`, full commit `d5b5d131bb8b9a6d6aee37294c1c26226884b7c1`. Compared all six `src/FreeformHelper.UI/Controls/NumberScrubber*` files, `tests/FreeformHelper.Tests/UI/Controls/NumberScrubberEntryTests.cs`, `NumberScrubberInitContractTests.cs`, and `tests/FreeformHelper.Tests/UI/Views/SettingsNumberScrubberInitializationRegressionTests.cs`; searched the frozen views for usage, names, help text and large steps.

- `AutomationProperties.Name` now forwards to the focusable `InputBox`, including initial, bound, changed and cleared values. `ScrubArea` is not focusable. NFH neither forwards nor sets `AutomationProperties.HelpText`, so no help-text contract is added.
- `WholeDragSteps` (`bool`, default `false`, with `WholeDragStepsProperty`) opts into NFH drag rounding: round the distance-derived step count when `SnapToStep || WholeDragSteps`, with midpoints away from zero; add the delta to the unsnapped drag origin, then clamp. With `SnapToStep=false`, text and wheel input keep fractional precision. AA width/height in `SettingsGeneralSectionView.axaml` use this combination with step `0.01` and format `0.####`.
- No missing-part option is added. `RootBorder`, `ScrubArea` and `InputBox` are declared in the control's own compiled XAML, so a host cannot remove them. NFH's constructor check guards its own copy of that XAML.
- The existing seven-argument `DecimalInputRules.ApplyDrag` remains unchanged for callers. A new overload inserts `bool wholeDragSteps` after `snapToStep`; both overloads share the existing delta calculation. No second rounding implementation is introduced or removed in Core; NFH's duplicate can be removed during adoption.

Remaining adoption work: remove the unused `LargeChange="180"` in `LeftDxfPanel.axaml` and `LargeChange="10"` in `WorkflowSteps/RightWorkflowStep4View.axaml`. Set the existing `ScrubHint` for NFH's product tooltip, preserve host context styles and update control namespaces/type checks. No further behavioral blocker was found. Core can replace the six control files (520 frozen source lines); the two generic control test files (321 + 69 lines) can be retired after adopting Core's coverage. Keep the 65-line settings initialization regression and the product AA drag test in NFH, retargeted to Core. These host tests and visual adoption evidence remain NFH's responsibility.

## Internal state

One nullable `ScrubSession` stores the drag's start point and start value. Release and capture loss clear the session.
A second pointer press replaces the session. It starts from the current point and value and captures the pressing pointer.
Disabling, focus changes, and external value or range changes keep a captured drag active, matching the existing behavior.
Control references, editing state, and drag state belong to the UI thread.

Editing remains stored because focus loss commits before ending editing. Value observers must see the pending text before formatting.
Routed focus events control this flag. Deriving it from `IsFocused` would change commit notifications and routed-event behavior.

## Frozen provenance

Parent repository: `Dennis40816/nvt-freeform-helper`; ref: `1.3.x`; full commit: `e01e07a361b8dc264a06b3741f40274feeeace2d`. The source uses Avalonia 11.3.12 and xUnit 2; Core uses Avalonia 12.1.1 and xUnit v3. The original extraction reads were from this commit; the adoption-gap comparison above uses its own frozen source record.

Extracted files:

- `src/FreeformHelper.UI/Controls/NumberScrubber.axaml`
- `src/FreeformHelper.UI/Controls/NumberScrubber.axaml.cs`
- `src/FreeformHelper.UI/Controls/NumberScrubber.Properties.cs`
- `src/FreeformHelper.UI/Controls/NumberScrubber.Input.cs`
- `src/FreeformHelper.UI/Controls/NumberScrubber.Scrub.cs`
- `src/FreeformHelper.UI/Controls/NumberScrubber.ValueFormatting.cs`
- `src/FreeformHelper.UI/Styles/Controls.Form.axaml` — the base NumberScrubber and part rules only. Its `panelForm` and `panelFormField` context rules stay in NFH.
- `src/FreeformHelper.UI/Styles/Controls.Settings.axaml` — not extracted. Its `settingsPage` context rules stay in NFH.

Supporting evidence: `src/FreeformHelper.UI/Styles/Tokens.axaml` supplies the frozen literal token values; `tests/FreeformHelper.Tests/UI/Smoke/HeadlessUiSmokeTests.cs` supplies the existing tooltip coverage. The entire frozen test tree was searched for `NumberScrubber`; its only reference is in `RightWorkflowStep3View_TargetCapTooltipUsesCurrentNotchAndEmsCaps`. That test checks the whole-control product tooltip, not the drag-area tooltip. Core ports its generic text/type/open assertions with synthetic text and independently tests `ScrubHint`.

## Style token mappings

Every NFH token mapped to an existing Core token is listed below. All Core resource references use `DynamicResource`; `ThemeTokens.axaml` is unchanged.

| NFH token | Core token |
| --- | --- |
| `BrushBgSurface` | `NfcSurfaceBrush` |
| `BrushBorderMuted` | `NfcBorderMutedBrush` |
| `BrushBgInteractivePressed` | `NfcSelectionSurfaceBrush` |
| `BrushAccent` | `NfcAccentBrush` |
| `BrushBorderStrong` | `NfcBorderBrush` |

The outer border of `NumberScrubber` uses `NfcBorderBrush`, which measures 3.6:1 or more (Light) and 3.9:1 or more (Dark) against the page surfaces, so the field boundary meets the 3:1 non-text floor. The divider in front of the drag area keeps `NfcBorderMutedBrush`.

`NumberScrubber` also takes the opt-in `inlineInput` class from `InlineInputStyles.axaml`. Without the class its look does not change. See [Theme](Theme.md) for the states, the grip and the required include order.

## Verification and NFH adoption

Plain xUnit tests in `tests/Nvt.Core.Tests/Inputs/` pin parsing, formatting, snapping, bounds, step/drag arithmetic and overflow without a UI session. Headless characterization tests in `tests/Nvt.Core.Avalonia.Tests/Inputs/` reuse the existing `ThemeTestApplication`. They retain parsing and edit feedback across `en-US`, `de-DE` and `zh-TW`, live value-change sequences, Enter/Escape handling, real focus loss, mixed focus, wheel modifiers/fractional deltas, drag pixel steps, real pointer capture/loss, read-only behavior, separate tooltips, and compiled light/dark base styles.

Run with `AVALONIA_TELEMETRY_OPTOUT=1`:

```text
dotnet build Nvt.Core.sln --no-restore
dotnet test tests/Nvt.Core.Tests/Nvt.Core.Tests.csproj --no-build --filter "FullyQualifiedName~Nvt.Core.Tests.Inputs"
dotnet test tests/Nvt.Core.Avalonia.Tests/Nvt.Core.Avalonia.Tests.csproj --no-build --filter "FullyQualifiedName~Nvt.Core.Avalonia.Tests.Inputs"
```

At adoption, NFH sets `ScrubHint="Drag or Alt + mouse wheel to adjust"` and adopts Core's colors. It keeps only its own `panelForm`, `panelFormField` and `settingsPage` context styles and attaches before-and-after images. Run NFH's `HeadlessUiSmokeTests` suite, especially `RightWorkflowStep3View_TargetCapTooltipUsesCurrentNotchAndEmsCaps`, `SharedTooltipStyle_CanOpen_Headless`, `SharedTooltipStyle_StringTooltipUsesTooltipForegroundTextBlock_Headless`, and both `FreeformHelperView` layout cases. Reproduce Core's characterization cases against the frozen NFH control and the adopted Core control.

Compare literal `Value`, displayed text and ordered `ValueProperty` changes after each edit and dispatched event. Include `1.24`, `1.25`, `-1.25` at step `0.5`, bounds `-1.3..1.3`, `12.3456` with format `0.###`, both decimal endpoints with steps `1`, `0.1` and `10`, invalid separators, mixed focus, empty input, Enter, Escape and lost focus. Compare wheel deltas `0`, `0.49`, `0.5`, `-0.5`, `1`, `-1`, with/without Alt and both Alt policies; compare drag motions `±3`, `±6`, `±12` pixels at six pixels per step, capture loss, release, read-only and a read-only change during capture. Compare handled flags, focus/classes, capture target, read-only/hit-test states and unchanged mixed flags, including retained overflow exceptions.

Value and event behavior must remain identical. NFH UI snapshots may change due to the theme/font mapping and optional hint. The adoption PR attaches before-and-after images with the same OS, fonts, DPI, theme and control states; images supplement the behavior evidence. Adoption in NFH is outside this extraction.

## Known differences

- Namespace, copyright headers and public XML documentation are Core-specific. The control retains its partial-file split; numeric operations now live in `Nvt.Core.Inputs.DecimalInputRules` with the same behavior.
- Avalonia 12 replaces `GotFocusEventArgs` with `FocusChangedEventArgs`; only the focus-handler parameter type is adapted. The binding-mode reference uses an imported `Avalonia.Data` namespace to avoid collision with `Nvt.Core.Avalonia`.
- The hardcoded product tooltip becomes the single optional `ScrubHint` property. The unused source XAML namespaces are omitted; no NFH icon resources are imported.
- Core's existing colors replace NFH's tokens through the mapping above, so visual snapshots can differ. No matching existing Core token fits the following typed values; they remain literals rather than introducing keys:

| NFH token | Retained literal |
| --- | --- |
| `FormControlHeight` | `30` |
| `BorderThin` | `1` |
| `RadiusMd` | `10` |
| `Inset6_2` | `6,2` |
| `BorderRightThin` | `1,0,0,0` |
| `SpinButtonWidth` | `6` |
| `RadiusRightMd` | `0,10,10,0` |

Source details retained beyond the task summary: normalization and wheel/drag decimal arithmetic can throw `OverflowException` before clamping; no saturating arithmetic is added. A read-only change during a captured drag does not cancel the drag, and programmatic text changes still update a focused read-only input. Formatting while still editing can queue another live parse: Enter or Escape on `12.3456` with snapping disabled and format `0.###` yields value/text `12.346` after queued text events; lost focus ends editing before those events and keeps value `12.3456` with text `12.346`. Bounds and step options are not given new validation.

## What stays in NFH

Product wording, product-specific tooltips, the `panelForm`, `panelFormField` and `settingsPage` context styles, UI snapshot baselines, all other controls and icons, settings and view-model bindings stay in NFH. This module adds no settings abstraction, icon system, other configurable text or adoption changes. No open API questions remain; NFH adoption evidence is still required in its own PR.
