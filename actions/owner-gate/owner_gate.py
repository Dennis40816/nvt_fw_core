"""Report the owner-gate commit status of a pull request; stdlib only.

The status is the required check that holds GitHub auto-merge back until the owner approves. A pull request that
the App has not registered for owner review passes. A registered one passes only when the owner's latest review
approves it after the registration, on the registered head or on a clean merge of the base into that head.
This program merges nothing. See README.md next to this file.
"""

from __future__ import annotations

import argparse
import datetime as dt
import itertools
import json
import os
from pathlib import Path, PurePosixPath
import re
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
from typing import Any

CONTEXT = "governance / owner-gate"
LABEL = "owner-review"
PER_PAGE = 100
MAX_CHAIN = 20
WAITING = "Waiting for owner approval"
REGISTRATION = re.compile(r"(?m)^<!-- owner-gate head=([0-9a-f]{40}) base=(\S+) -->\s*$")
HTML_COMMENT = re.compile(r"<!--.*?-->", re.DOTALL)
MERGE_AFTER = re.compile(r"(?i)\bmerge\s+after\b(.*)")
REFERENCE = re.compile(
    r"https://github\.com/(?P<url_repo>[\w.-]+/[\w.-]+)/pull/(?P<url_number>\d+)"
    r"|(?<![\w/.-])(?P<repo>(?:[\w.-]+/)?[\w.-]+)?#(?P<number>\d+)")
THREADS = (
    "query($owner:String!,$repo:String!,$number:Int!,$cursor:String){repository(owner:$owner,name:$repo){"
    "pullRequest(number:$number){reviewThreads(first:100,after:$cursor){nodes{isResolved} "
    "pageInfo{hasNextPage endCursor}}}}}")


class GateError(Exception):
    pass


class Api:
    """GitHub REST and GraphQL calls with the workflow token."""

    def __init__(self, repository: str, token: str, url: str = "https://api.github.com"):
        self.repository, self.token, self.url = repository, token, url.rstrip("/")

    def send(self, method: str, url: str, body: dict | None = None) -> Any:
        headers = {"Accept": "application/vnd.github+json", "User-Agent": "owner-gate",
                   "X-GitHub-Api-Version": "2022-11-28", "Authorization": f"Bearer {self.token}"}
        data = None if body is None else json.dumps(body).encode("utf-8")
        request = urllib.request.Request(url, data=data, headers=headers, method=method)
        try:
            with urllib.request.urlopen(request, timeout=30) as response:
                payload = response.read()
        except (urllib.error.URLError, OSError) as error:
            raise GateError(f"{method} {url} failed: {error}") from error
        try:
            return json.loads(payload) if payload else None
        except ValueError as error:
            raise GateError(f"{method} {url} returned invalid JSON") from error

    def get(self, path: str, repository: str | None = None) -> Any:
        return self.send("GET", f"{self.url}/repos/{repository or self.repository}/{path}")

    def pages(self, path: str) -> list:
        items: list = []
        joiner = "&" if "?" in path else "?"
        for page in range(1, 101):
            batch = self.get(f"{path}{joiner}per_page={PER_PAGE}&page={page}")
            if not isinstance(batch, list):
                raise GateError(f"{path} did not return a list")
            items += batch
            if len(batch) < PER_PAGE:
                return items
        raise GateError(f"{path} has too many pages")

    def post(self, path: str, body: dict | None = None) -> Any:
        return self.send("POST", f"{self.url}/repos/{self.repository}/{path}", body)

    def unresolved_threads(self, number: int) -> int:
        owner, repo = self.repository.split("/")
        cursor, unresolved = None, 0
        for _ in range(100):
            data = self.send("POST", f"{self.url}/graphql", {"query": THREADS, "variables": {
                "owner": owner, "repo": repo, "number": number, "cursor": cursor}})
            if not isinstance(data, dict) or data.get("errors"):
                raise GateError("the review threads could not be read")
            threads = data["data"]["repository"]["pullRequest"]["reviewThreads"]
            unresolved += sum(1 for node in threads["nodes"] if node["isResolved"] is not True)
            if not threads["pageInfo"]["hasNextPage"]:
                return unresolved
            cursor = threads["pageInfo"]["endCursor"]
        raise GateError("the pull request has too many review threads")


