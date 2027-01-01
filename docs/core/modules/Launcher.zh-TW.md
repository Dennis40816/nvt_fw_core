[English](Launcher.md)

# Launcher

Frozen parent baseline: NFC (`nvt_fw_combiner`), ref `origin/1.2.x`, full commit `60e3f28e9c9f9926097e642e22e59d2a92ebc00e`. Extracted source paths:

- `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedAppVersion.cs`; `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedVersionRepository.cs`; `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/VersionManagementPolicy.cs`
- `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/UpdateCatalogModels.cs`; `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/LauncherBootstrapContracts.cs`; `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedLauncherEntry.cs`：immutable Bootstrap handoff、receipt、wait-budget 與 exit-code contracts；另包含 entry routing 與精確 root observation；產品 entry composition 留在 NFC。
- `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/VersionActivationPolicy.cs`; `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/LauncherMutationFence.cs`; `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/VersionManagerStateStore.cs` — 讀寫結果與介面，以及 writer result、精確存活 custody 合約與 state-store 介面。
- `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/UpdateSourceRegistry.cs`; `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedInstallationLayout.cs`; `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedSetupTransactionDocuments.cs`
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemVersionManagerWriteLease.cs` — exclusive writer acquisition、lock identity 與存活 custody； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedPathSafety.cs` — `ReadBoundedFileAsync` 的路徑 admission、開啟串流及長度檢查；完整內容讀取交由 Files；另抽取精確絕對 lifetime-path spelling 與 device／alternate-stream rejection； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/JsonVersionManagerStateStore.cs` — 明確 raw path、有界位元組讀寫與 writer 委派；產品預設值與嚴格 codec 留在 NFC。
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/JsonLauncherBootstrapStateStore.cs` — injective 路徑推導、有界 raw byte access 與 typed write failure；suffix 設定與嚴格 codec 留在 NFC。

- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/StableManagedExecutableLaunchLease.cs` (complete lease adapter, PE checks, held measurement and copying; complete-content hashing delegates to Files); `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/FileSystemManagedVersionRepositoryTests.cs` (`AcquiredApplicationLeaseDeniesExecutableSwapUntilReleased` generic custody assertions only); `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/FileSystemInstalledLauncherRepositoryTests.cs` (generic held lease, ancestor replacement, content and late-child assertions; product schema and repository policy remain in NFC)
- `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedActivationCoordinator.cs`：application process／READY 介面、results 與 supervision；stable handoff declarations 由 Transport 提供； `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/LauncherBootstrapCoordinator.cs` — 完整 Launcher supervisor; `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/LauncherBootstrapCoordinator.ActiveAttemptRecovery.cs` — 完整 active-attempt recovery.
- `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedProcessLifetimeContracts.cs`：lifetime role、inherited capture outcome 與 capture port； `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedVersionSeedBootstrapper.cs` — canonical seed policy 與 bootstrapper; `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedApplicationStartupCoordinator.cs` — 回報 READY 並初始化版本管理。
- `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/VersionManagementInitialization.cs` — 唯讀與 writer-qualified initialization dispatch; `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/VersionManagementExperience.cs` — initialization、guarded delete 與 operation outcome；source check 與 discovery session 已移到 `VersionManagementExperience`（L12，見下文）；UI composition 留在 NFC; `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/VersionManagementExperience.Install.cs` — prepared install transaction；catalog selection 為必要 caller 介面.
- `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/VersionManagementExperience.Activation.cs` — activation preparation／cancellation 與 retention acknowledgement; `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/VersionManagementExperience.Recovery.cs` — prepared mutation convergence 與 commit helper；retention advice 為必要 caller 介面; `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/VersionManagementExperience.State.cs` — durable root／load／recovery 與 inventory projection；source／discovery snapshot 已於 L12 移到 `VersionManagementExperience`（見下文）；UI composition 留在 NFC.

- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/AnonymousPipeManagedApplicationProcess.cs` — parent application 啟動、termination helper 與一次性 application READY capture；產品預設值留在 NFC； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/AnonymousPipeManagedLauncherProcess.cs` — managed launcher process adapter；產品 launch-option parsing 留在 NFC； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/BoundedUtf8LineReader.cs` — 完整有界 line reader。
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedStartDeadline.cs` — 完整實際 deadline 與 cleanup 時間計算； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedProcessLifetimeLease.cs`：parent lifetime acquisition、observation、Job termination／acceptance，以及包含實體 final-path 檢查的 inherited capture； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/BootstrapStartupProtocol.cs` — START capture／authorization 與 ADMITTED reporting。
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/InheritedManagedBootstrapIdentityContext.cs` — 有界 identity serialization 與 capture； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/StableLauncherHandoff.cs`：legacy exact-identity restart、owned executable-lease handoff 與 Bootstrap launch receipt；`src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/LauncherBootstrapRuntime.cs`：mechanical startup composition、capture order、READY identity formatting／parsing 與 snapshot-qualified reporting；產品 codec 與 entry composition 留在 NFC。
- `tests/NvtFwCombiner.ReadyProbe/Program.cs`：START、Bootstrap identity chain、lifetime capture／disposal 與 typed Bootstrap failure mode slices；產品 probe composition 改為合成名稱及 test-only linked execution。

- `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedFirstInstallationContracts.cs` — 候選項目與 payload 投影、capture／materialization／transaction 介面、進度、計畫及結果；嚴格權限判定留在 NFC； `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedInstallationSetup.cs` — 計畫、精確重查、writer 順序、具所有權的 handoff，以及符合 READY 條件後的完成程序。

- `tests/NvtFwCombiner.Application.Tests/VersionManagement/ManagedLauncherEntryCoordinatorTests.cs` — 通用入口結果、custody 與 budget 斷言； `tests/NvtFwCombiner.Application.Tests/VersionManagement/ManagedLauncherEntryCoordinatorTests.Support.cs` — 合成入口介面；clock／workspace 基礎設施由 Core TestSupport 提供； `tests/NvtFwCombiner.Application.Tests/VersionManagement/ManagedLauncherEntryCoordinatorTests.HealthDeadline.cs` — 確定性的健康狀態與取消案例；使用真實 clock 的 stopwatch 基本測試留在 NFC。
- `tests/NvtFwCombiner.Application.Tests/VersionManagement/ManagedFirstInstallationExperienceTests.cs` — 通用安裝、進度與精確順序斷言； `tests/NvtFwCombiner.Application.Tests/VersionManagement/ManagedFirstInstallationExperienceTests.Outcomes.cs` — 通用的具型別計畫／執行結果與 recovery 所有權； `tests/NvtFwCombiner.Application.Tests/VersionManagement/ManagedFirstInstallationExperienceTestSupport.cs` — 合成安裝介面與測試資料。
- `tests/NvtFwCombiner.Application.Tests/VersionManagement/ManagedFirstInstallationBootstrapOutcomeTests.cs` — 通用的具型別 receipt 與 budget 斷言；以 Core TestSupport 取代私有 clock。

- `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedSetupRecoveryExecution.cs` — L11 第 120–448 行的執行合約與 coordinator；其餘宣告由 L10 提供； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedSetupRecoveryExecution.cs` — 機械證據與依序執行；產品 codec 仍由 adapter 提供； `tests/NvtFwCombiner.Application.Tests/VersionManagement/ManagedSetupRecoveryExecutionTests.cs`
- `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedSetupRecoveryExecutionTests.cs`; `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedSetupRecoveryMutationGuardTests.MutationGuards.cs`; `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedSetupRecoveryMutationGuardTests.Boundaries.cs`
- `tests/NvtFwCombiner.Application.Tests/VersionManagement/ManagedSetupRecoveryDiagnosisTests.Support.cs` — 僅執行 harness 與 ports； `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedSetupRecoveryExecutionTests.Support.cs` — 泛用 fixture 拓樸與斷言。

<!-- Copyright (c) 2026 Dennis Liu. All rights reserved. -->

## 0.9.0 前的不相容變更

`ManagedPackageVerifier` 改為 internal。`InstalledApplicationCoordinator`、`InstalledApplicationPresentation`、`InstalledApplicationInfo` 與 `IInstalledApplicationPresentation` 已移除。請用 `IManagedVersionRepository.VerifyPackageAsync` 取代 `ManagedPackageVerifier`，用 `FileSystemManagedVersionRepository.ReadInstalledApplicationAsync` 取代 `InstalledApplicationCoordinator`。Caller 現在要自行提供精確的 installed admission 與顯示值，並自行解析 active version（`IVersionManagerStateReader.LoadAsync`）。 `UpdateCatalogPackagePath.Value` 現為 `string?`。 位置建構函式參數與 `Deconstruct` 輸出也採用相同註記。 未初始化的預設值包含 null。 `UpdateCatalogVersionSnapshot.Create` 仍是准入邊界，並拒絕該預設值。 通過驗證的 snapshot identity 組成與位元組維持不變。

字串操作前，請先防護原始路徑。 儲存庫使用前，請透過 `Create` 准入目錄資料。 儲存庫呼叫端會在解析前檢查路徑。 雜湊呼叫端也會在驗證或執行檔測量前檢查 nullable `BoundedReadResult.Sha256`。 測試保留 identity 相同性，並驗證准入時拒絕預設路徑。 `Nvt.Core.Launcher.Contracts` 與 `Nvt.Core.Launcher.Activation` 提供受管理應用程式及 Launcher 啟用所需的值與介面，目標為 `net10.0`，只依賴 BCL。`Nvt.Core.Launcher.Persistence` 提供有界 raw state access 與精確 app-state writer。下文說明驗證機制與公開的 Windows 租約配接器。純路徑正規化遵循目前平台的規則。`Nvt.Core.Launcher.Coordination` 透過注入的 process 介面執行 READY supervision；process creation 與原生 custody 由對應機制負責。

抽取範圍包含版本與內容身分、descriptor、套件政策介面、正規化套件結果、不可變應用程式與 Launcher 狀態、轉移函式、durable snapshot 比較、通用 inventory、刪除 owner 保護、repository/state 介面、raw state access 與 writer custody。`UpdateSourceRegistry.cs` 抽取 `VersionSourceRegistryState` 與 captured source-role projection；嚴格的 authority resolution（locator、簽章、發行信任）留在 NFC，replica 間選出 authoritative publication 已於 L12 移到 Core。`VersionManagementPolicy.cs` 僅抽取 inventory 與通用刪除判斷；保留門檻與自動刪除政策留在 NFC，探索通知規則已於 L12 移到 Core（`VersionDiscoverySession`）。`LauncherMutationFence.cs` 提供保護值、介面與 `JsonLauncherMutationFence`，NFC 負責啟動器狀態的格式與解碼。原生 custody 結構屬於 Files。嚴格 wire DTO/codec 由產品 owner 保留；execution token、ZIP plan 與測試 hook 為 internal。

## Contracts

[ProductDescriptor](../../../src/Nvt.Core/Launcher/Contracts/ProductDescriptor.cs) 要求明確提供 product、runtime、registry、執行檔及 protocol 名稱、Bootstrap 檔名與 archive-root callback。執行檔路徑必須是安全的斜線分隔相對路徑；Bootstrap 與每次 callback 的 archive root 必須是單一安全名稱。空白、絕對路徑、目錄跳脫、alternate stream、反斜線、C0 控制字元、不合法標點及 Windows device name 都會被拒絕。路徑最多 512 字元；DEL 與 C1 保留來源的接受行為。每次 callback 都重新驗證，設定不代表內容信任。`ContractValidation.IsSafeRelativePath` 與 `ContractValidation.IsLowerHex(value, length)` 已公開，主機可套用相同的相對路徑規則與固定長度小寫十六進位檢查；`ContractValidationTests` 涵蓋其接受與拒絕的輸入。

[ManagedAppVersion](../../../src/Nvt.Core/Launcher/Contracts/ManagedAppVersion.cs) 保留 canonical stable 三段版本解析、數值排序及 invariant 格式。`ManagedAppVersion.FromAssembly` 解析 assembly 唯一的 `VersionCore` metadata；缺少或重複時會失敗。[UpdateCatalogVersionSnapshot.Create](../../../src/Nvt.Core/Launcher/Contracts/UpdateCatalogVersionSnapshot.cs) 要求明確且為正數的套件與 UTF-8 notes 上限、UTC metadata、最多 512 字元的安全相對套件路徑、上限內的正套件長度、小寫 SHA-256、存在且符合上限的 notes 及已定義的通知政策。NFC 凍結上限為 134,217,728 套件 bytes 與 65,536 notes bytes；嚴格 ZIP 與 timestamp wire 文法仍由 NFC 驗證。

凍結的 `ManagedAppVersion.FromAssembly` NFC 來源：`nvt_fw_combiner`、ref `origin/feature/1.3.0/version-g0`、完整 commit `704d37a8dc75ae00474d55b0491440e938fb6430`、`src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedAppVersion.cs`。Core 保留其行為：拒絕 null、要求恰好一個以 ordinal 比對的 `VersionCore` key，並將其值交給 canonical stable parser，不依賴 informational version。沒有行為差異；Core 使用 static predicate 並擴充 XML 文件註解。

Catalog admission identity 保留 `version|relative-package-path|invariant-package-size|package-sha256|release-manifest-sha256`。來源根目錄、發布時間、notes 與通知政策不納入 identity。`VerifiedUpdateCandidate` 保留版本、admission identity 與 notes；`ManagedVersionAdmission` 另保留精確 manifest digest。不得由路徑推導 admission。

[IProductPackagePolicy](../../../src/Nvt.Core/Launcher/Contracts/PackageContracts.cs) 接收精確 manifest bytes，回傳產品已驗證的正規化事實。`archivePaths: null` 保留已安裝驗證模式。必要 NFC adapter 驗證嚴格 schema、精確 product/runtime 與封閉 payload，才回傳 `PackageManifest`。`PackageLauncher` 是尚未綁定 owner 的解析宣告；沒有預設接受的 policy 或 fallback adapter。

[ManagedLauncherIdentity.Create](../../../src/Nvt.Core/Launcher/Contracts/ManagedLauncherIdentity.cs) 要求 descriptor、明確且不超過 200,000,000 bytes 的正執行檔上限，以及所有精確 owner/version/hash/protocol/path/size 欄位。NFC 提供 200,000,000 bytes。Protocol 精確為 `1`；執行檔路徑以 ordinal 比較 descriptor；非空白 owner admission 最多 2,048 字元；兩個 digest 都必須是小寫 SHA-256。`MatchesOwner` 以 ordinal 比較應用版本、admission 字串與 manifest digest。`ManagedImmutableBootstrapIdentity.Create` 保留精確 descriptor root 檔名與 200,000,000-byte 上限。

[ManagedPackageResults](../../../src/Nvt.Core/Launcher/Contracts/ManagedPackageResults.cs) 保留 install、verification、executable-lease 與 installed-launcher issue 值及成功條件，包括 `HasSupportedManagedLauncher`。`IManagedExecutableLaunchLease` 提供可 Dispose custody、精確 executable/working-directory 及啟動前最終同步驗證。此介面未宣告程序啟動方法。公開的 Windows 配接器 `StableManagedExecutableLaunchLease` 將 custody 委派給 Files。測量輔助方法與測試掛鉤維持 internal。

## 啟用與 inventory API

[VersionManagerState.Create](../../../src/Nvt.Core/Launcher/Activation/VersionActivationPolicy.cs) 先驗證唯一 admission、非空白 identity 與小寫 manifest digest，再檢查所有參照的版本。拒絕同時存在啟用與檔案系統 journal、未定義 kind/phase、不符合完整 committed admission 的 delete，以及安裝已存在版本。一般 active-launch journal 必須綁定目前 active 及精確 prior active/fallback 版本；其他應用 phase 保留來源的 prior-version membership 判斷。應用 admission 字串不額外套用 Launcher owner 的長度上限。

`VersionSourceRegistryState` 保留 accepted revision、精確 digest 與 manual pin。Revision 零要求 absent digest 與 manual pin；正 revision 要求小寫 SHA-256；負值被拒絕，沒有 revision 上限。Registry source 必須為絕對且已正規化的路徑；尚未綁定的 seed state 可綁定 root 一次。Root ownership 使用平台 path comparer。Durable token 比較涵蓋每個應用 durable 欄位，包括 revision、digest 與 pin；token 中保存的 root/source 字串使用 ordinal 比較。

[VersionActivationPolicy](../../../src/Nvt.Core/Launcher/Activation/VersionActivationPolicy.cs) 提供 `BeginActivation`、`RecordCandidateLaunch`、`CancelRequestedActivation`、`CommitReady`、`FailActivation`、`RecordRollbackLaunch`、`CommitRollback`、`RecordActiveLaunch` 與 `ClearActiveLaunch`。Phase 保留 `Requested = 0`、`CandidateLaunchRecorded = 1`、`RollbackLaunchRecorded = 2`、`ActiveLaunchRecorded = 3`。

`ManagedMutationCoordinator.PrepareActivationAsync` 會沿用持有寫入租約期間取得的盤點結果，檢查所選版本。若協調器先復原了 `PendingMutation`，就會重新盤點後再檢查目標版本。只有在盤點完整、目標版本已獲准安裝且通過完整性檢查時，才會儲存切換請求。

如果選取的版本與 `ActiveVersion` 相同，`BeginActivation` 會在記錄請求前拋出 `InvalidOperationException`。若要重新啟動該版本，請走一般啟動流程（`RecordActiveLaunch` 和 `ClearActiveLaunch`）。使用者仍可選擇健康且已通過驗證的舊版本。NFC 的自動更新通知只會提示較新的版本。

`BeginActivation` 和 `RecordCandidateLaunch` 都會保留 `FailedActivationVersion`。`CancelRequestedActivation` 只能取消尚未啟動的切換請求，也會保留先前的失敗紀錄。取消結果一存檔，coordinator 就更新內部快照，盤點完成後發布。即使取消盤點，舊請求也不會再出現。

已記錄啟動的候選版本回報 READY 時，`CommitReady` 才會清除先前的失敗紀錄。若候選版本失敗，失敗紀錄就會改為該版本。回復時，若已記錄且通過驗證的 LKG 與失敗版本不同，就回復到該 LKG，否則回復到切換前使用的版本。系統只記錄第一次選取的回復目標，重複呼叫不會取得第二個目標。Journal 不保證當機後程序只啟動一次。

[LauncherBootstrapState.Create](../../../src/Nvt.Core/Launcher/Activation/LauncherBootstrapState.cs) 先正規化 root，再拒絕 split active/fallback presence、不同精確 prior identities 的 journal，以及指向其他 Launcher 的一般 active guard。Candidate、rollback、ready 與 failure 轉移保留來源 predicate 及 message；Launcher rollback recording 要求已記錄 candidate launch。所有 Launcher durable 欄位納入 token 比較，internal transition/observer helper 不授予 IO authority。

[ManagedVersionInventory.Create](../../../src/Nvt.Core/Launcher/Activation/VersionManagementPolicy.cs) 複製輸入、拒絕重複版本、最多允許一個 active row，並依來源順序驗證 admission/integrity。Rows 由新到舊排序；healthy/damaged 僅計算 admitted rows，其餘算 unadmitted。`Find` 以精確版本查詢。

`VersionManagementPolicy.DecideDelete` 與 [LauncherMutationProtection](../../../src/Nvt.Core/Launcher/Activation/LauncherMutationFence.cs) 保留 journal fencing 優先於完整 Launcher owner 保護，其後處理 absent/uncommitted inventory 及 active version。Owner equality 包含版本、admission identity 與 manifest digest。Fallback-only authority 提供失去 rollback 的資訊；此判斷不代表刪除同意。確認、保留門檻與通知仍由 NFC 負責。

[IManagedVersionRepository](../../../src/Nvt.Core/Launcher/Activation/ManagedVersionRepository.cs) 保留 `AcquireApplicationLaunchLeaseAsync`、`VerifyPackageAsync`、`InstallAsync`、`InventoryAsync`、`DeleteAsync` 的參數順序與 typed result。預設 lease 方法先檢查 cancellation，回傳 unavailable custody。整體 inventory unavailable 不帶部分資料。[IInstalledLauncherRepository](../../../src/Nvt.Core/Launcher/Activation/IInstalledLauncherRepository.cs) 保留 owner-bound verification 與 lease acquisition。[IVersionManagerStateReader](../../../src/Nvt.Core/Launcher/Activation/VersionManagerStateReader.cs) 載入完整已驗證 snapshot，不推測身分。`ILauncherBootstrapStateStore` 在呼叫端的應用 lease 下提供 load 與 typed save，不另建 writer lease。轉移不依賴 `IO.AtomicOutput` 或 `Lifecycle.UndoService`。

## 凍結測試對應

來源路徑位於凍結 parent 的 `tests/NvtFwCombiner.Application.Tests/VersionManagement/`；Core 對應位於 `tests/Nvt.Core.Tests/Launcher/Activation/`。

| 凍結來源 case | Core case |
| --- | --- |
| `VersionActivationPolicyTests:14 ReadyCommitsPendingCandidate` | `VersionActivationPolicyTests.ReadyCommitsPendingCandidate` |
| `VersionActivationPolicyTests:34 FailureRestoresPriorVersionAndCannotOscillate` | `VersionActivationPolicyTests.FailureRestoresPriorVersionAndCannotOscillate` |
| `VersionActivationPolicyTests:72 RequestedActivationCannotCommitReady` | `VersionActivationPolicyTests.RequestedActivationCannotCommitReady` |
| `VersionActivationPolicyTests:85 ConcurrentDurableTransactionsAreRejected` | `VersionActivationPolicyTests.ConcurrentDurableTransactionsAreRejected` |
| `VersionActivationPolicyTests:107 DeleteMutationAdmissionMustMatchCommittedAdmission` | `VersionActivationPolicyTests.DeleteMutationAdmissionMustMatchCommittedAdmission` |
| `VersionActivationPolicyTests:129 RegistryAuthorityDriftInvalidatesDurableSnapshotToken` | `VersionActivationPolicyTests.RegistryAuthorityDriftInvalidatesDurableSnapshotToken` |
| `LauncherBootstrapContractTests:125 LauncherStateRejectsSplitActivePairAndMismatchedPendingSnapshot` | `LauncherBootstrapContractTests.LauncherStateRejectsSplitActivePairAndMismatchedPendingSnapshot` |
| `LauncherBootstrapContractTests` 身分、phase、active guard cases | `LauncherBootstrapContractTests` 同名通用 cases |
| `VersionManagementPolicyTests.DeleteDecisionProtectsActiveAndWarnsForLastKnownGood` | `InventoryAndPortTests.DeleteDecisionProtectsActiveAndWarnsForLastKnownGood` |

`ActivationTransitionTests` 涵蓋完整 application/Launcher phase matrix、精確 message、錯誤身分、重複 recovery、舊版明確選擇及 mutation guards。`ActivationStateTests` 涵蓋所有 durable 欄位、prior identity、root binding、未定義 journal enum、digest 長度 63/64/65、owner admission 長度 2,047/2,048/2,049、路徑長度 511/512/513、200,000,000 bytes 周邊執行檔邊界，以及零/負數的明確上限。`InventoryAndPortTests` 涵蓋 active row 零/一/二的邊界、來源檢查順序、健康計數、精確 delete owners、fail-closed results 與 cancellation。Contracts tests 保留 canonical version、catalog package/notes 上限、identity 組成及 descriptor 文法。所有資料為合成資料；純合約不涉及原生執行。

## NFC 邊界與採用

NFC 保留嚴格 state/manifest/catalog DTO 與 codec、canonical wire schema、產品文字、精確 protocol 名稱、套件信任及 release authority、registry locator/replica、retention 與 notification policy、刪除同意、firmware 行為與 UI composition。 NFC 使用建置時透過 `core-packages.json` 下載的已驗證版本化 Core 套件，並使用精確 `[x]` 版本、lock 檔、locked restore 與限定至下載資料夾的來源對應。清單記錄每個套件的 Release 標籤與 SHA-256。Core 與 NFC 獨立 release。只有相應 NFC adapter 已使用 Core 並保持完整 values、event traces 與 output bytes，才刪除重複 executable bodies。影響 UI 的採用要求相同環境下 decoded pixels 零差異。八個 legacy font 值保持不變；Bootstrap package wiring 需要獨立的 Launcher 採用授權。

## 有界封存讀取

Frozen parent baseline: NFC (`nvt_fw_combiner`), ref `origin/1.2.x`, full commit `60e3f28e9c9f9926097e642e22e59d2a92ebc00e`. Extracted source paths:

- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/BoundedArchiveReader.cs` — 完整的實際展開位元組計量、雜湊、有界複製及檔案讀取包裝。

<!-- Copyright (c) 2026 Dennis Liu. All rights reserved. -->

`Nvt.Core.Launcher.Verification.BoundedArchiveReader` 與 `ExpandedByteBudget` 均為 internal。讀取器對實際展開位元組計算雜湊，可將接受的區塊複製至目的串流，並讓多個項目共用明確指定的正值位元組預算。`ReadAndHashAsync` 與 `CopyAndHashAsync` 要求實際長度等於宣告長度；`ReadAtMostAndHashAsync` 允許較短內容。`ReadFileAndHashAsync` 自行開啟並釋放唯讀檔案串流。以串流為輸入的方法借用來源與目的串流，並保持兩者開啟，無須 seek 或長度中繼資料。壓縮套件的雜湊由 `Nvt.Core.Files.BoundedFileReader.ReadAndHashAsync` 負責。 固定緩衝區維持 65,536 位元組。每次讀取最多比項目剩餘限制與總預算剩餘值的較小者多一個位元組。實際位元組（含溢位哨兵）先計入總量，再檢查項目長度；同時超限時，總量超限優先。溢位區塊不會寫入目的串流，也不會傳給進度回呼。要求精確長度時，短讀會保留已接受的前綴，並回傳項目長度不符。失敗的有界結果不含雜湊；成功結果使用標準的 64 字元小寫 SHA-256。取消、讀取故障、寫入故障及回呼例外均向外傳遞。目的串流寫入先於進度通知。NFC 明確提供其凍結的展開上限 536,870,912 位元組（512 MiB）。

來源至 Core 的讀取器測試對照如下：

| 凍結來源案例 | Core 案例 |
| --- | --- |
| `FileSystemManagedVersionRepositoryTests.Security.cs`：`ActualEntryBytesCannotExceedDeclaredLength` | `BoundedArchiveReaderTests.ActualEntryBytesCannotExceedDeclaredLength` 保留宣告長度 8、預算 2,048 及 9 位元組哨兵。 |
| `FileSystemManagedVersionRepositoryTests.Security.cs`：`ActualExpandedBytesShareOneAggregateBudget` | `BoundedArchiveReaderTests.ActualExpandedBytesShareOneAggregateBudget` 保留第一項目 6 位元組、共用預算 10 位元組、已消耗總量 11 位元組及第二次讀取 5 位元組。 |

新增的合成測試涵蓋 512 MiB 少一位元組、剛好 512 MiB 及多一位元組；精確及最多讀取模式的相鄰項目長度；零長度項目；部分讀取跨越 65,536 位元組緩衝區的相鄰值；零與負值預算參數；long 計數器；參數及例外順序；溢位寫入邊界；確定性取消；有界故障；借用串流的生命週期；以及自有檔案串流的釋放。執行期檔案測試使用各自唯一的暫存目錄。

NFC 保留嚴格的 manifest 與 admission schema、產品 payload 允許清單、發行信任、韌體中繼資料及安裝政策。NFC 在獨立 pull request 採用移轉機制，套用[共用套件規則](#nfc-邊界與採用)。只有呼叫端已使用 Core，且原有套件、安裝與產品相容性斷言以不變的值及輸出位元組通過後，NFC 才刪除其通用讀取器。Core 讀取器測試不能證明 NFC 的產品或像素一致性。

## 有界套件驗證

Frozen parent baseline: NFC (`nvt_fw_combiner`), ref `origin/1.2.x`, full commit `60e3f28e9c9f9926097e642e22e59d2a92ebc00e`. Extracted source paths:

- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedPackageVerifier.cs` — 封閉封存清單、宣告與實際展開檢查、checksum 解析、內容驗證及 internal 解壓；嚴格 JSON 解析與產品中繼資料仍由 NFC 保留； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedVersionRepository.cs` — 壓縮套件長度／雜湊 admission 與公開驗證結果對應；檔案系統解析、原生 custody、promotion 與 inventory 留給各自的消費端； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/BoundedArchiveReader.cs` — 實際展開位元組計量，詳見前節。
- `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/UpdateCatalogModels.cs` — 透過既有正規化合約傳遞精確 candidate identity 與 release notes； `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedVersionRepository.cs` — 既有驗證結果、issue 數值與 launcher 存在旗標。

