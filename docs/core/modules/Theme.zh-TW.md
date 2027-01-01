[English](Theme.md) | [中文](Theme.zh-TW.md)

# Theme（`Nvt.Core.Avalonia.Theme`）

Theme 為 NFC、NFH、NFU 定義同一套中性色、語意色、圓角、尺寸、狀態與焦點框。各工具只保留主色。將 token 合併至應用程式資源，並在 Fluent 之後載入樣式檔。只有 `ButtonStyles.axaml` 是 Core 按鈕樣式檔。八個舊有字型值與資源解析器保持不變。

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

## Popup 表面

`PopupSurfaceTokens.axaml` 在 Light 與 Dark 中對應以下六個 Fluent key：

| Fluent key | 宿主筆刷 |
|---|---|
| `ComboBoxDropDownBackground` | `NfcSurfaceBrush` |
| `ComboBoxDropDownBorderBrush` | `NfcBorderBrush` |
| `MenuFlyoutPresenterBackground` | `NfcSurfaceBrush` |
| `MenuFlyoutPresenterBorderBrush` | `NfcBorderBrush` |
| `FlyoutPresenterBackground` | `NfcSurfaceBrush` |
| `FlyoutBorderThemeBrush` | `NfcBorderBrush` |

這個字典用具名的 `StaticResource` 別名取得筆刷。若將 `DynamicResource` 直接存入字典，儲存的會是資源運算式本身。別名會在 popup 保持開啟時跟隨應用程式切換主題。此字典不新增顏色或控制項樣式，也不載入或依賴 `ThemeTokens.axaml`。應用程式可以自行提供這兩個筆刷。

沒有任何 Core 樣式檔會載入這個字典，應用程式要自己加入。兩個筆刷必須能在 Application 層級解析。只定義在視窗或控制項上的筆刷，別名讀不到，那一層的局部覆寫也不會生效；Application 層級沒有筆刷時，popup 第一次開啟會在查找時擲出例外。`MenuStyles.axaml` 保留自己的 presenter 樣式與範本。`FormStyles.axaml` 已以 `NfcSurfaceBrush` 與 `NfcBorderBrush` 繪製自己的 ComboBox popup 範本，並保留該範本。

應用程式在 `Application.Resources` 加入這一行 `ResourceInclude`（宿主提供兩個筆刷）：

```xml
<Application.Resources>
  <ResourceDictionary>
    <ResourceDictionary.MergedDictionaries>
      <ResourceInclude Source="avares://Nvt.Core.Avalonia/Theme/PopupSurfaceTokens.axaml" />
    </ResourceDictionary.MergedDictionaries>
  </ResourceDictionary>
</Application.Resources>
```

僅在 Fluent 加入此字典時，各 popup 的行為如下：

| Popup | 表面與仍保留的 Fluent 預設 |
|---|---|
| ComboBox | 對應表面與框線；列、文字、幾何與範本仍為 Fluent。ListStyles 另外提供 Core 列樣式。 |
| MenuFlyout | 使用 `MenuFlyoutPresenter*` key 對應表面；項目、文字、幾何與範本仍為 Fluent。MenuStyles 另外提供 Core 樣式。 |
| ContextMenu | 使用相同的 `MenuFlyoutPresenter*` key；項目、文字、幾何與範本仍為 Fluent。MenuStyles 另外提供 Core 樣式。 |
| Flyout | 使用 `FlyoutPresenterBackground` 與 `FlyoutBorderThemeBrush` 對應表面；文字、幾何與範本仍為 Fluent。MenuStyles 另外提供 Core presenter 樣式。 |
| ToolTip | Fluent 預設；`Focus/ToolTipStyles.axaml` 另外提供 Core 樣式。 |
| AutoCompleteBox suggestions | Fluent 預設。 |
| DatePicker 與 TimePicker flyouts | Fluent 預設。 |
| CalendarDatePicker | Fluent 預設。 |

`PopupSurfaceRenderer` 檢查實際開啟的 popup。將 `NVT_POPUP_IMAGES_DIR` 設為工作樹內的 `artifacts/popup-surface/`，可輸出 `combobox-{before|after}-{light|dark}.png`、`menuflyout-{before|after}-{light|dark}.png` 與 `flyout-{before|after}-{light|dark}.png`。before 使用 Fluent + ThemeTokens；after 僅新增 PopupSurfaceTokens，保留 Fluent 列。`combobox-listrows-after-{light|dark}.png` 另外載入 ListStyles。每張圖都在以 `NfcSurfaceBrush` 繪製的視窗上顯示 popup，內容為合成英文。未設定變數時不輸出檔案。

## 共用色票

既有鍵名與型別全部保留。`Nfc*` 是相容命名，不代表 NFC 獨有外觀。資料色留在工具，不加入 Core。

### 主題種子

在 `Application.Resources.MergedDictionaries` 中，將 `ThemeSeeds` 放在 `ThemeTokens.axaml` 之後（命名空間為 `theme="using:Nvt.Core.Avalonia.Theme"`）：

```xml
<theme:ThemeSeeds LightAccent="#2967A9" DarkAccent="#53A6FF"
                  LightNeutral="#64748B" DarkNeutral="#94A3B8" />
```

`LightAccent`、`DarkAccent`、`LightNeutral`、`DarkNeutral`、`LightDanger`、`DarkDanger`、`LightSuccess`、`DarkSuccess`、`LightWarning`、`DarkWarning` 都是選填的 `Color?` 屬性。不設種子就不覆寫任何資源。應用程式直接定義的 key（含 Light/Dark 字典）優先；其他提供者遵循合併字典的先後順序。應用程式及獨立視窗切換主題時，會取得對應種子。

Accent 只取代 `NfcAccentBrush`。種子的 alpha 會忽略，因為半透明主色無法保證對比下限；只有下限要求時才調整明度；其餘角色沿用 `AccentBrush` 推導。其他色族透過 `ColorSeed.Derive` 保留 token 明度及 alpha；只有對比下限需要時才調整明度，預設種子依序讀自 `NfcBorderSoftBrush`、`NfcDangerTextBrush`、`NfcSuccessTextBrush`、`NfcWarningTextBrush`。預設值仍只存在於已編譯的 Core AXAML。按鈕色調沿用既有推導。

歸屬規則為 `NfcAccent*`、`NfcDanger*`／`NfcCritical*`／`Nvt.Toggle.DangerFill*`、`NfcSuccess*`、`NfcWarning*`／`NfcCaution*`。Neutral 包含 `NfcText*`、`NfcBorder*`、`Nvt.Interaction.*`、inline 自有填色與透明框線，以及應用程式／表面／選取／次要操作按下／分隔線／遮罩 brush、表單按下填色、分段靜止色、choice／expander 前景色。靜態別名繼承 brush 擁有者的色族，不受 key 列舉順序影響。inline 錯誤框跟隨 Danger，inline 焦點則與 control focus 一起固定；別名不會重新分類共用物件。測試會走訪所有合併 token 字典，拒絕與目標分類不同的別名。動態推導的 brush 保留既有來源。Info、兩個焦點環、control focus、主要按鈕標籤、toggle 旋鈕，以及具名的 toggle／divider 透明 brush 固定不變。已編譯資源測試會拒絕未分類的顏色。

屬性應在 XAML 載入時設定。首次種子查詢會快取兩組色盤；之後修改屬性不會發出資源通知，且不受支援。要套用新種子，請替換提供者。公開的提供者成員另含預設建構函式、`HasResources`、`TryGetResource`。

已編譯的 Slate 與 Earth 示範、NFC／NFH／NFU 主色單獨及搭配 Slate 中性色、冷灰／純灰／暖灰中性色，以及飽和黃（`#FACC15`）與深海軍藍（`#172554`）主色，均在 Light／Dark 沿用相同的色盤、互動及按鈕混色檢查。五個色族各自的灰色（`#808080`）、極淺色（`#F8FAFC`）與極深色（`#080B10`）種子，也會在兩種主題執行共用對比表。單一內部下限表透過 `ColorContrast.EnsureRatio`，只調整明度至 4.5:1；別名共用修正後的 brush：

- `NfcTextSecondaryBrush` 在 `Nvt.Interaction.PressedBrush` 疊於 `NfcSurfaceSubtleBrush` 上（Earth Light 修正前約為 4.486:1）。
- `NfcAccentBrush` 在 `NfcSelectionSurfaceBrush` 上（黃色 Light 為 1.203057:1；海軍藍 Dark 為 1.201646:1）。既有主色衍生角色跟隨修正後的種子。
- `NfcTextMutedBrush` 在 `Nvt.Controls.SelectedBrush` 上（海軍藍 Light 為 4.422477:1）。即使沒有中性色種子，主色種子仍可能需要這項修正；選取混色比例讀自已編譯的 token。
- 三個 `Nvt.Toggle.DangerFill*` brush 對固定白色 `Nvt.Toggle.KnobBrush`。這些填色同時承載已勾選 danger toggle 的白字與 switch 旋鈕。Dark 灰色 Danger 修正前為 4.353203:1；Light 的別名與 Danger 文字共用修正後的 brush。

固定前景盤點涵蓋以下配對，兩種主題均檢查靜止、滑入與按下狀態：

| 前景／用途 | 填色 brush | 保護方式 |
|---|---|---|
| `Nvt.Button.PrimaryLabelBrush`，主要按鈕 | `NfcAccentBrush`、`NfcAccentStrongBrush` | 主色對選取底色有下限；strong 在 Light 朝黑、Dark 朝白推導。 |
| 同一固定標籤經 `Nvt.Toggle.SelectedLabelBrush`，實心 toggle 與選項符號 | `Nvt.Toggle.SelectedBrush`、`SelectedPointerOverBrush`、`SelectedPressedBrush` | 跟隨受保護的主色／strong；按下時朝強中性文字混色。 |
| 同一固定標籤，一般已勾選 switch 旋鈕 | `Nvt.Toggle.SwitchOnBrush`、`SwitchPointerOverBrush`、`SwitchPressedBrush` | 沿用相同來源與按下混色。 |
| 白色 danger 標籤與旋鈕 | `Nvt.Toggle.DangerFillBrush`、`DangerFillPointerOverBrush`、`DangerFillPressedBrush` | 明確的 4.5:1 種子下限。 |
| 白色未勾選／停用 switch 旋鈕與停用選項符號 | `NfcBorderBrush`、`NfcTextDisabledBrush` | 中性色推導保留明度；以圖形下限 3:1 檢查。 |

前四列均以 4.5:1 檢查。按鈕色調與操作 chip 使用可調前景：`NfcAccentStrongBrush`、`NfcDangerTextStrongBrush` 或 `NfcTextBrush`，搭配對應的 `Nvt.Button.<Tone>.HoverFillBrush`、`PressedFillBrush`，六組也以 4.5:1 檢查。狀態 chip／badge 使用 `NfcTextSecondaryBrush` 搭配 `NfcSurfaceSubtleBrush`，或 Danger／Warning／Success 文字搭配同族表面。Soft／list／tab／form 選取標籤從主色與強中性文字推導，搭配三個 `Nvt.Controls.Selected*` 填色，不使用固定白字。這些配對沿用既有色盤與互動對比檢查。Core 沒有獨立 badge 樣式。

執行 `ThemeSeedsRenderer` 時，將 `NVT_THEME_SEEDS_IMAGES_DIR` 設為輸出資料夾，即可匯出六張寬 1200 像素、全英文的 PNG：Default（沒有提供者）、Slate、Earth，各含 Light 與 Dark。每次測試都會逐一比對同一頁在沒有提供者及合併空白 `ThemeSeeds` 時的全部原始像素，即使未要求輸出影像也會執行。

未設定任何種子時仍不覆寫資源，預設 token 顏色維持不變。

### 中性色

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

`NfcBorderBrush` 是可辨識的輸入邊界；soft、muted 與 divider 只作裝飾。停用控制項與捲軸拇指共用 disabled 色，拇指滑入採 muted 色。

### 語意色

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

遮罩上不直接放資訊文字；對話框使用不透明表面。相容的 success emphasis、warning muted、caution 與 critical 名稱都保留。

### 工具主色

Core 預設採 NFC 值。一個主色以七個 `NfcAccent*` 鍵表達；工具在應用程式資源範圍的 Light／Dark 字典設定下表全部七個鍵。採用分為兩步（擁有者 2026-10-07 決定）：

1. 套件 PR：工具把 Core 套件釘到新版本，畫面不變。
2. 外觀 PR，經擁有者核准：工具載入 `ThemeTokens`、`ButtonStyles` 與 `ScrollStyles`，只設定主色的七個 `NfcAccent*` 鍵，把按鈕改用 Core 角色，並刪除功能相同的本地樣式。高度、圓角與焦點框也在同一個 PR 改變。PR 附 Light 與 Dark 的前後對照影像。

覆寫無法還原工具的舊外觀。部分 Core 值是固定的，例如 14 px 捲軸寬度與 14,0 按鈕內距。也有多個狀態共用一個鍵，例如主色按鈕的底色與邊框。

不得局部覆寫基本控制項樣式。需要變體時由 Core 增加角色。焦點色不跟隨主色。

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