class History:
    """Proves that a head is a registered head with only clean base merges on top. Nothing is checked out."""

    def __init__(self, remote: str):
        self.remote = remote

    @staticmethod
    def git(directory: str, *arguments: str, allowed: tuple[int, ...] = (0,)) -> subprocess.CompletedProcess:
        result = subprocess.run(["git", "-C", directory, *arguments], capture_output=True, text=True, check=False)
        if result.returncode not in allowed:
            raise GateError(f"git {arguments[0]} failed: {result.stderr.strip()[:200]}")
        return result

    def clean_chain(self, head: str, registered: str, base: str) -> list[str] | None:
        """The commits from head back to registered, both included, or None when anything else was added."""
        if head == registered:
            return [head]
        with tempfile.TemporaryDirectory() as directory:
            self.git(directory, "init", "--quiet", "--bare")
            self.git(directory, "fetch", "--quiet", "--no-tags", self.remote, head, registered, base)
            chain, current = [], head
            while current != registered:
                parents = self.git(directory, "rev-list", "--parents", "-n", "1", current).stdout.split()
                if len(chain) >= MAX_CHAIN or len(parents) != 3:
                    return None
                first, second = parents[1], parents[2]
                if self.git(directory, "merge-base", "--is-ancestor", second, base, allowed=(0, 1)).returncode:
                    return None
                # A conflict exits 1. A hand edit gives a tree that differs from the automatic merge.
                merged = self.git(directory, "merge-tree", "--write-tree", first, second, allowed=(0, 1))
                tree = self.git(directory, "rev-parse", "--verify", f"{current}^{{tree}}").stdout.strip()
                if merged.returncode or merged.stdout.split("\n", 1)[0].strip() != tree:
                    return None
                chain.append(current)
                current = first
            return chain + [registered]


class Result:
    def __init__(self, head: str, passed: bool, registered: bool, reason: str):
        self.head, self.passed, self.registered, self.reason = head, passed, registered, reason

    @property
    def state(self) -> str:
        return "success" if self.passed else "pending"


def moment(value: str) -> dt.datetime:
    return dt.datetime.fromisoformat(value.replace("Z", "+00:00"))


def registration(comments: list, app_login: str) -> tuple[str, str, dt.datetime, int] | None:
    """The latest registration the App posted: (head, base, server time, comment ID)."""
    found = []
    for comment in comments:
        if (comment.get("user") or {}).get("login") != app_login:
            continue
        match = REGISTRATION.search((comment.get("body") or "").replace("\r\n", "\n"))
        if match:
            # An edited comment counts from its edit, so an edit can only push the required approval later.
            stamp = max(moment(comment["created_at"]), moment(comment.get("updated_at") or comment["created_at"]))
            found.append((stamp, comment["id"], match.group(1), match.group(2)))
    if not found:
        return None
    stamp, comment_id, head, base = max(found)
    return head, base, stamp, comment_id


def merge_after(body: str, repository: str) -> list[tuple[str, int]]:
    """Every pull request named after the words "merge after" on the same line."""
    owner = repository.split("/")[0]
    needed: list[tuple[str, int]] = []
    for line in HTML_COMMENT.sub("", body or "").splitlines():
        found = MERGE_AFTER.search(line)
        if not found:
            continue
        for match in REFERENCE.finditer(found.group(1)):
            if match.group("url_number"):
                item = (match.group("url_repo"), int(match.group("url_number")))
            else:
                name = match.group("repo") or repository
                item = (name if "/" in name else f"{owner}/{name}", int(match.group("number")))
            if item not in needed:
                needed.append(item)
    return needed


def evaluate(api: Api, history: History, number: int, owner_login: str, app_login: str) -> Result:
    """The verdict for the head. A status belongs to a commit, so every open pull request with that head must pass."""
    result = judge(api, history, number, owner_login, app_login)
    if not result.passed:
        return result
    for other in api.pages("pulls?state=open"):
        if other["number"] != number and other["head"]["sha"] == result.head \
                and not judge(api, history, other["number"], owner_login, app_login).passed:
            return Result(result.head, False, result.registered, f"#{other['number']} has the same head and waits")
    return result