<!-- Copyright (c) 2026 Dennis Liu. All rights reserved. -->

[`ManagedPackageVerifier`](../../../src/Nvt.Core/Launcher/Verification/ManagedPackageVerifier.cs) 是 `Nvt.Core.Launcher.Verification` 的 internal 實作。使用者透過公開的 `IManagedVersionRepository.VerifyPackageAsync` 介面進行驗證，由 `FileSystemManagedVersionRepository` 實作。內部 verifier 的建構式必須提供 `ProductDescriptor`、`IProductPackagePolicy` 與 `PackageVerificationLimits`。`VerifyAsync(Stream package, UpdateCatalogVersionSnapshot candidate, CancellationToken cancellationToken)` 回傳既有的 `ManagedPackageVerificationResult`。成功結果保留 candidate 的精確版本、admission identity 與 release notes；launcher 旗標要求符合 descriptor 的 launcher identity，且 owner version、admission identity 與 manifest hash 全部取自同一 candidate。

呼叫端借出可讀、可 seek 的套件串流，在驗證與 internal plan 使用期間持續保有穩定讀取 custody；verifier 不關閉套件。不支援的 capability 不會透過無界 buffering 補救。完整壓縮內容只交由 `Files.BoundedFileReader.ReadAndHashAsync` 的 identity-only 模式計算雜湊，包含精確長度、單一 EOF 哨兵及最後長度／位置檢查。長度失敗先於雜湊不符，雜湊不符先於開啟 ZIP。凍結的公開對應為：I/O、存取或 malformed ZIP 回傳 `PackageUnavailable`；相同長度但不同 digest 回傳 `PackageMismatch`；不安全的封存形狀或總展開超限回傳 `UnsafeArchive`；manifest、checksum 或成員內容無效回傳 `InvalidPayload`。取消與 adapter 程式錯誤向外傳遞；adapter I/O 失敗仍使用凍結的 I/O 對應。 封存 admission 拒絕空封存、過多成員、不符合 ordinal root prefix 的路徑、反斜線、link 與 reparse 屬性。呼叫必要的產品路徑政策前，結構檢查保留 512 字元限制、Windows device name 與不安全 segment 規則。檔案路徑以忽略大小寫方式保持唯一。明確目錄項目必須沒有內容且路徑安全，並占用封存成員數；與來源相同，只有檔案路徑的唯一隱含父目錄納入 installed-directory 計數，重複的空目錄項目仍可接受。宣告長度先相減再相加；之後單一 `ExpandedByteBudget` 計算 manifest、checksum 與 payload 的實際位元組，總量超限優先於成員超限，並保留一位元組哨兵。

精確 manifest hash 必須先符合 catalog pin，必要 adapter 才會收到原始 bytes 與完整檔案清單。NFC 必須在回傳正規化 facts 前完成嚴格 JSON 與 schema 驗證。Core 獨立重查 ordinal product/runtime、candidate version、正值且有界的檔案大小、64 字元小寫 SHA-256、保留成員排除、重複路徑與封閉清單。應用程式檔案受展開位元組上限限制；執行檔上限只適用於已宣告的 launcher。Core 在非同步內容驗證前複製檔案清單。Launcher 宣告必須符合 descriptor 的精確路徑、支援的 protocol 及宣告成員長度／hash，再以 candidate 的精確 owner admission 與 manifest digest 呼叫 `ManagedLauncherIdentity.Create`。成功 adapter 不能略過這些檢查。 Checksum 使用嚴格 UTF-8、精確的 64 字元小寫 hash、兩個 ASCII 空白與安全相對路徑。路徑使用 ordinal 比較，清單精確包含每個宣告 payload 及 manifest digest。Invalid UTF-8、BOM、重複、缺少、額外項目、hash 變更及無效分隔符都會失敗。來源允許 LF 或 CRLF、空白行、項目重新排序及沒有最後換行的 EOF；這些可接受的 byte 形狀維持不變。

所有產品上限都必須明確提供正值，保留原有參數順序，`MaximumInstalledDirectories` 接在 `MaximumExecutableBytes` 後；verifier 也重查 record copy。以下凍結值由 NFC 提供，Core 沒有產品預設值：

| 限制 | NFC 值 | Core 合約 |
| --- | ---: | --- |
| 封存成員 | 4,096 | `MaximumArchiveEntries` |
| 完整壓縮位元組 | 134,217,728 | `MaximumPackageBytes` |
| 實際展開位元組 | 536,870,912 | `MaximumExpandedBytes` |
| Manifest 與 checksum 各自的位元組 | 1,048,576 | 共用 `MaximumManifestBytes` |
| Admission 文件位元組 | 4,096 | `MaximumAdmissionBytes`，供解壓消費端使用的正值保留 |
| 已宣告的 launcher 位元組 | 200,000,000 | `MaximumExecutableBytes`，亦受既有 identity 合約限制 |
| Installed files | 4,097 | 封存上限加上一個 admission 保留，使用 long 計數器 |
| Installed directories | 4,096 | `MaximumInstalledDirectories` |
| 相對路徑字元 | 512 | 既有 contract validation |
| UTF-8 release-note 位元組 | 65,536 | 既有 catalog snapshot factory，依位元組而非字元計數 |

來源 verifier 的 200 字元單一 asset-name 限制適用於 manifest 的 SBOM／provenance 欄位。這些欄位沒有納入 `PackageManifest`，因此 NFC 的嚴格 adapter 隨 schema 保留該 predicate。合成 adapter 測試涵蓋 199、200 與 201 字元；Core 不取得 release metadata authority。 `ManagedPackagePlan` 與 `ManagedPackagePlanResult` 均為 internal。成功 plan 保留存活的 ZIP reader、封閉且唯讀的檔案清單、精確文件 bytes、檔案／目錄數、展開 facts 與 owner-bound launcher。Plan 擁有 ZIP reader；Dispose 不關閉呼叫端持有的套件。Internal 解壓使用新的共用實際位元組預算，重查所有精確長度／hash，擁有並 Dispose destination streams；內容變更以來源訊息 `Archive content changed after admission.` 拒絕。已 Dispose 的 plan 不能解壓。Admission 與 installed-file 保留提供給 internal 安裝消費端；verifier 不建立安裝根目錄、staging tree、admission JSON、activation transaction 或 promotion。

來源至 Core 的套件測試使用 `ManagedPackageVerifierTests`：

| 凍結來源案例 | Core 證據 |
| --- | --- |
| `Security.cs: ChangedPackageNeverReachesZipAdmission` | 同名；保留長度／digest issue 順序，且 policy／destination admission 次數為零。 |
| `Security.cs: DuplicateAndLinkArchiveMembersNeverVerify` | 同名；保留忽略大小寫的重複路徑與 UNIX link，另涵蓋 Windows reparse 屬性。 |
| `ExpandedBytes.cs: UnderreportedZipEntryFailsVerifyAndInstallWithoutMaterialization` | 同名；保留 README 宣告為一位元組，且在 internal 解壓建立 destination 前拒絕。 |
| `ExpandedBytes.cs: Zip64DeclaredSizeOverflowFailsVerifyAndInstallWithoutResidue` | 同名；保留第一項正長度與第二項 `long.MaxValue`，且沒有 plan 或 destination residue。 |
| `Security.cs: NonCanonicalChecksumDocumentNeverVerifies` | 同名；保留 changed-hash 與 extra-line mutations。 |
| `Security.cs: InvalidManifestOrClosedPayloadNeverVerifies` | 同名；保留通用 product/version/hash/size/missing/extra 斷言；合成 role 與 unknown-field 在嚴格 policy projection 前拒絕。 |
| `ExpandedBytes.cs: ExactExpandedByteBudgetInstallsWhileOneByteLessFailsBeforeMaterialization` | 同名；保留精確成員總量與少一位元組拒絕，並比較 internal 解壓輸出 bytes。 |

表內來源檔名是 `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/` 下的 `FileSystemManagedVersionRepositoryTests.Security.cs` 與 `FileSystemManagedVersionRepositoryTests.ExpandedBytes.cs`。名稱包含 installation 的 Core 案例測試封閉解壓 plan；repository staging、atomic promotion 與 installed inventory 斷言仍由 NFC adoption 提供。 `PackageCeilingTests` 涵蓋凍結的成員、installed-file、目錄、文件、壓縮內容、已宣告的 launcher 與相對路徑上限及相鄰值，也檢查超過執行檔上限的應用程式仍可接受、不依賴中繼資料的實際展開、文件正值與 underreported documents。`PackageVerificationLimitsTests` 涵蓋零／負值、copied limits、原有參數順序、明確 NFC 值及既有 executable identity ceiling。`PackageIdentityAndChecksumTests` 涵蓋 forged normalized identity、launcher owner binding、嚴格 policy 拒絕與 checksum byte grammar。`PackageStreamAndPlanTests` 涵蓋沒有匯出的 Verification 型別、借用 custody、確定性取消、有界壓縮讀取故障、Files probe 順序、不可變 plan facts、Dispose、admission 後竄改與 destination write failure。前節 reader 案例直接涵蓋凍結的 512 MiB 實際預算與 overflow sentinel。

