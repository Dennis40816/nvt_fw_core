[English](Dialogs.md) | [中文](Dialogs.zh-TW.md)

# Dialogs

## Purpose and public API

`src/Nvt.Core.Avalonia/Dialogs/` contains two small windows in namespace `Nvt.Core.Avalonia.Dialogs`:

- `ConfirmDialog()` and `ConfirmDialog(string title, string message, string confirmText, string cancelText, bool emphasizeCancel = false, string? confirmTip = null, string? cancelTip = null)`. Confirm completes `ShowDialog<bool>(owner)` with `true`; Cancel completes it with `false`. Cancel emphasis adds `actionDanger` and displays the close icon. Each null tip means that button has no tooltip.
- `WarningDialog()` and `WarningDialog(string title, string message)`. The button text is `OK`; clicking it calls `Close()` and completes `ShowDialog(owner)`.

Both windows retain selectable titles and messages, wrapping messages, fixed 360 × 170 dimensions (see the optional content below), `CanResize = false`, and `WindowStartupLocation = CenterOwner`. The parameterless constructors load the same layout with empty content. As in the frozen baseline, the supplied title is the selectable content title; it does not set `Window.Title`.

Each window includes `DialogsStyles.axaml` locally. The application merges `Theme/ThemeTokens.axaml` and loads the single `Theme/ButtonStyles.axaml`; add `Theme/ScrollStyles.axaml` when using scroll bars. Confirm uses `actionPrimary`, Cancel uses `actionNeutral` and switches to `actionDanger` when emphasized, and Warning OK uses `actionPrimary`. All buttons use shared 32 px height, pill corners and 14,0 padding. Local styles retain only icons and content arrangement. No service or configuration is added.

Enter now runs the default button: OK in the warning, and Confirm in the confirmation unless the application sets `ConfirmDialog.DefaultButton` to `ConfirmDialogButton.Cancel`. The default button is rightmost and has a SemiBold label, and an application that remembers the last choice sets the property itself. When keyboard focus is on the other button, Enter runs that focused button.

A long message scrolls in both windows. The title and the buttons stay in place. A message that fits looks as before. The scroll viewer takes its template from the host theme, so load Fluent first.

`ConfirmDialog.ConsequenceText` adds text below the message. It states what the action does. `ConfirmDialog.NextStartMessage` adds a boxed warning about what the action changes at the next start. It is text only. It has no check box, and Core stores no choice. Null or white space shows nothing. A dialog that shows either text is 440 wide. Its height follows the content up to 480, and then the body scrolls. These two sizes are literals, because Core has no dialog size key. Clearing the text later keeps the 440 width. The warning box uses `NfcBorderBrush`, `NfcCompactCornerRadius`, `NfcTextSecondaryBrush`, a border of 1 and a padding of 8.

A nonblank `ConfirmDialog.DismissText` shows a third button that leaves the choice open. The button and Escape close the dialog without a result. Closing the window does the same. `ShowDialog<bool?>` then returns null, while Cancel returns false. `ShowDialog<bool>` returns false for all of them. Cancel moves to the left edge, away from the other two buttons, unless it is the default button. The window is sized as above. Without `DismissText`, Escape does nothing in the confirmation.

`DismissTip` sets the third button's tooltip text. The getter returns the current tip only if it is a string. It returns null if the tip is absent or [`ToolTipTextWrapping`](Focus.md) has converted it to a `TextBlock`.

Changing `DefaultButton` keeps keyboard focus and its focus ring on the same control. Buttons that do not fit on one row move to more footer rows, and a label itself does not wrap; a separated Cancel gets its own row when both groups do not fit. The two-button layout with short labels is unchanged.

`WarningDialog.CloseOnEscape` lets Escape run OK. It is off by default.

## Provenance

Frozen parent baseline: repository `Dennis40816/nvt-freeform-helper`, ref `1.3.x`, full commit `e01e07a361b8dc264a06b3741f40274feeeace2d`, Avalonia 11.3.12 and xUnit 2. Extracted paths:

- `src/FreeformHelper.UI/Views/ConfirmDialog.axaml`
- `src/FreeformHelper.UI/Views/ConfirmDialog.axaml.cs`
- `src/FreeformHelper.UI/Views/WarningDialog.axaml`
- `src/FreeformHelper.UI/Views/WarningDialog.axaml.cs`
- `src/FreeformHelper.UI/Styles/Controls.Overlay.axaml` — only the five `confirmDialog*` rules; no tooltip styles.
- `src/FreeformHelper.UI/Styles/Tokens.axaml` — only values referenced by these windows and rules, including `DialogWidth`, `DialogHeight`, and `ConfirmDialog*`.

Existing evidence comes from `tests/FreeformHelper.Tests/UI/ViewModels/FreeformHelperViewModelTests.CommandsAndUndo.InputAndExport.cs`, method `ExportDxfLayerImageCommand_WhenDxfMissing_ShowsWarningDialog`. It captures a warning request rather than creating a dialog. Core ports only its warning title and message assertions using the frozen caller text from `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.DxfEditing.Export.cs`; command, status, and view-model behavior stay in NFH. There are no direct dialog tests in the supplied source coverage.

The callers were inspected for context only: `src/FreeformHelper.UI/Views/FreeformHelperView.Pickers.cs`, `LeftDxfPanel.axaml.cs`, `NotchExportSelectionWindow.axaml.cs`, `SettingsWindow.axaml.cs`, and `src/FreeformHelper.UI/MainWindow.axaml.cs`. The last one is the "Unsaved project" prompt. It is the only caller that sets `emphasizeCancel: true` and the only one that awaits `ShowDialog<bool?>`. A window close without a button returns null, which keeps the application open. Cancel returns false, which exits without saving.

## Resource mappings

Every extracted NFH resource mapped to an existing Core resource is listed below. All Core references use `DynamicResource`; `ThemeTokens.axaml` supplies the shared palette.

| NFH token | Core token | Use |
| --- | --- | --- |
| `BrushBgSurface` | `NfcSurfaceBrush` | Window background |
| `BrushTextPrimary` | `NfcTextStrongBrush` | Selectable title |
| `BrushTextSubtle` | `NfcTextBrush` | Selectable message |
| `BrushWhite` | The button's effective foreground | Cancel vector stroke |
| `BrushWarning` | `NfcWarningAccentStrongBrush` | Warning vector stroke |
| `Space8` | `NfcSpace8` | Action/header spacing |
| `ConfirmDialogDangerContentSpacing` | `NfcSpace8` | Cancel icon/text spacing |

The font-based `IconGlyphs.Close` is replaced by `NfcCloseIconGeometry` through `DynamicResource`.

## Verification

Core uses Avalonia 12.1.1, xUnit v3, and the unchanged `ThemeTestApplication` headless host. `tests/Nvt.Core.Avalonia.Tests/Dialogs/` covers selectable supplied text (ordinary, empty, Unicode, multiline), both actual `ShowDialog<bool>` results, ownership, emphasized and ordinary cancel states, parameterless loading, independent optional/null/empty tips, frozen window layout and shared action geometry, dynamic brush changes, warning content, and OK closure through the actual modal task. The warning-content case is the scoped port of existing NFH evidence; the remaining cases characterize the frozen dialogs.

After the existing package restore, run:

```powershell
$env:AVALONIA_TELEMETRY_OPTOUT = '1'
dotnet build Nvt.Core.sln --no-restore
dotnet test tests/Nvt.Core.Avalonia.Tests/Nvt.Core.Avalonia.Tests.csproj --no-build --filter "FullyQualifiedName~Nvt.Core.Avalonia.Tests.Dialogs"
```

For NFH adoption:

1. At the Embed DXF call site in `FreeformHelperView.Pickers.cs`, pass `confirmTip: "Embed DXF into the project file."` and `cancelTip: "Cancel and keep external DXF reference."`. Other callers choose their own tips or leave them null. The frozen dialog applies these product tips to every instance; Core deliberately makes them caller supplied.
2. Adopt Core's colors. Override only the approved `NfcAccent*` keys at application scope; override no other Core keys. The cancel icon takes the button's effective foreground, so it matches the cancel label in every host and button state. The adoption images show the emphasized cancel button at rest and on hover.
3. Run the Core Dialogs group above and NFH's full existing test project with `dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-build`. Specifically retain `FreeformHelper.Tests.FreeformHelperViewModelTests.ExportDxfLayerImageCommand_WhenDxfMissing_ShowsWarningDialog`, including its command/status assertions. Run it alone with `--filter "FullyQualifiedName~ExportDxfLayerImageCommand_WhenDxfMissing_ShowsWarningDialog"` when diagnosing adoption.
4. Compare supplied title/message/button text, the two DXF tips, `actionDanger` and icon visibility, the window size (360 × 170, or 440 wide with one of the new options), resize/startup settings, Confirm = true, Cancel = false, and OK closure. Check the Embed DXF, reset-DXF-edits, reset-settings, unsaved-project and warning callers. For the unsaved-project prompt, also check that closing the dialog without a button still returns null and keeps the application open. These dialog results stay identical.
5. Capture before-and-after images on the same OS, fonts, DPI, and theme, using the frozen baseline. NFH UI snapshots may change, including the icons and mapped colors. The adoption PR attaches both images and explains those known visual differences; it retains behavioral expectations rather than refreshing them to accept result changes.
6. To keep the behaviour of NFH `main`, cover these differences from Core. NFH sets `Window.Title` from the title, so set `Title` where the window title matters. Its Confirm button is not a default button, so set `DefaultButton` to `Cancel` where Enter must not confirm, for example reset settings. Its warning closes on Escape, so set `CloseOnEscape` to `true`.

NFH adoption and product image comparisons are outside this extraction task.

## Known differences

- Namespaces, copyright headers, and XML API documentation follow Core conventions. No dialog runtime API adaptation was needed for Avalonia 11.3.12 → 12.1.1; XAML loading, `ShowDialog`, and `Close` retain their behavior. Tests use xUnit v3 and the existing Core headless application.
- The two hard-coded DXF tips become optional constructor arguments, defaulting to null. The original four-string constructor call and optional emphasis argument remain source compatible.
- The cancel font glyph becomes a stroked `Path` using `NfcCloseIconGeometry`, with a 24 × 24 box and a rounded 2-unit stroke instead of a bold font glyph. The warning font glyph becomes an outline `Path` with literal geometry `M10 1L19 18H1Z M10 6V11 M10 14V15`, a 20 × 20 box, a 2-unit stroke with round caps, and `NfcWarningAccentStrongBrush`. No icon font, `FontIcon`, or `IconGlyphs` is extracted.
- Core's default palette differs from NFH's. In particular, NFH paints the cancel glyph with the constant `BrushWhite`. Core binds the stroke to the icon's inherited `TextElement.Foreground`, which is the button's effective foreground, so the icon follows the label's color on any danger surface and in every button state. NFH adopts Core's colors and reviews the images. Scalar spacing uses dynamic resources instead of NFH's static resources.
- The optional content adds literals with no matching Core key: 440 wide, at most 480 high, and a border of 1 and a padding of 8 on the next-start box.
- The following NFH values have no matching typed/semantic Core key and remain exact literals. Core has scalar spacing keys, but no corresponding `Thickness` resources for the insets. Button sizing now comes from `NfcControlHeight`; the former 36/40 px action sizes and 14,8 padding are superseded by the shared role.

