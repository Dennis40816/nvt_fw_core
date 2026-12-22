# Shared GitHub App write module

This PowerShell module sends repository writes through the repository's GitHub App.
It adds a shared interface without removing existing scripts.
It requires PowerShell 7.4 or later, Git 2.38 or later for merge proof, GitHub CLI, and an owner-installed token helper.
The offline tests require Windows and Pester 3.4.0.

[templates/review-template.md](templates/review-template.md) is an independent read-only review prompt with placeholders `{WORKTREE}`, `{BASE}`, `{HEAD}`, `{REPORT}`, `{TESTLOG}`.

## Configure one repository

The owner creates `~/.nvt/gh-app/<owner>-<repo>.json` outside every repository.
Use the following format with actual values in that private config file.
The values below are placeholders.

```json
{
  "owner": "<OWNER>",
  "repo": "<REPO>",
  "clientId": "<CLIENT_ID>",
  "installationId": "<INSTALLATION_ID>",
  "tokenHelperPath": "<ABSOLUTE_HELPER_PATH>",
  "dpapiPath": "<ABSOLUTE_DPAPI_PATH>",
  "botLogin": "<APP_SLUG>[bot]"
}
```

Both path fields contain absolute paths.
Neither path field contains file contents.
The installation ID must be a positive integer or its decimal string.
The helper must be an installed `.ps1` file.
Missing fields stop the import.
A failed import clears the active configuration.

## A new repository needs no config file

The owner can create one owner default, `~/.nvt/gh-app/<owner>.owner-default.json`, outside every repository.
It has the same fields as the repository config, without `repo`.
`Import-GhAppConfig` reads `<owner>-<repo>.json` first.
Only when that file does not exist does it read the owner default and use the requested repository name.
A repository that has its own file never uses the owner default.
If neither file exists, the error names both expected paths.

The owner default follows the same checks as a repository config.
Its `owner` must equal the requested owner.
It must not contain a `repo` field.
The file, the helper and the DPAPI file must be outside every repository.
The token helper still limits each token to the one repository named in the call. The only exception is the token of `New-GhAppRepository`.
The review ledger and the issues write log cannot name the owner default.

Importing a config binds every function to that repository until another import succeeds.
Each function also accepts `-Repository OWNER/REPO`, with `-Repo` as an alias.
A different repository argument or `GH_REPO` value stops execution before `gh` runs.
The returned config object cannot change the active configuration.

```powershell
Import-Module .\tools\gh-app\NvtGhApp.psd1
Import-GhAppConfig -Owner OWNER -Repo REPO
```

The helper receives these arguments in a separate PowerShell process:

```text
-NoProfile -NonInteractive -File <HELPER_PATH> -Mode token
-Owner <OWNER> -Repo <REPO> -ClientId <CLIENT_ID>
-InstallationId <INSTALLATION_ID> -DpapiPath <DPAPI_PATH>
```

The helper must return one printable ASCII token on stdout, without whitespace, and exit with zero.
The helper restricts that token to the configured repository.
The owner reviews and installs the helper outside repositories.
This module does not install helpers or change credentials.

## Push-GhAppBranch

This function publishes the committed `LocalBase..HEAD` change of a worktree on a remote branch, as the App.
It leaves uncommitted changes out. It reads committed Git objects, including binary files, executable modes, symlinks, gitlinks, and deletions.

`-Method` chooses the transport:

- `Git` (default): one `git push` over HTTPS with the App token.
- `Api`: the Git data API, one request per changed file. Keep it as the fallback. It is slow for a large branch.

By default the result is one commit with the HEAD tree and the message of `-MessageFile`.
`-KeepCommits` (Git method only, without `-MessageFile`) copies each commit of `LocalBase..HEAD` with its message and author date.
With `-KeepCommits`, every intermediate state of every file is published, so check the whole series first, not only the final tree.
A merge commit in the series needs `-ExtraParent`, which names the merged base commit. That commit must already be on GitHub and is not copied.
The command asks GitHub for each parent that it does not copy, and refuses a parent that GitHub does not have.

Commits pushed by the `Git` method have the App as author and committer, as API commits have. Local commits are never pushed as they are, so a local name and address stay local.
They are not signed: GitHub shows no "Verified" mark on them. Use `-Method Api` where a signed commit is required.

How the `Git` method keeps the token inside:

- `git` runs in an empty bare repository in the temporary folder. It borrows the objects of the worktree and is deleted afterwards.
- It reads no system or global Git setting. No setting of the worktree applies either.
- It gets few environment variables of the caller: `PATH`, `PATHEXT`, the Windows system and temporary folder variables, and the proxy variables. So no `GIT_*` variable, shell option or TLS key log setting of the caller applies.
- Its home folder is the empty temporary one, so no login from a netrc file replaces the App.
- The helper answers only a question for `https://github.com`. git also asks it for a proxy password, and gets no answer. A proxy that needs a password must carry it in `HTTPS_PROXY`.
- A one-use credential helper reads the token from the environment of that process. The token is on no command line, in no URL, file or setting.
- No hook runs, and no redirect is followed.
- No force option is used, so GitHub accepts only a new branch or a fast-forward. Branch rules apply as before.
- After the push the function reads the branch through the API and compares the SHA.
- An error shows only the ref status line or the HTTP status.

Without the system Git settings, a proxy set only there is not used. A proxy in `HTTPS_PROXY` still applies.

HEAD must contain `LocalBase`. A branch cut from an older base would otherwise delete every file the base gained since. The function checks this before any `gh` call, so rebase onto the remote base first.
The local base tree must equal the remote parent's tree.
One exception applies to a single Git commit after the review-content proof succeeds: with `-LocalBase B -RemoteParent S -ExtraParent B`, the commit keeps S as its first parent and B as its second, even when their trees differ. This keeps the push non-force. The API method and `-KeepCommits` retain the base-tree check.
Every commit, blob, and tree SHA must contain exactly 40 lowercase hexadecimal characters.
The new commit must have the local HEAD tree before any ref changes.
With the `Api` method an existing ref advances with `force=false`, and only an HTTP 404 permits creating a missing ref.

An open PR blocks a push unless `-AllowOpenPr` is present.
Any owner review blocks a push even with that switch, with two exceptions.
Both keep the content that the owner reviewed, and both still need `-AllowOpenPr`:

- `base-merge`: the pushed commit is the old head plus one clean merge of the base branch. The old head is the review request head, or a clean chain from it. The second parent (`-ExtraParent`) is contained in the current tip of the base branch. The pushed tree is the recomputed merge tree. This is the rule of the merge proof, and it needs no patch-id.
- `rebase`: the pushed commit has the patch-id that the review request recorded and the tree of the request head once both are merged into the current tip of the base branch. A request recorded without a patch-id cannot prove this, so a legacy registration is refused.

Both proofs read the tip with `GET git/ref/heads/<base>`. They do not use the PR's `base.sha`. GitHub moves `base.sha` only when the head is pushed, so it lags once the base branch moves.
The PR's `base.sha` must be an ancestor of the tip. A base branch that was rewritten since the last push of the head proves nothing.

After an owner review, `-KeepCommits` requires exactly one rebuilt commit whose parents, including their order, match the proven parents. A mismatch is refused before the push log or any remote write.

The pushed commit does not exist yet, so the function builds a local probe commit with the same tree and parents. The probe changes no ref.
`rebase` needs the patch-id and also the same integrated tree: the request head and the probe, each merged into the current tip of the base branch, must give one tree. The patch-id alone is not enough, because it ignores white space and line numbers.
The function reads `HEAD` once. The guard, the diff and the published commit all use that one commit, even if `HEAD` moves meanwhile.
The function reads the review request from the ledger (`-LedgerPath`, default as for the other functions).
When an exception applies, the function appends one line to the push log before it pushes: `<time> push after owner review kind=base-merge|rebase pr=#N branch=B parents=...`. The log is `-PushLogPath`, default `push-after-review.log` beside the ledger. The result has the kind in `OwnerReviewPush`.
Every other push after an owner review is refused with `#N has an owner review; push refused. Open a follow-up PR instead.` That includes a push whose content changed, a `-KeepCommits` push of more than one commit, a PR with no ledger entry, a base branch whose tip does not contain the PR's `base.sha`, and any failure to prove the content.
`-ExtraParent` adds a second parent for a merge commit.

### Pushing a workflow file

GitHub needs the `workflows` permission to publish a change to a file under `.github/workflows/`, with either method. It takes the change without that permission only when another branch already has the same file.
The module does not request it by default. Every other push is unchanged.
Path checks, file counts and patch-ids cover the whole repository even when `-Worktree` names a subfolder and `diff.relative=true`.
Add `-IncludeWorkflowsWrite` and `-WorkflowsLogPath <FILE>` to ask for it for one push.

- The switch is off by default and is chosen for each push.
- The function refuses it before any `gh` call unless the pushed tree changes a file under `.github/workflows/`.
- Each use appends one line to the log file: UTC time, branch, file count and workflow file count. The line holds no token.
- The helper receives one more argument, `-IncludeWorkflowsWrite`, for the token requests of that push only. The stored configuration does not change and nothing is cached.
- If GitHub did not grant `workflows` to the installation, the helper says so and the function shows that fixed sentence: `Installation token lacks the requested workflows permission.` The owner accepts the new permission on the installation page.

Every push is checked, with or without the switch. When an open PR of the branch has auto-merge on, a push that changes a file under `.github/workflows/` is refused, also with `-AllowOpenPr`, and nothing is pushed. The pushed commit is compared with the current head of the branch, so a merge of the base branch or a rebase that brings a workflow change counts too. The switch cannot decide this, because GitHub takes a workflow file without the permission when another branch already has the same file.

```powershell
Push-GhAppBranch -Worktree . -LocalBase '<LOCAL_BASE_SHA>' `
    -RemoteParent '<REMOTE_PARENT_SHA>' -Branch 'build/example' `
    -MessageFile .\message.txt -IncludeWorkflowsWrite -WorkflowsLogPath .\workflows-write.log
```

```powershell
Push-GhAppBranch -Worktree . -LocalBase '<LOCAL_BASE_SHA>' `
    -RemoteParent '<REMOTE_PARENT_SHA>' -Branch 'feature/example' `
    -MessageFile .\message.txt -ExtraParent '<SECOND_PARENT_SHA>'
```

## New-GhAppPullRequest

This function opens a PR with a description from a UTF-8 body file.
It then reads the author and compares it with `botLogin`.
An incorrect author stops execution with the full PR URL.
The function leaves that PR open for inspection by default.
`-CloseOnWrongAuthor` closes it through the App before throwing when the author does not match.
`-Base` defaults to `main`, and `-Draft` creates a draft.
Head and base names must identify branches in the configured repository.
Opening a PR does not register it for owner review.
`-RequestOwnerReview` registers a PR that opens ready, at once, as `Request-GhAppOwnerReview` does.
The returned object has a `ReviewRequest` property with the recorded entry. It is `$null` when the PR is not registered.
A draft is never registered, and `-Draft` with `-RequestOwnerReview` stops before any write. Use `Set-GhAppPullRequestReady` for a draft.
`-LedgerPath` selects the ledger, and `-Worktree` adds the patch-id described under `Request-GhAppOwnerReview`. Both apply only with `-RequestOwnerReview`.

```powershell
New-GhAppPullRequest -Head 'feature/example' -Title 'Add shared behavior' `
    -BodyFile .\pr-body.txt -Base main -Draft