def app_labellings(events: list, app_login: str) -> list[dt.datetime]:
    """When the App added the label. These events stay after the label or a comment is removed."""
    return [moment(event["created_at"]) for event in events
            if event.get("event") == "labeled" and (event.get("label") or {}).get("name") == LABEL
            and (event.get("actor") or {}).get("login") == app_login]


def github_enforces_threads(api: Api, base: str) -> bool:
    return any(rule.get("type") == "pull_request"
               and (rule.get("parameters") or {}).get("required_review_thread_resolution") is True
               for rule in api.pages(f"rules/branches/{urllib.parse.quote(base, safe='')}"))


def judge(api: Api, history: History, number: int, owner_login: str, app_login: str) -> Result:
    """The verdict for one pull request alone."""
    pr = api.get(f"pulls/{number}")
    head = pr["head"]["sha"]
    registered = registration(api.pages(f"issues/{number}/comments"), app_login)
    labelled_at = app_labellings(api.pages(f"issues/{number}/events"), app_login)
    # A label that someone else added registers nothing.
    if registered is None and not labelled_at:
        return Result(head, True, False, "Not registered for owner review")

    def wait(reason: str) -> Result:
        return Result(head, False, True, reason)

    if registered is None:
        return wait("The registration comment is missing; register again")
    registered_head, registered_base, registered_at, registration_id = registered
    # The ID lets the handshake of the App tell this registration from an earlier one.
    waiting = f"{WAITING} (registration {registration_id})"
    # One labelling follows each registration. Two after this comment mean that a newer comment was deleted.
    if sum(1 for stamp in labelled_at if stamp >= registered_at) > 1:
        return wait("The latest registration comment is missing; register again")
    if pr["state"] != "open" or pr.get("draft"):
        return wait("The pull request is not open and ready")
    if pr["base"]["ref"] != registered_base:
        return wait("The base branch changed after the registration")
    reviews = [review for review in api.pages(f"pulls/{number}/reviews")
               if (review.get("user") or {}).get("login", "").lower() == owner_login.lower()
               and review.get("state") in ("APPROVED", "CHANGES_REQUESTED", "DISMISSED")]
    if not reviews:
        return wait(waiting)
    latest = max(reviews, key=lambda review: (moment(review["submitted_at"]), review["id"]))
    if latest["state"] == "CHANGES_REQUESTED":
        return wait("The owner requests changes")
    if latest["state"] != "APPROVED" or moment(latest["submitted_at"]) <= registered_at:
        return wait(waiting)
    chain = [head]
    if head != registered_head:
        branch = urllib.parse.quote(registered_base, safe="/")
        base_sha = api.get(f"git/ref/heads/{branch}")["object"]["sha"]
        chain = history.clean_chain(head, registered_head, base_sha)
    if chain is None:
        return wait("The head changed after the registration; register it again")
    if latest["commit_id"] not in chain:
        return wait("The approval is on another commit; approve the registered head")
    # Resolving a thread starts no workflow. Where the ruleset requires resolution, GitHub itself holds the merge.
    if not github_enforces_threads(api, registered_base):
        unresolved = api.unresolved_threads(number)
        if unresolved:
            return wait(f"{unresolved} review thread(s) are not resolved; resolve them and approve again")
    for repository, needed in merge_after(pr.get("body") or "", api.repository):
        if not api.get(f"pulls/{needed}", repository).get("merged"):
            name = f"#{needed}" if repository == api.repository else f"{repository}#{needed}"
            return wait(f"Waiting for {name} to merge first")
    return Result(head, True, True, f"The owner approved {latest['commit_id'][:12]}")


def post_status(api: Api, head: str, state: str, description: str, run_url: str) -> None:
    body = {"state": state, "context": CONTEXT, "description": description[:140]}
    if run_url:
        body["target_url"] = run_url
    api.post(f"statuses/{head}", body)


