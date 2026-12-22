[English](History.md) | [繁體中文](History.zh-TW.md)

# History

History 以最新紀錄在上的方式顯示修改歷史。每列可獨立展開。
這是新的 Core 模組，沒有來源工具，也沒有零差異基準。
目前尚無工具導入或已發布的 Core 版本。

## 使用

`Nvt.Core.History.HistoryLayout.Create` 接受 `IReadOnlyList<HistoryNode>`。
每個節點有 `Id` 與可省略的較舊 `ParentId`。識別碼區分大小寫。
結果不可變。每列提供 `Lane`、`Up`、`Down`、`PassingLanes` 與 `JoiningLanes`。
Up 從列頂連到節點，Down 從節點連到列底。
PassingLanes 貫穿整列。JoiningLanes 從列頂的子分支連入節點。
線性歷史只用一欄。空欄由左側開始重用。
找不到父節點時，線段會延續到整份歷史的底部。
空白或重複識別碼、以自身為父節點、父節點比子節點更新，都會擲出 `ArgumentException`。
空白父識別碼與 null 節點也會被拒絕。

依照 [Theme](Theme.zh-TW.md) 載入 Theme tokens 與字型角色。
控制項需要在 Fluent 之後載入下面兩份樣式。缺少時線段沒有尺寸：

```xml
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/ExpanderStyles.axaml" />
<StyleInclude Source="avares://Nvt.Core.Avalonia/History/HistoryStyles.axaml" />
```

`HistoryTreeView` 位於 `Nvt.Core.Avalonia.History`。
`HistoryEntry` 是不依賴 UI 的資料型別，與 `HistoryNode` 同屬 `Nvt.Core.History`。
設定 `Entries`、`CurrentId`、`CurrentLabel` 與 `DetailsTemplate`。
Details 範本收到每筆紀錄的 `Details` 物件。
點擊標頭，或在標頭取得焦點時按 Enter 或空白鍵，可展開及收合。
各列互不影響。線段貫穿展開後的完整列高。
匯入節點的橫線跨過不在該節點結束的分支時，會留一段缺口。
目前生效的節點為實心，其他節點為空心外框。
每列的無障礙名稱包含標題。目前節點另包含 `CurrentLabel`。
Core 不內建介面文字。設定 `CurrentId` 時，請提供非空白的在地化 `CurrentLabel`。

## 宿主責任

以最新紀錄在上提供集合，事先格式化時間與簡短資訊。
將控制項放進宿主的 ScrollViewer。操作按鈕放在 details 範本中。
由宿主指定目前生效的紀錄。若識別碼不在集合中，就不標記任何節點。
儲存、篩選與載入紀錄都由宿主負責。
控制項使用 Theme surface。線與兩種節點都使用 `NfcTextSecondaryBrush`。
既有色盤對比表會驗證明暗主題至少達到 3:1。
尺寸使用 `Nvt.History.LaneWidth`、`Nvt.History.NodeSize` 與 `Nvt.History.LineThickness`。
標頭高度沿用共用 Expander 主題。
各列彼此相接，所以鍵盤焦點環畫在標頭內側。

## 狀態與限制

在 UI 執行緒設定屬性。Entries 指派時會建立私有唯讀快照。
整筆替換集合才會重算版面。不追蹤集合內的修改。
替換 Entries 會收合全部列。更換目前識別碼、標籤或範本會保留展開狀態。
Entries 與目前識別碼是原始事實。列版面與節點外觀由它們推導。
每個 Expander 持有自己的展開狀態，直到列被替換。不另存第二份展開狀態。

每個節點只支援一個父節點。不提供合併、虛擬化、搜尋、選取、拖曳或分支配色。
歷史線沒有動畫；各列沿用共用 Expander 的轉場。
每條尚未結束的分支占一個 `Nvt.History.LaneWidth` 寬的欄，控制項不限制欄數。
分支很多的歷史需要由宿主提供水平捲動。
此模組不定義產品資料結構或儲存格式。
