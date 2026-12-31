[English](Theme.md) | [中文](Theme.zh-TW.md)

# Theme (`Nvt.Core.Avalonia.Theme`)

Theme defines one neutral and semantic palette, radii, sizes, states and focus ring for NFC, NFH and NFU. Each tool keeps its accent. Merge the tokens into application resources and load the style includes after Fluent. `ButtonStyles.axaml` is the only Core button style file. The eight legacy font values and resource resolver remain unchanged.

```xml
<ResourceInclude Source="avares://Nvt.Core.Avalonia/Theme/ThemeTokens.axaml" />
<ResourceInclude Source="avares://Nvt.Core.Fonts/FontRoles.axaml" />
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/ButtonStyles.axaml" />
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/ScrollStyles.axaml" />
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/ToggleStyles.axaml" />
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/FormStyles.axaml" />
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/ListStyles.axaml" />
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/TabStyles.axaml" />
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/TextStyles.axaml" />
```

## Popup surfaces

`PopupSurfaceTokens.axaml` maps these six Fluent keys in both Light and Dark:

| Fluent key | Host brush |
|---|---|
| `ComboBoxDropDownBackground` | `NfcSurfaceBrush` |
| `ComboBoxDropDownBorderBrush` | `NfcBorderBrush` |
| `MenuFlyoutPresenterBackground` | `NfcSurfaceBrush` |
| `MenuFlyoutPresenterBorderBrush` | `NfcBorderBrush` |
| `FlyoutPresenterBackground` | `NfcSurfaceBrush` |
| `FlyoutBorderThemeBrush` | `NfcBorderBrush` |

The dictionary uses keyed `StaticResource` aliases to resolve the brushes. Storing a `DynamicResource` directly in the dictionary would store the expression itself. The aliases follow application theme changes while the popups stay open. The dictionary adds no colors or control styles and does not load or require `ThemeTokens.axaml`. Applications can supply both brushes themselves.

No Core style file includes this dictionary; an application adds it explicitly. Both brushes must be resolvable from Application scope. The aliases do not see brushes that are defined only on a window or a control, nor local overrides there, and without an application-level brush the lookup throws when a popup first opens. `MenuStyles.axaml` keeps its own presenter styles and templates. `FormStyles.axaml` already paints its own ComboBox popup template with `NfcSurfaceBrush` and `NfcBorderBrush` and keeps that template.

An application adds this one `ResourceInclude` in `Application.Resources` (the host supplies the two brushes):

```xml
<Application.Resources>
  <ResourceDictionary>
    <ResourceDictionary.MergedDictionaries>
      <ResourceInclude Source="avares://Nvt.Core.Avalonia/Theme/PopupSurfaceTokens.axaml" />
    </ResourceDictionary.MergedDictionaries>
  </ResourceDictionary>
</Application.Resources>
```

With only this dictionary added to Fluent, the popup behavior is:

| Popup | Surface and remaining Fluent defaults |
|---|---|
| ComboBox | Mapped surface and border; rows, text, geometry and template stay Fluent. ListStyles separately supplies Core row styles. |
| MenuFlyout | Mapped through the `MenuFlyoutPresenter*` keys; items, text, geometry and template stay Fluent. MenuStyles separately supplies Core styles. |
| ContextMenu | Uses the same `MenuFlyoutPresenter*` keys; items, text, geometry and template stay Fluent. MenuStyles separately supplies Core styles. |
| Flyout | Mapped through `FlyoutPresenterBackground` and `FlyoutBorderThemeBrush`; text, geometry and template stay Fluent. MenuStyles separately supplies Core presenter styles. |
| ToolTip | Fluent default; `Focus/ToolTipStyles.axaml` separately supplies Core styling. |
| AutoCompleteBox suggestions | Fluent default. |
| DatePicker and TimePicker flyouts | Fluent default. |
| CalendarDatePicker | Fluent default. |

`PopupSurfaceRenderer` checks real open popups. Set `NVT_POPUP_IMAGES_DIR` to `artifacts/popup-surface/` inside the worktree to export `combobox-{before|after}-{light|dark}.png`, `menuflyout-{before|after}-{light|dark}.png`, and `flyout-{before|after}-{light|dark}.png`. Before uses Fluent + ThemeTokens; after adds only PopupSurfaceTokens, retaining Fluent rows. `combobox-listrows-after-{light|dark}.png` additionally loads ListStyles. Each popup appears over a window painted with `NfcSurfaceBrush`, using synthetic English content. No files are exported unless the variable is set.

## Shared palette

Every existing key and type is retained. `Nfc*` names provide compatibility and do not imply an NFC-only look. Data colors stay in tools; Core adds none.

### Theme seeds

Merge `ThemeSeeds` after `ThemeTokens.axaml` in `Application.Resources.MergedDictionaries` (namespace `theme="using:Nvt.Core.Avalonia.Theme"`):

```xml
<theme:ThemeSeeds LightAccent="#2967A9" DarkAccent="#53A6FF"
                  LightNeutral="#64748B" DarkNeutral="#94A3B8" />
```

`LightAccent`, `DarkAccent`, `LightNeutral`, `DarkNeutral`, `LightDanger`, `DarkDanger`, `LightSuccess`, `DarkSuccess`, `LightWarning`, and `DarkWarning` are optional `Color?` properties. No seeds means no overrides. An explicit application key, flat or in its Light/Dark dictionary, wins. Normal merged-dictionary ordering applies to other providers. Both application and independent window variant switches resolve the matching seeds.

Accent replaces only `NfcAccentBrush`. It ignores the seed alpha, because the contrast floors cannot hold for a translucent accent, and adjusts lightness only when a floor requires it; existing `AccentBrush` derivation supplies the other roles. Other families use `ColorSeed.Derive`, preserving token lightness and alpha unless a contrast floor adjusts lightness, with default seeds read from `NfcBorderSoftBrush`, `NfcDangerTextBrush`, `NfcSuccessTextBrush`, and `NfcWarningTextBrush`. Defaults remain in compiled Core AXAML. Button tones follow the existing derivation.

Membership uses `NfcAccent*`, `NfcDanger*`/`NfcCritical*`/`Nvt.Toggle.DangerFill*`, `NfcSuccess*`, and `NfcWarning*`/`NfcCaution*`. Neutral includes `NfcText*`, `NfcBorder*`, `Nvt.Interaction.*`, the inline-owned fills and transparent borders, the app/surface/selection/secondary-pressed/divider/scrim brushes, form pressed fill, segment rest, and choice/expander foregrounds. Static aliases inherit the family of the brush owner, regardless of key enumeration order. In particular, inline error borders follow Danger and inline focus stays fixed with control focus; aliases do not classify the shared object again. Tests walk every merged token dictionary and reject a classified alias that disagrees with its target. Dynamic derived brushes keep their existing sources. Info, both focus rings, control focus, primary labels, toggle knobs, and the named transparent toggle/divider brushes stay fixed. Compiled-resource tests reject any unclassified color.

Set properties at XAML load time. The first seeded lookup captures both palettes; later property changes raise no resource notifications and are unsupported. Replace the provider to apply new seeds. Public provider members also include the default constructor, `HasResources`, and `TryGetResource`.

The compiled Slate and Earth demos, NFC/NFH/NFU accent seeds alone and with Slate neutrals, cool/pure/warm gray neutrals, saturated yellow (`#FACC15`) and very dark navy (`#172554`) accents use the same palette, interaction and button blend checks in Light and Dark. Gray (`#808080`), very light (`#F8FAFC`) and very dark (`#080B10`) seeds of each of the five families also run these shared contrast tables in both variants. One internal floor table uses `ColorContrast.EnsureRatio` to change only lightness to reach 4.5:1; aliases share the corrected brush:

- `NfcTextSecondaryBrush` on `Nvt.Interaction.PressedBrush` over `NfcSurfaceSubtleBrush` (Earth Light: about 4.486:1 before adjustment).
- `NfcAccentBrush` on `NfcSelectionSurfaceBrush` (yellow Light: 1.203057:1; navy Dark: 1.201646:1). Existing accent derivatives follow the corrected seed.
- `NfcTextMutedBrush` on `Nvt.Controls.SelectedBrush` (navy Light: 4.422477:1). An accent seed can require this correction even without a neutral seed; the selected blend amount is read from the compiled token.
- The three `Nvt.Toggle.DangerFill*` brushes against the fixed white `Nvt.Toggle.KnobBrush`. The same fills carry white checked danger toggle text and switch knobs. Gray Danger in Dark was 4.353203:1 before adjustment. In Light, aliases share the corrected Danger text brush.

The fixed-foreground audit covers these pairs in both variants (rest, hover and pressed where listed):

| Foreground / use | Fill brushes | Protection |
|---|---|---|
| `Nvt.Button.PrimaryLabelBrush`, primary buttons | `NfcAccentBrush`, `NfcAccentStrongBrush` | Accent contrast floor against selection; strong tint moves toward black in Light and white in Dark. |
| Same fixed label via `Nvt.Toggle.SelectedLabelBrush`, filled toggles and choice glyphs | `Nvt.Toggle.SelectedBrush`, `SelectedPointerOverBrush`, `SelectedPressedBrush` | Follow the guarded accent/strong pair; pressed blends toward strong neutral text. |
| Same fixed label, checked ordinary switch knobs | `Nvt.Toggle.SwitchOnBrush`, `SwitchPointerOverBrush`, `SwitchPressedBrush` | Same guarded sources and pressed blend. |
| White danger labels and knobs | `Nvt.Toggle.DangerFillBrush`, `DangerFillPointerOverBrush`, `DangerFillPressedBrush` | Explicit 4.5:1 seed floors. |
| White off/disabled switch knobs and disabled choice glyphs | `NfcBorderBrush`, `NfcTextDisabledBrush` | Neutral derivation retains their lightness; checked at the 3:1 graphic floor. |

The first four rows are checked at 4.5:1. Button tones and action chips use adaptive foregrounds: `NfcAccentStrongBrush`, `NfcDangerTextStrongBrush` or `NfcTextBrush` on the corresponding `Nvt.Button.<Tone>.HoverFillBrush` and `PressedFillBrush`; all six pairs are also checked at 4.5:1. Status chips/badges use `NfcTextSecondaryBrush` on `NfcSurfaceSubtleBrush`, or the Danger/Warning/Success text on its family surface. Soft/list/tab/form selection labels derive from the accent and strong neutral text on the three `Nvt.Controls.Selected*` fills; they have no fixed white foreground. These pairs retain the existing palette and interaction checks. There is no separate Core badge style.

Set `NVT_THEME_SEEDS_IMAGES_DIR` to an output folder when running `ThemeSeedsRenderer` to export six English PNGs, 1200 pixels wide: Default (no provider), Slate and Earth, each in Light and Dark. Every run compares all raw pixels of the same page without a provider and with an empty `ThemeSeeds`, even when no images are requested.

No seed still means no override, and default token colors remain unchanged.

### Neutral colors

| Token | Light | Dark |
|---|---|---|
| `NfcAppBackgroundBrush` | `#F1F5F9` | `#0B1220` |
| `NfcSurfaceBrush` | `#FFFFFF` | `#111827` |
| `NfcSurfaceSubtleBrush` | `#F8FAFC` | `#182337` |
| `NfcSelectionSurfaceBrush` | `#DCE5EF` | `#26364D` |
| `NfcSecondaryActionPressedBrush` | `#E2E8F0` | `#243247` |
| `NfcBorderBrush` | `#718096` | `#708198` |
| `NfcBorderSoftBrush` | `#94A3B8` | `#475569` |
| `NfcBorderMutedBrush` | `#CBD5E1` | `#334155` |
| `NfcDividerBrush` | `#E2E8F0` | `#273449` |
| `NfcTextStrongBrush` | `#0F172A` | `#F8FAFC` |
| `NfcTextBrush` | `#1E293B` | `#E2E8F0` |
| `NfcTextSecondaryBrush` | `#475569` | `#CBD5E1` |
| `NfcTextMutedBrush` | `#526176` | `#A1AEC2` |
| `NfcTextDisabledBrush` | `#68778C` | `#7B8CA5` |

`NfcBorderBrush` is the identifiable input boundary; soft, muted and divider brushes are decorative. Disabled controls and scroll thumbs share the disabled color; hovered thumbs use muted text.

### Semantic colors

| Token | Light | Dark |
|---|---|---|
| `NfcSuccessSurfaceBrush` | `#ECFDF5` | `#123024` |
| `NfcSuccessBorderBrush` | `#4D8E68` | `#4D9D75` |
| `NfcSuccessAccentBrush` | `#168043` | `#69CF99` |
| `NfcSuccessTextStrongBrush` | `#14532D` | `#BBF7D0` |
| `NfcSuccessTextBrush` | `#166534` | `#89DFB2` |
| `NfcSuccessEmphasisBrush` | `#166534` | `#89DFB2` |
| `NfcInfoSurfaceStrongBrush` | `#ECF3FC` | `#173248` |
| `NfcInfoTextBrush` | `#245B91` | `#8AC5F2` |
| `NfcWarningSurfaceBrush` | `#FFFBEB` | `#2D2313` |
| `NfcWarningBorderBrush` | `#A97925` | `#BB8A3D` |
| `NfcWarningAccentBrush` | `#946000` | `#E5B35D` |
| `NfcWarningAccentStrongBrush` | `#875400` | `#F5CE8A` |
| `NfcWarningTextSubtleBrush` | `#734A11` | `#F5CE8A` |
| `NfcWarningTextMutedBrush` | `#875400` | `#E5B35D` |
| `NfcWarningTextBrush` | `#875400` | `#F5CE8A` |
| `NfcWarningBorderStrongBrush` | `#946000` | `#E5B35D` |
| `NfcWarningTextStrongBrush` | `#70440B` | `#FFE9C4` |
| `NfcCautionSurfaceBrush` | `#FFFBEB` | `#2D2313` |
| `NfcCautionBorderBrush` | `#A97925` | `#BB8A3D` |
| `NfcCautionBorderSoftBrush` | `#BE913D` | `#9D773B` |
| `NfcCautionTextBrush` | `#875400` | `#F5CE8A` |
| `NfcDangerSurfaceBrush` | `#FFF1F3` | `#2B171E` |
| `NfcDangerBorderBrush` | `#C04A5C` | `#C96579` |
| `NfcDangerTextBrush` | `#A82035` | `#FFADB7` |
| `NfcDangerSurfaceMutedBrush` | `#FFE8ED` | `#321B24` |
| `NfcDangerBorderStrongBrush` | `#A82035` | `#FF8295` |
| `NfcDangerTextStrongBrush` | `#861B2C` | `#FFD0D7` |
| `NfcCriticalSurfaceBrush` | `#FFE4E6` | `#391D27` |
| `NfcCriticalBorderBrush` | `#A82035` | `#FF8295` |
| `NfcModalScrimBrush` | `#660F172A` | `#B30B1220` |

No informative text sits directly on the scrim; dialogs use opaque surfaces. Compatible success-emphasis, warning-muted, caution and critical names remain.

### Tool accents

Core defaults to NFC. An accent is one color expressed as seven `NfcAccent*` keys; a tool sets all seven below in application-scope Light/Dark resources. Adoption follows two steps (owner decision 2026-10-07):

1. Package PR: the tool pins the Core packages to the new version and changes no screen.
2. Look PR, approved by the owner: the tool loads `ThemeTokens`, `ButtonStyles` and `ScrollStyles`, sets only the seven `NfcAccent*` keys for its accent, moves its buttons to the Core roles, and deletes its local styles with the same purpose. Heights, corner radii and focus rings change in this same PR. The PR attaches before-and-after images in Light and Dark.

Overrides cannot restore a tool's old look. Some Core values are fixed, such as the 14 px scroll lane and the 14,0 button padding. Several states also share one key, such as the primary button background and border.

Tools do not override basic control styles locally. Core adds a role when a tool needs a variant. Focus colors are independent of accents.

| Tool / 工具 | Token | Light | Dark |
|---|---|---|---|
| NFC | `NfcAccentBrush` | `#1557E9` | `#5FA5FA` |
| NFC | `NfcAccentStrongBrush` | `#1148BE` | `#8FBFFB` |
| NFC | `NfcAccentSurfaceBrush` | `#EFF3FD` | `#1A2940` |
| NFC | `NfcAccentSurfaceSubtleBrush` | `#F7F9FE` | `#162034` |
| NFC | `NfcAccentBorderBrush` | `#1557E9` | `#5FA5FA` |
| NFC | `NfcAccentBorderStrongBrush` | `#1148BE` | `#8FBFFB` |
| NFC | `NfcAccentBorderLightBrush` | `#1557E9` | `#5FA5FA` |
| NFH | `NfcAccentBrush` | `#2967A9` | `#53A6FF` |
| NFH | `NfcAccentStrongBrush` | `#225489` | `#86C0FF` |
| NFH | `NfcAccentSurfaceBrush` | `#F0F4F9` | `#192941` |
| NFH | `NfcAccentSurfaceSubtleBrush` | `#F8FAFC` | `#152134` |
| NFH | `NfcAccentBorderBrush` | `#2967A9` | `#53A6FF` |
| NFH | `NfcAccentBorderStrongBrush` | `#225489` | `#86C0FF` |
| NFH | `NfcAccentBorderLightBrush` | `#2967A9` | `#53A6FF` |
| NFU | `NfcAccentBrush` | `#4A6F00` | `#82B11A` |
| NFU | `NfcAccentStrongBrush` | `#3D5B00` | `#97CD1E` |
| NFU | `NfcAccentSurfaceBrush` | `#F2F5ED` | `#1F2A25` |
| NFU | `NfcAccentSurfaceSubtleBrush` | `#F9FAF6` | `#182126` |
| NFU | `NfcAccentBorderBrush` | `#4A6F00` | `#82B11A` |
| NFU | `NfcAccentBorderStrongBrush` | `#3D5B00` | `#97CD1E` |
| NFU | `NfcAccentBorderLightBrush` | `#4A6F00` | `#82B11A` |