| NFH token | Retained literal |
| --- | --- |
| `DialogWidth` | `360` |
| `DialogHeight` | `170` |
| `Inset16` | `16` (uniform padding) |
| `InsetTop8` | `0,8,0,0` |
| `InsetTop14` | `0,14,0,0` |
| `FontSizeLg` | `15` |
| `IconSizeLg` | `20` (warning vector box) |
| `ConfirmDialogDangerIconSize` | `24` (cancel vector box) |

## What stays in NFH

DXF wording, command decisions, settings/reset/export behavior, view models, application theme/base control styles, tooltip styling, product snapshots, and adoption remain in NFH. `CadPadDialog`, `RegularPadDialog`, all other views/controls, the icon font, `FontIcon`, and `IconGlyphs` are outside this module. No source repository files are changed.

## Platform file and clipboard helpers

Source: NFH (`nvt-freeform-helper`), frozen `origin/main` commit `d5b5d131bb8b9a6d6aee37294c1c26226884b7c1`, under `src/FreeformHelper.UI/Services/`: `StoragePickerPaths.cs`, `TextExportHost.cs`, and only the generic option construction and `NormalizeExtension` from `FilePickerOptionFactory.cs`. The BCL portions are documented in [IO](IO.md#textexportwriter) and [Hosting](Hosting.md#appbuildchannel). [`PlatformFileDialogs.cs`](../../../src/Nvt.Core.Avalonia/Dialogs/PlatformFileDialogs.cs) exposes:

- `StoragePickerPaths.FirstLocalPath` and `LocalPath`: use `Uri.LocalPath`, including non-file schemes; null/empty open results and null save results yield null. Multiple open results use the first.
- `FilePickerOptionFactory.Open`, `Save`, and `NormalizeExtension`: caller supplies labels, patterns, extension and suggested name. An optional all-files label adds `*` last. Open selects one file; save preserves the extension as supplied. Normalization trims, removes one dot, lowercases, or returns the unchanged fallback. Pattern lists are copied. Required reference arguments reject null.
- `TextExportHost.TrySetClipboardTextAsync(IClipboard?, string)`: false without a clipboard, true after writing; platform exceptions propagate. `SaveTextFileAsync(IStorageProvider?, FilePickerSaveOptions, string, bool includeBom = true, CancellationToken = default)` passes options unchanged, returns Unavailable without a provider, Cancelled without a selection, and Saved only after publication through `TextExportWriter`. The picker runs on the UI thread. A worker checks the destination, encodes the text and publishes the file. Picker and write failures propagate. Cancellation applies to writing.

The host supplies clipboard/storage interfaces instead of NFH's `TopLevel`. Call-scoped internal delegates cover interfaces Avalonia clients cannot implement. [`PlatformFileDialogsTests`](../../../tests/Nvt.Core.Avalonia.Tests/Dialogs/PlatformFileDialogsTests.cs) ports applicable NFH picker cases and covers paths, filters, clipboard, outcomes, exact bytes and propagated failures. Product titles, format lists, assembly lookup and UI messages remain in NFH. After adoption NFH can delete `StoragePickerPaths.cs` and `TextExportHost.cs`; its option factory remains as product policy calling Core.

NFC comparison: `nvt_fw_combiner`, `origin/1.3.0`, commit `5723cb914fc8dfb1cbe0e263beeb6ce3618944bb`, `src/NvtFwCombiner.Presentation.Avalonia/FirmwareFilePickerDialogs.cs` and `Behaviors/ReportCopyAction.cs`. NFC uses `TryGetLocalPath` and exactly-one selection, MIME/Apple type metadata, localized labels and folder picking. It skips blank clipboard text and catches clipboard failures to show a toast. Those policies stay in NFC; richer filters can still be passed directly in save options. No NFC behavior or source files were added. One shared implementation of each mechanism was added; none were removed from the read-only tools. Adoption and native dialog/clipboard smoke checks remain pending. The [component index](../../components.md) records this extraction.