REPAIR_ROUNDS = 12


def report(api: Api, history: History, number: int, owner_login: str, app_login: str, run_url: str) -> Result:
    """Marks the head pending, then writes a verdict that fresh reads agree with.

    Runs of different events can overlap. A success is read twice before it is written, and every writer reads
    once more after its write, so a run that read old data corrects itself.

    The head of the pull request can move during the run, and the run has then written to a head that it no longer
    judges. Another open pull request can hold that head. The run judges each such pull request again and writes
    its own verdict. A head is clean when the last write to it came from a finished judgment of a pull request
    that holds it. When the run fails or runs out of rounds, it marks every head that is not clean as pending.
    """
    last: dict[str, int] = {}
    clean: dict[str, int] = {}
    state: dict[str, str] = {}
    sequence = itertools.count(1)

    def write(head: str, new_state: str, description: str) -> None:
        last[head], state[head] = next(sequence), "unknown"  # A failed post can still have reached GitHub.
        post_status(api, head, new_state, description, run_url)
        state[head] = new_state

    def read(target: int) -> Result:
        return evaluate(api, history, target, owner_login, app_login)

    def settle(target: int, result: Result) -> Result:
        def differs(old: Result) -> Result | None:
            again = read(target)
            same = (again.head, again.state, again.reason) == (old.head, old.state, old.reason)
            return None if same else again

        for _ in range(4):
            changed = differs(result) if result.passed else None
            if changed is None:
                write(result.head, result.state, result.reason)
                changed = differs(result)
                if changed is None:
                    return result
            result = changed
        write(result.head, "pending", "The pull request kept changing; trigger the gate again")
        return Result(result.head, False, result.registered, "The pull request kept changing")

    def judge_pull_request(target: int) -> Result:
        write(api.get(f"pulls/{target}")["head"]["sha"], "pending", "Evaluating")
        final = settle(target, read(target))
        clean[final.head] = last[final.head]
        return final

    def dirty() -> list[str]:
        return [head for head in last if clean.get(head) != last[head]]

    def unconfirmed() -> list[str]:
        return [head for head in dirty() if state[head] != "pending"]

    def holders(head: str) -> list[int]:
        return [pr["number"] for pr in api.pages("pulls?state=open") if pr["head"]["sha"] == head]

    try:
        final = judge_pull_request(number)
        for _ in range(REPAIR_ROUNDS):
            others = [(head, other) for head in dirty() for other in holders(head)]
            if not others:
                return final
            judge_pull_request(others[0][1])
    except BaseException:
        close_open_heads(api, unconfirmed(), run_url)
        raise
    close_open_heads(api, unconfirmed(), run_url)
    return final


def close_open_heads(api: Api, heads: list[str], run_url: str) -> None:
    """Best effort: a head that no judgment confirmed must not keep a success."""
    for head in heads:
        try:
            post_status(api, head, "pending", "The gate stopped before it confirmed this head; trigger it again", run_url)
        except Exception as error:  # noqa: BLE001 - the original failure is raised by the caller
            print(f"could not mark {head[:12]} pending: {error}", file=sys.stderr)


def dependents(api: Api, merged: int) -> list[int]:
    """Open registered pull requests that wait for the merged one."""
    return [pr["number"] for pr in api.pages("pulls?state=open")
            if any(label["name"] == LABEL for label in pr.get("labels") or [])
            and (api.repository, merged) in merge_after(pr.get("body") or "", api.repository)]


def run_evaluate(api: Api, history: History, event_name: str, event: dict, owner_login: str, app_login: str,
                 run_url: str) -> bool:
    """Handles one event. Returns True when the stale approval runs of this pull request should be refreshed."""
    number = event["pull_request"]["number"]
    if event.get("action") == "closed":
        if event["pull_request"].get("merged"):
            for other in dependents(api, number):
                report(api, history, other, owner_login, app_login, run_url)
        return False
    result = report(api, history, number, owner_login, app_login, run_url)
    print(f"#{number} {result.state}: {result.reason}")
    review = event.get("review") or {}
    approval = (event_name == "pull_request_review" and event.get("action") == "submitted"
                and review.get("state") == "approved"
                and (review.get("user") or {}).get("login", "").lower() == owner_login.lower())
    if approval and result.registered and not result.passed:
        api.post(f"issues/{number}/comments",
                 {"body": f"owner-gate: the approval arrived, but this does not merge yet: {result.reason}."})
    return result.registered and result.passed


