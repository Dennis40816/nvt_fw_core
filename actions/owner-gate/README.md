# Owner gate

This composite action writes the commit status `governance / owner-gate`.
A branch ruleset requires that status. GitHub auto-merge then merges a pull request only after the owner approves it.

The action never merges, pushes or checks out a pull request.

## How a pull request merges

1. `Request-GhAppOwnerReview` records the head in the local review ledger.
2. `Enable-GhAppOwnerAutoMerge` ([gh-app](../../tools/gh-app/README.md)) turns off auto-merge left from an earlier registration, comments the registration, adds the label `owner-review`, waits for the gate to hold the head, and turns on auto-merge as the App.
3. The owner approves the pull request on GitHub.
4. The gate reports `success`. GitHub merges once every other required check passes.

GitHub merges as the App that turned on auto-merge, so the push to the base branch starts its workflows.
A merge made with `GITHUB_TOKEN` would not.

## What the status says

A pull request that the App never registered passes: it has no registration comment of the App, and the App never added the label `owner-review`.
A label that someone else adds registers nothing.

A registered pull request passes only when all of these hold. Otherwise the status stays `pending` and its description says why.

- The pull request is open, not a draft, and still targets the registered base.
- The latest approving, rejecting or dismissed review of the owner is an approval.
- The approval is newer than the registration comment. Both times come from GitHub.
- The head is the registered head, or only clean merges of the base were added on top of it.
- The approved commit is one of those commits.
- No review thread is unresolved. Where the base ruleset requires thread resolution, GitHub checks this and the gate does not.
- Every pull request named after `Merge after` on a line of the description has merged.

While it waits for the approval, the status reads `Waiting for owner approval (registration <comment ID>)`.

The registration is the latest comment of the App that ends with:

```text
<!-- owner-gate head=<40-character SHA> base=<branch> -->
```

A registration stays registered. Removing the label or deleting the comment leaves the status `pending`,
because GitHub keeps the event that records the App adding the label. Register again to continue.

A status belongs to a commit, not to a pull request. When several open pull requests have the same head, the status passes only when each of them passes.
After the waiting one closes, edit the other one or rerun its gate.

When the owner approves and the pull request still cannot merge, the gate comments one line with the reason.

## Add it to a repository

The ruleset must take the status from GitHub Actions (integration ID `15368`).
Add the caller to every protected base branch before the ruleset requires the status.
Add every check that must pass before a merge to the ruleset too: auto-merge waits only for required checks.

```yaml
name: owner-gate

on:
  pull_request:
    types: [opened, synchronize, reopened, ready_for_review, edited, labeled, unlabeled, closed]
  pull_request_review:
    types: [submitted, edited, dismissed]

permissions: {}

jobs:
  evaluate:
    name: owner-gate / evaluate
    # A fork has a read-only token and cannot write the status.
    if: github.event.pull_request.head.repo.full_name == github.repository
    runs-on: ubuntu-latest
    # One writer at a time per pull request, so that an older run cannot write after a newer one.
    concurrency:
      group: owner-gate-${{ github.event.pull_request.number }}
      cancel-in-progress: false
      queue: max
    permissions:
      contents: read
      pull-requests: write
      statuses: write
    outputs:
      refresh: ${{ steps.gate.outputs.refresh }}
    steps:
      - id: gate
        uses: Dennis40816/nvt_fw_core/actions/owner-gate@<full commit SHA>
        with:
          app-login: <app name>[bot]

  refresh:
    name: owner-gate / refresh checks
    needs: evaluate
    if: needs.evaluate.outputs.refresh == 'true'
    runs-on: ubuntu-latest
    permissions:
      actions: write
      pull-requests: read
    steps:
      - uses: Dennis40816/nvt_fw_core/actions/owner-gate@<full commit SHA>
        with:
          mode: refresh
          app-login: <app name>[bot]
          refresh-workflows: authority.yml,approval.yml
```

