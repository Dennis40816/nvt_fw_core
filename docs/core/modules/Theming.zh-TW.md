[English](Theming.md) | [中文](Theming.zh-TW.md)

# Theming（`Nvt.Core.Theming`）

Theming 放主題種子的色彩數學。它位於 `Nvt.Core`，目標為 `net10.0`，只依賴 BCL。顏色是 `0xAARRGGBB` 排列的 `uint`。預設 token 色值仍只寫在 [Theme](Theme.zh-TW.md) 的 axaml，本模組不另抄一份。

這是新程式，沒有凍結的來源基準。原本只有通道混色已存在於 Theme 的 `AccentBrush` adapter。adapter 現在呼叫 `ColorMix.Blend`，公式與進位方式相同。

## 種子推導

[`ColorSeed.Derive(token, defaultSeed, seed)`](../../../src/Nvt.Core/Theming/ColorSeed.cs) 在 OKLCH 計算。每個色彩家族有一個預設種子，由呼叫端提供。

| 項目 | 結果 |
|---|---|
| 亮度 | token 的亮度。 |
| alpha | token 的 alpha。忽略種子的 alpha。 |
| 色相 | token 色相 +（種子色相 - 預設種子色相）。家族內的色相差保留。 |
| 彩度 | token 彩度 × min（種子彩度 / 預設種子彩度, 2）。 |

- 種子的 RGB 通道與預設種子相同時，原樣回傳 token。
- 倍率上限 2 讓接近中性的 token 在種子很鮮豔時仍維持淡色。
- 灰、黑、白種子產生灰色 token。
- 灰色的預設種子沒有色相，也沒有彩度比例。會拋出 `ArgumentException`。
- 超出 sRGB 的結果降低彩度，保留亮度與色相。取 8 位元整數可能讓亮度與色相略有偏移。

## 對比

[`ColorContrast.Ratio`](../../../src/Nvt.Core/Theming/ColorContrast.cs) 回傳 WCAG 2 對比值。alpha 不參與計算，半透明色要先合成。

`ColorContrast.EnsureRatio(foreground, background, minimumRatio)` 只改前景的 OKLCH 亮度：

- 前景已達標時原樣回傳。
- 否則結果比背景暗或亮，取亮度變動較小的一邊。
- 色相與 alpha 不變。只有 sRGB 容不下時才降低彩度。
- 任何亮度都無法達標時，回傳帶前景 alpha 的黑或白，取對比較高者。相同時取黑。呼叫 `Ratio` 可判斷這個情況。
- 門檻不在 1 到 21 之間時拋出 `ArgumentOutOfRangeException`。

## 混色

[`ColorMix.Blend(from, to, amount)`](../../../src/Nvt.Core/Theming/ColorMix.cs) 在 gamma 編碼的 sRGB 內插四個通道。恰為半數時取偶數。比例不在 0 到 1 之間時拋出 `ArgumentOutOfRangeException`。主色階用它把 surface 混入主色，以及把主色混黑或混白。

## 主色資源

應用程式可只在 Light 與 Dark 字典設定 `NfcAccentBrush`。其餘六個 `NfcAccent*` 鍵透過按鈕 tone 共用的內部 `AccentBrush` adapter 推導。應用程式自行覆寫的衍生鍵優先，包括既有七鍵色盤。切換主題、替換資源及修改可變筆刷色彩都會更新衍生資源。

| 色值 | Light | Dark |
|---|---|---|
| AccentSurface | Surface 混入主色 7% | 12% |
| AccentSurfaceSubtle | Surface 混入主色 3.4% | 6% |
| AccentStrong | 主色混黑 18% | 主色混白 30% |

Strong 文字對 AccentSurface 達 4.5:1。Border 與 BorderLight 從 Accent 出發，分別對 AccentSurface 與 Surface 達 3:1；BorderStrong 從 Strong 出發，對 AccentSurfaceSubtle 達 3:1。修正使用 `ColorContrast.EnsureRatio`。應用程式覆寫值不修正。七個鍵的預設只有四種色值。預設種子沿用 AXAML 所寫的原始 Strong 色值，因此全部預設不變。未新增公開 API。

## 驗證

[`tests/Nvt.Core.Tests/Theming`](../../../tests/Nvt.Core.Tests/Theming/ColorSeedTests.cs) 的測試使用固定種子組，包含黑、白、灰、純三原色與二次色。

```powershell
dotnet test tests/Nvt.Core.Tests/Nvt.Core.Tests.csproj -c Release --filter "FullyQualifiedName~Nvt.Core.Tests.Theming"
```