def stale_runs(runs: list, workflows: set[str]) -> tuple[list[dict], bool]:
    """Failed runs that a later success of the same workflow replaced, and whether a listed run is still going."""
    listed = [run for run in runs if run["event"] in ("pull_request", "pull_request_review")
              and PurePosixPath(run["path"].split("@")[0]).name in workflows]
    groups: dict[tuple, dict] = {}
    for run in listed:
        key = (run["workflow_id"], run["event"])
        if key not in groups or run["run_number"] > groups[key]["run_number"]:
            groups[key] = run
    stale = []
    for run in groups.values():
        if run["status"] != "completed" or run["conclusion"] in ("success", "skipped", "neutral"):
            continue
        # A failure with no later success is real. It is never rerun here.
        if any(other["workflow_id"] == run["workflow_id"] and other["conclusion"] == "success"
               and moment(other["created_at"]) > moment(run["created_at"]) for other in listed):
            stale.append(run)
    return stale, any(run["status"] != "completed" for run in listed)


def run_refresh(api: Api, number: int, workflows: set[str], timeout: float = 600, pause: float = 15,
                sleep=time.sleep, clock=time.monotonic) -> list[int]:
    head = api.get(f"pulls/{number}")["head"]["sha"]
    deadline = clock() + timeout
    while True:
        sleep(pause)  # The runs of the approval event need a moment to appear.
        runs = api.get(f"actions/runs?head_sha={head}&per_page=100")["workflow_runs"]
        stale, running = stale_runs(runs, workflows)
        if not running or clock() >= deadline:
            break
    if running:
        raise GateError("a listed workflow is still running; its stale runs were not refreshed")
    for run in stale:
        suffix = "rerun" if run["conclusion"] == "cancelled" else "rerun-failed-jobs"
        api.post(f"actions/runs/{run['id']}/{suffix}")
        print(f"rerun {run['path']} run {run['run_number']} ({run['event']}, {run['conclusion']})")
    return [run["id"] for run in stale]


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Report the owner-gate commit status of a pull request.")
    parser.add_argument("mode", choices=("evaluate", "refresh"))
    parser.add_argument("--repository", required=True)
    parser.add_argument("--event", required=True, type=Path)
    parser.add_argument("--event-name", required=True)
    parser.add_argument("--owner-login", required=True)
    parser.add_argument("--app-login", required=True)
    parser.add_argument("--refresh-workflows", default="")
    parser.add_argument("--run-url", default="")
    parser.add_argument("--output", type=Path)
    args = parser.parse_args(argv)
    try:
        if not re.fullmatch(r"[\w.-]+/[\w.-]+", args.repository):
            raise GateError("--repository must be owner/name")
        event = json.loads(args.event.read_text(encoding="utf-8"))
        api = Api(args.repository, os.environ["GITHUB_TOKEN"], os.environ.get("GITHUB_API_URL", "https://api.github.com"))
        server = os.environ.get("GITHUB_SERVER_URL", "https://github.com")
        history = History(f"{server}/{args.repository}.git")
        if args.mode == "refresh":
            names = {name.strip() for name in args.refresh_workflows.split(",") if name.strip()}
            run_refresh(api, event["pull_request"]["number"], names)
            return 0
        refresh = run_evaluate(api, history, args.event_name, event, args.owner_login, args.app_login, args.run_url)
        if args.output:
            with args.output.open("a", encoding="utf-8") as output:
                output.write(f"refresh={'true' if refresh else 'false'}\n")
        return 0
    except (GateError, KeyError, ValueError, OSError) as error:
        # The head stays pending, so nothing merges.
        print(f"owner-gate could not finish: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