NFC 保留嚴格 schema、產品 payload role 與 allowlist、wire grammar、release metadata、韌體資料、信任與發行權限。套用[共用套件規則](#nfc-邊界與採用)。原有 NFC schema、套件、安裝、完整值、trace 與輸出位元組斷言通過後，才能刪除已移轉的通用 verifier 與 reader。影響 UI 的採用也必須在同一 recorded environment 維持 decoded pixels。Core 合成測試不能證明 NFC 產品或像素一致性；此 API 也不授權 Bootstrap 套件接線。

### 與凍結原始碼的刻意差異

Core 與凍結的 NFC verifier 有三處不同。每一處都是拒絕原始碼以其他方式處理的輸入，沒有任何一處會接受原始碼拒絕的輸入。

- `VerifyAsync` 在讀取前先檢查套件 stream 可讀取且可 seek，並檢查候選套件大小不超過 `MaximumPackageBytes`。任一項不符時回傳 `PackageUnavailable`。
- 讀取途中套件內容改變時，結果是 `PackageUnavailable`。原始碼回傳 `PackageMismatch`。
- internal plan 步驟有一個 `propagateReadFailures` 旗標。預設為 `false` 時，讀取套件期間的 `IOException`、`UnauthorizedAccessException` 與 `InvalidDataException` 回傳 `PackageUnavailable`，與 `VerifyAsync` 的說明一致。repository 安裝傳入 `true`，讓同樣的例外交給安裝自己的處理程序。該處理程序保留凍結的安裝分類：套件不存在或長度改變為 `PackageUnavailable`，資料格式錯誤為 `InvalidPayload`，其他 I/O 或存取失敗為 `PromotionFailed`。
- manifest 的檔案項目若名為 `RELEASE-MANIFEST.json` 或 `SHA256SUMS.txt`，會以 `InvalidPayload` 拒絕。

## Raw state access 與精確 writer custody

公開 API 位於 `Nvt.Core.Launcher.Persistence`。既有 read/load/save 類別與 `IVersionManagerStateReader` 仍位於 `Nvt.Core.Launcher.Activation`；`ILauncherBootstrapStateStore` 保留原有簽章，沒有 writer acquisition 成員。

```csharp
FileSystemVersionManagerWriteLease.TryAcquireAsync(
    string statePath, TimeSpan waitTimeout, CancellationToken cancellationToken)
    // ValueTask<VersionManagerWriteLeaseResult>
VersionManagerStateFile(string path, int maximumBytes)
LauncherBootstrapStateFile(string versionManagerStatePath, string pathSuffix, int maximumBytes)
LauncherBootstrapStateFile.DerivePath(string versionManagerStatePath, string pathSuffix)
    // string
```

兩個 raw file collaborator 都提供 `StatePathIdentity` 及 `ReadAsync(token) -> ValueTask<byte[]?>`。`VersionManagerStateFile` 另提供 `TryAcquireWriteLeaseAsync(waitTimeout, token)` 與 `WriteAsync(bytes, token) -> ValueTask`。`LauncherBootstrapStateFile` 提供 `TryWriteAsync(bytes, token) -> ValueTask<LauncherBootstrapStateSaveResult>`。NFC 明確提供凍結的 app-state 上限 **1,048,576 bytes**、launcher-state 上限 **65,536 bytes** 及 suffix `.launcher-bootstrap.v1.json`。Core 要求明確正值上限及非空白固定 suffix，不提供產品路徑或上限預設值。固定 suffix 會附加在完整正規化 app-state 路徑後，不同 canonical app-state path 保持 injective mapping。 `IVersionManagerStateStore` 繼承原有 reader 介面，保留 `TryAcquireWriteLeaseAsync(TimeSpan waitTimeout, CancellationToken cancellationToken)`、`SaveAsync(VersionManagerState state, CancellationToken cancellationToken)` 與預設 `TrySaveAsync`。預設 save mapping 傳遞取消，將 `IOException`、`UnauthorizedAccessException`、`InvalidOperationException` 對應至 `VersionManagerStateSaveIssue.Unavailable`，其他錯誤仍向外傳遞。

`VersionManagerWriteLeaseIssue` 保留 `None`、`Busy`、`Unavailable`。`VersionManagerWriteLeaseResult(issue, IDisposable? lease = null)` 保留成功結果必須擁有一個 disposable 的 invariant 與訊息 `A successful writer lease must own exactly one handle.` `Issue` 與 `IsAcquired` 描述取得結果；**authority 必須透過 `HoldsStatePath(statePath)` 檢查**。該方法驗證非空白參數，要求結果未 Dispose、custody 是 internal production 實作、handle 開啟且有效，並以 ordinal 比較正規化精確路徑。任意 disposable、其他路徑、已 Dispose 或 closed custody 都不授予 authority。`Dispose()` 只釋放一次；歷史 `IsAcquired` 在 Dispose 後仍為 true，與來源一致。Setup 在初次取得 writer 與 finalization 時均要求 `lease.HoldsStatePath(statePathIdentity)`；其他路徑或已失效的 receipt 無法授權任何一步。 取得寫入鎖前先驗證路徑。等待值為零時立即嘗試一次，`Timeout.InfiniteTimeSpan` 表示等到取得鎖或呼叫端取消。其他負值無效。Identity 是去除尾端 separator 的完整路徑，Windows 再以 invariant 大寫正規化。Sibling key 為 `.{original-state-filename}.{first-24-lowercase-SHA256-characters}.writer.lock`，對 UTF-8 identity bytes 計算雜湊。Lock 使用 `OpenOrCreate`、`ReadWrite`、`FileShare.None`、buffer size 1 與 `WriteThrough`。遇到原生共用違規碼 32 或 33 時，每 50 ms 重試一次。若指定有限等待時間，每次延遲最多為剩餘時間，到期仍有競爭才回傳 `Busy`。原有路徑／目錄、存取及其他 I/O 錯誤保持 `Unavailable`，取消向外傳遞。最後一次 retry 先嘗試開啟，失敗時才判斷 deadline。Dispose 後可以留下 lock file；檔案存在本身不授予 authority。

Raw read 保留來源的存在及檔案層級 reparse 檢查，再以 `Open`、`Read`、`FileShare.Read`、64 KiB buffer、`Asynchronous | SequentialScan` 開啟。長度小於 1 或超過明確上限時，在 capture 前拒絕。缺少、linked、空、過大或長度改變的檔案回傳 null；提前 EOF 保持 `EndOfStreamException`。完整 held stream 讀取只使用 Files 的 `BoundedFileReader.ReadAndHashAsync` capture 模式，包含單一 trailing-byte probe 及最後長度／位置檢查。讀取已 admitted 內容時會傳遞取消。NFC 的嚴格 adapter 在 raw read 前區分 Missing，並將 null 對應為 Invalid；raw bytes 本身沒有 canonical-state authority。這些 raw 檢查不提供獨立的 Files Windows stable-path custody。 App write 超過上限時使用原有訊息 `Version-manager state exceeds its bounded size.` Launcher write 對 overflow 與原有 I/O／access／invalid-operation 類別回傳 `Unavailable`；取消向外傳遞。兩者皆使用 `IO.AtomicOutput.WriteBytesAsync(path, bytes, token)`，Launcher 沒有另一套 temp write、flush、move 或 cleanup engine。呼叫端從嚴格 decode、journal decision、encode、publication 到交易剩餘步驟，都持有同一 app-state writer；launcher collaborator 不取得第二個 writer。AtomicOutput 擁有 publication mechanics，啟用與復原 journal semantics 仍由 Launcher 擁有。

NFC 保留嚴格 app-state／launcher-state codec、schema predicate、JSON depth 上限 **32** 與 **16**、root binding、預設 LOCALAPPDATA 路徑及產品檔名。Adapter 在 raw publication 前保留精確 parent-path 訊息 `Version-manager state has no parent directory.` 與 `Launcher state has no parent directory.`，並先完成 state validation 與 encoding，保留產品 load/result mapping。沒有使用 permissive `LocalJsonDocument` 或預設接受的 authority adapter。

### Persistence 測試對照

凍結測試位於 `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/`，Core 測試位於 `tests/Nvt.Core.Tests/Launcher/Persistence/`。

| 凍結來源案例 | Core 案例與保留邊界 |
| --- | --- |
| `JsonVersionManagerStateStoreTests.SaveAndLoadRoundTrip` | `StateFileTests.SaveAndLoadRoundTrip`：精確合成文件 bytes、adapter 解碼值、沒有 temp residue 與存活 caller custody；canonical JSON 斷言留在 NFC。 |
| `JsonVersionManagerStateStoreTests.CancelledSavePreservesPriorStateAndCleansTemporaryFile` | `StateFileTests` 同名方法涵蓋 app 與 launcher raw access，保留 prior complete bytes、合成值及 temp cleanup。 |
| `JsonLauncherBootstrapStateStoreTests.StatePathMappingIsInjective` | `StateFileTests` 同名方法使用明確合成 suffix，保留 full-path append，並涵蓋相鄰 canonical paths。 |
| `FileSystemVersionManagerWriteLeaseTests.RecoveryCapabilityIsLiveExactAndNotForgeable` | 同名 class/method，涵蓋等價路徑、其他路徑、任意 disposable 及 disposed capability。 |
| `FileSystemVersionManagerWriteLeaseTests.WindowsAbandonedProcessReleasesWriterForRestartConvergence` | 同名 class/method 使用 `hold-lock`，保留 60 秒啟動預算、10 秒 readiness bound、`LOCK_HELD` 與 ready marker、hard stop、2 秒 reacquisition bound。測試自行寫入 abandoned residue，child 不寫 temp file；residue 不授予 authority，後續完整 publication 也不刪除它。 |
| `JsonLauncherBootstrapStateStoreTests.NonCanonicalStateIsRejected` | `StateFileTests` 同名方法將精確 raw bytes 交給封閉的合成 codec 拒絕 malformed shape；原有 JSON schema 與 wire 案例留在 NFC。 |

`StateFileTests` 涵蓋兩個產品上限的少一／精確／多一、最小正上限 1 配合長度 0/1/2、零與負參數、空白 path/suffix、empty/missing 順序、file link 與實際 Windows sharing denial。`FileSystemVersionManagerWriteLeaseTests` 涵蓋實際獨立 writer、Windows canonical case folding、精確 hash key、Dispose、closed handle、physical exclusivity、取消及原有 result invariant。每次呼叫的 internal timing operations 以確定性方式檢查零與一 tick 等待、49/50/51 ms 邊界、精確 deadline 成功及 native code 31/32/33/34，不改變 global state。 `StatePublicationTests` 使用 IO 既有 per-call physical stream seam，實際寫入 prefix、使 async／disk flush 失敗，或在實際 disk flush 後、move 前取消，檢查 prior complete bytes、cleanup 與存活 writer custody。另涵蓋實際 native move denial、成功替換後的後續失敗、byte-identical replacement 的 native file identity 改變，以及 publication gate 前後的 writer contention。`StateStorePortTests` 只檢查 default-port exception mapping，不提供 physical write evidence。Native Windows 案例在其他系統明確 skip；無法建立 symbolic link 時也明確 skip。所有合成 fixture 使用唯一的系統 temp folder。

### Persistence 採用規則

套用[共用套件規則](#nfc-邊界與採用)。採用時使用套件，不以 ProjectReference 指向 Core checkout。嚴格 codec 與 state path 保持 narrow adapter；launcher recovery consumer 與 `ManagedMutationCoordinator` 共用這個存活 writer capability，檢查精確 app-state path，不建立第二個 lock owner。Setup 在初次取得 writer 與 finalization 時均要求 `HoldsStatePath(statePathIdentity)`，這是刻意偏離凍結 `ManagedInstallationSetup.cs:172–182,522–528` 只檢查取得結果的行為；注入的 state adapter 必須在各操作期間提供並持有精確設定 state path 的有效 writer。Caller 使用 Core owner，且原有產品 schema、完整值、trace、輸出 bytes 與 recovery evidence 通過後，NFC 才刪除已移轉的 writer／raw-read／atomic-publication 本體。影響 UI 的採用仍須在相同環境維持 decoded pixels 與既有 legacy font 值；這些 API 不授予 Bootstrap package wiring 或 release authority。

## Held executable lease

`Nvt.Core.Launcher.Windows.StableManagedExecutableLaunchLease` 是既有公開 `IManagedExecutableLaunchLease` 的 public adapter。owner 2026-12-16 決定：公開它，NFC 才能刪除自己的副本。公開成員為靜態 `TryAcquireAsync`（明確的大小與 digest）以及 port 成員。measurement（`TryMeasureAsync`、`TryAcquireMeasuredAsync`）與 `CopyToAsync` 及其結果 record、消費 tree custody 的 factory（`TryCreateAsync`、`TryCreateFromVerifiedTreeAsync`）、帶 test hook 的 overload 維持 internal，因為 NFC 不呼叫它們，因此沒有原生結構變成公開。Files 擁有所有原生路徑、樹、promotion 與相對寫入 custody。lease 提供精確 held `ExecutablePath`、其 parent `WorkingDirectory` 及 `TryValidateForStart()`。呼叫端須讓 lease 保持存活直到最後驗證與 process 建立；process 建立由 Processes 負責。 acquisition 與 measurement 必須提供正值 `maximumExecutableBytes`。NFC 透過符合 descriptor 的 `ManagedLauncherIdentity.Create` 合約提供凍結的 200,000,000 位元組 launcher 上限。application consumer 保留自己的 admitted package 上限，不會把 launcher 上限默默套用到無關 application 檔案。預期大小無效或 digest 為空，保留在路徑取得前回傳 `Tampered` 的順序。unsafe、reparse 或 changed custody 對應 `UnsafePath`；無法存取、contended 或 unavailable custody 對應 `Unavailable`。

`TryCreateAsync(ownedCustody, executableRelativePath, expectedSize, expectedSha256, maximumExecutableBytes, token)` 在每個結果都接收 custody 所有權。依序檢查取消、正值上限、精確長度、凍結 PE 條件，使用 `Files.BoundedFileReader.ReadAndHashAsync` 對完整 held bytes 計算雜湊、ordinal 比對 digest，再驗證封閉 held tree。不新增私有雜湊迴圈。成功時所有權轉入 lease；失敗或取消釋放串流與 custody。完整內容 EOF 與最後長度／位置檢查仍由 Files 提供。 `TryCreateFromVerifiedTreeAsync` 是獨立的 internal 路徑，要求呼叫端已在相同 held tree 下驗證完整 package 內容；保留精確長度、PE 與 topology 檢查，不重複雜湊已證明內容。outer-launcher 路徑雜湊自己的執行檔，同時持有周圍 declared tree 的封閉 topology；其他 payload 位元組驗證屬於完整 application activation。兩者均不驗證產品 JSON，也不取代必要 NFC admission adapter。僅捕捉 topology 不授予 release content 權限。

PE 檢查保留最少 64 位元組 DOS header、精確 `MZ`、`0x3C` 的 signed little-endian offset、offset 至少 64 且不超過長度減四，以及精確四位元組 `PE\0\0` signature。`CopyToAsync` 使用 create-new 輸出、凍結的 65,536 位元組 buffer、非同步 flush 與 flush-to-disk，原內容 custody 持續存活。measurement 使用相容 net8.0 的小寫 SHA-256。 來源至 Core lease 測試對照：

| 凍結來源案例 | `StableManagedExecutableLaunchLeaseTests` Core 案例 |
| --- | --- |
| `FileSystemManagedVersionRepositoryTests:65 AcquiredApplicationLeaseDeniesExecutableSwapUntilReleased` | 同名方法；合成 descriptor-relative 執行檔在 Dispose 前不可替換 |
| `FileSystemInstalledLauncherRepositoryTests:196 AddedChildAfterManifestProofFailsClosedAndReleasesCustody` | 同名方法；通用實體 proof 與 release 斷言 |
| `AcquiredLauncherLeaseClosesAncestorAdmissionRace` | 同名方法，保留一／兩層祖先 |
| `SameLengthLauncherBytesChangedReturnsTamperedBeforeLeaseAdmission` | `SameLengthExecutableSwapFailsContentAdmission` |
| `DeclaredNonLauncherMemberChangedIsRejectedByApplicationActivationAfterLeaseAdmission` | `VerifiedTreeDoesNotRehashContentButOuterLauncherDoes` 描述通用分工；完整產品 activation 斷言仍留在 NFC |
| `RepositoryLeaseRejectsLateChildBeforeLauncherProcessStart` | `SharedProbeLateChildFailsFinalStartValidation` |

其他案例涵蓋 PE 大小／offset 精確及相鄰邊界、全部 signature 位元組、199,999,999／200,000,000／200,000,001 位元組 sparse executable、每個 acquisition 與 transferred-custody 入口的無效上限、digest／大小順序、取消及 no-replace copy。實際 Windows child 證據使用共用 test probe：複製整個 framework-dependent 輸出目錄，只把 apphost 改為 descriptor 路徑。案例在 custody 持續存活時啟動該執行檔；確定性的 late-child gate 在產生 child 或 marker 前拒絕 start。 NFC 保留嚴格 manifest／admission schema、產品名稱與安全路徑政策、release-coupled identity 權限、firmware、信任、發行核准與產品 process orchestration。採用使用獨立版本 nupkg、精確 `[x]` 版本、locked restore、限制來源映射及記錄的 source／package SHA-256。只有原呼叫端透過此 port 在 start 前後保留相同 held identity、原 schema／產品／值／trace／output 斷言通過，且必要 UI 像素比較相同後，NFC 才刪除舊 lease adapter。Core 測試不授予 Bootstrap 套件 wiring 權限。

## 啟用與 mutation 協調

僅依賴 BCL 的 `Nvt.Core.Launcher.Coordination` 公開 API 包含：

- [ManagedActivationCoordinator](../../../src/Nvt.Core/Launcher/Coordination/ManagedActivationCoordinator.cs)：`(managedRoot, stateStore, repository, process, readyDeadline = null)` 與 `RunAsync(token) -> ValueTask<ManagedLauncherResult>`。
- [LauncherBootstrapCoordinator](../../../src/Nvt.Core/Launcher/Coordination/LauncherBootstrapCoordinator.cs)：`(managedRoot, statePath, appStateStore, launcherStateStore, repository, process, readyDeadline = null)` 與 `RunAsync(token) -> ValueTask<LauncherBootstrapResult>`。
- [ManagedMutationCoordinator](../../../src/Nvt.Core/Launcher/Coordination/ManagedMutationCoordinator.cs)：明確 managed root 與精確 state path、state／repository／fence 介面，以及必要的 `IManagedPackageSelection`、`IManagedRetentionPolicy`。提供 initialization、READY-qualified initialization、prepared install／delete、activation preparation／cancellation 與 retention acknowledgement。`ManagedMutationSnapshot` 包含 durable state、完整 inventory，以及獨立 state／inventory issue。
- [ManagedVersionSeedBootstrapper](../../../src/Nvt.Core/Launcher/Coordination/ManagedVersionSeedBootstrapper.cs) 與 `ManagedVersionSeedPolicy`：明確 destination／packaged-seed 介面、canonical single-admission seed policy，以及 `EnsureInitializedAsync(writerLeaseTimeout, token)`。
- [ManagedApplicationStartupCoordinator](../../../src/Nvt.Core/Launcher/Coordination/ManagedApplicationStartupCoordinator.cs) 接受執行中的版本、`IApplicationReadySignal` 和 `IVersionManagementExperience`。`CompleteStartupAsync(token, isReadOnly = false)` 先回報 READY，再初始化版本管理。回傳的 `ManagedApplicationStartupResult` 包含 READY 結果。`Snapshot` 是完整的 `VersionManagementSnapshot`，包含版本清單、更新目錄和探索狀態。

Core 沒有已安裝 application 的 coordinator。上層透過 repository 的 `FileSystemManagedVersionRepository.ReadInstalledApplicationAsync(managedRoot, admission, displayName, launchEntryPoint, iconRelativePath, cancellationToken)` 讀取已安裝 application facts，取得 `InstalledApplicationMetadata`。Caller 提供精確 installed admission 與 presentation 值，並自行以 `IVersionManagerStateReader.LoadAsync` 解析 active version、以 `IManagedVersionRepository.InventoryAsync` 檢查 inventory 健康狀態。Repository 驗證 admission 與 executable custody，並解析產品允許的 icon path，不做 initialization write 或 recovery。上層建立或移除捷徑；Core 不提供 shortcut writer 或 application registry。Caller 從已驗證 durable state 提供 managed root，Core 不從產品名稱推導。

`IManagedApplicationProcess` 與 `IManagedLauncherProcess` 保留精確 executable lease、READY result／admission 與 authoritative lifetime 合約。Contained creation、inherited handle、Job、protocol decoding 與 cleanup 委派給 process implementation。協調層不宣告 native structure 或 execution token。Process 介面從 start entry 起執行 READY budget；凍結的 cleanup-confirmation extension 最多仍為十秒。

### Writer scope 與 durable 順序

Application supervision 在 load、root validation、完整 inventory、executable custody、launch-journal save、READY 與 commit／rollback 全程持有 state store 的精確 writer receipt。State-store adapter 必須為其精確 canonical app-state path 取得 production writer。`ManagedActivationCoordinator` 取得寫入鎖和等待 App 回報 READY 時，分別使用 60 秒的 `ManagedLauncherEntryCoordinator.StartupHangGuard`。只有它的 `readyDeadline` 參數可覆寫 App 的 READY 等待時間，且必須為正值。Bootstrap 每次等待 Launcher 回報 READY 的上限是它的三倍（180 秒），回復舊版 Launcher 時也一樣。因此新版 App 啟動卡住時，Launcher 能在同一次啟動內判定失敗並回復舊版。Launcher 本身卡住時，要等滿 180 秒才判定失敗。匯入 seed、選擇版本和提交時，Bootstrap 等待寫入鎖最多一個 `StartupHangGuard`（60 秒）。Process creation 前保存 requested 與 recorded launcher phase；nested READY 期間釋放 writer，之後重新取得同一 writer 並重載兩份 durable state。Commit 要求重載後的 admission、root、active app 與精確 recorded launcher identity 一致。Bootstrap 等待寫入鎖達到上限後，才會因爭用而回傳 `Busy` 或 `StateUnavailable`。寫入鎖的 I/O 錯誤、權限變動與儲存失敗仍回傳各自的具型別結果。launcher-state store 不提供第二個 writer。Recorded fallback 不以 directory scanning 或 app candidate 取代。`ManagedActivationCoordinator` 以同一個 private 方法處理三條回退失敗路徑：記錄失敗、儲存狀態並對應結果。

每次啟動應用程式或回退時，`FileSystemManagedVersionRepository` 都會先開啟所選版本的檔案，在完整盤點時驗證一次，再依驗證過的 manifest 選出執行檔。這些檔案的控制代碼會保留到程序建立完成。若盤點不完整，協調器會回傳 `StateUnavailable`，不啟動程序。

在 `Requested` 階段，`FileSystemManagedVersionRepository` 驗證候選版本時，若因共用違規（Windows 錯誤 32）或鎖定違規（錯誤 33）而無法讀取該版本的檔案，`ManagedActivationCoordinator` 會回傳 `StateUnavailable`，不儲存狀態，也不啟動任何程序。檔案解鎖後，下次執行會重試同一筆啟用請求。其他讀取失敗（包括拒絕存取）仍會將候選版本判為損毀，並執行回復。

Bootstrap 從選擇版本到完成啟動都持有 Bootstrap 生命週期租約。取得狀態寫入鎖後，先排除互相衝突的紀錄，再依序檢查 Launcher 和 App 程序。兩者都回報 `Exited` 後，才會變更紀錄、復原已準備的安裝或刪除，或選擇要啟動的程序。即使 READY 已清除其中一筆或兩筆啟動紀錄，也要檢查。重啟請求處於 `Requested` 階段時，正在關閉的 App 可能仍持有租約。若 App 回報 `Active`，Bootstrap 每 250 毫秒重查一次，最多等 5 秒。App 一回報 `Exited` 就繼續啟動。等待期間取消，兩份紀錄都維持原狀。其他階段不等待。若任一程序仍在執行或無法取得狀態，Bootstrap 不寫入狀態，也不啟動程序。

若安裝或刪除仍待處理、紀錄互相衝突，或 Launcher 紀錄與 App 的一般啟動紀錄或啟用請求並存，受阻時回傳 `AppMutationPending`。其餘無法確認程序已結束的情況回傳 `TerminationUnconfirmed`，並帶回紀錄中的候選 Launcher 或現用的 Launcher。有無備援版本都要做相同檢查。

確認兩個程序都已結束後，Bootstrap 先清除 App 的一般啟動紀錄並儲存，再清除 Launcher 的一般啟動紀錄。若 App 仍為 `Requested`，就啟動現用的 Launcher 重試該請求。現用的 Launcher 也能接續處理 App 的候選版本或回退紀錄。直接呼叫 `ManagedActivationCoordinator` 時，每一種已記錄的啟動都會檢查 App 程序，包括 `CandidateLaunchRecorded` 和 `RollbackLaunchRecorded`。無法確認已結束時，會保留紀錄，回傳 `TerminationUnconfirmed` 和紀錄中的候選版本，不啟動程序。

若候選 Launcher 啟動中斷且有備援版本，Bootstrap 只寫入一次回退紀錄，且只啟動紀錄中最後確認可用的 Launcher。候選版本可能已回報 READY，只是提交時中斷，因此復原時會保留 `Failed` 原值。下次一般啟動仍可重試該候選版本。若回退紀錄儲存失敗，會回傳 `StateUnavailable`，並在 `FailedLauncher` 帶回候選版本。下次啟動從最後儲存的紀錄繼續。若沒有先前確認可用的 Launcher，Bootstrap 會將候選版本記為失敗，清除待處理紀錄並回傳 `StartFailed`。下次啟動可以重新嘗試該版本。

Bootstrap 確認候選 Launcher 啟動失敗時，會將該版本記入 `Failed`，與回退紀錄一併儲存。回退成功後，每次一般啟動時，Bootstrap 會比對現用 App 的版本、准入識別碼與發行清單雜湊值。若三者都與 `Failed` 中記錄的 Launcher 所屬 App 相符，Bootstrap 就會直接驗證並啟動原本的 Launcher，無須取得失敗版本的啟動租約。App 套件的完整性檢查仍涵蓋清單中的所有檔案，包括 Launcher。

候選 Launcher 啟動期間，若 App 在回報 READY 前當機或被使用者關閉，Bootstrap 也會將這次啟動記為 Launcher 失敗，回退成功後會略過該 Launcher，直到使用者切換 App 版本。

若要在暫時性失敗後重試，請先切換到其他 App 版本，再重新啟用該 Launcher 所屬的 App 版本。這次啟用仍由原本的 Launcher 執行。Bootstrap 透過 READY 確認啟用的是指定的 App 版本，且完整的准入資料相符後，就會清除 `Failed`。下次一般啟動會重試該 App 所附的 Launcher。App 自動回退時會保留失敗紀錄。

Admission 後的一般 failure 與 candidate rollback 分開處理。 `ManagedMutationCoordinator` 在載入或改變 mutation authority 前，另檢查 `VersionManagerWriteLeaseResult.HoldsStatePath(statePath)`。任意 disposable、foreign-path capability 與已 Dispose receipt 回傳 unavailable state。單一 instance 的 mutation semaphore 排序呼叫；production app-state writer 提供跨 process exclusivity。不以私有 lock-file owner、latest-snapshot save coordinator 或 undo service 取代 durable journal。`LauncherBootstrapCoordinator` 以同一個 private 方法啟動既有 launcher 與候選 launcher，兩者只有 READY 處理與失敗後續動作不同。

安裝時會先儲存準備紀錄（prepared journal），再由 repository 將版本移到正式目錄（promotion），接著讀取完整的版本清單、套用保留建議並儲存提交結果。若提交時儲存失敗，或程序在提交前中斷，系統會保留紀錄，供下次以可寫入模式重新載入時復原。重新啟動時，`LauncherBootstrapRuntime` 會將版本儲存庫交給 `LauncherBootstrapCoordinator`。確認兩個程序都已結束後，Bootstrap 必須持有對應狀態檔的寫入租約，且 Launcher 沒有待處理的啟動紀錄，才能沿用可寫入初始化的復原流程。執行中的桌面程式仍可在持有寫入鎖時自行復原，無須檢查自己是否已結束。安裝目標不存在時會清除紀錄，已準備的刪除也能接續完成。復原結果儲存成功後才會繼續啟動。

若已移入正式目錄的版本健康且准入資料與準備紀錄相符，Bootstrap 會提交安裝結果。復原安裝或完成已準備的刪除時，都會保留 `RetentionReviewDue` 原值。Bootstrap 沒有產品的保留政策，因此安裝時漏存的提醒會等到下次成功安裝且符合政策時才設定。刪除後，桌面程式會稍後清除原有的提醒。

若仍有未解決的紀錄，包括直接建立 Bootstrap 協調器而未提供版本儲存庫的情況，Bootstrap 會回傳 `AppMutationPending`。此時若直接呼叫 `ManagedActivationCoordinator.RunAsync`，會回傳 `StateUnavailable`，不寫入狀態，也不啟動子程序。

若在準備紀錄儲存後取消安裝或刪除，`ManagedMutationCoordinator` 會在仍持有同一把寫入鎖時，立即以 `CancellationToken.None` 重新載入已儲存的狀態。重新載入時會先檢查 Launcher 的保護狀態（fence），再呼叫 `ReconcilePendingMutationAsync`。復原時會依原紀錄重試刪除，或在安裝目標不存在時清除安裝紀錄。若版本已移到正式目錄，只有在版本健康且實際讀到的准入資料與紀錄完全相符時，才會准入該版本並清除紀錄。若 Launcher 阻擋復原、無法讀取完整版本清單、儲存失敗或復原時發生 I/O 錯誤，則保留紀錄。無論復原結果如何，呼叫端都會收到原本的取消例外。

Delete 保留 policy、明確 rollback-loss consent、launcher fallback-owner retirement、prepare-save、guarded filesystem delete、inventory、commit 順序。精確 target 已不存在仍可收斂為 committed；recovery failure 或 unavailable inventory 保留 journal。完整 durable source／registry authority 在兩種轉移後保持不變。 `IManagedPackageSelection` 必須從 caller 目前已驗證 catalog 選出指定版本；source、active-version 或 catalog authority 改變時回傳 null。Core 重新檢查回傳版本，並保留 package factory 的機械 identity／limit 檢查。Source check 與 discovery supersession 由 `VersionManagementExperience`（L12）負責，經 coordinator 的 hook 在 gate 內 supersede discovery；沒有 hook 時，caller 進入 mutation 前自行 supersede discovery。UI snapshot 留在上層。`IManagedRetentionPolicy` 提供 NFC 凍結 advice：成功 update 且超過 **三個 healthy version** 才提醒，降至 **三個或以下** 可清除提醒。Core 儲存 reminder，不提供 retention threshold、自動刪除或 consent policy。 Install 與 delete 共用 pending mutation 恢復及 inventory 更新步驟，保留各自的失敗結果與 snapshot 發布順序。

一般初始化只嘗試取得一次寫入鎖，不等待。App 回報 READY 後，可寫入的初始化流程會等到取得寫入鎖或生命週期取消，取得鎖後才重載已儲存的狀態。唯讀 initialization 不取得 writer，也不恢復 prepared mutation。唯讀啟動一律走唯讀路徑。可寫入時，只有 `Reported` 會呼叫 `InitializeAfterManagedReadyAsync`。其他結果都走一般初始化流程。匯入 seed 前會檢查寫入鎖等待值是否為正值或 `Timeout.InfiniteTimeSpan`，不覆蓋 invalid 或不同 root 的 durable state，取得 lease 後重載，只接受一個 canonical admission 與一個 healthy inventory row，不以 directory scanning 尋找 seed。

### 協調測試對應

凍結來源位於 `tests/NvtFwCombiner.Application.Tests/VersionManagement/`；Core 位於 `tests/Nvt.Core.Tests/Launcher/Coordination/`。

| 凍結來源 case | Core case |
| --- | --- |
| `ManagedActivationCoordinatorTests.cs:11 ReadyCommitsCandidate` | `ManagedActivationCoordinatorTests.ReadyCommitsCandidate` |
| `ManagedActivationCoordinatorTests.cs:33 FailureRollsBackExactlyOnce` | `ManagedActivationCoordinatorTests.FailureRollsBackExactlyOnce` |
| `ManagedActivationCoordinatorTests.cs:200 CandidateLaunchJournalFailureStartsNoProcess` | `ManagedActivationCoordinatorTests.CandidateLaunchJournalFailureStartsNoProcess` |
| `ManagedActivationCoordinatorTests.cs:277 ReadyCommitFailureRestartsDirectlyIntoRecordedRollback` | `ManagedActivationCoordinatorTests.ReadyCommitFailureRestartsDirectlyIntoRecordedRollback` |
| `ManagedActivationCoordinatorTests.cs:310 RollbackCommitFailureRestartsOnlyRecordedFallback` | `ManagedActivationCoordinatorTests.RollbackCommitFailureRestartsOnlyRecordedFallback` |
| `ManagedActivationCoordinatorTests.Concurrency.cs:10 ConcurrentLaunchersStartRequestedCandidateOnlyOnce` | `ManagedActivationCoordinatorTests.ConcurrentLaunchersStartRequestedCandidateOnlyOnce` |
| `ManagedActivationCoordinatorTests.ActiveLaunchAttemptRecovery.cs:9 ActiveTerminationUnconfirmedBlocksSecondRunThenRecoversAfterExit` | `ManagedActivationCoordinatorTests.ActiveTerminationUnconfirmedBlocksSecondRunThenRecoversAfterExit` |
| `LauncherBootstrapCoordinatorTests.cs:16 FirstVerifiedLauncherBecomesActiveOnlyAfterReadyAndDurableReload` | `LauncherBootstrapCoordinatorTests.FirstVerifiedLauncherBecomesActiveOnlyAfterReadyAndDurableReload` |
| `LauncherBootstrapCoordinatorTests.cs:364 EveryCandidateStateSaveFailureFailsClosed` | `LauncherBootstrapCoordinatorTests.EveryCandidateStateSaveFailureFailsClosed` |
| `VersionManagementExperienceTests.Transaction.cs:9 InstallCommitSaveFailureConvergesFromDurableJournalAfterRestart` | `ManagedMutationCoordinatorTests.InstallCommitSaveFailureConvergesFromDurableJournalAfterRestart` |
| `VersionManagementExperienceTests.DeleteRecoveryTransaction.cs:84 DeleteRecoveryCommitSaveFailureRemainsJournaledUntilNextRestart` | `ManagedMutationCoordinatorTests.DeleteRecoveryCommitSaveFailureRemainsJournaledUntilNextRestart` |
| `ManagedActivationCoordinatorTests` 與 concurrency／fail-closed／launch-lease／active-recovery partial 的其餘通用 cases | `ManagedActivationCoordinatorTests` 與 `LauncherBootstrapCoordinatorTests` 的同名方法 |
| `LauncherBootstrapCoordinatorTests` 與 `ActiveRecoveryMatrix` cases | 兩筆一般啟動紀錄並存時，由 `LauncherBootstrapCoordinatorTests.DualActiveGuardsRemainWhenEitherExitIsUnconfirmed` 驗證拒絕啟動，由 `CoordinationCrashMatrixTests.DualActiveGuardsClearAfterBothExitsAndAllowAnotherStart` 驗證復原與再次啟動。若 Launcher 復原時仍有 App 的一般啟動紀錄，`ApplicationActiveGuardWithLauncherRecoveryJournalWaitsForBothExits` 驗證兩個程序都必須結束，`LauncherBootstrapRuntimeTests.BootstrapResumesLauncherRecoveryAfterFailedSave` 驗證任一筆儲存失敗後仍可重新啟動。 |
| `VersionManagementExperienceTests.Transaction`、`DeleteRecoveryTransaction` 的通用 cases | `ManagedMutationCoordinatorTests` 同名方法；source／catalog policy 改用合成 selection 介面 |
| `ManagedVersionSeedBootstrapperTests` | `ManagedVersionSeedBootstrapperTests` 同名方法 |
| `ManagedApplicationStartupCoordinatorTests` READY／唯讀 dispatch | `ManagedApplicationStartupCoordinatorTests` 同名方法 |
| `ManagedApplicationStartupCoordinatorTests.ManagedReadyInitializationWaitsThenReloadsDurableState` 與一般 zero-wait contention | `ManagedMutationCoordinatorTests.ManagedReadyInitializationWaitsThenReloadsDurableState`，使用 production writer |

`CoordinationCrashMatrixTests` 共 **135 個完整狀態與執行順序案例**。原有的 105 個案例組合七種 App 狀態、五種 Launcher 狀態和三種程序檢查結果。另有 30 個案例檢查 Launcher 已結束而 App 仍在執行或狀態不明的情況。`FailedRollbackSaveAfterAppRecoveryNamesFailedLauncher` 檢查儲存失敗後的候選版本身分。矩陣另涵蓋 READY 後 commit 前 crash、兩種 rollback READY commit failure、guard-clear save failure，以及 inventory unavailable 時兩份 serialized journal 的保存。封閉合成 codec 將每個 durable 欄位序列化至實際 temporary state file；process trace 證明 app READY 全程持有 writer，而 launcher READY 釋放後重新取得。`ManagedMutationCoordinatorTests` 另涵蓋真實 writer capability rejection、唯讀 recovery exclusion、兩份 journal fencing、consent／retirement 順序、cancellation 與 callback identity 檢查。 矩陣也比對 READY 較慢及逾時後的序列化紀錄。`CoordinationBoundaryTests` 涵蓋啟用版本時取得寫入鎖的時限、App READY 與 seed 等待時間的正值與非正值覆寫，以及 canonical seed 數量為零、一、二的邊界。Native elapsed-time／handle／Job 行為由 contained-process implementation 負責。`InstalledApplicationStartTests` 讓兩個合成 app 走共用 READY path，檢查狀態不變、不寫任何檔案、每個 lease 都釋放。`InstalledApplicationTests` 檢查 installed facts、失敗時不回傳資料與 custody 釋放。Runtime fixture 使用 system temp 下的唯一資料夾；合成協調測試不證明產品 wire schema、firmware 或 UI parity。

### 協調採用規則

NFC 保留嚴格 state／manifest／catalog codec、product identity／payload policy、source／registry policy、UI composition（version-management experience 與其 discovery session 自 L12 起在 Core）、retention advice、consent、firmware、信任與發行權限。Adapter 提供 validated state／selected package、精確 state-store writer、product-bound process／repository 介面及 presentation path。完整 engine behavior 必須將 native process、physical repository implementation 與這些 owner 組合。 套用[共用套件規則](#nfc-邊界與採用)。只有 adapter 使用 Core，且原有完整值、process／writer trace、durable bytes 與 recovery assertion 不變時，NFC 才刪除已移轉的 supervisor 及 journal／mutation 本體。影響 UI 的採用另須相同環境下 decoded pixels 不變，並保持八個 legacy font 值；此抽取不授予套件發布或 Bootstrap package-wiring 權限。

## 封閉安裝與已安裝清單

`Nvt.Core.Launcher.Repository` 新增 `FileSystemManagedVersionRepository`、`FileSystemInstalledLauncherRepository`、`FileSystemLauncherInstallationSelfTest`、`IManagedVersionAdmissionCodec` 與 `InstalledApplicationMetadata`。Repository 必須接收 `ProductDescriptor`、必要的 `IProductPackagePolicy`、明確的 `PackageVerificationLimits` 及嚴格 admission codec。沒有產品預設建構式或寬鬆 codec。呼叫端為每次操作提供 managed root、update-source root 與精確 catalog／installed admission。 本節在前述凍結 baseline 擷取的來源片段：

- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedVersionRepository.cs`：來源檔 admission、inventory、精確受保護刪除及 application lease 編排；產品 JSON 與 executable role 留在 adapter； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedVersionRepository.Installation.cs`：staging、reservation、解壓後 proof、不覆蓋 promotion、冪等性及精確 cleanup；產品進度呈現留在呼叫端； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedPackageVerifier.cs`：只有 installed proof 與預期 installed-file 清單。ZIP verification、checksum grammar 及實際位元組 accounting 使用既有 Verification collaborator。
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemInstalledLauncherRepository.cs`：owner-bound identity、封閉 topology 及 launcher／application 個別內容 proof； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemLauncherInstallationSelfTest.cs`：依序執行的唯讀 observation 與最後 durable snapshot 比對；產品 state path 與嚴格 state reader 由呼叫端提供； `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/LauncherInstallationSelfTest.cs`：query port 與正規化唯讀 result。
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedPathSafety.cs`：repository source confinement、精確 version child 與 bounded-read result mapping；安全 payload grammar 使用 Contracts validated receipt 與必要的產品 callback。

`InstallAsync`、`InventoryAsync`、`DeleteAsync`、`VerifyPackageAsync` 與 `AcquireApplicationLaunchLeaseAsync` 保留既有 `IManagedVersionRepository` 簽章。`FileSystemInstalledLauncherRepository` 實作既有 owner-bound verification 與 launch-lease port。ZIP plan、解壓 destination、native handle 與 fault gate 保持 internal。Files 擁有 relative write creation、ancestor／tree custody、held promotion 與精確 cleanup。Repository 不新增 native custody partial，也不使用一般 AtomicOutput 寫入 payload tree。 安裝先取得已存在 managed root 的 held custody，才 admission 來源。已驗證 package plan 保留精確 payload-file 數量、implicit directory 與實際 expanded bytes，再加入 admission document。解壓使用 plan 的 bounded reader 及 admission 後內容 digest；Repository 透過同一 relative write tree 寫入嚴格 adapter 的有界 admission bytes，檢查檔案數量、大小與目錄結構。釋放任何檔案控制代碼前，先將所有套件檔案寫入磁碟，包括 admission 文件。任一檔案寫入磁碟失敗，安裝就會在重新命名前停止。全部成功後，才在同一磁碟區將目錄改為正式名稱，取得該目錄的控制權並重新驗證完整套件。這個步驟不會覆蓋既有版本。只有通過此 proof 的相同 admission 才具冪等性；同版不同 identity 絕不取代既有 tree。失敗的 `ManagedVersionInstallResult` 可在 `FailureDetail` 指出失敗步驟；這是穩定的診斷字串，不含路徑、例外訊息或 UI 文字。改判為 `CleanupIncomplete` 的結果保留最初造成失敗的步驟。成功時，以及該失敗沒有記錄步驟時，`FailureDetail` 為 null。精確 cleanup 成功時傳遞取消；foreign child 或被替換的 identity 阻止 cleanup 時，回傳 `CleanupIncomplete` 並保留 foreign content。

NFC 明確提供凍結上限：**4,096 archive entries**、**4,097 installed files**、**4,096 installed directories**、**134,217,728 compressed package bytes**、**536,870,912 actual expanded bytes**、**1,048,576 manifest／checksum bytes**、**4,096 admission bytes** 及 **200,000,000 launcher／Bootstrap executable bytes**。Held installed tree 包含 admission 的總上限為 **536,875,008 bytes**。Contracts path receipt 保留 **512 個 relative-path 字元**。Repository 透過既有 verifier 重新檢查 copied positive limits，並使用 Files reservation limits；不為其他 application 放寬任何上限。 Installed proof 先比較嚴格解碼的精確 admission，再檢查 manifest digest 與產品解碼，接著驗證 checksum、實際總內容及封閉檔案清單。Missing、modified、unexpected、unreadable 與 activation-failed observation 保留 typed damage category。完整 directory enumeration 失敗或 unadmitted observation 中的目錄消失時，回傳 `Unavailable`，不發布部分 inventory。健康 self-admission 在呼叫端提交 application state 前，仍只是 unadmitted observation。刪除先檢查取消、active protection 與 tree safety，非空目錄須有相符 admission，並依序移除 payload entry、admission 與版本目錄，讓中途失敗的刪除仍可重試。

Application lease acquisition 驗證完整 package，並選擇 descriptor 的精確 application path，再把 Files custody 移交既有 executable lease。Launcher lease acquisition 驗證自己的 bytes，並持有完整 declared topology；完整 application activation 負責其他 payload bytes。Self-test 載入嚴格 application／launcher state，檢查精確 root、active、owner 與 transaction predicate，驗證 active launcher，觀察 descriptor 指定且有界的 Bootstrap，並重新讀取兩個 durable snapshot。最後 authority 有變動時，以 `StateChanged` 丟棄兩項 observation；query 不寫 state，也不啟動 process。 `ReadInstalledApplicationAsync(managedRoot, admission, displayName, launchEntryPoint, iconRelativePath, token)` 回傳 installed version、product identity、display name、精確 executable path、呼叫端提供且 fully qualified 的穩定 launch entry point，以及已驗證的 installed icon path。觀察過程需要 application proof 與存活 custody。Display name、launch routing 與 icon selection 屬於呼叫端。回傳 metadata 不授予 launch authority，也不建立或移除桌面捷徑。第二個合成 application 透過同一 repository API 提供不同 descriptor 與 presentation path；process start 仍走既有 contained-process 與 READY 路徑。

### Repository 測試對照

凍結測試位於 `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/`，Core 對應測試位於 `tests/Nvt.Core.Tests/Launcher/Repository/`。

| 凍結來源案例 | Core 案例 |
| --- | --- |
| `FileSystemManagedVersionRepositoryTests:21 InstallPromotesClosedPayloadAndInventoryDetectsTamper` | `FileSystemManagedVersionRepositoryTests` 同名方法 |
| `WriteCustody:46 InstallRejectsNestedJunctionRaceWithoutOutsideWriteOrPromotion` | `RepositoryWriteCustodyTests` 同名方法 |
| `WriteCustody:88 InstallBlocksVerifiedFileRewriteAndRejectsLateChildBeforePromotion` | `RepositoryWriteCustodyTests` 同名方法 |
| `WriteCustody:119 InstallReportsCleanupIncompleteWhenForeignChildPreventsExactCleanup` | `RepositoryWriteCustodyTests` 同名方法 |
| `WriteCustody:189 InstallPromotionNeverReplacesLateDestination` | `RepositoryWriteCustodyTests` 同名方法 |
| `InventoryRead:13 InventoryEnumerationFailureReturnsUnavailableWithoutPartialFacts` | `FileSystemManagedVersionRepositoryTests` 同名方法 |
| `Security:364 IdenticalInstallIsIdempotentButChangedIdentityConflicts` | `FileSystemManagedVersionRepositoryTests` 同名方法 |
| `Security:507 UnadmittedDirectoryIsDamagedAndForgedDeleteIsBlocked` | `FileSystemManagedVersionRepositoryTests` 同名方法 |
| Inventory disappearing-directory、精確 damage 與 deletion 案例 | `RepositoryInventoryReadTests` 與 `FileSystemManagedVersionRepositoryTests` 對應方法 |
| Application lease 與 installed-launcher content／custody 斷言 | `InstalledApplicationTests` 對應方法 |

`RepositoryBoundaryTests` 涵蓋 archive、installed-file、directory、admission 與實體 expanded-byte 的精確上限和相鄰值，以及 copied parameter 的零／負值。`RepositoryVerificationBoundaryTests` 從來源檔 repository 入口檢查 compressed-package、manifest／checksum、relative-path 與 executable-parameter 上限及相鄰值。`RepositoryWriteCustodyTests` 新增實體 short write、post-plan tamper denial、underreported ZIP length、ZIP64 overflow、確定性的 staging／promotion 取消及 foreign staging replacement 保留。`RepositoryCrashTests` 在 verified staging 或 promotion 後停止真實 child，並於 restart 檢查實體 prefix 與 unadmitted observation。`LauncherInstallationSelfTestTests` 涵蓋 read 順序、最後 snapshot 變動、唯讀語意及 Bootstrap 上限。Windows custody 或必要 ancestor access 不可用時，native 案例明確 skip；link 與 crash 案例也會明確指出缺少的平台功能。所有 fixture content 均為合成資料，runtime fixture 使用唯一的系統 temporary folder。

`SecondApplicationIsolationTests` 用兩個 descriptor、managed root 與 state path 都不同的產品執行。它證明兩者可以並存安裝同一個版號；A 的 state writer 被持有時，B 仍能刪除自己的版本，A 的 state 與檔案不變；A 做 activation 或 rollback 時，B 的 state 與 fallback 保護不變；A 的版本被刪除或損壞後，B 的檔案、installed proof 與 launch lease 仍然健康。A 的執行檔被 lease 住時，不會擋住 B 的更新或刪除。 標示成另一個產品的 package 不會被安裝，A 的 admission 也刪不掉 B 的版本。所有列已於 2026-11-29 在可存取 native custody 的 Windows host 通過，每個新測試都在刻意改錯後失敗過一次。還有一個限制：`DeleteAsync` 只比對已存的 admission，不驗證產品。 呼叫端若把 B 的 managed root 和 B 的 admission 一起交給 A 的 repository，B 的版本會被移除。 經由 `ManagedMutationCoordinator` 時，要把 B 的 root、B 的 state 和 A 的 repository 接在一起才會發生，因為綁定其他 root 的 state 會以 `ManagedRootMismatch` 拒絕。呼叫端必須讓每個產品各用一個 state path 與一個 managed root。 WorkStation 組合與兩個真實 process 同時執行不在涵蓋範圍。

### Repository 採用規則

NFC 保留嚴格 manifest／admission／state schema、wire codec、產品必要 member 與 role、source／release trust、firmware data、default path、retention、confirmation 及 notification policy。Adapter 必須提供全部 identity、path policy 與凍結上限；mutation caller 在 journal、repository 與 admission publication 期間，持有既有精確 application-state writer。Repository self-admission 不是 committed state authority。桌面捷徑仍由上層負責。 套用[共用套件規則](#nfc-邊界與採用)，不新增指向 Core checkout 的 ProjectReference。原有產品 schema、精確 issue／message、完整值、trace、output bytes 與 crash／recovery 斷言透過 adapter 通過後，NFC 才刪除各已移轉的 repository／proof／query 本體。必要 UI 比較在相同 recorded environment 保留 decoded pixels 與八個 legacy font 值。Core 合成測試不能證明產品或 pixel 一致性，也不授權 Bootstrap package wiring。

### 安裝失敗分類

來源檔 verification 將損壞 ZIP 或讀取失敗回傳為 `PackageUnavailable`。安裝保留個別的終止分類順序：已 admission 的 package 消失時為 `PackageUnavailable`、無效 ZIP 或 payload data 為 `InvalidPayload`、其他 I/O 或 access failure 為 `PromotionFailed`；精確 cleanup 失敗時，`CleanupIncomplete` 優先。共用 plan creation 必須為安裝呼叫端保留原始失敗脈絡，同時維持 verification 的 result mapping。 凍結 `FileSystemManagedVersionRepositoryTests.Security.cs` 中的 `MalformedZipFailsWithoutPartialInstallation` 對應 Core `FileSystemManagedVersionRepositoryTests` 的同名方法，檢查兩種不同 result，以及沒有部分 target 或 staging payload。

## READY transport 與 process lifetime

`Nvt.Core.Launcher.Transport` 提供 `AnonymousPipeManagedApplicationProcess` 與 `AnonymousPipeManagedLauncherProcess`，實作既有 `IManagedApplicationProcess` 與 `IManagedLauncherProcess` 介面，保留 `StartUntilReadyAsync` 與 lifetime observation。建構函式要求 descriptor、明確且為正數的 READY 字元上限及明確 named-Job prefix（固定點分隔符號與 path digest 之前的部分）。Application adapter 另要求精確 state path；launcher adapter 要求正數的序列化 Bootstrap identity 上限，且僅接受明確 admitted 的選用 Bootstrap identity。NFC 提供凍結值：application READY 128 字元、launcher READY 4,096 字元、序列化 Bootstrap identity 128 字元，以及原有 Job namespace。Core 不提供產品預設值。 `InheritedPipeApplicationReadySignal(LauncherProtocolNames)` 實作 `IApplicationReadySignal.ReportReadyAsync(ManagedAppVersion, CancellationToken)` 與 `IDisposable`。Capture 移除 inherited application environment entries，並在驗證 expected version 前立即清除 handle inheritance。Reporting 只消耗 handle 一次，寫入精確 UTF-8 bytes `READY:{version}\n`。版本不符或繼承內容無效時，`ReportReadyAsync` 回傳 `InvalidInheritedContext`。若應用程式未受管理地啟動，或首次回報已用掉控制代碼又再次回報，則回傳 `NotInherited`。Launcher adapter 捕捉 outer admission authority，並負責其 disposal。兩個 adapter 透過同一個 internal 輔助方法釋放子行程 handle，並忽略 `InvalidOperationException` 與 `Win32Exception`。

唯一 internal `BoundedUtf8LineReader` 使用嚴格 UTF-8 decoding，計算解碼後的 UTF-16 字元而非 bytes；保留 input stream 開啟、接受 EOF 前完整的 partial line，並在上限檢查後修剪尾端 carriage return。Malformed UTF-8 與 oversized line 被拒絕。Supplementary Unicode 字元計為兩個字元。BOM detection 保持停用。START reader 保留固定八字元上限與 32 字元 buffer；Bootstrap ADMITTED 保留固定 32 字元上限。 Application READY 必須等於精確 version-bound 字串。Launcher READY 綁定 expected launcher executable digest、owner version、owner-admission digest、owner manifest digest 及 protocol，後接精確 admitted application version、Base64 admission identity 與 manifest digest。Admission identity 保留 2,048 字元上限；digest 保留精確 64 個小寫十六進位字元。Base64 payload decoder 保留凍結 replacement fallback，與嚴格 transport decoder 分開。Outer ADMITTED 在 contained creation 後、READY 前只寫一次精確 `ADMITTED\n` bytes；重複成功 reporting 不再發送。此步驟不 hash 完整 package。Bootstrap identity propagation 清除 ambient identity，僅序列化明確 admitted 的 identity。

應用程式的 READY、Launcher 的 READY 和 Bootstrap 的 ADMITTED 共用 `AnonymousPipeProcessStart.ReadSignalAsync`。若子程序在父程序讀完訊息前就退出，父程序仍會在原期限內讀完管道中暫存的那一行，並依原規則驗證。只要 READY 有效，即使傳送端已退出，父程序仍會解除關閉 Job 時終止程序樹的設定。若讀到空字串，父程序會在同一期限內等候結束碼。空的 READY 通常對應 `ExitedBeforeReady`，Launcher 結束碼 17 仍對應 `TerminationUnconfirmed`。

Parent adapter 與 stable handoff 都呼叫唯一三參數 `Processes.ProcessLaunchGate.StartContained` seam，宣告精確 inherited handles，並執行最終同步 executable-lease validation。Processes 負責原生 suspended creation、inheritance containment 與 resume；Launcher 負責 READY、deadline 計算、lifetime lease、named Job 與 admission。實際 deadline 涵蓋 lease acquisition、creation 與 READY；creation 前 expiry 無法授權建立 process。清理時，若 `HasExited` 已為真，就略過強制終止。此時仍須等候 Windows 關閉繼承的控制代碼並將程序物件設為已發出訊號的狀態，最長等待五秒。若等待失敗或逾時，程序終止狀態仍為未確認。清理期限仍最多延長十秒。即使 root 隨後退出，tree termination 失敗仍為 unconfirmed。Coordination 負責 journal fencing 與一般 post-READY crash 政策。 `InheritedManagedProcessLifetime(LauncherProtocolNames, lifetimeJobNamePrefix)` 觀察 advertised lifetime 與 application READY context，並捕捉可 dispose 的 `IInheritedManagedProcessLifetimeCapture`。Capture 依凍結順序消耗五個 lifetime environment entries、接管 file handle，並在檢查 context version、normalized state path、精確 role、精確 Job name 及實體 lease-file path 前清除 inheritance。Bootstrap Job name 要求精確 invocation prefix 及 32 個小寫十六進位字元。Native final-path buffer 固定為 32,768 字元；回傳零或至少 32,768 的長度一律拒絕。只有全部檢查通過後，current process 才加入 protocol-owned Job。Outcome 區分沒有 inheritance、已捕捉 authority 與無效 advertised context。Dispose 先關閉 captured lease，再關閉 Job。

Parent lifetime authority 將精確 exclusive lease、不可繼承的保留 file handle、state path、role 與 named Job 群組保存。Job 使用 kill-on-close 與 descendant accounting；Bootstrap invocation 保留各自 Job name。只有 READY 或成功的 Bootstrap completion 才解除 kill-on-close。Native custody 使用 Files；parent lifetime path spelling 保留凍結 device／alternate-stream 與 normalization 檢查。START authorization 與 ADMITTED reporting 各以單一 atomic lifecycle phase 表示；一同設定的 configuration 與 authority 事實群組為 immutable record。

owner 2026-12-16 決定：`ManagedProcessLifetimeLease`、`ManagedLifetimeProtocol`（只公開建構函式）與 `ManagedProcessLifetimeLeaseAcquisitionOutcome` 公開，讓保留的 NFC launcher 能透過 Core 取得 parent lifetime authority。公開成員為依 `ManagedProcessLifetimeKind` 的 `TryAcquire`、`Acquire`、`GetStatus`，以及 `ApplyInheritedContext`、`InheritedHandleValue`、`TerminateTreeAndConfirmEmpty`、`TryReleaseAcceptedTree` 與 `Dispose`。依 lock suffix 的 overload、`InheritedHandle`、`JobName`、suffix 常數與 `CaptureInherited` 維持 internal；managed child 透過公開的 `InheritedManagedProcessLifetime` 擷取繼承的 lifetime。`InheritedManagedBootstrapIdentityContext` 以同樣方式公開：建構函式、`MaximumSerializedCharacters`、`Apply` 與接受 read、clear accessor 的 `CaptureAndClear` overload。無參數的 overload 維持 internal，因為它直接讀取行程環境變數，並有一筆 code-health ledger 紀錄。行為不變。

兩個程序介面卡都先確認是否取得存續期租約。若未取得，便直接回傳 `TerminationUnconfirmed`。取得後才檢查期限權杖。若呼叫端在建立程序前取消，`ManagedStartDeadline.RunAsync` 會等候背景工作釋放租約，最長等到清理期限。即使背景工作回傳結果，仍以呼叫端的取消為準。開始建立程序後，由背景工作決定最終結果。

`BootstrapAdmissionSignal.ReportAdmittedAsync` 在取得回報權前先檢查是否已取消。取得後，寫入 ADMITTED 和刷新管道緩衝區都使用 `CancellationToken.None`。

### Stable handoff 與 Bootstrap composition

`StableLauncherHandoff.StartAsync(managedRoot, expectedIdentity, token)` 實作 `IImmutableBootstrapHandoff`。它從指定的絕對根路徑啟動已安裝的 Bootstrap。這個根路徑由呼叫者決定，例如已安裝的版本目錄，不必等於設定的 managed root。它先檢查根目錄和 Bootstrap 的確切檔名，再依預期長度與 SHA-256 取得執行檔租約。路徑不安全或身分不符時回傳 `Damaged`。無法取得租約時回傳 `Unavailable`。兩個多載共用相同的啟動流程。

`StableLauncherHandoff` 也實作 `IStableLauncherHandoff.TryStartLauncherAsync` 與 `IImmutableBootstrapLeaseHandoff.StartAsync(managedRoot, expectedIdentity, ownedLease, token)`。建構函式要求 descriptor、不超過 200,000,000 bytes 的明確正 executable 上限、正 serialized identity 上限、Job prefix、absolute root 與 state paths，以及不超過凍結 500 ms 的正 cleanup observation cap。NFC 提供 200,000,000 bytes、128 字元與 500 ms。Legacy restart 要求精確 inherited Bootstrap identity，並量測 held executable 的 filename、length 與 SHA-256。Owned overload 檢查精確 configured root、working directory 及 descriptor-bound executable path，在所有路徑消耗 lease，並回傳可 dispose 的 launch receipt。Identity serialization argument failure 釋放 transferred authority，並傳遞原 exception。 `IImmutableBootstrapLaunch` 保留一次 START authorization，接著觀察 ADMITTED 與 completion。`ImmutableBootstrapWaitBudget` 允許 operation budget 為零，total budget 必須非負且不小於 operation budget。Admission 與 completion 計算實際時間，僅在剩餘 total budget 與 configured cap 內觀察 cleanup。未完成 creation 仍由 background cleanup 擁有。Exit codes 零與一只有在 admission 後才代表 Ready 與 RolledBack；typed failure 與 unknown code 保持區分，premature EOF 保留 observed failure code。Receipt disposal 中止未接受 launch；已接受且成功的 descendants 繼續存活。Admission／completion waits 保留來源的 caller serialization。

`LauncherBootstrapRuntime` 要求 descriptor、明確正 launcher READY 與 identity 上限、Job prefix，以及必要的 composition factory。`LauncherBootstrapRuntimeServices` 要求 application、seed、launcher state stores 與兩個 repository 介面；嚴格產品 codec 與 admission policy 由 factory 提供。`RunEntryAsync` 依序捕捉 lifetime、START、ADMITTED 與 Bootstrap identity，於 lifetime capture 後清除 identity。Partial managed inheritance 在 root validation 或 composition 前失敗。受監督的入口沿用繼承的生命週期租約，收到正確的 START 後才讀取狀態。直接入口會清除環境中的 Bootstrap 身分，並在組合服務前取得同一個 Bootstrap 租約檔案的獨占權。租約持續到 READY 和最後一次儲存完成，涵蓋為了啟動內層程序而釋放寫入鎖的期間。另一個入口此時會在讀取狀態前回傳 `Busy`（2）。若無法取得租約則回傳 `StateUnavailable`（18）。`LauncherBootstrapRuntimeTests.SecondDirectEntryIsBusyBeforeFirstCandidateAcquiresLauncherLifetime` 驗證這段期間的行為。Runtime 組合既有 seed bootstrapper 與 launcher coordinator，保留 numeric entry outcome，包含 unconfirmed termination。 `CaptureNestedReadyContext` 清除 inherited READY entries 與 handle inheritance 後，回傳可 dispose、只能使用一次的 `LauncherReadyInheritance`。`ReportNestedReadyAsync(context, root, statePath, token)` 等待應用程式狀態寫入鎖的時間上限為 60 秒。若呼叫端取消等待或 `IsAcquired` 為 `false`，方法會回傳 `false`，不送出 READY。此方法不呼叫 `HoldsStatePath(statePath)`，因此 lease 本身不能證明對 state path 的精確且存活的 custody（已知缺口，見「已知缺口與待補證據」）。之後重新載入兩份 validated snapshot，檢查 root binding 與 application admission，拒絕 application activation／mutation journals，並選取與 captured identity prefix 精確相符的 pending candidate、previous LKG 或 active launcher。只有 durable qualification 通過後才接管 handle 並寫入精確 READY bytes。此流程不 hash 完整 package，也不以 runtime query 取代 admission。

受管理的 application 用 `InheritedManagedProcessLifetime.CaptureAndClearBootstrapIdentity(descriptor, maximumBootstrapIdentityCharacters)` 讀取繼承的 Bootstrap identity。此方法會移除該環境變數，並回傳 identity 或 null。Application 只在 lifetime capture 回報 `Captured` 之後呼叫它。

受管理子程序的啟動資訊、共通參數與 pipe 建立共用單一內部擁有者，路徑權限、協定處理與 READY 判定仍由呼叫端負責。

### Transport 測試對應

凍結來源位於 `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/`；Core 對應位於 `tests/Nvt.Core.Tests/Launcher/Transport/`。

| 凍結來源 case 或 slice | Core case |
| --- | --- |
| `AnonymousPipeManagedApplicationProcessTests.ExactReadySignalSucceeds`、`InvalidUtf8ReadySignalIsRejected`、`OversizedReadySignalIsRejected`、`InvalidatedTreeLeaseFailsBeforeApplicationProcessStart` | 相同 class 與 method names |
| `AnonymousPipeManagedApplicationProcessTests.PartialTreeKillFailureIgnoresSubsequentRootExit` | `ManagedProcessTerminationTests.PartialTreeKillFailureIgnoresSubsequentRootExit` |
| Application 一次性、version-bound 與 malformed inherited READY cases | `InheritedPipeApplicationReadySignalTests` |
| `HandleContainment.ApplicationReadyHandleIsNonInheritableImmediatelyAfterCapture` 與 invalid-version closure | `InheritedPipeApplicationReadySignalTests.HandleContainment.cs` |
| `AnonymousPipeManagedLauncherProcessTests.AcceptedOuterReadyKeepsChildAndGrandchildAlive` | 相同 class 與 method name |
| Launcher 精確 custom state path、candidate timeout／LKG admission reuse 與 exit-17 outcome | `AnonymousPipeManagedLauncherProcessTests` |
| 四個 `ManagedStartDeadlineTests` cases，包含 `CallerCancellationCannotWaitForeverForUnfinishedCreation` | 相同 class 與 method names。`CallerCancellationCannotWaitForeverForUnfinishedCreation` 改用手動 `TimeProvider`（`ManualTimeProvider`），預算相同，測試不再等真實時間 |
| Bootstrap descendant admission／completion cancellation、pre-admission exit、successful completion 與 later invocation failure | `ImmutableBootstrapProcessLaunchTests` 對應方法，保留原 assertion 與 budget |
| `AnonymousPipeManagedLauncherProcessTests.Identity` legacy handoff authority、cancellation 與 observation failure | `StableLauncherHandoffTests` 對應方法 |
| `AnonymousPipeManagedApplicationProcessTests.Bootstrap` legacy ancestor custody、immediate exit 24 與 Win32 creation failure | `StableLauncherHandoffTests.StableLauncherHandoffRetainsAncestorCustodyThroughLegacyStart`、`StableLauncherHandoffReportsImmediateExitCode` 與 `StableLauncherHandoffReportsWin32ProcessCreationFailure`；保留原 result assertion、兩次 blocked rename 與注入的 Win32 error 5 |
| `AnonymousPipeManagedApplicationProcessTests.Bootstrap.BootstrapAdmissionThenExitNineteenRemainsTerminationUnconfirmed` | `ImmutableBootstrapProcessLaunchTests` 同名方法；精確 newline ADMITTED、原 budget，以及 admission 後 completion uncertainty 與 exit code 19 |
| 有界 inherited identity roundtrip、malformed context 與 environment failure | `InheritedManagedBootstrapIdentityContextTests` |
| Direct／partial START inheritance、精確 START 與 abort authorization | `BootstrapStartupProtocolTests` |
| Inherited lifetime 與實體 final-path predicates | `InheritedManagedProcessLifetimeTests` 與 `ManagedLifetimeNativePathTests` |
| Immutable Bootstrap receipt shapes、numeric exit meanings 與 budgets | `ImmutableBootstrapContractsTests` |
| Bootstrap capture order、START-before-composition 與 snapshot-qualified one-use READY | `LauncherBootstrapRuntimeTests` |
| `AnonymousPipeManagedApplicationProcessTests.Bootstrap:883 BootstrapAdmissionSlowCleanupReturnsTypedUncertaintyWithinTotalDeadline` 與 `:929 BootstrapCompletionSlowCleanupReturnsTypedUncertaintyWithinCleanupBudget` | `ImmutableBootstrapProcessLaunchTests` 同名方法；保留原非零 budget、elapsed window、typed uncertainty 與最終 lifetime release |
| `AnonymousPipeManagedLauncherProcessTests.Identity` ambient denial、malformed identity 與 explicit identity propagation | `AnonymousPipeManagedLauncherProcessTests.ManagedLauncherDoesNotLaunderAmbientBootstrapIdentity`、`ManagedLauncherClearsMalformedIdentityAndStillReachesReady` 與 `ManagedLauncherPropagatesOnlyExplicitBootstrapIdentity`；Core-linked child 的六行 observation |
| `AnonymousPipeManagedApplicationProcessTests.Bootstrap.Descendants.BootstrapIdentityIsInheritedCapturedClearedAndRequiresManagedLifetime` | `LinkedBootstrapTests` 同名方法；owned handoff、nested contained child、精確六行內容及 manual-child denial |
| `AnonymousPipeManagedApplicationProcessTests.Bootstrap` real exit 22 與 EOF-before-delayed-exit 18 | `LinkedBootstrapTests.BootstrapRealExitTwentyTwoPreservesInvalidInheritedContext` 與 `BootstrapPipeEofBeforeDelayedExitPreservesStateUnavailable` |
| `ManagedProcessLifetimeLeaseTests` required inheritance、wrong-path／swapped-role rejection，以及 probe capture／disposal slice | `LinkedLifetimeCaptureTests` 在 Application、Bootstrap、Launcher 各 role 的實際成功／拒絕；captured-handle inheritance clearing、五個 consumed variables 與 child 退出前的 explicit disposal |
| START probe slice 與 Bootstrap runtime entry composition | `LinkedBootstrapTests.BootstrapReadyRequiresExactStartBeforeLifetimeCapture`、`CompleteManagedRuntimeWaitsForStartBeforeComposition` 與 `UnauthorizedRuntimeStartReturnsExactExitBeforeComposition`；`LauncherBootstrapRuntimeTests.IdentityIsClearedAfterLifetimeCaptureAndBeforeAuthorizedComposition` 也執行 linked runtime |

`BoundedUtf8LineReaderTests` 覆蓋 8、32、128 與 4,096 字元的低於上限一字元／等於／高於一字元邊界、multibyte UTF-8、supplementary 字元、EOF、CR trimming、malformed encoding、default buffer sentinel，以及 cancellation 不關閉 stream。Protocol tests 覆蓋 admission 長度 0／1／2,047／2,048／2,049、digest 長度 63／64／65、serialized identity 長度 127／128／129，以及明確正上限的零／負輸入。Native-path tests 檢查精確 buffer 與 32,767／32,768／32,769 returned-length 邊界。Handoff tests 涵蓋 executable 與 cleanup cap、serialization refusal 後的 lease disposal 與 reacquisition。Termination 與 deadline tests 將最小正 duration 的 acceptance 與 scheduling 分開，並涵蓋 native integer wait bounds、timer bounds、creation 前後 cancellation 與凍結 cleanup threshold。成功 native termination assertion 保留五秒 budget。 合成 BCL probe modes 驗證 parent-side exact／wrong／partial READY、malformed UTF-8、oversized line、argument propagation、creation／READY cancellation、post-create failure、Bootstrap admission／completion receipt outcome 與實際 descendants。`ManagedProcessLifetimeLeaseTests` 涵蓋 exclusive non-inheritable custody、獨立 role、實際 Windows Job termination 與 kill-on-close、ambient denial、cross-handle denial 與 exact allowed handles。Processes 負責 suspended post-create failure：`ProcessLaunchGateTests.PostCreateFailureTerminatesSuspendedChildAndReleasesPhysicalPipe`。Native skip 必須指出 scenario 前發現缺少的 capability；受測 observation 保留 assertion，包含十秒內 Exited。BCL probe 提供 parent mechanism evidence。Test-only `Nvt.Core.LinkedProbe` 在實際 child 執行 Core capture、inheritance clearing、process 存活時的 explicit capture disposal、START／runtime composition、identity clearing 與 handoff chain。其精確六位元組 START probe read 保留凍結 probe 文法，production gate 的 bounded-line、CR 與 partial-EOF 語意不變。Parent receipt tree fixture 保留 BCL Job 與 descendant assertions；Core-linked fixture 提供 child capture evidence。Local capture-order hooks 繼續隔離 sequencing，而 runtime ordering test 另在 linked child 透過 public runtime 執行實際 native capture。Mode-table self-check 驗證 dispatch names 唯一。

NFC 保留 entry composition、嚴格 manifest／state schemas、必要 product admission、protocol names、product ceilings、default paths、trust、release authority 與 Bootstrap package wiring。只有 retained adapter 保留精確值、event traces、wire bytes，且 Core-linked child evidence 覆蓋 child-side library mechanism 後，adoption 才移除重複 bodies。NFC 透過 `core-packages.json` 在 build time 下載已驗證的 versioned package，採用精確 `[x]` versions、Release tags 與 SHA-256、locked restore 及受限 source mapping。

## Launcher 入口與首次安裝

`Nvt.Core.Launcher.Setup` 提供 `ManagedLauncherEntryCoordinator.RunAsync(token)` 和 `RunAsync(showCheckingInstallation, token)`。首次安裝使用 `ManagedFirstInstallationExperience.PrepareAsync(managedRoot, token)` 和 `InstallAndLaunchAsync(plan, token)`／`InstallAndLaunchAsync(plan, progress, token)`。建構函式保留原 source port 和可選的 BCL `TimeProvider`。執行 overload 的 cancellation token 放最後。Caller 提供 application identity、installation root 與 update source；Core 不假設任何產品。 兩個 Setup 建構函式均接受可選的 `observerDiagnostics`，用以回報非致命的進度與已停止等待之讀取例外；非致命的診斷回呼例外也會隔離，null 則保持靜默。

安裝進度 observer 可能在持有 writer lease 時執行，必須儘快返回。 安裝結果與 launch-failure record 的 property 均為唯讀，並在建構時驗證，因此 record copy 無法略過驗證；未產生的 outcome／issue 與未使用的路由目標已省略，其餘 enum 數值保持原樣。接管 promoted receipt 後，呼叫端要求的取消以外的非致命例外會轉為 recovery-owned 的 `RecoveryRequired`，且 launch failure 為 null；promotion 前的例外傳遞行為不變。 `ManagedFirstInstallationLaunchFailure.StageAllowsIssue` 在單一私有驗證步驟共用 Launcher admission 與 application READY 的 20 個共同失敗原因，並保留各階段的專屬分支。

根目錄 promotion 開始後，`IManagedFirstInstallationRootMaterializer.MaterializeAsync` 必須回傳具型別結果（包括取消），並釋放未透過結果轉交的 custody。根目錄改名成功後，之後的任何失敗都保留 recovery marker。改名失敗時，只有在清掉本次的 staging 之後才移除 marker；改名結果是 `RecoveryRequired` 時兩者都保留。介面無法在擲出例外時傳達 promotion 狀態，進度也不代表 promotion；因此違反契約的 adapter 若未回傳 receipt 就擲出 caller cancellation，結果仍為 `Cancelled`，Core 無法接管或釋放未回傳的 custody。

Entry 依序准入 payload metadata、讀取 state、觀察精確 root。只有 state 與 root 都確實不存在時才允許 Setup。現有、殘留或不安全的 root 屬於 recovery。健康入口不取得 writer、不儲存 state、不讀套件內容，也不列舉版本。既有 Bootstrap handoff 是 process-admission port；程序建立仍只由 contained-start gate 擁有。 Preparation 在 payload inspection 或 source selection 前檢查 state、root 與 destination。不可變 plan 綁定使用者檢視過的 root、state path、payload 與 candidate publication；確認由 caller 的明確操作提供。執行取得 writer、重查上述事實、capture 精確 payload、reverify 精確 candidate，並使用既有 canonical seed。Materializer 擁有 staging 與 promotion。同一 writer 下記錄 Bootstrap launch，再取得 promoted Bootstrap 的獨立 executable lease。Payload capture 持續保留至這兩個操作結束，並在 writer 釋放前 Dispose；任一操作拋出例外時也維持此順序。先釋放 writer，才將該 lease 交給既有 handoff。App 回報有效的 READY 後，Setup 重新取得寫入鎖並重載已繫結的標準首次執行狀態，才完成相符的交易。

Typed start、admission、completion 與 installation receipt 保留 frozen 驗證與例外順序，畸形 receipt 採取 fail-closed。Cancellation 不得掩蓋 termination-unconfirmed。有效 READY 優先於同時發生的 caller cancellation；finalization 使用獨立有界 authority。Rollback READY 不會完成首次安裝。Promotion 後所有失敗保留 recovery authority；Dispose 只釋放 custody，只有完成資格驗證的 transaction completion 才移除 marker。Finalization contention 不能授權第二次啟動。Progress 只描述當前 stage，以 authoritative counter 推導唯一百分比，並在原 reporting boundary 隔離 observer 例外。 Candidate projection 重查 revision／schema／length 正值、精確 catalog parent、安全 package path、精確小寫 digest，以及與 catalog package／verified candidate 的一致性。`FreshInstallationSourceStatus` 只 capture caller 准入的角色，包括 historical status，不進行 source selection。Payload projection 保留精確 40 字元小寫 source commit、正值 Launcher 長度、digest 與 descriptor-bound Bootstrap identity。建構函式要求明確正值 `maximumRegistryIdCharacters` 與 `maximumDescriptorBytes`；NFC 提供 frozen **128 字元**與 **65,536 bytes**。嚴格 Registry／Catalog／manifest JSON 准入與 embedded authority 留在必要 NFC adapter，沒有預設接受的 adapter。 `FirstInstallationAttempt` 在 Bootstrap 啟動、Launcher 准入與應用程式就緒階段，共用一個 private 步驟建構逾時及呼叫端取消的啟動失敗結果。

| 機制 | 預設值 |
| --- | --- |
| 進度提示延遲 | 250 ms |
| 本機健康檢查 | 等到取得結果或取消 |
| Setup 初次取得寫入鎖，以及 App 回報 READY 後以可寫入模式重載 | 等到取得寫入鎖或生命週期取消 |
| 既有安裝與首次安裝的 Bootstrap admission、等待 App 回報 READY 及啟用版本時取得寫入鎖 | `ManagedLauncherEntryCoordinator.StartupHangGuard`（每項操作預設 60 秒） |
| Bootstrap 等待應用程式狀態寫入鎖：選擇 launcher、seed 初始化、後續狀態更新及回報巢狀 READY | `ManagedLauncherEntryCoordinator.StartupHangGuard`。逾時後，選擇 launcher 與 seed 初始化回傳 `Busy` 或 `StateUnavailable`，後續狀態更新回傳 `StateUnavailable`，巢狀 READY 不回報。已記錄的 launcher 狀態不變 |
| Bootstrap 每次等待 Launcher 回報 READY | 180 秒（準備、新版 App、回復舊版 App 各一個 60 秒） |
| 既有安裝與首次安裝的 Bootstrap completion | 420 秒（新版 Launcher、回復舊版 Launcher，再加一個 60 秒） |
| READY 後的 Setup 收尾 | 重新取得寫入鎖、`LoadAsync` 與 `CompleteAsync` 共用一次 60 秒期限 |
| 失敗或取消後的清理確認 | 最多 500 ms |

`ManagedLauncherEntryCoordinator.RunAsync` 依序檢查承載內容描述檔、狀態和指定的根目錄，直到讀取完成、回傳具型別的錯誤或呼叫端取消。若經過 `ProgressDelay`（250 ms）仍在檢查，選用的 `showCheckingInstallation` 回呼會通知主程式一次。主程式可以在 UI 執行緒顯示「正在檢查安裝狀態…」，並在使用者關閉提示時取消傳入的權杖。即使作業系統呼叫尚未返回，也能取消等待。Core 仍會接收稍後發生的錯誤，隔離的唯讀作業無法啟動子程序。單純經過一段時間不會讓本機檢查回傳 `HealthUnavailable`。

既有安裝通過本機檢查後才開始計算 Bootstrap admission 時間。首次安裝則在 Setup 寫入 `bootstrap-launch-recorded` 後開始計時，包含取得 Bootstrap 執行檔使用權的時間。通過 admission 後，completion 重新計時，上限 420 秒。達到或超過 completion 時限的收據無法讓啟動成功。清理預留時間不會延長操作期限。經過一段時間不會自動確認安裝計畫。

收到 READY 後，Setup 以獨立的 60 秒期限完成收尾。重新取得寫入鎖沒有額外的逾時限制。若收尾逾時，Setup 回傳 `RecoveryRequired`，不附 `LaunchFailure`，並保留 `bootstrap-launch-recorded` 供復原。只有收尾成功才會移除標記。每次呼叫各自保管升級後的安裝、執行檔使用權和 admission 工作階段。兩條啟動路徑共用相同的剩餘時間計算。

### 入口與首次安裝測試對照

Frozen test 位於 `tests/NvtFwCombiner.Application.Tests/VersionManagement/`；Core test 位於 `tests/Nvt.Core.Tests/Launcher/Setup/`。

| Frozen case | Core case |
| --- | --- |
| `ManagedLauncherEntryCoordinatorTests.HealthyBoundStateUsesOnlyBoundedRootProbeAndNoWriterLease` | 相同 class 與 method |
| `ManagedLauncherEntryCoordinatorTests.MissingStateWithAnyExistingOrUnsafeRootRequiresRecovery` | 相同 class 與 method |
| `ManagedLauncherEntryCoordinatorTests.ReadyWaitMayOutliveLocalAdmissionDeadline` | `ManagedLauncherEntryCoordinatorTests.SlowPendingReadyCanStillComplete` |
| `ManagedLauncherEntryCoordinatorTests.CandidateTimeoutThenRollbackReadyCompletesWithinOuterBudget` | `ManagedLauncherEntryCoordinatorTests.CandidateFailureThenRollbackReadyCompletesWithinGuard` |
| `ManagedFirstInstallationExperienceTests.CompletedInstallationUsesExactRechecksAndLeaseOrdering` | 相同 class 與 method |
| `ManagedFirstInstallationExperienceTests.ThrowingProgressObserverCannotFailInstallation` | 相同 class 與 method |
| `ManagedFirstInstallationExperienceTests.Outcomes.cs: InstallReadyWinsConcurrentCallerCancellation` | `ManagedFirstInstallationExperienceTests.InstallReadyWinsConcurrentCallerCancellation` |
| `ManagedFirstInstallationExperienceTests.Outcomes.cs: InstallFinalizeBusyIsRecoveryAndCannotStartAgain` | `ManagedFirstInstallationExperienceTests.InstallFinalizeBusyIsRecoveryAndCannotStartAgain` |
| 上述 source class 與 support 中其餘通用 entry、health、install outcome、Bootstrap outcome 與 custody assertion | 對應 `ManagedLauncherEntryCoordinatorTests`、`ManagedFirstInstallationExperienceTests` 與 `ManagedFirstInstallationBootstrapOutcomeTests`；共用 manual time 與獨立 workspace 取代私有 clock 與 timing sleep |

`SetupProjectionBoundaryTests` 驗證正值參數的零／負數、caller ceiling 與相鄰值、固定 512 字元 path grammar、40 字元 commit、64 字元 digest、正值 numeric projection 與不溢位 progress。`FirstInstallationProjectionTests` 驗證 preparation 中無效與過大的 projection。入口測試涵蓋提示門檻、慢速讀取、取消，以及檢查後完整的 admission 時間。手動時鐘測試涵蓋耗時較長的 admission 和 completion、逾時結果與清理預留時間。`FirstInstallationBudgetTests` 也涵蓋寫入鎖競爭，以及 READY 後共用的收尾期限。Receipt test 涵蓋畸形 success／failure、精確 revalidation、custody transfer 與 recovery ownership。`FirstInstallationTraceTests` 比較完整 recheck、progress、writer、handoff 與 finalization 順序。既有 Transport 與 Core-linked probe test 負責實際 Windows handle、Job、START、lifetime 與程序建立的證據。 `FirstInstallationObserverTests` 與 abandoned-read 診斷案例涵蓋 observer 隔離；`FirstInstallationMaterializerCancellationTests` 固定 typed materializer 契約及未回傳 receipt 的限制；`FirstInstallationWriterAuthorityTests` 在兩個取得 writer 的位置拒絕其他路徑的 lease。`PreAdmissionDecisionSamplesClockOnce` 驗證 admission 前的共同時鐘觀察；terminal-record 測試涵蓋建構驗證、不可變 copy 與保留的 enum 數值。`ManagedFirstInstallationBootstrapOutcomeTests` 另外驗證無效 exit code 與無效 launch-failure shape 的參數名稱及完整訊息。

接管 promotion receipt 後，非致命 adapter 例外（包括 caller token 未取消時 adapter 自行擲出的取消例外）會轉成由 recovery 擁有的 `RecoveryRequired`，並傳給 `observerDiagnostics`。真正的 caller cancellation 保留對應 stage 的取消結果。Admission session、尚未轉交的 executable lease 與 promoted installation 依序各自執行 Dispose；其非致命例外分別回報診斷，並保留已選定的結果。診斷 callback 的非致命例外不會改變結果。`OutOfMemoryException` 與 `AccessViolationException` 透過共用例外篩選繼續向外傳遞。這些失敗邊界的保護刻意擴充凍結行為；promotion 前的例外仍會在釋放所持資源後向外傳遞。 `FirstInstallationFailureIsolationTests` 涵蓋 adapter 自行取消、診斷傳遞與隔離、獨立 Dispose、保留結果及致命例外傳遞。Install harness 在 Dispose 後檢查 fake 記錄的契約違規旗標；`InstallBootstrapStartHasInternalDeadline` 另行檢查 blocking handoff 記錄的 writer 觀察結果。

NFC 保留 source selection／authority、嚴格 schema、embedded descriptor／Bootstrap resource、執行檔名稱、預設路徑、source adapter、root materialization、recovery storage 與 UI confirmation／progress composition。NFC 在 build time 透過 `core-packages.json` 下載並驗證具版本套件。Adoption 使用精確 `[x]` 版本、Release tag、SHA-256、locked restore 與受限 package source mapping。只有 retained adapter 重現 frozen 完整值、typed outcome、event trace、output bytes，以及適用時完全相同的 decoded UI pixels 後，NFC 才移除對應搬移實作。本抽取不授予 Bootstrap package wiring 權限。 Entry 保留凍結 `ManagedLauncherEntry.cs:498–499` 將相對預設 root 正規化的行為；首次安裝 plan 准入仍要求完整絕對路徑。成功 capture 的 payload 身分不符時，保留 `ManagedInstallationSetup.cs:207–212,788–800` 的 `PayloadInvalid`。Transport 要求 Busy、RecoveryRequired、LaunchFailed 與 TerminationUnconfirmed admission 提供具型別 exit issue；mapper 明確拒絕其沒有 issue 的分支。`FirstInstallationAdmissionInvariantTests` 涵蓋這些 invariant、所有編碼的 admission failure 與沒有 exit code 的 receipt；入口邊界測試涵蓋相對預設 root。

Completion 只讀取一次已經過的時間，確保問題類型與結束代碼一致。`FirstInstallationBudgetTests.CompletionSamplesElapsedOnceWhenClockCrossesCutoff` 讓手動時鐘跨過時限，分別驗證回復舊版本與 completion 失敗的結果。

Bootstrap launch 以內部時鐘等待背景清理。正式執行使用系統時鐘，上限不變。測試手動推進時鐘，因此忙碌的機器不會把已確認的清理變成未確認；`ImmutableBootstrapProcessLaunchTests` 涵蓋到期、上限內完成確認與剩餘總預算。

## L10 安裝具現化與唯讀復原診斷

Frozen parent baseline: NFC (`nvt_fw_combiner`), ref `origin/1.2.x`, full commit `60e3f28e9c9f9926097e642e22e59d2a92ebc00e`. Extracted source paths:

- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.cs`; `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.Helpers.cs`; `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.Transaction.cs`
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedSetupClosedRootVerifier.cs`; `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedSetupRecoveryProbe.cs`; `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedProcessLifetimeProbe.cs`
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedDistributionLauncherRuntime.cs` — 有界 embedded capture 與完整檔案系統 root probe； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedSetupTransactionDocuments.cs` — 僅包含正規化身分的組成與比較； `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedSetupRecoveryDiagnosis.cs`
- `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedSetupRecoveryExecution.cs` — 第 1–119 行，以及第 449 行至檔尾的 policy； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedVersionRepository.Installation.cs` — 依實際計數轉送進度； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedVersionRepository.cs` — 套件讀取進度投影。
- `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedPackageVerifier.cs` — 封存檔與已安裝內容的驗證進度； `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedDistributionLauncherRuntimeTests.cs` — 指定的通用 materializer assertion； `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedDistributionLauncherRuntimeTests.Custody.cs` — 指定的失敗與 custody assertion。
- `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedDistributionLauncherRuntimeTests.Support.cs` — 僅包含合成 payload 與 repository 行為； `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedSetupRecoveryProbeTests.cs` — 精確繫結與唯讀 custody assertion； `tests/NvtFwCombiner.Application.Tests/VersionManagement/ManagedSetupRecoveryDiagnosisTests.cs`
- `tests/NvtFwCombiner.Application.Tests/VersionManagement/ManagedSetupRecoveryDiagnosisTests.Support.cs` — 僅包含診斷用的合成 port 與 state pair； `tests/NvtFwCombiner.Application.Tests/VersionManagement/ManagedSetupRecoveryDiagnosisTests.ObservationOrdering.cs`

<!-- Copyright (c) 2026 Dennis Liu. All rights reserved. -->

凍結的 `WindowsManagedSetupPathCustody.cs` 與 `.Native.cs` 是新 Files 組合的行為參考。 未將它們複製成另一個原生 owner。 Root 准入、具現化與 marker 觀察，現改由本節所述的 Core 實作負責。

### API 與 adapter 契約

`Nvt.Core.Launcher.Recovery` 實作既有 Setup port。 `FileSystemManagedFirstInstallationRootMaterializer` 必須取得既有 repository、`ManagedSetupLayout`、嚴格 seed store factory、marker codec 與明確的正值 byte 上限。 建構 `ManagedSetupLayout` 時須提供產品描述、發行版 Launcher 檔名、seed 檔名及 `writeProbePrefix`。前綴必須符合安全檔名規則。初次檢查目的地及持有目錄後的最終檢查，都會將 `ManagedSetupLayout.WriteProbePrefix` 傳給 `WindowsSetupPathCustody.ProbeWriteAccess`。 既有 `ProductDescriptor` 提供 Bootstrap 檔名。 Seed factory 針對每個指定的精確 seed 路徑，提供既有 `IVersionManagerStateStore`。 Core 不新增 state schema。 `EmbeddedManagedDistributionPayloadSource` 必須取得可各自重新開啟的 descriptor 與 Bootstrap stream。 `IManagedSetupPayloadDescriptorReader` 驗證 descriptor 的精確 bytes 及其 Bootstrap 宣告。 它回傳 `ManagedSetupPayloadDescriptor` 與 `ManagedSetupEmbeddedBootstrap` facts。 `IManagedSetupMarkerCodec` 依產品的嚴格格式編碼並驗證 marker 的精確 bytes。 它回傳 `ManagedSetupMarker` facts。 兩個 adapter 都是必要相依。 沒有預設 adapter，也沒有一律接受的 fallback。 Core 重複檢查機械身分、精確路徑、phase 與 byte 上限。 產品 schema 欄位、resource 名稱與 wire 拼法仍由 NFC 保留。 交給 source 的 executable 上限，同樣限制內嵌 Bootstrap 的大小。 超過該上限的 Bootstrap 視為 invalid，且不會開啟它的 stream。 Bootstrap 的 bytes 透過共用的 `Files.BoundedFileReader` 讀取。 NFC 使用自己的讀取迴圈。共用讀取器在最後一個 byte 之後，還會檢查 stream 的長度與位置。 stream 回傳了正確的 bytes、之後卻回報不同的長度或位置時，結果是 invalid，capture 時則是 changed。 NFC 在 digest 吻合時會接受這種 stream。這項檢查比 NFC 更嚴格。 `EmbeddedManagedDistributionPayloadSource` 透過同一個 private `OpenResource` 步驟，共用 descriptor 與 Bootstrap 資源的開啟及資源無法使用時的處理。

NFC 的 descriptor 與 marker 上限各為 65,536 bytes。 NFC 分別保留 JSON depth 12 與 16。 上限為零或負數時，建構即失敗。 明確傳入的執行檔上限不得超過既有的 200,000,000 bytes。 Descriptor capture 額外保留一個 byte 偵測超限。 因此可設定的儲存上限最大為 `Array.MaxLength - 1`。 已安裝內容的限制沿用 repository tree limits。 完整 Setup tree 額外計入三個檔案、兩個目錄，以及實測的 Launcher、Bootstrap 與 seed 長度。 `FileSystemManagedInstallationRootProbe` 提供有界的本機 root 觀察。 `FileSystemManagedSetupRecoveryProbe` 提供精確且唯讀的 marker 觀察。 `FileSystemManagedProcessLifetimeProbe` 使用既有 lifetime 機制，明確接收 protocol 名稱與 Job namespace。 `ManagedInstallationRecoveryExperience.DiagnoseAsync` 回傳 `ManagedSetupRecoveryDiagnosis`。 只有可執行動作的結果會攜帶不可變的 `ManagedSetupRecoveryPlan`。 公開契約也包含復原 fact、phase、payload、candidate、transaction、outcome、action、evidence 值及其唯讀 port。 `IManagedSetupRecoveryStateStore` 組合既有 reader 與 writer 契約，供下一個切片使用。 Execution token、精確 evidence 的建構、原生 custody 與 test hook 都維持 internal。 復原執行的 outcome、request、port 與 coordinator 不屬於 L10。

### 保留的行為

只有 Setup 可以寫入 `staging`、`root-promoted` 與 `bootstrap-launch-recorded` marker phase。 每次變更已提升 root 的 marker 前，必須完成精確 root 證明。 目錄改為正式名稱後，Setup 會保留標記，直到安裝成功完成。 既有 root 不會被覆寫、重新繫結、修復或遷移。 Files 在 `Files/Windows/Setup/` 擁有 parent 與 staging handle。 新 owner 組合既有 stable-custody primitive。 它負責建立 marker、探測寫入權限、建立 staging，並提升為最終名稱。 安裝期間，Setup 確認套件儲存庫的 `.staging` 目錄為空且身分符合後，才會移除該目錄。 對已由本交易標記刪除但尚未消失的目錄，只繼續觀察，避免對替代物再次下達刪除。 重試仍最多 20 次，每次間隔 250 毫秒。 沒有任意的空子樹清理。 復原執行器對完整樹與中斷前綴使用同一個 private 步驟，在觀察 staging 殘留與 snapshot proof 之後完成 evidence。

若在目錄改為正式名稱前取消安裝或安裝失敗，Setup 會利用仍持有的控制代碼，依序移除本次建立的交易目錄、已清空的暫存目錄，最後才移除標記。清理不受取消要求影響，成功後可在原資料夾重新安裝。無法確認檔案歸屬時，Setup 會保留原狀。若清理失敗，會保留標記並回報原本的錯誤或取消結果。

Setup 在最後一次檢查目錄結構後、替換標記前確認是否已取消。此時取消會保留上一階段的完整標記。一旦開始寫入，Setup 會就地覆寫持有的檔案、依新內容的位元組數設定檔案長度，再將資料寫入磁碟，期間不再處理取消。強制終止程序仍可能中斷就地寫入。

Verifier 先檢查標準 seed、精確的頂層 inventory 與執行檔內容，再呼叫 repository inventory。 Embedded capture 在 inspection 與 capture 間保留 descriptor 及 Bootstrap 的連續身分。 完整且精確長度的讀取與雜湊交由 Files。 解壓縮內容的計量仍由 Verification 負責。 診斷先依序觀察 Bootstrap、Application 與 Launcher lifetime。 只要有一個角色仍 active，就在 durable read 前回傳 Busy。 不完整的 lifetime 觀察回傳 HealthUnavailable。 接著依序觀察 state、root 與 marker。 只有精確的中斷交易會要求 evidence。 診斷不啟動程序，也不要求 Registry 或 Catalog source。 失敗或被放棄的觀察都維持唯讀。 Application 與 Launcher state 均缺少時，只能選擇移除未完成安裝。 標準且已繫結的首次執行 state，只允許凍結的 Launcher state-pair 動作。 完整 READY pair 選擇 ConvergeReady。

若應用程式首次啟動在寫下 `ActiveLaunchRecorded` 後中斷，等三個程序都結束，Setup 仍可提供 `RemoveIncompleteInstallation`。當標記處於 `bootstrap-launch-recorded` 階段，復原流程只會在比對首次執行狀態的副本上清除相符的啟動紀錄。復原計畫保留原始狀態快照，取得寫入鎖後會再次比對。

Promotion 之後的取消由 recovery 接管。 Promotion 後非致命且非預期的 adapter 失敗，透過 `SetupExceptionPolicy` 及可選的診斷 callback 處理。 失敗路徑上最後釋放 marker stream 時，也適用同一個政策。 該處最後一次 flush 失敗時，只回報診斷，不會取代已選定的 typed result。致命例外仍然會傳出。 致命例外繼續向外傳遞。 Custody 釋放受 finally 保護，包含 marker 寫入取消與 admission hook 失敗。 既有 H 組進度轉送保持完整。 階段依序為 `ReadingPackage`、`VerifyingPackage`、`InstallingPackage` 與 `VerifyingInstallation`。 每個階段依實際工作量，只回報遞增的整數百分比。 Null progress 保留既有行為。 Repository 與 verifier 以執行個體狀態保存進度。 `WithInstallationProgress` 與 `WithProgress` 回傳會回報進度的副本，因此既有的安裝與 plan 方法維持原簽章。 Extraction wrapper 轉送 plan callback。 Files 繼續負責完整套件讀取驗證。

### Source 與 Core 測試對照

所有復原案例位於 `tests/Nvt.Core.Tests/Launcher/Recovery/`。 指定的十個凍結案例保留原名與通用 assertion。

| 凍結 class 與 case | Core class |
| --- | --- |
| `ManagedDistributionLauncherRuntimeTests.MaterializerPromotesClosedRootAndMarkerLifecycle` | `ManagedSetupMaterializerTests` |
| `ManagedDistributionLauncherRuntimeTests.MaterializerNeverOverwritesExistingRoot` | `ManagedSetupMaterializerTests` |
| `ManagedDistributionLauncherRuntimeTests.MarkerWriteCancellationReleasesNativeHandle` | `ManagedSetupMaterializerTests` |
| `ManagedDistributionLauncherRuntimeTests.Custody.cs: PrePromotionFailureRetainsMarkerAndOwnedStaging` | `ManagedSetupMaterializerTests` |
| `ManagedDistributionLauncherRuntimeTests.Custody.cs: MaterializerRetainsMarkerWhenPostPromotionVerificationDetectsTamper` | `ManagedSetupMaterializerTests` |
| `ManagedSetupRecoveryProbeTests.ProbeReturnsExactTypedTransactionOnlyForEveryBoundIdentity` | `ManagedSetupRecoveryProbeTests` |
| `ManagedSetupRecoveryProbeTests.RecoveryReadsEveryMaterializerProducedMarkerPhase` | `ManagedSetupMaterializerTests` |
| `ManagedSetupRecoveryProbeTests.ProbeCustodyBlocksSameNameWriteRenameAndDelete` | `ManagedSetupRecoveryProbeTests` |
| `ManagedSetupRecoveryDiagnosisTests.ActiveLifetimeBlocksAllDurableObservations` | `ManagedSetupRecoveryDiagnosisTests` |
| `ManagedSetupRecoveryDiagnosisTests.CanonicalApplicationRowsProduceOnlyTheirAuthorizedAction` | `ManagedSetupRecoveryDiagnosisTests` |

新增案例涵蓋完整 diagnosis phase／state／root 矩陣，以及 lifetime 優先順序。 也涵蓋每個 observation 邊界的取消與首次 durable application-state write。 Byte 測試涵蓋 descriptor 與 marker 為空、上限減一、精確上限及上限加一。 每個正值上限都測試零與負數。 固定的執行檔及 descriptor 儲存界限也包含相鄰值。 其他案例涵蓋外來及畸形 marker、capture 漂移、不產生 mutation 的阻塞觀察、root 准入，以及完整 root 的內容與拓撲漂移。 注入的失敗涵蓋每次 marker phase 寫入、promotion 與 seed 持久化的前後兩側。 原生測試保留 assertion；環境拒絕祖先路徑 custody 存取時，以 capability gate 略過。 十個實際 hard-stop 案例透過 `ChildProcessFixture` 使用共用 LinkedProbe 的 `setup-materializer` mode；兩個首次 application-state 邊界沿用既有 seed-bootstrapper state-store port。 十列已於 2026-11-29 在可存取 native custody 的 Windows host 執行並通過。 詳見 [hard-stop 驗證紀錄](Launcher-hard-stop-evidence.md)。 H 組保留 `RepositoryProgressTests` 與 `PackageProgressTests`。 它們涵蓋階段順序與計數、null progress、既有 payload、digest 不符、stream 擁有權與讀取漂移失敗。

### 差異與驗證

| 項目 | Core 邊界與原因 |
| --- | --- |
| 產品 schema 與 codec | 必要的正規化 fact adapter，讓嚴格 wire 格式仍由 NFC 擁有。未新增 marker schema。 |
| Seed IO 與根目錄檔名 | 以既有 state-store port 及明確 layout 取代產品預設值。 |
| Path safety | `RepositoryPathSafety` 公開兩項檢查。`TryNormalizeExactAbsolutePath` 只接受已正規化的完整絕對路徑。它拒絕裝置路徑和替代資料流。`HasReparseComponent` 檢查既有項目及其上層目錄是否有重新解析點。檔案系統存取錯誤會傳回呼叫端。 |
| Setup custody | Files 在 Launcher 提供的前綴後加上隨機 GUID 和 `.tmp`。 |
| 完整讀取 | Files 在凍結的精確長度讀取上，增加尾端 byte、最終長度與最終位置檢查。 |
| 失敗責任 | Finally 保護的 custody 釋放，以及 L09 promotion 後的非致命失敗診斷，擴充凍結的失敗邊界。 |
| Runtime target | Repository 已使用 `net10.0`。L10 使用 `net8.0` 可用 API，不變更 project 或 package。 |
| 執行範圍 | 包含 plan、policy 與 evidence 契約。具破壞性的復原執行仍延後。 |

驗證來源為 Core `704e044ae0866555917f851261337f61707db114`，加上本次尚未 commit 的 L10 worktree 變更。 `dotnet build Nvt.Core.sln --no-restore` 成功，錯誤為零。 新的 Recovery 與 Files setup 檔案已無 warning。 Repository 既有 warning 仍存在。 `dotnet test Nvt.Core.sln --no-build --filter "FullyQualifiedName~Nvt.Core.Tests.Launcher.Recovery"` 通過 265 例、失敗零例、略過 41 例。 其中 31 例因本環境拒絕必要的原生 custody 存取而略過。 另外十例需要共用 setup child 的 hard-stop 支援。 `dotnet test Nvt.Core.sln --no-build --filter "FullyQualifiedName~Nvt.Core.Tests.Launcher"` 通過 2,065 例、失敗 33 例、略過 109 例。 33 個失敗案例全在本次未變更的 `StableManagedExecutableLaunchLeaseTests`。 它們在本環境回報 custody 無法使用，或未取得物件。 原有 H 組檢查點的 33 個失敗也全屬於同一個 class。 H 組進度案例維持通過九例、失敗零例、略過五例。 `git diff --check` 通過。 未宣稱完整 solution 測試、repo-health、獨立審查、合併或發布已完成。

NFC adoption: pending.

## L11 實體復原執行

Frozen parent baseline: NFC (`nvt_fw_combiner`), ref `origin/1.2.x`, full commit `60e3f28e9c9f9926097e642e22e59d2a92ebc00e`. Extracted source paths:

- `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedSetupRecoveryExecution.cs` — 第 120–448 行的執行合約與 coordinator；既有 plan、evidence 與 policy 宣告仍由 L10 提供； `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedSetupRecoveryExecution.cs` — 完整機械證據與依序執行器；嚴格 manifest、seed 與 state 解碼仍由必要產品 adapter 負責； `tests/NvtFwCombiner.Application.Tests/VersionManagement/ManagedSetupRecoveryExecutionTests.cs`
- `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedSetupRecoveryExecutionTests.cs`; `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedSetupRecoveryMutationGuardTests.MutationGuards.cs`; `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedSetupRecoveryMutationGuardTests.Boundaries.cs`
- `tests/NvtFwCombiner.Application.Tests/VersionManagement/ManagedSetupRecoveryDiagnosisTests.Support.cs` — 僅執行用的合成介面與 harness；重用 L10 診斷 helper； `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedSetupRecoveryExecutionTests.Support.cs` — 僅泛用 fixture 拓樸與斷言；產品套件產生留在 NFC。

<!-- Copyright (c) 2026 Dennis Liu. All rights reserved. -->

### API 與責任邊界

所有執行原始碼位於 `Launcher/Recovery/Execution/`，namespace 為 `Nvt.Core.Launcher.Recovery`。 沒有重新宣告或修改 L10 成員。 下表列出所有新增 public API 群組及成員；36 行宣告均已加入 `PublicAPI.Shipped.txt`。

| Public 型別與成員 | 使用端與理由 |
| --- | --- |
| `ManagedSetupRecoveryExecutionCoordinator`、建構函式、`ExecuteAsync(plan, confirmedAction, writerLeaseTimeout, cancellationToken)` | 產品復原 UI 在既有 state-store writer 範圍內執行已選定的不可變 plan。 |
| `ManagedSetupRecoveryExecutionOutcome` 與全部十一個值 | 回報 `Completed`、`ConfirmationRequired`、`Busy`、`LifetimeActive`、`HealthUnavailable`、`StateUnavailable`、`PermissionDenied`、`SourceChanged`、`RecoveryRequired`、`ManualInterventionRequired`、`Cancelled`。 |
| `ManagedSetupRecoveryExecutionResult`、位置建構函式、`Outcome` get/init | 承載具型別的終態結果。 |
| `ManagedSetupRecoveryExecutionRequest` 與 `Action` getter | 將已選動作交給執行介面；建構函式及 token 屬性皆為 internal。 |
| `IManagedSetupRecoveryExecutionPort.ExecuteAsync(request, writerLease, cancellationToken)` | 在同一執行範圍傳遞同一個存活 lease 實例，不轉移 Dispose 責任。 |
| `ManagedSetupRecoveryExecutionPortOutcome` 與全部八個值 | 回報 `Completed`、`HealthUnavailable`、`StateUnavailable`、`PermissionDenied`、`SourceChanged`、`RecoveryRequired`、`ManualInterventionRequired`、`Cancelled`，不選擇產品政策。 |
| `FileSystemManagedSetupRecoveryExecution`、建構函式、`ObserveAsync`、`ExecuteAsync` | Core 自行產生成功證據，再透過既有診斷／證據介面與執行介面使用。 |

具體建構函式要求既有精確 application-state reader、固定 launcher-state suffix、launcher-state store、setup layout、seed-store factory、product package policy、package limits 與 admission codec。 它透過 `LauncherBootstrapStateFile.DerivePath` 推導 launcher-state 路徑，並組合既有具體 repositories 與 verifier。 沒有新增產品准入介面、預設接受的 adapter 或 fallback。 Core 外部仍只能透過 public failure-observation 建構函式建立失敗觀察。 成功 observation、plan、所有 execution token 與故障 hook 的建立權限均為 internal。 沒有授予 NFC 產品 assembly friend access；只有 NFC 測試 assembly `NvtFwCombiner.Infrastructure.Tests` 可存取，用於 repository 測試 hook。 NFC 保留嚴格 marker/state/seed/manifest/admission schemas、產品上限、trust、確認文字及 release authority。 Core 檢查精確路徑與物件身分、完整位元組摘要、執行檔上限、manifest 機械事實、拓樸與有序重啟證明。 既有 repository 與 package verifier 使用必要的嚴格 manifest/admission adapter；seed factory 使用既有 state-store 介面。 復原不連線 update source、不啟動程序、不寫入替代 marker 或 durable state。 `AtomicOutput` 不授予復原刪除權限。

### 保留的判斷與實體順序

Coordinator 先檢查 plan 與正值 writer timeout，再檢查確認動作，然後取得唯一 writer receipt。 在其 lexical `using` 範圍內，依凍結順序觀察 Bootstrap、Application、Launcher lifetime，再讀 application state、root、marker、evidence。 交付同一 receipt 給執行介面前，重新選擇動作，並比對 durable snapshot、每個 transaction 欄位與 value-equal 的精確 evidence token。 證據漂移回傳 `RecoveryRequired`，不呼叫執行介面。 執行介面先檢查取消、存活 `HoldsStatePath`、token 型別／路徑、marker 與 state 身分，再準備 held tree custody。 偽造、已 Dispose、其他路徑的 writer capability 都在破壞性操作前失敗。 State 證據同時包含 raw byte hash 與 held volume/file identity，因此位元組相同的替換仍是不同證據。 Tree proof 雜湊完整 held bytes 與身分；已准入的 size/hash hint 不代替實際證明。 只有原序列的完整連續後綴可以重啟；缺洞、外來殘留與保留 authority manifest 遭竄改皆拒絕。唯一例外是已刪除項目的磁碟拼法與宣告拼法大小寫不同，而該拼法已無法觀察（見「大小寫拼法的殘餘限制」）。

實體刪除順序不變：

1. 精確 Launcher state，再刪精確 Application state；步驟間重觀察 marker 與預期 state 身分。
2. 一般檔案依深度由深到淺、同深度按 ordinal；接著以相同排序刪非終端目錄。
3. 每個其他 tree file 都消失後，才刪 authority `RELEASE-MANIFEST.json`。
4. 固定 version directory、`versions`、root 骨架。
5. 僅刪已驗證為空的精確 staging，最後刪 marker。
6. Marker 刪除後再次檢查各動作的後置條件與精確 marker 不存在。

`ManagedSetupRecoveryAction` 將 `ConvergeReady` 排為 0、`RemoveIncompleteInstallation` 排為 1，因此 `default(ManagedSetupRecoveryAction)` 會保留已提交的安裝與 durable state，絕不會選到移除未完成安裝；它仍會像 `ConvergeReady` 一樣移除精確的 Setup 殘留。`ManagedSetupRecoveryActionTests` 釘住兩個值。

`ConvergeReady` 保留兩份 durable state 與完整 root，只移除精確 staging／marker 殘留。 變更前取消回傳 `Cancelled`；不可逆刪除後的取消仍由復原持有責任。 最後 marker 邊界刻意以不可取消觀察完成終態檢查。 無法證明的 staging 與 torn marker 仍不可執行，且零變更。 Marker 移除後若外部重建殘留，不寫入替代 marker。

若 Setup 在重新命名後中斷，標記仍為 `staging`，而暫存區中的交易目錄已不存在，復原程序會檢查正式安裝目錄。當兩份狀態檔都不存在時，必須確認它是完整根目錄且 Launcher 已安裝，或確認它正好是移除中斷後剩下的內容，才會提供 `RemoveIncompleteInstallation`。後續驗證與刪除都使用同一個目錄。若兩個目錄同時存在，就不提供移除選項。移除中斷後，只要正式目錄內仍有 `versions`，就能繼續移除。正式目錄若已清空則保留不動，因為它可能是其他人建立的。這時使用者必須手動移除該目錄與 marker。

若程序遭強制終止後暫存區中的交易目錄仍存在，復原程序需要 seed 才能量測目錄樹。缺少 seed 時，即使仍有 manifest 或目錄骨架，證據檢查也會回傳 `StateUnavailable`。診斷結果為 `HealthUnavailable`，沒有可執行的復原動作。程序會保留 marker，不刪除任何檔案。Setup 自己的清理若在刪除 seed 之後中斷，也受同樣限制。seed 寫入後若遭強制終止或刪除失敗，也可能在交易目錄內留下安裝過程建立的空 `.staging` 目錄。復原程序不接受這個目錄，不提供任何動作。遇到這些情況，使用者必須先手動移除暫存容器與 marker，才能重新安裝。

### 上限與 Files 重用

NFC 明確提供既有正值 `PackageVerificationLimits`：4,096 archive entries、134,217,728 package bytes、536,870,912 expanded bytes、1,048,576 manifest/checksum bytes、4,096 admission bytes、200,000,000 executable bytes、4,096 installed directories。 Installed-tree reservation 維持 4,097 files 與 536,875,008 bytes。 既有 relative-path 機制保留 512 字元上限。 建構時重檢每個複製的正值上限。 完整 setup bound 加三個檔案、兩個目錄，以及實測 Launcher、Bootstrap、seed bytes。 較廣的 retained-prefix observation 加三個檔案、三個目錄、Launcher/Bootstrap bytes，以及恰好 65,536 bytes。 Recovery bound 保留三個檔案、三個目錄、Launcher/Bootstrap bytes，以及恰好 1,048,576 bytes。 不會默默放寬任何上限。 執行器準備 held tree 時，每個檔案只雜湊一次；測試計數檔案與位元組，不用經過時間判斷。 每個 native acquisition、identity、topology 與 deletion 操作仍由 Files 擁有。 原始 L11 抽取唯一的 Files 修改是 `WindowsStablePathCustody.cs`：單一非 partial 的 limit 宣告擁有 recovery-skeleton 標記、private 建構函式及 internal 零檔案／零位元組 factory。 保留凍結機制界限 `(0,0,0)`、`(0,1,0)`、`(0,3,0)`。 一般產品上限與 default struct 仍拒絕零值；factory 拒絕負目錄數。 沒有新增 native function、刪除 primitive 或 writer owner。 `WindowsStablePathCustody.OpenReadOnlyFile` 回傳的 stream 建立在複製出來的 handle 上，而複製的 handle 與 held handle 共用檔案位置。因此同一個 custody 對同一個檔案的第二次讀取，會從上一次讀取結束處開始，算出的雜湊是空檔案的雜湊。Core 透過 held custody 的每次讀取都先設定 `stream.Position = 0`；重啟前綴證明以同一個 custody 讀取 launcher、bootstrap、payload 檔案、checksum 檔案與保留的 manifest，都是這樣做。 該宣告是單一宣告；為 recovery 標記另開 partial 宣告無法編譯。 Files 的變更在 pull request 中是獨立的 commit，Files 負責人可單獨閱讀。

### Source-to-Core 測試對照

Core 案例位於 `tests/Nvt.Core.Tests/Launcher/Recovery/Execution/`。 十一個指定的凍結名稱與泛用斷言均保留。 以合成檔名取代產品資產，保留原本 23 個 tree entries 及獨立的 25／26 次刪除總數。

| 凍結來源與案例 | Core class，案例同名 |
| --- | --- |
| Application execution `:10 MissingRollbackConfirmationDoesNotAcquireLeaseOrExecute` | `RecoveryCoordinatorTests` |
| Application execution `:208 EvidenceTokenDriftReturnsRecoveryRequiredWithoutExecution` | `RecoveryCoordinatorTests` |
| Application execution `:336 StablePlanHandsSameLeaseInstanceToPortInsideLexicalScope` | `RecoveryCoordinatorTests` |
| Infrastructure execution `:288 RollbackDeletesLauncherStateBeforeApplicationState` | `RecoveryPhysicalExecutionTests` |
| Infrastructure execution `:327 EveryDeleteBoundaryReobservesAndCompletesFromExactPrefix` | `RecoveryPhysicalExecutionTests`；每個原始邊界成為 theory row，保留 25／26 總數。 |
| Infrastructure execution `:465 FullStagingChildCrashPrefixReobservesAndCompletes` | `RecoveryPhysicalExecutionTests`；凍結案例注入取消，並非實際終止 child。 |
| Infrastructure execution `:220 FullRollbackDeletesAuthorityManifestAfterEveryOtherTreeFile` | `RecoveryPhysicalExecutionTests` |
| Infrastructure execution `:422 RollbackTreeProofIsLinearInFileCountAndBytes` | `RecoveryPhysicalExecutionTests`；保留原始精確檔案／位元組計數斷言。 |
| Mutation guards `:142 ByteIdenticalApplicationStateReplacementFailsBeforeDeletion` | `RecoveryMutationGuardTests`；將舊檔改名保留，保證新檔有不同身分。 |
| Boundaries `:290 ArbitraryDisposableLeaseCannotAuthorizeRecoveryMutation` | `RecoveryMutationGuardTests` |
| Boundaries `:144 ResidueRecreatedAtMarkerDeleteBoundaryCannotComplete` | `RecoveryMutationGuardTests`；保留全部三種原始目標及第 25 次邊界。 |

其餘泛用 coordinator 與 mutation-guard 案例也保留原斷言。 Coordinator 邊界測試涵蓋非正值 writer timeout，以及最小正值 tick 與其相鄰值。 `RecoveryExecutionBoundaryTests` 增加凍結與 caller 上限精確／相鄰值、複製參數零／負值、installed 與具體量測 tree 的 file/directory/byte 界限、相對路徑字元、retained-manifest bytes 與精確空骨架界限。 `RecoveryPrefixGuardTests` 增加 held hashing 期間取消並釋放 custody、有序 prefix 缺洞、保留 authority 竄改、相同位元組的拓樸替換、torn-marker 及無法證明 staging 的零變更案例。 `RecoveryExecutionRegressionTests` 涵蓋 authority 刪除前的 foreign root 檔案／目錄、大小寫不同但仍為 25 次刪除的 manifest、建立 seed 前或移除 seed 後中斷的 staging、新建／替換的空 staging，以及缺失 root 觀察後重建的空 final root。 `RecoveryPreparationRegressionTests` 在 held-hash gate 加入 root 的 `foreign.txt`，要求 `SourceChanged`、零刪除、兩份 state 不變且 custody 已釋放。manifest policy 拋出 `IOException` 或 `UnauthorizedAccessException` 時，程序回傳 `StateUnavailable` 並釋放 custody。若 staging 缺少 seed，觀察會在讀取 manifest 前停止。 `RecoveryCaseSpellingTests` 使用 production payload repository 與既有固定 Launcher fixture，涵蓋 `Versions` 對 `versions`，以及磁碟 `readme.txt` 對宣告 `README.txt`。完整 rollback 保留 25／26 兩種總數；第一個 ordinary file 刪除後重啟仍保留精確剩餘次數。預期剩餘名稱先採用 snapshot 拼法再以 ordinal 排序，suffix 則使用產品 path comparer 比對。 `RecoveryProductionExecutionTests.ProductionRecoveryConsumesInclusiveAdmissionByteCeiling` 使用 public 建構函式及兩個 production repository，搭配合成 Launcher 宣告與執行檔。Admission 文件在精確位元組上限與多一位元組的上限經過真正 bounded reader 並完成實體 rollback；少一位元組的上限則零修改拒絕。整體 tree 界限保持充裕，因此由獨立 admission-reader 上限決定結果。 量測目錄邊界計算九個 descendant，不含 held root，與 `CaptureTree` 一致；保留精確、少一及多一案例。 既有凍結案例涵蓋相同長度內容漂移、晚到殘留、偽造／Dispose／異路徑 lease，以及不可逆刪除前後的取消。 Fixture state 與檔案皆為合成資料，使用唯一系統暫存 workspace 與共用測試 helper。 Native 案例對不支援的平台或被拒絕的 custody capability 明確 skip；symbolic-link 案例對缺少權限明確 skip。 `RecoveryInterruptionTests` 啟用全部 160 列：25／26 個 root 與 26 個 staging 刪除的兩側（包含最後的 marker），以及 6 個刪除後的列（第 2、13、21 至 24 次刪除），對象是 marker 仍寫 `staging` 的 final root。最後這種形狀在第 23 次刪除後只剩空的 final root；重啟回報證據無效並保留 marker。共用 `recovery-executor` mode 沿用 `boundary` 輸入，以 `before:n`／`after:n` 選擇停止側。刪除前的列強制終止真正的 child，預期只有前 n-1 個項目已刪除；刪除後的列預期前 n 個已刪除。兩側都核對獨立列出的存留名稱、型別與雜湊，再以序列化合成 marker／state 建立新的讀取器，並檢查重啟結果。staging 已刪除 13 至 23 個項目時，交易目錄仍在但缺少 seed。重啟時不得再刪除任何項目。除了這個情況與新形狀的第 23 次刪除之外，其他案例必須恰好刪除剩餘數量，或在 marker 已刪除時診斷為 `NoRecoveryNeeded`。不再保留實作上的 skip。

Internal nullable `BeforeDelete(n)` 與 `AfterDelete(n)` 使用相同的 1-based 編號。三個刪除位置都把 callback 與下一個計數傳入 `TryDeleteHeldEntry`，未設定 hook 時不配置 closure。Files 在 `MarkDeleteOnClose` 中、呼叫 `SetFileInformationByHandle(FileDispositionInfo)` 前立即執行 hook；此時已完成獨占 path-chain acquisition，以及最後的身分／空目錄檢查。設定 disposition 會啟動刪除；之後才忘記 held handle 並關閉 exclusive handles，state-file 的讀取 stream 也會在 `AfterDelete` 前關閉。因此 disposition 前是尚未移除、也尚未進入 pending delete 的最後位置。既有 after hook 位置與 PublicAPI 檔案不變。`DeleteHooksBracketEachPhysicalDeletionInOrder` 涵蓋三種 shape，逐一驗證 before 時目標仍存在、after 時已消失，以及完整交替編號順序。

當時的 154 個 executor hard-stop 列與 3 個 hook 順序列已於 2026-11-29 在可存取 native custody 的 Windows host 通過。 預期值改錯時，以及產品掛勾移到刪除旗標之後時，77 個刪除前的列都全部失敗。 詳見 [hard-stop 驗證紀錄](Launcher-hard-stop-evidence.md)。 注入取消不算 hard-stop 證據。

### 差異與驗證狀態

成功證據依 Core-only 建立規則處理，不移植 public execution token。 產品解碼與常數透過既有必要 adapter 及明確參數提供。 凍結來源的大方法拆為 private 方法；下列刻意變更的判斷仍保留實體刪除順序與原始刪除總數。 Tree 準備階段另外以 `finally` 保證雜湊、取消或 staging observation 拋錯時釋放已取得 custody；此時尚未刪除。 單次執行的 deletion counter 提供衍生 mutation flag；callback 保留原始從 1 起算的計數與位置。 省略凍結來源無使用端的 staging-inventory helper。 Repository 使用 `net10.0`；沒有 project、package 或 reference 變更。

#### 刻意採用的復原差異

- 凍結 NFC 可能先刪除 authority，才在後續刪除時發現 foreign root 殘留。Core 在刪除 authority manifest 前重新驗證完整 held 拓樸，要求恰為一份 manifest 加固定目錄骨架。當時可見的 foreign 殘留會回傳 `ManualInterventionRequired` 並保留 manifest，留下人工處理所需的 authority。
- 凍結 NFC 以 `Ordinal` 從 ordinary files 排除 manifest，卻用忽略大小寫的 comparer 加入 manifest step，因此大小寫不同的 manifest 會列出兩次。Core 對兩項決定使用已接受名稱的 comparer，並以 held entry 拼法刪除，確保 manifest 恰有一步且位於所有其他 tree file 之後。
- 凍結 NFC 刪除空 staging container 時，未將其身分與觀察 token 比對。Core 先比較保留的 container-root proof，再於 delete-capable custody 下重做證明；新建或替換的 container 會回傳 `SourceChanged` 並保留，因為只有空目錄並不足以授權刪除。
- 凍結 NFC 比對已捕捉的 rollback inventory 與雜湊後，沒有在 state 刪除前再次檢查封閉拓樸。Core 在雜湊與 staging 證明完成後，以 held 非 staging tree 的拓樸重驗作為準備階段最後一項檢查。當時可見的新增或遺失 entry 會零修改回傳 `SourceChanged`，避免過時 snapshot 授權刪除 state。
- 凍結 NFC 的產品名稱集合接受大小寫差異，但 manifest 與固定骨架 step 採用宣告拼法，重啟 step 則用 `Ordinal` 比對。Core 對頂層與固定骨架名稱、manifest 及預期後綴使用產品 comparer，先將預期剩餘名稱對應至 snapshot 拼法再以 ordinal 排序，所有刪除 step 均取自 snapshot 拼法。Recovery 透過 held custody 以相同順序重做既有 seed、executable 與 repository 檢查；L10 共用的 ordinal 頂層 verifier 不變。這讓已接受的大小寫差異可執行；當每個已刪除項目相對於剩餘項目的位置不取決於它的拼法時也可重啟（見「大小寫拼法的殘餘限制」），同時保留最深優先、manifest 為最後檔案、固定骨架最後與 canonical 刪除總數。
- 凍結 NFC 對重建空非 staging root 的成功 custody acquisition 套用失敗映射，可能拋錯。Core 對該情況直接回傳 `SourceChanged`，讓先前缺失的 root 觀察既不能授權刪除新目錄，也不會漏出映射例外。

其餘所有 execution-issue 映射呼叫均已追蹤至非成功結果。 記錄 writer lease 的測試支援以 nullable local 持有 lease result 與其 scope，除非記錄下來的 observation 接手，否則在 `finally` 釋放。測試中的非同步取消 await `CancelAsync`；同步故障 gate 保留同步取消。

#### 殘餘競態空窗（Residual race windows）

- 其他程序可在 `RevalidateClosedTree` 完成後、manifest 刪除前新增 root entry。Held root 刪除回傳 typed `SourceChanged` 時，manifest 可能已刪除；marker 保留，執行的 `finally` 會釋放 tree custody。凍結 NFC 具有相同空窗。保留現有 authority guard；檔案系統檢查無法與隨後刪除形成原子操作。
- 其他程序可在準備階段最後的封閉 tree 檢查後、第一份 state 刪除前改變拓樸。該檢查對準備期間可見的漂移零修改拒絕；之後的 root 殘留可能在 state 已刪除後，由 authority guard 回報 `ManualInterventionRequired`，或由 held root 刪除回報 `SourceChanged`，marker 均保留。凍結 NFC 具有相同的非原子檢查／刪除限制，且缺少 Core 新增的最後準備重驗。

#### 大小寫拼法的殘餘限制（Residual case-spelling limits）

檔案系統不記錄已刪除項目當時的拼法。刪除之後，Core 只知道 manifest 宣告的拼法與固定名稱。因此有兩項限制。第二項凍結 NFC 也有。第一項在凍結 NFC 中是「只要仍有大小寫不同的項目存在，重啟就被拒絕」，所以 Core 接受的合法重啟比凍結 NFC 多，不會更少。

- 大小寫不同的樹要重啟，條件是：剩餘項目依磁碟拼法排出的順序，仍與依已刪除項目宣告拼法建出的順序一致。若已刪除項目在其未知的磁碟拼法下排序不同（例如宣告目錄為 `versions`、磁碟為 `Versions` 時的 `policy.json`），合法後綴會以 `SourceChanged` 拒絕，樹維持不變，沒有資料遺失，需要人工處理。回歸測試涵蓋第一個 ordinary file 刪除後立即重啟；在 fixture 中該檔案是其深度唯一的項目。
- 若其他程序亂序移除某個大小寫不同的項目，且沒有其他項目顯示大小寫差異，剩餘的樹看起來會像宣告順序的合法後綴，recovery 會繼續。每個剩餘檔案在刪除前仍依 manifest 雜湊驗證，recovery 只刪除 manifest 與固定名稱宣告的項目。這一個情況只是「刪除依原順序進行」的證明較弱。

#### 觀察階段的殘餘限制（Residual observation limit）

`ObserveAsync` 在 `ObserveStateSnapshotsAsync` 讀取標記與兩個狀態檔時，外面沒有 `try`。這些第一次讀取若發生 `IOException` 或 `UnauthorizedAccessException`（例如其他程序對標記檔持有位元組範圍鎖），例外會從 `ObserveAsync` 與 `ManagedSetupRecoveryExecutionCoordinator.ExecuteAsync` 傳出，不會變成 `StateUnavailable` 或 `PermissionDenied`。此時尚未刪除任何東西，writer lease、標記 custody 與 stream 都由各自的 scope 釋放。凍結 NFC 有相同的缺口。呼叫 coordinator 的一方必須把這種例外當成失敗的嘗試。

傳入 Core source head：`d999cd213c122cc7325e3d58f1d3b1011b5607a8`。 在 Windows 11 上，Release `Nvt.Core.Tests` 建置沒有錯誤，L11 檔案也沒有 warning。針對 `Nvt.Core.Tests.Launcher.Recovery` 的測試通過 562 個案例、略過 164 個（154 個真實 executor hard-stop 案例與 10 個既有 L10 hard-stop 案例），沒有失敗。完整 `Nvt.Core.Tests` 通過 4,925 個案例、略過 180 個，沒有失敗。 這些是原始抽取時的數量；後續 hard-stop 證據記錄於上方。 三輪唯讀 Codex 審查與一輪 Claude Opus 審查檢視了 executor。上方的殘餘競態空窗、大小寫拼法限制與觀察階段限制，是依設計保留的未解項目。 NFC adoption、產品／pixel parity、merge、publication 均待完成。 NFC 只有在保留的 adapter 經 Core 重現凍結 values、traces、bytes 與必要實體 restart 證據後，才刪除移轉的 executor。 此次抽取不授權 Bootstrap package wiring。

## 版本管理 experience（L12）

### 組合與邊界

`Nvt.Core.Launcher.Integration.VersionManagementExperience` 組合既有 `ManagedMutationCoordinator`，不新增第二個 mutation lock、semaphore 或 writer owner。`_generationSync` 只保護 discovery／publication。NFC 保留嚴格 schema、locator、release authority、signing、三版本 retention 與 UI／MessageCenter policy。必要 adapter 提供已准入 facts，Core 重查機械身分與上限。不新增 `LauncherEngine`、plugin 或 signing framework。

六個 partial 與目前實體行數為 `VersionManagementExperience.cs`（162）、`.Check.cs`（200）、`.Registry.cs`（306）、`.Registry.Admission.cs`（321）、`.FreshInstallation.cs`（161）、`.Publication.cs`（273）。其他 Integration owner 為 `VersionManagementContracts.cs`、`VersionManagementLimits.cs`、`UpdateCatalogSource.cs`、`UpdateCatalogSnapshot.cs`、`UpdateSourceRegistryModels.cs`、`UpdateSourceRegistryStatus.cs`、`VersionEnvironmentSelfTest.cs`、`VersionDiscoverySession.cs`、`ReplicatedUpdateSourceRegistry.cs`、`ReplicaReadSlot.cs`、`ExperiencePackageSelection.cs`、`ManagedInstallationLayout.cs`。

首次安裝 inspection 依序嘗試 Latest、宣告順序的 Available，絕不選 Deprecated；成功要求支援 managed launcher，且最新 package 不早於執行中的版本。Reverification 比對 registry／publication、source role／path 與完整 captured candidate identity，不重做執行中版本門檻。這些 query 不取得 writer，也不改變 discovery 或 durable state。 Inspection 與 reverification 共用一個 private 步驟，處理取消、registry 設定檢查、載入與 issue 映射。

以上述凍結 baseline 為準，Application 來源片段位於 `src/NvtFwCombiner.VersionManagement.Application/VersionManagement/`：`VersionManagementExperience.cs`、`.Registry.cs`、`.Registry.FreshInstallation.cs`、`.State.cs`、`.Install.cs`、`.Activation.cs`、`.Recovery.cs`、`VersionManagementInitialization.cs`、`VersionManagementPolicy.cs`、`UpdateCatalogModels.cs`、`UpdateCatalogSource.cs`、`UpdateSourceRegistry.cs`、`LauncherMutationFence.cs`。Infrastructure 的 `ManagedInstallationLayout.cs` 與 `LauncherBootstrapRuntime.cs` 使用開頭清單的 Infrastructure 路徑；L12 未修改後者。

### 公開 API

L12 依 `Nvt.Core.Launcher.Integration` namespace 計算，新增 **212 行宣告**，列在 `PublicAPI.Shipped.txt`。公開 API 包含具有 11 個操作的 `IVersionManagementExperience`、具體 experience、snapshot／result／status、catalog／registry adapter 合約與檢查式 factory、replica registry、唯讀 self-test projection 及 layout resolver。精確建構式如下：

```csharp
public VersionManagementExperience(
    ManagedAppVersion currentAppVersion,
    string managedRoot,
    string statePath,
    IVersionManagerStateStore stateStore,
    IUpdateCatalogSource catalogSource,
    IManagedVersionRepository repository,
    ILauncherMutationFence launcherFence,
    ProductDescriptor descriptor,
    VersionManagementLimits limits,
    IManagedRetentionPolicy retention,
    IUpdateSourceRegistry? sourceRegistry = null)
```

Core 的 `FileSystemManagedVersionRepository` 自行接收產品的 package policy 與 admission codec；experience 兩者都不接收。

`VersionManagementLimits` 沒有預設值：六個參數均為必要相依，拒絕零與負數。NFC 提供 `maximumCatalogEntries = 128`、`maximumPackageBytes = 134,217,728`、`maximumReleaseNoteBytes = 65,536`（UTF-8）、`maximumRelativePathCharacters = 512`、`maximumRegistryEntries = 16`、`maximumRegistryIdCharacters = 128`；設定的相對路徑上限不得超過共用機制的 512 字元。Package identity 保留 `version|path|invariant-size|package-hash|manifest-hash`。

Experience 上的 `IFreshInstallationCandidateSource` 操作及 `Dispose` 為 public。`VersionDiscoverySession`、兩個 self-test 建構式、replica slot、package selection、coordinator bridge／hook 與執行狀態均為 internal；private helper 維持 private。不新增 NFC 產品 friend assembly、預設接受的 adapter 或 fallback。省略 `sourceRegistry` 時保留凍結的 NotConfigured／manual-source 行為。

### 讀取更新來源與保護啟動器擁有者

```csharp
IUpdateCatalogSource catalogs = UpdateSources.Catalog(catalogFileName, catalogByteLimit, DecodeCatalog);
IUpdateSourceRegistry share = UpdateSources.FileRegistry(registryPath, registryByteLimit, DecodeRegistry);
IUpdateSourceRegistry https = UpdateSources.HttpsRegistry(registryLocator, registryByteLimit, DecodeRegistry);
var fence = new JsonLauncherMutationFence(launcherStateStore);
```

[UpdateSources](../../../src/Nvt.Core/Launcher/Integration/UpdateCatalogSource.cs) 建立的來源可直接傳給 `VersionManagementExperience`。`catalogs.LoadAsync(root, token)` 在指定資料夾內讀取設定的檔名，`catalogs.LoadCatalogAsync(path, token)` 則讀取登錄指定的完整絕對路徑。傳入空白引數會擲回例外。根路徑格式錯誤、檔案本身或任一上層目錄是重新剖析點時，會回傳 `UnsafeSource`。只有 `SourceMissing` 表示找不到檔案。產品端決定檔名、格式版本與回退順序。

兩種登錄都支援 `LoadAsync(token)`，也都能傳給 `ReplicatedUpdateSourceRegistry`。未設定或空白的位址會回傳 `NotConfigured`。檔案登錄要求正規化的本機或 UNC 絕對路徑，遇到相對路徑或重新剖析點時回傳 `UnsafeLocator`。讀取更新清單或檔案登錄時，Core 會在執行緒集區檢查路徑並開啟檔案，即使無法連上網路共用，也不會阻塞呼叫端的 UI 執行緒。兩種檔案讀取器都透過 `BoundedStateFile` 和 `BoundedFileReader` 讀取並計算同一份內容的雜湊。讀取權限不足時回傳 `PermissionDenied`。

HTTPS 登錄接受位址字串與位元組上限，大小等於上限時仍可讀取。Core 請求 JSON，停用 Cookie，最多跟隨五次重新導向。所有請求與本文讀取共用 45 秒期限。每個位址都必須使用 HTTPS，且不得含使用者資訊或片段。目標缺漏或不安全時回傳 `UnsafeLocator`，第六次重新導向回傳 `RegistryUnavailable`。HTTP 404 回傳 `RegistryMissing`。HTTP 401、403 及成功回傳的 HTML 頁面都回傳 `AuthenticationRequired`。Core 會辨識 `text/html`，也會略過開頭的 UTF-8 BOM 和空白，檢查是否以 `<html` 或 `<!doctype html` 開頭。宣告長度超限時不讀本文，否則最多讀到上限後一個位元組。逾時回傳 `RegistryTimedOut`，呼叫端取消時則傳遞取消例外。

空文件會在解碼前回傳 `InvalidManifest`。兩個解碼函式都會收到 `ReadOnlyMemory<byte>` 與原始內容的小寫 SHA-256。產品端負責驗證資料格式與發布權限。`DecodeCatalog` 回傳 `UpdateCatalogLoadResult`，在 `ContentIdentity` 填入格式版本和雜湊值。`DecodeRegistry` 回傳 `UpdateSourceRegistrySnapshot`，在 `ContentDigest` 填入雜湊值。可用 [`LocalJsonDocument.DeserializeStrict`](Persistence.zh-TW.md) 讀取有大小及深度限制的 JSON 文件，或依型別檢查欄位。JSON 與格式錯誤，以及解碼函式以 `ArgumentException` 拒絕的值，會回傳 `InvalidManifest`。`UnsafeSource` 與 `UnsafeLocator` 只描述路徑或位址，不描述內容。

[JsonLauncherMutationFence](../../../src/Nvt.Core/Launcher/Activation/LauncherMutationFence.cs) 在呼叫端持有應用程式寫入租約期間，透過產品的 `ILauncherBootstrapStateStore` 存取狀態。`LoadAsync()` 將不存在的紀錄視為無阻擋，另行區分狀態無效與無法讀取。待處理的擁有者依候選、先前使用中、先前最後已知良好的順序排列，完整身分相同時只保留第一次出現的項目。`RetireLastKnownGoodOwnerAsync(expectedOwner)` 會重讀狀態，要求沒有待處理的啟動交易，且指定身分僅持有回復權限。身分不符或不存在時回傳 `Invalid`，無法讀取或儲存時回傳 `Unavailable`。只有成功儲存才回傳 `None`，協調器才能繼續刪除該擁有者。使用中的啟動器會成為回復目標，原有的失敗紀錄會保留。

`UpdateSourcesTests` 使用本機檔案與記憶體中的 HTTP 處理常式。`JsonLauncherMutationFenceTests` 驗證擁有者清單，也透過公開的刪除流程驗證撤銷失敗時的行為。

### Mutation 發布

需要取代進行中的檢查時，協調器會在持有信號量、尚未取得寫入租約時呼叫 `SupersedeRunningCheck`。`CaptureExperienceReload` 在 I/O 前記下來源狀態與當時的檢查。`ObserveExperienceSnapshot` 透過 `AsyncLocal` 中的 `MutationObservation`，為每次操作記錄協調器快照與要回傳的結果。釋放信號量時，只有該次操作已取得快照，且協調器提供了新快照，才會更新結果。操作若在取得快照前失敗，會保留原始例外。來源交易會在釋放同一個信號量前發布自己的結果。

關閉版本管理器會取消正在進行的探索。已取得信號量的操作仍可正常提交並釋放信號量。排隊中的操作取得信號量後會立即釋放並擲出 `ObjectDisposedException`，不讀取更新目錄，也不取得寫入租約。管理器關閉後已停止發布結果，這時要求取得操作的最終快照，也會收到 `ObjectDisposedException`。

重新載入時，若來源路徑、目前啟用的版本、已接受的登錄修訂版號、摘要或手動固定狀態有任何變更，版本管理器會清除先前的更新清單、已驗證的候選套件與更新提示，並取消仍在使用舊設定的檢查。安裝會回傳 `PackageUnavailable`，直到重新檢查並取得指定套件。

若這五項都未改變，且檢查在讀取已安裝版本清單期間完成，重新載入的呼叫端仍會看到當時的 `Checking`。後續安裝可直接使用已完成的檢查結果與最新的已安裝版本清單。

`Checking` 只出現在回傳給呼叫端的快照。取代進行中的檢查後，若呼叫端取消新檢查，仍會保留上次完成的來源結果及最新的已安裝版本清單。即使上次自動檢查未發現更新、沒有發布清單，來源仍為 `Connected`。`SupersedeRunningCheck` 先遞增世代，再取消進行中的檢查。在取消回呼內完成的檢查仍可能回傳 `Checking`。非同步完成的檢查會看到取消後的狀態。

在四種情況下，`DeleteAsync` 會回傳第二次讀取的版本清單，並保留原本的快取。這四種情況包括政策禁止刪除、尚未確認失去回復版本的風險、無法解除備援版本的保護，以及無法儲存待刪除狀態。下次檢查仍使用第一次讀取的版本清單。

Registry commit 順序為：擁有 generation → 精確 writer → durable reload → 完整 snapshot 比對 → pin 與 fence 檢查 → registry reload 並比對精確 revision／digest → 再次 anti-rollback → candidate readmission → 完整 catalog、package、candidate 比對 → 最後 fence → conditional save → publication。Revision／digest 相同且 source／pin 不變時，保留原 durable 物件並零 save；manual commit 保留獨立的 fence-before-reload 順序。

系統以 `CancellationTokenSource` 實例辨識目前的檢查。過時的檢查即使完成，也無法發布結果或用掉本次工作階段的提示機會。呼叫端取消時，只會結束自己仍持有的檢查。若讀取在呼叫端取消後才失敗，系統會視為已取消，並保留上一次的結果。

自動檢查會找出標示為 `Notify` 的最新版本。如果它比目前啟用的版本新，系統就會驗證套件。每個工作階段最多顯示一次更新提示。無論使用指定來源或 Registry，只要驗證通過的版本與 `FailedActivationVersion` 相同，`ShouldPromptForUpdate` 就會維持 `false`，後續符合條件的更新仍可觸發提示。手動檢查會顯示完整清單，方便使用者找出啟用失敗的版本並進行修復。

Replica 機制保留 1–8 個 port 與固定 45 秒預設值：最高有效 revision 勝出；registry ID 或最高 revision 的 digest 衝突即拒絕；相同 publication 選第一個 replica；全部失敗時回傳 primary issue，observation 從 1 起算。Timeout 放棄等待該次 read，在其完成前不啟動另一個 read，觀察最終失敗並退役；caller cancellation 不取消底層 port read。

### Source-to-Core 測試對照

以下凍結測試位於 `tests/NvtFwCombiner.Application.Tests/VersionManagement/`。Core 案例位於 `tests/Nvt.Core.Tests/Launcher/Integration/`，兩個既有 active-recovery 案例則位於 `Launcher/Coordination/`。每格列出所有對應方法，分組只為壓縮表格；experience 對照涵蓋全部 **90 個**已移植方法。

| 凍結檔案、行號與案例 | Core class 與 method |
| --- | --- |
| `VersionManagementExperienceRegistryTests.cs`: `11 RegistryAutomaticAllManualReadmitsAuthorityAndAdvancesOnlyExistingCompatibleState`; `62 RegistryAutomaticMixedCatalogVerifiesAndPublishesOnlyNewestNotifyRow`; `114 RegistryAutomaticAllManualWithNullSourceDoesNotSaveRegistryState` | `VersionManagementExperienceRegistryTests.RegistryAutomaticAllManualReadmitsAuthorityAndAdvancesOnlyExistingCompatibleState`<br>`VersionManagementExperienceRegistryTests.RegistryAutomaticMixedCatalogVerifiesAndPublishesOnlyNewestNotifyRow`<br>`VersionManagementExperienceRegistryTests.RegistryAutomaticAllManualWithNullSourceDoesNotSaveRegistryState` |
| `VersionManagementExperienceRegistryTests.cs`: `162 RegistryAutomaticAllManualIncompatibleCouplingDoesNotSave`; `206 AllManualAuthoritySaveRequiresSourceExistingRegistryNonPinAndMatchingRoot`; `237 RegistryPolicyCorrectionDuringReadmissionRejectsWithoutStateMutation` | `VersionManagementExperienceRegistryTests.RegistryAutomaticAllManualIncompatibleCouplingDoesNotSave`<br>`VersionManagementExperienceRegistryTests.AllManualAuthoritySaveRequiresSourceExistingRegistryNonPinAndMatchingRoot`<br>`VersionManagementExperienceRegistryTests.RegistryPolicyCorrectionDuringReadmissionRejectsWithoutStateMutation` |
| `VersionManagementExperienceRegistryTests.cs`: `277 RegistryUsesLatestThenAvailableAndNeverProbesDeprecated`; `321 AllRegistryCandidatesFailWithoutDurableMutation`; `357 RegistryAntiRollbackRejectsStaleOrConflictingAuthorityWithoutMutation` | `VersionManagementExperienceRegistryTests.RegistryUsesLatestThenAvailableAndNeverProbesDeprecated`<br>`VersionManagementExperienceRegistryTests.AllRegistryCandidatesFailWithoutDurableMutation`<br>`VersionManagementExperienceRegistryTests.RegistryAntiRollbackRejectsStaleOrConflictingAuthorityWithoutMutation` |
| `VersionManagementExperienceRegistryTests.cs`: `398 MissingPrimaryAndStaleBackupFailAntiRollbackWithReplicaHealth`; `470 HigherRevisionRouteHotfixCommitsChangedRegistryAuthority`; `512 ManualSourceIsDurablyPinnedUntilExplicitResume` | `VersionManagementExperienceRegistryTests.MissingPrimaryAndStaleBackupFailAntiRollbackWithReplicaHealth`<br>`VersionManagementExperienceRegistryTests.HigherRevisionRouteHotfixCommitsChangedRegistryAuthority`<br>`VersionManagementExperienceRegistryTests.ManualSourceIsDurablyPinnedUntilExplicitResume` |
| `VersionManagementExperienceRegistryTests.cs`: `562 FailedResumePreservesManualPinAndSource`; `600 SameRevisionAndDigestAreIdempotentWithoutAStateRewrite`; `635 DeprecatedPriorSourceIsRetainedButNeverContactedWhenCandidatesFail` | `VersionManagementExperienceRegistryTests.FailedResumePreservesManualPinAndSource`<br>`VersionManagementExperienceRegistryTests.SameRevisionAndDigestAreIdempotentWithoutAStateRewrite`<br>`VersionManagementExperienceRegistryTests.DeprecatedPriorSourceIsRetainedButNeverContactedWhenCandidatesFail` |
| `VersionManagementExperienceRegistryTests.cs`: `675 StateSaveFailureAfterReadmissionLeavesDurableAuthorityUnchanged`; `704 NonNewestCatalogChangeDuringLeaseReadmissionRejectsCommit`; `737 PendingLauncherMutationFenceBlocksRegistryCommitEvenWhenLeaseIsFree` | `VersionManagementExperienceRegistryTests.StateSaveFailureAfterReadmissionLeavesDurableAuthorityUnchanged`<br>`VersionManagementExperienceRegistryTests.NonNewestCatalogChangeDuringLeaseReadmissionRejectsCommit`<br>`VersionManagementExperienceRegistryTests.PendingLauncherMutationFenceBlocksRegistryCommitEvenWhenLeaseIsFree` |
| `VersionManagementExperienceRegistryTests.cs`: `767 RegistryChangingDuringCommitIsRejectedWithoutStateMutation`; `801 RegistryReadFailureIsTypedAndPreservesPriorSource`; `832 BusyWriterLeaseAfterCandidateAdmissionCausesZeroMutation` | `VersionManagementExperienceRegistryTests.RegistryChangingDuringCommitIsRejectedWithoutStateMutation`<br>`VersionManagementExperienceRegistryTests.RegistryReadFailureIsTypedAndPreservesPriorSource`<br>`VersionManagementExperienceRegistryTests.BusyWriterLeaseAfterCandidateAdmissionCausesZeroMutation` |
| `VersionManagementExperienceRegistryTests.cs`: `863 DurableStateChangeDuringReadmissionCausesZeroMutation`; `896 DurableRegistryAuthorityChangeDuringReadmissionCausesZeroMutation` | `VersionManagementExperienceRegistryTests.DurableStateChangeDuringReadmissionCausesZeroMutation`<br>`VersionManagementExperienceRegistryTests.DurableRegistryAuthorityChangeDuringReadmissionCausesZeroMutation` |
| `VersionManagementExperienceRegistrySelfTestTests.cs`: `11 EnvironmentSelfTestVerifiesManualOnlyV2NewestPackage`; `41 EnvironmentSelfTestIsReadOnlyOrderedAndSkipsDeprecated`; `94 EnvironmentSelfTestRechecksAuthorityAfterConcurrentCheckCommit` | `VersionManagementExperienceRegistrySelfTestTests.EnvironmentSelfTestVerifiesManualOnlyV2NewestPackage`<br>`VersionManagementExperienceRegistrySelfTestTests.EnvironmentSelfTestIsReadOnlyOrderedAndSkipsDeprecated`<br>`VersionManagementExperienceRegistrySelfTestTests.EnvironmentSelfTestRechecksAuthorityAfterConcurrentCheckCommit` |
| `VersionManagementExperienceRegistrySelfTestTests.cs`: `140 EnvironmentSelfTestStateUnavailableBeforeInspectionFailsWithoutVerification`; `171 EnvironmentSelfTestStateUnavailableAfterInspectionDiscardsAttempts`; `207 EnvironmentSelfTestReusesNewestPackageAdmission` | `VersionManagementExperienceRegistrySelfTestTests.EnvironmentSelfTestStateUnavailableBeforeInspectionFailsWithoutVerification`<br>`VersionManagementExperienceRegistrySelfTestTests.EnvironmentSelfTestStateUnavailableAfterInspectionDiscardsAttempts`<br>`VersionManagementExperienceRegistrySelfTestTests.EnvironmentSelfTestReusesNewestPackageAdmission` |
| `VersionManagementExperienceRegistrySelfTestTests.cs`: `245 EnvironmentSelfTestAcceptsMaximumCatalogWithoutHistoricalPackageScan`; `286 EnvironmentSelfTestRejectsCatalogAssertionMismatchBeforePackageVerification`; `326 EnvironmentSelfTestAndCheckShareCandidateMismatchRejection` | `VersionManagementExperienceRegistrySelfTestTests.EnvironmentSelfTestAcceptsMaximumCatalogWithoutHistoricalPackageScan`<br>`VersionManagementExperienceRegistrySelfTestTests.EnvironmentSelfTestRejectsCatalogAssertionMismatchBeforePackageVerification`<br>`VersionManagementExperienceRegistrySelfTestTests.EnvironmentSelfTestAndCheckShareCandidateMismatchRejection` |
| `VersionManagementExperienceRegistrySelfTestTests.cs`: `369 EnvironmentSelfTestMidReadCancellationPerformsZeroMutation`; `403 EnvironmentSelfTestCancellationIsPropagatedWithoutMutation`; `435 RegistryCheckCallerCancellationAllowsCleanRetry` | `VersionManagementExperienceRegistrySelfTestTests.EnvironmentSelfTestMidReadCancellationPerformsZeroMutation`<br>`VersionManagementExperienceRegistrySelfTestTests.EnvironmentSelfTestCancellationIsPropagatedWithoutMutation`<br>`VersionManagementExperienceRegistrySelfTestTests.RegistryCheckCallerCancellationAllowsCleanRetry` |
| `VersionManagementExperienceRegistrySelfTestTests.cs`: `477 DirectSourceCheckCallerCancellationAllowsCleanRetry`; `513 EnvironmentSelfTestWithoutInjectedRegistryIsTypedNotConfigured`; `539 AutomaticRegistryStateWithoutInjectedLocatorFailsClosedWithoutSourceContact` | `VersionManagementExperienceRegistrySelfTestTests.DirectSourceCheckCallerCancellationAllowsCleanRetry`<br>`VersionManagementExperienceRegistrySelfTestTests.EnvironmentSelfTestWithoutInjectedRegistryIsTypedNotConfigured`<br>`VersionManagementExperienceRegistrySelfTestTests.AutomaticRegistryStateWithoutInjectedLocatorFailsClosedWithoutSourceContact` |
| `VersionManagementExperienceRegistrySelfTestTests.cs`: `582 ManualPinWithoutInjectedLocatorChecksOnlyItsCommittedSource` | `VersionManagementExperienceRegistrySelfTestTests.ManualPinWithoutInjectedLocatorChecksOnlyItsCommittedSource` |
| `VersionManagementExperienceVerificationBoundaryTests.cs`: `11 FailedVerificationWithCandidateNeverPublishesVerifiedCandidate`; `42 VerifiedCandidateMustMatchExactCatalogAdmission`; `69 MismatchedVerifiedVersionNeverPrompts` | `VersionManagementExperienceVerificationBoundaryTests.FailedVerificationWithCandidateNeverPublishesVerifiedCandidate`<br>`VersionManagementExperienceVerificationBoundaryTests.VerifiedCandidateMustMatchExactCatalogAdmission`<br>`VersionManagementExperienceVerificationBoundaryTests.MismatchedVerifiedVersionNeverPrompts` |
| `VersionManagementExperienceInstallResultBoundaryTests.cs`: `11 InconsistentFailedInstallResultNeverCommitsAdmission`; `51 MalformedSuccessfulInstallResultsFailClosed`; `86 InconsistentInstallResultRetainsRecoverablePreparedJournal` | `VersionManagementExperienceInstallResultBoundaryTests.InconsistentFailedInstallResultNeverCommitsAdmission`<br>`VersionManagementExperienceInstallResultBoundaryTests.MalformedSuccessfulInstallResultsFailClosed`<br>`VersionManagementExperienceInstallResultBoundaryTests.InconsistentInstallResultRetainsRecoverablePreparedJournal` |
| `VersionManagementExperienceInstallResultBoundaryTests.cs`: `129 FailedInstallCannotProceedToActivation` | `VersionManagementExperienceInstallResultBoundaryTests.FailedInstallCannotProceedToActivation` |
| `VersionManagementExperienceTests.ReadOnlyInitialization.cs`: `12 ReadOnlyInitializationPreservesPendingMutationWithoutLeaseSaveOrDelete` | `VersionManagementExperienceTests.ReadOnlyInitializationPreservesPendingMutationWithoutLeaseSaveOrDelete` |
| `VersionManagementExperienceTests.cs`: `11 SuccessfulFourthInstallPersistsRetentionReviewUntilAcknowledged`; `48 RetentionAcknowledgementSaveFailurePreservesReminder`; `74 LastKnownGoodDeleteRequiresSeparateConfirmedRequest` | `VersionManagementExperienceTests.SuccessfulFourthInstallPersistsRetentionReviewUntilAcknowledged`<br>`VersionManagementExperienceTests.RetentionAcknowledgementSaveFailurePreservesReminder`<br>`VersionManagementExperienceTests.LastKnownGoodDeleteRequiresSeparateConfirmedRequest` |
| `VersionManagementExperienceTests.cs`: `115 PermissionDeniedSourcePublishesTypedVisibleStatus`; `149 SourceIssuesMapToStableVisibleStatus`; `174 UnverifiedNewerPackagePublishesInvalidStatus` | `VersionManagementExperienceTests.PermissionDeniedSourcePublishesTypedVisibleStatus`<br>`VersionManagementExperienceTests.SourceIssuesMapToStableVisibleStatus`<br>`VersionManagementExperienceTests.UnverifiedNewerPackagePublishesInvalidStatus` |
| `VersionManagementExperienceTests.cs`: `198 AutomaticAllManualCatalogSkipsPackageAndPublishesExactConnectedSnapshot`; `222 AutomaticMixedCatalogVerifiesAndExposesOnlyNewestNotifyRow`; `248 ExplicitMixedCatalogExposesAllRowsAndSelectsNewestRegardlessOfPolicy` | `VersionManagementExperienceTests.AutomaticAllManualCatalogSkipsPackageAndPublishesExactConnectedSnapshot`<br>`VersionManagementExperienceTests.AutomaticMixedCatalogVerifiesAndExposesOnlyNewestNotifyRow`<br>`VersionManagementExperienceTests.ExplicitMixedCatalogExposesAllRowsAndSelectsNewestRegardlessOfPolicy` |
| `VersionManagementExperienceTests.cs`: `272 InstallUsesCheckedV2SnapshotWithoutCatalogReread`; `301 MissingConfiguredSourceSkipsCatalogRead`; `331 RepositoryDeleteFailurePreservesInstalledState` | `VersionManagementExperienceTests.InstallUsesCheckedV2SnapshotWithoutCatalogReread`<br>`VersionManagementExperienceTests.MissingConfiguredSourceSkipsCatalogRead`<br>`VersionManagementExperienceTests.RepositoryDeleteFailurePreservesInstalledState` |
| `VersionManagementExperienceTests.cs`: `357 DisposeIsIdempotentAndRejectsLaterUse`; `379 CommittingNewSourceSupersedesInFlightOldSourceCheck`; `411 CommitSourceSaveFailurePreservesCommittedSourceAndSkipsCatalog` | `VersionManagementExperienceTests.DisposeIsIdempotentAndRejectsLaterUse`<br>`VersionManagementExperienceTests.CommittingNewSourceSupersedesInFlightOldSourceCheck`<br>`VersionManagementExperienceTests.CommitSourceSaveFailurePreservesCommittedSourceAndSkipsCatalog` |
| `VersionManagementExperienceTests.cs`: `449 MutationInterruptingRefreshRestoresPriorSourceStatus` | `VersionManagementExperienceTests.MutationInterruptingRefreshRestoresPriorSourceStatus` |
| `VersionManagementExperienceTests.Transaction.cs`: `9 InstallCommitSaveFailureConvergesFromDurableJournalAfterRestart`; `58 RecoveredFourthHealthyInstallPersistsRetentionReview`; `103 DeleteCommitSaveFailureConvergesFromDurableJournalAfterRestart` | `VersionManagementExperienceTests.InstallCommitSaveFailureConvergesFromDurableJournalAfterRestart`<br>`VersionManagementExperienceTests.RecoveredFourthHealthyInstallPersistsRetentionReview`<br>`VersionManagementExperienceTests.DeleteCommitSaveFailureConvergesFromDurableJournalAfterRestart` |
| `VersionManagementExperienceTests.Transaction.cs`: `147 UnadmittedDirectoryDeleteReturnsRecoveryBlockWithoutCrashing`; `173 ValidSelfAdmissionWithoutPendingInstallRemainsUnadmitted`; `200 InstallPrepareSaveFailureStartsNoRepositoryMutation` | `VersionManagementExperienceTests.UnadmittedDirectoryDeleteReturnsRecoveryBlockWithoutCrashing`<br>`VersionManagementExperienceTests.ValidSelfAdmissionWithoutPendingInstallRemainsUnadmitted`<br>`VersionManagementExperienceTests.InstallPrepareSaveFailureStartsNoRepositoryMutation` |
| `VersionManagementExperienceTests.Transaction.cs`: `227 SourceChangedAfterConfirmationReturnsPackageUnavailableWithoutMutation`; `261 CurrentCatalogWithoutRequestedVersionReturnsPackageUnavailableWithoutMutation`; `292 ExactAlreadyAdmittedInstallReturnsSuccessWithoutMutation` | `VersionManagementExperienceTests.SourceChangedAfterConfirmationReturnsPackageUnavailableWithoutMutation`<br>`VersionManagementExperienceTests.CurrentCatalogWithoutRequestedVersionReturnsPackageUnavailableWithoutMutation`<br>`VersionManagementExperienceTests.ExactAlreadyAdmittedInstallReturnsSuccessWithoutMutation` |
| `VersionManagementExperienceTests.Transaction.cs`: `327 ConflictingAlreadyAdmittedInstallReturnsIdentityConflictWithoutMutation`; `355 PreparedInstallWithoutPayloadClearsOnRestart`; `384 FailedInstallClearSaveFailureConvergesAfterRestart` | `VersionManagementExperienceTests.ConflictingAlreadyAdmittedInstallReturnsIdentityConflictWithoutMutation`<br>`VersionManagementExperienceTests.PreparedInstallWithoutPayloadClearsOnRestart`<br>`VersionManagementExperienceTests.FailedInstallClearSaveFailureConvergesAfterRestart` |
| `VersionManagementExperienceTests.Transaction.cs`: `428 InstallRecoveryCommitSaveFailureRemainsJournaledUntilNextRestart`; `467 InstallRecoveryIdentityMismatchStaysBlocked`; `500 DeletePrepareSaveFailureStartsNoRepositoryMutation` | `VersionManagementExperienceTests.InstallRecoveryCommitSaveFailureRemainsJournaledUntilNextRestart`<br>`VersionManagementExperienceTests.InstallRecoveryIdentityMismatchStaysBlocked`<br>`VersionManagementExperienceTests.DeletePrepareSaveFailureStartsNoRepositoryMutation` |
| `VersionManagementExperienceTests.Transaction.cs`: `527 InitialJournaledDeleteCommitsWhenTargetAlreadyDisappeared`; `560 AlreadyAbsentDeleteCommitSaveFailureConvergesOnRestart` | `VersionManagementExperienceTests.InitialJournaledDeleteCommitsWhenTargetAlreadyDisappeared`<br>`VersionManagementExperienceTests.AlreadyAbsentDeleteCommitSaveFailureConvergesOnRestart` |
| `VersionManagementExperienceTransactionSafetyTests.cs`: `11 PendingActivationInstallReturnsTypedFailureWithoutMutation`; `52 PendingActivationDeleteReturnsTypedFailureWithoutMutation`; `95 UnrelatedInstallRecoveryPreservesFailedActivationVersion` | `VersionManagementExperienceTransactionSafetyTests.PendingActivationInstallReturnsTypedFailureWithoutMutation`<br>`VersionManagementExperienceTransactionSafetyTests.PendingActivationDeleteReturnsTypedFailureWithoutMutation`<br>`VersionManagementExperienceTransactionSafetyTests.UnrelatedInstallRecoveryPreservesFailedActivationVersion` |
| `VersionManagementExperienceTransactionSafetyTests.cs`: `143 SuccessfulUnrelatedInstallPreservesFailedActivationVersion`; `178 DeleteThenReinstallFailedVersionLeavesQuarantineCleared`; `219 SuccessfulDeleteAtHealthyThresholdClearsRetentionReview` | `VersionManagementExperienceTransactionSafetyTests.SuccessfulUnrelatedInstallPreservesFailedActivationVersion`<br>`VersionManagementExperienceTransactionSafetyTests.DeleteThenReinstallFailedVersionLeavesQuarantineCleared`<br>`VersionManagementExperienceTransactionSafetyTests.SuccessfulDeleteAtHealthyThresholdClearsRetentionReview` |
| `VersionManagementExperienceTransactionSafetyTests.cs`: `256 RecoveredDeleteAtHealthyThresholdClearsRetentionReview` | `VersionManagementExperienceTransactionSafetyTests.RecoveredDeleteAtHealthyThresholdClearsRetentionReview` |
| `VersionManagementExperienceConcurrencyTests.cs`: `12 SameManagedRootSharingStateSerializesInstallsAndReloadsBeforeSecondCommit`; `71 DifferentManagedRootSharingStateFailsClosedForSameOrDifferentRunningVersion`; `121 ExistingAdmissionRequiresExactHealthyPayloadBeforeAlreadyInstalled` | `VersionManagementExperienceConcurrencyTests.SameManagedRootSharingStateSerializesInstallsAndReloadsBeforeSecondCommit`<br>`VersionManagementExperienceConcurrencyTests.DifferentManagedRootSharingStateFailsClosedForSameOrDifferentRunningVersion`<br>`VersionManagementExperienceConcurrencyTests.ExistingAdmissionRequiresExactHealthyPayloadBeforeAlreadyInstalled` |
| `ReplicatedUpdateSourceRegistryTests.cs`: `10 HighestValidRevisionWins`; `26 NewerPrimaryWinsOverOlderBackup`; `48 OneInvalidReplicaFallsBackToOtherValidReplica` | `ReplicatedUpdateSourceRegistryTests.HighestValidRevisionWins`<br>`ReplicatedUpdateSourceRegistryTests.NewerPrimaryWinsOverOlderBackup`<br>`ReplicatedUpdateSourceRegistryTests.OneInvalidReplicaFallsBackToOtherValidReplica` |
| `ReplicatedUpdateSourceRegistryTests.cs`: `283 NoValidReplicaReturnsPrimaryFailure`; `325 SameRevisionAndDigestSelectPrimary`; `340 SameRevisionDifferentDigestFailsClosed` | `ReplicatedUpdateSourceRegistryTests.NoValidReplicaReturnsPrimaryFailure`<br>`ReplicatedUpdateSourceRegistryTests.SameRevisionAndDigestSelectPrimary`<br>`ReplicatedUpdateSourceRegistryTests.SameRevisionDifferentDigestFailsClosed` |
| `ReplicatedUpdateSourceRegistryTests.cs`: `357 ForeignRegistryAuthorityCannotEnterTheRuntimeModel` | `ReplicatedUpdateSourceRegistryTests.ForeignRegistryAuthorityCannotEnterTheRuntimeModel` |
| `ReplicatedUpdateSourceRegistryTests.cs`: `66 TimedOutPrimaryAllowsValidBackup`; `95 RepeatedTimeoutsKeepOnePhysicalReadPerReplica`; `148 SingleReplicaRepeatedTimeoutsKeepOnePhysicalRead` | `ReplicaReadLifecycleTests.TimedOutPrimaryAllowsValidBackup`<br>`ReplicaReadLifecycleTests.RepeatedTimeoutsKeepOnePhysicalReadPerReplica`<br>`ReplicaReadLifecycleTests.SingleReplicaRepeatedTimeoutsKeepOnePhysicalRead` |
| `ReplicatedUpdateSourceRegistryTests.cs`: `177 ConcurrentTimeoutsKeepOnePhysicalReadPerReplica`; `231 CompletedAbandonedReadAllowsOneFreshPhysicalRead`; `304 CallerCancellationPropagatesWhileReplicaIsSynchronouslyBlocked` | `ReplicaReadLifecycleTests.ConcurrentTimeoutsKeepOnePhysicalReadPerReplica`<br>`ReplicaReadLifecycleTests.CompletedAbandonedReadAllowsOneFreshPhysicalRead`<br>`ReplicaReadLifecycleTests.CallerCancellationPropagatesWhileReplicaIsSynchronouslyBlocked` |
| `LauncherBootstrapCoordinatorTests.ActiveRecoveryMatrix.cs`: `51 ActiveLauncherRecoveryPowerCutPreservesBothJournals`; `82 NonActiveCrossJournalCombinationsRemainFailClosed` | `LauncherBootstrapCoordinatorTests.ActiveLauncherRecoveryPowerCutPreservesBothJournals`<br>`LauncherBootstrapCoordinatorTests.NonActiveCrossJournalCombinationsRemainFailClosed` （既有案例；注入 save failure 不是實體 power-cut 證據） |

Core 新增測試以方法計數，以下數量不含 theory row。Replica class 也包含上表已對應的凍結案例。

| 固定的行為 | Core class 與方法數 |
| --- | --- |
| 發布與例外保留 | 共 9 個方法。`VersionManagementExperiencePublicationTests.StoppedDeleteReturnsSecondInventoryWithoutPublishingIt` 涵蓋上述四種結果。 |
| 啟用版本改變後安裝 | `VersionManagementExperienceTests.ActiveVersionChangeAtSameSourceRejectsPreviouslyCheckedPackage` 驗證不寫入異動日誌，也不呼叫儲存庫安裝。 |
| 同一來源的登錄狀態變更 | `VersionManagementExperienceSupersededCatalogTests` 的兩個方法涵蓋檢查完成後接受較新的登錄修訂版，以及驗證期間解除手動固定的情況。 |
| 先取消再還原狀態 | `VersionManagementExperienceTests.SupersessionCancelsInlineCheckBeforeRestoringSourceStatus` 涵蓋在回呼內完成的情況。`MutationInterruptingRefreshRestoresPriorSourceStatus` 涵蓋非同步完成的情況，包含自動檢查未發現更新。`CancellingReplacementCheckRestoresLastCompletedObservation` 涵蓋兩次檢查重疊的情況。 |
| 回復舊版後的自動更新提示 | `VersionManagementExperienceVerificationBoundaryTests.FailedActivationLeavesAutomaticPromptForNextRelease` 涵蓋指定來源與 Registry。 |
| 完整 readmission、fence 與 consumer 上限 | `VersionManagementExperienceAdmissionTests`：8 |
| Generation 所有權、Dispose 與取消 | `VersionManagementExperienceGenerationTests`：6 |
| 必要 port | `VersionManagementExperienceConstructionTests`：1 |
| 首次安裝 selection、漂移、lock 與 Setup 組合 | `VersionManagementExperienceFreshInstallationTests`：22；`VersionManagementExperienceFreshInstallationCompositionTests`：1 |
| Replica 仲裁與生命週期 | `ReplicatedUpdateSourceRegistryTests`：15（新增 8）；`ReplicaReadLifecycleTests`：11（新增 5） |
| Scoped source transaction 與 callback 失敗 | `ManagedMutationCoordinatorSourceTransactionTests`：兩個 source-transaction 檔案合計 22 |
| 合約上限、不可變集合、discovery 與 layout | `AdmissionBoundaryTests`：18；`CatalogContractTests`：8；`RegistryContractTests`：12；`EnvironmentSelfTestContractTests`：10；`DiscoveryAndLayoutTests`：6 |

### 與凍結來源的核准差異

- 凍結來源由同一 experience 擁有完整 snapshot；Core 組合既有 coordinator cache，因此 release projection 僅採用同一操作已觀察的 snapshot，以保留例外並避免接管無關狀態。由 `VersionManagementExperiencePublicationTests` 全部九個方法固定，包括 `ReloadFailureAfterInitializationPreservesOriginalExceptionAndReleasesGate` 與 `BusyOperationAfterRegistrySaveFailureKeepsUnavailableState`。
- 凍結來源公開 discovery session、self-test 建構式及 catalog search；Core 將 `VersionDiscoverySession` 與兩個 self-test 建構式保持 internal，以縮小 adapter API。owner 2026-12-15 決定（Q269）：`UpdateCatalogSnapshot.FindNewestNewerThan`、`FindNewestNotifyNewerThan`，以及 `VersionManagerState.CreateDurableSnapshotToken` 與其 `DurableSnapshotToken.Matches`，在下一版 Core 公開，使用端不必保留自己的搜尋與狀態比對副本。行為由 `DiscoveryAndLayoutTests`、`EnvironmentSelfTestContractTests`、`CatalogContractTests.SearchPreservesStrictNewnessAndNotificationPolicy` 固定；visibility 記錄於 API 清單，沒有專用 visibility 測試。
- 凍結的 internal catalog／registry 建構假設 NFC 已驗證；Core 提供 public static `Create` factory，套用明確上限、descriptor `RegistryId`、null-entry 拒絕與精確絕對路徑正規化檢查。Catalog 擁有排序後的唯讀 rows，registry rows 複製為唯讀 view，讓外部 adapter 准入具有機械檢查與不可變性。由 `AdmissionBoundaryTests`、`CatalogContractTests.CatalogOwnsRowsAndOrdersNewestFirst`，以及 `RegistryContractTests.SnapshotRejectsInconsistentFacts`、`EntryRejectsNoncanonicalAndDirectoryPaths`、`PublishedCollectionsOwnReadOnlyCopies` 固定。
- 凍結來源儲存 `VersionEnvironmentSelfTestAttempt.IsVerified` 與 registry-entry `SourceRoot`；Core 從 authoritative field 計算，避免重複事實，仍保留凍結 consistency 檢查。由 `EnvironmentSelfTestContractTests.VerifiedAttemptPreservesValues`、`InconsistentAttemptsAreRejected` 與 `RegistryContractTests.EntryPreservesAdmittedPathsAndRole` 固定。
- 凍結的 `UpdateSourceRegistryLoadResult.Replicas` 保留 caller list；Core 在建構與 `init` 時擁有防禦性唯讀副本。因此兩個 record 即使傳入同一個非 null list，也可能因集合 wrapper 不同而不相等。所有權由 `RegistryContractTests.PublishedCollectionsOwnReadOnlyCopies` 固定；equality 影響**沒有專用測試（not covered）**。
- 凍結的 replica read／abandoned 欄位改為單一 nullable lifecycle；Core scoped transaction 讓逸出 scope 或晚到 writer 不再有 authority，仍沿用原 gate 與 writer。這些狀態所有權調整由 `ReplicaReadLifecycleTests.CompletedAbandonedReadAllowsOneFreshPhysicalRead`、`ManagedMutationCoordinatorSourceTransactionTests.CompletedTransactionInvalidatesEscapedScope`、`ClosedScopeRejectsLateWriterWithoutRevival` 固定。

### 已知缺口與待補證據

- 未變更的 `Transport/LauncherBootstrapRuntime.ReportNestedReadyAsync` 只檢查 `IsAcquired`，沒有 `HoldsStatePath(statePath)`；取得 receipt 本身不能證明精確且存活的 writer custody。精確 writer 強化需後續 pull request。`SetHandleInformation` 重複宣告仍位於 `Transport/BootstrapStartupProtocol.cs`（兩處）、`Transport/ManagedProcessLifetimeLease.cs`、`Processes/WindowsContainedProcessStarter.cs`，另案整併。
- 全部 **160 個 recovery-executor rows** 使用精確 before／after hook，不再有實作上的 skip。2026-11-29 已有的 154 列與 10 個 setup-materializer rows 當日在可存取 native custody 的 Windows host 通過（[紀錄](Launcher-hard-stop-evidence.md)）。之後新增的 6 列不在那份紀錄裡。Native execution、真實 repository 的 experience 組合、NFC adoption 與 Bootstrap wiring 仍待完成；合成 port 不證明這些結果。
- 僅觀察、未變更：replica result `(null, None)` 沒有 snapshot，但 `Issue == None`；`Dispose()` 不等待執行中的 transaction；managed layout 回傳的 root 沒有尾端 separator。
- 首次安裝 query 直接呼叫 registry port，與 Check／self-test 的 descriptor／limit readmission 不同。現有測試未證明此路徑會拒絕不符 consumer registry descriptor／entry limit 的值；本次不修改 predicate。
- 以下公開 API 形狀維持現狀，只在此記錄、不更動：`FileSystemManagedFirstInstallationRootMaterializer.MaterializeAsync` 接受公開的 `IManagedDistributionPayloadCapture`，實際卻要求 Core 內部的 `IManagedDistributionPayloadContent`，root 與 state-path 檢查通過後，Core 之外建立的 capture 會回傳 `SourceChanged`；`IManagedFirstInstallationRootMaterializer.MaterializeAsync` 帶 `progress` 的預設多載呼叫不帶 `progress` 的多載，會丟掉進度，要回報進度的實作自行覆寫；`IVersionManagementExperience.InitializeAsync(CancellationToken, bool isReadOnly = false)` 把 token 放在選用旗標之前，與凍結的 NFC 形狀相同；日後加 token 在最後的多載需另做相容性檢查，因為以具名引數傳兩個參數的呼叫會變得有歧義，而新的 interface 成員只有帶預設實作時才與既有實作者相容。

### 失敗矩陣

以下名稱是靜態 coverage 證據，不是執行結果。

| 失敗邊界 | 固定該邊界的測試 |
| --- | --- |
| Replica 同步 throw、fault 與 adapter cancellation | `ReplicaReadLifecycleTests.AdapterFailuresAreUnavailable` |
| Replica timeout、晚到完成／fault、共用 caller 與 caller cancellation | `ReplicaReadLifecycleTests.RepeatedTimeoutsKeepOnePhysicalReadPerReplica`、`CompletedAbandonedReadAllowsOneFreshPhysicalRead`、`LateAbandonedFailureIsRetired`、`ConcurrentTimeoutsKeepOnePhysicalReadPerReplica`、`CallerCancellationDoesNotCancelSharedRead` |
| Readmission 期間每個 durable field 與巢狀 journal 改變 | `VersionManagementExperienceAdmissionTests.EveryDurableFieldDriftRejectsRegistryReadmission`、`EveryJournalFieldDriftRejectsRegistryReadmission`；`ManagedMutationCoordinatorSourceTransactionTests.CompleteDurableSnapshotDriftAbortsSave`、`CompleteJournalSnapshotDriftAbortsSave` |
| 每個 catalog field、row count、舊 row 的 notes 與 policy | `VersionManagementExperienceAdmissionTests.EveryCatalogFieldDriftRejectsRegistryReadmission`（17 rows） |
| 偽造 verification success／failure receipt | `VersionManagementExperienceVerificationBoundaryTests.FailedVerificationWithCandidateNeverPublishesVerifiedCandidate`、`VerifiedCandidateMustMatchExactCatalogAdmission`、`MismatchedVerifiedVersionNeverPrompts` |
| 偽造 install success／failure receipt | `VersionManagementExperienceInstallResultBoundaryTests.MalformedSuccessfulInstallResultsFailClosed`、`InconsistentFailedInstallResultNeverCommitsAdmission` |
| 錯誤路徑、已 Dispose 或任意 writer，含 readmission 中 Dispose | `VersionManagementExperienceAdmissionTests.ExperienceRejectsInvalidWriterBeforeDurableReadmission`；`ManagedMutationCoordinatorSourceTransactionTests.TransactionRejectsArbitraryForeignAndDisposedWriters`、`WriterDisposedDuringReadmissionCannotSave` |
| 兩次 fence 重查及其順序 | `VersionManagementExperienceAdmissionTests.EachFenceRecheckRejectsWithoutSaving`；`ManagedMutationCoordinatorSourceTransactionTests.RegistryTransactionPreservesReloadReadmissionFenceAndSaveOrder` |
| Save failure 與冪等 publication | `VersionManagementExperienceRegistryTests.StateSaveFailureAfterReadmissionLeavesDurableAuthorityUnchanged`、`SameRevisionAndDigestAreIdempotentWithoutAStateRewrite`；`ManagedMutationCoordinatorSourceTransactionTests.SourceSaveFailureLeavesPriorState` |
| Dispose、晚到 publication 與晚到 writer acquisition | `VersionManagementExperienceGenerationTests.DisposalRetiresCheckWithoutLatePublication`、`MutationDisposalAndCancellationPreserveTheirDurableBoundaries`；`ManagedMutationCoordinatorSourceTransactionTests.ClosedScopeRejectsLateWriterWithoutRevival` |
| 進入／等待 gate 前後、hook 後及 lease 後取消 | `ManagedMutationCoordinatorSourceTransactionTests.CancellationBeforeGateStartsNoTransaction`、`CancellationWhileWaitingForGateStartsNoWriter`、`CancellationAfterHookBeforeLeaseLeavesNoWriter`、`CancellationAfterLeaseReleasesWriterAndGate` |
| Supersession hook 或 transaction callback 拋錯 | `ManagedMutationCoordinatorSourceTransactionTests.SupersessionFailureReleasesGateBeforeWriterAcquisition`、`CallbackFailureReleasesWriterAndGateWithoutReplacingException` |
| Capture／observe publication hook 本身拋錯 | **not covered**；adapter／repository 例外保存測試未注入這兩個 hook |
| 首次安裝 registry／publication／entry 漂移 | `VersionManagementExperienceFreshInstallationTests.RegistryOrEntryDriftRejectsBeforeReinspection`；`VersionManagementExperienceFreshInstallationCompositionTests.FirstInstallationUsesRealCandidateSourceAndRejectsInterveningDrift` |
| 首次安裝 package identity 漂移、消失或不支援 launcher | `VersionManagementExperienceFreshInstallationTests.PackageIdentityDriftRejectsAfterReadmission`、`PackageDisappearanceOrUnsupportedLauncherRejectsCapturedCandidate` |
| 首次安裝 cancellation／Dispose 與 generation-lock 重入 | `VersionManagementExperienceFreshInstallationTests.PreCancellationPrecedesRegistryLoadAndConfiguration`、`DisposedExperienceRejectsBeforeOtherChecks`、`FreshQueryNeverWaitsForTheGenerationLock` |
| 首次安裝 consumer registry descriptor／entry-limit readmission | **not covered**；fresh query 採用前述直接呼叫 registry port 的路徑 |

### 待附加的證據

- 待補：實際測試與獨立審查的精確 source head、dependency receipt、完整 build input／resource closure。
- 待補：assembly／package identity、Release tag、SHA-256 與 rollback package hash。
- 待補：精確 command line，以及分開記錄的 passed、failed、skipped、not-run 數量，包含具能力 host 的 native 與實體 hard-stop 結果。