```

## Set-GhAppPullRequestBody

This function replaces a PR description with the contents of a body file.
`-ExpectedHeadSha` reads the PR first and stops before the write when the head is another one.
This is a check before the write, not a lock. The PATCH cannot carry the expected head, so a head that moves between the check and the PATCH still receives the new text.
Use it to catch a body that was written for an older head, for example one that quotes the head, its CI run or its review. It does not protect against a push at the same moment.

```powershell
Set-GhAppPullRequestBody -Number 7 -BodyFile .\pr-body.txt -ExpectedHeadSha '<EXPECTED_HEAD_SHA>'
```

## Update-GhAppPullRequestBranch

This function merges the base branch into the PR branch through `PUT pulls/{n}/update-branch`.
It sends `-ExpectedHeadSha` as `expected_head_sha`, so GitHub also refuses a head that moved.

A new head voids a review request and its review record, so the function stops before any write when:

- the PR is not open, or its author is not `botLogin`;
- the head is not `-ExpectedHeadSha`;
- the review ledger has an entry for the PR, which means it was sent to the owner;
- the owner has reviewed the PR.

A draft PR may be updated.
After the call the function polls the PR every `-PollSeconds` (default 5) until the head changes, for at most `-TimeoutSeconds` (default 120), and returns `Number`, `OldHead` and `NewHead`.
A timeout means GitHub accepted the update but the head has not changed yet; check the PR before calling again.
`-LedgerPath` must be the same ledger that `Request-GhAppOwnerReview` writes.
`Merge-GhAppApprovedPullRequest` updates a behind branch after approval by itself and proves the result, so do not call this function for a PR that the owner has seen.

```powershell
Update-GhAppPullRequestBranch -Number 7 -ExpectedHeadSha '<EXPECTED_HEAD_SHA>'
```

## Add-GhAppComment

This function adds a file's contents as a PR or issue comment.

`-IncludeIssuesWrite` requests `issues: write` for one issue comment; it is off by default and chosen per call. The owner must agree before each use. Supply `-IssuesLogPath` outside the repository; each use logs one UTC line before posting. Pull request targets are refused because PR comments do not need this permission.

```powershell
Add-GhAppComment -Number 7 -BodyFile .\comment.txt
```

## Add-GhAppReviewRecord

This function posts the caller's review record through `POST /repos/{owner}/{repo}/pulls/{number}/reviews`.
It reads the PR head before posting.
A changed head stops execution.
The review uses that exact head as `commit_id`.
The event always equals `COMMENT`.
`APPROVE`, `REQUEST_CHANGES`, and other events stop before any network call.
Only the owner approves.

`-Verdict accept` or `-Verdict reject` lets the function write the first line of the record.
It puts `Review record: <ExpectedHeadSha> <verdict>` and one empty line before the body file text.
The SHA is always the `-ExpectedHeadSha` of the caller, which names the head that was reviewed.
The function never takes it from a local clone or from the PR at posting time, and a changed head still stops execution.
A body whose first non-empty line already starts with `Review record:` stops before any network call.
The written line has the default format. A repository whose `-ReviewRecordPattern` does not match that line writes its first line itself.
Without `-Verdict`, the function posts the same text as before.

After the review is posted, the function writes the PR description once.
A description check, such as NFC's `authority` workflow, also runs on `pull_request: edited`.
A run that started before the record was posted fails, and a new review does not start that workflow again.
An edited description does start it, and the new run replaces the old failure.
Wait for that new run before merging.

GitHub may send no event when the text does not change, so the function changes one hidden line:
`<!-- review-record: <first 12 characters of the head> <UTC time> -->`.
When the last line of the description has this form, the function replaces it.
Otherwise it adds the line at the end.
An earlier line of this form stays, because it can be quoted text.
It keeps every other character, including the line endings.

It reads the description twice just before the write.
It writes nothing and warns when the two reads differ, or when the description is not read as text.
This is a check before the write, not a lock.
It also warns when GitHub returns text that differs from what it sent.
A failed refresh is a warning, not an error: the record is already posted, so do not post it again.

The refresh is on by default.
A repository with no check on `edited` can pass `-SkipBodyRefresh` to leave the description alone.

```powershell
Add-GhAppReviewRecord -Number 7 -ExpectedHeadSha '<EXPECTED_HEAD_SHA>' `
    -BodyFile .\review-record.txt

Add-GhAppReviewRecord -Number 7 -ExpectedHeadSha '<REVIEWED_HEAD_SHA>' `
    -Verdict accept -BodyFile .\review-notes.txt
```

## New-GhAppInternalTag

This function creates an annotated tag for an internal milestone, such as `v1.0.0-g.4`. It makes no GitHub Release.

It accepts only `v<x>.<y>.<z>-g.<n>`, without leading zeros, and a 40-character commit SHA of the repository.
It refuses a tag that exists and never moves one. It writes one UTC line to `-LogPath` before it creates the tag.
A workflow that runs on tag pushes also runs for this tag, so check the repository's workflows first.
If the ref write fails, the error names the tag object that was created and says what the ref is now:
absent, pointing to the new object, pointing to another object, or unknown. The function does not retry.

```powershell
New-GhAppInternalTag -Tag v1.0.0-g.4 -CommitSha '<COMMIT_SHA>' `
    -Message '<milestone name>' -LogPath ..\tags.log
```

## New-GhAppRepository

This function creates one repository. It only creates: it never deletes, renames, transfers or changes the visibility of a repository.