Filled buttons (see [Buttons that keep their colours](#buttons-that-keep-their-colours)) and enabled filled selections use `Nvt.Button.PrimaryLabelBrush`: `#FFFFFF` in Light and `#0B1220` in Dark. Tools keep this Core label role and override only the seven accent keys.

### Selection accents in core-v0.9.7

Selection follows the application accent at the existing strength, keeping the default NFC look nearly unchanged.
Tools see their application accent in lists, tabs, soft toggles, choice rows,
filled toggles, switch tracks, checked indicators, progress and splitter previews after setting only the seven keys above.
Existing public tokens such as `Nvt.List.SelectedLabelBrush` remain SolidColorBrush values and follow those overrides,
including when Core styles load globally in `Application.Styles` and the application changes theme variant.

| Role | Palette source | NFC Light | NFC Dark |
| --- | --- | --- | --- |
| Selected tint | `NfcSurfaceBrush` → `NfcAccentBrush`, 18% / 22% | `#D5E1FB` | `#223755` |
| Selected hover tint | `NfcSurfaceBrush` → `NfcAccentBrush`, 12% / 19% | `#E3EBFC` | `#20334F` |
| Selected pressed tint | `NfcSurfaceBrush` → `NfcAccentBrush`, 15% / 25% | `#DCE6FC` | `#243B5C` |
| Selected text and markers | `NfcAccentStrongBrush` → `NfcTextStrongBrush`, 22% / 45% | `#113D9D` | `#BEDAFB` |
| Filled selection | `NfcAccentBrush` | `#1557E9` | `#5FA5FA` |
| Filled hover | `NfcAccentStrongBrush` | `#1148BE` | `#8FBFFB` |
| Filled pressed | `NfcAccentStrongBrush` → `NfcTextStrongBrush`, 20% | `#113EA0` | `#A4CBFB` |
| Filled label / glyph / checked knob | `Nvt.Button.PrimaryLabelBrush` | `#FFFFFF` | `#0B1220` |
| Selected transparent rest | Hover tint at alpha zero | `#00E3EBFC` | `#0020334F` |

The internal `AccentBrush` adapter blends brush-valued `From` and `To` sources, both bound with `DynamicResource`.
Each ARGB channel is `From + Amount * (To - From)`, rounded to the nearest integer (ties to even).
The adapter takes this math from `ColorMix.Blend` in [Theming](Theming.md).
With only `From`, it forwards that brush's color and opacity; `Transparent` sets the resulting alpha to zero.
List, Tab, Form and Soft tokens retain their `StaticResource` aliases to the adapted `Nvt.Controls.*` brush objects.
In Dark, filled selections change from deep blue with white labels to the application accent with dark labels (`#0B1220`).
Danger, disabled, focus, neutral overlays and unchecked knobs keep their existing colors.
Choice labels retain their existing text color. Text classes keep their neutral roles except inside enabled, checked
`toggleSegment`, `toggleTab` and `toggleIcon` controls without `danger`, where they follow the filled control's foreground.
Text without a text class keeps the color it inherits or that the host sets.

To change the accent, replace the accent resource. Changing the `Color` of a brush that is already in resources does not update the derived selection brushes.
The derived brushes support tokens merged into application resources. Merging the tokens into one window in XAML and then switching the theme variant of a subtree is not supported.

### Neutral Dark palette (opt-in)

An application can replace the navy Dark palette with a neutral black one. Light is the same with either value.

```csharp
ThemeDarkPalettes.SetDarkPalette(Application.Current!.Resources, ThemeDarkPalette.Neutral);
```

- `ThemeDarkPalette.Navy` is the default. Without the call, every resource and control looks as before.
- Call it on the resources that merge `ThemeTokens.axaml` directly, in XAML or in code. The neutral dictionary goes directly after that merged dictionary, so application dictionaries merged later still win. Core finds it by `Nvt.Controls.PaletteMode`. Without it, the neutral dictionary goes last.
- Switching between `Navy` and `Neutral` updates the background, border and text of open tooltips in Dark. Application brush overrides still take precedence.
- Accent keys stay with the application. Selected row and rail tints follow them. The selected tab, segment and toggle grey does not.
- `ThemeSeeds` derives its colors from the navy palette, and a seeded key wins over this one. Do not combine the two.

| Token | Neutral Dark |
| --- | --- |
| `NfcAppBackgroundBrush` | `#0B0C10` |
| `NfcSurfaceBrush` | `#111318` |
| `NfcSurfaceSubtleBrush` | `#16181E` |
| `NfcSelectionSurfaceBrush` | `#282B34` |
| `NfcSecondaryActionPressedBrush` | `#2C2F38` |
| `NfcBorderBrush` | `#787A82` |
| `NfcBorderSoftBrush` | `#2E3038` |
| `NfcBorderMutedBrush`, `NfcDividerBrush` | `#17FFFFFF` |
| `NfcTextStrongBrush` | `#F5F3EE` |
| `NfcTextBrush` | `#ECEAE4` |
| `NfcTextSecondaryBrush` | `#B2B4BD` |
| `NfcTextMutedBrush` | `#A3A5AD` |
| `NfcTextDisabledBrush` | `#7B7D85` |
| `Nvt.Interaction.RestBrush` / `HoverBrush` / `PressedBrush` | `#00FFFFFF` / `#1AFFFFFF` / `#2EFFFFFF` |
| `Nvt.Interaction.HoverFillBrush` | `#2A2D35` |
| `Nvt.Interaction.PressedFillBrush`, `Nvt.Form.PressedFillBrush` | `#33363F` |
| `Nvt.Input.Inline.FillBrush`, `DisabledFillBrush` | `#1E2028` |
| `Nvt.Input.Inline.HoverFillBrush` | `#2A2D35` |
| `Nvt.Toggle.SegmentRestBrush` | `#00242529` |
| `Nvt.Tab.SelectedFillBrush`, `SelectedHoverFillBrush`, `SelectedPressedFillBrush` | `#45464A` |
| `Nvt.Tab.SelectedTextBrush` | `NfcTextStrongBrush` |
| `NfcModalScrimBrush` | `#B30B0C10` |
| `Nvt.Button.PrimaryLabelBrush` | `#0B0C10` |

Semantic colors are the same as in the navy palette.

Selection differs from the navy palette in these ways. A selected item always leads a hovered unselected one in luminance, on its area and on its brightest paint.

| Role | Neutral Dark |
| --- | --- |
| Selected tab, `toggleTab` and segment cell | `Nvt.Tab.SelectedFillBrush` `#45464A` at rest, hover and pressed. A click changes nothing, so there is no feedback. |
| Selected toggle that a second click turns off: `actionGhost`, chip, neutral, primary and icon toggles, `toggleIcon`, `toggleSoft`, `active` chips and flat buttons. Not `marked` flat or rail toggles | `#45464A`. Hover is `Nvt.Controls.ToggledPointerOverFillBrush` `#505156`. Pressed is `Nvt.Controls.ToggledPressedFillBrush` `#5A5B60`. Accent frames stay. |
| Label on those fills | `NfcTextStrongBrush`, also on a selected toggle with `ButtonTone.Danger`. The `actionDanger` role and the `danger` class keep their own colors. |
| Selected `actionGhost` toggle that is not `flat` | The border takes the fill color. |
| Unselected `actionGhost` toggle that is not `flat` | No ring. Hover and pressed are the translucent `Nvt.Interaction.HoverBrush` and `PressedBrush` layers in the Default, Accent and Neutral tones. |
| Unselected chip, neutral, icon or primary toggle | Hover and pressed are `Nvt.Interaction.HoverFillBrush` and `PressedFillBrush` in the Default, Accent and Neutral tones. The tone border stays. |
| Segmented control | The track is `Nvt.Controls.SegmentTrackBrush` `#242529`. An unselected cell hovers on `Nvt.Controls.SegmentHoverFillBrush` `#35363A` and presses on `#45464A`. |
| Selected `actionDanger` toggle | `Nvt.Button.Danger.PressedFillBrush`. The ring brightens while pressed. |
| `marked` tabs | `#45464A`, plus the mark |
| `marked` rows, rail items and flat toggles, and selected list, combo and choice rows | An accent tint, not `#45464A`: `NfcSurfaceBrush` → `NfcAccentBrush`, 28% / 26% / 30% at rest / hover / pressed. The tint is capped so muted text keeps 4.6:1 / 4.7:1 / 4.5:1. |
| Check box and radio button | An unchecked hovered indicator keeps the rest border. |

The grey fills do not follow the accent. An application override of `Nvt.Toggle.Selected*` or `Nvt.Toggle.SoftChecked*` does not change them in this palette.

Without color, a selected item keeps these cues: the indicator bar on tabs, the SemiBold label on `toggleTab`, segments and `toggleIcon`, and the outline on `toggleSoft`. Ghost and flat toggles differ by fill luminance only.

Rest, hover and selected rise in luminance on `#111318`, `#16181E`, `#0B0C10` and `#0A0A0A`. Each step is at least 1.25:1:

| Control | Rest | Unselected hover | Selected | Rest to hover | Hover to selected |
| --- | --- | --- | --- | --- | --- |
| Tab, `toggleTab`, ghost and soft toggle | surface | `#232323` to `#2E3035` (10% white) | `#45464A` | 1.26 to 1.34 | 1.40 to 1.67 |
| Chip and neutral toggle | surface | `#2A2D35` | `#45464A` | 1.29 to 1.44 | 1.46 |
| `toggleIcon` | `#16181E` | `#2A2D35` | `#45464A` | 1.29 | 1.46 |
| Segment cell | `#242529` | `#35363A` | `#45464A` | 1.27 | 1.28 |

`NfcTextStrongBrush` reads 8.50:1 on `#45464A`, 7.14:1 on `#505156` and 6.11:1 on `#5A5B60`. The focus ring keeps 3.59:1 on `#45464A`.

Buttons differ in two more ways:

- A resting borderless icon button (`actionIconButton actionGhost` with the default tone) has a `NfcTextSecondaryBrush` glyph here and an `NfcAccentBrush` glyph otherwise.
- A pressed filled primary button (`floating`, or `actionGhost flat`) draws `Nvt.Button.PrimaryPressedFillBrush`: `NfcAccentBrush` 15% toward `NfcAppBackgroundBrush`. The label keeps 4.5:1. Set accent keys at application level for it.

Toggle switches, check marks in menus and the console search flag show their state by position or shape, not by luminance.

The styles read `Nvt.Controls.PaletteMode`. It is `Default`, and `Neutral` in this palette. Each styled control carries the value, and the rules that match `Neutral` change nothing while it is `Default`.

Lowest contrast ratios, per application accent (`NfcAccentBrush`):

| Pair | `#5FA5FA` (NFC) | `#53A6FF` (NFH) | `#82B11A` (NFU) | `#F2EFE6` (near white) | Floor |
| --- | --- | --- | --- | --- | --- |
| Selected text on the selected tints | 7.43 | 7.45 | 7.45 | 10.42 | 4.5 |
| Muted text on the selected tints | 4.50 | 4.51 | 4.54 | 4.50 | 4.5 |
| Tab indicator on `#45464A` | 3.70 | 3.71 | 3.70 | 8.20 | 3 |

On the neutral surfaces the lowest ratios are: secondary text 6.47, muted text 5.44, disabled text 3.26 and input border 3.12. Disabled text reaches 4.53 on `NfcSurfaceBrush`.

A near-white accent also needs dark accent surfaces. `NfcAccentSurfaceBrush` `#2C2D31` and `NfcAccentSurfaceSubtleBrush` `#1F2024` meet the floors. `#3E3F43` puts muted text at 4.28:1 and input borders at 2.46:1.

## Sizes and radii

| Item | Token / value |
|---|---|
| Control height / 控制項高度 | `NfcControlHeight` = 32 |
| Compact corners / 緊湊圓角 | `NfcCompactCornerRadius` = 6 |
| Surface corners / 表面圓角 | `NfcSurfaceCornerRadius` = 8 |
| Button and chip corners / 按鈕與膠囊圓角 | `NfcPillCornerRadius` = 999. Toned icon buttons / 色調圖示按鈕: `NfcCompactCornerRadius` = 6 |
| Text padding / 文字內距 | 14 horizontal / 水平, 0 vertical / 垂直 |
| Icon button / 圖示按鈕 | 32 × 32, padding / 內距 0. `small`: `Nvt.Button.SmallIconSize` = 26 |
| Button border / 按鈕邊界 | `Nvt.Button.BorderThickness` = Thickness 1 |
| Primary pressed frame (selected, or keeping its colours) / 主要按鈕按下邊界（已選取或保留原色） | `Nvt.Button.PrimaryPressedBorderThickness` = Thickness 2 |
| Marked flat ghost border / 標記平面按鈕邊界 | `Nvt.Button.MarkedBorderThickness` = Thickness 2 |
| Status chip border / 狀態膠囊邊界 | `Nvt.ChipStatus.BorderThickness` = Thickness 1 |
| Single-line field guidance / 單行欄位原則 | 32, padding / 內距 `12,0`, Pill / Square radius / 圓角 `999` / `6` |
| Spacing / 間距 | `NfcSpace2/4/8/12/16/24`; `NfcFieldSpacing` = 4 |

All values are logical pixels; do not multiply by DPI again. Button content is centered, single-line, trimmed by character ellipsis and clipped. Icons inherit their composed color role. Containers reserve 4 px for focus; 8 px between adjacent controls is recommended. Joined edges have zero radius; multiline editors and data visuals are not constrained to 32 px. Fonts and fallbacks are unchanged. `FormStyles.axaml` provides shared input-control styles.

Button and status chip outline thickness tokens live in `ThemeTokens.axaml`; soft toggle outline thickness tokens live in `ToggleTokens.axaml`.
All six are `Thickness` resources read through `DynamicResource`. Override them in application or window resources before or after controls are shown.
Defaults retain the existing outlines in both themes and shapes. A checked soft toggle uses its pointer-over thickness while hovered and returns to its checked thickness when the pointer leaves.
The unmarked `flat` button keeps its zero border thickness.

`ThemeTokens.axaml` also holds the frame widths of the panels and the number scrubber: `Nvt.Panel.BorderThickness`, `Nvt.Panel.DividerThickness`, `Nvt.NumberScrubber.BorderThickness` and `Nvt.NumberScrubber.SpinBorderThickness`. See [Panels](Panels.md) and [Inputs](Inputs.md) for their defaults.

## Button roles and states

Public classes are `actionPrimary`, `actionNeutral`, `actionDanger`, `actionGhost`, `actionIconButton`, `chipAction` and `Border.chipStatus`. `flat` is a modifier class for `actionGhost`. `small`, `backed` and `floating` are modifiers described below. Interactive roles support both `Button` and `ToggleButton`. A role alone gives the complete look. Former layout classes `actionTextButton`, `actionChip` and `actionButton` are not public roles. No global Button/ToggleButton rule exists, so controls without a role receive no setters from this file.

### Tone states

An enabled, unselected button draws one of three tones: Accent, Danger or Neutral. At rest it has no visible fill or border. A button is selected when it is a checked toggle or has `chipAction active`. Without `ButtonTone.Tone`, the classes choose the tone. A chip with `actionPrimary`, `actionNeutral` or `actionDanger` follows that role:

| Classes | Tone | Rest text and icon |
|---|---|---|
| `actionPrimary` | Accent | `NfcAccentBrush` |
| `actionNeutral` | Neutral | `NfcTextBrush` |
| `actionDanger` | Danger | `NfcDangerTextBrush` |
| `actionGhost` without `flat` or `chipAction`, also with `actionPrimary`, `actionNeutral` or `actionDanger` | Neutral | `NfcTextSecondaryBrush` |
| `chipAction` without `actionPrimary`, `actionNeutral` or `actionDanger` | Neutral | `NfcTextBrush` |
| `actionIconButton` without `actionDanger`, also with `actionPrimary`, `actionNeutral` or `actionGhost` | Accent | `NfcAccentBrush` |
| `actionIconButton actionDanger` | Danger | `NfcDangerTextBrush` |

`<Tone>` in the next table is `Accent`, `Danger` or `Neutral`.

| State | Background | Border | Text and icon |
|---|---|---|---|
| rest | `Nvt.Button.<Tone>.RestBrush` (invisible) | `Nvt.Button.<Tone>.RestBrush` (invisible) | Rest colour from the table above |
| hover | `Nvt.Button.<Tone>.HoverFillBrush` | `Nvt.Button.<Tone>.HoverBorderBrush` | Accent: `NfcAccentStrongBrush`. Danger: `NfcDangerTextStrongBrush`. Neutral: `NfcTextBrush` |
| flyout open | Same as hover | Same as hover | Same as hover |
| pressed | `Nvt.Button.<Tone>.PressedFillBrush` | `Nvt.Button.<Tone>.PressedBorderBrush` | Same as hover |
| disabled, unselected | `Transparent` | `Transparent` | `NfcTextDisabledBrush` |

Text buttons and chips keep pill corners. A toned `actionIconButton` uses `NfcCompactCornerRadius` (6). The border is 1 DIP and opacity stays 1 in every state.

### Tone override and modifiers

The attached property `ButtonTone.Tone` overrides the tone of one `Button` or `ToggleButton`. Its type is `ButtonToneKind`: `Default`, `Accent`, `Danger` or `Neutral`. `Default` lets the classes decide. Code uses `ButtonTone.GetTone` and `ButtonTone.SetTone`. Styles can select on the property.

An explicit tone changes only enabled, unselected toned buttons. Neutral on a text `actionGhost` without `chipAction` keeps `NfcTextSecondaryBrush` at rest. The property does not change disabled colours, selected colours or the buttons listed under [Buttons that keep their colours](#buttons-that-keep-their-colours). It can change the [focus ring](#focus-ring).

| Modifier class | Applies to | Effect |
|---|---|---|
| `small` | Toned `actionIconButton` | Width, height and minimum size become `Nvt.Button.SmallIconSize` (26) |
| `backed` | Enabled, unselected toned `actionIconButton` | The rest background becomes `NfcSurfaceBrush`. Hover, flyout open and pressed use the tone fills. The rest border stays invisible |
| `floating` | A button with a role class | The button keeps the colours it had before the tone states, with a filled primary role. It also ignores `small`, `backed`, the tone colours and the compact icon corner |

```xml
<!-- xmlns:theme="using:Nvt.Core.Avalonia.Theme" -->
<Button Classes="actionIconButton small backed" theme:ButtonTone.Tone="Neutral" />
<Button Classes="actionPrimary floating" />
<Style Selector="Button[(theme|ButtonTone.Tone)=Danger]" />
```

### Derived tone tokens

`ButtonToneTokens.axaml` defines 15 brushes, and `ThemeTokens.axaml` merges it. Each brush blends `NfcSurfaceBrush` toward the target by the amount shown. Each `RestBrush` has the colour of its hover fill at alpha zero, so a hover fade keeps its hue. The Accent brushes follow the application accent. The rules for [replacing accent resources](#selection-accents-in-core-v097) apply.

| Token | Blend target | Light | Dark |
|---|---|---|---|
| `Nvt.Button.Accent.RestBrush` | `NfcAccentBrush` | 20%, alpha 0 | 21%, alpha 0 |
| `Nvt.Button.Accent.HoverFillBrush` | `NfcAccentBrush` | 20% | 21% |
| `Nvt.Button.Accent.HoverBorderBrush` | `NfcAccentBrush` | 45% | 55% |
| `Nvt.Button.Accent.PressedFillBrush` | `NfcAccentBrush` | 26% | 28% |
| `Nvt.Button.Accent.PressedBorderBrush` | `NfcAccentBrush` | 60% | 70% |
| `Nvt.Button.Danger.RestBrush` | `NfcDangerTextBrush` | 16%, alpha 0 | 18%, alpha 0 |
| `Nvt.Button.Danger.HoverFillBrush` | `NfcDangerTextBrush` | 16% | 18% |
| `Nvt.Button.Danger.HoverBorderBrush` | `NfcDangerTextBrush` | 45% | 55% |
| `Nvt.Button.Danger.PressedFillBrush` | `NfcDangerTextBrush` | 26% | 28% |
| `Nvt.Button.Danger.PressedBorderBrush` | `NfcDangerTextBrush` | 60% | 70% |
| `Nvt.Button.Neutral.RestBrush` | `NfcTextBrush` | 16%, alpha 0 | 18%, alpha 0 |
| `Nvt.Button.Neutral.HoverFillBrush` | `NfcTextBrush` | 16% | 18% |
| `Nvt.Button.Neutral.HoverBorderBrush` | `NfcTextBrush` | 45% | 55% |
| `Nvt.Button.Neutral.PressedFillBrush` | `NfcTextBrush` | 26% | 28% |
| `Nvt.Button.Neutral.PressedBorderBrush` | `NfcTextBrush` | 60% | 70% |

### Buttons that keep their colours

The tone states do not apply to these buttons:

- `actionGhost.flat`, including `rail` and `marked`.
- Buttons that combine a role with `toggleSegment`, `toggleTab` or `toggleIcon`, also with `actionIconButton`.
- Buttons with the `floating` class.
- Checked toggles and `chipAction.active`, enabled or disabled, also with `actionIconButton`. They keep the selected and disabled looks below.
- Console level switches. They use `toggleSoft`.
- The Console search flag (only matches), checked or not. It keeps the previous look and corners of its role. The Console styles set its checked colours and its muted unchecked glyph.

For buttons that keep their colours, the colour role selects these states. A `chipAction` or `actionIconButton` without a colour role uses the neutral rows. Toggle roles also follow `ToggleStyles.axaml` when it is loaded after the button styles.

| Role | State | Background | Border | Foreground |
|---|---|---|---|---|
| `actionPrimary` | rest | `NfcAccentBrush` | `NfcAccentBrush` | `Nvt.Button.PrimaryLabelBrush` |
| `actionPrimary` | hover / pressed | `NfcAccentStrongBrush` | `NfcAccentStrongBrush` | `Nvt.Button.PrimaryLabelBrush` |
| `actionNeutral` | rest | `NfcSurfaceBrush` | `NfcBorderBrush` | `NfcTextBrush` |
| `actionNeutral` | hover | `Nvt.Interaction.HoverFillBrush` | `NfcBorderBrush` | `NfcTextBrush` |
| `actionNeutral` | pressed | `Nvt.Interaction.PressedFillBrush` | `NfcBorderBrush` | `NfcTextBrush` |
| `actionDanger` | rest | `NfcDangerSurfaceBrush` | `NfcDangerBorderBrush` | `NfcDangerTextBrush` |
| `actionDanger` | hover | `NfcDangerSurfaceMutedBrush` | `NfcDangerBorderStrongBrush` | `NfcDangerTextBrush` |
| `actionDanger` | pressed | `NfcCriticalSurfaceBrush` | `NfcCriticalBorderBrush` | `NfcDangerTextStrongBrush` |
| `actionGhost` | rest | `Nvt.Interaction.RestBrush` | `Transparent` | `NfcTextSecondaryBrush` |
| `actionGhost` | hover | `Nvt.Interaction.HoverBrush` | `Transparent` | `NfcTextBrush` |
| `actionGhost` | pressed | `Nvt.Interaction.PressedBrush` | `Transparent` | `NfcTextBrush` |
| All except `actionGhost.flat` | disabled | `NfcSurfaceSubtleBrush` | `NfcBorderMutedBrush` | `NfcTextDisabledBrush` |
| `actionGhost.flat` | rest / hover / pressed | same as `actionGhost` | `Transparent` | same as `actionGhost` |
| `actionGhost.flat` | disabled | `Transparent` | `Transparent` | `NfcTextDisabledBrush` |
| `actionGhost.flat` | active / checked | `NfcAccentSurfaceBrush` | `Transparent` | `NfcAccentStrongBrush` |
| `actionGhost.flat` | active_hover / checked_hover | `NfcSelectionSurfaceBrush` | `Transparent` | `NfcAccentStrongBrush` |
| `actionGhost.flat` | active_pressed / checked_pressed | `Nvt.Interaction.PressedFillBrush` | `Transparent` | `NfcAccentStrongBrush` |
| `chipStatus` | rest / disabled | `NfcSurfaceSubtleBrush` | `NfcBorderMutedBrush` | `NfcTextSecondaryBrush` |
| `chipStatus.warning` | rest / disabled | `NfcWarningSurfaceBrush` | `NfcWarningBorderBrush` | `NfcWarningTextBrush` |
| `chipStatus.danger` | rest / disabled | `NfcDangerSurfaceBrush` | `NfcDangerBorderBrush` | `NfcDangerTextBrush` |
| `chipStatus.success` | rest / disabled | `NfcSuccessSurfaceBrush` | `NfcSuccessBorderBrush` | `NfcSuccessTextBrush` |

### Selected and disabled buttons

| Selected control | State | Background | Border | Foreground |
|---|---|---|---|---|
| Checked toggle without `actionDanger`, and `chipAction.active` | selected | `NfcAccentSurfaceBrush` | `NfcAccentBorderBrush` | `NfcAccentStrongBrush` |
| Same | selected_hover | `NfcAccentSurfaceSubtleBrush` | `NfcAccentBorderStrongBrush` | `NfcAccentStrongBrush` |
| Same | selected_pressed | `Nvt.Interaction.PressedFillBrush` | `NfcAccentBorderStrongBrush` | `NfcAccentStrongBrush` |
| Checked `actionDanger` toggle | checked / checked_hover | `NfcDangerSurfaceMutedBrush` | `NfcDangerBorderStrongBrush` | `NfcDangerTextStrongBrush` |
| Checked `actionDanger` toggle | checked_pressed | `NfcCriticalSurfaceBrush` | `NfcCriticalBorderBrush` | `NfcDangerTextStrongBrush` |

The table covers buttons outside `actionGhost.flat` and the toggle roles. An ordinary Button has no checked state. Status warning/danger/success modifiers use the semantic surfaces, text and borders above. Statuses have no interactive, selected or focus state and keep informative colors and opacity 1 when disabled.

Without `marked`, `actionGhost.flat` is rectangular (corner radius 0) and has no border in any state (`BorderThickness` 0, so an auto-sized flat ghost is 2 DIP narrower than the pill), so a selected control shows only the accent surface and text. Use `Button.actionGhost.flat.active` or `ToggleButton.actionGhost.flat:checked`. The keyboard ring stays. Its corners follow the control radius plus 4, so it is 4 DIP at radius 0. Stack flat items with a gap of at least 4 DIP so the rings do not overlap. The bordered `actionGhost:checked` pill keeps its colors.

Disabled has priority over hover, press, checked and active. Unselected toned buttons draw no fill and no border when disabled. `actionGhost.flat` also stays `Transparent`. Checked toggles, `chipAction.active` and the other buttons that keep their colours use `NfcSurfaceSubtleBrush` and `NfcBorderMutedBrush`. All use `NfcTextDisabledBrush` and opacity 1, so nothing is dimmed twice. Toggle roles follow `ToggleStyles.axaml`.

Background, border and foreground transitions last 120 ms. Pressing disables transitions. The 2 px inner pressed edge of `actionPrimary` appears only on selected buttons and on buttons that keep their colours. It is an overlay that does not move content. Toned unselected buttons do not draw it. Focus appears immediately. `.reducedMotion` on the control or any ancestor disables transitions.

### Default button

A `Button` with `IsDefault="True"` and `actionPrimary`, `actionNeutral`, `actionDanger`, `actionGhost` or `chipAction` has a SemiBold label. The tone states add no filled look to it.

`ConfirmDialog` and `WarningDialog` set a default button:

- `WarningDialog` makes OK the default.
- `ConfirmDialog` makes Confirm the default at first.
- The optional property `ConfirmDialog.DefaultButton` accepts `ConfirmDialogButton.Confirm` or `ConfirmDialogButton.Cancel`. The chosen button becomes the default and moves to the rightmost position. An undefined value throws `ArgumentOutOfRangeException`.
- `emphasizeCancel` does not change the default button.

Enter runs the default button unless another button has keyboard focus. For a destructive confirmation, set `DefaultButton` to `ConfirmDialogButton.Cancel`. See [Dialogs](Dialogs.md).

### Tone contrast

`ButtonToneTests` enforces the floors below on `NfcSurfaceBrush` and `NfcSurfaceSubtleBrush`, in both themes, with the Core default, NFC, NFH and NFU accents. The minimum columns are computed from the token values for the NFC, NFH and NFU accents. They are not pinned by a test. The disabled row comes from `PaletteContrastTests`.

| Measurement | Enforced floor | Computed minimum, Light | Computed minimum, Dark |
|---|---|---:|---:|
| Hover fill / surface | 1.25:1 | 1.259:1 | 1.263:1 |
| Pressed fill / surface | Stronger than hover | 1.389:1 | 1.467:1 |
| Accent, Danger and Neutral rest text / surface | 4.5:1 | 5.564:1 | 6.182:1 |
| Ghost rest text / surface | 4.5:1 | 7.243:1 | 10.600:1 |
| Hover text / hover fill | 4.5:1 | 5.722:1 | 6.413:1 |
| Pressed text / pressed fill | 4.5:1 | 5.188:1 | 5.540:1 |
| Hover border / surface | None | 1.898:1 | 2.622:1 |
| Pressed border / surface | None | 2.481:1 | 3.569:1 |
| Disabled text / surface | 3:1 | 4.358:1 | 4.599:1 |

`ButtonToneTests` also composes the rest, hover and pressed text of `actionPrimary`, `actionNeutral`, `actionDanger`, `actionGhost` and `chipAction` with every `ButtonToneKind`, for both control types, at the same 4.5:1 floor.

### Moving a host to the tone states

- Add `floating` to an existing floating button that uses one of these roles. Without it, the button has no fill at rest.
- `actionIconButton` with `actionNeutral` or `actionGhost` now draws the Accent tone. Set `ButtonTone.Tone="Neutral"` where it must stay neutral.
- Make Cancel the default in destructive confirmations.

### Rail items

Add `rail` to `Button` or `ToggleButton` with `Classes="actionGhost flat rail"`; add `marked` for a selection frame.
The item is 56 DIP wide and at least 52 DIP high, with 4 DIP padding and centered content.
Pass a vertical `StackPanel` containing an icon that inherits foreground (for example `PathIcon`) and a `TextBlock` caption. The role supplies a 4 DIP gap, caption size 11, and one-line ellipsis. Do not give the icon or caption a fixed foreground.
All flat and marked states, application accents, keyboard focus and `reducedMotion` keep their existing behavior. Flat corners remain rectangular in both shapes.
For a selected marked rail item, pressed uses `Nvt.Interaction.PressedFillBrush` instead of the translucent pressed layer. With the NFC, NFH and NFU palettes, strong accent captions then keep 4.5:1 on application, surface and subtle backgrounds, including Dark. The frame and text still follow the application accent.
The application owns the rail container, collapse behavior and navigation. Leave room for the exterior focus ring.

### Marked selection

Targeted for `core-v0.9.7`, the opt-in `marked` modifier supports navigation and quick toggles. Defaults do not change.
Use `Button.actionGhost.flat.marked.active` or `ToggleButton.actionGhost.flat.marked:checked`.
Use `ListBox.marked > ListBoxItem` (its own rows, not rows of a nested list), `ListBoxItem.marked`, or `ComboBoxItem.marked` for list rows.
Use `TabControl.marked > TabItem` (its own tabs, not tabs of a nested control) or `TabItem.marked` for tabs.

Buttons show a 2 px frame in `NfcAccentBrush`. They reserve the same 2 px with a transparent border when unselected, so selection does not move content.
Lists keep their existing indicator in `NfcAccentStrongBrush`. Tabs keep their existing indicator in `NfcAccentBrush`.
Selected text uses `NfcAccentStrongBrush`. Every accent reference uses `DynamicResource` directly, so application overrides of the seven accent keys update attached controls.
The visible mark distinguishes selection from hover in grey scale. Keyboard focus retains the existing ring.

| State | Background | Text and mark |
| --- | --- | --- |
| Rest | Transparent. | Use existing rest text. Hide the mark. |
| Hover | Show the neutral `Nvt.Interaction.HoverBrush` overlay. | Use existing hover text. Hide the mark. |
| Pressed | Show the stronger neutral `Nvt.Interaction.PressedBrush` overlay. | Use existing pressed text. Hide the mark. |
| Selected | Transparent. | Use strong accent text. Show the mark. |
| Selected + hover | Show only the neutral hover overlay. | Keep selected text and mark. |
| Selected + pressed | Show only the neutral pressed overlay. | Keep selected text and mark. |
| Disabled | Transparent. | Use `NfcTextDisabledBrush`. Hide the mark. |
| Selected + disabled | Transparent. | Use `NfcTextDisabledBrush` for text and mark. |

Pressed wins over hover. Disabled wins over both, including when selected.
A button whose flyout is open keeps the hover overlay; a selected one also keeps its mark.
`MarkedSelectionTests` covers the state table through all seven selector entry points in both themes, stable button layout, the exterior button ring, live application accent overrides, and mark contrast on composed rest, hover, and pressed surfaces for NFC, NFH, and NFU.
The button XML contract baseline includes only the new `marked` rules. Existing rules, templates, token keys, and C# APIs stay unchanged.

### Focus ring

| Token | Light | Dark |
|---|---|---|
| `Nvt.Focus.RingBrush` | `#1F6FD1` | `#4DA3FF` |
| `Nvt.Focus.DangerRingBrush` | `#C62828` | `#FF6B6B` |

`Nvt.Focus.RingThickness` is Thickness 2, and all three focus tokens live in `ThemeTokens.axaml`. Every interactive role defaults to `FocusAdorner=null`, disabling the default rectangle. Only `:focus-visible` shows the Border adorner. Keyboard navigation such as Tab shows it, and pointer focus does not. Focus moved by [reveal focus](Focus.md) shows no ring. `Margin=-4` gives a 2 px ring and 2 px exterior gap, with `IsHitTestVisible=False` and `AdornerLayer.IsClipEnabled=False`. Corners follow live control radius changes: pills keep 999 and each rectangular corner adds 4, so a toned icon button has 10. The style resource `Nvt.Focus.RingRadiusConverter` computes the ring corners. Focus changes no background, border or foreground at rest, hover, checked or active.

The ring is red (`Nvt.Focus.DangerRingBrush`) in these cases. All other cases use blue.

- `actionDanger` with `ButtonTone.Tone` unset. A chip must also draw the Danger tone.
- `actionDanger` with `actionIconButton`, `floating`, `actionGhost.flat` or a toggle role, with any tone. This does not apply to chips.
- `ButtonTone.Tone="Danger"` on any button that takes the tone states, with text or with an icon.

So a toned `actionDanger` text button or chip with tone Accent or Neutral has a blue ring. Selected chips keep the blue ring.

## Breaking changes since core-v0.1.0

Core 0.2.0 introduces the shared palette and button roles. This section is its release note. The following classes, selectors and resources shipped in `core-v0.1.0` are removed or replaced; no compatibility aliases are provided.

| Removed or replaced item in 0.1.0 | Replacement in 0.2.0 |
|---|---|
| `Button.semanticAction` | `actionNeutral` |
| `Button.semanticAction.command` | `actionGhost` |
| `Button.secondary` | `actionNeutral` |
| `Button.primary` | `actionPrimary` |
| `Button.action` | `actionPrimary` |
| `Button.danger` | `actionDanger` |
| `Button.command` | `actionGhost` |
| `Button.breadcrumb` | `actionGhost` |
| `Button.browseAction` | `actionNeutral` |
| `Button.iconButton` | `actionIconButton` |
| `Button.iconButton.codeBlockCopy` | `actionIconButton` |
| `Button.inlineEdit` | `actionIconButton` plus `actionGhost` |
| `Button.summaryChip` | `chipAction` |
| `Button.closeButton` | No Core replacement; define in the tool |
| `Button.fileRevealAction` | No Core replacement; define in the tool |
| `Button.railAction` (and `.reducedMotion`) | Use `actionGhost flat rail` for the shared item layout. The tool keeps rail behavior. `.reducedMotion` remains for every shared role |
| `Button.primaryRailAction` | No Core replacement; define in the tool |
| `railActionIcon`, `railActionLabel`, `railActionIconSlot` | No Core replacement; define in the tool |
| Resource `NfcSemanticButtonTheme` (ControlTheme) | No replacement resource; use a shared role class |
| Global `Button` rule (theme and null `FocusAdorner`) | Removed; add a role class. Without a role, a button falls back to Fluent, including its focus visual |
| Dialog class `confirmDialogActionButton` (`DialogsStyles.axaml`) | `actionNeutral` or `actionPrimary` |
| `Button.danger Path.confirmDialogDangerIcon` selector | `Button.actionDanger Path.confirmDialogDangerIcon` |
| Panel header's own template, `PART_ContentPresenter`, 12,10 padding, 10,10,0,0 radius and panel root clip | `actionGhost` role; load `ButtonStyles.axaml` before `PanelsStyles.axaml`. The shared template uses 14,0 padding and pill corners; the panel root no longer clips the exterior ring |

Product roles such as `railAction`, `primaryRailAction`, `closeButton` and `fileRevealAction` remain in each tool. A tool can now compose `actionGhost flat rail` for the shared rail item layout. The global `Button` rule is gone: a button without a role class falls back to Fluent, including Fluent's focus visual.

No existing `ThemeTokens.axaml` key or type is removed or renamed. Token and behavior changes are summarized below; the palette, accent and size tables above give the current values.

| Area | Change from 0.1.0 |
|---|---|
| Palette | Light/Dark neutral surfaces, state colors, text, borders, semantic colors and NFC's seven accent values now use the shared palette. Existing names are retained, including caution, critical and success-emphasis aliases |
| Sizes and spacing | Role buttons are 32 px high with 14,0 padding; icon buttons are 32 × 32 with zero padding. Dialog actions previously used 36/40 px. `NfcFieldSpacing` changes from 3 to 4; `NfcSpace2/4/8/12/16/24` values are retained |
| Radii | Token values remain `NfcCompactCornerRadius` = 6, `NfcSurfaceCornerRadius` = 8 and `NfcPillCornerRadius` = 999. Shared buttons and panel headers use pill corners; rectangular ring corners follow the control radius plus 4 |
| Focus | Shared roles replace the suppressed default adorner with a keyboard-only 2 px ring and 2 px gap. Blue is `#1F6FD1` / `#4DA3FF` and danger red is `#C62828` / `#FF6B6B` in Light/Dark; selected danger chips keep blue. Unclassified buttons keep Fluent's focus visual |
| New token keys | `NfcControlHeight` = 32; `Nvt.Focus.RingBrush`, `Nvt.Focus.DangerRingBrush`, `Nvt.Focus.RingThickness` = Thickness 2; `Nvt.Button.PrimaryLabelBrush` = `#FFFFFF` / `#0B1220` in Light/Dark |
| New style resource | `Nvt.Focus.RingRadiusConverter` follows each control corner; color, size and radius tokens are referenced through `DynamicResource` |

## Role migration

The three approved `role_mapping` sections supply every NFC (59), NFH (105) and NFU (22) source class/combination below. Product-role behavior and layout stay in the tool; shared basic appearance comes from Core role composition.

| Tool | Current class | Shared role or destination |
|---|---|---|
| NFC | `action` | `actionPrimary` |
| NFC | `activityFilter` | product role, kept in the tool |
| NFC | `bankScope` | product role, kept in the tool |
| NFC | `bankViewSwitch` | product role, kept in the tool |
| NFC | `breadcrumb` | `actionGhost` |
| NFC | `browseAction` | `actionNeutral` |
| NFC | `closeButton` | product role, kept in the tool |
| NFC | `command` | `actionGhost` |
| NFC | `configSelected` | product role, kept in the tool |
| NFC | `danger` | `actionDanger` |
| NFC | `fileRevealAction` | product role, kept in the tool |
| NFC | `hexApplyChange` | `actionNeutral` |
| NFC | `hexAsciiSearch` | `actionIconButton` + `actionGhost` |
| NFC | `hexChangedBlockNavigator` | product role, kept in the tool |
| NFC | `hexChangedBlockRow` | product role, kept in the tool |
| NFC | `hexGoToAddress` | `actionIconButton` + `actionGhost` |
| NFC | `hexInspectorAction` | `actionIconButton` |
| NFC | `iconButton` | `actionIconButton` |
| NFC | `iconButton.codeBlockCopy` | `actionIconButton` |
| NFC | `inlineDisclosure` | product role, kept in the tool |
| NFC | `inlineEdit` | `actionIconButton` + `actionGhost` |
| NFC | `launcher-action` | `actionNeutral` |
| NFC | `launcher-close` | product role, kept in the tool |
| NFC | `launcher-icon` | `actionIconButton` + `actionGhost` |
| NFC | `launcher-primary` | `actionPrimary` |
| NFC | `messageCenterNavigationItem` | product role, kept in the tool |
| NFC | `nav` | product role, kept in the tool |
| NFC | `outputNameEdit` | product role, kept in the tool |
| NFC | `outputRailAction` | product role, kept in the tool |
| NFC | `primary` | `actionPrimary` |
| NFC | `primaryRailAction` | product role, kept in the tool |
| NFC | `quietDisclosure` | product role, kept in the tool |
| NFC | `railAction` | product role, kept in the tool |
| NFC | `railAction.reducedMotion` | product role, kept in the tool |
| NFC | `referenceChoice` | product role, kept in the tool |
| NFC | `reportListRow` | product role, kept in the tool |
| NFC | `reportLoad` | `actionNeutral` |
| NFC | `secondary` | `actionNeutral` |
| NFC | `segment` | product role, kept in the tool |
| NFC | `semanticAction` | `actionNeutral` |
| NFC | `semanticAction.command` | `actionGhost` |
| NFC | `semanticAction.command.configSelected` | product role, kept in the tool |
| NFC | `settingsNavItem` | product role, kept in the tool |
| NFC | `settingsNavItem.selected` | product role, kept in the tool |
| NFC | `slotClearAction` | product role, kept in the tool |
| NFC | `slotStateAction` | `chipAction` |
| NFC | `slotStateAction.checking` | `chipAction` |
| NFC | `slotStateAction.error` | `chipAction` |
| NFC | `slotStateAction.inspected` | `chipAction` |
| NFC | `slotStateAction.notApplicable` | `chipAction` |
| NFC | `slotStateAction.pendingInput` | `chipAction` |
| NFC | `slotStateAction.verified` | `chipAction` |
| NFC | `slotStateAction.warning` | `chipAction` |
| NFC | `sourceEditButton` | product role, kept in the tool |
| NFC | `summaryChip` | `chipAction` |
| NFC | `versionChoice` | product role, kept in the tool |
| NFC | `versionInstallAction` | product role, kept in the tool |
| NFC | `versionReleaseNotesAction` | product role, kept in the tool |
| NFC | `versionTableAction` | product role, kept in the tool |
| NFH | `actionButton` | `actionNeutral` |
| NFH | `actionChip` | `chipAction` |
| NFH | `actionDanger` | `actionDanger` |
| NFH | `actionGhost` | `actionGhost` |
| NFH | `actionIconButton` | `actionIconButton` |
| NFH | `actionIconButton.actionDanger` | `actionIconButton` + `actionDanger` |
| NFH | `actionIconButton.actionGhost` | `actionIconButton` + `actionGhost` |
| NFH | `actionIconButton.actionNeutral` | `actionIconButton` + `actionNeutral` |
| NFH | `actionIconButton.actionPrimary` | `actionIconButton` + `actionPrimary` |
| NFH | `actionIconButton.consoleHeaderAction` | product role, kept in the tool |
| NFH | `actionIconButton.panelChromeToggle` | product role, kept in the tool |
| NFH | `actionIconButton.viewportOverlayAction` | product role, kept in the tool |
| NFH | `actionNeutral` | `actionNeutral` |
| NFH | `actionPrimary` | `actionPrimary` |
| NFH | `actionTextButton` | `actionNeutral` |
| NFH | `actionTextButton.actionDanger` | `actionDanger` |
| NFH | `actionTextButton.actionGhost` | `actionGhost` |
| NFH | `actionTextButton.actionNeutral` | `actionNeutral` |
| NFH | `actionTextButton.actionPrimary` | `actionPrimary` |
| NFH | `actionTextButton.workspaceActionButton` | `actionNeutral` |
| NFH | `chipAction` | `chipAction` |
| NFH | `chipAction.active` | `chipAction.active` |
| NFH | `chipAction.combined` | product role, kept in the tool |
| NFH | `chipAction.direct` | product role, kept in the tool |
| NFH | `chipAction.duplicate` | product role, kept in the tool |
| NFH | `chipAction.geometry` | product role, kept in the tool |
| NFH | `chipAction.hidden` | product role, kept in the tool |
| NFH | `chipAction.incoming` | product role, kept in the tool |
| NFH | `chipAction.layer` | product role, kept in the tool |
| NFH | `chipAction.legacy` | product role, kept in the tool |
| NFH | `chipAction.linked` | product role, kept in the tool |
| NFH | `chipAction.nocad` | product role, kept in the tool |
| NFH | `chipAction.outgoing` | product role, kept in the tool |
| NFH | `chipAction.transfer` | product role, kept in the tool |
| NFH | `chipStatus` | `chipStatus` |
| NFH | `chipStatus.danger` | `chipStatus.danger` |
| NFH | `chipStatus.success` | `chipStatus.success` |
| NFH | `chipStatus.warning` | `chipStatus.warning` |
| NFH | `confirmDialogActionButton` | `actionNeutral` |
| NFH | `confirmDialogDangerButton` | `actionDanger` |
| NFH | `consoleHeaderAction` | product role, kept in the tool |
| NFH | `danger` | `actionDanger` |
| NFH | `dangerTextButton` | `actionDanger` |
| NFH | `dangerTextButton.dxfEditMiniAction` | `actionIconButton` + `actionDanger` |
| NFH | `dxfEditCompactIconAction` | `actionIconButton` |
| NFH | `dxfEditMiniAction` | `actionIconButton` |
| NFH | `dxfEditSummaryChip` | product role, kept in the tool |
| NFH | `dxfLayerBulkToggleButton` | product role, kept in the tool |
| NFH | `icon` | product role, kept in the tool |
| NFH | `icon.ghost` | product role, kept in the tool |
| NFH | `icon.ghost.workflowOverviewAction` | product role, kept in the tool |
| NFH | `icon.ghost.workflowStepAction` | product role, kept in the tool |
| NFH | `iconTextButton` | `actionNeutral` |
| NFH | `notchExportRestoreHintAction` | product role, kept in the tool |
| NFH | `padInfoActionButton` | `actionNeutral` |
| NFH | `padInfoActionButton.compact` | `actionNeutral` |
| NFH | `padInfoAllocationButton` | product role, kept in the tool |
| NFH | `padInfoHeaderActionButton` | `actionGhost` |
| NFH | `padInfoInfoButton` | `actionIconButton` + `actionGhost` |
| NFH | `padInfoOverrideIconButton` | `actionIconButton` |
| NFH | `padInfoSectionToggle` | product role, kept in the tool |
| NFH | `padInfoSectionToggle.debugCard` | product role, kept in the tool |
| NFH | `panelBlockHeader` | product role, kept in the tool |
| NFH | `panelChromeToggle` | product role, kept in the tool |
| NFH | `rightPanelBrowserTab` | product role, kept in the tool |
| NFH | `rightPanelTab` | product role, kept in the tool |
| NFH | `settingsNavItem` | product role, kept in the tool |
| NFH | `shellTab` | product role, kept in the tool |
| NFH | `shellTab.settingsWindowNavTab` | product role, kept in the tool |
| NFH | `simulationActionButton` | `actionPrimary` |
| NFH | `validationCountPill` | product role, kept in the tool |
| NFH | `validationRowKindTag` | product role, kept in the tool |
| NFH | `validationRowKindTag.direct` | product role, kept in the tool |
| NFH | `validationRowKindTag.incoming` | product role, kept in the tool |
| NFH | `validationRowKindTag.legacy` | product role, kept in the tool |
| NFH | `validationRowKindTag.nocad` | product role, kept in the tool |
| NFH | `validationRowKindTag.outgoing` | product role, kept in the tool |
| NFH | `validationRowKindTag.workspaceContextBadge` | product role, kept in the tool |
| NFH | `validationTraceRow` | product role, kept in the tool |
| NFH | `verificationSummaryChip` | product role, kept in the tool |
| NFH | `verificationSummaryChip.active` | product role, kept in the tool |
| NFH | `verificationSummaryChip.direct` | product role, kept in the tool |
| NFH | `verificationSummaryChip.incoming` | product role, kept in the tool |
| NFH | `verificationSummaryChip.legacy` | product role, kept in the tool |
| NFH | `verificationSummaryChip.nocad` | product role, kept in the tool |
| NFH | `verificationSummaryChip.outgoing` | product role, kept in the tool |
| NFH | `verificationSummaryChip.transfer` | product role, kept in the tool |
| NFH | `verificationTableRow` | product role, kept in the tool |
| NFH | `verificationTableRow.verificationTableRowActive` | product role, kept in the tool |
| NFH | `viewMenuButton` | `actionNeutral` |
| NFH | `viewportOverlayAction` | product role, kept in the tool |
| NFH | `workspaceActionButton` | `actionNeutral` |
| NFH | `workspaceDataRow` | product role, kept in the tool |
| NFH | `workspaceDataRow.workspaceDataRowActive` | product role, kept in the tool |
| NFH | `workspaceFoldHeader` | product role, kept in the tool |
| NFH | `workspaceGroupActionButton` | `actionNeutral` |
| NFH | `workspaceHeaderAction` | `actionGhost` |
| NFH | `workspaceHeaderInspectorCard` | product role, kept in the tool |
| NFH | `workspaceInfoButton` | `actionIconButton` + `actionGhost` |
| NFH | `workspaceSearchClearButton` | `actionIconButton` + `actionGhost` |
| NFH | `workspaceSubtleAction` | `actionGhost` |
| NFH | `workspaceTableHeaderButton` | product role, kept in the tool |
| NFH | `workspaceTableHeaderButton.active` | product role, kept in the tool |
| NFH | `workspaceTextAction` | `actionGhost` |
| NFH | `workspaceToggleChip` | `chipAction` |
| NFU | `axisToggle` | product role, kept in the tool |
| NFU | `canvasIcon` | product role, kept in the tool |
| NFU | `canvasQuick` | product role, kept in the tool |
| NFU | `canvasQuick.active` | product role, kept in the tool |
| NFU | `ghost` | `actionGhost` |
| NFU | `headerAction` | `actionGhost` |
| NFU | `headerAction.headerPrimary` | `actionPrimary` |
| NFU | `headerIcon` | `actionIconButton` + `actionGhost` |
| NFU | `inspectorIcon` | `actionIconButton` + `actionGhost` |
| NFU | `outputPreviewPlay` | product role, kept in the tool |
| NFU | `outputPreviewPlay.playing` | product role, kept in the tool |
| NFU | `paintMarkerRemove` | `actionIconButton` + `actionDanger` |
| NFU | `primary` | `actionPrimary` |
| NFU | `rawSourceOpen` | `actionGhost` |
| NFU | `settingsChoice` | product role, kept in the tool |
| NFU | `settingsNav` | product role, kept in the tool |
| NFU | `settingsNav.active` | product role, kept in the tool |
| NFU | `shortcutRow` | product role, kept in the tool |
| NFU | `sourceLineLink` | `actionGhost` |
| NFU | `toolbarAction` | `actionNeutral` |
| NFU | `transportPlay` | product role, kept in the tool |
| NFU | `transportPlay.playing` | product role, kept in the tool |

Former Core `railActionIcon`, `railActionLabel`, `railActionIconSlot`, `NfcSemanticButtonTheme` and theme resources used only by old roles also leave Core: product role, kept in the tool. `codeBlockCopy` maps to `actionIconButton`; `primaryRailAction` and `fileRevealAction` are product roles. Tools remove the old file inclusion and layout classes; no compatibility aliases are supplied.

Core consumers: ConfirmDialog uses primary for confirmation, neutral for cancel and danger for emphasized cancel. WarningDialog uses primary for OK. Both set a [default button](#default-button). CollapsiblePanel uses ghost for its header by default (`UseGhostHeader`), retaining expansion binding, stretched content and chevron direction. The panel root does not clip the exterior focus ring. The Console jump button uses `actionPrimary floating` and stays filled.

## NFC legacy font extraction

`Theme/NfcLegacyFontTokens.axaml` preserves the eight font resources from NFC's `ThemeTokens.axaml`, lines 218–225, at the frozen commit below.
The dictionary contains exactly two family lists and six sizes in Avalonia device-independent pixels.
`Theme/ThemeTokens.axaml` merges this dictionary and exposes all eight original keys through `StaticResource` aliases.

| Core key | NFC compatibility key | Frozen value |
|---|---|---|
| `Nvt.Font.NfcLegacy.Ui.Family` | `NfcUiFontFamily` | `fonts:Inter#Inter, Microsoft JhengHei UI, Noto Sans CJK TC, Noto Sans TC, Segoe UI` |
| `Nvt.Font.NfcLegacy.Technical.Family` | `NfcTechnicalFontFamily` | `Cascadia Mono, Consolas` |
| `Nvt.Font.NfcLegacy.Size10` | `NfcFontSize10` | `10` |
| `Nvt.Font.NfcLegacy.Size11` | `NfcFontSize11` | `11` |
| `Nvt.Font.NfcLegacy.Size12` | `NfcFontSize12` | `12` |
| `Nvt.Font.NfcLegacy.Size13` | `NfcFontSize13` | `13` |
| `Nvt.Font.NfcLegacy.Size14` | `NfcFontSize14` | `14` |
| `Nvt.Font.NfcLegacy.Size16` | `NfcFontSize16` | `16` |

This extraction adds no fonts, role table, or fallback changes.
The family order and existing Inter registration remain unchanged.
The legacy resources serve existing NFC consumers.

For font-only adoption, NFC merges the Core font dictionary before defining its eight compatibility keys in its own resource dictionary.
Use the mapping above for every alias, as this example shows:

```xml
<ResourceDictionary.MergedDictionaries>
  <ResourceInclude Source="avares://Nvt.Core.Avalonia/Theme/NfcLegacyFontTokens.axaml" />
</ResourceDictionary.MergedDictionaries>
<StaticResource x:Key="NfcFontSize14" ResourceKey="Nvt.Font.NfcLegacy.Size14" />
```

NFC must retain `StaticResource NfcFontSize14` in these existing source files:

- `src/NvtFwCombiner.Presentation.Avalonia/Resources/MainWindowSharedTemplates.axaml`
- `src/NvtFwCombiner.Presentation.Avalonia/Resources/SettingsEventBufferFormatPageTemplate.axaml`

NFC must also preserve:

- Existing styles and inline values.
- Font sizes, weights, and inheritance rules.
- Static and dynamic resource lookup modes.
- Font assets, Inter package version, and fallback order.

## Verification and provenance

This replaces the NFC-derived palette and button roles, reusing PR #71 templates and focus approach in the single `ButtonStyles.axaml` while fixing disabled and active priority. `ThemeTokens.xml` and `ButtonStyles.xml` were deliberately regenerated from the newly approved files; they no longer claim to preserve the old NFC appearance. `ExtractedXamlMatchesFrozenBaseline` still freezes the complete XML, expanding the eight existing font aliases for token comparison. Scroll geometry and its baseline are not changed by this palette update.

The earlier NFC extraction and unchanged fonts came from `origin/1.2.x`, commit `60e3f28e9c9f9926097e642e22e59d2a92ebc00e`. PR #71 role work is pinned at `0f29143712cc18127df8e00636b1bfb3552d3aef`; its baselines are superseded. The shared proposal and NFH role naming approved on 2026-10-06 specify this change.

- `ButtonThemeTests`: ThemeTokens/ButtonStyles only; both themes and control types, every role/state, geometry, single-line/ellipsis/clipping, unclassed controls, real Tab/pointer focus, ring brushes/geometry/hit testing, no color change on focus in four states, disabled priority, reduced motion, application-scope adoption overrides and all-seven-key accent overrides.
- `PaletteContrastTests`: compiled tokens, all three accents in one data-driven test; body, placeholder, semantic and accent text and filled labels at 4.5:1; disabled text, input borders, rings and scroll thumbs at 3:1. All opaque neutral/semantic/accent-tint surfaces are checked, with no documented exceptions. Decorative boundaries and translucent scrims do not carry text.
- Shown colours (`ShownColor`): both contrast guards measure what the screen shows. A translucent colour is painted over the layer under it, down to an opaque backdrop. The alpha of the colour, the brush opacity and the opacity of the element and its ancestors multiply. Avalonia applies an element opacity to every shape, not to the element as one layer, so a glyph on a faded fill blends with the faded fill. `ShownColorTests` pins this against rendered pixels. A tool that fades a control measures it the same way. The guards do not measure the 50% `Nvt.GridSplitter.PreviewBrush` drag preview.
- `ThemeContractTests`: every Theme static/dynamic resource resolves in both variants; button selectors require roles; all three XML baseline comparisons remain.
- `ButtonToneTests`: the 15 tone brushes against their blend amounts, application accent overrides across variants, the tone selector and the [tone contrast](#tone-contrast) floors.
- `IconButtonThemeTests` and `TextButtonRoleTests`: tone precedence, `small`, `backed`, the combinations that keep their colours, selected states and the start of the hover fade.
- `NfcLegacyFontTests` and resource resolver tests are unchanged; Dialogs/Panels tests now use shared roles and preserve the other behavior contracts.

```powershell
$env:AVALONIA_TELEMETRY_OPTOUT = '1'
dotnet build Nvt.Core.sln --no-restore
dotnet test Nvt.Core.sln --no-build
```

The gallery uses Fluent, ThemeTokens, ButtonStyles and ScrollStyles to compare fixed states side by side in `artifacts/palette-gallery/roles-dark.png`, `roles-light.png`, `controls-dark.png` and `controls-light.png`. These images complement the real input tests.

### Adoption

Each tool follows two separate PRs (owner decision 2026-10-07, which replaces the 2026-10-06 zero-difference-then-color plan):

1. Package PR: pin the Core packages to the new version. The screens do not change.
2. Look PR, approved by the owner: adopt `ThemeTokens`, `ButtonStyles` and `ScrollStyles` in one change. Keep only the seven `NfcAccent*` keys for the tool's accent; set all seven. Move buttons to the Core roles and delete local styles with the same purpose. Do not add compatibility variants to Core to restore an old look. Before-and-after images cover every main screen in Light and Dark.

Images cover Light/Dark, English/Traditional Chinese, states, DPI and long labels. Product behavior and data colors stay in tools.

## Expander

### Flat disclosure rows

Add `Classes="flat"` for a disclosure row without a container fill, border or padding. The header is 32 DIP high with the chevron on the right.
Header and content keep the standard header inset (`Nvt.Expander.HeaderPadding`, 12 DIP), so their text stays aligned and does not touch the hover fill or the focus ring.
Rest and disabled headers are transparent in both rest-fill modes. Hover and pressed use the shared translucent interaction overlays; disabled text uses `NfcTextDisabledBrush`.
There is no header/content divider. The existing 6 DIP gap follows the header when expanding Down or Up. The host owns margins and row dividers, and must leave 4 DIP around the header for the existing exterior keyboard ring. Avoid clipping that space.
Shape and focus tokens, keyboard expansion and `reducedMotion` still apply. An Expander without `flat` keeps the container described below.

### Standard container

The content divider sits 6 DIP from the header, leaving 2 DIP beyond the focus ring's 4 DIP outer extent; upward expansion mirrors this gap.


A 1 DIP muted border and a surface fill group the header and content. The container radius is 8 DIP for Pill and 6 DIP for Square.
Container padding 6 protects the exterior focus ring. Header padding is 12,0; content padding is 24,12,12,12.
The 1 DIP divider follows the header/content boundary when expanding up. Nested siblings should have an 8 DIP gap.
The header stays a capsule in Pill, including when expanded. No section top line crosses the focus ring.

Load `Theme/ExpanderStyles.axaml` after Fluent and merge `ThemeTokens.axaml` into application resources.
Plain `Expander` headers measure 32 DIP. Add `section` for a 44 DIP semibold header.
Headers have no border and use the shared Pill or Square corners.
The 12 × 6 chevron, 20-DIP chevron host, and 10-DIP spacing match `CollapsiblePanel`.
The styles support `ExpandDirection` Down and Up. Left and Right are not styled.
`CollapsiblePanel` retains its existing template and behavior.

Rest and expanded headers use `NfcSurfaceSubtleBrush` (Soft rest-fill mode; see [Rest-fill setting](#rest-fill-setting)). Hover uses `NfcSelectionSurfaceBrush`; pressed uses `Nvt.Controls.ExpanderPressedBrush` (`Nvt.Interaction.PressedFillBrush`). In rest-fill mode None the header rests on `Nvt.Interaction.RestBrush` and uses `Nvt.Interaction.HoverBrush` and `Nvt.Interaction.PressedBrush`.
Disabled headers use `Nvt.Controls.ExpanderDisabledForegroundBrush` and ignore pointer, pressed, and focus visuals.
Keyboard focus shows one two-DIP ring with a two-DIP outside gap. Pointer focus shows no ring.
Down and up expansion position the content below or above the header. The chevron rotates with the direction and expansion state.
Color and chevron transitions last 150 ms. Add `reducedMotion` to the control or an ancestor to disable these transitions.
Avalonia retains Space toggling, access keys, expansion events, and automation names.

| Token | Light | Dark |
| --- | --- | --- |
| `NfcControlHeight` | 32 | 32 |
| `Nvt.Expander.SectionHeaderHeight` | 44 | 44 |
| `NfcSelectionSurfaceBrush` | `#DCE5EF` | `#26364D` |
| `Nvt.Controls.ExpanderPressedBrush` | `#C9CCD0` | `#434A57` |
| `NfcTextBrush` | `#1E293B` | `#E2E8F0` |
| `Nvt.Controls.ExpanderPressedForegroundBrush` | `#0B1220` | `#FFFFFF` |
| `Nvt.Controls.ExpanderDisabledForegroundBrush` | `#637085` | `#91A1B9` |
| `Nvt.Divider.TransparentBrush` | `#00FFFFFF` | Same |

Header corners use `Nvt.Shape.ControlCornerRadius`: Pill 999, Square 6 in both themes.
Focus corners use `Nvt.Shape.FocusCornerRadius`: Pill 999, Square 10 in both themes.
The divider and focus colors use the shared tokens documented below.
Remove local header templates, heights, hover borders, corner rules, and focus adorners when adopting this style.
Keep header content, commands, access keys, and bindings in the host.

```xml
<Expander Header="Details" />
<Expander Classes="section" Header="Advanced options" ExpandDirection="Up" />
```

## ProgressBar

Load `Theme/ProgressStyles.axaml` after Fluent. The style retains Fluent's range projection, percentage text, and indeterminate animations.
The default thickness is six DIP. Add `thin` for three DIP or `thick` for ten DIP.
Determinate and indeterminate tracks retain the same thickness. Vertical bars apply the thickness to their width.
`ShowProgressText` defaults to false. Callers still own ranges, values, text settings, visibility, and indeterminate policy.
Disabled bars retain their track and use the disabled indicator token.
Brush transitions last 150 ms.

`ProgressIndicator` keeps its public API and `ProgressBar` style identity.
Its existing `Progress` property still projects known fractions into `Value` and retains the last value for missing fractions.
It receives these tokens through its existing style key. No separate component template or selector is required.
Keep `Progress/ProgressStyles.axaml` when using `LoadingSurface`. That component stylesheet serves a separate purpose.

Add `reducedMotion` to a bar or an ancestor to replace indeterminate animation with a stationary middle third of the track.
Removing indeterminate mode restores the native determinate template. Reduced motion also disables brush transitions.
The static template preserves the native required indicator part and the progress automation peer.

| Token | Light | Dark |
| --- | --- | --- |
| `Nvt.Progress.Height` | 6 | 6 |
| `Nvt.Progress.ThinHeight` | 3 | 3 |
| `Nvt.Progress.ThickHeight` | 10 | 10 |
| `Nvt.Progress.TrackBrush` | `#CBD5E1`, `NfcBorderMutedBrush` | `#334155`, `NfcBorderMutedBrush` |
| `Nvt.Progress.IndicatorBrush` | `#1557E9`, `NfcAccentBrush` | `#5FA5FA`, `NfcAccentBrush` |
| `Nvt.Progress.DisabledIndicatorBrush` | `#68778C`, `NfcTextDisabledBrush` | `#7B8CA5`, same alias |

The lighter track uses `NfcBorderMutedBrush`, and the indicator uses `NfcAccentBrush`.
The internal converter clamps `Nvt.Progress.CornerRadius` to half the shorter dimension.
Pill ends measure 1.5, 3, and 5 DIP. Square ends measure 1 DIP at every thickness.
Track, determinate, both animated indicators, and the reduced-motion indicator share this rule.
Replace the `Nvt.Progress.*` palette dictionary to update attached bars and indicators together.
Remove local track colors, indicator colors, thicknesses, corners, and competing templates when adopting this style.

```xml
<ProgressBar Value="42" />
<ProgressBar Classes="thin" IsIndeterminate="True" />
<ProgressBar Classes="thick reducedMotion" IsIndeterminate="True" />
```

## Separator

Separators are decorative and are not affected by shape. The default now uses the lighter `NfcDividerBrush`; strong remains unchanged.

Load `Theme/DividerStyles.axaml` after Fluent.
`Separator` and `Border.divider` render the same one-DIP line without a default margin.
The default line is horizontal. Add `vertical` for a vertical line and `strong` for the stronger border color.
Separators remain noninteractive and retain their native accessibility behavior.
Separators inside menus belong to the list and menu styles, which set their own margin and color.

| Token | Light | Dark |
| --- | --- | --- |
| `Nvt.Divider.LineThickness` | 1 | 1 |
| `NfcDividerBrush` | `#E2E8F0` | `#273449` |
| `NfcBorderBrush` | `#718096` | `#708198` |

Remove local separator backgrounds, thicknesses, and default margin rules. Keep caller-owned layout spacing outside the control.
Use the same classes on native separators and plain divider borders.

```xml
<Separator />
<Separator Classes="vertical strong" />
<Border Classes="divider" />
<Border Classes="divider vertical strong" />
```

## GridSplitter

A centered 4 × 24 DIP grip identifies the vertical splitter; horizontal grips measure 24 × 4 DIP.
`Nvt.GridSplitter.GripCornerRadius` is 2 for Pill and 1 for Square. The resting grip uses `NfcBorderBrush`.
Hover uses `NfcAccentBrush`; pressed uses `NfcAccentStrongBrush`. The hit area remains 6 DIP.

Load `Theme/DividerStyles.axaml` after Fluent.
The default vertical divider has a six-DIP hit area and a centered one-DIP line.
Add `vertical` to resize columns or `horizontal` to resize rows. An explicit `ResizeDirection="Rows"` also selects the horizontal appearance.
Hover uses a two-DIP accent line. Dragging uses a three-DIP strong accent line, including outside the target.
Disabled splitters use the muted border color for both line and grip and suppress interaction visuals.
Keyboard focus shows one two-DIP ring with a two-DIP outside gap. Pointer focus shows no ring.
The cursor follows the resize direction. Avalonia retains drag handling, arrow resizing, and resize constraints.
With `ShowsPreview="True"`, a drag shows a 50% accent preview bar (`Nvt.GridSplitter.PreviewBrush`, `Nvt.GridSplitter.PreviewOpacity`). The neighbors resize when the pointer is released.
Color transitions last 150 ms. Add `reducedMotion` to the splitter or an ancestor to disable them.

| Token | Light | Dark |
| --- | --- | --- |
| `Nvt.GridSplitter.HitSize` | 6 | 6 |
| `Nvt.Divider.LineThickness` | 1 | 1 |
| `Nvt.GridSplitter.ActiveLineThickness` | 2 | 2 |
| `Nvt.GridSplitter.PreviewBrush` | `NfcAccentBrush` | `NfcAccentBrush` |
| `Nvt.GridSplitter.PreviewOpacity` | 0.5 | 0.5 |
| `NfcBorderSoftBrush` | `#94A3B8` | `#475569` |
| `NfcAccentBrush` | `#1557E9` | `#5FA5FA` |
| `Nvt.Focus.RingBrush` | `#1F6FD1` | `#4DA3FF` |
| `Nvt.Focus.RingThickness` | 2 | 2 |

Focus corners use `Nvt.GridSplitter.FocusCornerRadius`: Pill 999, Square 2, in both orientations.
Remove local splitter templates, widths, hover fills, cursors, and focus adorners when adopting this style.
Keep grid placement, resize behavior, drag increments, keyboard increments, and preview settings in the host.

```xml
<GridSplitter Classes="vertical" Grid.Column="1" ResizeBehavior="PreviousAndNext" />
<GridSplitter Classes="horizontal" Grid.Row="1" ResizeBehavior="PreviousAndNext" />
```

`DividerStylesRenderer` checks the layouts headlessly and writes images only when `NVT_DIVIDER_IMAGES_DIR` is set.
It exports `divider-light.png`, `divider-dark.png`, `divider-square-light.png`, and the side-by-side `divider-before-light.png`.
Every image is 1200 pixels wide at scale one and stays below one megabyte.
Divider tests pin geometry, all header states, contrast, runtime shapes, token replacement, motion policy, automation names, and native keyboard behavior.
Real pointer drags verify that both neighboring cells resize by the dragged distance.

The shipped styles meet these minimum contrast ratios in both shapes.
Indicator checks cover enabled progress bars. Focus checks cover the adjacent surface, application background, and selection surface.

| Contrast | Light | Dark |
| --- | --- | --- |
| Header text across enabled states | 11.492:1 | 9.920:1 |
| Disabled header text | 4.794:1 | 5.997:1 |
| Progress indicator against track | 3.960:1 | 4.067:1 |
| Focus ring against adjacent surfaces | 3.879:1 | 4.658:1 |

## Scroll styles

`Theme/ScrollStyles.axaml` makes NFC's scroll bar look the shared Core look. It adds NFH's two opt-in classes that keep content inside the viewport width.
The styles change parts of the Fluent `ScrollBar` template, so a tool that includes them must use the Fluent theme.
NFC loads the Fluent theme in `src/NvtFwCombiner.Presentation.Avalonia/App.axaml` at `085f71c`. NFH loads the Fluent theme in `src/FreeformHelper.UI/App.axaml` at `847cc45`.
Include the file at the position where the tool's own scroll styles were, so that the style order stays the same:

```xml
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/ScrollStyles.axaml" />
```

What the styles do:

- Every `ScrollViewer`, and every templated control through the attached `ScrollViewer.AllowAutoHide`, keeps its scroll bars visible.
- A vertical bar is 14 px wide, and a horizontal bar is 14 px high. The track is transparent.
- The thumb is 6 px thick, centred in the bar, pill-shaped, and uses `NfcTextDisabledBrush`. It changes to `NfcTextMutedBrush` while the pointer is over the bar or the thumb.
- The track rectangle and the line buttons are fully transparent. The line buttons still take space.
- `ScrollViewer.viewportBoundScroll` stretches its content and removes its padding. Inside it, `Border.viewportBoundContent` takes the viewport width, so the vertical bar never covers or clips the content. Use both with `HorizontalScrollBarVisibility="Disabled"`.

Which rules need the Fluent template:

- The thumb, track rectangle, line button and thumb-border rules select Fluent template parts (`/template/ Thumb`, `/template/ Rectangle#TrackRect`, `/template/ RepeatButton` and the thumb's `Border`). Under another theme they match nothing.
- The bar size, bar background and auto-hide rules set properties on the `ScrollBar` and `ScrollViewer` themselves. They apply under any theme.
- The viewport-bound classes bind to `ScrollViewer.Viewport`. The 14 px lane they leave for the vertical bar comes from the Fluent `ScrollViewer` template.

### Scroll frozen sources and checks

The file is built from two frozen sources. The scroll bar look comes from NFC. Only the two viewport-bound classes come from NFH.
In the lines taken from each source, every selector, setter, value and the order are unchanged:

- NFC (`nvt_fw_combiner`), ref `origin/1.2.x`, full commit `085f71cfaf9d1f592759d1c58b5bdc4f7b572902`, `src/NvtFwCombiner.Presentation.Avalonia/Styles/MainWindowControlStyles.axaml`, lines 117-185. NFC's `ScrollViewer#SupportMatrixScroll` rule at line 186 is product-specific and stays in NFC.
- NFH (`nvt-freeform-helper`), ref `origin/1.3.x`, full commit `847cc4530ed098ceb56aa1bd8beda77bcd1ec227`, `src/FreeformHelper.UI/Styles/Controls.Scroll.axaml`, lines 12-19 (the two viewport-bound classes only).

NFH's own scroll bar rules (lines 8-94 of the same NFH file) are not ported. Core uses NFC's look, and tools adopt Core's colors, as [conventions](../conventions.md) requires.

Checks:

- `ExtractedXamlMatchesFrozenBaseline` compares the file with `Baseline/ScrollStyles.xml`, which was built from the same source lines.
- `ScrollStylesTests` checks that every resource key exists in both themes, that the viewport-bound classes come last, the bar size and auto-hide setters in both orientations, and auto-hide on scroll viewers and templated controls.
- Under the Fluent template, `ScrollStylesTests` also checks both orientations in Light and Dark: the 14 px lane, the centred 6 px thumb, the hidden track and line buttons, the hover brush, dragging the thumb, and paging with a click on the hidden track. A `ListBox`'s inner scroll viewer also keeps its bars visible. It checks that viewport-bound content takes the viewport width. It also checks that the width settles in the same layout pass each time the vertical bar appears or disappears, and that it does not oscillate.
- The test project references `Avalonia.Themes.Fluent` 12.1.1 for these checks. Scroll tests and the temporary palette gallery load `FluentTheme` in their own windows. The packages gain no dependency.
- The same seven runtime cases for NFC's rules passed against a temporary copy of the full frozen NFC file. The copy left out three styles that select an NFC view type, because Core cannot compile them. The copy is not retained.

For adoption with the shared palette, each tool loads the scroll styles in its look PR:

- NFC replaces lines 117-185 with the include at the same position. Geometry stays the same; the shared palette changes the thumb colors. Run its UI smoke tests and attach before and after captures with the same OS, fonts, DPI and theme for owner review.
- NFH will look and behave differently. The owner approves the change in NFH's look PR, which attaches before and after screenshots. Its non-UI tests must keep the same list and outcomes.
- NFH keeps `scrollV2`, `scrollDevCandidate`, `workspaceDataList`, `workspaceGroupStripScroll` and `DevScrollPreviewHeight`.

What changes in NFH on adoption:

| Item | NFH now (`847cc45`) | Core |
|---|---|---|
| Bar thickness | 2.5 px (`ScrollBarThickness`) | 14 px |
| Bar background | `BrushScrollTrack` | Transparent |
| Thumb | Fills the bar, `BrushScrollThumb` at rest, hover and pressed, `RadiusPill` | 6 px, centred, `NfcTextDisabledBrush`, `NfcTextMutedBrush` on hover, `NfcPillCornerRadius` |
| Thumb minimum length | 36 (`ScrollBarThumbMinLength`) | Not set |
| Line buttons | `IsVisible=False`, take no space | `Opacity=0`, still take space |
| Track rectangle | Not changed | Hidden |
| Pressed rules | Present | None |

Adopters: none yet.

## ListBox and dropdown items

`ListStyles.axaml` gives `ListBoxItem` and `ComboBoxItem` one shared look.
The ListBox host has no background, border, or padding. The app supplies its surrounding surface.
Rows have a 32 DIP minimum height and padding 10,5.
`FormStyles.axaml` limits every ComboBox drop-down to `Nvt.ComboBox.DropDownMaxHeight`, ten standard rows. A longer list scrolls.
Add `compact` to a ListBox or individual item for a 24 DIP row with padding 10,0.
The ComboBox box keeps its existing theme and template.

Add `marked` to the ListBox or an individual ListBoxItem or ComboBoxItem for [marked selection](#marked-selection).
Selected rows have no fill. Hover and pressed add only the neutral overlay. The existing bar and selected text use `NfcAccentStrongBrush`.
Disabled rows stay transparent. Disabled selected rows keep the bar in `NfcTextDisabledBrush`.

### List states and tokens

Rest uses `Nvt.Interaction.RestBrush`, the hover colour at zero alpha. Pointer over uses `Nvt.Interaction.HoverBrush`, and pressed uses `Nvt.Interaction.PressedBrush`.
Selected rows use the accent-derived selected fill `Nvt.Controls.SelectedBrush`, accent text, and a 2 × 12 DIP accent marker. The marker sits 4 DIP from the left edge and leaves a 4 DIP gap before the text.
Multi-selection uses the same appearance.
Disabled rows keep opacity 1 and use `NfcTextDisabledBrush`.
Disabled selected rows use `NfcSelectionSurfaceBrush`.
Keyboard focus shows one 2 DIP ring inset by 2 DIP, so scrolling does not clip it.
Pointer focus shows no ring. Focus does not recolor a list row.

List aliases share the adapted `Nvt.Controls.Selected*` brushes with Choice rows and `toggleSoft`. Checked MenuItems no longer read them.
Override the `Nvt.List.Selected*` resources together to replace the selected palette at runtime.

| Token | Light | Dark |
| --- | --- | --- |
| `Nvt.List.SelectedBrush` | `#D5E1FB`, `Nvt.Controls.SelectedBrush` | `#223755`, `Nvt.Controls.SelectedBrush` |
| `Nvt.List.SelectedPointerOverBrush` | `#E3EBFC`, `Nvt.Controls.SelectedPointerOverBrush` | `#20334F`, `Nvt.Controls.SelectedPointerOverBrush` |
| `Nvt.List.SelectedPressedBrush` | `#DCE6FC`, `Nvt.Controls.SelectedPressedBrush` | `#243B5C`, `Nvt.Controls.SelectedPressedBrush` |
| `Nvt.List.SelectedLabelBrush` | `#113D9D`, `Nvt.Controls.SelectedForegroundBrush` | `#BEDAFB`, `Nvt.Controls.SelectedForegroundBrush` |
| `Nvt.List.TransparentBrush` | `#00FFFFFF`, `Nvt.Toggle.TransparentBrush` | Same |
| `Nvt.List.CompactHeight` | 24 | 24 |
| `Nvt.ComboBox.DropDownMaxHeight` | 330 | 330 |

Items use `Nvt.Shape.ControlCornerRadius`: Pill 999 and Square 6.
The marker uses `Nvt.Shape.RoundCornerRadius`.
Focus uses `Nvt.Controls.FocusBrush` and `Nvt.Focus.RingThickness`.
`Nvt.List.FocusCornerRadius` is 999 for Pill and 4 for Square.
Color transitions last 150 ms. The existing `reducedMotion` class disables them on items or an ancestor.

## Menu, MenuItem, ContextMenu, and menu separators

`MenuStyles.axaml` supplies the menu bar, popup commands, context menus, and menu separators.
Menu items have a 32 DIP hit area and padding 10,0.
The colored body is the full 32 DIP high. Its 2 DIP focus ring is inset by 2 DIP, matching List rows.
The inset prevents scroll clipping. Square focus corners measure 4 DIP.

Menu surfaces use `NfcSurfaceBrush`, a 1 DIP `NfcBorderBrush` border, and padding 4.
Their corner follows the shared shape and caps at the existing surface corner token.
Pill surfaces use 8 DIP corners, and Square surfaces use 6 DIP corners.
Transparent shadow space surrounds the surface. Popup offsets compensate for that space.

### Plain flyout panels

Loading `MenuStyles.axaml` also styles every plain `FlyoutPresenter`, including existing applications' `Flyout` panels; no opt-in class is required.
The panel uses the menu surface and border, the same corner radius as a menu popup (Pill 8 / Square 6 DIP), `NfcTextBrush`, and the Core UI font at size 13. Padding is 12 DIP on each side.
Only these properties are set. The host theme keeps its template, so [Fluent 12.1.1's limits](https://github.com/AvaloniaUI/Avalonia/blob/12.1.1/src/Avalonia.Themes.Fluent/Accents/BaseResources.xaml) stay: width 96–456 DIP, height 40–758 DIP, and automatic horizontal and vertical scrolling. The surface, border, radius, font and padding values above win over a `FlyoutPresenterTheme` that sets the same properties. To keep another look, declare an application style after this include.
`LogConsoleStyles.axaml` includes `MenuStyles.axaml`, so an application that loads only the LogConsole styles also gets this panel look. Menu flyouts, Dialogs and MessageCenter keep their own surfaces. Text inside the flyout of a role button keeps the color of its own container.

`SharedUiRolesTests` checks resolved geometry, state colors, focus clearance through 100–200% scaling, application accent replacement, scrolling and enabled text contrast of at least 4.5:1 on application, surface and subtle backgrounds in both variants. Dark disabled text also meets 4.5:1 on these surfaces.
Set `NVT_ROLES_098_IMAGES_DIR` and run `SharedRoleGalleryTests` to export synthetic English PNGs for both shapes and rest-fill modes at 100% and 150% scale.

### Menu states and tokens

Rest uses `Nvt.Interaction.RestBrush`. Pointer over, keyboard focus and an open submenu use `Nvt.Interaction.HoverBrush`.
Native menu selection (`:selected`) paints no fill. Pressed uses `Nvt.Interaction.PressedBrush`.
While a state fill shows, the input gesture text takes `NfcTextBrush`. It fades with the row background (150 ms), so no frame of the fade puts muted text on the hover fill. `.reducedMotion` on the item or an ancestor stops this fade together with the row background fade.
Disabled content uses `NfcTextDisabledBrush` with opacity 1.
Checked items carry no fill and keep the normal foreground. Only the check mark shows the state.
The 12 DIP check sits in a fixed 20 DIP slot with an 8 DIP label gap. Icons retain their own 20 DIP slot.
Ordinary menu-bar commands omit the check slot. Native navigation selection remains independent of checked state.
Input gestures use `NfcTextMutedBrush`. Submenus retain their chevron.
Menu bars use the same item states and height.

Focus rings follow Avalonia's `:focus-visible` state.
Native arrow navigation retains Avalonia's menu selection behavior.
The styles preserve arrows, Enter, Escape, access keys, commands, and automation.
Menu separators are 1 DIP high, use `NfcDividerBrush`, and keep margin 10,4.
The legacy `MenuItem Header="-"` separator receives the same appearance.
Color transitions last 150 ms. `reducedMotion` also disables menu transitions.

| Token | Light | Dark |
| --- | --- | --- |
| `Nvt.Menu.PopupShadow` | `0 4 12 0 #26000000` | `0 4 12 0 #66000000` |
| `Nvt.Menu.CheckSize` | 12 | 12 |
| `Nvt.Menu.IconSlotSize` | 20 | 20 |
| `Nvt.Menu.LabelGap` | `0,0,8,0` | `0,0,8,0` |
| `Nvt.Menu.PopupShadowMargin` | 16 | 16 |
| `Nvt.Menu.PopupMaximumCornerRadius` | 8, `NfcSurfaceCornerRadius` | 8, `NfcSurfaceCornerRadius` |
| `Nvt.Menu.ChevronGeometry` | `M1 1 L5 5 L1 9` | Same |

Shadow alpha colors live in `ListTokens.axaml`. Shared tonal colors live in `ControlTokens.axaml`.
Every style color and corner resolves through tokens or the owning control.
The popup corner converter is internal. This family adds no public C# API.

### List and menu adoption

1. Merge `ThemeTokens.axaml` into application resources.
2. Load `ListStyles.axaml` and `MenuStyles.axaml` after Fluent and before creating controls.
3. Remove competing local item themes, colors, padding, corners, and focus adorners.
4. Keep host surfaces, item templates, selection bindings, commands, icons, and accessible names.
5. Check secondary text inside items. The item styles bind every descendant `TextBlock` foreground to the item foreground, so a style class that sets a muted color loses. Set muted text with a local `Foreground` value.
6. Choose the shared shape at the resource root and verify both themes.
7. Open a context menu and a two-level submenu on a real desktop window once. The popup shadow needs a window with per-pixel transparency, which headless tests cannot show.

```xml
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/ListStyles.axaml" />
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/MenuStyles.axaml" />
```

| Adopter | Difference and required removal |
| --- | --- |
| NFC | Replaces Fluent list selection and accent-text dropdown overrides. Remove local ListBox and ComboBoxItem appearance rules. |
| NFH | Restores visible selection where workspace rows suppressed it. Remove those row rules, dropdown item overrides, and the menu font override. |
| NFU | Replaces accent-filled selection and 34 DIP dropdown rows with soft 32 DIP rows. Remove shared, inspector, and dropdown item appearance rules. |
| All three | Replaces Fluent popup surfaces and menu states. Keep item generation, navigation, commands, and host-owned surfaces. |

### List and menu verification

Headless tests cover both themes and shapes, state precedence, exact geometry, resource replacement, contrast, and native keyboard input.
They also check inset focus after scrolling, resizing, and changing render scale.
The minimum contrast values are identical across shapes.

| Contrast | Light | Dark |
| --- | --- | --- |
| Selected list text and marker | 7.342:1 | 7.876:1 |
| Disabled text | 3.582:1 | 3.574:1 |
| Focus ring against item fills | 4.838:1 | 5.988:1 |

`ListMenuStylesRenderer` exports only when `NVT_LIST_IMAGES_DIR` is set.
It writes `list-light.png`, `list-dark.png`, `list-square-light.png`, and `list-before-light.png`.
All images are 1200 pixels wide at scale 1. Each remains below 1 MB.
The comparison uses the real Fluent templates beside the Core templates.

## Resource resolver

`UiResourceResolver` reads one theme resource for a control that draws in code. Each method takes the owner control, the key and a fallback value.

| Method | Accepted resource types |
|---|---|
| `GetBrush` | any `IBrush`, or a `Color` passed to the caller's brush factory |
| `GetColor`, `TryGetColor` | `Color`, or the color of a `SolidColorBrush` |
| `GetDouble` | `double`, `float` or `int` |
| `GetCornerRadius` | `CornerRadius` |
| `GetThickness` | `Thickness` |

A lookup has three steps:

1. It searches the owner and its styling parents with the owner's actual theme variant. A control outside any tree has a null variant, so the lookup uses `ThemeVariant.Default`.
2. If that fails and `UiThread.IsCurrent` succeeds, it searches the current application with the same variant.
3. Otherwise it returns the fallback.

A wrong resource type also returns the fallback. With the Default variant, keys that exist only in Light and Dark dictionaries are not found.
Call the resolver on the UI thread. It does not cache values or watch theme changes. A control that caches resolved values must refresh them when its theme variant changes.
Register the UI dispatcher with `UiThread.RegisterRunningDispatcher` at startup. Without the registration, step 2 is skipped.

### Resolver frozen source and checks

Frozen parent: NFH (`Dennis40816/nvt-freeform-helper`), ref `origin/1.3.x`, full commit `847cc4530ed098ceb56aa1bd8beda77bcd1ec227`.
Extracted source path: `src/FreeformHelper.UI/Services/UiResourceResolver.cs`.
The Core version keeps the NFH signatures and behavior. It changes only the namespace, the `UiThread` import, the visibility (public) and the documentation.

`tests/Nvt.Core.Avalonia.Tests/Theme/FrozenNfhUiResourceResolver.cs` keeps a frozen copy of the NFH file. Only its namespace, class name and `UiThread` import differ. Core's `UiThread` is the unchanged port of NFH's.
`UiResourceResolverTests` runs each of its 7 cases against both versions, and both must give the same results:

- Light and Dark for a control in a window, for a window key and an application key.
- Brush resources, brushes built from colors, and the factory call count.
- Colors from `Color` and `SolidColorBrush` only. An `ImmutableSolidColorBrush` returns the fallback.
- Number conversion and fallback for other types.
- Corner radius and thickness types.
- A control outside any tree: a null variant, application top-level keys found, Light and Dark keys not found.
- No registered dispatcher: the application step is skipped.

The test class runs in a collection without parallel tests, because one case clears the shared dispatcher registration.

For zero-difference adoption in NFH:

- Before NFH deletes its copy, the Core tests pass against both versions.
- The full NFH test list and outcomes match the frozen parent.
- NFH's `ui-visual-minimal-baseline.json` hashes and notch golden outputs stay unchanged.
- All NFH callers share one dispatcher registration. Either NFH's `UiThread` calls move to Core's `UiThread`, or NFH registers the dispatcher with both while both exist. About 20 NFH call sites read NFH's own `UiThread`, so registering only with Core's breaks them. Registering only with NFH's skips step 2 without an error.

Adopters: none. NFH adoption is pending.

## ToggleButton

FluentPill supplies the shared toggle look in `ToggleStyles.axaml`.
`ThemeTokens.axaml` includes its palette and the default Pill shape.
Load the style after Fluent alongside the other Core theme styles.

| Role | Control and use | Geometry |
| --- | --- | --- |
| `toggleSegment` | `ToggleButton` inside `Border.toggleSegmentGroup > StackPanel` for grouped choices. | Height 40, horizontal padding 20. |
| `toggleSegmentGroup` | Neutral track around segment choices. | Padding 4, spacing 2, height 48. |
| `toggleTab` | `ToggleButton` for navigation. The host supplies the navigation baseline. | Height 40, horizontal padding 20. |
| `toggleIcon` | `ToggleButton` with a host-supplied glyph and accessible name. | 40 × 40. |
| `toggleSwitch` | `ToggleButton` with a switch template. | 58 × 40 click area. |
| `ToggleSwitch` | The native control receives the same switch look without a class. | Track 52 × 28, knob 22 × 22, travel 24. |
| `compact` | Opt-in class on `ToggleSwitch` or `ToggleButton.toggleSwitch` for a narrow panel. | 46 × 32 click area, track 40 × 20, knob 14 × 14, travel 20. |

All measurements use device-independent pixels.
Switch knobs stay round in both themes and shapes. Enabled checked knobs use the primary label brush; unchecked, disabled and danger knobs retain white.
The switch template shows the track only. Place any visible label beside it and provide an accessible name.
The host owns selection rules, commands, and content.
Use one toggle role per control. `compact` is a size modifier, not a role.

Use `compact` only where the 58 DIP switch crowds its label. It changes size only: colors, states, `danger`, the 2 px focus ring and disabled appearance are the same. Its click area keeps the shared control height `NfcControlHeight`.

### Toggle states and danger

These nine states apply to the solid toggle roles.
Pointer focus shows no ring. Tab focus shows one 2 px ring with a 2 px exterior gap.
Space toggles the checked state.
Brush and knob transitions last 150 ms.
Pressed solid ToggleButton roles use a 0.98 render scale. The native ToggleSwitch retains its full scale.
Layout dimensions and hit targets stay unchanged.

| State | Segment, tab, and icon fill | Content | Switch track |
| --- | --- | --- | --- |
| Rest | Segment `Nvt.Toggle.SegmentRestBrush` (the group surface at zero alpha); tab `Nvt.Toggle.RestBrush` (the hover colour at zero alpha); icon `NfcSurfaceSubtleBrush`. | `NfcTextSecondaryBrush` | `NfcBorderBrush` |
| Pointer over | Segment `NfcSurfaceSubtleBrush`; tab `Nvt.Interaction.HoverBrush`; icon `Nvt.Interaction.HoverFillBrush`. | `NfcTextBrush` | `NfcTextDisabledBrush` |
| Pressed | Tab `Nvt.Interaction.PressedBrush`; segment and icon `Nvt.Interaction.PressedFillBrush`. | `NfcTextStrongBrush` | `NfcBorderBrush` |
| Checked | `Nvt.Toggle.SelectedBrush` | `Nvt.Toggle.SelectedLabelBrush` | `Nvt.Toggle.SwitchOnBrush` |
| Checked pointer over | `Nvt.Toggle.SelectedPointerOverBrush` | `Nvt.Toggle.SelectedLabelBrush` | `Nvt.Toggle.SwitchPointerOverBrush` |
| Checked pressed | `Nvt.Toggle.SelectedPressedBrush` | `Nvt.Toggle.SelectedLabelBrush` | `Nvt.Toggle.SwitchPressedBrush` |
| Disabled | `NfcSurfaceSubtleBrush` | `NfcTextDisabledBrush` | `NfcBorderBrush` |
| Disabled checked | `NfcSelectionSurfaceBrush` | `NfcTextDisabledBrush` | `NfcTextDisabledBrush` |
| Keyboard focus | Retains the current fill. | Retains the current content color. | Retains the current track color. |

Add `danger` to a solid toggle role or native `ToggleSwitch` for a red checked fill and white content.
Checked pointer over and pressed share the same darker red.
Danger toggles use `Nvt.Focus.RingBrush`, including checked keyboard focus.
Disabled checked controls retain the approved neutral appearance, including danger controls.
Disabled controls ignore hover, pressed, and focus overrides and keep opacity 1.

### Toggle tokens

Styles resolve every color and corner through resources.
The following palette applies to both shapes.
Both themes derive enabled selected fills and labels from the application accent and primary label role. Set only the seven application accent keys; no toggle token override is needed.

| Token | Light | Dark |
| --- | --- | --- |
| `Nvt.Toggle.SelectedBrush` | `#1557E9` (`NfcAccentBrush`) | `#5FA5FA` (`NfcAccentBrush`) |
| `Nvt.Toggle.SelectedPointerOverBrush` | `#1148BE` (`NfcAccentStrongBrush`) | `#8FBFFB` (`NfcAccentStrongBrush`) |
| `Nvt.Toggle.SelectedPressedBrush` | `#113EA0` (`NfcAccentStrongBrush` → `NfcTextStrongBrush`, 20%) | `#A4CBFB` (`NfcAccentStrongBrush` → `NfcTextStrongBrush`, 20%) |
| `Nvt.Toggle.SelectedLabelBrush` | `#FFFFFF` (`Nvt.Button.PrimaryLabelBrush`) | `#0B1220` (`Nvt.Button.PrimaryLabelBrush`) |
| `Nvt.Toggle.DangerFillBrush` | `#A82035` (`NfcDangerTextBrush`) | `#CC3F54` |
| `Nvt.Toggle.DangerFillPointerOverBrush` | `#861B2C` (`NfcDangerTextStrongBrush`) | `#C8384D` |
| `Nvt.Toggle.DangerFillPressedBrush` | `#861B2C` (`NfcDangerTextStrongBrush`) | `#C8384D` |
| `Nvt.Toggle.SwitchOnBrush` | `#1557E9` (`NfcAccentBrush`) | `#5FA5FA` (`NfcAccentBrush`) |
| `Nvt.Toggle.SwitchPointerOverBrush` | `#1148BE` (`NfcAccentStrongBrush`) | `#8FBFFB` (`NfcAccentStrongBrush`) |
| `Nvt.Toggle.SwitchPressedBrush` | `#113EA0` (`NfcAccentStrongBrush` → `NfcTextStrongBrush`, 20%) | `#A4CBFB` (`NfcAccentStrongBrush` → `NfcTextStrongBrush`, 20%) |
| `Nvt.Toggle.KnobBrush` | `#FFFFFF` | `#FFFFFF` |
| `Nvt.Toggle.TransparentBrush` | `#00FFFFFF` | `#00FFFFFF` |

Neutral states reuse the shared palette listed above.
Focus reuses `Nvt.Focus.RingBrush`: Light `#1F6FD1`, Dark `#4DA3FF`.
`Nvt.Focus.RingThickness` is 2 in both themes.

The tests measure these minimum contrast ratios in both shapes.
Checked fill checks cover enabled states. Disabled checked states use the neutral colors listed above.

| Contrast | Light | Dark |
| --- | --- | --- |
| Primary label on checked segment, tab, and icon | 5.879:1 | 7.355:1 |
| Primary label on checked switch | 5.879:1 | 7.355:1 |
| White on checked danger | 7.184:1 | 4.766:1 |
| Checked switch track against the page surfaces | 5.367:1 | 6.182:1 |
| Checked danger fill against the page surfaces | 6.558:1 | 3.094:1 |
| Standard focus ring against adjacent surfaces | 3.879:1 | 4.658:1 |
| Disabled text | 3.582:1 | 3.574:1 |
| Knob against track across all states | 4.015:1 | 3.422:1 |

### Shared shape setting

`ThemeShape` defines `Pill` and `Square`.
Call `ThemeShapes.SetShape(IResourceDictionary resources, ThemeShape shape)` on the UI thread.
Pass application, window, or subtree resources, just as the requested theme variant uses a theme root.
The method replaces one shape dictionary and preserves unrelated resources.
Changing light or dark through `RequestedThemeVariant` leaves the shape unchanged.
Controls keep their templates and receive no local corner settings.

```csharp
using Avalonia;
using Avalonia.Styling;
using Nvt.Core.Avalonia.Theme;

ThemeShapes.SetShape(Application.Current!.Resources, ThemeShape.Square);
Application.Current.RequestedThemeVariant = ThemeVariant.Dark;
ThemeShapes.SetShape(Application.Current.Resources, ThemeShape.Pill);
```

`ShapePill.axaml` and `ShapeSquare.axaml` define reusable resources for future toolbar buttons and filter pills.
The values stay the same in Light and Dark.

| Token | Pill | Square |
| --- | --- | --- |
| `Nvt.Shape.ControlCornerRadius` | 999 | 6 |
| `Nvt.Shape.GroupCornerRadius` | 999 | 6 |
| `Nvt.Shape.FocusCornerRadius` | 999 | 10 |
| `Nvt.Shape.RoundCornerRadius` | 999 | 999 |

Switch tracks use `Nvt.Shape.ControlCornerRadius`; their focus rings use `Nvt.Shape.FocusCornerRadius`.
Knobs remain round. Track, knob, and travel dimensions remain 52 × 28, 22 × 22, and 24 DIP (`compact`: 40 × 20, 14 × 14, and 20 DIP).
The existing Button roles continue using their current radius resources.

### Toggle adoption

1. Merge `ThemeTokens.axaml` into application resources and load `ToggleStyles.axaml` after Fluent.
2. Assign a toggle role and bind `IsChecked`. Put segments inside the group structure shown below.
3. Supply icon content, accessible names, and selection rules in the host.
4. Add `danger` where required and select the shared shape at the resource root.
5. Remove competing local colors and corners. Verify both themes, both shapes, keyboard input, and disabled states.

```xml
<Border Classes="toggleSegmentGroup">
  <StackPanel>
    <ToggleButton Classes="toggleSegment" Content="Overview" IsChecked="True" />
    <ToggleButton Classes="toggleSegment" Content="Details" />
  </StackPanel>
</Border>
<ToggleButton Classes="toggleTab" Content="Overview" />
<ToggleButton Classes="toggleSwitch danger" AutomationProperties.Name="Enable option" />
<ToggleSwitch AutomationProperties.Name="Enable option" />
<ToggleSwitch Classes="compact" AutomationProperties.Name="Enable option" />
```

`ToggleStylesRenderer` checks the layout headlessly and writes images only when `NVT_TOGGLE_IMAGES_DIR` is set.
It exports `toggle-src-light.png` and `toggle-src-dark.png` at 1320 × 2920 with both shapes and all states.
Tests cover contrast, runtime resource replacement, exact switch geometry, keyboard input, and literal-free style rules.

### toggleSoft

Use `toggleSoft` for compact filters and optional toolbar choices with a light accent tint when checked.
It supports text, icons with text, and plain sibling rows without a group border.
The role uses `NfcControlHeight` at 32 DIP and horizontal padding of 12 DIP.

| State | Fill | Text and icon |
| --- | --- | --- |
| Off | `Nvt.Toggle.RestBrush` | `Nvt.Toggle.SoftForegroundBrush` |
| Off pointer over | `Nvt.Toggle.SoftPointerOverBrush` | `Nvt.Toggle.SoftPointerOverForegroundBrush` |
| Off pressed | `Nvt.Toggle.SoftPressedBrush` | `Nvt.Toggle.SoftPressedForegroundBrush` |
| On | `Nvt.Toggle.SoftCheckedBrush` | `Nvt.Toggle.SoftCheckedForegroundBrush` |
| On pointer over | `Nvt.Toggle.SoftCheckedPointerOverBrush` | `Nvt.Toggle.SoftCheckedForegroundBrush` |
| On pressed | `Nvt.Toggle.SoftCheckedPressedBrush` | `Nvt.Toggle.SoftCheckedForegroundBrush` |
| Disabled off | `Nvt.Toggle.TransparentBrush` | `Nvt.Toggle.SoftDisabledForegroundBrush` |
| Disabled on | `Nvt.Toggle.SoftDisabledCheckedBrush` | `Nvt.Toggle.SoftDisabledForegroundBrush` |
| Keyboard focus | Retains the current fill. | Retains the current foreground. |

The following aliases share Core brush objects in both themes.
Selected states use the tonal palette documented under Control redesign verification.
The selected soft aliases follow the adapted control brushes and the application accent; tools do not override the family palette.

| Token | Core resource | Light | Dark |
| --- | --- | --- | --- |
| `Nvt.Toggle.SoftCheckedBrush` | `Nvt.Controls.SelectedBrush` | `#D5E1FB` | `#223755` |
| `Nvt.Toggle.SoftCheckedForegroundBrush` | `Nvt.Controls.SelectedForegroundBrush` | `#113D9D` | `#BEDAFB` |
| `Nvt.Toggle.SoftPointerOverBrush` | `Nvt.Interaction.HoverBrush` | `#331E293B` | `#33E2E8F0` |
| `Nvt.Toggle.SoftPressedBrush` | `Nvt.Interaction.PressedBrush` | `#3D1E293B` | `#3DE2E8F0` |
| `Nvt.Toggle.SoftForegroundBrush` | `NfcTextSecondaryBrush` | `#475569` | `#CBD5E1` |
| `Nvt.Toggle.SoftPointerOverForegroundBrush` | `NfcTextBrush` | `#1E293B` | `#E2E8F0` |
| `Nvt.Toggle.SoftPressedForegroundBrush` | `NfcTextStrongBrush` | `#0F172A` | `#F8FAFC` |
| `Nvt.Toggle.SoftDisabledForegroundBrush` | `NfcTextDisabledBrush` | `#68778C` | `#7B8CA5` |
| `Nvt.Toggle.SoftDisabledCheckedBrush` | `NfcSelectionSurfaceBrush` | `#DCE5EF` | `#26364D` |

`Nvt.Shape.ControlCornerRadius` supplies the body corners: Pill 999 and Square 6.
`Nvt.Shape.FocusCornerRadius` supplies the ring corners: Pill 999 and Square 10.
The existing `ThemeShapes.SetShape` method changes both at runtime.

Keyboard focus uses `focus-visible`, `Nvt.Controls.FocusBrush`, and `Nvt.Focus.RingThickness` with a 2 px exterior gap.
Pointer focus shows no ring.
Background and foreground transitions last 150 ms.
Pressed controls use a 0.98 render scale without changing layout or hit targets.
Space toggles the value, Tab focuses the control, and disabled controls ignore input.

Text and icons share the inherited foreground and meet 4.5:1 contrast in both themes.
Selected rest, hover, and pressed text calculate to 7.342, 8.059, and 7.698:1 in Light.
Dark values are 8.370, 8.867, and 7.876:1.
The role uses `Nvt.Controls.FocusBrush`. Against all three selected fills, its minimum is 5.067:1 in Light and 6.252:1 in Dark.
Disabled on text measures 3.582:1 in light and 3.574:1 in dark against its selection fill.

Adopt the role in three steps:

1. Merge `ThemeTokens.axaml` and load `ToggleStyles.axaml` after Fluent.
2. Add `Classes="toggleSoft"`, bind `IsChecked`, and provide content with an inherited foreground.
3. Remove competing local colors and corners, then verify both themes, both shapes, and keyboard input.

```xml
<StackPanel Orientation="Horizontal" Spacing="8">
  <ToggleButton Classes="toggleSoft" Content="Matches only" IsChecked="{Binding MatchesOnly}" />
  <ToggleButton Classes="toggleSoft" Content="Dedupe" IsChecked="{Binding Dedupe}" />
</StackPanel>
```

Load the existing font and icon resources when supplying icon content.
Bind a vector icon's fill or stroke to the toggle foreground.
`toggleSoft` uses its tonal palette and has no `danger` variant.

`ToggleSoftRenderer` checks both shapes, text, icons, and every state through headless rendering.
It writes `toggle-soft-light.png` and `toggle-soft-dark.png` only when `NVT_TOGGLE_IMAGES_DIR` is set.
Tests disable transitions locally for stable snapshots, as they do for the existing roles.

## CheckBox

The visible row follows `Nvt.Shape.ControlCornerRadius`, while the checkbox indicator remains square with radius 6.
Rest uses the subtle surface (Soft rest-fill mode; see [Rest-fill setting](#rest-fill-setting)); hover and pressed tint the whole row. Pressed uses `Nvt.Interaction.PressedFillBrush`. In rest-fill mode None the row rests on `Nvt.Interaction.RestBrush` and uses `Nvt.Interaction.HoverBrush` and `Nvt.Interaction.PressedBrush`. Checked and mixed rows share the selected tonal states; in mode None a checked row rests on `Nvt.Controls.SelectedRestBrush`.
Row padding is 10,6; compact padding is 10,2. Enabled labels use `Nvt.Controls.ChoiceForegroundBrush`.

`ChoiceStyles.axaml` gives native checkboxes a shared Core appearance without an appearance class.
Merge `ThemeTokens.axaml` into application resources and load `ChoiceStyles.axaml` after Fluent.

The indicator measures 20 × 20 DIP. Enabled labels retain `Nvt.Controls.ChoiceForegroundBrush`, `NfcUiFontFamily`, and the 13 DIP `NfcFontSize13` body size in every selection state.
An 8 DIP gap separates the indicator and label. The whole row accepts input and measures at least 32 DIP high.
Long string labels wrap and grow the row. The indicator stays aligned with the first line.
Custom content retains its content template and controls its own text wrapping.

Add `compact` for dense filter lists. It fixes the row height at 24 DIP and retains the 20 DIP indicator.
Use `compact` only for single-line labels. The row height is fixed, so a wrapped label is clipped.
The current inventory requires this variant for filter checkboxes.

Space preserves Avalonia's normal two-state cycle. `IsThreeState="True"` cycles unchecked, checked, indeterminate, then unchecked.
An indeterminate value shows a dash. A checked value shows a check mark. Enabled marks use the primary label brush; disabled marks retain white.
Disabled choices retain their selection glyph and opacity 1.

### Choice states

These states apply to unchecked, checked, and indeterminate checkboxes and to unchecked and checked radio buttons.
Focus changes only the exterior ring. Pointer focus shows no ring.
Keyboard focus shows one 2 DIP `Nvt.Controls.FocusBrush` ring with a 2 DIP exterior gap around the row.
The default focus adorner is disabled.
Brush transitions last 150 ms. Add `reducedMotion` to the control or an ancestor to disable them.

| State | Indicator fill | Indicator outline | Label |
| --- | --- | --- | --- |
| Unchecked rest | `NfcSurfaceBrush` | `NfcBorderBrush` | `Nvt.Controls.ChoiceForegroundBrush` |
| Unchecked pointer over | `NfcSurfaceSubtleBrush` | `NfcTextSecondaryBrush` | `Nvt.Controls.ChoiceForegroundBrush` |
| Unchecked pressed | `NfcSelectionSurfaceBrush` | `NfcTextStrongBrush` | `Nvt.Controls.ChoiceForegroundBrush` |
| Checked or indeterminate | `Nvt.Toggle.SelectedBrush` | `NfcAccentBorderBrush` | `Nvt.Controls.ChoiceForegroundBrush` |
| Selected pointer over | `Nvt.Toggle.SelectedPointerOverBrush` | `NfcAccentBorderStrongBrush` | `Nvt.Controls.ChoiceForegroundBrush` |
| Selected pressed | `Nvt.Toggle.SelectedPressedBrush` | `NfcAccentBorderStrongBrush` | `Nvt.Controls.ChoiceForegroundBrush` |
| Disabled unchecked | `NfcSurfaceSubtleBrush` | `NfcTextDisabledBrush` | `NfcTextDisabledBrush` |
| Disabled selected | `NfcTextDisabledBrush` | `NfcTextDisabledBrush` | `NfcTextDisabledBrush` |
| Keyboard focus | Retains current fill | Retains current outline | Retains current label |

Disabled controls ignore pointer, pressed, and keyboard focus styles.
Enabled selection content uses `Nvt.Toggle.SelectedLabelBrush`, which follows `Nvt.Button.PrimaryLabelBrush` in both themes. Disabled selection content retains white.
Dark selected outlines use the brighter Core accent to separate the indicator from adjacent surfaces.

### Choice tokens

`ThemeTokens.axaml` includes `ChoiceTokens.axaml`. Its 14 geometry tokens have identical Light and Dark values.
Geometry comes from Choice and Shape tokens. Row colors come from the shared palette and `ControlTokens.axaml`.

| Token | Light | Dark |
| --- | --- | --- |
| `Nvt.Choice.IndicatorSize` | 20 | 20 |
| `Nvt.Choice.DotSize` | 10 | 10 |
| `Nvt.Choice.CompactHeight` | 24 | 24 |
| `Nvt.Choice.CheckBoxCornerRadius` | 6 | 6 |
| `Nvt.Choice.RowPadding` | `10,6` | `10,6` |
| `Nvt.Choice.CompactPadding` | `10,2` | `10,2` |
| `NfcControlHeight` | 32 | 32 |
| `NfcFontSize13` | 13 | 13 |
| `NfcSurfaceBrush` | `#FFFFFF` | `#111827` |
| `NfcSurfaceSubtleBrush` | `#F8FAFC` | `#182337` |
| `NfcSelectionSurfaceBrush` | `#DCE5EF` | `#26364D` |
| `NfcBorderBrush` | `#718096` | `#708198` |
| `NfcTextBrush` | `#1E293B` | `#E2E8F0` |
| `NfcTextSecondaryBrush` | `#475569` | `#CBD5E1` |
| `NfcTextStrongBrush` | `#0F172A` | `#F8FAFC` |
| `NfcTextDisabledBrush` | `#68778C` | `#7B8CA5` |
| `NfcAccentBorderBrush` | `#1557E9` | `#5FA5FA` |
| `NfcAccentBorderStrongBrush` | `#1148BE` | `#8FBFFB` |
| `Nvt.Toggle.SelectedBrush` | `#1557E9` (`NfcAccentBrush`) | `#5FA5FA` (`NfcAccentBrush`) |
| `Nvt.Toggle.SelectedPointerOverBrush` | `#1148BE` (`NfcAccentStrongBrush`) | `#8FBFFB` (`NfcAccentStrongBrush`) |
| `Nvt.Toggle.SelectedPressedBrush` | `#113EA0` (`NfcAccentStrongBrush` → `NfcTextStrongBrush`, 20%) | `#A4CBFB` (`NfcAccentStrongBrush` → `NfcTextStrongBrush`, 20%) |
| `Nvt.Toggle.SelectedLabelBrush` | `#FFFFFF` (`Nvt.Button.PrimaryLabelBrush`) | `#0B1220` (`Nvt.Button.PrimaryLabelBrush`) |
| `Nvt.Toggle.TransparentBrush` | `#00FFFFFF` | `#00FFFFFF` |
| `Nvt.Controls.FocusBrush` | `#1557C0` | `#8FC5FF` |
| `Nvt.Focus.RingThickness` | 2 | 2 |

The check mark reuses `NfcDoneIconGeometry`.
Checkbox corners use `Nvt.Choice.CheckBoxCornerRadius` (6) in both shapes, so a checkbox never looks like a radio ring. Radio indicators stay circular.
The row focus ring uses `Nvt.Shape.FocusCornerRadius`: Pill 999, Square 10.
Call `ThemeShapes.SetShape` at the resource root to update attached choices without replacing their templates.
Override existing brush resources together in one palette dictionary to update colors at runtime.

The following minimum ratios cover both shapes and five adjacent surfaces, including the pressed surface.

| Contrast | Light | Dark |
| --- | --- | --- |
| Enabled selected label | 13.595:1 | 11.320:1 |
| Disabled label | 3.582:1 | 3.574:1 |
| Indicator outline across all states | 3.154:1 | 3.076:1 |
| Glyph across all selected states, including disabled | 4.559:1 | 3.422:1 |
| Primary-label glyph on enabled checked fill | 5.879:1 | 7.355:1 |
| Keyboard focus ring | 4.129:1 | 4.923:1 |

### CheckBox adoption

1. Merge the theme tokens and include the choice styles after Fluent.
2. Bind `IsChecked` and set `IsThreeState` where an indeterminate value is meaningful.
3. Apply `compact` to dense filter rows and supply meaningful labels or automation names.
4. Remove local checkbox templates, foreground overrides, fixed heights, padding overrides, and opacity changes.
5. Verify both themes, both shapes, pointer input, keyboard input, and disabled selections.

Use `compact` to replace existing 24 DIP filter heights.
Use the shared body text instead of local 14 DIP medium text.

```xml
<CheckBox Content="Include archived items" IsChecked="True" />
<CheckBox Content="Include annotations" IsThreeState="True" IsChecked="{x:Null}" />
<CheckBox Classes="compact" Content="Include archive" />
```

## RadioButton

The row shares CheckBox geometry, colors, contrast, and runtime shape changes. The 20 DIP ring and 10 DIP dot remain round.

`ChoiceStyles.axaml` also styles native radio buttons without an appearance class.
Load the same theme tokens and styles described under CheckBox.
The radio ring measures 20 × 20 DIP and contains a 10 DIP dot when checked. Its enabled color follows the primary label brush; its disabled color stays white.
`Nvt.Shape.RoundCornerRadius` keeps the ring round in Pill and Square.
The label gap, row height, wrapping, focus ring, motion, disabled selection, and `compact` class follow the checkbox rules.
Radio buttons use the checked and unchecked states in the choice table.

Avalonia retains ownership of selection. No custom control, behavior, or keyboard handler is added.
Unnamed groups stay scoped to their parent. A shared `GroupName` groups choices across panels within the same root.
Avalonia 12.1.1 requires host `XYFocus.NavigationModes="Keyboard"` to move focus with arrow keys in a plain `StackPanel`.
Arrows move focus without changing selection. Space selects the focused radio without clearing it.
This follows [Avalonia directional focus](https://docs.avaloniaui.net/docs/input-interaction/focus) and the native behavior characterized by the choice tests.
Automation names and native automation control types remain intact.

### RadioButton adoption

1. Include `ChoiceStyles.axaml` after Fluent and merge the theme tokens.
2. Keep related radios in a `StackPanel`, or retain existing `GroupName` values for named groups.
3. Bind `IsChecked` and retain existing labels, commands, and automation names.
4. Remove local choice templates, ring sizes, dot sizes, colors, corners, and fixed card heights.
5. Verify selection boundaries and arrow navigation after adoption.

Adopting this family replaces button-like radio navigation, filter templates, and tall choice cards with the shared choice row.
The common 20/10 DIP indicators replace local 18/8 DIP ring and dot sizes.

```xml
<StackPanel>
  <RadioButton Content="Standard review" GroupName="Review" IsChecked="True" />
  <RadioButton Content="Extended review" GroupName="Review" />
</StackPanel>
```

`ChoiceStylesRenderer` checks layout headlessly and writes images only when `NVT_CHOICE_IMAGES_DIR` is set.
It exports `choice-light.png`, `choice-dark.png`, `choice-square-light.png`, and `choice-before-light.png`, each 1200 pixels wide at 100% scale.
The comparison shows Fluent and Core controls beside each other.
Tests cover every state, contrast, row geometry, wrapping, native input, runtime dictionaries, runtime shapes, accessibility, and reduced motion.

## Control redesign verification

The redesign changes styles and resources only. No public C# API changes.
Load the existing family styles after Fluent; `ThemeTokens.axaml` includes `ControlTokens.axaml` automatically.
Remove competing local geometry, palette, row-fill, grip, and focus styles. Keep application logic and native keyboard behavior.

Shared selected fills apply to ListBoxItem, ComboBoxItem, Choice rows, and `toggleSoft`. A checked MenuItem carries no fill.
Existing List, Tab, Form and Toggle public brush keys remain available. Their selected values dynamically follow the application accent without family overrides.

| Token | Light | Dark |
| --- | --- | --- |
| `Nvt.Controls.SelectedBrush` | `#D5E1FB` | `#223755` |
| `Nvt.Controls.SelectedPointerOverBrush` | `#E3EBFC` | `#20334F` |
| `Nvt.Controls.SelectedRestBrush` | `#00E3EBFC` | `#0020334F` |
| `Nvt.Controls.SelectedPressedBrush` | `#DCE6FC` | `#243B5C` |
| `Nvt.Controls.SelectedForegroundBrush` | `#113D9D` | `#BEDAFB` |
| `Nvt.Controls.FocusBrush` | `#1557C0` | `#8FC5FF` |
| `Nvt.Controls.ChoiceForegroundBrush` | `#0F172A` | `#FFFFFF` |
| `Nvt.Controls.ExpanderPressedBrush` | `#C9CCD0` | `#434A57` |
| `Nvt.Controls.ExpanderPressedForegroundBrush` | `#0B1220` | `#FFFFFF` |
| `Nvt.Controls.ExpanderDisabledForegroundBrush` | `#637085` | `#91A1B9` |
| `Nvt.Toggle.SoftCheckedPointerOverBrush` | `#E3EBFC` | `#20334F` |
| `Nvt.Toggle.SoftCheckedPressedBrush` | `#DCE6FC` | `#243B5C` |

| Token | Pill | Square |
| --- | --- | --- |
| `Nvt.Progress.CornerRadius` | 999 | 1 |
| `Nvt.Expander.ContainerCornerRadius` | 8 | 6 |
| `Nvt.List.FocusCornerRadius` | 999 | 4 |
| `Nvt.GridSplitter.GripCornerRadius` | 2 | 1 |
| `Nvt.GridSplitter.FocusCornerRadius` | 999 | 2 |

| Token | Light | Dark |
| --- | --- | --- |
| `Nvt.Expander.ContainerPadding` | `6` | `6` |
| `Nvt.Expander.HeaderPadding` | `12,0` | `12,0` |
| `Nvt.Expander.ContentPadding` | `24,12,12,12` | `24,12,12,12` |
| `Nvt.Expander.ContentMargin` | `0,6,0,0` | `0,6,0,0` |
| `Nvt.Expander.ContentUpMargin` | `0,0,0,6` | `0,0,0,6` |
| `Nvt.Expander.ContentLeftMargin` | `0,0,6,0` | `0,0,6,0` |
| `Nvt.Expander.ContentRightMargin` | `6,0,0,0` | `6,0,0,0` |
| `Nvt.Expander.ContainerBorderThickness` | `1` | `1` |
| `Nvt.Expander.ContentDividerThickness` | `0,1,0,0` | `0,1,0,0` |
| `Nvt.Expander.ContentDividerUpThickness` | `0,0,0,1` | `0,0,0,1` |
| `Nvt.Expander.ContentDividerLeftThickness` | `0,0,1,0` | `0,0,1,0` |
| `Nvt.Expander.ContentDividerRightThickness` | `1,0,0,0` | `1,0,0,0` |
| `Nvt.GridSplitter.GripWidth` | 4 | 4 |
| `Nvt.GridSplitter.GripLength` | 24 | 24 |
| `Nvt.GridSplitter.PressedLineThickness` | 3 | 3 |

All new pairs below use WCAG relative luminance, opaque sRGB colors, and both shapes. Ratios are rounded to three decimals.
Text retains 4.5:1; active outlines and focus retain 3:1. Existing test floors remain unchanged.
Decorative separators and inactive splitter hints deliberately become lighter; they carry no text or active-control identity.

| Contrast | Light | Dark |
| --- | --- | --- |
| Tonal text, icons and markers / Selected | 7.342:1 | 8.370:1 |
| Choice label / Selected | 13.595:1 | 12.030:1 |
| Choice outline / Selected | 4.477:1 | 4.725:1 |
| Tonal focus / Selected | 5.067:1 | 6.644:1 |
| Tonal text, icons and markers / SelectedPointerOver | 8.059:1 | 8.867:1 |
| Choice label / SelectedPointerOver | 14.924:1 | 12.744:1 |
| Choice outline / SelectedPointerOver | 6.516:1 | 6.683:1 |
| Tonal focus / SelectedPointerOver | 5.562:1 | 7.039:1 |
| Tonal text, icons and markers / SelectedPressed | 7.698:1 | 7.876:1 |
| Choice label / SelectedPressed | 14.254:1 | 11.320:1 |
| Choice outline / SelectedPressed | 6.223:1 | 5.937:1 |
| Tonal focus / SelectedPressed | 5.312:1 | 6.252:1 |
| Choice label / rest | 17.063:1 | 15.737:1 |
| Choice outline / rest | 3.838:1 | 3.959:1 |
| Choice focus / rest | 6.359:1 | 8.692:1 |
| Choice label / hover | 14.025:1 | 12.229:1 |
| Choice outline / hover | 5.953:1 | 8.237:1 |
| Choice focus / hover | 5.227:1 | 6.754:1 |
| Choice label / pressed | 11.078:1 | 8.914:1 |
| Choice outline / pressed | 11.078:1 | 8.520:1 |
| Choice focus / pressed | 4.129:1 | 4.923:1 |
| Choice disabled label and outline / row | 4.358:1 | 4.599:1 |
| Expander rest text and chevron | 13.982:1 | 12.766:1 |
| Expander hover text and chevron | 11.492:1 | 9.920:1 |
| Expander pressed text and chevron | 11.619:1 | 8.914:1 |
| Expander disabled text and chevron | 4.794:1 | 5.997:1 |
| Expander container / surface (decorative) | 1.485:1 | 1.713:1 |
| Separator and content divider / surface (decorative) | 1.233:1 | 1.414:1 |
| Progress indicator / track | 3.960:1 | 4.067:1 |
| Progress indicator / surface | 5.879:1 | 6.968:1 |
| Progress disabled indicator / track | 3.071:1 | 3.026:1 |
| Splitter rest grip / surface | 4.015:1 | 4.462:1 |
| Splitter hover grip / surface | 5.879:1 | 6.968:1 |
| Splitter pressed line and grip / surface | 7.794:1 | 9.303:1 |
| Splitter disabled line and grip / surface (inactive) | 1.485:1 | 1.713:1 |
| Solid selected pressed primary-label glyph | 9.457:1 | 11.157:1 |
| Switch pressed primary-label knob | 9.457:1 | 11.157:1 |

The pressed Expander header and Choice row fill is `Nvt.Interaction.PressedFillBrush` (`#C9CCD0` / `#434A57`). Header text yields 11.619:1 / 8.914:1 on it.
Expander pressed text stays `#0B1220` in Light and white in Dark. Choice labels retain their existing text color in every selection state.
Selected text blends to `#113D9D` / `#BEDAFB`; tonal focus stays `#1557C0` / `#8FC5FF`.
The selected foreground blends strong accent toward strong text, keeping the existing strength without changing the global palette.
Section headers remain 44 DIP, as required by this revision, rather than the review's proposed 40 DIP.
No flat icon role is introduced. Existing Toggle roles retain their geometry. Filled pressed states blend 20% toward strong text and remain distinct from hover.

The additive `RenderRedesign*` tests export `<control>-<pill|square>-<light|dark>.png` using the existing family environment variables.
`separator.png` contains both themes and labels the control "Not affected by shape".
Each sheet is 1200 pixels wide, uses English labels and scale one, and stays below one megabyte.
Progress sheets show the static indeterminate placeholder. Interactive states do not apply to ProgressBar or Separator.
Dedicated runtime tests cover each requested control, all Toggle roles, and ComboBoxItem without replacing templates.
Owner review still needs real popup placement, 150 ms motion, long Traditional Chinese labels, and application compositions.

### Post-adoption geometry tokens

These defaults are identical in both shapes and themes. Shape-dependent corners remain in the shape token table above.

The frozen parent is repository `Dennis40816/nvt_fw_core`, at commit ref `c6c50c1c26b428f1c81d2397515feab3ff0e28fa` (full SHA).
The replaced literals come from these files under `src/Nvt.Core.Avalonia/Theme`:

- `ChoiceStyles.axaml` and `DividerStyles.axaml`.
- `ExpanderStyles.axaml` and `ListStyles.axaml`.
- `MenuStyles.axaml` and `ToggleStyles.axaml`.

The frozen sheet set contains 45 redesign sheets:

- `checkbox`, `radiobutton`, `list` and `combobox`.
- `menu`, `contextmenu`, `expander` and `progressbar`.
- `gridsplitter`, `switch` and `toggle`.

Each name has four sheets: `<control>-pill-light.png`, `<control>-pill-dark.png`, `<control>-square-light.png` and `<control>-square-dark.png`.
The remaining sheet is `separator.png`, which shows both themes and does not depend on shape.

Native `ToggleSwitch` moves its knob to a new `Nvt.Toggle.SwitchKnobTravel` only after its checked state changes.
Changing that token updates the knob canvas width immediately, but keeps the old knob position until the next toggle.
The same applies to `Nvt.Toggle.CompactSwitchKnobTravel` on a compact switch.
`compact` shares `Nvt.Toggle.SwitchKnobMargin` and `Nvt.Toggle.SwitchKnobTopOffset` with the default switch. A host that changes either one checks both sizes.

| Token | Pill | Square |
| --- | --- | --- |
| `Nvt.Choice.IndicatorBorderThickness` | `2` | `2` |
| `Nvt.CheckBox.CheckWidth` | `12` | `12` |
| `Nvt.CheckBox.CheckHeight` | `10` | `10` |
| `Nvt.CheckBox.CheckStrokeThickness` | `2` | `2` |
| `Nvt.CheckBox.DashWidth` | `10` | `10` |
| `Nvt.CheckBox.DashHeight` | `2` | `2` |
| `Nvt.Choice.LabelMargin` | `8,0,0,0` | `8,0,0,0` |
| `Nvt.Choice.LabelMinHeight` | `20` | `20` |
| `Nvt.Controls.FocusRingMargin` | `-4` | `-4` |
| `Nvt.Expander.HeaderSpacing` | `10` | `10` |
| `Nvt.Expander.ChevronSlotSize` | `20` | `20` |
| `Nvt.Expander.ChevronGeometry` | `M0 0 L6 6 L12 0` | `M0 0 L6 6 L12 0` |
| `Nvt.Expander.ChevronWidth` | `12` | `12` |
| `Nvt.Expander.ChevronHeight` | `6` | `6` |
| `Nvt.Expander.ChevronStrokeThickness` | `1.5` | `1.5` |
| `Nvt.List.RowPadding` | `10,5` | `10,5` |
| `Nvt.List.SelectionIndicatorWidth` | `2` | `2` |
| `Nvt.List.SelectionIndicatorHeight` | `12` | `12` |
| `Nvt.List.SelectionIndicatorMargin` | `4,0,0,0` | `4,0,0,0` |
| `Nvt.Controls.InsetFocusRingMargin` | `2` | `2` |
| `Nvt.List.CompactPadding` | `10,0` | `10,0` |
| `Nvt.Menu.PopupOffset` | `-16` | `-16` |
| `Nvt.Menu.PopupBorderThickness` | `1` | `1` |
| `Nvt.Menu.PopupPadding` | `4` | `4` |
| `Nvt.Menu.ItemPadding` | `10,0` | `10,0` |
| `Nvt.Menu.CheckStrokeThickness` | `2` | `2` |
| `Nvt.Menu.GestureMargin` | `24,0,0,0` | `24,0,0,0` |
| `Nvt.Menu.ChevronWidth` | `6` | `6` |
| `Nvt.Menu.ChevronHeight` | `10` | `10` |
| `Nvt.Menu.ChevronMargin` | `16,0,0,0` | `16,0,0,0` |
| `Nvt.Menu.ChevronStrokeThickness` | `1.5` | `1.5` |
| `Nvt.Menu.SubMenuHorizontalOffset` | `-20` | `-20` |
| `Nvt.Menu.SeparatorThickness` | `1` | `1` |
| `Nvt.Menu.SeparatorMargin` | `10,4` | `10,4` |
| `Nvt.Toggle.SegmentGroupPadding` | `4` | `4` |
| `Nvt.Toggle.SegmentSpacing` | `2` | `2` |
| `Nvt.Toggle.Height` | `40` | `40` |
| `Nvt.Toggle.Padding` | `20,0` | `20,0` |
| `Nvt.Toggle.IconSize` | `40` | `40` |
| `Nvt.Toggle.SwitchWidth` | `58` | `58` |
| `Nvt.Toggle.SwitchTrackWidth` | `52` | `52` |
| `Nvt.Toggle.SwitchTrackHeight` | `28` | `28` |
| `Nvt.Toggle.SwitchTrackBorderThickness` | `2` | `2` |
| `Nvt.Toggle.SwitchKnobTravel` | `24` | `24` |
| `Nvt.Toggle.SwitchKnobMargin` | `6,0,0,0` | `6,0,0,0` |
| `Nvt.Toggle.SwitchKnobSize` | `22` | `22` |
| `Nvt.Toggle.SwitchKnobTopOffset` | `3` | `3` |
| `Nvt.Toggle.SwitchFocusWidth` | `60` | `60` |
| `Nvt.Toggle.SwitchFocusHeight` | `36` | `36` |
| `Nvt.Toggle.CompactSwitchWidth` | `46` | `46` |
| `Nvt.Toggle.CompactSwitchTrackWidth` | `40` | `40` |
| `Nvt.Toggle.CompactSwitchTrackHeight` | `20` | `20` |
| `Nvt.Toggle.CompactSwitchKnobTravel` | `20` | `20` |
| `Nvt.Toggle.CompactSwitchKnobSize` | `14` | `14` |
| `Nvt.Toggle.CompactSwitchFocusWidth` | `48` | `48` |
| `Nvt.Toggle.CompactSwitchFocusHeight` | `28` | `28` |
| `Nvt.Toggle.PressedTransform` | `scale(0.98)` | `scale(0.98)` |
| `Nvt.Toggle.SoftPadding` | `12,0` | `12,0` |
| `Nvt.Toggle.SoftCheckedBorderThickness` | `1` | `1` |
| `Nvt.Toggle.SoftCheckedPointerOverBorderThickness` | `2` | `2` |

See [Post-adoption tuning](../post-adoption-tuning.md) for token ownership, shared changes, contrast checks and sheet rendering.

## Astra forms and tabs

Forms and tabs now share the soft Astra control family. This change adds styles and tokens without changing public C# APIs.

Load `FormStyles.axaml` and `TabStyles.axaml` after Fluent. Keep `ListStyles.axaml` for ComboBox popup rows.
`ThemeTokens.axaml` automatically merges `FormTokens.axaml` and `TabTokens.axaml`.
Merge `ThemeTokens` at application scope before loading these styles.
`Nvt.Form.StateTransitionDuration` and `Nvt.Tab.StateTransitionDuration` use load-time `StaticResource` values.
Runtime token overrides do not change existing transition durations. Reload the styles to apply a new duration.

`FormStyles` applies globally to TextBox, NumericUpDown, and ComboBox, including TextBoxes inside other control templates.
Add `formEmbedded` to an embedded TextBox to retain its native template and use a zero minimum height.
Other form setters still apply. Editable ComboBox uses this opt-out; NumericUpDown deliberately retains the Core input template.
Tab navigation reaches the editable ComboBox input directly, preserving keyboard focus visibility when the native focus forwarding would lose it.
TextBox inherits `FontFamily`, so a monospace editor can set its font on an ancestor.
`AcceptsReturn=True` uses top alignment, 6 DIP corners, and 10 DIP focus corners in both shapes.
Its 32 DIP minimum permits taller editors.
TextBox, NumericUpDown, ComboBox, and TabItem use `UseLayoutRounding=False` to preserve the exact focus outset and spinner geometry.
Fractional DPI can soften borders and text because their bounds are not rounded to physical pixels.

- TextBox uses a soft field fill, a 32 DIP minimum row, and the native editing presenter.
- NumericUpDown uses the same outer field, a borderless input, and two compact spin buttons.
- ComboBox uses the same closed field. Open state uses the pressed fill. Popup rows retain the List look.
- TabControl adds a soft strip. TabItem adds soft selected fills and a selected indicator toward the content edge.
- Controls support rest, hover, pressed or open, keyboard focus, disabled, and runtime Pill or Square shapes.

Add `marked` to the TabControl or an individual TabItem for [marked selection](#marked-selection).
Selected tabs have no fill. Hover and pressed add only the neutral overlay. The existing indicator uses `NfcAccentBrush`, and selected text uses `NfcAccentStrongBrush`.
Disabled tabs stay transparent. Disabled selected tabs keep the indicator in `NfcTextDisabledBrush`.

TextBox and NumericUpDown retain native `IsReadOnly` behavior.
Read-only suppresses hover fills and borders. Errors retain the read-only fill and use the error border.
TextBox and NumericUpDown never receive `:pressed` on the editable area, so they have no pressed fill. Only ComboBox and the spinner buttons use the pressed fill.
ComboBox has no native read-only property. Its `readOnly` class provides the read-only visual state only.
The adopting application owns selection restrictions. The style preserves native keyboard behavior.

Add `error` to any form control to use `Nvt.Form.ErrorBorderBrush`.
Native `:error` validation uses that token too. Error borders take precedence over hover, focus, read-only, and disabled borders.
Focus uses one 2 DIP ring with a 2 DIP gap. Pointer focus and disabled controls show no ring.
Numeric input focus surrounds the entire spinner. The validation presenters remain available and do not clip the ring.
The `reducedMotion` class disables color transitions on a control or ancestor.

Forms are an original Core design that takes compact rows, borderless numeric input, and small spin targets as intent from the NFH look.
Tabs are an original Core design that takes a neutral strip and distinct selection as intent from the NFH look.
Core uses its own names and palette.
Adopting tools remove competing field geometry, closed-selector, spinner, tab-strip, indicator, and focus styles.
Keep bindings, validation, commands, accessibility names, and existing popup-row logic.

### Form and tab palette tokens

Pill and Square use identical palette defaults. Aliases reuse existing brushes and introduce no literal colors.
Replace a complete family palette together when tuning its theme.

| Token | Light | Dark | Alias |
| --- | --- | --- | --- |
| `Nvt.Form.TransparentBrush` | `#00FFFFFF` | `#00FFFFFF` | `Nvt.Toggle.TransparentBrush` |
| `Nvt.Form.FillBrush` | `#F8FAFC` | `#182337` | `NfcSurfaceSubtleBrush` |
| `Nvt.Form.HoverFillBrush` | `#DCE5EF` | `#26364D` | `NfcSelectionSurfaceBrush` |
| `Nvt.Form.PressedFillBrush` | `#D3DDE8` | `#2A3B53` | Fixed value |
| `Nvt.Form.ReadOnlyFillBrush` | `#F8FAFC` | `#182337` | `NfcSurfaceSubtleBrush` |
| `Nvt.Form.DisabledFillBrush` | `#F8FAFC` | `#182337` | `NfcSurfaceSubtleBrush` |
| `Nvt.Form.TextBrush` | `#1E293B` | `#E2E8F0` | `NfcTextBrush` |
| `Nvt.Form.PlaceholderBrush` | `#526176` | `#A1AEC2` | `NfcTextMutedBrush` |
| `Nvt.Form.DisabledTextBrush` | `#68778C` | `#7B8CA5` | `NfcTextDisabledBrush` |
| `Nvt.Form.BorderBrush` | `#718096` | `#708198` | `NfcBorderBrush` |
| `Nvt.Form.HoverBorderBrush` | `#475569` | `#CBD5E1` | `NfcTextSecondaryBrush` |
| `Nvt.Form.PressedBorderBrush` | `#0F172A` | `#F8FAFC` | `NfcTextStrongBrush` |
| `Nvt.Form.ErrorBorderBrush` | `#C04A5C` | `#C96579` | `NfcDangerBorderBrush` |
| `Nvt.Form.FocusBrush` | `#1557C0` | `#8FC5FF` | `Nvt.Controls.FocusBrush` |
| `Nvt.Form.SelectionBrush` | `#D5E1FB` | `#223755` | `Nvt.Controls.SelectedBrush` |
| `Nvt.Form.SelectionTextBrush` | `#113D9D` | `#BEDAFB` | `Nvt.Controls.SelectedForegroundBrush` |
| `Nvt.Tab.TransparentBrush` | `#00FFFFFF` | `#00FFFFFF` | `Nvt.Toggle.TransparentBrush` |
| `Nvt.Tab.StripBrush` | `#F8FAFC` | `#182337` | `NfcSurfaceSubtleBrush` |
| `Nvt.Tab.FillBrush` | `#001E293B` | `#00E2E8F0` | `Nvt.Interaction.RestBrush` |
| `Nvt.Tab.HoverFillBrush` | `#331E293B` | `#33E2E8F0` | `Nvt.Interaction.HoverBrush` |
| `Nvt.Tab.PressedFillBrush` | `#3D1E293B` | `#3DE2E8F0` | `Nvt.Interaction.PressedBrush` |
| `Nvt.Tab.SelectedFillBrush` | `#D5E1FB` | `#223755` | `Nvt.Controls.SelectedBrush` |
| `Nvt.Tab.SelectedHoverFillBrush` | `#E3EBFC` | `#20334F` | `Nvt.Controls.SelectedPointerOverBrush` |
| `Nvt.Tab.SelectedPressedFillBrush` | `#DCE6FC` | `#243B5C` | `Nvt.Controls.SelectedPressedBrush` |
| `Nvt.Tab.TextBrush` | `#475569` | `#CBD5E1` | `NfcTextSecondaryBrush` |
| `Nvt.Tab.HoverTextBrush` | `#1E293B` | `#E2E8F0` | `NfcTextBrush` |
| `Nvt.Tab.PressedTextBrush` | `#0F172A` | `#F8FAFC` | `NfcTextStrongBrush` |
| `Nvt.Tab.SelectedTextBrush` | `#113D9D` | `#BEDAFB` | `Nvt.Controls.SelectedForegroundBrush` |
| `Nvt.Tab.DisabledTextBrush` | `#68778C` | `#7B8CA5` | `NfcTextDisabledBrush` |
| `Nvt.Tab.DisabledFillBrush` | `#F8FAFC` | `#182337` | `NfcSurfaceSubtleBrush` |
| `Nvt.Tab.DisabledSelectedFillBrush` | `#DCE5EF` | `#26364D` | `NfcSelectionSurfaceBrush` |
| `Nvt.Tab.IndicatorBrush` | `#113D9D` | `#BEDAFB` | `Nvt.Controls.SelectedForegroundBrush` |
| `Nvt.Tab.FocusBrush` | `#1557C0` | `#8FC5FF` | `Nvt.Controls.FocusBrush` |

### Form and tab geometry tokens

The following new defaults are identical in Light and Dark. Internal input corners stay zero because the outer field owns shape.
Shared control and strip corners use `Nvt.Shape.ControlCornerRadius` and `Nvt.Shape.GroupCornerRadius`: Pill 999, Square 6.
Focus corners use `Nvt.Shape.FocusCornerRadius`: Pill 999, Square 10.
The ring thickness and exterior margin reuse `Nvt.Focus.RingThickness` and `Nvt.Controls.FocusRingMargin`.

Keep `SpinnerWidth`, `BorderThickness`, `InnerFocusOffset`, and `LeftSpinnerFocusOffset` aligned when tuning numeric geometry.
The left offset negates the spinner width plus the border inset. Both 15 DIP spin buttons fit inside the 32 DIP field.

| Token | Pill | Square |
| --- | --- | --- |
| `Nvt.Form.Padding` | `12,0` | `12,0` |
| `Nvt.Form.BorderThickness` | `1` | `1` |
| `Nvt.Form.EmptyThickness` | `0` | `0` |
| `Nvt.Form.InputCornerRadius` | `0` | `0` |
| `Nvt.Form.MultilineCornerRadius` | `6` | `6` |
| `Nvt.Form.MultilineFocusCornerRadius` | `10` | `10` |
| `Nvt.Form.SpinnerWidth` | `28` | `28` |
| `Nvt.Form.SpinnerButtonHeight` | `15` | `15` |
| `Nvt.Form.LeftSpinnerFocusOffset` | `-29` | `-29` |
| `Nvt.Form.SpinnerButtonMinHeight` | `0` | `0` |
| `Nvt.Form.GlyphWidth` | `10` | `10` |
| `Nvt.Form.GlyphHeight` | `5` | `5` |
| `Nvt.Form.GlyphStrokeThickness` | `1.5` | `1.5` |
| `Nvt.Form.InnerFocusOffset` | `-1` | `-1` |
| `Nvt.Form.StateTransitionDuration` | `0:0:0.15` | `0:0:0.15` |
| `Nvt.Form.ChevronGeometry` | `M0 0 L5 5 L10 0` | `M0 0 L5 5 L10 0` |
| `Nvt.Form.IncreaseGeometry` | `M0 5 L5 0 L10 5` | `M0 5 L5 0 L10 5` |
| `Nvt.Form.Height` | `32` | `32` |
| `Nvt.Tab.Padding` | `14,0` | `14,0` |
| `Nvt.Tab.StripPadding` | `4` | `4` |
| `Nvt.Tab.ItemMargin` | `4` | `4` |
| `Nvt.Tab.ContentPadding` | `0,12,0,0` | `0,12,0,0` |
| `Nvt.Tab.EmptyThickness` | `0` | `0` |
| `Nvt.Tab.IndicatorMargin` | `14,0,14,3` | `14,0,14,3` |
| `Nvt.Tab.IndicatorThickness` | `2` | `2` |
| `Nvt.Tab.IndicatorLength` | `16` | `16` |
| `Nvt.Tab.StateTransitionDuration` | `0:0:0.15` | `0:0:0.15` |
| `Nvt.Tab.Height` | `32` | `32` |
| `Nvt.Tab.BottomIndicatorMargin` | `14,3,14,0` | `14,3,14,0` |
| `Nvt.Tab.LeftIndicatorMargin` | `0,0,3,0` | `0,0,3,0` |
| `Nvt.Tab.RightIndicatorMargin` | `3,0,0,0` | `3,0,0,0` |

### Form and tab contrast

These pairs use the existing 37-pair table's WCAG relative-luminance method with opaque sRGB colors.
The ratios apply to both shapes and are rounded to three decimals.
Enabled text preserves 4.5:1. Disabled text, borders, active indicators, and focus preserve 3:1.
The selected text and focus pairs use the accent-derived mapping above; their updated default ratios follow.
`FormsContrastTests` measures every pair from compiled resources in both shapes and themes.

| Contrast | Light | Dark |
| --- | --- | --- |
| Form text, caret and spinner glyph / rest / read-only | 13.982:1 | 12.766:1 |
| Form placeholder / rest / read-only | 6.027:1 | 7.006:1 |
| Form border / rest / read-only | 3.838:1 | 3.959:1 |
| Form error border / rest / read-only | 4.587:1 | 4.212:1 |
| Form focus / rest / read-only | 6.359:1 | 8.692:1 |
| Form text, caret and spinner glyph / hover | 11.492:1 | 9.920:1 |
| Form placeholder / hover | 4.954:1 | 5.444:1 |
| Form border / hover | 5.953:1 | 8.237:1 |
| Form error border / hover | 3.770:1 | 3.274:1 |
| Form focus / hover | 5.227:1 | 6.754:1 |
| Form text, caret and spinner glyph / pressed / open | 10.642:1 | 9.213:1 |
| Form placeholder / pressed / open | 4.588:1 | 5.056:1 |
| Form border / pressed / open | 12.988:1 | 10.856:1 |
| Form error border / pressed / open | 3.492:1 | 3.040:1 |
| Form focus / pressed / open | 4.840:1 | 6.273:1 |
| Form disabled text, placeholder, border and spinner glyph | 4.358:1 | 4.599:1 |
| Form error border / disabled fill | 4.587:1 | 4.212:1 |
| Form text selection | 7.342:1 | 8.370:1 |
| Form and tab focus / application | 6.073:1 | 10.341:1 |
| Form rest border / application | 3.665:1 | 4.710:1 |
| Form hover border / application | 6.917:1 | 12.611:1 |
| Form pressed border / application | 16.296:1 | 17.895:1 |
| Form error border / application | 4.381:1 | 5.012:1 |
| Form disabled border / application | 4.162:1 | 5.471:1 |
| Form and tab focus / surface | 6.653:1 | 9.798:1 |
| Form rest border / surface | 4.015:1 | 4.462:1 |
| Form hover border / surface | 7.578:1 | 11.948:1 |
| Form pressed border / surface | 17.853:1 | 16.955:1 |
| Form error border / surface | 4.800:1 | 4.748:1 |
| Form disabled border / surface | 4.559:1 | 5.184:1 |
| Tab text / rest | 7.243:1 | 10.600:1 |
| Tab focus / rest | 6.359:1 | 8.692:1 |
| Tab text / hover | 9.439:1 | 7.242:1 |
| Tab focus / hover | 4.293:1 | 4.931:1 |
| Tab text / pressed | 10.627:1 | 7.538:1 |
| Tab focus / pressed | 3.960:1 | 4.356:1 |
| Tab text and indicator / selected | 7.342:1 | 8.370:1 |
| Tab focus / selected | 5.067:1 | 6.644:1 |
| Tab text and indicator / selected hover | 8.059:1 | 8.867:1 |
| Tab focus / selected hover | 5.562:1 | 7.039:1 |
| Tab text and indicator / selected pressed | 7.698:1 | 7.876:1 |
| Tab focus / selected pressed | 5.312:1 | 6.252:1 |
| Tab text / disabled | 4.358:1 | 4.599:1 |
| Tab text and indicator / selected disabled | 3.582:1 | 3.574:1 |

## Text style classes

`TextStyles.axaml` adds opt-in font roles to TextBlock and its SelectableTextBlock subclass.
Each class sets family, size, and weight from the existing `Nvt.Font.<Role>.*` tokens.
Roles set foreground to `NfcTextBrush`. Inside enabled, checked `toggleSegment`, `toggleTab` and `toggleIcon` controls without `danger`, text (including `muted`) follows the owning control's foreground to keep the filled label readable.
Add `muted` separately to change only foreground to `NfcTextMutedBrush`.
These classes apply to matching TextBlock controls inside templates. Lists, ComboBox items, tabs, choices and `toggleSoft` keep their existing text-class behavior.
Existing classes with names such as `title`, `body`, `caption`, or `muted` can therefore collide with these styles.

The roles require the `Nvt.Core.Fonts` package and its resources.
Reference `Nvt.Core.Fonts`, merge `FontRoles.axaml` before loading the text styles, and include `TextStyles.axaml` after Fluent.
Use `WithNvtCoreFonts()` for the existing Chinese fallback setup in the [Fonts module](Fonts.md).
The styles require no new font registration or public C# API.
Remove local duplicate role styles after adopting the shared classes.

The classes leave line height unset. They leave unclassed TextBlock, SelectableTextBlock, and Label defaults unchanged.
Use one role class per text control. Combine that role with `muted` when needed.
H1 through H3 hierarchy rules remain outside this change.

| Class | Role token prefix | Family | Size | Weight |
| --- | --- | --- | ---: | ---: |
| `title` | `Nvt.Font.Title.*` | Inter | 24 | 600 |
| `heading` | `Nvt.Font.Heading.*` | Inter | 16 | 600 |
| `body` | `Nvt.Font.Body.*` | Inter | 13 | 400 |
| `caption` | `Nvt.Font.Caption.*` | Inter | 11 | 400 |
| `mono` | `Nvt.Font.Mono.*` | Cascadia Mono | 13 | 400 |
| `numbers` | `Nvt.Font.Numbers.*` | Cascadia Mono | 13 | 400 |
| `bodyStrong` | `Nvt.Font.BodyStrong.*` | Inter | 13 | 600 |
| `captionStrong` | `Nvt.Font.CaptionStrong.*` | Inter | 11 | 600 |
| `monoStrong` | `Nvt.Font.MonoStrong.*` | Cascadia Mono | 13 | 600 |
| `monoCaption` | `Nvt.Font.MonoCaption.*` | Cascadia Mono | 11 | 400 |

The role suffixes are `Family` (FontFamily), `Size` (double), and `Weight` (FontWeight).

| Foreground token | Light | Dark |
| --- | --- | --- |
| `NfcTextBrush` | `#1E293B` | `#E2E8F0` |
| `NfcTextMutedBrush` | `#526176` | `#A1AEC2` |

These text pairs use the same sRGB method and retain the 4.5:1 text floor in both shapes.

| Contrast | Light | Dark |
| --- | --- | --- |
| All text classes / application | 13.353:1 | 15.188:1 |
| Muted class / application | 5.756:1 | 8.335:1 |
| All text classes / surface | 14.629:1 | 14.390:1 |
| Muted class / surface | 6.306:1 | 7.897:1 |
| All text classes / subtle | 13.982:1 | 12.766:1 |
| Muted class / subtle | 6.027:1 | 7.006:1 |
| All text classes / hover | 11.492:1 | 9.920:1 |
| Muted class / hover | 4.954:1 | 5.444:1 |
| All text classes / pressed | 10.642:1 | 9.213:1 |
| Muted class / pressed | 4.588:1 | 5.056:1 |
| All text classes / selected | 11.140:1 | 9.758:1 |
| Muted class / selected | 4.802:1 | 5.355:1 |
| All text classes / selected hover | 12.229:1 | 10.338:1 |
| Muted class / selected hover | 5.271:1 | 5.673:1 |
| All text classes / selected pressed | 11.680:1 | 9.182:1 |
| Muted class / selected pressed | 5.035:1 | 5.039:1 |

### Rendering and review

Set `NVT_FORMS_IMAGES_DIR` before running the additive renderer tests.
`FormStylesRenderer`, `TabStylesRenderer`, and `TextStylesRenderer` write English sheets with synthetic data.
Control sheets use `<control>-<pill|square>-<light|dark>.png`.
Text sheets use `textstyles-light.png` and `textstyles-dark.png`.
The Fluent comparisons use `forms-before-light.png` and `tabs-before-light.png`.
Each sheet is 1200 pixels wide at scale one and stays below one megabyte.

Tests cover runtime corners, token geometry, error precedence, keyboard-only unclipped rings, native editing, spinning, tab navigation, and font-role triplets.
Owner review still covers popup placement in an actual application, live 150 ms motion, long Traditional Chinese content, and application compositions.
ComboBox tests cover the closed shell, editable input, and native validation geometry. The read-only visual class does not enforce selection restrictions.
See [Post-adoption tuning](../post-adoption-tuning.md) for the token ownership and validation workflow.

## Interaction states

Hover, pressed and checked fills read these tokens. Two kinds of fill exist.

- A translucent layer is a tint with an alpha. It follows the surface under it. Controls with no fill at rest use it: flat and floating ghost buttons, toggle tabs and soft toggles, list and menu items, and the checked Console search flag. Toned buttons use the opaque [derived tone tokens](#derived-tone-tokens) instead.
- An opaque composite is the same tint flattened over `NfcSurfaceBrush`. Controls with an opaque rest fill use it: floating neutral, chip and icon buttons, toggle icons and segments, and checked buttons when pressed.
- A fade needs the same RGB at both ends, or two opaque colours. A transparent rest colour carries the RGB of the fill it fades to, so no frame passes through white. `Nvt.Toggle.SegmentRestBrush` is the segment group surface at alpha 0. A test samples 14 controls at 25%, 50% and 75% of every fade and fails when a frame leaves the range between its two ends.

A control that fades in a translucent fill rests on `Nvt.Interaction.RestBrush`, the tint at alpha 0, so the fade changes only alpha and never passes through white. A toned button rests on its `Nvt.Button.<Tone>.RestBrush` for the same reason.

| Token | Light | Dark | Use |
| --- | --- | --- | --- |
| `Nvt.Interaction.RestBrush` | `#001E293B` | `#00E2E8F0` | Rest fill of flat and floating ghost buttons, toggle, tab, list and menu items. Same RGB as the hover layer at alpha 0. |
| `Nvt.Interaction.HoverBrush` | `#331E293B` | `#33E2E8F0` | Hover layer (20%) of flat and floating ghost buttons, toggle, tab, list and menu items. Choice rows and Expander headers use it in rest-fill mode None. |
| `Nvt.Interaction.PressedBrush` | `#3D1E293B` | `#3DE2E8F0` | Pressed layer (24%) of the same controls. |
| `Nvt.Interaction.HoverFillBrush` | `#D2D4D8` | `#3B424F` | Hover fill of floating neutral, chip and icon buttons and of toggle icons. The hover layer over `NfcSurfaceBrush`. |
| `Nvt.Interaction.PressedFillBrush` | `#C9CCD0` | `#434A57` | Pressed fill of floating neutral, chip and icon buttons, checked buttons, Choice rows and Expander headers. The pressed layer over `NfcSurfaceBrush`. |
| `Nvt.Form.PressedFillBrush` | `#D3DDE8` | `#2A3B53` | Pressed fill of ComboBox (pressed and open) and the NumericUpDown spinner buttons. It keeps placeholder text at 4.5:1 and the error border at 3:1. |
| `NfcSelectionSurfaceBrush` | `#DCE5EF` | `#26364D` | Hover fill of Choice rows, Expander headers and form fields in the Soft mode, and of active flat ghost buttons. It was `#E8EEF5` / `#1E293B`. |
| `Nvt.Controls.SelectedBrush` | `#D5E1FB` | `#223755` | Checked and selected tint: surface blended toward the tool's accent, 18% in Light and 22% in Dark. |
| `Nvt.Controls.SelectedRestBrush` | `#00E3EBFC` | `#0020334F` | Rest fill of a checked Choice row in rest-fill mode None. Same RGB as the selected hover fill at alpha 0. |
| `Nvt.Toggle.RestBrush` | `Nvt.Interaction.RestBrush` | `Nvt.Interaction.RestBrush` | Rest fill of toggles and toggle tabs. |
| `Nvt.Toggle.SegmentRestBrush` | `#00DCE5EF` | `#0026364D` | Rest fill of a segment. The segment group surface at alpha 0, so the fade to `NfcSurfaceSubtleBrush` stays in range. |
| `Nvt.Tab.FillBrush` | `Nvt.Interaction.RestBrush` | `Nvt.Interaction.RestBrush` | Rest fill of a tab. It was `#00FFFFFF`, so its fade passed through white. |
| `Nvt.Console.LinkUnderlineBrush` | `NfcBorderBrush` | `NfcBorderBrush` | Idle underline of a console link. |
| `Nvt.Menu.PopupMaxHeight` | 368 | 368 | Height limit of a context menu and a menu flyout. A taller menu scrolls. |

No Core style reads `NfcSecondaryActionPressedBrush` any more. The key stays, so a host that overrides it keeps working.

- A checked menu row has no fill. The check mark carries the state. Menu rows fill on hover, keyboard focus and an open submenu, not on `:selected`.
- A button whose flyout is open keeps one active fill (`:flyout-open`).
- A checked soft toggle draws a 1 DIP accent outline. On hover the outline is 2 DIP in `NfcAccentStrongBrush`.
- `ContextMenu` and `MenuFlyoutPresenter` share one popup template. The presenter has no focusable scroll arrows.

Across both themes, the lowest text ratio on a state fill is 4.511:1 (Light) and 5.312:1 (Dark), and the idle link underline keeps 3.076:1. The selected tint separates from its hosting surfaces by at least 1.255:1 / 1.308:1, preserving the 1.2:1 / 1.25:1 fill-separation floors. Text keeps 4.5:1 and graphics 3:1.

The standard focus ring (`Nvt.Focus.RingBrush`) measures these ratios (Light / Dark):

| Fill | Ring ratio |
| --- | --- |
| `NfcSelectionSurfaceBrush` | 3.879:1 / 4.658:1 |
| `Nvt.Controls.SelectedBrush` | 3.760:1 / 4.582:1 |
| `Nvt.Interaction.HoverFillBrush` | 3.327:1 / 3.849:1 |
| `Nvt.Interaction.PressedFillBrush` | 3.064:1 / 3.395:1 |
| Hover layer over `NfcSurfaceSubtleBrush` | 3.186:1 / 3.401:1 |
| Pressed layer over `NfcSurfaceSubtleBrush` | 2.939:1 / 3.004:1 |

One value is below 3:1: the Light pressed layer over `NfcSurfaceSubtleBrush`. It applies only when a control shows a keyboard focus ring inside its fill while the pointer presses it.

The following before/after tables describe the earlier neutral-overlay revision, before core-v0.9.7. The darker hover fill lowered some earlier guarantees. The rows of the older tables that read the hover fill or the selected fill were recomputed with the values in this section. These pairs changed the most:

| Pair | Before | After (Light / Dark) |
| --- | --- | --- |
| Expander header text, enabled states | 12.525 / 11.866 | 11.492 / 9.920 |
| Choice enabled label | 14.328 / 11.215 | 13.513 / 11.215 |
| Choice disabled label | 3.698 / 3.783 | 3.582 / 3.574 |
| Choice indicator outline, all states | 3.257 / 3.256 | 3.154 / 3.076 |
| Choice and selected-row focus ring | 5.340 / 6.194 | 5.036 / 6.194 |
| Selected list text, rest | 8.759 / 10.216 | 7.363 / 8.582 |

The stronger pressed fills and the translucent hover layer lower these pairs again (Light / Dark):

| Pair | Before | After |
| --- | --- | --- |
| Choice label, pressed | 14.482 / 12.945 | 11.078 / 8.914 |
| Choice label, hover in mode None | 14.025 / 12.229 | 12.029 / 10.105 |
| Choice focus ring, pressed | 5.397 / 7.150 | 4.129 / 4.923 |
| Expander header text, pressed | 12.611 / 11.884 | 11.619 / 8.914 |
| Expander header text, hover in mode None | 11.492 / 9.920 | 9.856 / 8.197 |
| Form placeholder, pressed | 5.115 / 5.763 | 4.588 / 5.056 |
| Form text, pressed | 11.866 / 10.501 | 10.642 / 9.213 |
| Tab text, hover | 11.492 / 9.920 | 9.439 / 7.242 |
| Tab focus ring, pressed | 5.397 / 7.150 | 3.960 / 4.356 |

## Rest-fill setting

`ThemeRestFill.Soft` is the default and preserves the current look.
`ThemeRestFill.None` hides CheckBox and RadioButton row fills, including checked, indeterminate, and disabled rows.
It also hides the Expander header rest and disabled fills.
Hover and pressed fills, keyboard focus rings, indicator colors, and whole-row hit targets remain unchanged.
Selected List rows, input fields, toggles, switches, progress tracks, and Expander container surfaces remain unchanged.

The additive API lives in `Nvt.Core.Avalonia.Theme`:

```csharp
public enum ThemeRestFill { Soft, None }
public static class ThemeRestFills
public static void SetRestFill(IResourceDictionary resources, ThemeRestFill fill)
```

Call `ThemeRestFills.SetRestFill` on the UI thread with application, window, or subtree resources.
If `ThemeTokens.axaml` is merged at the same root, merge it before calling this method.
The method replaces one rest-fill `ResourceInclude` and preserves unrelated dictionaries, including the shape setting.
Only absolute `avares://` rest-fill sources are recognized. Resolve relative paths before adding an include. Avalonia does not expose the include's base URI.
Null resources, undefined enum values, and worker-thread calls throw before resources change.
The thread check is `AvaloniaObject.VerifyAccess` on the resource dictionary, or on `Application.Current` when the dictionary is not an `AvaloniaObject`. A worker-thread call throws `InvalidOperationException`.
Attached controls update through dynamic resources without replacing templates.
The nearest explicit setting wins. If the application uses `None`, setting `Soft` on a window or subtree restores row and header fills there. Siblings outside that scope keep their inherited setting.
Theme and shape changes keep the selected rest-fill mode.

```csharp
using Nvt.Core.Avalonia.Theme;
ThemeRestFills.SetRestFill(Avalonia.Application.Current!.Resources, ThemeRestFill.None);
ThemeRestFills.SetRestFill(Avalonia.Application.Current!.Resources, ThemeRestFill.Soft);
```

`RestFillSoft.axaml` and `RestFillNone.axaml` set the string token `Nvt.Controls.RestFillMode` to `Soft` and `None` respectively. `ControlTokens.axaml` defaults it to `Soft`.
`Nvt.Controls.RestFillMode` is internal. Only the exact string `None` has an effect. Any other value means Soft.
Change it only through `SetRestFill`.
The later merged dictionary overrides the default in both themes.
The Choice row and the Expander header carry that mode in their `Tag`. A selector on `Tag=None` makes the rest and disabled fills transparent, before the hover and pressed styles, so those still win.
The Soft path is the baseline path: rows and headers still read `NfcSurfaceSubtleBrush` and `Nvt.Controls.SelectedBrush` dynamically. Direct control-token overrides still reach those rows. Tool accents use only the seven application keys, including replacements after first use.

| Token | Soft | None |
| --- | --- | --- |
| `Nvt.Controls.RestFillMode` | `Soft` | `None` |

Frozen baseline for the Soft characterization tests and the 65 pixel comparisons: repository `Dennis40816/nvt_fw_core`, branch `feature/core/controls-forms-tabs`, full commit `98f4e3a53c6d0075da693438bca6deb20f54af33`. The affected files are `src/Nvt.Core.Avalonia/Theme/ChoiceStyles.axaml`, `src/Nvt.Core.Avalonia/Theme/ControlTokens.axaml`, and `src/Nvt.Core.Avalonia/Theme/ExpanderStyles.axaml`.
`SoftFillsFollowPaletteOverridesAtTheWindow` pins the dynamic palette lookup. At the introduction of rest-fill mode, the 65 sheets were rendered in explicit Soft mode and compared pixel by pixel with that baseline: zero differing pixels. This historical result predates the intentional core-v0.9.7 selection color change.

### Rest-fill contrast

`PaintedSurfaceContrastPreservesDocumentedLevels` measures 8,232 pairs from attached controls in both shapes, themes, and modes.
Transparent brushes reveal the actual underlying surface before the relative-luminance calculation.
Pill and Square produce identical numbers, measured separately; every row below applies to both shapes.
The table uses `NfcSurfaceBrush` underneath choices and inside Expander containers.
The test also checks application, subtle, selection, and pressed surfaces behind choices.
The existing test retains historical numeric minima, allowing three-decimal rounding. The enabled Dark glyph / indicator minimum changes from 7.794:1 (white on deep blue) to the computed 7.355:1 (dark primary label on accent); its 4.5:1 floor remains unchanged. Every other pinned minimum is preserved.
Enabled text and glyphs retain 4.5:1; disabled text and glyphs, indicator silhouettes, and focus rings retain 3:1.
No contrast token needed correction for None mode.

Rest numbers also apply during keyboard focus. Focus does not change the fill.
Checked and indeterminate checkboxes and checked radio buttons have identical color pairs.
Disabled rows share one fill regardless of selection. Disabled controls show no focus ring.
A selected indicator's border may equal its fill; its silhouette is measured against the row and its glyph against the fill.
Container borders and dividers keep their existing decorative ratios; they carry no text or active-control identity.

| Pair (Pill and Square) | Soft Light | Soft Dark | None Light | None Dark |
| --- | ---: | ---: | ---: | ---: |
| Unchecked rest label / row | 17.063:1 | 15.737:1 | 17.853:1 | 17.740:1 |
| Unchecked rest indicator border / row | 3.838:1 | 3.959:1 | 4.015:1 | 4.462:1 |
| Unchecked rest focus / row | 6.359:1 | 8.692:1 | 6.653:1 | 9.798:1 |
| Unchecked pointer over label / row | 14.025:1 | 12.229:1 | 12.029:1 | 10.105:1 |
| Unchecked pointer over indicator border / row | 5.953:1 | 8.237:1 | 5.106:1 | 6.806:1 |
| Unchecked pointer over focus / row | 5.227:1 | 6.754:1 | 4.483:1 | 5.581:1 |
| Unchecked pressed label / row | 11.078:1 | 8.914:1 | 11.078:1 | 8.914:1 |
| Unchecked pressed indicator border / row | 11.078:1 | 8.520:1 | 11.078:1 | 8.520:1 |
| Unchecked pressed focus / row | 4.129:1 | 4.923:1 | 4.129:1 | 4.923:1 |
| Checked / indeterminate rest label / row | 13.595:1 | 12.030:1 | 17.853:1 | 17.740:1 |
| Checked / indeterminate rest indicator border / row | 4.477:1 | 4.725:1 | 5.879:1 | 6.968:1 |
| Checked / indeterminate rest focus / row | 5.067:1 | 6.644:1 | 6.653:1 | 9.798:1 |
| Checked / indeterminate pointer over label / row | 14.924:1 | 12.744:1 | 14.924:1 | 12.744:1 |
| Checked / indeterminate pointer over indicator border / row | 6.516:1 | 6.683:1 | 6.516:1 | 6.683:1 |
| Checked / indeterminate pointer over focus / row | 5.562:1 | 7.039:1 | 5.562:1 | 7.039:1 |
| Checked / indeterminate pressed label / row | 14.254:1 | 11.320:1 | 14.254:1 | 11.320:1 |
| Checked / indeterminate pressed indicator border / row | 6.223:1 | 5.937:1 | 6.223:1 | 5.937:1 |
| Checked / indeterminate pressed focus / row | 5.312:1 | 6.252:1 | 5.312:1 | 6.252:1 |
| Disabled choice label / row | 4.358:1 | 4.599:1 | 4.559:1 | 5.184:1 |
| Disabled choice indicator border / row | 4.358:1 | 4.599:1 | 4.559:1 | 5.184:1 |
| Unchecked rest border / indicator fill | 4.015:1 | 4.462:1 | 4.015:1 | 4.462:1 |
| Unchecked pointer over border / indicator fill | 7.243:1 | 10.600:1 | 7.243:1 | 10.600:1 |
| Unchecked pressed border / indicator fill | 14.025:1 | 11.688:1 | 14.025:1 | 11.688:1 |
| Unchecked disabled border / indicator fill | 4.358:1 | 4.599:1 | 4.358:1 | 4.599:1 |
| Checked / indeterminate rest border / indicator fill | 1.000:1 | 1.000:1 | 1.000:1 | 1.000:1 |
| Checked / indeterminate pointer over border / indicator fill | 1.000:1 | 1.000:1 | 1.000:1 | 1.000:1 |
| Checked / indeterminate pressed border / indicator fill | 1.213:1 | 1.136:1 | 1.213:1 | 1.136:1 |
| Checked / indeterminate disabled border / indicator fill | 1.000:1 | 1.000:1 | 1.000:1 | 1.000:1 |
| Selected rest glyph / indicator fill | 5.879:1 | 7.355:1 | 5.879:1 | 7.355:1 |
| Selected pointer over glyph / indicator fill | 7.794:1 | 9.819:1 | 7.794:1 | 9.819:1 |
| Selected pressed glyph / indicator fill | 9.457:1 | 11.157:1 | 9.457:1 | 11.157:1 |
| Selected disabled glyph / indicator fill | 4.559:1 | 3.422:1 | 4.559:1 | 3.422:1 |
| Choice focus / five surrounding surfaces (minimum) | 5.227:1 | 6.754:1 | 5.227:1 | 6.754:1 |
| Expander rest text and chevron / header | 13.982:1 | 12.766:1 | 14.629:1 | 14.390:1 |
| Expander pointer over text and chevron / header | 11.492:1 | 9.920:1 | 9.856:1 | 8.197:1 |
| Expander pressed text and chevron / header | 11.619:1 | 8.914:1 | 11.619:1 | 8.914:1 |
| Expander disabled text and chevron / header | 4.794:1 | 5.997:1 | 5.016:1 | 6.760:1 |
| Expander rest focus / header | 4.720:1 | 5.994:1 | 4.938:1 | 6.757:1 |
| Expander pointer over focus / header | 3.879:1 | 4.658:1 | 3.327:1 | 3.849:1 |
| Expander pressed focus / header | 3.064:1 | 3.395:1 | 3.064:1 | 3.395:1 |
| Expander focus / container | 4.938:1 | 6.757:1 | 4.938:1 | 6.757:1 |
| Expander divider / container (decorative) | 1.233:1 | 1.414:1 | 1.233:1 | 1.414:1 |
| Expander container border / container (decorative) | 1.485:1 | 1.713:1 | 1.485:1 | 1.713:1 |
| Expander container border / page (decorative) | 1.355:1 | 1.808:1 | 1.355:1 | 1.808:1 |

`RenderRestFillSoftReferences` reuses the existing renderers for all 45 redesign and 20 forms, tabs, and text sheets.
It keeps the two reference sets in separate directories because four ComboBox filenames overlap.
`RenderRestFillNoneChoices` and `RenderRestFillNoneExpanders` reuse the existing state sheets and write to `NVT_RESTFILL_NONE_IMAGES_DIR`, so they never overwrite the Soft sheets.
They export 12 English sheets at 100% scale, each 1200 pixels wide and below one megabyte.

## Inline property-panel inputs (opt-in)

Load `InlineInputStyles.axaml` after both `FormStyles.axaml` and `InputsStyles.axaml`.
`ThemeTokens.axaml` merges `InlineInputTokens.axaml`. Add `Classes="inlineInput"` to a TextBox, ComboBox
(including `IsEditable="True"`), NumericUpDown, or NumberScrubber. Controls without
the class keep all existing styles.

```xml
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/FormStyles.axaml" />
<StyleInclude Source="avares://Nvt.Core.Avalonia/Inputs/InputsStyles.axaml" />
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/InlineInputStyles.axaml" />
<TextBox Classes="inlineInput" Text="Current gain" />
<NumericUpDown Classes="inlineInput" Value="4.125">
  <NumericUpDown.InnerRightContent>
    <TextBlock Classes="inlineInputUnit" Text="mm" />
  </NumericUpDown.InnerRightContent>
</NumericUpDown>
```

Rest uses a soft fill and transparent frame. Hover, pressed and drop-down open
use the same deeper fill; popup rows keep their existing styles. Pointer or
keyboard editing clears the fill and reveals `NfcBorderBrush`. Only keyboard
focus adds the existing exterior 2 DIP ring with a 2 DIP gap. The frame always
reserves 1 DIP so text does not move. Both Pill and Square use compact 6 DIP
corners (10 DIP on the exterior ring), 8 DIP horizontal padding and the existing
Core control height. Existing `reducedMotion` classes still remove transitions.
Inline NumericUpDown buttons fill the existing 28 DIP spinner column, giving both placements a 9.25 DIP stroked-glyph edge inset and aligning the right glyph with the ComboBox chevron without reducing hit targets.
NumberScrubber retains its 4 x 12 DIP edge grip: its right edge is 2 DIP inside the control, 7.25 DIP outside the chevron column.

Read-only (`IsReadOnly` on TextBox/NumericUpDown; `readOnly` on ComboBox) uses
transparent fill/frame and muted text even on hover or focus, with no ring.
ComboBox's `readOnly` class is an appearance contract; the application controls
whether selection/editing is allowed. Disabled uses the rest fill, disabled text
and no ring. The `error` class or native `:error` always wins for the frame,
including disabled/read-only combinations. Editable text uses the primary role;
units are separate TextBlocks with `inlineInputUnit`, using the secondary role.

NumberScrubber uses the same state table, 32 DIP height, 6 DIP corners, reserved
1 DIP frame and 8 DIP editor padding. Its drag area keeps the existing 6 DIP hit
target, cursor and tooltip but paints no separate fill or separator. A pill
4 x 12 DIP grip is centered vertically, 1 DIP inside the drag area's right edge.
The short wide shape keeps it from reading as a text caret.
It uses the secondary text role `NfcTextSecondaryBrush`, because the frame color
is below 3:1 on the hover fill; disabled uses `NfcTextDisabledBrush`, and
read-only hides it. The unstyled child paints nothing without `inlineInput`.
Hover uses the same inline hover fill as the other controls. Pressing has no fill of its own. Editing and dragging clear the fill and show the
frame. Initial pointer focus has no ring; Tab focus shows one unclipped ring
around the entire row. A pointer click on an already Tab-focused inline TextBox
retains its ring (measured with native Tab, pointer down and pointer up events:
visible in all three states). NumberScrubber follows the same framework behavior:
dragging temporarily hides the ring; release or capture loss restores it if the
keyboard-focused editor still has focus. `IsReadOnly` applies the read-only role.
The `error` class, native `:error`, and `DataValidationErrors` on either the
scrubber or its editor override the outer frame even when disabled or read-only.
The embedded validation presenter does not reserve space for an error icon, so
validation cannot move the text; validation errors remain available on the owner.

For NumberScrubber, include order is required: **Fluent -> FormStyles -> InputsStyles
-> InlineInputStyles**. `InlineScrubberStylesTests` exercises both orders. Loading
InputsStyles after the inline sheet restores the legacy body fill, corners and
editor padding because both sheets have active class selectors. The outer height
still resolves to 32 DIP, so that order produces a mixed appearance.

No new public C# API or tokens are needed. C# adds a private
`scrubbing` class to the existing body in `SetFocused`: selectors cannot observe
pointer capture or the scrub session, and `.focused` also covers text editing.
The input handler does not set the framework `:focus-visible` pseudo-class;
its original focus behavior is retained for classified and unclassified controls.
XAML bridges the private editor's `:focus-visible` through its `Tag` to the sibling
ring and the editor's validation errors through a private body class. These
bridges avoid adding focus/validation properties to the public control. Drag,
wheel, live edits, commit/cancel, read-only enforcement and automation retain
their existing behavior.

All keys below have prefix `Nvt.Input.Inline.`; existing `Nvt.Form.*` tokens are unchanged.

| Suffix | Light | Dark |
|---|---|---|
| `FillBrush`, `DisabledFillBrush` | `#E6ECF4` | `#1E2A40` |
| `HoverFillBrush` | `#D3DDE8` | `#2A3B53` |
| `EditingFillBrush`, `ReadOnlyFillBrush` | Transparent | Transparent |
| `BorderBrush`, `HoverBorderBrush` | Transparent | Transparent |
| `EditingBorderBrush` | `NfcBorderBrush` | Same alias |
| `ErrorBorderBrush` | `NfcDangerBorderBrush` | Same alias |
| `FocusBrush` | `Nvt.Controls.FocusBrush` | Same alias |
| `TextBrush` | `NfcTextBrush` | Same alias |
| `SecondaryTextBrush` | `NfcTextSecondaryBrush` | Same alias |
| `ReadOnlyTextBrush` | `NfcTextMutedBrush` | Same alias |
| `DisabledTextBrush` | `NfcTextDisabledBrush` | Same alias |
| `Padding` / `BorderThickness` | `8,0` / `1` | Same |
| `CornerRadius` / `FocusCornerRadius` | `NfcCompactCornerRadius` / `10` | Same |

Measured by `InlineInputContrastTests` after compositing transparent brushes over
the parent surface. Rest fill is deliberately below 3:1 and has no 3:1 assertion.

| Measurement | Light | Dark |
|---|---:|---:|
| Rest fill / `NfcSurfaceBrush` | 1.189:1 | 1.234:1 |
| Rest fill / `NfcSurfaceSubtleBrush` | 1.136:1 | 1.094:1 |
| Hover fill / `NfcSurfaceBrush` | 1.375:1 | 1.562:1 |
| Primary text on rest / hover | 12.308 / 10.642:1 | 11.664 / 9.213:1 |
| Disabled text on rest | 3.836:1 | 4.202:1 |
| Editing frame, minimum over both surfaces | 3.838:1 | 3.959:1 |
| Error frame, minimum over all fills and both surfaces | 3.492:1 | 3.040:1 |
| Keyboard ring, minimum over both surfaces | 6.359:1 | 8.692:1 |

NumberScrubber grip contrast is measured from its actual painted brush by
`InlineScrubberContrastTests`. Both shapes yield the same values; the grip uses
full opacity in all enabled states. Surface columns cover both supported panel
backgrounds, including when the editing fill is transparent.

| Grip measurement | Light | Dark |
|---|---:|---:|
| `NfcTextSecondaryBrush` / rest fill | 6.376:1 | 9.685:1 |
| `NfcTextSecondaryBrush` / hover fill | 5.513:1 | 7.650:1 |
| `NfcTextSecondaryBrush` / `NfcSurfaceBrush` | 7.578:1 | 11.948:1 |
| `NfcTextSecondaryBrush` / `NfcSurfaceSubtleBrush` | 7.243:1 | 10.600:1 |
| Disabled grip / rest fill | 3.836:1 | 4.202:1 |

Reproduce the English before/after property panels and state strips from the repository root:

```powershell
$env:DOTNET_CLI_UI_LANGUAGE='en'
$env:VSLANG='1033'
$env:PreferredUILang='en-US'
$env:AVALONIA_TELEMETRY_OPTOUT='1'
$env:NVT_INLINE_IMAGES_DIR="$PWD/artifacts/inline-input"
dotnet test tests/Nvt.Core.Avalonia.Tests --no-restore -p:UseSharedCompilation=false --filter FullyQualifiedName~InlineInputRenderer --logger 'console;verbosity=normal'
```

The renderer follows `FormSheets`: real Fluent + Core controls, headless Skia,
100% scale, transitions frozen, deterministic state previews. Output files:
`artifacts/inline-input/inline-input-before-after-{pill|square}-{light|dark}.png`.
Native pointer/Tab focus, editing, error layout, and unclipped ring geometry are
verified separately by `InlineInputStylesTests` and `InlineScrubberBehaviorTests`.
The before/after panels include a resting NumberScrubber with its visible inline
grip. The dragging row contains only NumberScrubber; cells for controls without
drag behavior are empty.
`InlineScrubberStylesTests` covers all 1,024 combinations of hover, press, editing,
dragging, keyboard focus, disabled, read-only, error and four error sources in each
palette/shape, including grip visibility, disabled color and fixed geometry.
`InlineScrubberContrastTests` measures actual body, editor, grip and ring brushes
over both surfaces. The shared contrast thresholds apply to NumberScrubber,
including its transparent editor and drag area.