填色按鈕（見[保留原配色的按鈕](#保留原配色的按鈕)）與啟用的實心選取使用 `Nvt.Button.PrimaryLabelBrush`：Light 為 `#FFFFFF`，Dark 為 `#0B1220`。工具保留 Core 標籤角色，只覆寫七個主色鍵。

### core-v0.9.7 的選取主色

選取配色以原有強度跟隨應用程式主色，預設 NFC 外觀幾乎不變。
工具只需設定上述七個應用程式主色鍵，清單、分頁、柔和切換、選項列、實心切換、
開關軌道、勾選指示、進度與 splitter 預覽即會跟隨工具主色。
既有公開 token（例如 `Nvt.List.SelectedLabelBrush`）仍是 SolidColorBrush，會跟隨覆寫；
Core 樣式載入 `Application.Styles` 全域範圍及應用程式切換主題時亦相同。

| 角色 | 色票來源 | NFC Light | NFC Dark |
| --- | --- | --- | --- |
| 選取淡色底 | `NfcSurfaceBrush` → `NfcAccentBrush`, 18% / 22% | `#D5E1FB` | `#223755` |
| 選取滑入底 | `NfcSurfaceBrush` → `NfcAccentBrush`, 12% / 19% | `#E3EBFC` | `#20334F` |
| 選取按下底 | `NfcSurfaceBrush` → `NfcAccentBrush`, 15% / 25% | `#DCE6FC` | `#243B5C` |
| 選取文字與標記 | `NfcAccentStrongBrush` → `NfcTextStrongBrush`, 22% / 45% | `#113D9D` | `#BEDAFB` |
| 實心選取底 | `NfcAccentBrush` | `#1557E9` | `#5FA5FA` |
| 實心滑入底 | `NfcAccentStrongBrush` | `#1148BE` | `#8FBFFB` |
| 實心按下底 | `NfcAccentStrongBrush` → `NfcTextStrongBrush`, 20% | `#113EA0` | `#A4CBFB` |
| 實心標籤／符號／已勾選旋鈕 | `Nvt.Button.PrimaryLabelBrush` | `#FFFFFF` | `#0B1220` |
| 選取透明靜止底 | 滑入色，alpha 為零 | `#00E3EBFC` | `#0020334F` |

內部 `AccentBrush` adapter 混合筆刷型別的 `From` 與 `To`，兩者均透過 `DynamicResource` 綁定。
各 ARGB 色彩通道依 `From + Amount * (To - From)` 計算，四捨五入至最接近整數，恰為半數時取偶數。
adapter 的這段計算來自 [Theming](Theming.zh-TW.md) 的 `ColorMix.Blend`。
只設定 `From` 時轉送該筆刷的顏色與 opacity；`Transparent` 將結果的 alpha 設為零。
List、Tab、Form 與 Soft token 保留指向已調整 `Nvt.Controls.*` 筆刷物件的 `StaticResource` 別名。
Dark 實心選取由深藍底白色標籤改為應用程式主色底與深色標籤（`#0B1220`）。
Danger、停用、焦點、中性疊色與未勾選旋鈕維持原色。
Choice 標籤保留原有文字色。文字 class 保留中性角色，僅啟用、已勾選且不帶 `danger` 的
`toggleSegment`、`toggleTab`、`toggleIcon` 內文字跟隨實心控制項前景。
沒有文字 class 的文字保留繼承或宿主設定的顏色。

要換主色時，請替換主色 resource。直接修改已在 resources 內筆刷的 `Color`，衍生的選取筆刷不會更新。
衍生筆刷支援併入應用程式 resources 的 token。用 XAML 把 token 併入單一視窗，再切換子樹的主題變體，不在支援範圍。

### 中性深色色票（應用程式自行開啟）

應用程式可以把深藍色的 Dark 色票換成中性黑色票。兩種值的 Light 都相同。

```csharp
ThemeDarkPalettes.SetDarkPalette(Application.Current!.Resources, ThemeDarkPalette.Neutral);
```

- 預設值是 `ThemeDarkPalette.Navy`。沒有呼叫時，所有 resource 與控制項外觀不變。
- 在直接併入 `ThemeTokens.axaml` 的那一層 resources 上呼叫，用 XAML 或程式併入都可以。中性字典緊接在併入的字典之後，應用程式較晚併入的字典仍然優先。Core 用 `Nvt.Controls.PaletteMode` 找出它。找不到時，中性字典放在最後。
- 在 Dark 主題下切換 `Navy` 與 `Neutral` 時，已開啟的工具提示會同步更新背景、邊框與文字顏色。應用程式覆寫的筆刷仍然優先。
- 主色鍵仍由應用程式決定。選取列與 rail 的淡色底跟隨主色。選取分頁、分段與切換鈕的灰色底不跟隨。
- `ThemeSeeds` 由深藍色票推導顏色，且它的鍵優先於本色票。兩者不要併用。

| Token | 中性 Dark |
| --- | --- |
| `NfcAppBackgroundBrush` | `#0B0C10` |
| `NfcSurfaceBrush` | `#111318` |
| `NfcSurfaceSubtleBrush` | `#16181E` |
| `NfcSelectionSurfaceBrush` | `#282B34` |
| `NfcSecondaryActionPressedBrush` | `#2C2F38` |
| `NfcBorderBrush` | `#787A82` |
| `NfcBorderSoftBrush` | `#2E3038` |
| `NfcBorderMutedBrush`、`NfcDividerBrush` | `#17FFFFFF` |
| `NfcTextStrongBrush` | `#F5F3EE` |
| `NfcTextBrush` | `#ECEAE4` |
| `NfcTextSecondaryBrush` | `#B2B4BD` |
| `NfcTextMutedBrush` | `#A3A5AD` |
| `NfcTextDisabledBrush` | `#7B7D85` |
| `Nvt.Interaction.RestBrush`／`HoverBrush`／`PressedBrush` | `#00FFFFFF`／`#1AFFFFFF`／`#2EFFFFFF` |
| `Nvt.Interaction.HoverFillBrush` | `#2A2D35` |
| `Nvt.Interaction.PressedFillBrush`、`Nvt.Form.PressedFillBrush` | `#33363F` |
| `Nvt.Input.Inline.FillBrush`、`DisabledFillBrush` | `#1E2028` |
| `Nvt.Input.Inline.HoverFillBrush` | `#2A2D35` |
| `Nvt.Toggle.SegmentRestBrush` | `#00242529` |
| `Nvt.Tab.SelectedFillBrush`、`SelectedHoverFillBrush`、`SelectedPressedFillBrush` | `#45464A` |
| `Nvt.Tab.SelectedTextBrush` | `NfcTextStrongBrush` |
| `NfcModalScrimBrush` | `#B30B0C10` |
| `Nvt.Button.PrimaryLabelBrush` | `#0B0C10` |

語意色與深藍色票相同。

選取樣式與深藍色票的差異如下。選取項目的亮度一定高於滑鼠停留的未選取項目，面積與最亮的線條都是如此。

| 角色 | 中性 Dark |
| --- | --- |
| 選取的分頁、`toggleTab` 與分段格 | `Nvt.Tab.SelectedFillBrush` `#45464A`，靜止、滑入、按下都相同。再點一次不會改變，所以沒有回饋。 |
| 再點一次會關閉的已選取切換鈕：`actionGhost`、chip、neutral、primary 與圖示切換鈕，`toggleIcon`、`toggleSoft`，`active` 的 chip 與 flat 按鈕。不含 `marked` 的 flat 與 rail 切換鈕 | `#45464A`。滑入是 `Nvt.Controls.ToggledPointerOverFillBrush` `#505156`。按下是 `Nvt.Controls.ToggledPressedFillBrush` `#5A5B60`。原有的主色框保留。 |
| 上述底色上的標籤 | `NfcTextStrongBrush`，選取且帶 `ButtonTone.Danger` 的切換鈕也一樣。`actionDanger` 角色與 `danger` class 保留自己的顏色。 |
| 選取且非 `flat` 的 `actionGhost` 切換鈕 | 邊框改為底色。 |
| 未選取且非 `flat` 的 `actionGhost` 切換鈕 | 沒有外框。Default、Accent 與 Neutral 色調的滑入、按下是半透明的 `Nvt.Interaction.HoverBrush` 與 `PressedBrush`。 |
| 未選取的 chip、neutral、圖示或 primary 切換鈕 | Default、Accent 與 Neutral 色調的滑入、按下是 `Nvt.Interaction.HoverFillBrush` 與 `PressedFillBrush`。色調邊框保留。 |
| 分段控制項 | 軌道是 `Nvt.Controls.SegmentTrackBrush` `#242529`。未選取格滑入是 `Nvt.Controls.SegmentHoverFillBrush` `#35363A`，按下是 `#45464A`。 |
| 選取的 `actionDanger` 切換鈕 | `Nvt.Button.Danger.PressedFillBrush`。按下時外框變亮。 |
| `marked` 分頁 | `#45464A`，並保留標記 |
| `marked` 列、rail 項目與 flat 切換鈕，以及選取的清單列、下拉列與勾選列 | 主色淡底，不是 `#45464A`：`NfcSurfaceBrush` → `NfcAccentBrush`，靜止／滑入／按下 28%／26%／30%。底色有上限，弱化文字維持 4.6:1／4.7:1／4.5:1。 |
| 核取方塊與單選鈕 | 未勾選的指示器滑入時維持靜止邊框。 |

灰色底不跟隨主色。應用程式覆寫 `Nvt.Toggle.Selected*` 或 `Nvt.Toggle.SoftChecked*`，在本色票不會改變這些底色。

不看顏色時，選取項目仍有這些線索：分頁的指示條，`toggleTab`、分段與 `toggleIcon` 的 SemiBold 標籤，`toggleSoft` 的外框。ghost 與 flat 切換鈕只靠底色亮度區分。

在 `#111318`、`#16181E`、`#0B0C10`、`#0A0A0A` 上，靜止、滑入、選取的亮度依序上升。每一階至少 1.25:1：

| 控制項 | 靜止 | 未選取滑入 | 選取 | 靜止到滑入 | 滑入到選取 |
| --- | --- | --- | --- | --- | --- |
| 分頁、`toggleTab`、ghost 與 soft 切換鈕 | 表面色 | `#232323` 到 `#2E3035`（10% 白） | `#45464A` | 1.26 到 1.34 | 1.40 到 1.67 |
| chip 與 neutral 切換鈕 | 表面色 | `#2A2D35` | `#45464A` | 1.29 到 1.44 | 1.46 |
| `toggleIcon` | `#16181E` | `#2A2D35` | `#45464A` | 1.29 | 1.46 |
| 分段格 | `#242529` | `#35363A` | `#45464A` | 1.27 | 1.28 |

`NfcTextStrongBrush` 在 `#45464A` 上是 8.50:1，在 `#505156` 上是 7.14:1，在 `#5A5B60` 上是 6.11:1。焦點框在 `#45464A` 上維持 3.59:1。

按鈕另有兩項差異：

- 靜止的無框圖示按鈕（預設色調的 `actionIconButton actionGhost`），這裡的圖示是 `NfcTextSecondaryBrush`，其他情況是 `NfcAccentBrush`。
- 按下的實心主要按鈕（`floating` 或 `actionGhost flat`）使用 `Nvt.Button.PrimaryPressedFillBrush`：`NfcAccentBrush` 往 `NfcAppBackgroundBrush` 混 15%。標籤維持 4.5:1。它的主色鍵請設在應用程式層。

切換開關、選單勾選記號與主控台搜尋旗標用位置或形狀表示狀態，不靠亮度。

樣式讀取 `Nvt.Controls.PaletteMode`。預設是 `Default`，本色票是 `Neutral`。套用樣式的控制項帶著這個值，值為 `Default` 時，比對 `Neutral` 的規則不改變任何外觀。

各應用程式主色（`NfcAccentBrush`）的最低對比：

| 組合 | `#5FA5FA`（NFC） | `#53A6FF`（NFH） | `#82B11A`（NFU） | `#F2EFE6`（接近白色） | 下限 |
| --- | --- | --- | --- | --- | --- |
| 選取淡色底上的選取文字 | 7.43 | 7.45 | 7.45 | 10.42 | 4.5 |
| 選取淡色底上的弱化文字 | 4.50 | 4.51 | 4.54 | 4.50 | 4.5 |
| `#45464A` 上的分頁指示條 | 3.70 | 3.71 | 3.70 | 8.20 | 3 |

中性表面上的最低對比：次要文字 6.47、弱化文字 5.44、停用文字 3.26、輸入框邊界 3.12。停用文字在 `NfcSurfaceBrush` 上是 4.53。

接近白色的主色也需要深色的主色表面。`NfcAccentSurfaceBrush` `#2C2D31` 與 `NfcAccentSurfaceSubtleBrush` `#1F2024` 符合下限。`#3E3F43` 使弱化文字只有 4.28:1，輸入框邊界只有 2.46:1。

## 尺寸與圓角

| 項目 | Token／值 |
|---|---|
| Control height / 控制項高度 | `NfcControlHeight` = 32 |
| Compact corners / 緊湊圓角 | `NfcCompactCornerRadius` = 6 |
| Surface corners / 表面圓角 | `NfcSurfaceCornerRadius` = 8 |
| Button and chip corners / 按鈕與膠囊圓角 | `NfcPillCornerRadius` = 999。Toned icon buttons / 色調圖示按鈕：`NfcCompactCornerRadius` = 6 |
| Text padding / 文字內距 | 14 horizontal / 水平, 0 vertical / 垂直 |
| Icon button / 圖示按鈕 | 32 × 32, padding / 內距 0. `small`: `Nvt.Button.SmallIconSize` = 26 |
| Button border / 按鈕邊界 | `Nvt.Button.BorderThickness` = Thickness 1 |
| Primary pressed frame (selected, or keeping its colours) / 主要按鈕按下邊界（已選取或保留原色） | `Nvt.Button.PrimaryPressedBorderThickness` = Thickness 2 |
| Marked flat ghost border / 標記平面按鈕邊界 | `Nvt.Button.MarkedBorderThickness` = Thickness 2 |
| Status chip border / 狀態膠囊邊界 | `Nvt.ChipStatus.BorderThickness` = Thickness 1 |
| Single-line field guidance / 單行欄位原則 | 32, padding / 內距 `12,0`, Pill / Square radius / 圓角 `999` / `6` |
| Spacing / 間距 | `NfcSpace2/4/8/12/16/24`; `NfcFieldSpacing` = 4 |

以上皆為邏輯像素，不再額外乘 DPI。按鈕內容置中、單行、字元省略並裁切；圖示角色繼承所組合色彩角色。焦點需容器預留 4 px；相鄰控制項建議間隔 8 px。接合邊為零圓角；多行編輯器與資料視覺不套用 32 px。字型與字型 fallback 不變。`FormStyles.axaml` 提供共用輸入控制項樣式。

按鈕與狀態膠囊的外框線寬 token 在 `ThemeTokens.axaml`，soft toggle 的外框線寬 token 在 `ToggleTokens.axaml`。
六個都是經 `DynamicResource` 讀取的 `Thickness` 資源。應用程式或視窗資源可以覆寫，控制項顯示前後都可以。
預設值讓兩種主題與兩種外形維持原有外框。已勾選的 soft toggle 在指標停留時使用 pointer-over 線寬，指標離開後回到已勾選線寬。
沒有 `marked` 的 `flat` 按鈕維持 0 線寬。

`ThemeTokens.axaml` 也放面板與 number scrubber 的框線寬度：`Nvt.Panel.BorderThickness`、`Nvt.Panel.DividerThickness`、`Nvt.NumberScrubber.BorderThickness` 與 `Nvt.NumberScrubber.SpinBorderThickness`。預設值見 [Panels](Panels.zh-TW.md) 與 [Inputs](Inputs.zh-TW.md)。

## 按鈕角色與狀態

公開 class 為 `actionPrimary`、`actionNeutral`、`actionDanger`、`actionGhost`、`actionIconButton`、`chipAction` 與 `Border.chipStatus`。`flat` 是 `actionGhost` 的修飾 class。`small`、`backed`、`floating` 是下文說明的修飾 class。互動角色同時支援 `Button`／`ToggleButton`。單一角色即完整外觀。舊版面 class `actionTextButton`、`actionChip`、`actionButton` 不是公開角色。沒有全域 Button／ToggleButton 規則，所以未指定角色的控制項不受此檔影響。

### 色調狀態

啟用且未選取的按鈕使用三種色調之一：Accent、Danger 或 Neutral。靜止時看不到底色與邊框。已勾選的 toggle 或帶 `chipAction active` 的按鈕算選取。未設定 `ButtonTone.Tone` 時，由 class 決定色調。帶 `actionPrimary`、`actionNeutral` 或 `actionDanger` 的 chip 依該角色：

| Class | 色調 | 靜止文字與圖示 |
|---|---|---|
| `actionPrimary` | Accent | `NfcAccentBrush` |
| `actionNeutral` | Neutral | `NfcTextBrush` |
| `actionDanger` | Danger | `NfcDangerTextBrush` |
| 不含 `flat` 與 `chipAction` 的 `actionGhost`，與 `actionPrimary`、`actionNeutral` 或 `actionDanger` 組合時亦同 | Neutral | `NfcTextSecondaryBrush` |
| 不含 `actionPrimary`、`actionNeutral`、`actionDanger` 的 `chipAction` | Neutral | `NfcTextBrush` |
| 不含 `actionDanger` 的 `actionIconButton`，與 `actionPrimary`、`actionNeutral` 或 `actionGhost` 組合時亦同 | Accent | `NfcAccentBrush` |
| `actionIconButton actionDanger` | Danger | `NfcDangerTextBrush` |

下表的 `<Tone>` 是 `Accent`、`Danger` 或 `Neutral`。

| 狀態 | 底色 | 邊界 | 文字與圖示 |
|---|---|---|---|
| rest | `Nvt.Button.<Tone>.RestBrush`（看不見） | `Nvt.Button.<Tone>.RestBrush`（看不見） | 上表的靜止顏色 |
| hover | `Nvt.Button.<Tone>.HoverFillBrush` | `Nvt.Button.<Tone>.HoverBorderBrush` | Accent：`NfcAccentStrongBrush`。Danger：`NfcDangerTextStrongBrush`。Neutral：`NfcTextBrush` |
| flyout 開啟 | 同 hover | 同 hover | 同 hover |
| pressed | `Nvt.Button.<Tone>.PressedFillBrush` | `Nvt.Button.<Tone>.PressedBorderBrush` | 同 hover |
| disabled（未選取） | `Transparent` | `Transparent` | `NfcTextDisabledBrush` |

文字按鈕與 chip 保留膠囊圓角。套用色調的 `actionIconButton` 使用 `NfcCompactCornerRadius`（6）。所有狀態的邊界都是 1 DIP，opacity 都是 1。

### 色調覆寫與修飾 class

附加屬性 `ButtonTone.Tone` 覆寫單一 `Button` 或 `ToggleButton` 的色調。型別是 `ButtonToneKind`：`Default`、`Accent`、`Danger` 或 `Neutral`。`Default` 讓 class 決定。程式碼使用 `ButtonTone.GetTone` 與 `ButtonTone.SetTone`。樣式可以用這個屬性做 selector。

明確指定的色調只改變啟用且未選取的色調按鈕。不含 `chipAction` 的文字 `actionGhost` 指定 Neutral 時，靜止文字仍是 `NfcTextSecondaryBrush`。這個屬性不改變停用顏色、選取顏色，也不改變[保留原配色的按鈕](#保留原配色的按鈕)。它可能改變[焦點框](#焦點框)。

| 修飾 class | 適用對象 | 效果 |
|---|---|---|
| `small` | 套用色調的 `actionIconButton` | 寬、高與最小尺寸改為 `Nvt.Button.SmallIconSize`（26） |
| `backed` | 啟用、未選取且套用色調的 `actionIconButton` | 靜止底色改為 `NfcSurfaceBrush`。hover、flyout 開啟與 pressed 使用色調底色。靜止邊界仍看不見 |
| `floating` | 帶角色 class 的按鈕 | 按鈕保留加入色調狀態前的配色，primary 角色維持填色。它同時忽略 `small`、`backed`、色調顏色與圖示按鈕的緊湊圓角 |

```xml
<!-- xmlns:theme="using:Nvt.Core.Avalonia.Theme" -->
<Button Classes="actionIconButton small backed" theme:ButtonTone.Tone="Neutral" />
<Button Classes="actionPrimary floating" />
<Style Selector="Button[(theme|ButtonTone.Tone)=Danger]" />
```

### 衍生色調 token

`ButtonToneTokens.axaml` 定義 15 個 brush，由 `ThemeTokens.axaml` 合併。每個 brush 從 `NfcSurfaceBrush` 依表列比例混向目標色。每個 `RestBrush` 是同色調滑入底色的 alpha 0 版本，所以滑入淡入時色相不變。Accent 的 brush 跟隨應用程式主色。[替換主色資源](#core-v097-的選取主色)的規則同樣適用。

| Token | 混色目標 | Light | Dark |
|---|---|---|---|
| `Nvt.Button.Accent.RestBrush` | `NfcAccentBrush` | 20%，alpha 0 | 21%，alpha 0 |
| `Nvt.Button.Accent.HoverFillBrush` | `NfcAccentBrush` | 20% | 21% |
| `Nvt.Button.Accent.HoverBorderBrush` | `NfcAccentBrush` | 45% | 55% |
| `Nvt.Button.Accent.PressedFillBrush` | `NfcAccentBrush` | 26% | 28% |
| `Nvt.Button.Accent.PressedBorderBrush` | `NfcAccentBrush` | 60% | 70% |
| `Nvt.Button.Danger.RestBrush` | `NfcDangerTextBrush` | 16%，alpha 0 | 18%，alpha 0 |
| `Nvt.Button.Danger.HoverFillBrush` | `NfcDangerTextBrush` | 16% | 18% |
| `Nvt.Button.Danger.HoverBorderBrush` | `NfcDangerTextBrush` | 45% | 55% |
| `Nvt.Button.Danger.PressedFillBrush` | `NfcDangerTextBrush` | 26% | 28% |
| `Nvt.Button.Danger.PressedBorderBrush` | `NfcDangerTextBrush` | 60% | 70% |
| `Nvt.Button.Neutral.RestBrush` | `NfcTextBrush` | 16%，alpha 0 | 18%，alpha 0 |
| `Nvt.Button.Neutral.HoverFillBrush` | `NfcTextBrush` | 16% | 18% |
| `Nvt.Button.Neutral.HoverBorderBrush` | `NfcTextBrush` | 45% | 55% |
| `Nvt.Button.Neutral.PressedFillBrush` | `NfcTextBrush` | 26% | 28% |
| `Nvt.Button.Neutral.PressedBorderBrush` | `NfcTextBrush` | 60% | 70% |

### 保留原配色的按鈕

下列按鈕不套用色調狀態：

- `actionGhost.flat`，包含 `rail` 與 `marked`。
- 角色與 `toggleSegment`、`toggleTab` 或 `toggleIcon` 組合的按鈕，含 `actionIconButton` 組合。
- 帶 `floating` class 的按鈕。
- 已勾選的 toggle 與 `chipAction.active`，不論啟用或停用，含 `actionIconButton` 組合。它們保留下文的選取與停用外觀。
- Console 的層級開關。它們使用 `toggleSoft`。
- Console 搜尋旗標（只顯示符合項目），不論是否勾選。它保留所屬角色原本的外觀與圓角。勾選時的顏色與未勾選時的淡色圖示由 Console 樣式設定。

保留原配色的按鈕由色彩角色決定下列狀態。沒有色彩角色的 `chipAction` 或 `actionIconButton` 使用 neutral 列。若在按鈕樣式之後載入 `ToggleStyles.axaml`，toggle 角色另外依該檔呈現。

| 角色 | 狀態 | 底色 | 邊界 | 文字 |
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
| `actionGhost.flat` 以外全部 | disabled | `NfcSurfaceSubtleBrush` | `NfcBorderMutedBrush` | `NfcTextDisabledBrush` |
| `actionGhost.flat` | rest / hover / pressed | 同 `actionGhost` | `Transparent` | 同 `actionGhost` |
| `actionGhost.flat` | disabled | `Transparent` | `Transparent` | `NfcTextDisabledBrush` |
| `actionGhost.flat` | active / checked | `NfcAccentSurfaceBrush` | `Transparent` | `NfcAccentStrongBrush` |
| `actionGhost.flat` | active_hover / checked_hover | `NfcSelectionSurfaceBrush` | `Transparent` | `NfcAccentStrongBrush` |
| `actionGhost.flat` | active_pressed / checked_pressed | `Nvt.Interaction.PressedFillBrush` | `Transparent` | `NfcAccentStrongBrush` |
| `chipStatus` | rest / disabled | `NfcSurfaceSubtleBrush` | `NfcBorderMutedBrush` | `NfcTextSecondaryBrush` |
| `chipStatus.warning` | rest / disabled | `NfcWarningSurfaceBrush` | `NfcWarningBorderBrush` | `NfcWarningTextBrush` |
| `chipStatus.danger` | rest / disabled | `NfcDangerSurfaceBrush` | `NfcDangerBorderBrush` | `NfcDangerTextBrush` |
| `chipStatus.success` | rest / disabled | `NfcSuccessSurfaceBrush` | `NfcSuccessBorderBrush` | `NfcSuccessTextBrush` |

### 選取與停用的按鈕

| 選取的控制項 | 狀態 | 底色 | 邊界 | 文字 |
|---|---|---|---|---|
| 不含 `actionDanger` 的已勾選 toggle，以及 `chipAction.active` | selected | `NfcAccentSurfaceBrush` | `NfcAccentBorderBrush` | `NfcAccentStrongBrush` |
| 同上 | selected_hover | `NfcAccentSurfaceSubtleBrush` | `NfcAccentBorderStrongBrush` | `NfcAccentStrongBrush` |
| 同上 | selected_pressed | `Nvt.Interaction.PressedFillBrush` | `NfcAccentBorderStrongBrush` | `NfcAccentStrongBrush` |
| 已勾選的 `actionDanger` toggle | checked / checked_hover | `NfcDangerSurfaceMutedBrush` | `NfcDangerBorderStrongBrush` | `NfcDangerTextStrongBrush` |
| 已勾選的 `actionDanger` toggle | checked_pressed | `NfcCriticalSurfaceBrush` | `NfcCriticalBorderBrush` | `NfcDangerTextStrongBrush` |

此表適用於 `actionGhost.flat` 與 toggle 角色以外的按鈕。一般 Button 沒有 checked。`chipStatus` 的 warning／danger／success 使用上表語意底色、文字與邊界。status 沒有互動、選取或焦點狀態，停用時仍保留資訊顏色與 opacity 1。

未加 `marked` 時，`actionGhost.flat` 是矩形（圓角 0），任何狀態都沒有邊框（`BorderThickness` 0，所以自動寬度的 flat 比膠囊窄 2 DIP），選取時只顯示主色底色與文字。使用 `Button.actionGhost.flat.active` 或 `ToggleButton.actionGhost.flat:checked`。鍵盤焦點框保留，圓角為控制項圓角加 4（圓角 0 時為 4 DIP）。並排的 flat 項目請留至少 4 DIP 間距，焦點框才不會重疊。有邊框的 `actionGhost:checked` 膠囊保留原配色。

停用優先於滑入、按下、checked 與 active。未選取的色調按鈕停用時沒有底色與邊框。`actionGhost.flat` 同樣維持 `Transparent`。已勾選的 toggle、`chipAction.active` 與其他保留原配色的按鈕使用 `NfcSurfaceSubtleBrush` 與 `NfcBorderMutedBrush`。全部使用 `NfcTextDisabledBrush` 與 opacity 1，所以沒有雙重淡化。toggle 角色依 `ToggleStyles.axaml` 呈現。

背景、邊界、文字轉場為 120 ms。按下時關閉轉場。`actionPrimary` 按下的內側 2 px 邊線只出現在選取的按鈕與保留原配色的按鈕。它由不占版面的覆蓋層繪製。套用色調且未選取的按鈕不畫這條線。焦點立即顯示。控制項或任何祖先加 `.reducedMotion` 會關閉轉場。

### 預設按鈕

帶 `IsDefault="True"` 且角色為 `actionPrimary`、`actionNeutral`、`actionDanger`、`actionGhost` 或 `chipAction` 的 `Button`，文字為 SemiBold。色調狀態不會替它加上填色。

`ConfirmDialog` 與 `WarningDialog` 會設定預設按鈕：

- `WarningDialog` 以 OK 為預設。
- `ConfirmDialog` 一開始以 Confirm 為預設。
- 選用屬性 `ConfirmDialog.DefaultButton` 接受 `ConfirmDialogButton.Confirm` 或 `ConfirmDialogButton.Cancel`。選定的按鈕成為預設，並移到最右邊。未定義的值會擲出 `ArgumentOutOfRangeException`。
- `emphasizeCancel` 不改變預設按鈕。

除非另一個按鈕有鍵盤焦點，否則 Enter 執行預設按鈕。破壞性的確認視窗請把 `DefaultButton` 設為 `ConfirmDialogButton.Cancel`。詳見 [Dialogs](Dialogs.zh-TW.md)。

### 色調對比

`ButtonToneTests` 在 `NfcSurfaceBrush` 與 `NfcSurfaceSubtleBrush` 上強制下表下限，涵蓋兩個主題與 Core 預設、NFC、NFH、NFU 主色。最小值兩欄是依 token 值對 NFC、NFH、NFU 主色計算的結果，沒有測試固定這些數字。停用列的下限來自 `PaletteContrastTests`。

| 量測 | 測試下限 | 計算最小值 Light | 計算最小值 Dark |
|---|---|---:|---:|
| 滑入底色／表面 | 1.25:1 | 1.259:1 | 1.263:1 |
| 按下底色／表面 | 強於滑入 | 1.389:1 | 1.467:1 |
| Accent、Danger、Neutral 靜止文字／表面 | 4.5:1 | 5.564:1 | 6.182:1 |
| ghost 靜止文字／表面 | 4.5:1 | 7.243:1 | 10.600:1 |
| 滑入文字／滑入底色 | 4.5:1 | 5.722:1 | 6.413:1 |
| 按下文字／按下底色 | 4.5:1 | 5.188:1 | 5.540:1 |
| 滑入邊界／表面 | 無 | 1.898:1 | 2.622:1 |
| 按下邊界／表面 | 無 | 2.481:1 | 3.569:1 |
| 停用文字／表面 | 3:1 | 4.358:1 | 4.599:1 |

`ButtonToneTests` 另外以相同的 4.5:1 下限，量測 `actionPrimary`、`actionNeutral`、`actionDanger`、`actionGhost`、`chipAction` 搭配每個 `ButtonToneKind` 與兩種控制項類型時的靜止、滑入與按下文字。

### 宿主改用色調狀態

- 既有的浮動按鈕若使用這些角色，請加上 `floating`。否則靜止時沒有底色。
- `actionIconButton` 搭配 `actionNeutral` 或 `actionGhost` 時，現在使用 Accent 色調。需要維持中性時設定 `ButtonTone.Tone="Neutral"`。
- 破壞性的確認視窗請以 Cancel 為預設。

### Rail 項目

在 `Button` 或 `ToggleButton` 使用 `Classes="actionGhost flat rail"`；需要選取框時再加 `marked`。
項目寬 56 DIP、至少高 52 DIP，內距 4 DIP，內容置中。
傳入垂直 `StackPanel`，內含會繼承前景色的圖示（例如 `PathIcon`）與 `TextBlock` 短標籤。角色提供 4 DIP 間距、11 字級與單行省略號。圖示與標籤不要固定前景色。
flat、marked 的狀態、應用程式主色、鍵盤焦點與 `reducedMotion` 均沿用既有行為；兩種形狀下 flat 都保持矩形。
已選取的 marked rail 項目在按下時使用 `Nvt.Interaction.PressedFillBrush`，取代半透明按下色層。使用 NFC、NFH、NFU 色票時，強調色標籤在應用程式、一般與 subtle 底色上都保有 4.5:1 對比，Dark 也適用。框線與文字仍跟隨應用程式主色。
rail 容器、收合與導覽由應用程式負責，四周須留出外側焦點框的空間。

### 標記式選取

`marked` 是選擇性啟用的修飾 class，供導覽與快速切換使用，目標版本為 `core-v0.9.7`。預設行為不變。
按鈕使用 `Button.actionGhost.flat.marked.active` 或 `ToggleButton.actionGhost.flat.marked:checked`。
清單使用 `ListBox.marked > ListBoxItem`（只含自己的列，不含巢狀清單的列）、`ListBoxItem.marked` 或 `ComboBoxItem.marked`。
頁籤使用 `TabControl.marked > TabItem`（只含自己的分頁，不含巢狀控制項的分頁） 或 `TabItem.marked`。

按鈕顯示 2 px 的 `NfcAccentBrush` 邊框。未選取時以透明邊框預留相同的 2 px，選取不會移動內容。
清單沿用既有指示條，顏色為 `NfcAccentStrongBrush`。頁籤沿用既有指示條，顏色為 `NfcAccentBrush`。
選取文字使用 `NfcAccentStrongBrush`。主色均直接以 `DynamicResource` 參照，應用程式覆寫七個主色鍵時，既有控制項會隨之更新。
可見標記讓灰階下的選取與滑入仍可區分。鍵盤焦點保留既有焦點框。

| 狀態 | 背景 | 文字與標記 |
| --- | --- | --- |
| 靜止 | 透明。 | 使用既有靜止文字色。隱藏標記。 |
| 滑入 | 顯示中性的 `Nvt.Interaction.HoverBrush` 疊色。 | 使用既有滑入文字色。隱藏標記。 |
| 按下 | 顯示較強的中性 `Nvt.Interaction.PressedBrush` 疊色。 | 使用既有按下文字色。隱藏標記。 |
| 選取 | 透明。 | 使用強主色文字。顯示標記。 |
| 選取且滑入 | 只顯示中性滑入疊色。 | 保留選取文字與標記。 |
| 選取且按下 | 只顯示中性按下疊色。 | 保留選取文字與標記。 |
| 停用 | 透明。 | 使用 `NfcTextDisabledBrush`。隱藏標記。 |
| 選取且停用 | 透明。 | 文字與標記均使用 `NfcTextDisabledBrush`。 |

按下優先於滑入。停用優先於兩者，選取時亦同。
按鈕的 flyout 開啟時保留 hover 淡疊色；已選取的按鈕同時保留記號。
`MarkedSelectionTests` 涵蓋兩個主題的七種 selector 入口與狀態表、按鈕版面穩定性、外側鍵盤焦點框、應用程式執行期主色覆寫，以及 NFC、NFH、NFU 在合成靜止、滑入與按下表面後的標記對比。
按鈕 XML 契約 baseline 只新增 `marked` 規則。既有規則、範本、token 鍵與 C# API 均不變。

### 焦點框

| Token | Light | Dark |
|---|---|---|
| `Nvt.Focus.RingBrush` | `#1F6FD1` | `#4DA3FF` |
| `Nvt.Focus.DangerRingBrush` | `#C62828` | `#FF6B6B` |

`Nvt.Focus.RingThickness` 為 Thickness 2，三個焦點 token 全在 `ThemeTokens.axaml`。每個互動角色預設 `FocusAdorner=null`，取消預設矩形。只有 `:focus-visible` 顯示 Border adorner。Tab 等鍵盤導覽會顯示，指標焦點不顯示。[揭露焦點](Focus.zh-TW.md)移轉的焦點不顯示焦點框。`Margin=-4` 形成 2 px 線與 2 px 外側間隙，並設定 `IsHitTestVisible=False`、`AdornerLayer.IsClipEnabled=False`。圓角隨控制項動態變化：膠囊保留 999，矩形每個角加 4，所以色調圖示按鈕是 10。樣式資源 `Nvt.Focus.RingRadiusConverter` 計算焦點框圓角。焦點在靜止、滑入、checked、active 均不改底色、邊界或文字。

下列情況使用紅色焦點框（`Nvt.Focus.DangerRingBrush`）。其他情況使用藍框。

- 未設定 `ButtonTone.Tone` 的 `actionDanger`。chip 還必須實際使用 Danger 色調。
- `actionDanger` 搭配 `actionIconButton`、`floating`、`actionGhost.flat` 或 toggle 角色，不論色調。chip 不適用本項。
- 任何套用色調狀態的按鈕設定 `ButtonTone.Tone="Danger"`，文字與圖示按鈕都算。

因此套用色調的 `actionDanger` 文字按鈕或 chip 設為 Accent 或 Neutral 時是藍框。已選取的 chip 保留藍框。

## 相較 core-v0.1.0 的重大變更

Core 0.2.0 引入共用色票與按鈕角色；本節為其版本發布說明。下列 class、selector 與資源曾隨 `core-v0.1.0` 發布，現在移除或取代，不提供相容別名。

| 0.1.0 移除或取代的項目 | 0.2.0 替代方式 |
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
| `Button.inlineEdit` | `actionIconButton` 加 `actionGhost` |
| `Button.summaryChip` | `chipAction` |
| `Button.closeButton` | Core 無替代項；須由工具定義 |
| `Button.fileRevealAction` | Core 無替代項；須由工具定義 |
| `Button.railAction`（含 `.reducedMotion`） | 共用項目版面可改用 `actionGhost flat rail`，rail 行為留在工具內。`.reducedMotion` 仍適用於所有共用角色 |
| `Button.primaryRailAction` | Core 無替代項；須由工具定義 |
| `railActionIcon`, `railActionLabel`, `railActionIconSlot` | Core 無替代項；須由工具定義 |
| 資源 `NfcSemanticButtonTheme` (ControlTheme) | 無替代資源；改用共用角色 class |
| 全域 `Button` rule (theme and null `FocusAdorner`) | 已移除；加上角色 class。未指定角色的按鈕回到 Fluent，包含 Fluent 焦點視覺 |
| 對話框 class `confirmDialogActionButton` (`DialogsStyles.axaml`) | `actionNeutral` 或 `actionPrimary` |
| `Button.danger Path.confirmDialogDangerIcon` selector | `Button.actionDanger Path.confirmDialogDangerIcon` |
| 面板標頭專用範本、`PART_ContentPresenter`、12,10 內距、10,10,0,0 圓角及面板根部裁切 | `actionGhost` 角色；先載入 `ButtonStyles.axaml`，再載入 `PanelsStyles.axaml`。共用範本採 14,0 內距與膠囊圓角；面板根部不再裁切外側焦點框 |

`railAction`、`primaryRailAction`、`closeButton`、`fileRevealAction` 等產品角色仍留在各工具內，共用 rail 項目版面現在可組合 `actionGhost flat rail`。全域 `Button` 規則已移除：未指定角色 class 的按鈕回到 Fluent，包含 Fluent 自己的焦點視覺。

既有 `ThemeTokens.axaml` 鍵及型別均未移除或改名。下表摘要 token 與行為變更；目前數值詳見前面的色票、主色與尺寸表。

| 區域 | 相較 0.1.0 的變更 |
|---|---|
| 色票 | Light／Dark 的中性表面、狀態色、文字、邊界、語意色與 NFC 七個主色值改採共用色票。保留既有名稱，包括 caution、critical 與 success-emphasis 別名 |
| 尺寸與間距 | 角色按鈕高 32 px，內距 14,0；圖示按鈕 32 × 32，內距為零。對話框動作原為 36/40 px。`NfcFieldSpacing` 由 3 改為 4；`NfcSpace2/4/8/12/16/24` 數值保留 |
| 圓角 | Token 數值維持 `NfcCompactCornerRadius` = 6、`NfcSurfaceCornerRadius` = 8、`NfcPillCornerRadius` = 999。共用按鈕及面板標頭採膠囊圓角；矩形焦點框各角為控制項圓角加 4 |
| 焦點 | 共用角色以僅鍵盤顯示的 2 px 線與 2 px 間隙取代停用的預設 adorner。Light／Dark 藍色為 `#1F6FD1` / `#4DA3FF`，危險紅色為 `#C62828` / `#FF6B6B`；已選取的危險 chip 保留藍框。未指定角色的按鈕保留 Fluent 焦點視覺 |
| 新 token 鍵 | `NfcControlHeight` = 32；`Nvt.Focus.RingBrush`、`Nvt.Focus.DangerRingBrush`、`Nvt.Focus.RingThickness` = Thickness 2；Light／Dark 的 `Nvt.Button.PrimaryLabelBrush` = `#FFFFFF` / `#0B1220` |
| 新樣式資源 | `Nvt.Focus.RingRadiusConverter` 跟隨控制項各角；色彩、尺寸與圓角 token 均透過 `DynamicResource` 參照 |

## 角色遷移

逐項依三個核准 `role_mapping` 區段列出 NFC 59、NFH 105、NFU 22 個來源 class／組合。product role 的行為與版面留在工具；共同基本外觀由 Core 角色組合提供。

| 工具 | 目前 class | 共用角色或保留位置 |
|---|---|---|
| NFC | `action` | `actionPrimary` |
| NFC | `activityFilter` | 產品角色，留在工具內 |
| NFC | `bankScope` | 產品角色，留在工具內 |
| NFC | `bankViewSwitch` | 產品角色，留在工具內 |
| NFC | `breadcrumb` | `actionGhost` |
| NFC | `browseAction` | `actionNeutral` |
| NFC | `closeButton` | 產品角色，留在工具內 |
| NFC | `command` | `actionGhost` |
| NFC | `configSelected` | 產品角色，留在工具內 |
| NFC | `danger` | `actionDanger` |
| NFC | `fileRevealAction` | 產品角色，留在工具內 |
| NFC | `hexApplyChange` | `actionNeutral` |
| NFC | `hexAsciiSearch` | `actionIconButton` + `actionGhost` |
| NFC | `hexChangedBlockNavigator` | 產品角色，留在工具內 |
| NFC | `hexChangedBlockRow` | 產品角色，留在工具內 |
| NFC | `hexGoToAddress` | `actionIconButton` + `actionGhost` |
| NFC | `hexInspectorAction` | `actionIconButton` |
| NFC | `iconButton` | `actionIconButton` |
| NFC | `iconButton.codeBlockCopy` | `actionIconButton` |
| NFC | `inlineDisclosure` | 產品角色，留在工具內 |
| NFC | `inlineEdit` | `actionIconButton` + `actionGhost` |
| NFC | `launcher-action` | `actionNeutral` |
| NFC | `launcher-close` | 產品角色，留在工具內 |
| NFC | `launcher-icon` | `actionIconButton` + `actionGhost` |
| NFC | `launcher-primary` | `actionPrimary` |
| NFC | `messageCenterNavigationItem` | 產品角色，留在工具內 |
| NFC | `nav` | 產品角色，留在工具內 |
| NFC | `outputNameEdit` | 產品角色，留在工具內 |
| NFC | `outputRailAction` | 產品角色，留在工具內 |
| NFC | `primary` | `actionPrimary` |
| NFC | `primaryRailAction` | 產品角色，留在工具內 |
| NFC | `quietDisclosure` | 產品角色，留在工具內 |
| NFC | `railAction` | 產品角色，留在工具內 |
| NFC | `railAction.reducedMotion` | 產品角色，留在工具內 |
| NFC | `referenceChoice` | 產品角色，留在工具內 |
| NFC | `reportListRow` | 產品角色，留在工具內 |
| NFC | `reportLoad` | `actionNeutral` |
| NFC | `secondary` | `actionNeutral` |
| NFC | `segment` | 產品角色，留在工具內 |
| NFC | `semanticAction` | `actionNeutral` |
| NFC | `semanticAction.command` | `actionGhost` |
| NFC | `semanticAction.command.configSelected` | 產品角色，留在工具內 |
| NFC | `settingsNavItem` | 產品角色，留在工具內 |
| NFC | `settingsNavItem.selected` | 產品角色，留在工具內 |
| NFC | `slotClearAction` | 產品角色，留在工具內 |
| NFC | `slotStateAction` | `chipAction` |
| NFC | `slotStateAction.checking` | `chipAction` |
| NFC | `slotStateAction.error` | `chipAction` |
| NFC | `slotStateAction.inspected` | `chipAction` |
| NFC | `slotStateAction.notApplicable` | `chipAction` |
| NFC | `slotStateAction.pendingInput` | `chipAction` |
| NFC | `slotStateAction.verified` | `chipAction` |
| NFC | `slotStateAction.warning` | `chipAction` |
| NFC | `sourceEditButton` | 產品角色，留在工具內 |
| NFC | `summaryChip` | `chipAction` |
| NFC | `versionChoice` | 產品角色，留在工具內 |
| NFC | `versionInstallAction` | 產品角色，留在工具內 |
| NFC | `versionReleaseNotesAction` | 產品角色，留在工具內 |
| NFC | `versionTableAction` | 產品角色，留在工具內 |
| NFH | `actionButton` | `actionNeutral` |
| NFH | `actionChip` | `chipAction` |
| NFH | `actionDanger` | `actionDanger` |
| NFH | `actionGhost` | `actionGhost` |
| NFH | `actionIconButton` | `actionIconButton` |
| NFH | `actionIconButton.actionDanger` | `actionIconButton` + `actionDanger` |
| NFH | `actionIconButton.actionGhost` | `actionIconButton` + `actionGhost` |
| NFH | `actionIconButton.actionNeutral` | `actionIconButton` + `actionNeutral` |
| NFH | `actionIconButton.actionPrimary` | `actionIconButton` + `actionPrimary` |
| NFH | `actionIconButton.consoleHeaderAction` | 產品角色，留在工具內 |
| NFH | `actionIconButton.panelChromeToggle` | 產品角色，留在工具內 |
| NFH | `actionIconButton.viewportOverlayAction` | 產品角色，留在工具內 |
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
| NFH | `chipAction.combined` | 產品角色，留在工具內 |
| NFH | `chipAction.direct` | 產品角色，留在工具內 |
| NFH | `chipAction.duplicate` | 產品角色，留在工具內 |
| NFH | `chipAction.geometry` | 產品角色，留在工具內 |
| NFH | `chipAction.hidden` | 產品角色，留在工具內 |
| NFH | `chipAction.incoming` | 產品角色，留在工具內 |
| NFH | `chipAction.layer` | 產品角色，留在工具內 |
| NFH | `chipAction.legacy` | 產品角色，留在工具內 |
| NFH | `chipAction.linked` | 產品角色，留在工具內 |
| NFH | `chipAction.nocad` | 產品角色，留在工具內 |
| NFH | `chipAction.outgoing` | 產品角色，留在工具內 |
| NFH | `chipAction.transfer` | 產品角色，留在工具內 |
| NFH | `chipStatus` | `chipStatus` |
| NFH | `chipStatus.danger` | `chipStatus.danger` |
| NFH | `chipStatus.success` | `chipStatus.success` |
| NFH | `chipStatus.warning` | `chipStatus.warning` |
| NFH | `confirmDialogActionButton` | `actionNeutral` |
| NFH | `confirmDialogDangerButton` | `actionDanger` |
| NFH | `consoleHeaderAction` | 產品角色，留在工具內 |
| NFH | `danger` | `actionDanger` |
| NFH | `dangerTextButton` | `actionDanger` |
| NFH | `dangerTextButton.dxfEditMiniAction` | `actionIconButton` + `actionDanger` |
| NFH | `dxfEditCompactIconAction` | `actionIconButton` |
| NFH | `dxfEditMiniAction` | `actionIconButton` |
| NFH | `dxfEditSummaryChip` | 產品角色，留在工具內 |
| NFH | `dxfLayerBulkToggleButton` | 產品角色，留在工具內 |
| NFH | `icon` | 產品角色，留在工具內 |
| NFH | `icon.ghost` | 產品角色，留在工具內 |
| NFH | `icon.ghost.workflowOverviewAction` | 產品角色，留在工具內 |
| NFH | `icon.ghost.workflowStepAction` | 產品角色，留在工具內 |
| NFH | `iconTextButton` | `actionNeutral` |
| NFH | `notchExportRestoreHintAction` | 產品角色，留在工具內 |
| NFH | `padInfoActionButton` | `actionNeutral` |
| NFH | `padInfoActionButton.compact` | `actionNeutral` |
| NFH | `padInfoAllocationButton` | 產品角色，留在工具內 |
| NFH | `padInfoHeaderActionButton` | `actionGhost` |
| NFH | `padInfoInfoButton` | `actionIconButton` + `actionGhost` |
| NFH | `padInfoOverrideIconButton` | `actionIconButton` |
| NFH | `padInfoSectionToggle` | 產品角色，留在工具內 |
| NFH | `padInfoSectionToggle.debugCard` | 產品角色，留在工具內 |
| NFH | `panelBlockHeader` | 產品角色，留在工具內 |
| NFH | `panelChromeToggle` | 產品角色，留在工具內 |
| NFH | `rightPanelBrowserTab` | 產品角色，留在工具內 |
| NFH | `rightPanelTab` | 產品角色，留在工具內 |
| NFH | `settingsNavItem` | 產品角色，留在工具內 |
| NFH | `shellTab` | 產品角色，留在工具內 |
| NFH | `shellTab.settingsWindowNavTab` | 產品角色，留在工具內 |
| NFH | `simulationActionButton` | `actionPrimary` |
| NFH | `validationCountPill` | 產品角色，留在工具內 |
| NFH | `validationRowKindTag` | 產品角色，留在工具內 |
| NFH | `validationRowKindTag.direct` | 產品角色，留在工具內 |
| NFH | `validationRowKindTag.incoming` | 產品角色，留在工具內 |
| NFH | `validationRowKindTag.legacy` | 產品角色，留在工具內 |
| NFH | `validationRowKindTag.nocad` | 產品角色，留在工具內 |
| NFH | `validationRowKindTag.outgoing` | 產品角色，留在工具內 |
| NFH | `validationRowKindTag.workspaceContextBadge` | 產品角色，留在工具內 |
| NFH | `validationTraceRow` | 產品角色，留在工具內 |
| NFH | `verificationSummaryChip` | 產品角色，留在工具內 |
| NFH | `verificationSummaryChip.active` | 產品角色，留在工具內 |
| NFH | `verificationSummaryChip.direct` | 產品角色，留在工具內 |
| NFH | `verificationSummaryChip.incoming` | 產品角色，留在工具內 |
| NFH | `verificationSummaryChip.legacy` | 產品角色，留在工具內 |
| NFH | `verificationSummaryChip.nocad` | 產品角色，留在工具內 |
| NFH | `verificationSummaryChip.outgoing` | 產品角色，留在工具內 |
| NFH | `verificationSummaryChip.transfer` | 產品角色，留在工具內 |
| NFH | `verificationTableRow` | 產品角色，留在工具內 |
| NFH | `verificationTableRow.verificationTableRowActive` | 產品角色，留在工具內 |
| NFH | `viewMenuButton` | `actionNeutral` |
| NFH | `viewportOverlayAction` | 產品角色，留在工具內 |
| NFH | `workspaceActionButton` | `actionNeutral` |
| NFH | `workspaceDataRow` | 產品角色，留在工具內 |
| NFH | `workspaceDataRow.workspaceDataRowActive` | 產品角色，留在工具內 |
| NFH | `workspaceFoldHeader` | 產品角色，留在工具內 |
| NFH | `workspaceGroupActionButton` | `actionNeutral` |
| NFH | `workspaceHeaderAction` | `actionGhost` |
| NFH | `workspaceHeaderInspectorCard` | 產品角色，留在工具內 |
| NFH | `workspaceInfoButton` | `actionIconButton` + `actionGhost` |
| NFH | `workspaceSearchClearButton` | `actionIconButton` + `actionGhost` |
| NFH | `workspaceSubtleAction` | `actionGhost` |
| NFH | `workspaceTableHeaderButton` | 產品角色，留在工具內 |
| NFH | `workspaceTableHeaderButton.active` | 產品角色，留在工具內 |
| NFH | `workspaceTextAction` | `actionGhost` |
| NFH | `workspaceToggleChip` | `chipAction` |
| NFU | `axisToggle` | 產品角色，留在工具內 |
| NFU | `canvasIcon` | 產品角色，留在工具內 |
| NFU | `canvasQuick` | 產品角色，留在工具內 |
| NFU | `canvasQuick.active` | 產品角色，留在工具內 |
| NFU | `ghost` | `actionGhost` |
| NFU | `headerAction` | `actionGhost` |
| NFU | `headerAction.headerPrimary` | `actionPrimary` |
| NFU | `headerIcon` | `actionIconButton` + `actionGhost` |
| NFU | `inspectorIcon` | `actionIconButton` + `actionGhost` |
| NFU | `outputPreviewPlay` | 產品角色，留在工具內 |
| NFU | `outputPreviewPlay.playing` | 產品角色，留在工具內 |
| NFU | `paintMarkerRemove` | `actionIconButton` + `actionDanger` |
| NFU | `primary` | `actionPrimary` |
| NFU | `rawSourceOpen` | `actionGhost` |
| NFU | `settingsChoice` | 產品角色，留在工具內 |
| NFU | `settingsNav` | 產品角色，留在工具內 |
| NFU | `settingsNav.active` | 產品角色，留在工具內 |
| NFU | `shortcutRow` | 產品角色，留在工具內 |
| NFU | `sourceLineLink` | `actionGhost` |
| NFU | `toolbarAction` | `actionNeutral` |
| NFU | `transportPlay` | 產品角色，留在工具內 |
| NFU | `transportPlay.playing` | 產品角色，留在工具內 |

舊 Core 的 `railActionIcon`、`railActionLabel`、`railActionIconSlot` 與 `NfcSemanticButtonTheme` 及僅供舊角色的 theme 資源也離開 Core，屬於產品角色，留在工具內。`codeBlockCopy` 對應 `actionIconButton`；`primaryRailAction` 與 `fileRevealAction` 是產品角色。工具須移除舊檔載入與舊版面 class；本次不提供相容別名。

Core 使用處：ConfirmDialog 的確認採 primary、取消採 neutral、強調取消改為 danger。WarningDialog 的 OK 採 primary。兩者都設定[預設按鈕](#預設按鈕)。CollapsiblePanel 的 header 預設採 ghost（`UseGhostHeader`），保留展開繫結、stretch 內容與 chevron 方向。panel root 不裁切外側焦點框。Console 的跳到最新按鈕採 `actionPrimary floating`，維持填色。

## NFC 舊有字型資源抽取

`Theme/NfcLegacyFontTokens.axaml` 保留下列凍結 commit 中 NFC `ThemeTokens.axaml` 第 218–225 行的八個字型資源。
字典只包含兩個字族清單及六個字級。字級單位為 Avalonia 裝置獨立像素。
`Theme/ThemeTokens.axaml` 合併此字典，並透過 `StaticResource` 別名提供原有八個相容鍵。

| Core 鍵 | NFC 相容鍵 | 凍結值 |
|---|---|---|
| `Nvt.Font.NfcLegacy.Ui.Family` | `NfcUiFontFamily` | `fonts:Inter#Inter, Microsoft JhengHei UI, Noto Sans CJK TC, Noto Sans TC, Segoe UI` |
| `Nvt.Font.NfcLegacy.Technical.Family` | `NfcTechnicalFontFamily` | `Cascadia Mono, Consolas` |
| `Nvt.Font.NfcLegacy.Size10` | `NfcFontSize10` | `10` |
| `Nvt.Font.NfcLegacy.Size11` | `NfcFontSize11` | `11` |
| `Nvt.Font.NfcLegacy.Size12` | `NfcFontSize12` | `12` |
| `Nvt.Font.NfcLegacy.Size13` | `NfcFontSize13` | `13` |
| `Nvt.Font.NfcLegacy.Size14` | `NfcFontSize14` | `14` |
| `Nvt.Font.NfcLegacy.Size16` | `NfcFontSize16` | `16` |

本次不新增字型、不套用角色表，也不改 fallback。
字族順序與既有 Inter 註冊方式皆維持原樣。
舊有資源只供既有 NFC 使用處相容使用。

若只採用字型抽取，NFC 須先合併 Core 字型字典，再在自己的資源字典中定義八個相容鍵。
每個別名使用上表對應；以下示範 size-14 相容鍵：

```xml
<ResourceDictionary.MergedDictionaries>
  <ResourceInclude Source="avares://Nvt.Core.Avalonia/Theme/NfcLegacyFontTokens.axaml" />
</ResourceDictionary.MergedDictionaries>
<StaticResource x:Key="NfcFontSize14" ResourceKey="Nvt.Font.NfcLegacy.Size14" />
```

NFC 須保留以下既有來源檔案的 `StaticResource NfcFontSize14` 用法：

- `src/NvtFwCombiner.Presentation.Avalonia/Resources/MainWindowSharedTemplates.axaml`
- `src/NvtFwCombiner.Presentation.Avalonia/Resources/SettingsEventBufferFormatPageTemplate.axaml`

NFC 也須保留：

- 既有 style 與 inline 值。
- 字級、字重及繼承關係。
- Static 與 DynamicResource 查找方式。
- 字型資產、Inter 套件版本及 fallback 順序。

## 驗證與來源

本次取代 NFC 衍生色票與舊按鈕角色，合併 PR #71 的範本與焦點方案到唯一的 `ButtonStyles.axaml`，修正停用與 active 疊加。`ThemeTokens.xml`、`ButtonStyles.xml` 刻意依新的核准檔案重新產生，不再宣稱保留舊 NFC 外觀。`ExtractedXamlMatchesFrozenBaseline` 仍鎖定完整 XML；token 比對先展開八個既有字型別名。捲軸幾何與 baseline 不因本次色票調整而變動。

舊 NFC 抽取與字型的凍結來源為 `origin/1.2.x`、commit `60e3f28e9c9f9926097e642e22e59d2a92ebc00e`。PR #71 的角色來源固定於 `0f29143712cc18127df8e00636b1bfb3552d3aef`；其基準不沿用。2026-10-06 核准的共用提案與 NFH 命名決策是本次規格。

- `ButtonThemeTests`：僅載入 ThemeTokens／ButtonStyles；Light／Dark、兩種控制項、每個角色與狀態、幾何、單行／省略／裁切、未指定角色、真實 Tab 與指標焦點、焦點 brush／幾何／命中測試、四種狀態焦點不改色、停用優先、減少動態、應用程式範圍採用覆寫，以及全部七鍵的主色覆寫。
- `PaletteContrastTests`：編譯後 token，三工具主色同一資料驅動測試；內文、提示、語意文字、主色文字與填色標籤 4.5:1；停用文字、輸入邊界、焦點、捲軸拇指 3:1。檢查全部不透明中性／語意／主色底色，無例外測試。裝飾邊界與半透明 scrim 不承載文字。
- 畫面實際顏色（`ShownColor`）：兩個對比守門量的是畫面上看到的顏色。半透明色依圖層順序疊到下層，直到不透明的底色。顏色的 alpha、brush 的 opacity、元素與所有上層元素的 opacity 相乘。Avalonia 把元素的 opacity 套在每一個圖形上，不是整個元素當成一層，所以淡化底色上的圖示會和已淡化的底色混色。`ShownColorTests` 用渲染像素固定這個算法。工具若淡化控制項，用同樣方式量測。守門不量 50% 透明的 `Nvt.GridSplitter.PreviewBrush` 拖曳預覽。
- `ThemeContractTests`：所有 Theme 檔的 StaticResource／DynamicResource 在兩個主題均解析；只允許有角色的按鈕 selector；保留三份 XML baseline 比對。
- `ButtonToneTests`：15 個色調 brush 的混色比例、跨主題的應用程式主色覆寫、色調 selector，以及[色調對比](#色調對比)下限。
- `IconButtonThemeTests` 與 `TextButtonRoleTests`：色調優先順序、`small`、`backed`、保留原配色的組合、選取狀態與滑入淡入的起點。
- `NfcLegacyFontTests` 與資源解析器測試不變；Dialogs／Panels 的測試改為共用角色，其他行為合約不變。

```powershell
$env:AVALONIA_TELEMETRY_OPTOUT = '1'
dotnet build Nvt.Core.sln --no-restore
dotnet test Nvt.Core.sln --no-build
```

圖庫使用 Fluent、ThemeTokens、ButtonStyles、ScrollStyles，於 `artifacts/palette-gallery/roles-dark.png`、`roles-light.png`、`controls-dark.png`、`controls-light.png` 並排比較固定狀態。這些圖片補充真實輸入測試。

### 採用

每套工具分成兩個獨立 PR（擁有者 2026-10-07 決定，取代 2026-10-06「先零差異再換色」）：

1. 套件 PR：把 Core 套件釘到新版本，畫面不變。
2. 外觀 PR，經擁有者核准：一次導入 `ThemeTokens`、`ButtonStyles` 與 `ScrollStyles`。只保留工具主色的七個 `NfcAccent*` 鍵，必須設定全部七個。把按鈕改用 Core 角色，並刪除功能相同的本地樣式。不在 Core 加相容變體來還原舊外觀。前後對照影像涵蓋每個主要畫面的 Light 與 Dark。

影像涵蓋 Light／Dark、英文／繁中、各互動狀態、DPI 與長文字。產品行為與資料色留在工具。

## Expander

### Flat 展開列

加上 `Classes="flat"` 後，容器沒有底色、框線與內距。標頭高 32 DIP，箭頭靠右。
標頭與內容沿用標準標頭內距（`Nvt.Expander.HeaderPadding`，12 DIP），兩者文字對齊，也不會貼著滑入底色或焦點框。
兩種 rest-fill 模式下，靜止與停用標頭都透明；滑入與按下使用共用半透明互動色層，停用文字使用 `NfcTextDisabledBrush`。
標頭與內容之間不畫分隔線，保留既有 6 DIP 間距，Down 與 Up 方向都適用。外距及列分隔線由容器提供；標頭四周須留 4 DIP，讓既有外側鍵盤焦點框完整顯示，且不要裁切。
形狀與焦點 token、鍵盤展開及 `reducedMotion` 均保留。未加 `flat` 的 Expander 仍使用下述容器。

### 標準容器

內容分隔線與標頭相隔 6 DIP，在焦點環向外延伸的 4 DIP 之外保留 2 DIP；向上展開時採鏡像間距。


1 DIP 淡邊框與表面底色將標頭和內容組成同一區塊。容器圓角為 Pill 8、Square 6 DIP。
容器 padding 6 保護外側焦點框。標頭 padding 為 12,0；內容為 24,12,12,12。
1 DIP 分隔線跟隨標頭與內容交界，向上展開時換邊。巢狀兄弟項目建議間距 8 DIP。
Pill 標頭在展開後仍為膠囊。section 不再用穿過焦點框的頂線。

在 Fluent 後載入 `Theme/ExpanderStyles.axaml`，並將 `ThemeTokens.axaml` 合併至應用程式資源。
一般 `Expander` 標頭高 32 DIP。加上 `section` 後，標頭高 44 DIP，使用 SemiBold 字重。
標頭預設無邊框，圓角跟隨共用 Pill 或 Square 形狀。
12 × 6 箭頭、20 DIP 箭頭容器與 10 DIP 間距均與 `CollapsiblePanel` 一致。
樣式支援 `ExpandDirection` 的 Down 與 Up，不處理 Left 與 Right。
`CollapsiblePanel` 保留原有模板與行為。

靜止與展開標頭使用 `NfcSurfaceSubtleBrush`（Soft 靜止填色模式；見[靜止填色設定](#靜止填色設定)）。滑過使用 `NfcSelectionSurfaceBrush`；按下使用 `Nvt.Controls.ExpanderPressedBrush`（即 `Nvt.Interaction.PressedFillBrush`）。靜止填色模式 None 下，標頭靜止時使用 `Nvt.Interaction.RestBrush`，滑過與按下使用 `Nvt.Interaction.HoverBrush` 與 `Nvt.Interaction.PressedBrush`。
停用標頭使用 `Nvt.Controls.ExpanderDisabledForegroundBrush`，並忽略滑過、按下與焦點視覺。
鍵盤焦點顯示一個兩 DIP 焦點框，與控制項外緣相隔兩 DIP。滑鼠焦點不顯示焦點框。
向下或向上展開時，內容分別位於標頭下方或上方。箭頭隨方向及展開狀態旋轉。
顏色與箭頭轉場持續 150 毫秒。在控制項或祖先加上 `reducedMotion` 可停用轉場。
Avalonia 保留 Space 切換、存取鍵、展開事件與無障礙名稱。

| Token | Light | Dark |
| --- | --- | --- |
| `NfcControlHeight` | 32 | 32 |
| `Nvt.Expander.SectionHeaderHeight` | 44 | 44 |
| `NfcSelectionSurfaceBrush` | `#DCE5EF` | `#26364D` |
| `Nvt.Controls.ExpanderPressedBrush` | `#C9CCD0` | `#434A57` |
| `NfcTextBrush` | `#1E293B` | `#E2E8F0` |
| `Nvt.Controls.ExpanderPressedForegroundBrush` | `#0B1220` | `#FFFFFF` |
| `Nvt.Controls.ExpanderDisabledForegroundBrush` | `#637085` | `#91A1B9` |
| `Nvt.Divider.TransparentBrush` | `#00FFFFFF` | 相同 |

標頭使用 `Nvt.Shape.ControlCornerRadius`：兩種主題下，Pill 為 999、Square 為 6。
焦點框使用 `Nvt.Shape.FocusCornerRadius`：兩種主題下，Pill 為 999、Square 為 10。
分隔線與焦點框顏色使用下方記載的共用 token。
採用時移除本機標頭模板、高度、滑鼠移入邊框、圓角規則與焦點裝飾。
標頭內容、命令、存取鍵與繫結仍由宿主管理。

```xml
<Expander Header="Details" />
<Expander Classes="section" Header="Advanced options" ExpandDirection="Up" />
```

## ProgressBar

在 Fluent 後載入 `Theme/ProgressStyles.axaml`。樣式保留 Fluent 的範圍投影、百分比文字與不確定進度動畫。
預設粗細為六 DIP。加上 `thin` 為三 DIP，`thick` 為十 DIP。
確定與不確定進度軌道維持相同粗細。垂直進度列將粗細套用至寬度。
`ShowProgressText` 預設為 false。呼叫端仍管理範圍、數值、文字設定、可見性與不確定模式。
停用進度列保留軌道，指示器改用停用 token。
筆刷轉場持續 150 毫秒。

`ProgressIndicator` 保留公開 API 與 `ProgressBar` 樣式身分。
既有 `Progress` 屬性仍將已知比例投影至 `Value`；缺少比例時保留最後數值。
控制項透過既有樣式鍵取得這些 token，不需要另一套元件模板或 selector。
使用 `LoadingSurface` 時仍保留 `Progress/ProgressStyles.axaml`。該元件樣式檔服務不同用途。

在進度列或祖先加上 `reducedMotion`，可將不確定動畫替換為位於軌道中間三分之一的靜止指示器。
離開不確定模式後，恢復原生確定進度模板。減少動作也會停用筆刷轉場。
靜止模板保留原生必要指示器部件與進度無障礙 peer。

| Token | Light | Dark |
| --- | --- | --- |
| `Nvt.Progress.Height` | 6 | 6 |
| `Nvt.Progress.ThinHeight` | 3 | 3 |
| `Nvt.Progress.ThickHeight` | 10 | 10 |
| `Nvt.Progress.TrackBrush` | `#CBD5E1`, `NfcBorderMutedBrush` | `#334155`, `NfcBorderMutedBrush` |
| `Nvt.Progress.IndicatorBrush` | `#1557E9`, `NfcAccentBrush` | `#5FA5FA`, `NfcAccentBrush` |
| `Nvt.Progress.DisabledIndicatorBrush` | `#68778C`，`NfcTextDisabledBrush` | `#7B8CA5`，相同別名 |

較淡軌道使用 `NfcBorderMutedBrush`，指示器使用 `NfcAccentBrush`。
內部轉換器將 `Nvt.Progress.CornerRadius` 限制為短邊的一半。
Pill 端點為 1.5、3、5 DIP；Square 在各粗細皆為 1 DIP。
軌道、確定進度、兩個動畫指示器與減少動作指示器均使用相同規則。
替換 `Nvt.Progress.*` 色盤字典，可同步更新已附加的進度列與指示器。
採用時移除本機軌道色、指示器色、粗細、圓角與衝突模板。

```xml
<ProgressBar Value="42" />
<ProgressBar Classes="thin" IsIndeterminate="True" />
<ProgressBar Classes="thick reducedMotion" IsIndeterminate="True" />
```

## Separator

分隔線屬於裝飾，不受形狀影響。預設改用較淡的 `NfcDividerBrush`；strong 維持原值。

在 Fluent 後載入 `Theme/DividerStyles.axaml`。
`Separator` 與 `Border.divider` 顯示相同的一 DIP 線，預設不留 margin。
預設為水平線。加上 `vertical` 改為垂直線；加上 `strong` 改用較強邊框色。
分隔線維持非互動控制項，並保留原生無障礙行為。
選單內的分隔線由清單與選單樣式負責，使用該樣式自己的 margin 與顏色。

| Token | Light | Dark |
| --- | --- | --- |
| `Nvt.Divider.LineThickness` | 1 | 1 |
| `NfcDividerBrush` | `#E2E8F0` | `#273449` |
| `NfcBorderBrush` | `#718096` | `#708198` |

移除本機分隔線背景、粗細與預設 margin 規則。呼叫端配置間距保留在控制項外部。
原生分隔線與一般 divider 邊框使用相同類別。

```xml
<Separator />
<Separator Classes="vertical strong" />
<Border Classes="divider" />
<Border Classes="divider vertical strong" />
```

## GridSplitter

垂直 splitter 中央新增 4 × 24 DIP 握柄，水平版為 24 × 4 DIP。
`Nvt.GridSplitter.GripCornerRadius` 為 Pill 2、Square 1。靜止握柄使用 `NfcBorderBrush`。
滑過使用 `NfcAccentBrush`，按下使用 `NfcAccentStrongBrush`。點擊區域維持 6 DIP。

在 Fluent 後載入 `Theme/DividerStyles.axaml`。
預設垂直分隔線提供六 DIP 點擊區域，中央顯示一 DIP 線。
加上 `vertical` 調整欄寬，或 `horizontal` 調整列高。明確指定 `ResizeDirection="Rows"` 也會選用水平外觀。
滑過顯示兩 DIP 主色線；拖曳改用三 DIP 強主色線，指標離開目標後仍保留。
停用時線條與握柄均改用較淡邊框色，並抑制互動視覺。
鍵盤焦點顯示一個兩 DIP 焦點框，與控制項外緣相隔兩 DIP。滑鼠焦點不顯示焦點框。
游標跟隨調整方向。Avalonia 保留拖曳、方向鍵調整與尺寸限制。
設定 `ShowsPreview="True"` 時，拖曳會顯示 50% 透明的主色預覽條（`Nvt.GridSplitter.PreviewBrush`、`Nvt.GridSplitter.PreviewOpacity`），放開指標後才調整相鄰區域。
顏色轉場持續 150 毫秒。在 splitter 或祖先加上 `reducedMotion` 可停用轉場。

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

兩種方向使用 `Nvt.GridSplitter.FocusCornerRadius`：Pill 999、Square 2。
採用時移除本機 splitter 模板、寬度、滑鼠移入填色、游標與焦點裝飾。
Grid 位置、調整行為、拖曳增量、鍵盤增量與預覽設定仍由宿主管理。

```xml
<GridSplitter Classes="vertical" Grid.Column="1" ResizeBehavior="PreviousAndNext" />
<GridSplitter Classes="horizontal" Grid.Row="1" ResizeBehavior="PreviousAndNext" />
```

`DividerStylesRenderer` 以 headless 方式檢查配置，僅在設定 `NVT_DIVIDER_IMAGES_DIR` 時寫入圖片。
輸出 `divider-light.png`、`divider-dark.png`、`divider-square-light.png` 與左右並排的 `divider-before-light.png`。
每張圖片寬 1200 像素，縮放為一，檔案小於一 MB。
Divider 測試固定幾何、所有標頭狀態、對比、執行期形狀、token 替換、動作政策、無障礙名稱與原生鍵盤行為。
實際指標拖曳驗證兩側相鄰格均依拖曳距離調整。

既定樣式在兩種形狀下均達到以下最低對比。
指示器檢查涵蓋啟用進度列。焦點框檢查涵蓋相鄰表面、應用程式背景與選取表面。

| Contrast | Light | Dark |
| --- | --- | --- |
| 啟用標頭各狀態的文字 | 11.492:1 | 9.920:1 |
| 停用標頭文字 | 4.794:1 | 5.997:1 |
| 進度指示器對軌道 | 3.960:1 | 4.067:1 |
| 焦點框對相鄰表面 | 3.879:1 | 4.658:1 |

## 捲軸樣式

`Theme/ScrollStyles.axaml` 把 NFC 的捲軸外觀定為 Core 共用外觀，另加入 NFH 的兩個選用 class，讓內容寬度不超過可視寬度。
這些樣式修改 Fluent `ScrollBar` 範本內的元件，所以載入它的工具必須使用 Fluent 主題。
NFC 在 `085f71c` 的 `src/NvtFwCombiner.Presentation.Avalonia/App.axaml` 載入 Fluent 主題。NFH 在 `847cc45` 的 `src/FreeformHelper.UI/App.axaml` 載入 Fluent 主題。
請在工具原本捲軸樣式所在的位置載入，維持樣式順序不變：

```xml
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/ScrollStyles.axaml" />
```

樣式內容：

- 所有 `ScrollViewer`，以及透過附加屬性 `ScrollViewer.AllowAutoHide` 的所有範本控制項，捲軸一律不自動隱藏。
- 垂直捲軸寬 14 px，水平捲軸高 14 px，軌道透明。
- thumb 粗 6 px、置中、膠囊形，使用 `NfcTextDisabledBrush`；指標停在捲軸或 thumb 上時改為 `NfcTextMutedBrush`。
- 軌道矩形與上下按鈕完全透明。上下按鈕仍佔空間。
- `ScrollViewer.viewportBoundScroll` 讓內容延展並移除內距。其中的 `Border.viewportBoundContent` 取可視寬度，垂直捲軸不會蓋住或截斷內容。兩者搭配 `HorizontalScrollBarVisibility="Disabled"` 使用。

哪些規則需要 Fluent 範本：

- thumb、軌道矩形、上下按鈕與 thumb 內 Border 的規則選取 Fluent 範本元件（`/template/ Thumb`、`/template/ Rectangle#TrackRect`、`/template/ RepeatButton` 與 thumb 的 `Border`）。換成其他主題時，這些規則不會套用到任何元件。
- 捲軸尺寸、捲軸背景與自動隱藏的規則直接設定 `ScrollBar` 與 `ScrollViewer` 本身的屬性，任何主題都會套用。
- viewport-bound class 綁定 `ScrollViewer.Viewport`。它替垂直捲軸留下的 14 px 空間來自 Fluent `ScrollViewer` 範本。

### 捲軸樣式的凍結來源與驗證

檔案由兩個凍結來源組成。捲軸外觀來自 NFC，只有兩個 viewport-bound class 來自 NFH。
從各來源取用的行，每個選擇器、setter、值與順序都不變：

- NFC（`nvt_fw_combiner`），ref `origin/1.2.x`，完整 commit `085f71cfaf9d1f592759d1c58b5bdc4f7b572902`，`src/NvtFwCombiner.Presentation.Avalonia/Styles/MainWindowControlStyles.axaml` 第 117-185 行。第 186 行的 `ScrollViewer#SupportMatrixScroll` 屬於 NFC 產品，留在 NFC。
- NFH（`nvt-freeform-helper`），ref `origin/1.3.x`，完整 commit `847cc4530ed098ceb56aa1bd8beda77bcd1ec227`，`src/FreeformHelper.UI/Styles/Controls.Scroll.axaml` 第 12-19 行（只取兩個 viewport-bound class）。

NFH 自己的捲軸規則（同一檔第 8-94 行）沒有移植。Core 採用 NFC 的外觀，工具採用 Core 的顏色，依[慣例](../conventions.md)的規定。

驗證：

- `ExtractedXamlMatchesFrozenBaseline` 比對此檔與 `Baseline/ScrollStyles.xml`，baseline 由同樣的來源行產生。
- `ScrollStylesTests` 檢查：每個資源鍵在兩個主題都存在、viewport-bound class 排在最後、兩個方向的捲軸尺寸與自動隱藏 setter，以及 scroll viewer 與範本控制項的自動隱藏。
- `ScrollStylesTests` 也在 Fluent 範本下檢查兩個方向的淺色與深色：14 px 軌道、置中的 6 px thumb、隱藏的軌道與上下按鈕、指標停留時的筆刷、拖曳 thumb，以及點擊隱藏軌道翻頁。`ListBox` 內部的 scroll viewer 捲軸也不自動隱藏。它檢查 viewport-bound 內容取可視寬度，並檢查垂直捲軸每次出現或消失時，寬度在同一次排版內穩定，不會來回震盪。
- 測試專案為這些檢查參考 `Avalonia.Themes.Fluent` 12.1.1。捲軸測試與暫存色票圖庫在各自的視窗載入 `FluentTheme`。套件不增加任何相依。
- NFC 規則的同樣 7 個執行期案例，對完整 NFC 凍結檔的暫存副本也都通過。副本拿掉了 3 個選取 NFC view 型別的樣式，因為 Core 無法編譯它們。副本未保留。

採用共用色票：

- NFC 把第 117-185 行換成上面的 include，位置不變。幾何維持相同，共用色票改變 thumb 顏色。執行 UI smoke 測試，以相同作業系統、字型、DPI 與主題附上採用前後影像供 owner 審查。
- NFH 的外觀與行為會改變。NFH 的外觀 PR 須附前後截圖，由 owner 核准外觀改變。非 UI 測試的清單與結果須相同。
- NFH 保留 `scrollV2`、`scrollDevCandidate`、`workspaceDataList`、`workspaceGroupStripScroll` 與 `DevScrollPreviewHeight`。

NFH 採用時會改變的地方：

| 項目 | NFH 現況（`847cc45`） | Core |
|---|---|---|
| 捲軸粗細 | 2.5 px（`ScrollBarThickness`） | 14 px |
| 捲軸背景 | `BrushScrollTrack` | 透明 |
| thumb | 填滿捲軸，平時、停留、按下都用 `BrushScrollThumb`，`RadiusPill` | 6 px、置中，`NfcTextDisabledBrush`，停留時 `NfcTextMutedBrush`，`NfcPillCornerRadius` |
| thumb 最小長度 | 36（`ScrollBarThumbMinLength`） | 未設定 |
| 上下按鈕 | `IsVisible=False`，不佔空間 | `Opacity=0`，仍佔空間 |
| 軌道矩形 | 未更動 | 隱藏 |
| 按下（pressed）規則 | 有 | 無 |

目前尚無採用工具。

## ListBox 與下拉選單項目

`ListStyles.axaml` 讓 `ListBoxItem` 與 `ComboBoxItem` 共用外觀。
ListBox 容器沒有背景、框線與 padding，由應用程式提供周圍表面。
項目最小高度為 32 DIP，padding 為 10,5。
`FormStyles.axaml` 把每個 ComboBox 下拉清單的高度限制在 `Nvt.ComboBox.DropDownMaxHeight`，也就是十列一般高度的項目。更長的清單改為捲動。
在 ListBox 或個別項目加上 `compact`，即可使用高度 24 DIP、padding 10,0 的密集項目。
ComboBox 本體保留原有主題與範本。

在 ListBox 或個別 ListBoxItem、ComboBoxItem 加上 `marked`，即可啟用[標記式選取](#標記式選取)。
選取項目不填色。滑入與按下只加上中性疊色。既有指示條與選取文字使用 `NfcAccentStrongBrush`。
停用時背景透明。停用且選取時，指示條保留並使用 `NfcTextDisabledBrush`。

### 清單狀態與 token

靜止時使用 `Nvt.Interaction.RestBrush`（alpha 為 0 的滑入色），滑鼠移入使用 `Nvt.Interaction.HoverBrush`，按下使用 `Nvt.Interaction.PressedBrush`。
選取項目使用隨主色變動的選取底色 `Nvt.Controls.SelectedBrush`、主色文字與 2 × 12 DIP 主色標記。標記距左緣 4 DIP，與文字之間留 4 DIP。
多重選取使用相同外觀。
停用項目維持 opacity 1，並使用 `NfcTextDisabledBrush`。
停用且選取時使用 `NfcSelectionSurfaceBrush`。
鍵盤焦點顯示一個 2 DIP 框，向內縮 2 DIP，避免捲動時裁切。
滑鼠焦點不顯示框，焦點也不改變清單項目顏色。

List 別名與 Choice 列、`toggleSoft` 共用已調整的 `Nvt.Controls.Selected*` 筆刷。勾選的 MenuItem 不再讀取它們。
同時覆寫 `Nvt.List.Selected*` 資源，即可在執行時替換選取色票。

| Token | Light | Dark |
| --- | --- | --- |
| `Nvt.List.SelectedBrush` | `#D5E1FB`, `Nvt.Controls.SelectedBrush` | `#223755`, `Nvt.Controls.SelectedBrush` |
| `Nvt.List.SelectedPointerOverBrush` | `#E3EBFC`, `Nvt.Controls.SelectedPointerOverBrush` | `#20334F`, `Nvt.Controls.SelectedPointerOverBrush` |
| `Nvt.List.SelectedPressedBrush` | `#DCE6FC`, `Nvt.Controls.SelectedPressedBrush` | `#243B5C`, `Nvt.Controls.SelectedPressedBrush` |
| `Nvt.List.SelectedLabelBrush` | `#113D9D`, `Nvt.Controls.SelectedForegroundBrush` | `#BEDAFB`, `Nvt.Controls.SelectedForegroundBrush` |
| `Nvt.List.TransparentBrush` | `#00FFFFFF`，`Nvt.Toggle.TransparentBrush` | 相同 |
| `Nvt.List.CompactHeight` | 24 | 24 |
| `Nvt.ComboBox.DropDownMaxHeight` | 330 | 330 |

項目使用 `Nvt.Shape.ControlCornerRadius`：Pill 為 999，Square 為 6。
標記使用 `Nvt.Shape.RoundCornerRadius`。
焦點使用 `Nvt.Controls.FocusBrush` 與 `Nvt.Focus.RingThickness`。
`Nvt.List.FocusCornerRadius` 為 Pill 999、Square 4。
顏色轉場持續 150 ms，項目或上層的 `reducedMotion` 類別可停用轉場。

## Menu、MenuItem、ContextMenu 與選單分隔線

`MenuStyles.axaml` 提供選單列、彈出命令、右鍵選單與選單分隔線。
選單項目點擊範圍高 32 DIP，padding 為 10,0。
有色表面完整高 32 DIP。焦點框寬 2 DIP、內縮 2 DIP，與 List 相同。
內縮避免捲動裁切；Square 焦點圓角為 4 DIP。

選單表面使用 `NfcSurfaceBrush`、1 DIP 的 `NfcBorderBrush` 框線與 padding 4。
表面圓角跟隨共用形狀，並以現有表面圓角 token 為上限。
Pill 表面圓角為 8 DIP，Square 為 6 DIP。
表面四周預留透明陰影空間，彈出位置的 offset 會補償這段空間。

### 一般 Flyout 面板

載入 `MenuStyles.axaml` 後，所有一般 `FlyoutPresenter` 都會套用樣式，既有應用程式的 `Flyout` 面板也會改變，不需另加 class。
面板使用選單的表面與框線、和選單彈出面板相同的圓角（Pill 8 / Square 6 DIP），文字使用 `NfcTextBrush` 與 Core UI 字型、13 字級。四邊內距為 12 DIP。
只設定上述屬性。宿主主題保留自己的範本，所以 [Fluent 12.1.1 的尺寸限制](https://github.com/AvaloniaUI/Avalonia/blob/12.1.1/src/Avalonia.Themes.Fluent/Accents/BaseResources.xaml)仍然有效：寬 96–456 DIP、高 40–758 DIP，水平與垂直自動捲動。上述表面、框線、圓角、字型與內距的值，優先於設定同樣屬性的 `FlyoutPresenterTheme`；要保留別的外觀，請在這個 include 之後宣告應用程式樣式。
`LogConsoleStyles.axaml` 會載入 `MenuStyles.axaml`，只載入 LogConsole 樣式的應用程式也會套用這個面板外觀。選單 flyout、Dialogs 與 MessageCenter 保留自己的表面。角色按鈕的 flyout 內，文字沿用自己容器的顏色。

`SharedUiRolesTests` 檢查實際幾何、狀態色、100–200% 縮放下的焦點空間、應用程式主色替換、捲動，以及兩種主題下在應用程式、一般與 subtle 底色上至少 4.5:1 的啟用文字對比。Dark 停用文字在這些表面上也達 4.5:1。
設定 `NVT_ROLES_098_IMAGES_DIR` 後執行 `SharedRoleGalleryTests`，可輸出兩種形狀、兩種 rest-fill 模式、100% 與 150% 縮放的英文合成內容 PNG。

### 選單狀態與 token

靜止使用 `Nvt.Interaction.RestBrush`。滑鼠移入、鍵盤焦點與子選單展開使用 `Nvt.Interaction.HoverBrush`。
原生選單選取（`:selected`）不填色。按下使用 `Nvt.Interaction.PressedBrush`。
狀態底色出現時，快速鍵文字改用 `NfcTextBrush`。文字與列底色一起淡入淡出（150 ms），淡入過程中不會出現淡色文字落在滑入底色上的畫格。項目或任一祖先加上 `.reducedMotion` 時，文字淡入與列底色淡入一起停止。
停用內容使用 `NfcTextDisabledBrush`，opacity 維持 1。
勾選項目沒有底色，沿用一般前景，只用勾號表示狀態。
12 DIP 勾號置於固定 20 DIP 欄位，與標籤留 8 DIP 間距；圖示保留自己的 20 DIP 欄。
普通 menu-bar 命令省略勾號欄。原生導覽選取與勾選狀態維持獨立。
快捷鍵文字使用 `NfcTextMutedBrush`。子選單保留箭頭。
選單列採用相同項目狀態與高度。

焦點框跟隨 Avalonia 的 `:focus-visible` 狀態。
原生方向鍵導覽保留 Avalonia 的選單選取行為。
樣式保留方向鍵、Enter、Escape、存取鍵、命令與自動化功能。
選單分隔線高 1 DIP，使用 `NfcDividerBrush`，保留 margin 10,4。
舊式 `MenuItem Header="-"` 分隔線也採用相同外觀。
顏色轉場持續 150 ms，`reducedMotion` 也會停用選單轉場。

| Token | Light | Dark |
| --- | --- | --- |
| `Nvt.Menu.PopupShadow` | `0 4 12 0 #26000000` | `0 4 12 0 #66000000` |
| `Nvt.Menu.CheckSize` | 12 | 12 |
| `Nvt.Menu.IconSlotSize` | 20 | 20 |
| `Nvt.Menu.LabelGap` | `0,0,8,0` | `0,0,8,0` |
| `Nvt.Menu.PopupShadowMargin` | 16 | 16 |
| `Nvt.Menu.PopupMaximumCornerRadius` | 8，`NfcSurfaceCornerRadius` | 8，`NfcSurfaceCornerRadius` |
| `Nvt.Menu.ChevronGeometry` | `M1 1 L5 5 L1 9` | 相同 |

陰影透明度色碼定義於 `ListTokens.axaml`；共用淡色定義於 `ControlTokens.axaml`。
樣式中的所有顏色與圓角均來自 token 或所屬控制項。
彈出圓角轉換器為 internal，此控制項家族沒有新增 public C# API。

### 清單與選單採用步驟

1. 將 `ThemeTokens.axaml` 合併到應用程式資源。
2. 在 Fluent 之後、建立控制項之前載入 `ListStyles.axaml` 與 `MenuStyles.axaml`。
3. 移除衝突的本地項目主題、顏色、padding、圓角與焦點裝飾。
4. 保留容器表面、項目內容範本、選取繫結、命令、圖示與無障礙名稱。
5. 檢查項目內的次要文字。項目樣式會把所有子孫 `TextBlock` 的前景綁到項目前景，所以用樣式類別設定的淡色會失效。請改用區域 `Foreground` 值設定淡色文字。
6. 在資源根節點設定共用形狀，並驗證兩種主題。
7. 在真實桌面視窗開啟一次右鍵選單與兩層子選單。彈出陰影需要視窗支援逐像素透明，無頭測試看不出來。

```xml
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/ListStyles.axaml" />
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/MenuStyles.axaml" />
```

| 採用工具 | 差異與應移除規則 |
| --- | --- |
| NFC | 替換 Fluent 清單選取與主色文字下拉項目覆寫。移除本地 ListBox 與 ComboBoxItem 外觀規則。 |
| NFH | 在原先隱藏選取的工作區項目恢復可見選取。移除這些項目規則、下拉項目覆寫與選單字型覆寫。 |
| NFU | 將主色填滿選取與 34 DIP 下拉項目改為柔和的 32 DIP 項目。移除共用、inspector 與下拉項目外觀規則。 |
| 三個工具 | 替換 Fluent 彈出表面與選單狀態。保留項目產生、導覽、命令與容器表面。 |

### 清單與選單驗證

Headless 測試涵蓋兩種主題與形狀、狀態優先順序、精確尺寸、資源替換、對比與原生鍵盤輸入。
也會驗證捲動、視窗大小與 render scale 改變後，焦點框仍位於項目內。
以下最低對比在兩種形狀下相同。

| 對比 | Light | Dark |
| --- | --- | --- |
| 選取清單文字與標記 | 7.342:1 | 7.876:1 |
| 停用文字 | 3.582:1 | 3.574:1 |
| 焦點框對項目填色 | 4.838:1 | 5.988:1 |

`ListMenuStylesRenderer` 僅在設定 `NVT_LIST_IMAGES_DIR` 時匯出。
輸出 `list-light.png`、`list-dark.png`、`list-square-light.png` 與 `list-before-light.png`。
所有圖片寬 1200 像素、scale 為 1，每張均小於 1 MB。
比較圖使用真正的 Fluent 範本，並排顯示 Core 範本。

## 資源解析

`UiResourceResolver` 為在程式碼中繪製的控制項讀取一個主題資源。每個方法都接收擁有者控制項、資源鍵與後備值。

| 方法 | 接受的資源型別 |
|---|---|
| `GetBrush` | 任何 `IBrush`，或交給呼叫端筆刷工廠的 `Color` |
| `GetColor`、`TryGetColor` | `Color`，或 `SolidColorBrush` 的顏色 |
| `GetDouble` | `double`、`float` 或 `int` |
| `GetCornerRadius` | `CornerRadius` |
| `GetThickness` | `Thickness` |

查找分三步：

1. 以擁有者實際的主題變體，搜尋擁有者及其樣式父層。不在任何樹上的控制項變體為 null，查找改用 `ThemeVariant.Default`。
2. 若找不到且 `UiThread.IsCurrent` 成功，以同一變體搜尋目前的應用程式。
3. 否則傳回後備值。

資源型別不符時也傳回後備值。使用 Default 變體時，只存在於 Light 與 Dark 字典的鍵查不到。
請在 UI 執行緒呼叫。解析器不快取值，也不監看主題變更。快取解析結果的控制項，須在主題變體改變時自行更新。
啟動時以 `UiThread.RegisterRunningDispatcher` 註冊 UI dispatcher。未註冊時會略過第 2 步。

### 解析器的凍結來源與驗證

凍結來源：NFH（`Dennis40816/nvt-freeform-helper`），ref `origin/1.3.x`，完整 commit `847cc4530ed098ceb56aa1bd8beda77bcd1ec227`。
抽取的來源路徑：`src/FreeformHelper.UI/Services/UiResourceResolver.cs`。
Core 版保留 NFH 的簽章與行為，只改命名空間、`UiThread` 的 using、可見度（public）與文件註解。

`tests/Nvt.Core.Avalonia.Tests/Theme/FrozenNfhUiResourceResolver.cs` 保留 NFH 檔案的凍結副本，只有命名空間、類別名稱與 `UiThread` 的 using 不同。Core 的 `UiThread` 是 NFH 版本未經修改的移植。
`UiResourceResolverTests` 的 7 個案例都對兩個版本各跑一次，結果必須相同：

- 視窗內控制項在 Light 與 Dark 下，視窗資源鍵與應用程式資源鍵的結果。
- 筆刷資源、由顏色建立的筆刷，以及工廠呼叫次數。
- 顏色只來自 `Color` 與 `SolidColorBrush`；`ImmutableSolidColorBrush` 傳回後備值。
- 數值轉換，以及其他型別傳回後備值。
- 圓角與邊距的型別。
- 不在樹上的控制項：變體為 null，找得到應用程式頂層鍵，找不到 Light 與 Dark 的鍵。
- 未註冊 dispatcher：略過應用程式那一步。

此測試類別在不平行執行的集合中執行，因為其中一個案例會清除共用的 dispatcher 註冊。

NFH 零差異採用：

- NFH 刪除自己的副本前，Core 測試對兩個版本都通過。
- NFH 完整測試清單與結果和凍結來源相同。
- NFH 的 `ui-visual-minimal-baseline.json` 雜湊與 notch golden 輸出不變。
- NFH 的所有呼叫端共用同一份 dispatcher 註冊：把 NFH 的 `UiThread` 呼叫改成 Core 的 `UiThread`，或在兩份並存期間兩邊都註冊。NFH 約有 20 處讀自己的 `UiThread`，只註冊 Core 的會讓它們失效；只註冊 NFH 的則會略過第 2 步且不報錯。

目前尚無採用工具，NFH 採用仍待進行。

## ToggleButton

`ToggleStyles.axaml` 提供共用的 FluentPill 切換控制項外觀。
`ThemeTokens.axaml` 已包含其色票與預設 Pill 形狀。
請在 Fluent 之後，與其他 Core 主題樣式一起載入。

| 角色 | 控制項與用途 | 幾何 |
| --- | --- | --- |
| `toggleSegment` | 位於 `Border.toggleSegmentGroup > StackPanel` 內的 `ToggleButton`，用於群組選項。 | 高度 40，水平內距 20。 |
| `toggleSegmentGroup` | 包住分段選項的中性底槽。 | 內距 4、間距 2、高度 48。 |
| `toggleTab` | 導覽用 `ToggleButton`，由宿主提供導覽基線。 | 高度 40，水平內距 20。 |
| `toggleIcon` | 由宿主提供圖示與無障礙名稱的 `ToggleButton`。 | 40 × 40。 |
| `toggleSwitch` | 套用開關模板的 `ToggleButton`。 | 點擊區 58 × 40。 |
| `ToggleSwitch` | 原生控制項不需 class，即使用相同開關外觀。 | 軌道 52 × 28、旋鈕 22 × 22、位移 24。 |
| `compact` | 窄面板用的選用 class，加在 `ToggleSwitch` 或 `ToggleButton.toggleSwitch`。 | 點擊區 46 × 32、軌道 40 × 20、旋鈕 14 × 14、位移 20。 |

所有尺寸皆為裝置獨立像素。
兩種主題與形狀下，開關旋鈕皆維持圓形。啟用且勾選時使用主按鈕標籤筆刷；未勾選、停用及 danger 的旋鈕維持白色。
開關模板只顯示軌道。可見標籤請放在旁邊，並提供無障礙名稱。
宿主負責選取規則、命令與內容。
每個控制項只使用一個切換角色。`compact` 是尺寸修飾，不算角色。

只在 58 DIP 的開關擠到標籤時使用 `compact`。它只改尺寸：顏色、狀態、`danger`、2 px 焦點框與停用外觀都相同。點擊區高度維持共用控制項高度 `NfcControlHeight`。

### 切換狀態與 danger

以下九種狀態適用實心填色的切換角色。
滑鼠取得焦點時不顯示焦點框。Tab 焦點顯示單一 2 px 焦點框，外側間隙為 2 px。
Space 切換勾選狀態。
筆刷與旋鈕轉場皆為 150 ms。
按下實心填色的 ToggleButton 角色時，繪製縮放為 0.98；原生 ToggleSwitch 維持原尺寸。
配置尺寸與點擊範圍不變。

| 狀態 | Segment、tab 與 icon 填色 | 內容 | 開關軌道 |
| --- | --- | --- | --- |
| Rest | Segment 使用 `Nvt.Toggle.SegmentRestBrush`（alpha 為 0 的群組表面色）；tab 使用 `Nvt.Toggle.RestBrush`（alpha 為 0 的滑入色）；icon 使用 `NfcSurfaceSubtleBrush`。 | `NfcTextSecondaryBrush` | `NfcBorderBrush` |
| Pointer over | Segment 使用 `NfcSurfaceSubtleBrush`；tab 使用 `Nvt.Interaction.HoverBrush`；icon 使用 `Nvt.Interaction.HoverFillBrush`。 | `NfcTextBrush` | `NfcTextDisabledBrush` |
| Pressed | Tab 使用 `Nvt.Interaction.PressedBrush`；segment 與 icon 使用 `Nvt.Interaction.PressedFillBrush`。 | `NfcTextStrongBrush` | `NfcBorderBrush` |
| Checked | `Nvt.Toggle.SelectedBrush` | `Nvt.Toggle.SelectedLabelBrush` | `Nvt.Toggle.SwitchOnBrush` |
| Checked pointer over | `Nvt.Toggle.SelectedPointerOverBrush` | `Nvt.Toggle.SelectedLabelBrush` | `Nvt.Toggle.SwitchPointerOverBrush` |
| Checked pressed | `Nvt.Toggle.SelectedPressedBrush` | `Nvt.Toggle.SelectedLabelBrush` | `Nvt.Toggle.SwitchPressedBrush` |
| Disabled | `NfcSurfaceSubtleBrush` | `NfcTextDisabledBrush` | `NfcBorderBrush` |
| Disabled checked | `NfcSelectionSurfaceBrush` | `NfcTextDisabledBrush` | `NfcTextDisabledBrush` |
| Keyboard focus | 保留目前填色。 | 保留目前內容顏色。 | 保留目前軌道顏色。 |

對實心填色的切換角色或原生 `ToggleSwitch` 加上 `danger`，啟用且勾選時即顯示紅底白色內容。
勾選後的 pointer over 與 pressed 使用同一個較深紅色。
Danger 控制項使用 `Nvt.Focus.RingBrush`，勾選後的鍵盤焦點也相同。
停用且勾選的控制項維持核准圖片的中性外觀，danger 亦同。
停用控制項忽略 hover、pressed 與 focus 覆寫，透明度維持 1。

### 切換 token

樣式中的每個顏色與圓角都透過資源取得。
以下色票適用兩種形狀。
兩種主題的啟用選取填色與標籤皆動態衍生自應用程式主色與主按鈕標籤角色。工具只設定七個應用程式主色鍵，不需覆寫 Toggle token。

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

中性狀態重用上方列出的共用色票。
焦點重用 `Nvt.Focus.RingBrush`：Light 為 `#1F6FD1`，Dark 為 `#4DA3FF`。
`Nvt.Focus.RingThickness` 在兩種主題皆為 2。

測試在兩種形狀下量得以下最低對比。
勾選填色檢查涵蓋啟用狀態。停用且勾選時使用上表的中性色。

| 對比 | Light | Dark |
| --- | --- | --- |
| 主按鈕標籤對勾選的 segment、tab 與 icon | 5.879:1 | 7.355:1 |
| 主按鈕標籤對勾選的開關 | 5.879:1 | 7.355:1 |
| 白色對勾選的 danger | 7.184:1 | 4.766:1 |
| 勾選的開關軌道對頁面表面 | 5.367:1 | 6.182:1 |
| 勾選的 danger 填色對頁面表面 | 6.558:1 | 3.094:1 |
| 標準焦點框對相鄰表面 | 3.879:1 | 4.658:1 |
| 停用文字 | 3.582:1 | 3.574:1 |
| 所有狀態的旋鈕對軌道 | 4.015:1 | 3.422:1 |

### 共用形狀設定

`ThemeShape` 定義 `Pill` 與 `Square`。
請在 UI 執行緒呼叫 `ThemeShapes.SetShape(IResourceDictionary resources, ThemeShape shape)`。
傳入應用程式、視窗或子樹資源，作用範圍與主題變體的根節點方式一致。
此方法只替換一個形狀字典，保留其他資源。
透過 `RequestedThemeVariant` 切換 Light 或 Dark，不會改變形狀。
控制項保留原有模板，且不會收到個別的本機圓角設定。

```csharp
using Avalonia;
using Avalonia.Styling;
using Nvt.Core.Avalonia.Theme;

ThemeShapes.SetShape(Application.Current!.Resources, ThemeShape.Square);
Application.Current.RequestedThemeVariant = ThemeVariant.Dark;
ThemeShapes.SetShape(Application.Current.Resources, ThemeShape.Pill);
```

`ShapePill.axaml` 與 `ShapeSquare.axaml` 提供可重用的資源，供後續工具列按鈕與篩選膠囊採用。
Light 與 Dark 使用相同數值。

| Token | Pill | Square |
| --- | --- | --- |
| `Nvt.Shape.ControlCornerRadius` | 999 | 6 |
| `Nvt.Shape.GroupCornerRadius` | 999 | 6 |
| `Nvt.Shape.FocusCornerRadius` | 999 | 10 |
| `Nvt.Shape.RoundCornerRadius` | 999 | 999 |

開關軌道使用 `Nvt.Shape.ControlCornerRadius`，焦點框使用 `Nvt.Shape.FocusCornerRadius`。
旋鈕保持圓形；軌道 52 × 28、旋鈕 22 × 22、移動 24 DIP 均不變（`compact` 為 40 × 20、14 × 14、20 DIP）。
既有 Button 角色維持目前的圓角資源。

### 切換控制項採用步驟

1. 將 `ThemeTokens.axaml` 合併至應用程式資源，並在 Fluent 後載入 `ToggleStyles.axaml`。
2. 指定切換角色並繫結 `IsChecked`。分段選項請放入下方群組結構。
3. 由宿主提供圖示內容、無障礙名稱與選取規則。
4. 在需要的地方加上 `danger`，並於資源根節點選擇共用形狀。
5. 移除衝突的本機顏色與圓角。驗證兩種主題、兩種形狀、鍵盤操作與停用狀態。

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

`ToggleStylesRenderer` 以 headless 方式檢查配置，僅在設定 `NVT_TOGGLE_IMAGES_DIR` 時寫入圖片。
輸出 `toggle-src-light.png` 與 `toggle-src-dark.png`，尺寸為 1320 × 2920，包含兩種形狀與所有狀態。
測試涵蓋對比、執行期資源替換、精確開關幾何、鍵盤操作，以及禁止樣式內寫死顏色或圓角。

### toggleSoft

`toggleSoft` 適合精簡篩選器與工具列的選用項目，勾選時顯示淡主色底。
支援純文字、圖示加文字，以及不需群組邊框的並列控制項。
高度使用 `NfcControlHeight`，預設為 32 DIP；水平內距為 12 DIP。

| 狀態 | 填色 | 文字與圖示 |
| --- | --- | --- |
| Off | `Nvt.Toggle.RestBrush` | `Nvt.Toggle.SoftForegroundBrush` |
| Off pointer over | `Nvt.Toggle.SoftPointerOverBrush` | `Nvt.Toggle.SoftPointerOverForegroundBrush` |
| Off pressed | `Nvt.Toggle.SoftPressedBrush` | `Nvt.Toggle.SoftPressedForegroundBrush` |
| On | `Nvt.Toggle.SoftCheckedBrush` | `Nvt.Toggle.SoftCheckedForegroundBrush` |
| On pointer over | `Nvt.Toggle.SoftCheckedPointerOverBrush` | `Nvt.Toggle.SoftCheckedForegroundBrush` |
| On pressed | `Nvt.Toggle.SoftCheckedPressedBrush` | `Nvt.Toggle.SoftCheckedForegroundBrush` |
| Disabled，off | `Nvt.Toggle.TransparentBrush` | `Nvt.Toggle.SoftDisabledForegroundBrush` |
| Disabled，on | `Nvt.Toggle.SoftDisabledCheckedBrush` | `Nvt.Toggle.SoftDisabledForegroundBrush` |
| Keyboard focus | 保留目前填色。 | 保留目前前景色。 |

以下別名在兩種主題共用 Core 筆刷物件。選取狀態透過已調整的共用筆刷跟隨應用程式主色。
替換包含這些 `Nvt.Toggle.Soft*` 鍵的單一字典，即可一起更新已掛載的控制項。

| Token | Core 資源 | Light | Dark |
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

本體圓角使用 `Nvt.Shape.ControlCornerRadius`：Pill 為 999，Square 為 6。
焦點圓角使用 `Nvt.Shape.FocusCornerRadius`：Pill 為 999，Square 為 10。
既有 `ThemeShapes.SetShape` 方法可於執行期一起切換。

鍵盤焦點使用 `focus-visible`、`Nvt.Controls.FocusBrush` 與 `Nvt.Focus.RingThickness`，外側間隙為 2 px。
指標焦點不顯示焦點框。
背景與前景轉場皆為 150 ms。
按下時使用 0.98 繪製縮放，配置尺寸與點擊範圍不變。
Space 切換數值，Tab 聚焦控制項，停用控制項忽略輸入。

文字與圖示繼承相同前景色，在兩種主題皆達到 4.5:1 對比。
Light 選取靜止、滑過、按下文字對比為 7.342、8.059、7.698:1。
Dark 分別為 8.370、8.867、7.876:1。
此角色使用 `Nvt.Controls.FocusBrush`。對三種選取底色的最低值，Light 為 5.067:1、Dark 為 6.252:1。
Disabled on 的文字對其選取底色，亮色為 3.582:1，暗色為 3.574:1。

採用分成三步：

1. 合併 `ThemeTokens.axaml`，並在 Fluent 後載入 `ToggleStyles.axaml`。
2. 指定 `Classes="toggleSoft"`、繫結 `IsChecked`，並提供繼承前景色的內容。
3. 移除衝突的本機顏色與圓角，再驗證兩種主題、兩種形狀與鍵盤操作。

```xml
<StackPanel Orientation="Horizontal" Spacing="8">
  <ToggleButton Classes="toggleSoft" Content="Matches only" IsChecked="{Binding MatchesOnly}" />
  <ToggleButton Classes="toggleSoft" Content="Dedupe" IsChecked="{Binding Dedupe}" />
</StackPanel>
```

提供圖示內容時，請載入既有字型與圖示資源。
向量圖示的填色或筆畫須繫結至切換控制項的前景色。
`toggleSoft` 使用淡色調色票，沒有 `danger` 變體。

`ToggleSoftRenderer` 以 headless 方式檢查兩種形狀、純文字、圖示與所有狀態。
只有設定 `NVT_TOGGLE_IMAGES_DIR` 時，才寫入 `toggle-soft-light.png` 與 `toggle-soft-dark.png`。
測試與既有角色一樣，在本機停用轉場以取得穩定快照。

## CheckBox

可見列使用 `Nvt.Shape.ControlCornerRadius`，核取指示框保留圓角 6 的方形。
靜止使用 subtle 表面（Soft 靜止填色模式；見[靜止填色設定](#靜止填色設定)）；滑過與按下改變整列底色。按下使用 `Nvt.Interaction.PressedFillBrush`。靜止填色模式 None 下，整列靜止時使用 `Nvt.Interaction.RestBrush`，滑過與按下使用 `Nvt.Interaction.HoverBrush` 與 `Nvt.Interaction.PressedBrush`。勾選與不確定列共用三段淡色選取狀態；模式 None 下，勾選列靜止時使用 `Nvt.Controls.SelectedRestBrush`。
列 padding 為 10,6；compact 為 10,2。啟用標籤使用 `Nvt.Controls.ChoiceForegroundBrush`。

`ChoiceStyles.axaml` 為原生核取方塊提供共用 Core 外觀，不需指定外觀 class。
將 `ThemeTokens.axaml` 合併至應用程式資源，並在 Fluent 後載入 `ChoiceStyles.axaml`。

指示框尺寸為 20 × 20 DIP。標籤使用 `Nvt.Controls.ChoiceForegroundBrush`、`NfcUiFontFamily` 與 13 DIP 的 `NfcFontSize13` 內文字級。
指示框與標籤間距為 8 DIP。整列可點擊，最小高度為 32 DIP。
長字串標籤會換行並增加列高，指示框維持與第一行對齊。
自訂內容保留原有內容模板，並自行控制文字換行。

密集篩選清單可加上 `compact`，固定列高為 24 DIP，指示框仍為 20 DIP。
`compact` 只用於單行標籤。列高固定，換行的標籤會被裁掉。
目前使用清單需要此變體來呈現篩選核取方塊。

Space 保留 Avalonia 的二態循環。`IsThreeState="True"` 依序循環未勾選、勾選、不確定，再回到未勾選。
不確定狀態顯示短橫線，勾選狀態顯示勾號。啟用時使用主按鈕標籤筆刷，停用時維持白色。
停用選項保留選取圖示與 opacity 1。

### 選項狀態

下表適用於核取方塊的未勾選、勾選、不確定，以及單選按鈕的未勾選、勾選。
焦點僅改變外側焦點框。指標焦點不顯示焦點框。
鍵盤焦點在整列外側顯示一個 2 DIP 的 `Nvt.Controls.FocusBrush` 焦點框，間隔為 2 DIP。
預設焦點裝飾器已關閉。
筆刷轉場為 150 ms。控制項或祖先加上 `reducedMotion` 即可關閉轉場。

| 狀態 | 指示框底色 | 指示框外框 | 標籤 |
| --- | --- | --- | --- |
| 未勾選靜止 | `NfcSurfaceBrush` | `NfcBorderBrush` | `Nvt.Controls.ChoiceForegroundBrush` |
| 未勾選指標移入 | `NfcSurfaceSubtleBrush` | `NfcTextSecondaryBrush` | `Nvt.Controls.ChoiceForegroundBrush` |
| 未勾選按下 | `NfcSelectionSurfaceBrush` | `NfcTextStrongBrush` | `Nvt.Controls.ChoiceForegroundBrush` |
| 勾選或不確定 | `Nvt.Toggle.SelectedBrush` | `NfcAccentBorderBrush` | `Nvt.Controls.ChoiceForegroundBrush` |
| 已選取指標移入 | `Nvt.Toggle.SelectedPointerOverBrush` | `NfcAccentBorderStrongBrush` | `Nvt.Controls.ChoiceForegroundBrush` |
| 已選取按下 | `Nvt.Toggle.SelectedPressedBrush` | `NfcAccentBorderStrongBrush` | `Nvt.Controls.ChoiceForegroundBrush` |
| 停用未勾選 | `NfcSurfaceSubtleBrush` | `NfcTextDisabledBrush` | `NfcTextDisabledBrush` |
| 停用已選取 | `NfcTextDisabledBrush` | `NfcTextDisabledBrush` | `NfcTextDisabledBrush` |
| 鍵盤焦點 | 保留目前底色 | 保留目前外框 | 保留目前標籤 |

停用控制項忽略指標、按下與鍵盤焦點樣式。
兩種主題的啟用選取內容使用 `Nvt.Toggle.SelectedLabelBrush`，動態跟隨 `Nvt.Button.PrimaryLabelBrush`；停用內容維持白色。
深色主題的選取外框使用較亮的 Core 強調色，確保指示框與鄰近底色可辨識。

### 選項 token

`ThemeTokens.axaml` 包含 `ChoiceTokens.axaml`。其中 14 個幾何 token 在 Light 與 Dark 使用相同值。
幾何使用 Choice 與 Shape token；列顏色使用共用色盤與 `ControlTokens.axaml`。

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

勾號沿用 `NfcDoneIconGeometry`。
核取方塊圓角使用 `Nvt.Choice.CheckBoxCornerRadius`（6），Pill 與 Square 相同，避免看起來像單選圓環。單選指示點維持圓形。
整列焦點框使用 `Nvt.Shape.FocusCornerRadius`：Pill 999、Square 10。
在資源根節點呼叫 `ThemeShapes.SetShape`，即可更新已掛載選項而不替換模板。
在同一色票字典覆寫既有筆刷資源，可於執行期更新顏色。

以下最小對比涵蓋兩種形狀與五種鄰近底色，包含按下時的底色。

| 對比 | Light | Dark |
| --- | --- | --- |
| 啟用且選取的標籤 | 13.595:1 | 11.320:1 |
| 停用標籤 | 3.582:1 | 3.574:1 |
| 所有狀態的指示框外框 | 3.154:1 | 3.076:1 |
| 所有選取狀態的圖示，含停用 | 4.559:1 | 3.422:1 |
| 啟用勾選底色上的主按鈕標籤圖示 | 5.879:1 | 7.355:1 |
| 鍵盤焦點框 | 4.129:1 | 4.923:1 |

### CheckBox 採用步驟

1. 合併主題 token，並在 Fluent 後載入選項樣式。
2. 繫結 `IsChecked`；需要不確定值時設定 `IsThreeState`。
3. 密集篩選列加上 `compact`，並提供有意義的標籤或無障礙名稱。
4. 移除本機核取方塊模板、文字色、固定高度、內距覆寫與透明度變更。
5. 驗證兩種主題、兩種形狀、指標操作、鍵盤操作與停用選取狀態。

以 `compact` 取代既有篩選列的 24 DIP 高度。
以共用內文取代本機 14 DIP 中等字重的文字。

```xml
<CheckBox Content="Include archived items" IsChecked="True" />
<CheckBox Content="Include annotations" IsThreeState="True" IsChecked="{x:Null}" />
<CheckBox Classes="compact" Content="Include archive" />
```

## RadioButton

整列與 CheckBox 共用幾何、顏色、對比與執行期形狀切換。20 DIP 外圈與 10 DIP 指示點維持圓形。

`ChoiceStyles.axaml` 同時為原生單選按鈕提供外觀，不需指定外觀 class。
載入 CheckBox 章節所述的相同主題 token 與樣式。
單選外框尺寸為 20 × 20 DIP，勾選時顯示 10 DIP 圓點。啟用時跟隨主按鈕標籤筆刷，停用時維持白色。
`Nvt.Shape.RoundCornerRadius` 讓外框在 Pill 與 Square 均保持圓形。
標籤間距、列高、換行、焦點框、轉場、停用選取與 `compact` class 均遵循核取方塊規則。
單選按鈕使用選項狀態表中的勾選與未勾選狀態。

選取行為由 Avalonia 管理，不新增自訂控制項、行為或鍵盤處理器。
未命名群組以父容器為範圍；相同 `GroupName` 可跨同一根節點內的不同面板分組。
Avalonia 12.1.1 需由宿主設定 `XYFocus.NavigationModes="Keyboard"`，方向鍵才會在一般 `StackPanel` 中移動焦點。
方向鍵僅移動焦點，不改變選取。Space 選取目前焦點的單選按鈕，不會取消選取。
此行為遵循 [Avalonia 方向焦點導覽](https://docs.avaloniaui.net/docs/input-interaction/focus)，並由選項測試記錄原生結果。
無障礙名稱與原生自動化控制項類型維持有效。

### RadioButton 採用步驟

1. 在 Fluent 後載入 `ChoiceStyles.axaml`，並合併主題 token。
2. 相關選項放入 `StackPanel`，或保留既有命名群組的 `GroupName`。
3. 繫結 `IsChecked`，並保留標籤、命令與無障礙名稱。
4. 移除本機選項模板、外框尺寸、圓點尺寸、顏色、圓角與固定卡片高度。
5. 採用後驗證群組範圍與方向鍵導覽。

採用此家族時，以共用選項列取代按鈕式單選導覽、篩選模板與高卡片。
共用 20/10 DIP 指示尺寸取代本機 18/8 DIP 外框與圓點。

```xml
<StackPanel>
  <RadioButton Content="Standard review" GroupName="Review" IsChecked="True" />
  <RadioButton Content="Extended review" GroupName="Review" />
</StackPanel>
```

`ChoiceStylesRenderer` 以 headless 方式檢查配置，僅在設定 `NVT_CHOICE_IMAGES_DIR` 時寫入圖片。
輸出 `choice-light.png`、`choice-dark.png`、`choice-square-light.png` 與 `choice-before-light.png`，每張寬 1200 像素、比例為 100%。
比較圖將 Fluent 與 Core 控制項並排呈現。
測試涵蓋所有狀態、對比、列幾何、換行、原生操作、執行期字典與形狀、無障礙及減少動態效果。

## 控制項改版驗證

本次只修改樣式與資源，沒有公開 C# API 變更。
在 Fluent 後載入既有家族樣式；`ThemeTokens.axaml` 自動引入 `ControlTokens.axaml`。
移除衝突的本機幾何、色盤、列填色、握柄與焦點樣式，保留應用邏輯與原生鍵盤行為。

ListBoxItem、ComboBoxItem、Choice 列與 `toggleSoft` 共用選取底色。勾選的 MenuItem 沒有底色。
List、Tab、Form 與 Toggle 公開筆刷鍵保留；選取值動態跟隨應用程式主色，不需覆寫家族 token。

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

下列新配色使用 WCAG 相對亮度、不透明 sRGB 色彩，適用兩種形狀；數值取三位小數。
文字保留 4.5:1、啟用外框與焦點保留 3:1；既有測試對比下限不變。
裝飾分隔線與停用 splitter 提示依設計刻意變淡，不承載文字或啟用控制項辨識。

| Contrast | Light | Dark |
| --- | --- | --- |
| 選取：文字、圖示與標記 | 7.342:1 | 8.370:1 |
| 選取：Choice 標籤 | 13.595:1 | 12.030:1 |
| 選取：Choice 外框 | 4.477:1 | 4.725:1 |
| 選取：淡色列焦點 | 5.067:1 | 6.644:1 |
| 選取滑過：文字、圖示與標記 | 8.059:1 | 8.867:1 |
| 選取滑過：Choice 標籤 | 14.924:1 | 12.744:1 |
| 選取滑過：Choice 外框 | 6.516:1 | 6.683:1 |
| 選取滑過：淡色列焦點 | 5.562:1 | 7.039:1 |
| 選取按下：文字、圖示與標記 | 7.698:1 | 7.876:1 |
| 選取按下：Choice 標籤 | 14.254:1 | 11.320:1 |
| 選取按下：Choice 外框 | 6.223:1 | 5.937:1 |
| 選取按下：淡色列焦點 | 5.312:1 | 6.252:1 |
| Choice 標籤／靜止 | 17.063:1 | 15.737:1 |
| Choice 外框／靜止 | 3.838:1 | 3.959:1 |
| Choice 焦點／靜止 | 6.359:1 | 8.692:1 |
| Choice 標籤／滑過 | 14.025:1 | 12.229:1 |
| Choice 外框／滑過 | 5.953:1 | 8.237:1 |
| Choice 焦點／滑過 | 5.227:1 | 6.754:1 |
| Choice 標籤／按下 | 11.078:1 | 8.914:1 |
| Choice 外框／按下 | 11.078:1 | 8.520:1 |
| Choice 焦點／按下 | 4.129:1 | 4.923:1 |
| Choice 停用文字與外框／列 | 4.358:1 | 4.599:1 |
| Expander 靜止文字與箭頭 | 13.982:1 | 12.766:1 |
| Expander 滑過文字與箭頭 | 11.492:1 | 9.920:1 |
| Expander 按下文字與箭頭 | 11.619:1 | 8.914:1 |
| Expander 停用文字與箭頭 | 4.794:1 | 5.997:1 |
| Expander 容器／表面（裝飾） | 1.485:1 | 1.713:1 |
| 分隔線與內容交界／表面（裝飾） | 1.233:1 | 1.414:1 |
| 進度指示器／軌道 | 3.960:1 | 4.067:1 |
| 進度指示器／表面 | 5.879:1 | 6.968:1 |
| 停用進度指示器／軌道 | 3.071:1 | 3.026:1 |
| Splitter 靜止握柄／表面 | 4.015:1 | 4.462:1 |
| Splitter 滑過握柄／表面 | 5.879:1 | 6.968:1 |
| Splitter 按下線條與握柄／表面 | 7.794:1 | 9.303:1 |
| Splitter 停用線條與握柄／表面（非互動） | 1.485:1 | 1.713:1 |
| 實心選取按下主按鈕標籤符號 | 9.457:1 | 11.157:1 |
| Switch 按下主按鈕標籤旋鈕 | 9.457:1 | 11.157:1 |

Expander 標頭與選項列的按下底色是 `Nvt.Interaction.PressedFillBrush`（`#C9CCD0` / `#434A57`）。標頭文字在其上為 11.619:1 / 8.914:1。
Expander 按下文字維持 Light `#0B1220`、Dark 白色；Choice 標籤在各選取狀態保留原有文字色。
選取文字混合為 `#113D9D`／`#BEDAFB`；淡色列焦點維持 `#1557C0`／`#8FC5FF`。
選取前景由強主色混向強文字色，以原有強度跟隨主色，不改變全域色票。
本次要求 section 保留 44 DIP，因此未採用審查的 40 DIP 建議。
本次不新增平面圖示角色；既有 Toggle 角色保留幾何。實心按下底色混入 20% 強文字色，與滑入保持差異。

新增的 `RenderRedesign*` 測試沿用家族環境變數，輸出 `<control>-<pill|square>-<light|dark>.png`。
`separator.png` 同時展示兩個主題，標示 "Not affected by shape"。
每張圖寬 1200 像素、英文標籤、縮放一倍，檔案小於一 MB。
進度圖展示靜止的不確定進度占位狀態。ProgressBar 與 Separator 不適用互動狀態。
每個指定控制項、所有 Toggle 角色與 ComboBoxItem 均有獨立執行期測試，且不替換模板。
仍需業主檢視真實 popup 定位、150 毫秒動作、繁中長標籤與應用組合畫面。

### 導入後幾何 token

以下預設值在兩種形狀與主題中相同。形狀相關圓角仍列於上方形狀 token 表。

凍結的父版本為儲存庫 `Dennis40816/nvt_fw_core`，commit ref 為 `c6c50c1c26b428f1c81d2397515feab3ff0e28fa`（完整 SHA）。
被取代的固定值來自 `src/Nvt.Core.Avalonia/Theme` 下的檔案：

- `ChoiceStyles.axaml` 與 `DividerStyles.axaml`。
- `ExpanderStyles.axaml` 與 `ListStyles.axaml`。
- `MenuStyles.axaml` 與 `ToggleStyles.axaml`。

凍結的圖表集包含 45 張重新設計圖表：

- `checkbox`、`radiobutton`、`list` 與 `combobox`。
- `menu`、`contextmenu`、`expander` 與 `progressbar`。
- `gridsplitter`、`switch` 與 `toggle`。

每個名稱有四張圖：`<control>-pill-light.png`、`<control>-pill-dark.png`、`<control>-square-light.png` 與 `<control>-square-dark.png`。
另一張為 `separator.png`，同時展示兩種主題，且不受形狀影響。

原生 `ToggleSwitch` 只有在勾選狀態改變後，才會將旋鈕移至新的 `Nvt.Toggle.SwitchKnobTravel` 位置。
變更此 token 會立即更新旋鈕畫布寬度，但旋鈕會保留原位置，直到下一次切換。
compact 開關的 `Nvt.Toggle.CompactSwitchKnobTravel` 也是如此。
`compact` 與預設開關共用 `Nvt.Toggle.SwitchKnobMargin` 與 `Nvt.Toggle.SwitchKnobTopOffset`。宿主改其中任何一個時，兩種尺寸都要檢查。

| Token | Pill 預設值 | Square 預設值 |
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

請參閱 [導入後微調指南](../post-adoption-tuning.zh-TW.md)，了解 token 歸屬、共用調整、對比檢查與控制項圖表輸出。

## Astra 表單與頁籤

表單與頁籤現在共用柔和的 Astra 控制項外觀。本次新增樣式與 token，不變更公開 C# API。

在 Fluent 之後載入 `FormStyles.axaml` 與 `TabStyles.axaml`。ComboBox 彈出項目仍載入 `ListStyles.axaml`。
`ThemeTokens.axaml` 自動合併 `FormTokens.axaml` 與 `TabTokens.axaml`。
載入這些樣式之前，必須先將 `ThemeTokens` 合併至應用程式層級資源。
`Nvt.Form.StateTransitionDuration` 與 `Nvt.Tab.StateTransitionDuration` 使用載入時的 `StaticResource` 值。
執行期覆寫 token 不會改變既有轉場時間。重新載入樣式才能套用新的時間。

`FormStyles` 全域套用至 TextBox、NumericUpDown 與 ComboBox，也涵蓋其他控制項範本內的 TextBox。
內嵌 TextBox 可加上 `formEmbedded`，保留原生範本並將最小高度設為零。
其他表單 setter 仍會套用。可編輯 ComboBox 使用此類別；NumericUpDown 則刻意保留 Core 輸入範本。
Tab 導覽直接到達可編輯 ComboBox 的輸入框，保留原生焦點轉交會遺失的鍵盤焦點可見狀態。
TextBox 繼承 `FontFamily`，因此等寬編輯器可在祖先設定字型。
`AcceptsReturn=True` 使用頂端對齊，兩種形狀皆採 6 DIP 圓角與 10 DIP 焦點圓角。
32 DIP 最小高度允許編輯器增高。
TextBox、NumericUpDown、ComboBox 與 TabItem 使用 `UseLayoutRounding=False`，保留精確的焦點外距與微調幾何。
非整數 DPI 下，邊框與文字可能較柔和，因為邊界不會捨入至實體像素。

- TextBox 使用柔和填色、32 DIP 最小列高與原生文字編輯呈現器。
- NumericUpDown 共用外框，內含無邊框輸入框與兩個緊湊的微調按鈕。
- ComboBox 的關閉欄位採用相同外觀，展開時使用按下填色。彈出項目保留 List 外觀。
- TabControl 新增柔和頁籤列。TabItem 採用柔和選取填色，並在內容方向顯示選取指示線。
- 控制項支援一般、滑入、按下或展開、鍵盤焦點、停用，以及執行期 Pill／Square 切換。

在 TabControl 或個別 TabItem 加上 `marked`，即可啟用[標記式選取](#標記式選取)。
選取頁籤不填色。滑入與按下只加上中性疊色。既有指示條使用 `NfcAccentBrush`，選取文字使用 `NfcAccentStrongBrush`。
停用時背景透明。停用且選取時，指示條保留並使用 `NfcTextDisabledBrush`。

TextBox 與 NumericUpDown 保留原生 `IsReadOnly` 行為。
唯讀會抑制滑入填色與邊框。錯誤狀態保留唯讀填色，並使用錯誤邊框。
TextBox 與 NumericUpDown 的可編輯區域不會取得 `:pressed`，因此沒有按下填色。只有 ComboBox 與微調按鈕使用按下填色。
ComboBox 沒有原生唯讀屬性。`readOnly` 類別只提供唯讀視覺狀態。
採用端負責限制選取。樣式保留原生鍵盤行為。

在任一表單控制項加上 `error`，即可使用 `Nvt.Form.ErrorBorderBrush`。
原生 `:error` 驗證狀態也使用此 token。錯誤邊框優先於滑入、焦點、唯讀與停用邊框。
焦點只顯示一道 2 DIP 外環，與控制項相隔 2 DIP。滑鼠焦點與停用控制項不顯示外環。
數值輸入的焦點環包住整個微調控制項。驗證呈現器仍保留，且不裁切外環。
控制項本身或祖先的 `reducedMotion` 類別會停用色彩轉場。

表單是 Core 原創設計，從 NFH 外觀取用緊湊欄位列、無邊框數值輸入與小型微調目標的設計意圖。
頁籤是 Core 原創設計，從 NFH 外觀取用中性頁籤列與明確選取狀態的設計意圖。
Core 使用自己的名稱與色盤。
採用端移除重複的欄位尺寸、關閉選單、微調按鈕、頁籤列、指示線與焦點樣式。
保留資料繫結、驗證、命令、無障礙名稱與既有彈出項目邏輯。

### 表單與頁籤色盤 token

Pill 與 Square 使用相同色盤預設值。別名重用既有筆刷，沒有新增色彩常值。
調整主題時，請一起替換整組控制項家族色盤。

| Token | Light | Dark | 別名來源 |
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

### 表單與頁籤幾何 token

以下新預設值在 Light 與 Dark 相同。內層輸入框保持零圓角，形狀由外框統一負責。
控制項與頁籤列重用 `Nvt.Shape.ControlCornerRadius` 和 `Nvt.Shape.GroupCornerRadius`：Pill 999，Square 6。
焦點重用 `Nvt.Shape.FocusCornerRadius`：Pill 999，Square 10。
外環厚度與外側邊距重用 `Nvt.Focus.RingThickness` 和 `Nvt.Controls.FocusRingMargin`。

調整數值控制項時，請同步調整 `SpinnerWidth`、`BorderThickness`、`InnerFocusOffset` 和 `LeftSpinnerFocusOffset`。
左側位移為微調寬度加邊框內縮後的負值。兩個 15 DIP 按鈕可放入 32 DIP 欄位。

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

### 表單與頁籤對比

這些配對沿用既有 37 組表格的 WCAG 相對亮度方法，使用不透明 sRGB 色彩。
比值適用兩種形狀，四捨五入至小數點後三位。
啟用文字維持 4.5:1。停用文字、邊框、有效指示線與焦點環維持 3:1。
共用選取文字與焦點配對保留既有實測比值。
`FormsContrastTests` 會在兩種形狀與主題下，以編譯後資源量測所有配對。

| 對比配對 | Light | Dark |
| --- | --- | --- |
| 表單文字、插入點與微調圖示／一般／唯讀 | 13.982:1 | 12.766:1 |
| 表單提示文字／一般／唯讀 | 6.027:1 | 7.006:1 |
| 表單邊框／一般／唯讀 | 3.838:1 | 3.959:1 |
| 表單錯誤邊框／一般／唯讀 | 4.587:1 | 4.212:1 |
| 表單焦點環／一般／唯讀 | 6.359:1 | 8.692:1 |
| 表單文字、插入點與微調圖示／滑入 | 11.492:1 | 9.920:1 |
| 表單提示文字／滑入 | 4.954:1 | 5.444:1 |
| 表單邊框／滑入 | 5.953:1 | 8.237:1 |
| 表單錯誤邊框／滑入 | 3.770:1 | 3.274:1 |
| 表單焦點環／滑入 | 5.227:1 | 6.754:1 |
| 表單文字、插入點與微調圖示／按下／展開 | 10.642:1 | 9.213:1 |
| 表單提示文字／按下／展開 | 4.588:1 | 5.056:1 |
| 表單邊框／按下／展開 | 12.988:1 | 10.856:1 |
| 表單錯誤邊框／按下／展開 | 3.492:1 | 3.040:1 |
| 表單焦點環／按下／展開 | 4.840:1 | 6.273:1 |
| 表單停用文字、提示、邊框與微調圖示 | 4.358:1 | 4.599:1 |
| 表單錯誤邊框／停用填色 | 4.587:1 | 4.212:1 |
| 表單反白文字 | 7.342:1 | 8.370:1 |
| 表單與頁籤焦點環／應用程式 | 6.073:1 | 10.341:1 |
| 表單一般邊框／應用程式 | 3.665:1 | 4.710:1 |
| 表單滑入邊框／應用程式 | 6.917:1 | 12.611:1 |
| 表單按下邊框／應用程式 | 16.296:1 | 17.895:1 |
| 表單錯誤邊框／應用程式 | 4.381:1 | 5.012:1 |
| 表單停用邊框／應用程式 | 4.162:1 | 5.471:1 |
| 表單與頁籤焦點環／表面 | 6.653:1 | 9.798:1 |
| 表單一般邊框／表面 | 4.015:1 | 4.462:1 |
| 表單滑入邊框／表面 | 7.578:1 | 11.948:1 |
| 表單按下邊框／表面 | 17.853:1 | 16.955:1 |
| 表單錯誤邊框／表面 | 4.800:1 | 4.748:1 |
| 表單停用邊框／表面 | 4.559:1 | 5.184:1 |
| 頁籤文字／一般 | 7.243:1 | 10.600:1 |
| 頁籤焦點環／一般 | 6.359:1 | 8.692:1 |
| 頁籤文字／滑入 | 9.439:1 | 7.242:1 |
| 頁籤焦點環／滑入 | 4.293:1 | 4.931:1 |
| 頁籤文字／按下 | 10.627:1 | 7.538:1 |
| 頁籤焦點環／按下 | 3.960:1 | 4.356:1 |
| 頁籤文字與指示線／選取 | 7.342:1 | 8.370:1 |
| 頁籤焦點環／選取 | 5.067:1 | 6.644:1 |
| 頁籤文字與指示線／選取滑入 | 8.059:1 | 8.867:1 |
| 頁籤焦點環／選取滑入 | 5.562:1 | 7.039:1 |
| 頁籤文字與指示線／選取按下 | 7.698:1 | 7.876:1 |
| 頁籤焦點環／選取按下 | 5.312:1 | 6.252:1 |
| 頁籤文字／停用 | 4.358:1 | 4.599:1 |
| 頁籤文字與指示線／選取停用 | 3.582:1 | 3.574:1 |

## 文字樣式類別

`TextStyles.axaml` 提供可選用的 TextBlock 文字角色，也適用其 SelectableTextBlock 子類別。
每個類別都從既有 `Nvt.Font.<Role>.*` token 設定字型家族、大小與字重。
一般角色前景為 `NfcTextBrush`；僅啟用、已勾選且不帶 `danger` 的 `toggleSegment`、`toggleTab`、`toggleIcon` 內文字（含 `muted`）沿用控制項前景，維持實心標籤可讀性。
另外加上 `muted`，只將前景改為 `NfcTextMutedBrush`。
這些類別套用至任何符合的 TextBlock，也包含其他控制項範本內的文字。List、ComboBox 項目、Tab、Choice 與 `toggleSoft` 保留既有文字 class 行為。
既有 `title`、`body`、`caption` 或 `muted` 等同名類別可能因此與這些樣式衝突。

這些角色需要 `Nvt.Core.Fonts` 套件及其資源。
參考 `Nvt.Core.Fonts`，在載入文字樣式之前合併 `FontRoles.axaml`，並在 Fluent 之後載入 `TextStyles.axaml`。
依 [Fonts 模組](Fonts.zh-TW.md) 使用 `WithNvtCoreFonts()` 設定既有中文後備字型。
樣式不需要新的字型註冊或公開 C# API。
採用後移除重複的本機文字角色樣式。

類別不設定行高，也不改動未加類別的 TextBlock、SelectableTextBlock 與 Label 預設值。
每個文字控制項使用一個角色類別，需要時再搭配 `muted`。
H1 至 H3 階層規則不在本次變更範圍。

| 類別 | 角色 token 前綴 | 字型家族 | 大小 | 字重 |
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

角色後綴為 `Family`（FontFamily）、`Size`（double）與 `Weight`（FontWeight）。

| 前景 token | Light | Dark |
| --- | --- | --- |
| `NfcTextBrush` | `#1E293B` | `#E2E8F0` |
| `NfcTextMutedBrush` | `#526176` | `#A1AEC2` |

這些文字配對沿用相同 sRGB 方法，兩種形狀皆維持 4.5:1 文字門檻。

| 對比配對 | Light | Dark |
| --- | --- | --- |
| 所有文字類別／應用程式 | 13.353:1 | 15.188:1 |
| muted 類別／應用程式 | 5.756:1 | 8.335:1 |
| 所有文字類別／表面 | 14.629:1 | 14.390:1 |
| muted 類別／表面 | 6.306:1 | 7.897:1 |
| 所有文字類別／柔和表面 | 13.982:1 | 12.766:1 |
| muted 類別／柔和表面 | 6.027:1 | 7.006:1 |
| 所有文字類別／滑入填色 | 11.492:1 | 9.920:1 |
| muted 類別／滑入填色 | 4.954:1 | 5.444:1 |
| 所有文字類別／按下填色 | 10.642:1 | 9.213:1 |
| muted 類別／按下填色 | 4.588:1 | 5.056:1 |
| 所有文字類別／選取填色 | 11.140:1 | 9.758:1 |
| muted 類別／選取填色 | 4.802:1 | 5.355:1 |
| 所有文字類別／選取滑入填色 | 12.229:1 | 10.338:1 |
| muted 類別／選取滑入填色 | 5.271:1 | 5.673:1 |
| 所有文字類別／選取按下填色 | 11.680:1 | 9.182:1 |
| muted 類別／選取按下填色 | 5.035:1 | 5.039:1 |

### 渲染與檢閱

執行新增的 renderer 測試前，先設定 `NVT_FORMS_IMAGES_DIR`。
`FormStylesRenderer`、`TabStylesRenderer` 和 `TextStylesRenderer` 以合成資料輸出英文圖表。
控制項圖表使用 `<control>-<pill|square>-<light|dark>.png`。
文字圖表使用 `textstyles-light.png` 與 `textstyles-dark.png`。
Fluent 比較圖使用 `forms-before-light.png` 與 `tabs-before-light.png`。
每張圖寬 1200 像素、比例為一，且小於一 MB。

測試涵蓋執行期圓角、token 幾何、錯誤優先順序、僅鍵盤顯示且不裁切的焦點環、原生編輯、微調、頁籤導覽與字型角色三項設定。
擁有者仍需檢閱實際應用程式的彈出位置、150 ms 動態轉場、長繁體中文內容與頁面組合。
ComboBox 測試涵蓋關閉欄位、可編輯輸入框與原生驗證幾何。唯讀視覺類別不會限制選取。
token 歸屬與驗證流程請參閱 [導入後微調指南](../post-adoption-tuning.zh-TW.md)。

## 互動狀態

滑入、按下與勾選的底色讀取下列 token。底色分兩種。

- 半透明層是帶 alpha 的色調，會隨底下的表面改變。靜止時沒有底色的控制項使用它：flat 與 floating 的 ghost 按鈕、toggle tab 與 soft toggle、清單與選單項目，以及已勾選的 Console 搜尋旗標。套用色調的按鈕改用不透明的[衍生色調 token](#衍生色調-token)。
- 不透明合成色是同一色調疊在 `NfcSurfaceBrush` 上的結果。靜止時有不透明底色的控制項使用它：floating 的 neutral、chip、icon 按鈕，toggle 的 icon 與 segment，以及按下中的勾選按鈕。
- 淡入淡出的兩端必須 RGB 相同，或兩端都是不透明色。透明的靜止色帶著它要淡入的底色的 RGB，所以不會經過白色。`Nvt.Toggle.SegmentRestBrush` 就是 alpha 為 0 的 segment 群組表面色。測試會在每段淡入的 25%、50%、75% 取樣 14 種控制項，任何一格超出兩端範圍就失敗。

會淡入半透明底色的控制項，靜止時使用 `Nvt.Interaction.RestBrush`（alpha 為 0 的同一色調），所以淡入只改變 alpha，不會經過白色。套用色調的按鈕靜止時使用自己的 `Nvt.Button.<Tone>.RestBrush`，理由相同。

| Token | Light | Dark | 用途 |
| --- | --- | --- | --- |
| `Nvt.Interaction.RestBrush` | `#001E293B` | `#00E2E8F0` | flat 與 floating ghost 按鈕、toggle、tab、清單與選單項目的靜止底色。RGB 與滑入層相同，alpha 為 0。 |
| `Nvt.Interaction.HoverBrush` | `#331E293B` | `#33E2E8F0` | flat 與 floating ghost 按鈕、toggle、tab、清單與選單項目的滑入層（20%）。模式 None 下，選項列與 Expander 標頭也使用它。 |
| `Nvt.Interaction.PressedBrush` | `#3D1E293B` | `#3DE2E8F0` | 同一批控制項的按下層（24%）。 |
| `Nvt.Interaction.HoverFillBrush` | `#D2D4D8` | `#3B424F` | floating 的 neutral、chip、icon 按鈕與 toggle icon 的滑入底色。為滑入層疊在 `NfcSurfaceBrush` 上的結果。 |
| `Nvt.Interaction.PressedFillBrush` | `#C9CCD0` | `#434A57` | floating 的 neutral、chip、icon 按鈕、勾選按鈕、選項列與 Expander 標頭的按下底色。為按下層疊在 `NfcSurfaceBrush` 上的結果。 |
| `Nvt.Form.PressedFillBrush` | `#D3DDE8` | `#2A3B53` | ComboBox（按下與展開）與 NumericUpDown 微調按鈕的按下底色。placeholder 文字維持 4.5:1，錯誤框線維持 3:1。 |
| `NfcSelectionSurfaceBrush` | `#DCE5EF` | `#26364D` | Soft 模式下選項列、Expander 標頭與表單欄位的滑入底色，以及作用中 flat ghost 按鈕的滑入底色。原為 `#E8EEF5` / `#1E293B`。 |
| `Nvt.Controls.SelectedBrush` | `#D5E1FB` | `#223755` | 勾選與選取淡色底：由表面混向工具主色，Light 為 18%、Dark 為 22%。 |
| `Nvt.Controls.SelectedRestBrush` | `#00E3EBFC` | `#0020334F` | 模式 None 下，已勾選選項列的靜止底色。RGB 與選取滑入底色相同，alpha 為 0。 |
| `Nvt.Toggle.RestBrush` | `Nvt.Interaction.RestBrush` | `Nvt.Interaction.RestBrush` | toggle 與 toggle tab 的靜止底色。 |
| `Nvt.Toggle.SegmentRestBrush` | `#00DCE5EF` | `#0026364D` | segment 的靜止底色。為 alpha 0 的 segment 群組表面色，淡入 `NfcSurfaceSubtleBrush` 時不會超出範圍。 |
| `Nvt.Tab.FillBrush` | `Nvt.Interaction.RestBrush` | `Nvt.Interaction.RestBrush` | tab 的靜止底色。原為 `#00FFFFFF`，淡入時會經過白色。 |
| `Nvt.Console.LinkUnderlineBrush` | `NfcBorderBrush` | `NfcBorderBrush` | Console 連結的閒置底線。 |
| `Nvt.Menu.PopupMaxHeight` | 368 | 368 | 右鍵選單與選單 flyout 的高度上限。更高的選單改為捲動。 |

Core 的樣式不再讀取 `NfcSecondaryActionPressedBrush`。這個 key 保留，所以覆寫它的宿主程式仍可運作。

- 已勾選的選單列沒有底色，只用勾號表示狀態。選單列在滑入、鍵盤焦點與子選單展開時填色，不再因 `:selected` 填色。
- flyout 開啟中的按鈕保持單一的作用中底色（`:flyout-open`）。
- 已勾選的 soft toggle 畫 1 DIP 的強調色外框。滑入時外框變成 2 DIP 的 `NfcAccentStrongBrush`。
- `ContextMenu` 與 `MenuFlyoutPresenter` 共用一個彈出樣板。presenter 沒有可取得焦點的捲動箭頭。

在兩種主題下，狀態底色上最低的文字對比，Light 為 4.511:1、Dark 為 5.312:1，閒置連結底線維持 3.076:1。選取淡色底對承載表面的最低分離度為 1.255:1／1.308:1，保留既有 1.2:1／1.25:1 下限。文字維持 4.5:1，圖形維持 3:1。

標準焦點環（`Nvt.Focus.RingBrush`）的對比如下（Light / Dark）：

| 底色 | 焦點環對比 |
| --- | --- |
| `NfcSelectionSurfaceBrush` | 3.879:1 / 4.658:1 |
| `Nvt.Controls.SelectedBrush` | 3.760:1 / 4.582:1 |
| `Nvt.Interaction.HoverFillBrush` | 3.327:1 / 3.849:1 |
| `Nvt.Interaction.PressedFillBrush` | 3.064:1 / 3.395:1 |
| `NfcSurfaceSubtleBrush` 上的滑入層 | 3.186:1 / 3.401:1 |
| `NfcSurfaceSubtleBrush` 上的按下層 | 2.939:1 / 3.004:1 |

有一個值低於 3:1：Light 主題下 `NfcSurfaceSubtleBrush` 上的按下層。只有控制項在底色內顯示鍵盤焦點環、同時又被滑鼠按住時才會遇到。

下列表格記錄 `core-v0.9.7` 之前的中性疊色調整。當時較深的滑入底色降低了部分先前的保證值。較舊表格中讀取滑入底色或選取底色的列，已依當時數值重新計算。變化最大的配對如下：

| 配對 | 之前 | 之後（Light / Dark） |
| --- | --- | --- |
| Expander 標頭文字，啟用狀態 | 12.525 / 11.866 | 11.492 / 9.920 |
| 選項啟用標籤 | 14.328 / 11.215 | 13.513 / 11.215 |
| 選項停用標籤 | 3.698 / 3.783 | 3.582 / 3.574 |
| 選項指示框外框，所有狀態 | 3.257 / 3.256 | 3.154 / 3.076 |
| 選項與選取列的焦點框 | 5.340 / 6.194 | 5.036 / 6.194 |
| 選取清單文字，靜止 | 8.759 / 10.216 | 7.363 / 8.582 |

較強的按下底色與半透明滑入層讓下列配對再次降低（Light / Dark）：

| 配對 | 之前 | 之後 |
| --- | --- | --- |
| 選項標籤，按下 | 14.482 / 12.945 | 11.078 / 8.914 |
| 選項標籤，模式 None 的滑入 | 14.025 / 12.229 | 12.029 / 10.105 |
| 選項焦點環，按下 | 5.397 / 7.150 | 4.129 / 4.923 |
| Expander 標頭文字，按下 | 12.611 / 11.884 | 11.619 / 8.914 |
| Expander 標頭文字，模式 None 的滑入 | 11.492 / 9.920 | 9.856 / 8.197 |
| 表單 placeholder，按下 | 5.115 / 5.763 | 4.588 / 5.056 |
| 表單文字，按下 | 11.866 / 10.501 | 10.642 / 9.213 |
| 頁籤文字，滑入 | 11.492 / 9.920 | 9.439 / 7.242 |
| 頁籤焦點環，按下 | 5.397 / 7.150 | 3.960 / 4.356 |

## 靜止填色設定

`ThemeRestFill.Soft` 為預設值，保留目前外觀。
`ThemeRestFill.None` 隱藏 CheckBox 與 RadioButton 的列填色，包含已勾選、不確定與停用狀態。
它也隱藏 Expander 標題的靜止與停用填色。
滑入與按下填色、鍵盤焦點環、指示器顏色及整列點擊區域皆保持不變。
選取的 List 列、輸入欄位、切換按鈕、開關、進度軌道及 Expander 容器表面皆保持不變。

新增的 API 位於 `Nvt.Core.Avalonia.Theme`：

```csharp
public enum ThemeRestFill { Soft, None }
public static class ThemeRestFills
public static void SetRestFill(IResourceDictionary resources, ThemeRestFill fill)
```

在 UI 執行緒呼叫 `ThemeRestFills.SetRestFill`，傳入應用程式、視窗或子樹的資源。
若 `ThemeTokens.axaml` 合併在同一資源根節點，請先合併它，再呼叫此方法。
方法替換一個靜止填色 `ResourceInclude`，保留其他字典及形狀設定。
只辨識絕對 `avares://` 靜止填色來源。加入 include 前，請先解析相對路徑。Avalonia 不公開 include 的基底 URI。
null 資源、未定義列舉值及背景執行緒呼叫都會在修改資源前擲回例外。
執行緒檢查是對資源字典呼叫 `AvaloniaObject.VerifyAccess`；字典不是 `AvaloniaObject` 時，改對 `Application.Current` 呼叫。背景執行緒呼叫會擲回 `InvalidOperationException`。
已附加控制項透過動態資源更新，不替換範本。
控制項採用最近一層明確指定的設定。若應用程式使用 `None`，在視窗或子樹指定 `Soft` 就能恢復該範圍內的選項列與標題填色。範圍外的同層控制項仍沿用原本繼承的設定。
切換主題或形狀仍保留所選填色模式。

```csharp
using Nvt.Core.Avalonia.Theme;
ThemeRestFills.SetRestFill(Avalonia.Application.Current!.Resources, ThemeRestFill.None);
ThemeRestFills.SetRestFill(Avalonia.Application.Current!.Resources, ThemeRestFill.Soft);
```

`RestFillSoft.axaml` 與 `RestFillNone.axaml` 分別將字串 token `Nvt.Controls.RestFillMode` 設為 `Soft` 與 `None`。`ControlTokens.axaml` 的預設值為 `Soft`。
`Nvt.Controls.RestFillMode` 為內部 token。只有完全相同的字串 `None` 會生效；其他任何值皆代表 Soft。
請只透過 `SetRestFill` 變更它。
後合併的字典在兩種主題下都會覆寫預設值。
Choice 列與 Expander 標題把該模式放在 `Tag`。針對 `Tag=None` 的 selector 讓靜止與停用填色變透明，且排在滑入與按下樣式之前，所以那兩個狀態仍然優先。
Soft 路徑就是基準路徑：列與標題仍動態讀取 `NfcSurfaceSubtleBrush` 與 `Nvt.Controls.SelectedBrush`。應用程式或視窗層級的色票覆寫，包含首次使用後才設定的，仍會生效。

| Token | Soft | None |
| --- | --- | --- |
| `Nvt.Controls.RestFillMode` | `Soft` | `None` |

Soft 特徵測試與 65 張像素比對所用的凍結基準：儲存庫 `Dennis40816/nvt_fw_core`，分支 `feature/core/controls-forms-tabs`，完整 commit `98f4e3a53c6d0075da693438bca6deb20f54af33`。受影響檔案為 `src/Nvt.Core.Avalonia/Theme/ChoiceStyles.axaml`、`src/Nvt.Core.Avalonia/Theme/ControlTokens.axaml` 與 `src/Nvt.Core.Avalonia/Theme/ExpanderStyles.axaml`。
`SoftFillsFollowPaletteOverridesAtTheWindow` 釘住動態色票查找。靜止填色功能導入時，65 張圖以明確 Soft 模式重繪，並與該基準逐像素比對：差異像素為 0。這項歷史結果早於 `core-v0.9.7` 的主色混合調整。

### 靜止填色對比

`PaintedSurfaceContrastPreservesDocumentedLevels` 在兩種形狀、主題及模式下，從已附加控制項測量 8,232 組配對。
透明筆刷先顯露實際下方表面，再計算相對亮度。
Pill 與 Square 分別測量且結果相同；下表每一列均適用於兩種形狀。
下表使用 Choice 下方及 Expander 容器內的 `NfcSurfaceBrush`。
測試另驗證 Choice 下方的應用程式、柔和、選取及按下表面。
既有測試保留歷史數值下限，並容許小數點後三位的捨入誤差。啟用 Dark 符號／指示器固定最低值由 7.794:1（深藍底白色）改為計算所得的 7.355:1（主色底深色主按鈕標籤），其 4.5:1 下限不變。其他固定最低值全部保留。
啟用文字及符號維持 4.5:1；停用文字及符號、指示器輪廓與焦點環維持 3:1。
None 模式不需修正任何對比 token。

靜止數值也適用於鍵盤焦點狀態，焦點不改變填色。
已勾選及不確定 CheckBox 與已勾選 RadioButton 的顏色配對相同。
停用列不分選取狀態皆共用填色，且不顯示焦點環。
選取指示器的邊界可與內部填色相同；輪廓對比以列為背景，符號則以指示器填色為背景。
容器邊界與分隔線保留既有裝飾性對比，不承載文字或作用中控制項識別。

| 配對（Pill 與 Square） | Soft Light | Soft Dark | None Light | None Dark |
| --- | ---: | ---: | ---: | ---: |
| 未勾選 靜止 文字／列 | 17.063:1 | 15.737:1 | 17.853:1 | 17.740:1 |
| 未勾選 靜止 指示器邊界／列 | 3.838:1 | 3.959:1 | 4.015:1 | 4.462:1 |
| 未勾選 靜止 焦點／列 | 6.359:1 | 8.692:1 | 6.653:1 | 9.798:1 |
| 未勾選 滑入 文字／列 | 14.025:1 | 12.229:1 | 12.029:1 | 10.105:1 |
| 未勾選 滑入 指示器邊界／列 | 5.953:1 | 8.237:1 | 5.106:1 | 6.806:1 |
| 未勾選 滑入 焦點／列 | 5.227:1 | 6.754:1 | 4.483:1 | 5.581:1 |
| 未勾選 按下 文字／列 | 11.078:1 | 8.914:1 | 11.078:1 | 8.914:1 |
| 未勾選 按下 指示器邊界／列 | 11.078:1 | 8.520:1 | 11.078:1 | 8.520:1 |
| 未勾選 按下 焦點／列 | 4.129:1 | 4.923:1 | 4.129:1 | 4.923:1 |
| 已勾選／不確定 靜止 文字／列 | 13.595:1 | 12.030:1 | 17.853:1 | 17.740:1 |
| 已勾選／不確定 靜止 指示器邊界／列 | 4.477:1 | 4.725:1 | 5.879:1 | 6.968:1 |
| 已勾選／不確定 靜止 焦點／列 | 5.067:1 | 6.644:1 | 6.653:1 | 9.798:1 |
| 已勾選／不確定 滑入 文字／列 | 14.924:1 | 12.744:1 | 14.924:1 | 12.744:1 |
| 已勾選／不確定 滑入 指示器邊界／列 | 6.516:1 | 6.683:1 | 6.516:1 | 6.683:1 |
| 已勾選／不確定 滑入 焦點／列 | 5.562:1 | 7.039:1 | 5.562:1 | 7.039:1 |
| 已勾選／不確定 按下 文字／列 | 14.254:1 | 11.320:1 | 14.254:1 | 11.320:1 |
| 已勾選／不確定 按下 指示器邊界／列 | 6.223:1 | 5.937:1 | 6.223:1 | 5.937:1 |
| 已勾選／不確定 按下 焦點／列 | 5.312:1 | 6.252:1 | 5.312:1 | 6.252:1 |
| 停用 Choice 文字／列 | 4.358:1 | 4.599:1 | 4.559:1 | 5.184:1 |
| 停用 Choice 指示器邊界／列 | 4.358:1 | 4.599:1 | 4.559:1 | 5.184:1 |
| 未勾選 靜止 邊界／指示器填色 | 4.015:1 | 4.462:1 | 4.015:1 | 4.462:1 |
| 未勾選 滑入 邊界／指示器填色 | 7.243:1 | 10.600:1 | 7.243:1 | 10.600:1 |
| 未勾選 按下 邊界／指示器填色 | 14.025:1 | 11.688:1 | 14.025:1 | 11.688:1 |
| 未勾選 停用 邊界／指示器填色 | 4.358:1 | 4.599:1 | 4.358:1 | 4.599:1 |
| 已勾選／不確定 靜止 邊界／指示器填色 | 1.000:1 | 1.000:1 | 1.000:1 | 1.000:1 |
| 已勾選／不確定 滑入 邊界／指示器填色 | 1.000:1 | 1.000:1 | 1.000:1 | 1.000:1 |
| 已勾選／不確定 按下 邊界／指示器填色 | 1.213:1 | 1.136:1 | 1.213:1 | 1.136:1 |
| 已勾選／不確定 停用 邊界／指示器填色 | 1.000:1 | 1.000:1 | 1.000:1 | 1.000:1 |
| 已選取 靜止 符號／指示器填色 | 5.879:1 | 7.355:1 | 5.879:1 | 7.355:1 |
| 已選取 滑入 符號／指示器填色 | 7.794:1 | 9.819:1 | 7.794:1 | 9.819:1 |
| 已選取 按下 符號／指示器填色 | 9.457:1 | 11.157:1 | 9.457:1 | 11.157:1 |
| 已選取 停用 符號／指示器填色 | 4.559:1 | 3.422:1 | 4.559:1 | 3.422:1 |
| Choice 焦點／五種周圍表面（最低值） | 5.227:1 | 6.754:1 | 5.227:1 | 6.754:1 |
| Expander 靜止 文字與箭頭／標題 | 13.982:1 | 12.766:1 | 14.629:1 | 14.390:1 |
| Expander 滑入 文字與箭頭／標題 | 11.492:1 | 9.920:1 | 9.856:1 | 8.197:1 |
| Expander 按下 文字與箭頭／標題 | 11.619:1 | 8.914:1 | 11.619:1 | 8.914:1 |
| Expander 停用 文字與箭頭／標題 | 4.794:1 | 5.997:1 | 5.016:1 | 6.760:1 |
| Expander 靜止 焦點／標題 | 4.720:1 | 5.994:1 | 4.938:1 | 6.757:1 |
| Expander 滑入 焦點／標題 | 3.879:1 | 4.658:1 | 3.327:1 | 3.849:1 |
| Expander 按下 焦點／標題 | 3.064:1 | 3.395:1 | 3.064:1 | 3.395:1 |
| Expander 焦點／容器 | 4.938:1 | 6.757:1 | 4.938:1 | 6.757:1 |
| Expander 分隔線／容器（裝飾） | 1.233:1 | 1.414:1 | 1.233:1 | 1.414:1 |
| Expander 容器邊界／容器（裝飾） | 1.485:1 | 1.713:1 | 1.485:1 | 1.713:1 |
| Expander 容器邊界／頁面（裝飾） | 1.355:1 | 1.808:1 | 1.355:1 | 1.808:1 |

`RenderRestFillSoftReferences` 沿用既有 renderer，輸出全部 45 張重新設計圖及 20 張表單、頁籤與文字圖。
由於四個 ComboBox 檔名重複，兩組參考圖分別放在不同目錄。
`RenderRestFillNoneChoices` 與 `RenderRestFillNoneExpanders` 沿用既有狀態圖，並輸出到 `NVT_RESTFILL_NONE_IMAGES_DIR`，因此不會覆蓋 Soft 圖。
它們輸出 12 張英文圖，比例為 100%、寬度為 1200 像素，每張均小於一 MB。

## 屬性面板的 inline 輸入欄位（opt-in）

在 `FormStyles.axaml` 與 `InputsStyles.axaml` 之後載入 `InlineInputStyles.axaml`。
`ThemeTokens.axaml` 會合併 `InlineInputTokens.axaml`。
在 TextBox、ComboBox（包含 `IsEditable="True"`）、NumericUpDown 或 NumberScrubber 加上 `Classes="inlineInput"`。
沒有這個 class 的控制項保留原有樣式。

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

靜止狀態使用淡填色與透明框。滑入、按下與下拉開啟使用同一個較深的填色；彈出清單的列保留原有樣式。
以滑鼠或鍵盤編輯時，填色消失並顯示 `NfcBorderBrush` 框。
只有鍵盤焦點會加上既有的 2 DIP 外環，與控制項間隔 2 DIP。
框永遠保留 1 DIP，文字不會位移。
Pill 與 Square 兩種形狀都使用緊湊的 6 DIP 圓角（外環為 10 DIP）、左右 8 DIP 內距，以及 Core 既有的控制項高度。
既有的 `reducedMotion` class 仍會移除轉場。
inline NumericUpDown 的按鈕填滿既有的 28 DIP spinner 欄。
左右兩種位置的箭頭筆畫邊緣都內縮 9.25 DIP。右側箭頭對齊 ComboBox 的 chevron，點擊範圍沒有縮小。
NumberScrubber 保留 4 x 12 DIP 的邊緣握把：右緣在控制項內 2 DIP，位於 chevron 欄外側 7.25 DIP。

唯讀（TextBox 與 NumericUpDown 的 `IsReadOnly`；ComboBox 的 `readOnly`）使用透明填色、透明框與較淡文字，滑入或取得焦點時也一樣，不顯示外環。
ComboBox 的 `readOnly` class 只約定外觀，是否允許選取或編輯由應用程式控制。
停用使用靜止填色與停用文字，不顯示外環。
`error` class 或原生 `:error` 一律決定框的顏色，包含停用與唯讀的組合。
可編輯文字使用主要文字角色；單位是另一個帶 `inlineInputUnit` 的 TextBlock，使用次要文字角色。

NumberScrubber 使用同一張狀態表、32 DIP 高度、6 DIP 圓角、保留的 1 DIP 框與 8 DIP 編輯器內距。
拖曳區保留既有的 6 DIP 點擊範圍、游標與 tooltip，但不再畫獨立填色或分隔線。
4 x 12 DIP 的膠囊形握把垂直置中，位於拖曳區右緣內 1 DIP。
短而寬的形狀讓它不會被看成文字游標。
握把使用次要文字角色 `NfcTextSecondaryBrush`，因為框的顏色在滑入填色上低於 3:1。
停用時使用 `NfcTextDisabledBrush`，唯讀時隱藏。
沒有 `inlineInput` 時，這個子元素不畫任何東西。

滑入使用和其他控制項相同的 inline 滑入填色。按下沒有自己的填色。
編輯與拖曳時清除填色並顯示框。
以滑鼠取得焦點時沒有外環；以 Tab 取得焦點時，整列外圍顯示一個未被裁切的外環。
inline TextBox 先以 Tab 取得焦點再用滑鼠點擊時，外環保留（以原生 Tab、滑鼠按下與放開事件量測，三個狀態都看得到）。
NumberScrubber 依照相同的框架行為：拖曳時暫時隱藏外環；放開或失去 capture 後，若鍵盤取得焦點的編輯器仍有焦點，外環恢復。
`IsReadOnly` 套用唯讀角色。
scrubber 或其編輯器上的 `error` class、原生 `:error` 與 `DataValidationErrors` 都會覆蓋外框，停用或唯讀時也一樣。
內嵌的驗證呈現器不為錯誤圖示保留空間，所以驗證不會移動文字；驗證錯誤仍可從擁有者取得。

NumberScrubber 必須依這個順序載入：**Fluent -> FormStyles -> InputsStyles -> InlineInputStyles**。
`InlineScrubberStylesTests` 兩種順序都測。
若在 inline 樣式之後才載入 InputsStyles，舊的本體填色、圓角與編輯器內距會回來，因為兩份樣式的 class selector 同時生效。
外部高度仍是 32 DIP，所以該順序會得到混合的外觀。

不需要新的公開 C# API 或 token。
C# 在 `SetFocused` 為既有本體加一個私有的 `scrubbing` class：selector 讀不到 pointer capture 或 scrub session，而 `.focused` 也涵蓋文字編輯。
輸入處理不設定框架的 `:focus-visible` pseudo-class；有沒有 class 的控制項都保留原本的焦點行為。
XAML 透過私有編輯器的 `Tag`，把它的 `:focus-visible` 傳給旁邊的外環，並透過私有的本體 class 傳遞編輯器的驗證錯誤。
這樣不用在公開控制項上增加焦點或驗證屬性。
拖曳、滾輪、即時編輯、提交與取消、唯讀限制和自動化行為都不變。

下表的 key 都以 `Nvt.Input.Inline.` 開頭；既有的 `Nvt.Form.*` token 不變。

| Suffix | Light | Dark |
|---|---|---|
| `FillBrush`、`DisabledFillBrush` | `#E6ECF4` | `#1E2A40` |
| `HoverFillBrush` | `#D3DDE8` | `#2A3B53` |
| `EditingFillBrush`、`ReadOnlyFillBrush` | Transparent | Transparent |
| `BorderBrush`、`HoverBorderBrush` | Transparent | Transparent |
| `EditingBorderBrush` | `NfcBorderBrush` | 同一別名 |
| `ErrorBorderBrush` | `NfcDangerBorderBrush` | 同一別名 |
| `FocusBrush` | `Nvt.Controls.FocusBrush` | 同一別名 |
| `TextBrush` | `NfcTextBrush` | 同一別名 |
| `SecondaryTextBrush` | `NfcTextSecondaryBrush` | 同一別名 |
| `ReadOnlyTextBrush` | `NfcTextMutedBrush` | 同一別名 |
| `DisabledTextBrush` | `NfcTextDisabledBrush` | 同一別名 |
| `Padding` / `BorderThickness` | `8,0` / `1` | 相同 |
| `CornerRadius` / `FocusCornerRadius` | `NfcCompactCornerRadius` / `10` | 相同 |

以下由 `InlineInputContrastTests` 把透明筆刷合成到父層表面後量測。
靜止填色刻意低於 3:1，沒有 3:1 的斷言。

| 量測項目 | Light | Dark |
|---|---:|---:|
| 靜止填色 / `NfcSurfaceBrush` | 1.189:1 | 1.234:1 |
| 靜止填色 / `NfcSurfaceSubtleBrush` | 1.136:1 | 1.094:1 |
| 滑入填色 / `NfcSurfaceBrush` | 1.375:1 | 1.562:1 |
| 主要文字，靜止 / 滑入 | 12.308 / 10.642:1 | 11.664 / 9.213:1 |
| 停用文字，靜止填色上 | 3.836:1 | 4.202:1 |
| 編輯框，兩種表面取最小 | 3.838:1 | 3.959:1 |
| 錯誤框，所有填色與兩種表面取最小 | 3.492:1 | 3.040:1 |
| 鍵盤外環，兩種表面取最小 | 6.359:1 | 8.692:1 |

NumberScrubber 的握把對比由 `InlineScrubberContrastTests` 從實際畫出的筆刷量測。
兩種形狀得到相同數值；握把在所有啟用狀態都是完全不透明。
表面欄涵蓋兩種支援的面板背景，包含編輯填色為透明的情況。

| 握把量測項目 | Light | Dark |
|---|---:|---:|
| `NfcTextSecondaryBrush` / 靜止填色 | 6.376:1 | 9.685:1 |
| `NfcTextSecondaryBrush` / 滑入填色 | 5.513:1 | 7.650:1 |
| `NfcTextSecondaryBrush` / `NfcSurfaceBrush` | 7.578:1 | 11.948:1 |
| `NfcTextSecondaryBrush` / `NfcSurfaceSubtleBrush` | 7.243:1 | 10.600:1 |
| 停用握把 / 靜止填色 | 3.836:1 | 4.202:1 |

從 repository 根目錄重新產生英文的前後對照屬性面板與狀態列：

```powershell
$env:DOTNET_CLI_UI_LANGUAGE='en'
$env:VSLANG='1033'
$env:PreferredUILang='en-US'
$env:AVALONIA_TELEMETRY_OPTOUT='1'
$env:NVT_INLINE_IMAGES_DIR="$PWD/artifacts/inline-input"
dotnet test tests/Nvt.Core.Avalonia.Tests --no-restore -p:UseSharedCompilation=false --filter FullyQualifiedName~InlineInputRenderer --logger 'console;verbosity=normal'
```

renderer 沿用 `FormSheets` 的做法：真實的 Fluent 與 Core 控制項、headless Skia、100% 縮放、凍結轉場、固定的狀態預覽。
輸出檔案為 `artifacts/inline-input/inline-input-before-after-{pill|square}-{light|dark}.png`。
原生的滑鼠與 Tab 焦點、編輯、錯誤版面與未裁切的外環幾何，另由 `InlineInputStylesTests` 與 `InlineScrubberBehaviorTests` 驗證。
前後對照面板包含一個靜止的 NumberScrubber 與看得到的 inline 握把。
拖曳列只有 NumberScrubber；沒有拖曳行為的控制項欄位留空。
`InlineScrubberStylesTests` 在每個色盤與形狀下，涵蓋滑入、按下、編輯、拖曳、鍵盤焦點、停用、唯讀、錯誤與四種錯誤來源的全部 1,024 種組合，包含握把是否顯示、停用顏色與固定幾何。
`InlineScrubberContrastTests` 在兩種表面上量測實際的本體、編輯器、握把與外環筆刷。
共用的對比門檻適用於 NumberScrubber，包含它透明的編輯器與拖曳區。