- `-Owner` and `-Name` are mandatory. `-Owner` must equal the owner of the imported config, because the App installation belongs to that owner.
- The repository is private by default. `-Visibility public` also needs `-OwnerQuote` (the owner's words) and `-OwnerQuoteTime`.
- It stops when the repository already exists, and changes nothing.
- It creates the repository with a first commit (`auto_init`), so `Push-GhAppBranch` has a parent to push on. It then checks the owner, the visibility and the default branch `main`.
- It writes one UTC line before it creates, with the quote and time of a public repository. The log is `-LogPath`, default `repo-create.log` beside the config files.
- The create request is sent once. When it fails, the error says whether the repository is present, absent or unknown.

Only this function asks the token helper for the creation permission, with `-IncludeRepositoryCreation`.
The helper then requests `metadata: read` and `repository_creation: write` and no `repositories` list, because the new repository does not exist yet.
It adds no other permission to that token.
A helper that does not declare the switch in its `param` block is not called.
GitHub says that the creating App gets access to the new repository. When a later push cannot get a token, check the repository list on the installation page.
If GitHub did not grant the permission, the helper says `Installation token lacks the requested repository creation permission.`

The App needs the repository permission "Repository creation: Read and write". The owner sets it on the App's permissions page and accepts it on the installation page.

```powershell
Import-GhAppConfig -Owner OWNER -Repo ANY_EXISTING_REPO
New-GhAppRepository -Owner OWNER -Name NEW_REPO -Description '<one line>'
```

## Sync-GhAppLabels

This function makes the labels of a definition file exist in one repository.
`tools/gh-app/labels.json` is the single source of the shared label names, colors and descriptions. Add a label to that file and run the sync in each repository.

Each label has exactly `name`, `color` and `description`. A name has letters, digits, `.`, `_` and `-`, and no spaces. A color has six hexadecimal digits without `#`. A description has at most 100 characters.

Without `-Apply` the function only reads and returns the plan: `create`, `update` or `unchanged` per label. It never deletes a label, and it ignores every label that the file does not name.

`-Apply` creates or updates the labels that differ. It requests `issues: write` for those calls, so the owner must agree before each use. It needs `-IssuesLogPath` outside the repository and logs one UTC line per change before the call.

```powershell
Sync-GhAppLabels -DefinitionPath .\tools\gh-app\labels.json
Sync-GhAppLabels -DefinitionPath .\tools\gh-app\labels.json -Apply -IssuesLogPath ..\issues-write.log
```

`tools/gh-app/sync-labels.ps1 -Owner OWNER -Repo REPO [-Apply -IssuesLogPath PATH]` imports the repository config and runs the function.

## Get-GhAppPullRequestReadiness

This function checks whether a PR can go to the owner. It reads only and never writes to GitHub.
It returns `Number`, `Head`, `Ready`, `Checks` and `Files`.
`Ready` is true when no check failed. Each row of `Checks` has `Name`, `Result` (`PASS` or `FAIL`) and `Detail` with the reason.
A failed check does not stop the others, so one call lists every problem.
The `Runs` row fails when the head has no workflow run, unless the repository has no CI at all (no workflow, and no commit status or check run on the head). Then the row passes with `no CI in repository`.
`Files` lists the changed files with their added and deleted line counts.

| Check | Passes when |
| --- | --- |
| `State` | the PR is open |
| `Draft` | the PR is not a draft |
| `Author` | the author is `botLogin` |
| `Head` | the head equals `-ExpectedHeadSha`; without that parameter the row only shows the head |
| `MergeState` | the merge state is `CLEAN`, `BLOCKED`, `UNSTABLE` or `HAS_HOOKS`. `BLOCKED` is normal before the owner approves. `BEHIND` fails, because the head would change at merge time. `DIRTY` and `UNKNOWN` fail. |
| `ReviewRecord` | the latest verdict on the head commit is an acceptance: a review in state `COMMENTED` or `APPROVED` whose first non-empty line matches the pattern |
| `Run: <workflow>` | the latest run of that workflow on the head is completed with the conclusion `success` |

The review record format differs between repositories, so the module does not fix it.
`-ReviewRecordPattern` is a regular expression, matched case-sensitively against the first non-empty line of the review body only. Blank lines before it are skipped, and a rejection that quotes an acceptance on a later line does not pass.
The default format also tells the module what a rejection looks like (`Review record: <head> <other verdict>`). A custom pattern names the acceptance only, so with a custom pattern every later review on the head that has a body, is dismissed or is `CHANGES_REQUESTED` counts as a verdict and cancels an earlier acceptance. A review without a body, such as the container of inline comments, does not.
A review in state `PENDING` or `DISMISSED` is never an acceptance. A later verdict on the same head replaces an earlier one: a review `Review record: <head> <other verdict>`, a `CHANGES_REQUESTED` review, or a dismissed record cancels the acceptance before it, and a new acceptance after them counts again.
`{HEAD}` in the pattern becomes the head SHA.
The default is `^Review record: {HEAD} accept\b`.
A repository whose record reads `Verdict: accept` passes `-ReviewRecordPattern '^Verdict: accept$'`.

With `-Worktree`, `ReviewRecord` can carry an acceptance across up to 20 clean base merges.
Each merge must have two parents, its second parent must be in the current base branch, and `git merge-tree --write-tree` must reproduce its tree without conflicts.
Starting at the current head, the check follows first parents and stops at the first head with a verdict. Its latest verdict decides.
Without `-Worktree`, only the current head counts.

The latest run of each workflow decides, not the PR status rollup.
When a review record is posted after CI, the rollup of the PR can keep an older failed run for good, and the App cannot re-run it (see [What the App cannot do](#what-the-app-cannot-do)).
The function reads every page of the runs of the head, up to 1,000 runs. It groups them by workflow, takes the newest run of each group, and names the number of older runs it ignored.
The group key is the workflow ID, not the name, because two workflows can share a name. Each row shows the name, so two rows can read alike.
If fewer runs were read than GitHub reports, the `Runs` row fails: a workflow whose latest run was not read could hide a failure.

```powershell
$readiness = Get-GhAppPullRequestReadiness -Number 7 -ExpectedHeadSha '<EXPECTED_HEAD_SHA>'
$readiness.Checks | Format-Table Name, Result, Detail -AutoSize
```

## Request-GhAppOwnerReview

Call this function when a session sends a PR to the owner for review.
It reads the current head and appends an external review request record.
The PR must be open, not a draft, in the configured repository, and authored by `botLogin`.
It makes no GitHub write and returns the recorded entry.
A new head sent for review needs a new call.

Two optional guards run before the ledger line is written:

- `-ExpectedHeadSha` stops the call when the head is another one.
- `-CheckReadiness` runs the checks of `Get-GhAppPullRequestReadiness` on the head that the ledger will record and stops when one fails. The message lists each failed check. `-ReviewRecordPattern` is passed through, and it is refused without `-CheckReadiness`.

`-Worktree` names a local clone with complete history. With it, the entry also holds `patchId`.
The patch-id is `git patch-id --stable` of the diff from the merge base of the head and the base to the head.
It identifies the content that the owner sees. A rebase or a base change that leaves the content alone keeps it.
Without `-Worktree`, the entry has no `patchId`, and a later base change cannot be proven harmless.

The default ledger is `~/.nvt/gh-app/review-ledger.jsonl`, beside the repository config.
Both this ledger and any optional `-LedgerPath` must be outside every repository.
Writes append one JSON object per line in UTF-8 without a BOM.
Each object contains `owner`, `repo`, `number`, `head` (a 40-character SHA), `requestedAt` (UTC ISO 8601), and `base` (the branch name).
It may also contain `patchId`, and an entry that `Set-GhAppPullRequestBase` writes adds `registeredAt`, `reason` and `fromBase`.
Keep this file private and retain earlier entries.
Use the same optional `-LedgerPath` when recording requests and merging.

```powershell
Request-GhAppOwnerReview -Number 7 -Worktree .
```

## Enable-GhAppOwnerAutoMerge

This function turns on auto-merge for a pull request that was just registered for owner review. GitHub then merges it when the owner approves.
The [owner gate](../../actions/owner-gate/README.md) holds the merge until then.
Call `Request-GhAppOwnerReview` for the same head first.

The PR must be open, not a draft, from this repository, authored by `botLogin`, on the expected head and on the registered base.
The function writes nothing and returns `Enabled = $false` when the base ruleset does not require `governance / owner-gate` from GitHub Actions (integration ID `15368`). Without that rule GitHub would merge with no owner approval.

It refuses a PR that changes a file under `.github/workflows/`, including a rename out of that folder. A workflow with `statuses: write` can report the gate status itself. Merge such a PR after the owner approves it.
It also refuses when it cannot read the whole file list: the count differs from `changed_files`, the PR has more than 3,000 files, or the head moved.
A refused PR keeps no auto-merge: one left on by an earlier registration is turned off first.

Otherwise it does these steps as the App:

1. It turns off auto-merge that an earlier registration left on, then posts the registration comment. Only an owner approval newer than this comment counts.
2. It adds the label `owner-review`. A label from an earlier registration is removed first, so that the gate runs again.
3. It waits until the gate reports `pending` twice with `Waiting for owner approval (registration <comment ID>)`, naming the comment of step 1. It stops with an error after `-TimeoutSeconds` (default 300), and auto-merge stays off.
4. It turns on auto-merge with a merge commit, bound to the expected head.

The repository must allow auto-merge, and the App must be able to merge.
It returns `Number`, `Head`, `Enabled` and `Reason`.
Auto-merge does not update a branch that is behind, delete the branch or write a merge log.

```powershell
Request-GhAppOwnerReview -Number 7 -ExpectedHeadSha $head -Worktree .
Enable-GhAppOwnerAutoMerge -Number 7 -ExpectedHeadSha $head
```

## Set-GhAppPullRequestReady

This function marks a draft ready and registers the owner review request for its head in one call.
Use it instead of marking a draft ready by hand, so that no ready PR is left without a record.
The PR must be open, authored by `botLogin`, still a draft, and at `-ExpectedHeadSha`.
`-Worktree` is mandatory, so the entry always has a `patchId`.
The App marks the PR ready through GraphQL, and the function then records the entry.
A PR that is already ready is refused, because a second registration would void an approval that the owner already gave.
Use `Request-GhAppOwnerReview` for such a PR. If the ready change fails, nothing is recorded.

```powershell
Set-GhAppPullRequestReady -Number 7 -ExpectedHeadSha '<HEAD_SHA>' -Worktree .
```

## Set-GhAppPullRequestBase

This function changes the base of a PR and keeps its review request. Sessions use it for every base change.
Changing the base by other means leaves a request that names the old base.
The PR must be open, authored by `botLogin`, and at `-ExpectedHeadSha`, and it must not already use `-NewBase`.
`-Worktree` and `-LogPath` are mandatory.

A PR without a review request (a draft) gets the new base and a log line. No entry is written.
For a PR with a review request, the function proves first that the content stays the same:

1. The latest request must be for the current head and must hold a `patchId`.
2. The function reads the tip of `-NewBase` and computes the patch-id of the head against it.
3. If the patch-id differs, the function stops **before** it changes anything. It logs the refusal and says which values differ. The owner must approve again, and the session registers a new request.
4. If the patch-id is the same, the App changes the base. The function appends a new entry with the new base.

The new entry keeps the original `requestedAt`, so an approval that the owner gave after the original request stays valid.
Nothing about the content changed, so the owner saw the same diff.
The entry also records `registeredAt` (the real time), `reason` (`base-change`) and `fromBase`.
The log line names the old and new base, the patch-id, the carried time and the new registration time.
If the base moved between the check and the change and the patch-id then differs, the function throws after the change and keeps no request.

GitHub can dismiss an approval when the base changes. The module does not turn that setting off.
The owner then approves once more, and that approval is later than the original request, so the merge accepts it.

```powershell
Set-GhAppPullRequestBase -Number 7 -NewBase main -ExpectedHeadSha '<HEAD_SHA>' -Worktree . -LogPath .\base.log
```

## Merge-GhAppApprovedPullRequest

This function processes PR numbers in the caller's order.
Every number must be a positive integer, given as an integer or as a decimal string. A `[char]` such as `'f'` (which PowerShell would convert to 102), a double, a bool, `0` or a negative number stops the call before any request.
Every number must also have an entry in the review ledger of this repository. If one has none, the call stops before it reads or merges any PR of the batch.
It skips closed or merged PRs.
It stops the batch at the first unsafe operation or failed request.

The 10-05 rule preserves approval after a clean merge of the base branch, once required checks pass.
Manual conflict resolution requires owner approval and a new review request.
GitHub can move a review's `commit_id` to a newer head, so that field cannot prove which head the owner reviewed.
The module trusts the head recorded when the session sent the PR to the owner.

All three approval conditions must hold:

1. The latest appended ledger entry for this owner, repository, and PR supplies requested head S and request time T.
2. The owner's latest state-changing review is `APPROVED` and was submitted strictly after T. Submission time orders reviews; review IDs break ties. `COMMENTED` reviews do not change approval. `CHANGES_REQUESTED` and `PENDING` block merging. So does `DISMISSED`. The approval's `commit_id` must also be S or a proven merge after S. T comes from this machine's clock, so this binding stops an approval of an older head from counting when the clock runs behind GitHub.
3. Walking the current head H along first parents reaches S within 20 commits. Every later commit has exactly two parents, and its second parent is contained in the current PR base. The base branch name must still match the request. One exception: when the request holds a `patchId`, H is S, and the patch-id of H against the current base is the same, a changed base name is accepted. A rebase has its own proof, under “Reusing an owner approval once”.

Every merge after the review request is recomputed with `git merge-tree --write-tree P1 P2`.
It must report no conflicts and produce exactly the merge commit's tree.
This proof requires Git 2.38 or later; older Git stops with a clear message.
A blob comparison is not enough: a conflict resolved wholly to the base's file can match its blob and mode, while a conflict resolved wholly to the first parent can leave an empty diff.
Both resolutions still require owner approval.

### Reusing an owner approval once

An owner approval counts once more when the history changed and the content did not.
The case is a **rebase**: H is not S and is not a clean merge chain from S. The approved commit A is the `commit_id` of the owner's approval.
All of these must hold:

1. The request holds a `patchId`, and the patch-id of H against the current base is the same. This is only a screen: `git patch-id` ignores white space and line numbers.
2. A is S, or A passes the clean merge proof from S (the history the owner saw).
3. The tree of A merged into the current base is exactly the tree of H merged into the current base (`git merge-tree --write-tree`). The tree id covers every byte, path and mode. A conflict on either side stops the merge.

A request without `patchId` keeps the old rule: a rebase needs a new approval.
A dismissed approval never counts. `DISMISSED` blocks the merge, whatever the dismissal text says.

The merge spends the approval. The module writes the record only after the merge is confirmed, so a stopped merge spends nothing.
The record goes below the request it belongs to:
`{"kind":"reuse","owner":...,"repo":...,"number":...,"mode":"tree-equal","requestedAt":T,"oldHead":S,"newHead":H,"approvalId":...,"approvalCommit":A,"patchId":...,"reusedAt":...}`.

- A record only restricts. It never lets a head pass. Every head is proven again from the request, the approval and the content.
- A record binds to the request by `oldHead` and `requestedAt`. A record that does not match the latest request is ignored.
- A rebase to another head with an approval that a record already spent stops: `owner approval <id> was already reused for <head>; a new owner approval is required`.
- A different patch-id stops with a message that asks for a new review request. So does a head whose merged tree differs from the approved commit's, for example a change of white space only.
- One merge or `Enable-GhAppOwnerAutoMerge` call per PR runs at a time. A lock file next to the ledger (`<ledger>.<owner>_<repo>_<number>.lock`) makes a second call stop with `another merge or registration of this pull request is running`.

The merge log adds `#N owner approval <id> reused from <S> (tree-equal); merged head <H>`.

The proof holds for one base, and the GitHub merge API binds only the head. So a reuse merge narrows the window, and does not close it:

- Right before it sends the merge, the function reads the pull request again. If the base is not the one that the proof used, it stops with `the base branch moved after the reuse proof`. The merge is not sent and nothing is spent. Make a new proof or ask for a new approval.
- After the merge, it compares the tree of the merge commit with the tree of "proven base + merged head". A difference is logged as `TREE MISMATCH after reuse`, a warning is written, and the result has `TreeMismatch = $true`. The merge cannot be undone and the approval is spent, so tell PC-Commander.
- The function returns one object per merged PR: `Number`, `Head`, `MergeCommit`, `Reused`, `TreeMismatch`.
- Known limitation: the base can still move between the last read and the merge. No server-side precondition on the base exists.

A ledger entry with an unknown `kind` for the PR stops the merge, because an older reader would not know what it means.

`-Worktree` is mandatory and names a local clone with complete history.
The module fetches the needed commit objects from the configured repository using the owner's normal Git credentials.
It leaves local refs, `FETCH_HEAD`, the index, and working files untouched.
Recomputation writes tree objects into the clone's object database.
A non-merge commit after S, an unrelated second parent, a changed merge tree, or a longer walk stops merging.

For `BEHIND`, the App calls `PUT pulls/{n}/update-branch` with `expected_head_sha` equal to H.
It makes at most three updates per PR.
Update failure or `DIRTY` stops with “manual resolution requires owner approval”.
After an update, the module proves the new head and waits for its required checks.

The function waits for required checks and a clean merge state.
A repository can have no required checks. Then `gh pr checks --required` prints nothing, says `no checks reported on the '<branch>' branch` (gh 2.92.0; older wording: `no required checks reported on the '<branch>' branch`) and exits 1. The function treats exactly that answer as a state, not a failure: it reads all checks of the head instead.
The match is the whole message, case-sensitive, with exit code 1. Text before or after it, a second line, another exit code or another case is a failure.
Any other failure with no list (a failed login, a lost network, an unknown message) stops the merge with `HTTP unknown`, the gh exit code and the start of gh's error text, in both calls. It never counts as “no checks”.
Failed or cancelled checks among them stop the merge (`checks failed`), and pending ones are waited for.
When the head has no check at all (the same message in the second call), the function does not release it on `CLEAN` alone.
A head with no check yet can belong to a repository whose workflow has not started.
So the function releases it only for a repository with no CI: `GET actions/workflows` reports `total_count` 0, and the head has no commit status and no check run (both `total_count` 0).
If any of these is not 0, or a call does not report a count, the function waits and reads again, until the timeout.
A call that fails stops the merge with `HTTP unknown`. It never counts as “no CI”.
The release does not weaken any other check: the owner approval, the registered head, the ledger time, the head, conflicts and review threads all still apply.
A release for no CI writes `no CI in repository` to the merge log, and the result object has `NoCi` set to `True`.
The review ledger is not changed. It holds the approval proof, and its reader rejects an unknown entry kind.
It rechecks the ledger, approval, and history after checks before merging with `sha` equal to H.
Failed or cancelled checks stop the batch.
The default timeout is 1,200 seconds, and the default poll interval is 15 seconds.
Use `-TimeoutSeconds` and `-PollSeconds` to change those limits.

Branch deletion after a merge is opt-in through `-DeleteBranchPrefix`.
Without it, every head branch is kept, including release branches, and the function prints a warning for each kept branch.
Delete such a branch later with `Remove-GhAppMergedBranch`.
Pass only a branch category that the owner has authorized for deletion.
Before deleting any other branch, send its name and head to the owner for confirmation.
With it, the function deletes the head branch only when all of these hold:

- the branch name starts with the prefix;
- the branch is not `main` or the PR base;
- its ref still matches the merged head;
- the PR base contains that head.

The caller supplies an existing directory for `-LogPath`.
The function appends UTC timestamps, head SHAs, merge SHAs, and branch outcomes.
Its approval record reads `#N review requested at <S>; approved <time>; merged head <H>; differences only from <base>`.
It also logs the last GraphQL timeline `PullRequestCommit` before the approval as an observation only.
That observation never allows a merge: commit times can predate pushes. An unavailable timeline is logged as unavailable.

```powershell
Merge-GhAppApprovedPullRequest -Numbers 7,8 -Worktree . -LogPath .\merge.log -DeleteBranchPrefix 'feature/'
```

## Merge-GhAppTierBPullRequest

This function merges one tier B pull request. The owner does not approve a tier B pull request, so the tool proves every condition itself and refuses when one fails.
`-Number` must be a positive integer, given as an integer or as a decimal string. Any other value, such as a `[char]`, stops the call before any request.
It needs no review request and no owner approval. It reads the PR, its reviews, its workflow runs, its files and its review threads.

The tool refuses unless all of these hold:

1. The repository is in the tier B list inside the module, and the base branch matches the list entry. The list holds the freeform helper, the replay tool, the development branches `X.Y.x` of the combiner and its current development base `1.3.0`, `main` of Core, and `main` of nvt-testdata. Any repository outside the list is refused before a call is made. For Core the tier check (`pr-tier.ps1` in the commander tools) decides what counts as B. Since the owner's decision of 2026-11-06 08:24 ("anything that is not UI or a new feature does not need my approval"), B is bug fixes and refactors in `src`, tests, documents, other tools and debt files that only decrease. A is UI, new features, the approval mechanism itself, a looser guard, ratchet or baseline, and version or release files. For Core the module also keeps a path floor of its own, because the tier check is outside this repository. A PR that changes, or renames away from, a path of these groups is refused with `Paths: <file> is a protected path of <repo>; only the owner approves a change there`, whatever the tier check said (`$script:CoreProtectedPathGroups` names them):
   - UI files: `.axaml`, `.xaml` and `.axaml.cs`; under `src` and `examples`, any `Views`, `Theme` or `Icons` folder, image files (`.png`, `.jpg`, `.gif`, `.svg`, `.ico`, `.icns`, `.webp`, `.bmp`) and font files (`.ttf`, `.otf`, `.woff`); and `src/Nvt.Core.Fonts/`;
   - the public API lists `PublicAPI*.txt` (a new feature adds to them);
   - the approval mechanism and the guard code: `tools/gh-app/`, `tools/repo-checks/`, `actions/` (the shared CI actions), `.github`, `.agents`, `.claude`, `.codex`, `scripts/` (the pack script);
   - `eng`, except the two named debt ledgers `eng/code-health/baseline.json` and `eng/code-health/test-debt.json`. `seam-owners.json`, policy files, schemas and any other file are A;
   - project and build files: `.sln`, `.slnx`, `.csproj`, `.props`, `.targets`, `.ruleset`, `.globalconfig`, `.rsp`, `.slnf`;
   - repository files: `Directory.*`, `global.json`, `nuget.config`, `packages.lock.json`, `.editorconfig`, `.gitattributes`, `.gitignore`, `.gitmodules`, `CODEOWNERS`, `VERSION`, `AGENTS.md`, `CLAUDE.md`, `CONTRIBUTING.md`, `SECURITY.md`, `LICENSE*`;
   - test infrastructure: `tests/approval-check/` (the required self-test) and `tests/Nvt.Core.TestSupport/` (a packed library);
   - every path under `tests/` whose name has `guard`, `baseline`, `ratchet`, `contract`, `publicapi` or `publicsurface` (this holds the Theme contract tests and their baseline XML, and the tests that pin the exported API);
   - any `Architecture/` folder outside `docs/`;
   - `docs/governance/` and `adr` folders at any depth.
   The two debt ledgers may only lose lines: a ledger that gains a line, or is added, removed or renamed, is refused with `is a debt ledger and gains lines or is added, removed or renamed`.
   The module also proves that the file list is complete. It reads the file count of the PR and refuses (`Files: ...`) when the count is more than 3,000 or differs from the number of files listed, because GitHub lists at most 3,000 files.
   Ordinary `src` code, the other tools, tests, documents and `CHANGELOG.md` are not in the floor. The tier check judges a release by its title (`release:` or `type(release):`). The other repositories have no floor.
   nvt-testdata holds the Golden and test inputs (owner Q278, 2026-12-15). There every file of the PR must be added or modified. A removed or renamed file, or a file with any other status, is refused with `Files: <file> (<status>) is not an added or modified file; in <repo> only the owner approves removing or renaming data`, because deleting data needs the owner first. No parameter skips this. The module proves that the file list is complete in the same way as for Core.
   nvt-testdata has no workflow. Condition 5 then passes only when the head also has no commit status and no check run, the rule of `Get-GhAppPullRequestReadiness` for every repository. Once any run exists, the latest run of every workflow must succeed.
2. The PR is open, ready (not a draft) and written by the App.
3. The head is the head that `-ExpectedHeadSha` names.
4. The [`ReviewRecord` check](#get-ghapppullrequestreadiness) passes with the default pattern or `-ReviewRecordPattern`. Supply `-Worktree` to allow a record to carry over clean base merges.
5. The latest run of every workflow for the head completed with success. An older failed run does not count.
6. No review thread is unresolved. A thread count that cannot be read refuses the merge.
7. The merge state is `CLEAN`. This is stricter than `Get-GhAppPullRequestReadiness`, which also accepts `BLOCKED`.

A refusal lists every failed condition in one message. Just before the merge the tool reads the PR once more. If the head, the base or the state moved, it refuses.
The merge names the head as `sha`, so GitHub rejects the merge if the head changed. The tool does not delete the branch unless `-DeleteBranchPrefix` matches.

Each merge appends one line to `tier-b-merges.jsonl`. The file sits in the same folder as the review ledger and holds the repository, PR number, head, base, merge commit, UTC time, the App login, the operator's account name, the basis, and the names of the workflows that passed.
If the line cannot be written after the merge, the error names the merge commit. `-LogPath` receives the same kind of log lines as `Merge-GhAppApprovedPullRequest`.

```powershell
Merge-GhAppTierBPullRequest -Number 7 -ExpectedHeadSha $head -LogPath .\merge.log
```

## Remove-GhAppMergedBranch

This function deletes the head branch of a merged PR. Use it when the merge ran without `-DeleteBranchPrefix`, or when the branch was kept on purpose until the owner agreed to delete it.
It has the same conditions as the deletion after a merge, plus two checks of its own:

- the PR is merged;
- the PR head equals `-ExpectedHeadSha`, so write down the branch head before you delete.

`-BranchPrefix` is required and must be nonempty. The branch name must start with it, so pass the full branch name when you mean one branch.
The branch must not be `main` or the PR base, its ref must still match the merged head, and the PR base must contain that head.
The function logs the outcome to `-LogPath` like the merge, and returns `Number`, `Branch`, `Deleted` and `Reason`.

GitHub has no ref delete that names the expected SHA. The function gets the App token first, because the token helper can take seconds and retry. It then reads the ref again and keeps the branch when it moved (`Reason` is `ref changed before delete`).
After the token is ready, only that last read and the comparison come before the delete. The delete is never retried. A push between that read and the delete is still lost with the branch, and the code cannot close that gap. The same holds for the deletion after a merge.

```powershell
Remove-GhAppMergedBranch -Number 7 -ExpectedHeadSha '<MERGED_HEAD_SHA>' -LogPath .\merge.log -BranchPrefix 'docs/release/record-0.9.5'
```

## Close-GhAppPullRequest

This function adds the comment before closing the PR.
A comment failure prevents closing.
Branch deletion requires `-DeleteBranch` and a nonempty `-BranchPrefix`.
The branch must start with that prefix, stay at the checked head, and differ from the base branch and `main`.
A prefix mismatch stops before the comment or close request.
Use this option for the module's own test branch.

```powershell
Close-GhAppPullRequest -Number 7 -CommentFile .\close-comment.txt `
    -DeleteBranch -BranchPrefix 'test/gh-app/'
```

## Invoke-GhAppRead

This function uses the owner's saved GitHub CLI login without invoking the App helper.
Sign in as the owner through normal GitHub CLI setup first.
The function removes inherited token overrides from its child environment.
It permits PR views, lists, checks, issue views and lists, repository views, and repository-scoped REST GET requests.
It rejects write commands, GraphQL, extensions, aliases, browser launches, other hosts, and other repositories.
It rejects API input files and fields because those flags can select POST.
It excludes advanced search flags.
Pass command arguments as a string array.
PR and issue identifiers must be numbers.

```powershell
Invoke-GhAppRead -Arguments @('pr', 'view', '7', '--json', 'state,headRefOid')
```

## What the App cannot do

The installation has no `actions: write` permission.
A request to re-run a workflow or a job returns `HTTP 403`. Do not try it.
A failed run on a head cannot be repaired from here. The owner re-runs it, or the PR gets a new head.
`Get-GhAppPullRequestReadiness` judges the latest run of each workflow, so an old failed run that a newer run replaced does not block a PR.

## Token rules

- The module reads the config file, review ledger, and caller-supplied body files.
- The module never reads private keys or DPAPI contents.
- Only the owner-installed helper obtains installation tokens.
- Each write receives a fresh token in memory.
- Only one `gh` child receives that token through `GH_TOKEN`.
- The parent environment never receives the App token.
- Request bodies travel through stdin, without temporary payload files.
- Captured output replaces an accidentally echoed token with `[redacted]`.
- Captured error text reaches callers and the merge log only in the three unknown cases below.
- Process and API failures report `HTTP <status> <API path>`. A helper failure adds only the helper's exit code.
- The config file, review ledger, helper, DPAPI file and `gh` must all be outside every repository.
- An unavailable HTTP status appears as `unknown`.
- Three unknown cases add `: ` and the first 300 characters of what gh printed:
  - gh fails and prints no HTTP status: its error text.
  - gh answers with output that is not JSON: `(output is not JSON)` and that output.
  - `gh pr checks` fails with no list: `(gh exit <code>)` and its error text.
- Other unknown failures add nothing. Examples are a token helper failure and a missing gh.
- Before that, the App token and any other GitHub token pattern become `[redacted]`, and line breaks become spaces.
- A read retries up to three attempts, after 2 and 4 seconds, when its status is unknown, 429 or 5xx. After the third failure the message ends with `(after 3 attempts)`.
- A write never retries, because GitHub may have applied it. Examples are comments, ref updates, branch updates and merges.
- A write still retries its App token request up to three attempts. That step fails before gh starts, so nothing reaches GitHub.
- Every write targets the configured repository on GitHub.com. The only exception is `New-GhAppRepository`, which creates a new repository of the configured owner.

## Sources and intentional differences

The module replaces per-repository copies of the same behavior:

| Source | Replaced by |
| --- | --- |
| Core maintainer scripts for branch push, PR creation and approved merge (not in this repository) | `Push-GhAppBranch`, `New-GhAppPullRequest`, `Merge-GhAppApprovedPullRequest` |
| NFC `nvt_fw_combiner` at `36754c99fc81949f09015df8bf9ce0bd622d6af0`, `docs/handoff/1.1.13/g0-scripts/Invoke-NfcGh.ps1` | the private `gh` runner and `Invoke-GhAppRead` |
| NFC `tools/post_review.py` | `Add-GhAppReviewRecord` |

These differences are intentional:

- `Invoke-GhAppRead` returns UTF-8 text without trailing line breaks. The NFC runner returned raw bytes. The supported reads return JSON or text only.
- A merge uses the latest external review request and an owner approval submitted after it. Review `commit_id` and the GraphQL timeline cannot authorize a merge. A later COMMENTED review does not cancel approval.
- The Core merge script accepted any approval on the head. The module stops when the latest state-changing owner review is CHANGES_REQUESTED, DISMISSED, or PENDING. 
- The 10-05 rule allows only proven clean base merges after the recorded head. The module proves first-parent history and recomputes every merge with Git 2.38 or later using `merge-tree`.
- The module updates a behind branch at most three times, rechecks required checks and approval, and deletes a merged branch only with a prefix. The Core script always deleted the merged branch.
- Sessions record review requests with `Request-GhAppOwnerReview` before relying on an owner approval.
- Review records are always COMMENT reviews pinned to the expected head.

An adopting repository compares its old script output with these functions before it retires the old copy.
It compares the API calls, request bodies, log lines and stop messages for the same synthetic pull requests.

## Switch an existing repository

Adopt the shared interface in a later repository change.
This addition leaves the existing scripts intact.

1. Have the owner install the helper and create the external repository config.
2. Import this module and the repository config in the repository's entry script.
3. Replace branch pushes with `Push-GhAppBranch`.
4. Replace PR creation and description edits with the matching PR functions.
5. Replace comments and review records with their matching functions.
6. Record heads sent to the owner with `Set-GhAppPullRequestReady` or `Request-GhAppOwnerReview -Worktree`; change a base only with `Set-GhAppPullRequestBase`; replace approved merges with `Merge-GhAppApprovedPullRequest` and supply `-Worktree`.
7. Use `Invoke-GhAppRead` for supported owner-authenticated reads.
8. Run offline tests and review the adoption before retiring old copies.

Keep repository policy, body generation, and caller-selected runtime file locations in the adopting repository.
Keep helper paths, App identifiers, and credentials out of public source files.

## Run offline tests

Run this exact command from the repository root:

```powershell
pwsh -NoProfile -NonInteractive -File .\tools\gh-app\tests\Invoke-GhAppTests.ps1
```

The runner starts a separate process after removing GitHub, Git credential, and vault environment overrides.
It requires installed Pester 3.4.0 and the Windows .NET Framework C# compiler.
It compiles a fake `gh.exe` and puts that executable first on PATH.
The fake records arguments, request bodies, and redacted environment values.
An equality flag proves that the child received the fake App token without recording the token.
The fake helper never reads credentials or calls GitHub.
Local Git object fixtures cover binary data, Unicode filenames, modes, deletions, and merge parents.
Review fixtures cover external ledger records, approval timing, repeated branch updates, clean merge recomputation, altered merge trees, conflicts resolved wholly to either parent, and the 20-commit limit.
The runner removes its temporary directory after execution.

Exit code `0` means all executed tests passed.
Exit code `1` means a test or test block failed.
Exit code `2` means the runner could not execute a valid supported suite.

Endpoint behavior follows the [GitHub pull request API](https://docs.github.com/en/rest/pulls/pulls).
Required check polling uses the [GitHub CLI check command](https://cli.github.com/manual/gh_pr_checks).
Clean merge recomputation follows [Git merge-tree](https://git-scm.com/docs/git-merge-tree).
Timeline observations use the [GitHub GraphQL pull request schema](https://docs.github.com/en/graphql/reference/pulls).
