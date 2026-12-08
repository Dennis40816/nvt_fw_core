# Roadmap

This file is the one place for Core's planned work. Status as of 2026-10-14.

The owner asked on 2026-10-07 for one roadmap per repository, with Core adoption tracked as progress: 「我認為需要重新整理各專案 Todo 規劃，也要把整合 core 納入進度，要不然很難做 hotfix」 ("I think we need to reorganize each project's to-do plan and include Core integration in the progress; otherwise hotfixes are hard to do.")

The roadmap has three lanes:

1. [Fix lane](#1-fix-lane): hotfixes on the latest release.
2. [Product features](#2-product-features): the 1.0.0 scope and the work after 1.0.0.
3. [Tool adoption](#3-tool-adoption): how far NFH, NFC and NFU use Core.

Every item names a target version, a status and a link. [components.md](docs/components.md) records where each module lives and where it came from. [CHANGELOG.md](CHANGELOG.md) records what each release shipped.

## Releases

Core follows the version rules that the owner set for every project on 2026-10-07: 「後續所有版號規則按目前所定」 ("all later version numbers follow the rules set now").

- The three tools are Core's users. Every `core-v*` release is a customer release, with a tag and a GitHub Release.
- Core follows SemVer. 1.x makes no breaking changes, so every public API is reviewed before 0.9.0.
- The owner's approval of a version pull request also approves its tag. The tag points to the commit that merges that pull request.
- A fix to a released version starts from its tag. See the [fix lane](#1-fix-lane).
- Internal group tags are optional for Core. They never get a Release. Their format follows the shared rule once the owner decides it.

| Version | Date | Content | Status |
| --- | --- | --- | --- |
| 0.1.0 | 2026-10-06 | First modules | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.1.0) |
| 0.2.0 | 2026-10-07 | Everything merged after 0.1.0 | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.2.0) |
| 0.3.0 | 2026-10-07 | Everything merged after 0.2.0, released early for NFC | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.3.0) |
| 0.4.0 | 2026-10-08 | RuntimeQuery exit confirmation and the startup-and-runtime phase for NFC, plus shared icon names | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.4.0) |
| 0.5.0 | 2026-10-08 | Toggle button roles and shared pill shapes | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.5.0) |
| 0.9.0 | 2026-10-11 | Feature freeze. Every public API is reviewed and listed. After it, only fixes. | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.9.0) |
| 0.9.1 | 2026-10-13 | Console interaction, accessibility and lifecycle for the first host adoption (NFH K2e). No breaking change. | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.9.1) |
| 0.9.2 | 2026-10-13 | Console font zoom for the first host adoption (NFH). No breaking change. | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.9.2) |
| 0.9.3 | 2026-10-14 | Console toolbar rework for the first host adoption (NFH): one level label that opens on hover, one visibility rule and four regions. Breaks three resource names and one breakpoint default. | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.9.3) |
| 0.9.4 | 2026-10-14 | The borderless `actionGhost.flat` role for selected controls, such as the NFU Settings tab list. A style addition only; no C# API changes. | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.9.4) |
| 0.9.5 | 2026-10-28 | Launcher steps L09 to L12 (entry, first install, recovery and version management), moved from NFC, so that NFC and NFH can pin them before 1.0.0, and the flatter LogConsole header (#251). The new public API stays in `PublicAPI.Unshipped.txt` and can still change in a later 0.9.x version. | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.9.5) |
| 0.9.6 | 2026-11-09 | Host readers (`KnownFolders`, `HostEnvironment`, `UiThread.RegisterCurrentDispatcher`) and `AtomicOutput.MoveAsync` for the NFH rewrite (#275), the interaction state layers and the contrast fixes of the theme. The new public API stays in `PublicAPI.Unshipped.txt` and can still change in a later 0.9.x version. | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.9.6) |
| 0.9.7 | 2026-11-27 | Theme, panel and icon additions for NFH 1.0.0: selection colors follow the application accent (#288), the opt-in `marked` selection (#287), `CollapsiblePanel.UseGhostHeader` (#286) and four icon names (#285). The new public API stays in `PublicAPI.Unshipped.txt` and can still change in a later 0.9.x version. | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.9.7) |
| 0.9.8 | 2026-11-28 | Theme additions for the NFH 1.0.0 layout work (#291): flat disclosure rows, side-rail items, a compact switch, plain flyout panels, text colors inside role button flyouts, and check box and radio button label colors under `FluentTheme`. | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.9.8) |
| 0.9.9 | 2026-11-29 | Adds the `Nvt.Core.TestSupport` package for NFU. `LatestSnapshotPersistenceCoordinator` keeps the newer snapshot when a cancel callback throws (#310). | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.9.9) |
| 0.9.10 | 2026-11-29 | Adds the opt-in `inlineInput` style for property panels (#303, #315). `LoadingScopeCoordinator.Begin` keeps no scope open when the show callback throws (#314). | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.9.10) |
| 0.9.11 | 2026-11-30 | The Log Console writes copied and exported times in the time zone of the system (#321). | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.9.11) |
| 0.9.12 | 2026-12-04 | Adds CSV, Launcher, input, file picker and export APIs for adoption. Button roles use tone states. Dialogs gain default buttons. Fixes Log Console navigation and raises the ComboBox drop-down height. | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-v0.9.12) |
| 1.0.0 | Target 2026-10-19, earliest 2026-10-17 | All three tools adopted and their screens confirmed by the owner. For NFC, the 1.3.x trunk counts. | Planned |
| Fonts 0.1.1 | 2026-10-10 | Independent font package. `core-fonts-v0.1.0` came first and `0.1.1` adds the Inter license. | [Released](https://github.com/Dennis40816/nvt_fw_core/releases/tag/core-fonts-v0.1.1) |

NFC meets the 1.0.0 condition when its 1.3.x trunk uses Core and the owner confirms its screens in a development build (owner decision 2026-10-07). Core 1.0.0 does not wait for an NFC customer release.

A tool does not need every version. It adopts with zero difference on 0.2.0, takes its new look on 0.9.0, and moves to 1.0.0 last.

## 1. Fix lane

A fix to a released version uses its own branch:

1. Create `hotfix/core-<version>` from the latest `core-v*` tag. For example, `hotfix/core-0.2.1` starts from `core-v0.2.0`.
2. Fix, review and release from that branch.
3. Merge the release back into `main`.

Feature and adoption work on `main` never blocks the fix lane.

| Item | Target | Status | Link |
| --- | --- | --- | --- |
| No open fix on a released version | — | — | — |
| Stable write tree uses one phase value; wrong-order calls fail with `InvalidOperationException` | 0.3.0 | Merged into `main` | [#94](https://github.com/Dennis40816/nvt_fw_core/pull/94), [#85](https://github.com/Dennis40816/nvt_fw_core/issues/85) |

## 2. Product features

The groups follow the owner's eight Core groups of 2026-10-05, as in [components.md](docs/components.md#components).

### 1.0.0 scope

The whole list is in 1.0.0. Only "basic controls, set 3" is best effort.

**1. Agent foundation documents**

| Item | Target | Status | Link |
| --- | --- | --- | --- |
| Agent workflow, dispatch, handoff and review | 1.0.0 | Merged; refine | [docs/agents](docs/agents/README.md) |

**2. Repository foundation documents**

| Item | Target | Status | Link |
| --- | --- | --- | --- |
| README, contribution rules, license | 1.0.0 | Merged | [README](README.md), [CONTRIBUTING](CONTRIBUTING.md) |
| Component licenses: the root `LICENSE` states the copyright only. MIT headers and folder `LICENSE` files cover Theme, Icons, the font roles, `AtomicOutput`, the TestSupport helpers and the process and progress contracts | 1.0.0 | Merged | [#240](https://github.com/Dennis40816/nvt_fw_core/pull/240), [#244](https://github.com/Dennis40816/nvt_fw_core/pull/244), [LICENSE-COMPONENTS.txt](LICENSE-COMPONENTS.txt) |
| Pull request template | 1.0.0 | Merged | [template](.github/pull_request_template.md) |

**3. CI/CD workflows and tests**

| Item | Target | Status | Link |
| --- | --- | --- | --- |
| Core build, test and release workflow | 1.0.0 | Merged | [core.yml](.github/workflows/core.yml) |
| Approval checker and path guard actions | 1.0.0 | Merged; NFH pilot in progress | [actions](actions/) |
| Headless and screenshot test support | 1.0.0 | Merged | [Testing](src/Nvt.Core.Avalonia/Testing/) |
| Shared release stages for tools | After 1.0.0 | Planned | [shared CI](docs/shared-ci/README.md) |

**4. Automation scripts**

| Item | Target | Status | Link |
| --- | --- | --- | --- |
| Core package download at build time | 1.0.0 | Merged | [#61](https://github.com/Dennis40816/nvt_fw_core/pull/61) |
| Doc-sync and handoff checks | 1.0.0 | Merged; warning mode | [#72](https://github.com/Dennis40816/nvt_fw_core/pull/72) |
| Codex dispatch queue and Windows scheduler | 1.0.0 | Merged | [tools](tools/) |
| Health enforcement: first baseline, ledger without `removeBy` dates (the schema follows in #208), bundle change in one pull request, `-Mode Adopt` | 1.0.0 | Merged | [#158](https://github.com/Dennis40816/nvt_fw_core/pull/158), [#198](https://github.com/Dennis40816/nvt_fw_core/pull/198), [#199](https://github.com/Dennis40816/nvt_fw_core/pull/199), [#202](https://github.com/Dennis40816/nvt_fw_core/pull/202) |
| Debt ledger operation guide | 1.0.0 | Merged | [#207](https://github.com/Dennis40816/nvt_fw_core/pull/207), [guide](tools/repo-checks/ledger-operation.md) |
| Health bundle: `schema.json` change (`removeBy` optional) | 1.0.0 | Merged | [#208](https://github.com/Dennis40816/nvt_fw_core/pull/208) |
| Health bundle: pin-only changes, then each tool's pin synchronization | 1.0.0 | Merged. The Core pin is `d2c3971`. Each tool synchronized once: NFH ([NFH #104](https://github.com/Dennis40816/nvt-freeform-helper/pull/104)), NFU ([NFU #69](https://github.com/Dennis40816/nvt-event-buffer-replay/pull/69)) and NFC ([NFC #636](https://github.com/Dennis40816/nvt_fw_combiner/pull/636), [NFC #637](https://github.com/Dennis40816/nvt_fw_combiner/pull/637)) | [#212](https://github.com/Dennis40816/nvt_fw_core/pull/212), [#216](https://github.com/Dennis40816/nvt_fw_core/pull/216), [#197](https://github.com/Dennis40816/nvt_fw_core/issues/197) |
| Verify the checker script against the pinned Core commit | 1.0.0 | Merged | [#215](https://github.com/Dennis40816/nvt_fw_core/pull/215), [#185](https://github.com/Dennis40816/nvt_fw_core/issues/185) |
| Health Verify job in CI | 1.0.0 | Merged | [#211](https://github.com/Dennis40816/nvt_fw_core/pull/211) |
| Health bundle: PublicAPI files are required next to the project, duplicate `AdditionalFiles` removed | 1.0.0 | Merged | [#214](https://github.com/Dennis40816/nvt_fw_core/pull/214) |
| Application CI wiring guide | 1.0.0 | Merged | [#217](https://github.com/Dennis40816/nvt_fw_core/pull/217), [guide](tools/repo-checks/csharp/README.md#application-ci-wiring) |
| Ledgers: remove the placeholder `removeBy` dates | 1.0.0 | Merged. NFH removed its dates ([NFH #106](https://github.com/Dennis40816/nvt-freeform-helper/pull/106)). NFC removed 4,815 dates ([NFC #638](https://github.com/Dennis40816/nvt_fw_combiner/pull/638)). The NFU ledger on `1.0.x` has none | [#218](https://github.com/Dennis40816/nvt_fw_core/pull/218), [guide](tools/repo-checks/ledger-operation.md#remove-the-removeby-dates-of-a-ledger) |
| Performance gate of the Console scroll test under a parallel solution run | 1.0.0 | Done ([#220](https://github.com/Dennis40816/nvt_fw_core/pull/220)) | [#206](https://github.com/Dennis40816/nvt_fw_core/issues/206) |
| Health: a local Verify runner that stops stale build servers | 1.0.0 | Merged | [#236](https://github.com/Dennis40816/nvt_fw_core/pull/236) |
| Health: 15 over-long test and probe methods split | 1.0.0 | Merged | [#238](https://github.com/Dennis40816/nvt_fw_core/pull/238) |
| Health: async lambdas resolve with the SDK implicit usings, and an unresolved one is relaxed only where VSTHRD101 reports it | 1.0.0 | Merged | [#242](https://github.com/Dennis40816/nvt_fw_core/pull/242) |

**5. Shared UI classes**

| Item | Target | Status | Link |
| --- | --- | --- | --- |
| History tree: modification records as lines with rows that open | 1.0.0 | In review | [History](docs/core/modules/History.md) |
| Theme: one palette and one button style file | 1.0.0 | Merged | [#74](https://github.com/Dennis40816/nvt_fw_core/pull/74) |
| Fonts with the Chinese fallback | 1.0.0 | Merged | [#47](https://github.com/Dennis40816/nvt_fw_core/pull/47) |
| Shell page host | 1.0.0 | Merged | [#77](https://github.com/Dennis40816/nvt_fw_core/pull/77) |
| Report list paging models | 1.0.0 | Merged | [#96](https://github.com/Dennis40816/nvt_fw_core/pull/96) |
| Report list paging templates | 1.0.0 | Merged | [#103](https://github.com/Dennis40816/nvt_fw_core/pull/103) |
| Message Center presentation view model | 1.0.0 | Merged | [#100](https://github.com/Dennis40816/nvt_fw_core/pull/100) |
| RuntimeQuery generic commands: help, ping, focus, page, screenshot, exit | 1.0.0 | Merged | [#102](https://github.com/Dennis40816/nvt_fw_core/pull/102) |
| Basic controls, set 1: tooltip wrapping, text and number input, combo box, toggle switch, tab control | 1.0.0 | Merged | [#129](https://github.com/Dennis40816/nvt_fw_core/pull/129), [#134](https://github.com/Dennis40816/nvt_fw_core/pull/134), [#135](https://github.com/Dennis40816/nvt_fw_core/pull/135), [#138](https://github.com/Dennis40816/nvt_fw_core/pull/138) |
| Basic controls, set 2: toggle button, including the `toggleSoft` role | 1.0.0 | Merged | [#120](https://github.com/Dennis40816/nvt_fw_core/pull/120), [#124](https://github.com/Dennis40816/nvt_fw_core/pull/124) |
| Basic controls, set 3: text styles, check box, radio button, list box, expander, grid splitter, progress bar, menus | 1.0.0, best effort | Merged | [#129](https://github.com/Dennis40816/nvt_fw_core/pull/129), [#134](https://github.com/Dennis40816/nvt_fw_core/pull/134), [#138](https://github.com/Dennis40816/nvt_fw_core/pull/138), [#146](https://github.com/Dennis40816/nvt_fw_core/pull/146) |
| Icons from the Material Symbols font | 1.0.0 | Merged | [#111](https://github.com/Dennis40816/nvt_fw_core/pull/111) |
| Console: redesigned shared control, adopted by NFH | 1.0.0 | Model, controller, toolbar, list, row interaction, accessibility peers and lifecycle merged. Released in 0.9.1 (2026-10-13). NFH adopts the Console in K2e. Font zoom (80 to 300 percent, Ctrl+Plus, Ctrl+Minus, Ctrl+0, Ctrl+wheel) was added after the freeze at the owner's request and released in 0.9.2 (2026-10-13). The toolbar rework (level label that opens on hover) was released in 0.9.3 (2026-10-14). | [#82](https://github.com/Dennis40816/nvt_fw_core/pull/82), [#140](https://github.com/Dennis40816/nvt_fw_core/pull/140), [#169](https://github.com/Dennis40816/nvt_fw_core/pull/169), [#170](https://github.com/Dennis40816/nvt_fw_core/pull/170), [#188](https://github.com/Dennis40816/nvt_fw_core/pull/188), [#205](https://github.com/Dennis40816/nvt_fw_core/pull/205), [#221](https://github.com/Dennis40816/nvt_fw_core/pull/221), [#231](https://github.com/Dennis40816/nvt_fw_core/pull/231) |
| Number scrubber holds one drag session | 1.0.0 | Merged | [#122](https://github.com/Dennis40816/nvt_fw_core/pull/122) |
| `Nvt.Core.Fonts` with its own version and tag | 1.0.0 | Merged; `core-fonts-v0.1.1` released. Version 0.1.2 (the component `LICENSE` in the package) is merged in [#241](https://github.com/Dennis40816/nvt_fw_core/pull/241). The tag `core-fonts-v0.1.2` is not set | [Fonts](docs/core/modules/Fonts.md), [releasing](docs/core/releasing.md) |

**6. Launcher**

| Item | Target | Status | Link |
| --- | --- | --- | --- |
| State contracts, package verification, state files, coordination, custody, installation | 1.0.0 | Merged | [#60](https://github.com/Dennis40816/nvt_fw_core/pull/60), [#67](https://github.com/Dennis40816/nvt_fw_core/pull/67), [#75](https://github.com/Dennis40816/nvt_fw_core/pull/75), [#78](https://github.com/Dennis40816/nvt_fw_core/pull/78), [#84](https://github.com/Dennis40816/nvt_fw_core/pull/84), [#89](https://github.com/Dennis40816/nvt_fw_core/pull/89) |
| Entry and first-install use cases (`ManagedLauncherEntryCoordinator`, `ManagedFirstInstallationExperience` and their ports), moved from NFC | 1.0.0 | Merged. Released in 0.9.5 (2026-10-28) | [#243](https://github.com/Dennis40816/nvt_fw_core/pull/243), [Launcher](docs/core/modules/Launcher.md) |
| Launcher engine composition (L12), moved from NFC: the catalog, registry and replica contracts, the coordinator bridge, the version-management experience (discovery, registry check, install, delete, activation, anti-rollback) and the first-install candidate source | 1.0.0 | Merged (Part 1 and Part 2). Released in 0.9.5 (2026-10-28) | [#256](https://github.com/Dennis40816/nvt_fw_core/pull/256), [#257](https://github.com/Dennis40816/nvt_fw_core/pull/257), [Launcher](docs/core/modules/Launcher.md) |
| Remaining Launcher steps: the physical hard-stop evidence for recovery execution and a second-app test for WorkStation | 1.0.0 | Merged. The after-boundary hard-stop rows are in 0.9.9. The before-deletion rows and the second-app test are in 0.9.10. WorkStation composition and two real processes running at once are not covered | [#307](https://github.com/Dennis40816/nvt_fw_core/pull/307), [#308](https://github.com/Dennis40816/nvt_fw_core/pull/308), [Launcher](docs/core/modules/Launcher.md) |
| Design question for L11: how an adapter outside Core returns a successful recovery evidence observation. Decided by the owner on 2026-10-27: option 1. Only Core's own probe produces a successful observation, and code outside Core can only report a failure. The success constructor and the execution token stay internal; there is no assembly grant and no public token. Found in the L10 review | 1.0.0 | Decided. Built in L11 | [#250](https://github.com/Dennis40816/nvt_fw_core/pull/250), [Launcher](docs/core/modules/Launcher.md) |

**7. Utility functions**

| Item | Target | Status | Link |
| --- | --- | --- | --- |
| Files, Processes, Locale, Persistence, IO, Csv, source-file navigation, Startup, Time, Lifecycle | 1.0.0 | Merged | [components.md](docs/components.md#7-utility-functions) |
| Process runner and its lifetime tests | 1.0.0 | Merged | [#88](https://github.com/Dennis40816/nvt_fw_core/pull/88), [#97](https://github.com/Dennis40816/nvt_fw_core/pull/97) |
| RuntimeQuery: one pipe per window and `--pid` | 1.0.0 | Merged | [#99](https://github.com/Dennis40816/nvt_fw_core/pull/99) |

**8. Other shared items**

| Item | Target | Status | Link |
| --- | --- | --- | --- |
| Background job lifecycle and progress | 1.0.0 | Merged | [Progress](docs/core/modules/Progress.md) |
| Test probe for process tests | 1.0.0 | Merged | [Test probe](tests/Nvt.Core.TestProbe/README.md) |
| Core-linked test child for Launcher process tests | 1.0.0 | Merged | [#105](https://github.com/Dennis40816/nvt_fw_core/pull/105) |
| GitHub App module with the review ledger | 1.0.0 | Merged | [#104](https://github.com/Dennis40816/nvt_fw_core/pull/104), [#108](https://github.com/Dennis40816/nvt_fw_core/pull/108) |
| Public API review before 0.9.0 | 0.9.0 | Merged | [#161](https://github.com/Dennis40816/nvt_fw_core/pull/161), [#179](https://github.com/Dennis40816/nvt_fw_core/pull/179), [#189](https://github.com/Dennis40816/nvt_fw_core/pull/189), [#190](https://github.com/Dennis40816/nvt_fw_core/pull/190), [inventory](docs/core/api-inventory.md) |

### After 1.0.0

| Item | Target | Status | Link |
| --- | --- | --- | --- |
| NFH UI candidates, extracted when a second tool needs one | 1.x | Recorded | [components.md](docs/components.md#nfh-candidates-extract-when-a-second-tool-needs-them) |
| Log entry and formatter | 1.x | Planned with the console | [components.md](docs/components.md#7-utility-functions) |
| Shared release stages for tools | 1.x | Planned | [shared CI](docs/shared-ci/README.md) |
| Breaking shell integration | 2.0 | Deferred by the owner | [components.md](docs/components.md) |

## 3. Tool adoption

Each tool adopts Core in its own pull requests. A theme change uses two steps: a package pull request with no visual change, then one look pull request with Light and Dark images that the owner approves.

Each tool's own roadmap is the source for its progress. This table summarizes it.

| Tool | Release line | Core version | Modules in use | Theme step 1 | Theme step 2 | Next |
| --- | --- | --- | --- | --- | --- | --- |
| NFH (Freeform Helper) | `1.3.x` | 0.2.0 ([NFH #50](https://github.com/Dennis40816/nvt-freeform-helper/pull/50)) | UI-thread helper ([NFH #44](https://github.com/Dennis40816/nvt-freeform-helper/pull/44)), RuntimeQuery layers ([NFH #55](https://github.com/Dennis40816/nvt-freeform-helper/pull/55)) | Done ([NFH #50](https://github.com/Dennis40816/nvt-freeform-helper/pull/50)) | Not started; after NFC and NFU | The Console (K2e) on Core 0.9.1 |
| NFC (NVT FW Combiner) | `1.3.x` trunk. The `1.3.0` release branch ships without Core. After 1.3.0, Core adoption and features mix on the trunk and go into the next customer release in finishing order. The first customer release with Core also changes the license. `1.2.x` takes Core-free hotfixes only. | 0.2.0 on the trunk ([NFC #580](https://github.com/Dennis40816/nvt_fw_combiner/pull/580)), used only to download and verify the packages at build time; 0.3.0 on a RuntimeQuery branch, not merged | None yet | Done ([NFC #580](https://github.com/Dennis40816/nvt_fw_combiner/pull/580)) | Not started | RuntimeQuery read-only commands in review ([NFC #581](https://github.com/Dennis40816/nvt_fw_combiner/pull/581)); the 16 startup options as Core commands and the generic commands with one pipe per window, both in progress; then Launcher steps L09 to L12 |
| NFU (NVT FW UTIL) | Released `v0.1.1`; development line `0.2.0` ([roadmap](https://github.com/Dennis40816/nvt-event-buffer-replay/pull/41)) | 0.9.0 ([NFU #59](https://github.com/Dennis40816/nvt-event-buffer-replay/pull/59)) | Atomic output ([NFU #34](https://github.com/Dennis40816/nvt-event-buffer-replay/pull/34)), CSV quoting ([NFU #35](https://github.com/Dennis40816/nvt-event-buffer-replay/pull/35)), source-file navigation ([NFU #36](https://github.com/Dennis40816/nvt-event-buffer-replay/pull/36)), bounded file hashing ([NFU #57](https://github.com/Dennis40816/nvt-event-buffer-replay/pull/57)) | Done ([NFU #40](https://github.com/Dennis40816/nvt-event-buffer-replay/pull/40)) | In progress | Theme step 2, then the move to Core 1.0.0 |

Each tool keeps its own fix lane. Core adoption on a tool's development line never blocks that tool's hotfix. For example, NFC 1.2.2 starts from `v1.2.1` without Core and ships to customers as usual. NT51925 support goes into both 1.2.2 and 1.3.0. Core adoption starts after 1.3.0 on the 1.3.x trunk.

Each tool session updates its own row in the same pull request that changes its adoption.