- Keep the job names different from `governance / owner-gate`. A job name is a check name.
- Keep one `concurrency` group per pull request, keyed by the pull request number. Runs of one pull request then still run one at a time, in the order they joined the queue. That order can differ from the order of the events, so each run judges the live state of the pull request, not the state in its event.
- Do not key the group by the head SHA. Two events of one pull request can carry different heads, and both write the status of the current head.
- Runs of different pull requests can now write at the same time. Two cases touch another pull request: two open pull requests with the same head share one status, and a merged pull request re-evaluates the pull requests that name it in `Merge after`. In both cases each run reads the live state again after it writes and rewrites a changed result, and it fails towards pending. Callers that run groups per pull request need a version of this action that judges again the heads a run left (from #379). A single repository-wide group avoids even that short overlap, but every run then waits for the runners of all the others.
- Keep `queue: max`. Without it GitHub keeps only the newest waiting run of a group and cancels the others. Some runs do work that only their event starts. A run after a merge re-evaluates the pull requests that name the merged pull request in `Merge after`. A run after an owner approval comments the reason when the pull request still cannot merge. A cancelled run loses that work. With `queue: max`, GitHub holds up to 100 waiting runs and cancels the ones beyond that.
- Keep the group on the job, not on the workflow. A skipped job takes no place in the queue.
- Do not add a checkout step. The job has a write token.
- Do not use `pull_request_target`. From 2026-12-02 GitHub blocks it by default in public repositories.

## Refresh mode

Some approval checks fail on purpose before the approval, and GitHub keeps that failed run on the commit.
Refresh mode reruns the failed jobs of a listed workflow only when a later run of the same workflow passed on the same commit.
It never reruns a failure that nothing replaced. List approval workflows only, not tests.

## Inputs and outputs

| Input | Default | Meaning |
| --- | --- | --- |
| `mode` | `evaluate` | `evaluate` writes the status. `refresh` reruns replaced failures. |
| `app-login` | required | Login of the App whose registration comments count. |
| `owner-login` | repository owner | Login of the owner whose approval counts. Set it for an organization repository. |
| `refresh-workflows` | empty | Workflow file names that `refresh` may rerun. |
| `token` | `github.token` | Token of the job. |

The output `refresh` is `true` when a registered pull request passes.

## Limits

- The ruleset takes the status from GitHub Actions. Any workflow of the repository with `statuses: write` can therefore write it. Give that permission only to jobs that run no pull request code, check this before the ruleset requires the status, and treat every workflow change as an approval change.
- A pull request runs its own version of the workflows. One that changes a workflow can therefore write the status for itself, before any approval. Only people and apps that may push workflow files can do this.
- The gate runs for no pull request of a fork. Unless the same commit already has the status from another pull request, a ruleset that requires it blocks the fork's merge.
- Merging a pull request of a fork re-evaluates nothing. A pull request that names it after `Merge after` stays `pending` until it is edited or its gate is rerun.
- A pull request with conflicts starts no `pull_request` run of its own. Until another run writes a status, its head keeps the status it had and a new head has none. So a head that passed before the registration can still show `success`. While it does, `Enable-GhAppOwnerAutoMerge` does not turn auto-merge on, because it waits for the gate to hold the head.
- A head commit whose message holds a skip instruction such as `[skip ci]` starts no `pull_request` run of its own. A new head with it has no status until another run writes one, for example after a review.
- The gate holds auto-merge. It does not restrict someone who can already merge or change the ruleset.
- Auto-merge stays on when the head moves, and a commit keeps its status. Push only new commits to a registered branch. Never move it to a commit that was already the head of a pull request.
- Only pull requests of the same repository can be registered.
- Register from one machine. The lock that keeps two registrations apart is a file next to the local ledger.
- Where the base ruleset does not require thread resolution, resolving a thread starts no workflow. Approve again after resolving it.

- Public repositories only: the history check fetches the repository without credentials. A private repository stays `pending` once the head moves.
- Only clean merges of the base keep an approval. After a rebase, register the pull request again.
- At most 20 base merges on top of the registered head.
- GitHub reads the caller from the pull request's merge commit for both events. Review every change to the caller as an approval rule.
- Auto-merge does not update a branch that is behind its base, does not delete the branch and writes no local merge log.

## Tests

```shell
python -B -m unittest discover -s tests/owner-gate
```

`PinnedActionTests` checks the caller in `.github/workflows/owner-gate.yml`. It must pin a commit of `origin/main` whose `action.yml` and `owner_gate.py` equal the tested files.
The test reads the pinned commit and `origin/main` from Git, so run it in a clone with the full history.
CI runs these tests in the `shared-ci / approval-check self-test` job on every pull request and every push to main.

A change to the action takes two pull requests:

1. The first pull request changes `actions/owner-gate`. Its test passes while `origin/main` still equals the pin.
2. Merge a second pull request right after it. It changes the pin in `.github/workflows/owner-gate.yml` to the new main commit. The test message names the line and the SHA.

Between the two merges the pin is behind main. The test then fails on each pull request that changes the caller or `actions/owner-gate`, and only warns on the others.
