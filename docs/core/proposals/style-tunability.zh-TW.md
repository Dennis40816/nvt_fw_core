# Core 控制項樣式可調性（N-132）設計

2026-12-22。適用引用 `Nvt.Core.Avalonia` 樣式的 app。

## 結論

用現有的 `DynamicResource` 做法開放尺寸，不新增設定類別或 C# API。
只開放有實際需要的值，預設值等於目前的值，所以畫面不變。
第一批是按鈕與 toggle 的框線寬度（[core#526](https://github.com/Dennis40816/nvt_fw_core/pull/526)，已合併）。
第二批是容器與輸入元件的框線寬度。做完後，Core 的控制項樣式不再有寫死的非零外框寬度。

## 依據

- owner 2026-12-20 09:45：「預計1.3.1 調整 core 讓其他 repo 可以設定樣式 (增加可調性)」。
- owner 2026-12-21 11:28 同意第一批只開按鈕與 toggle 的外框線寬；焦點環的間距與圓角外擴不開放。
- 第二批超出上一條的範圍。它要 owner 同意才合併。

## 怎麼覆寫

在應用程式或視窗資源放同名的鍵。控制項顯示前後都有效。

```xml
<Thickness x:Key="Nvt.Button.BorderThickness">2</Thickness>
<Thickness x:Key="Nvt.Panel.BorderThickness">2</Thickness>
```

## 各批內容

| 批次 | Token | 預設值 |
| --- | --- | --- |
| 一 | `Nvt.Button.BorderThickness` | `1` |
| 一 | `Nvt.Button.PrimaryPressedBorderThickness` | `2` |
| 一 | `Nvt.Button.MarkedBorderThickness` | `2` |
| 一 | `Nvt.ChipStatus.BorderThickness` | `1` |
| 一 | `Nvt.Toggle.SoftCheckedBorderThickness` | `1` |
| 一 | `Nvt.Toggle.SoftCheckedPointerOverBorderThickness` | `2` |
| 二 | `Nvt.Panel.BorderThickness` | `1` |
| 二 | `Nvt.Panel.DividerThickness` | `0,1,0,0` |
| 二 | `Nvt.NumberScrubber.BorderThickness` | `1` |
| 二 | `Nvt.NumberScrubber.SpinBorderThickness` | `1,0,0,0` |

表單、行內輸入、選項、選單、分頁、展開器、分隔線與開關的框線寬度原本就是 token。

## 之後的候選（本次不做）

| 候選 | 目前值 | 何時做 |
| --- | --- | --- |
| 按鈕與狀態膠囊的內距 | `14,0` | 某個 app 換用 Core 按鈕樣式，且需要別的內距時 |
| rail 按鈕的寬、最小高度與內距 | `56`、`52`、`4` | 同上 |
| NumberScrubber 行內握把、ScrollBar 寬度 | `4`×`12`、`14`／`6` | 有 app 提出需要時 |
| Panels 的內距與箭頭尺寸 | `10`、`14`、`12`×`6` | 有 app 提出需要時 |

## 目前的使用端

以 2026-12-21 查到的原始碼為準：

- NFC（`1.3.0` 分支）使用 Core 的 Focus、ReportList 與 Shell，還沒載入 Core 的按鈕、toggle 與表單樣式。
- NFC 寫死的 2 DIP 框線多半套在它自己的樣式類別上。Core 加 token 改不到這些。
- NFC 換用 Core 控制項時，上面兩批的 token 讓它能保持 2 DIP。

## 不做的事

- 不為每個數值都開 token。沒有人需要的值保持寫死。
- 不改焦點環的間距與圓角外擴。
- `flat` 按鈕維持 0 框線。
