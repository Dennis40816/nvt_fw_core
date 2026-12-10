[English](Hosting.md) | [中文](Hosting.zh-TW.md)

# Hosting：KnownFolders、HostEnvironment 與 AppBuildChannel

`Nvt.Core.Hosting` 有兩個靜態讀取器，讓應用程式問作業系統自己在哪裡執行。另有一個純版本判定類別 [`AppBuildChannel`](#appbuildchannel)。每個讀取器是 Core 內該項禁用呼叫的唯一位置。應用程式呼叫讀取器，自己的程式碼不再直接呼叫 `Environment.GetFolderPath` 與 `Environment.GetEnvironmentVariable`。兩個讀取器都列在 `eng/code-health/seam-owners.json` 的永久 seam。

## 公開 API

```csharp
public static class KnownFolders
{
    public static string GetLocalApplicationData();
}

public static class HostEnvironment
{
    public static string? GetVariable(string name);
}

public static class AppBuildChannel
{
    public static bool IsDevelopmentVersion(string? informationalVersion);
}
```

- `KnownFolders.GetLocalApplicationData` 回傳目前使用者不漫遊的應用程式資料資料夾。Windows 上是 `%LOCALAPPDATA%`。只有作業系統沒有這個資料夾時才回傳空字串。
- `HostEnvironment.GetVariable` 回傳行程環境變數的值，未設定時回傳 null。名稱為 null 或空字串時擲出 `ArgumentException`。Windows 比對名稱時不分大小寫。

## 來源

為 NFH 重寫新增的工作（owner 2026-11-09 17:34：「core 部分可以再 pc 做，優先改 nfh 要導入的地方」）。NFH 用它取代 `AppGeneralSettingsStore` 內的 `Environment.GetFolderPath(SpecialFolder.LocalApplicationData)`，以及 `AppGeneralSettingsStore` 與 `StartupPerfTracker` 內的 `Environment.GetEnvironmentVariable`。讀取器不含政策，名稱與資料夾的規則仍由應用程式決定。

## 驗證

[`HostingTests`](../../../tests/Nvt.Core.Tests/Hosting/HostingTests.cs) 涵蓋絕對路徑的資料夾、已設定的變數、未設定的變數，以及 null 或空字串名稱。

## AppBuildChannel

`AppBuildChannel.IsDevelopmentVersion(string? informationalVersion)` 是純版本通道判定，來源為 NFH（`nvt-freeform-helper`），凍結 `origin/main` 提交 `d5b5d131bb8b9a6d6aee37294c1c26226884b7c1`，`src/FreeformHelper.UI/Services/AppBuildChannel.cs`。null 或空白表示開發版；忽略第一個 `+` 起的中繼資料；剩下版本含 `-` 即為開發版。Core 不讀取自身組件版本；宿主傳入其資訊版本並保留頁面顯示策略。[`AppBuildChannelTests`](../../../tests/Nvt.Core.Tests/Hosting/AppBuildChannelTests.cs) 移植 NFH 全部七個案例。NFH 將組件版本查詢移回宿主後，可刪除原判定輔助類別；採用尚未執行。
