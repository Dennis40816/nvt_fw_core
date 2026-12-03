[English](Theming.md) | [中文](Theming.zh-TW.md)

# Theming (`Nvt.Core.Theming`)

Theming holds the color math for theme seeds. It lives in `Nvt.Core`, targets `net10.0` and depends only on the BCL. Colors are `uint` values packed as `0xAARRGGBB`. Default token colors stay in the [Theme](Theme.md) axaml files; this module has no copy of them.

This is new code, so it has no frozen parent baseline. Only the channel mix existed before, in the Theme `AccentBrush` adapter. The adapter now calls `ColorMix.Blend` with the same formula and rounding.

## Seed derivation

[`ColorSeed.Derive(token, defaultSeed, seed)`](../../../src/Nvt.Core/Theming/ColorSeed.cs) works in OKLCH. Each color family has one default seed, and the caller supplies it.

| Part | Result |
|---|---|
| Lightness | The token lightness. |
| Alpha | The token alpha. Seed alpha is ignored. |
| Hue | Token hue + (seed hue - default seed hue). Hue differences inside a family stay. |
| Chroma | Token chroma × min(seed chroma / default seed chroma, 2). |

- A seed with the RGB channels of the default seed returns the token unchanged.
- The factor limit of 2 keeps a nearly neutral token muted when the seed is saturated.
- A gray, black or white seed gives gray tokens.
- A gray default seed has no hue and no chroma scale. It throws `ArgumentException`.
- A result outside sRGB loses chroma and keeps lightness and hue. Rounding to 8 bits can move lightness and hue slightly.

## Contrast

[`ColorContrast.Ratio`](../../../src/Nvt.Core/Theming/ColorContrast.cs) returns the WCAG 2 contrast ratio. Alpha does not enter the ratio, so composite a translucent color first.

`ColorContrast.EnsureRatio(foreground, background, minimumRatio)` changes only the OKLCH lightness of the foreground:

- A foreground that already meets the ratio returns unchanged.
- Otherwise the result is darker or lighter than the background, whichever needs the smaller lightness change.
- Hue and alpha stay. Chroma drops only where sRGB cannot hold it.
- When no lightness reaches the ratio, the result is black or white with the foreground alpha, whichever contrasts more. A tie gives black. Call `Ratio` to detect this case.
- A minimum outside 1 to 21 throws `ArgumentOutOfRangeException`.

## Mixing

[`ColorMix.Blend(from, to, amount)`](../../../src/Nvt.Core/Theming/ColorMix.cs) interpolates all four channels in gamma-encoded sRGB. Halfway values round to even. An amount outside 0 to 1 throws `ArgumentOutOfRangeException`. The accent ramp uses it to mix a surface with the accent, and the accent with black or white.

## Accent resources

Applications can set only `NfcAccentBrush` in their Light and Dark dictionaries. The six other `NfcAccent*` keys derive through the same internal `AccentBrush` adapter as button tones. Any application override of a derived key wins, including existing seven-key palettes. Theme switches, resource replacement and mutable brush color changes update the derived resources.

| Value | Light | Dark |
|---|---|---|
| AccentSurface | Surface mixed with accent 7% | 12% |
| AccentSurfaceSubtle | Surface mixed with accent 3.4% | 6% |
| AccentStrong | Accent mixed with black 18% | Accent mixed with white 30% |

Strong text meets 4.5:1 against AccentSurface. Border and BorderLight start from Accent and meet 3:1 against AccentSurface and Surface respectively; BorderStrong starts from Strong and meets 3:1 against AccentSurfaceSubtle. Corrections use `ColorContrast.EnsureRatio`. Application overrides are never corrected. The seven keys have four distinct default values. The default seed retains the original Strong value written in AXAML, so all defaults are unchanged. No public API is added.

## Verification

The tests in [`tests/Nvt.Core.Tests/Theming`](../../../tests/Nvt.Core.Tests/Theming/ColorSeedTests.cs) use fixed seed sets that include black, white, gray and the pure primaries and secondaries.

```powershell
dotnet test tests/Nvt.Core.Tests/Nvt.Core.Tests.csproj -c Release --filter "FullyQualifiedName~Nvt.Core.Tests.Theming"
```
