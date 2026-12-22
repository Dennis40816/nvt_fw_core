"""Offline tests of the owner gate: synthetic payloads and local Git repositories, no GitHub access."""

from __future__ import annotations

import copy
from contextlib import redirect_stderr, redirect_stdout
import importlib.util
import io
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile
import unittest
from unittest import mock

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location("owner_gate", ROOT / "actions/owner-gate/owner_gate.py")
gate = importlib.util.module_from_spec(spec)
spec.loader.exec_module(gate)

REPOSITORY = "Dennis40816/example"
HEAD = "a" * 40
OTHER = "b" * 40
BASE_SHA = "c" * 40
OWNER = "Dennis40816"
APP = "example-app[bot]"


def comment(comment_id=1, head=HEAD, base="main", login=APP, created="2026-11-01T10:00:00Z", updated=None):
    return {"id": comment_id, "user": {"login": login}, "created_at": created, "updated_at": updated or created,
            "body": f"Registered for owner review.\n\n<!-- owner-gate head={head} base={base} -->"}


def review(review_id=1, state="APPROVED", commit=HEAD, login=OWNER, submitted="2026-11-01T11:00:00Z"):
    return {"id": review_id, "state": state, "commit_id": commit, "user": {"login": login}, "submitted_at": submitted}


def labelled_event(login=APP, created="2026-11-01T10:00:01Z"):
    return {"event": "labeled", "label": {"name": "owner-review"}, "actor": {"login": login}, "created_at": created}


class MemoryApi(gate.Api):
    def __init__(self):
        super().__init__(REPOSITORY, "unused")
        self.pr = {"number": 7, "head": {"sha": HEAD}, "base": {"ref": "main"}, "state": "open", "draft": False,
                   "body": "", "labels": [{"name": "owner-review"}], "merged": False}
        self.comments = [comment()]
        self.reviews = [review()]
        self.threads = 0
        self.events = [labelled_event()]
        self.rules: list[dict] = []
        self.numbered: dict[int, MemoryApi] = {}
        self.others: dict[tuple[str, int], dict] = {}
        self.open_pulls: list[dict] = []
        self.runs: list[dict] = []
        self.posts: list[tuple[str, dict | None]] = []

    def get(self, path, repository=None):
        if path == "pulls/7" and repository in (None, REPOSITORY):
            return copy.deepcopy(self.pr)
        if path.startswith("pulls/"):
            return self.others[(repository or REPOSITORY, int(path.split("/")[1]))]
        if path == "git/ref/heads/main":
            return {"object": {"sha": BASE_SHA}}
        if path.startswith("actions/runs?head_sha="):
            return {"workflow_runs": copy.deepcopy(self.runs)}
        raise gate.GateError(f"unexpected {path}")

    def pages(self, path):
        # A test may give another pull request its own comments, events and reviews.
        for number, other in self.numbered.items():
            if path.startswith((f"issues/{number}/", f"pulls/{number}/")):
                return other.pages(path.replace(f"/{number}/", "/7/"))
        if path == "pulls?state=open":
            return self.open_pulls
        if path.endswith("/events"):
            return copy.deepcopy(self.events)
        if path.startswith("rules/branches/"):
            return self.rules
        return copy.deepcopy(self.comments if path.endswith("/comments") else self.reviews)

    def post(self, path, body=None):
        self.posts.append((path, body))

    def unresolved_threads(self, number):
        return self.threads

    def statuses(self):
        return [(body["state"], body["description"]) for path, body in self.posts if path.startswith("statuses/")]


class FixedHistory(gate.History):
    def __init__(self, chain=None):
        super().__init__("unused")
        self.chain = chain

    def clean_chain(self, head, registered, base):
        return [head] if head == registered else self.chain


def judge(api, history=None):
    return gate.evaluate(api, history or FixedHistory(), 7, OWNER, APP)


class EvaluateTests(unittest.TestCase):
    def setUp(self):
        self.api = MemoryApi()

    def assertWaits(self, text, history=None):
        result = judge(self.api, history)
        self.assertEqual("pending", result.state, result.reason)
        self.assertTrue(result.registered)
        self.assertIn(text, result.reason)

    def test_registered_and_approved_passes(self):
        result = judge(self.api)
        self.assertEqual(("success", True, HEAD), (result.state, result.registered, result.head))

    def test_unregistered_pull_request_passes(self):
        self.api.comments, self.api.reviews, self.api.pr["labels"], self.api.events = [], [], [], []
        result = judge(self.api)
        self.assertEqual(("success", False), (result.state, result.registered))

    def test_a_deleted_registration_stays_closed_without_the_label_too(self):
        self.api.comments, self.api.pr["labels"] = [], []
        self.assertWaits("registration comment is missing")

    def test_a_label_that_someone_else_added_registers_nothing(self):
        self.api.comments, self.api.events = [], [labelled_event(login="someone")]
        result = judge(self.api)
        self.assertEqual(("success", False), (result.state, result.registered))

    def test_deleting_the_newer_registration_does_not_revive_the_older_one(self):
        self.api.events = [labelled_event(), labelled_event(created="2026-11-02T09:00:01Z")]
        self.assertWaits("latest registration comment is missing")

    def test_registering_again_counts_the_newer_registration(self):
        self.api.events = [labelled_event(), labelled_event(created="2026-11-02T09:00:01Z")]
        self.api.comments = [comment(), comment(2, created="2026-11-02T09:00:00Z")]
        self.api.reviews = [review(submitted="2026-11-02T10:00:00Z")]
        self.assertEqual("success", judge(self.api).state)

    def test_threads_are_left_to_a_ruleset_that_requires_resolution(self):
        self.api.threads = 2
        self.api.rules = [{"type": "pull_request", "parameters": {"required_review_thread_resolution": True}}]
        self.assertEqual("success", judge(self.api).state)
        self.api.rules[0]["parameters"]["required_review_thread_resolution"] = False
        self.assertWaits("2 review thread")

    def test_removed_label_does_not_open_the_gate(self):
        self.api.pr["labels"], self.api.reviews = [], []
        self.assertWaits(gate.WAITING)

    def test_registration_by_another_account_is_ignored(self):
        self.api.comments = [comment(login="someone")]
        self.assertWaits("registration comment is missing")

    def test_the_latest_registration_decides(self):
        self.api.comments = [comment(2, head=OTHER, created="2026-11-01T10:30:00Z"), comment(1)]
        self.assertWaits("head changed")

    def test_edited_registration_needs_a_later_approval(self):
        self.api.comments = [comment(updated="2026-11-01T12:00:00Z")]
        self.assertWaits(gate.WAITING)

    def test_no_review_waits(self):
        self.api.reviews = []
        self.assertWaits(gate.WAITING)

    def test_the_waiting_status_names_the_latest_registration(self):
        self.api.reviews = []
        self.api.comments = [comment(), comment(2, created="2026-11-01T10:30:00Z")]
        self.assertEqual("Waiting for owner approval (registration 2)", judge(self.api).reason)

    def test_approval_before_the_registration_waits(self):
        self.api.reviews = [review(submitted="2026-11-01T09:00:00Z")]
        self.assertWaits(gate.WAITING)

    def test_approval_by_another_account_waits(self):
        self.api.reviews = [review(login="someone")]
        self.assertWaits(gate.WAITING)

    def test_later_request_for_changes_wins(self):
        self.api.reviews = [review(), review(2, "CHANGES_REQUESTED", submitted="2026-11-01T11:30:00Z")]
        self.assertWaits("requests changes")

    def test_dismissed_approval_waits(self):
        self.api.reviews = [review(state="DISMISSED")]
        self.assertWaits(gate.WAITING)

    def test_a_later_comment_review_keeps_the_approval(self):
        self.api.reviews = [review(), review(2, "COMMENTED", submitted="2026-11-01T11:30:00Z")]
        self.assertEqual("success", judge(self.api).state)

    def test_approval_of_another_commit_waits(self):
        self.api.reviews = [review(commit=OTHER)]
        self.assertWaits("another commit")

    def test_new_head_that_is_not_a_clean_merge_waits(self):
        self.api.pr["head"]["sha"] = OTHER
        self.assertWaits("head changed", FixedHistory(None))

    def test_clean_base_merge_after_the_registration_passes(self):
        self.api.pr["head"]["sha"] = OTHER
        result = judge(self.api, FixedHistory([OTHER, HEAD]))
        self.assertEqual(("success", OTHER), (result.state, result.head))

    def test_base_change_waits(self):
        self.api.pr["base"]["ref"] = "1.0.x"
        self.assertWaits("base branch changed")

    def test_draft_and_closed_wait(self):
        self.api.pr["draft"] = True
        self.assertWaits("not open and ready")
        self.api.pr.update(draft=False, state="closed")
        self.assertWaits("not open and ready")

    def test_unresolved_thread_waits(self):
        self.api.threads = 2
        self.assertWaits("2 review thread")

    def test_merge_after_waits_until_merged(self):
        self.api.pr["body"] = "Merge after #5."
        self.api.others[(REPOSITORY, 5)] = {"merged": False}
        self.assertWaits("#5")
        self.api.others[(REPOSITORY, 5)] = {"merged": True}
        self.assertEqual("success", judge(self.api).state)


class MergeAfterTests(unittest.TestCase):
    def test_forms(self):
        body = ("Merge after #5 and #6.\n"
                "merge AFTER [nvt_fw_core#7](https://github.com/Dennis40816/nvt_fw_core/pull/7)\n"
                "Merge after Dennis40816/nvt-freeform-helper#8")
        self.assertEqual([(REPOSITORY, 5), (REPOSITORY, 6), ("Dennis40816/nvt_fw_core", 7),
                          ("Dennis40816/nvt-freeform-helper", 8)], gate.merge_after(body, REPOSITORY))

    def test_template_comments_and_other_references_are_not_conditions(self):
        body = "<!-- Merge after #1 -->\nCloses #2\n<!--\nmerge after #3\n-->"
        self.assertEqual([], gate.merge_after(body, REPOSITORY))


class ReportTests(unittest.TestCase):
    def setUp(self):
        self.api = MemoryApi()

    def event(self, action="submitted", state="approved", login=OWNER, merged=False):
        return {"action": action, "pull_request": {"number": 7, "merged": merged},
                "review": {"state": state, "user": {"login": login}}}

    def run_event(self, name, event):
        with redirect_stdout(io.StringIO()):
            return gate.run_evaluate(self.api, FixedHistory(), name, event, OWNER, APP, "https://example.invalid/run")

    def test_pending_is_posted_before_the_verdict(self):
        self.assertTrue(self.run_event("pull_request_review", self.event()))
        self.assertEqual(["pending", "success"], [state for state, _ in self.api.statuses()])
        self.assertEqual({gate.CONTEXT}, {body["context"] for _, body in self.api.posts})

    def test_a_change_during_the_write_is_corrected(self):
        original = self.api.post

        def post(path, body=None):
            original(path, body)
            if body and body.get("state") == "success":
                self.api.reviews.append(review(2, "CHANGES_REQUESTED", submitted="2026-11-01T11:30:00Z"))

        self.api.post = post
        self.assertFalse(self.run_event("pull_request_target", self.event("synchronize")))
        self.assertEqual("pending", self.api.statuses()[-1][0])

    def test_a_success_that_no_longer_holds_is_never_written(self):
        verdicts = iter([True, False, False, False])

        def judge_once(api, history, number, owner, app):
            passed = next(verdicts)
            return gate.Result(HEAD, passed, True, "ok" if passed else "held")

        with mock.patch.object(gate, "evaluate", judge_once), redirect_stdout(io.StringIO()):
            gate.report(self.api, FixedHistory(), 7, OWNER, APP, "")
        self.assertEqual(["pending", "pending"], [state for state, _ in self.api.statuses()])

    def shared_head_world(self, heads, verdicts):
        """Open pull requests `heads` (number -> head), listed in this order. `verdicts` maps a number to a function.

        The function receives the call count of that number and returns a Result. It may call `move` to give
        a pull request another head, as a push does while the gate runs.
        """
        calls: dict[int, int] = {}

        def move(number, head):
            for entry in self.api.open_pulls:
                if entry["number"] == number:
                    entry["head"]["sha"] = head
            pull = self.api.pr if number == 7 else self.api.others[(REPOSITORY, number)]
            pull["head"]["sha"] = head

        for number, head in heads.items():
            pull = {**copy.deepcopy(self.api.pr), "number": number, "head": {"sha": head}}
            if number == 7:
                self.api.pr = pull
            else:
                self.api.others[(REPOSITORY, number)] = pull
        self.api.open_pulls = [{"number": number, "head": {"sha": head}} for number, head in heads.items()]

        def evaluate_by_number(api, history, number, owner, app):
            calls[number] = calls.get(number, 0) + 1
            return verdicts[number](calls[number], move)

        return mock.patch.object(gate, "evaluate", evaluate_by_number)

    def run_report(self):
        with redirect_stdout(io.StringIO()):
            return gate.report(self.api, FixedHistory(), 7, OWNER, APP, "")

    def written(self, head):
        return [(body["state"], body["description"]) for path, body in self.api.posts if path == f"statuses/{head}"]

    @staticmethod
    def stays(head, passed=True, reason="ok"):
        return lambda call, move: gate.Result(head, passed, True, reason)

    def test_a_head_that_moved_during_the_run_is_judged_again_for_the_pull_request_that_keeps_it(self):
        def seven(call, move):
            if call == 3:
                move(7, OTHER)
            return gate.Result(HEAD if call < 3 else OTHER, call < 3, True, "ok" if call < 3 else "The head moved")

        with self.shared_head_world({7: HEAD, 8: HEAD}, {7: seven, 8: self.stays(HEAD, False, "The approval was dismissed")}):
            result = self.run_report()
        self.assertEqual(OTHER, result.head)
        # The success of pull request 7 stays on HEAD for the moment; the run then writes the verdict of pull request 8.
        self.assertEqual([("pending", "Evaluating"), ("success", "ok"), ("pending", "Evaluating"),
                          ("pending", "The approval was dismissed")], self.written(HEAD))
        self.assertEqual([("pending", "The head moved")], self.written(OTHER))

    def test_a_head_that_did_not_move_is_not_judged_again_for_other_pull_requests(self):
        with self.shared_head_world({7: HEAD, 8: HEAD}, {7: self.stays(HEAD), 8: self.stays(HEAD, False, "held")}):
            self.run_report()
        self.assertEqual([("pending", "Evaluating"), ("success", "ok")], self.written(HEAD))

    def test_a_pull_request_that_moves_while_it_is_judged_again_leaves_the_head_to_the_next_one(self):
        third = "d" * 40

        def seven(call, move):
            if call == 3:
                move(7, OTHER)
            return gate.Result(HEAD if call < 3 else OTHER, call < 3, True, "ok" if call < 3 else "The head moved")

        def nine(call, move):
            move(9, third)
            return gate.Result(third, False, True, "The head moved again")

        heads = {9: HEAD, 8: HEAD, 7: HEAD}
        with self.shared_head_world(heads, {7: seven, 8: self.stays(HEAD, False, "The approval was dismissed"), 9: nine}):
            self.run_report()
        self.assertEqual([("pending", "Evaluating"), ("success", "ok"), ("pending", "Evaluating"),
                          ("pending", "Evaluating"), ("pending", "The approval was dismissed")], self.written(HEAD))
        self.assertEqual([("pending", "The head moved again")], self.written(third))

    def test_an_error_while_the_old_head_is_judged_again_closes_that_head(self):
        def seven(call, move):
            if call == 3:
                move(7, OTHER)
            return gate.Result(HEAD if call < 3 else OTHER, call < 3, True, "ok" if call < 3 else "The head moved")

        with self.shared_head_world({7: HEAD, 8: HEAD}, {7: seven, 8: self.stays(HEAD)}):
            self.api.pages = mock.Mock(side_effect=gate.GateError("offline"))
            with self.assertRaises(gate.GateError):
                self.run_report()
        self.assertEqual("pending", self.written(HEAD)[-1][0])
        self.assertEqual([("pending", "Evaluating"), ("success", "ok")], self.written(HEAD)[:2])

    def test_an_error_leaves_the_head_pending(self):
        self.api.unresolved_threads = mock.Mock(side_effect=gate.GateError("offline"))
        with self.assertRaises(gate.GateError):
            self.run_event("pull_request_review", self.event())
        self.assertEqual(["pending"], [state for state, _ in self.api.statuses()])

    def test_owner_approval_that_cannot_merge_gets_one_comment(self):
        self.api.threads = 1
        self.assertFalse(self.run_event("pull_request_review", self.event()))
        comments = [body["body"] for path, body in self.api.posts if path.endswith("/comments")]
        self.assertEqual(1, len(comments))
        self.assertIn("1 review thread", comments[0])

    def test_other_events_get_no_comment(self):
        self.api.threads = 1
        for name, event in (("pull_request_target", self.event("edited")),
                            ("pull_request_review", self.event(state="commented")),
                            ("pull_request_review", self.event(login="someone"))):
            self.run_event(name, event)
        self.assertFalse([path for path, _ in self.api.posts if path.endswith("/comments")])

    def test_merging_a_dependency_reevaluates_the_waiting_pull_request(self):
        labels = [{"name": "owner-review"}]
        self.api.open_pulls = [{"number": 7, "head": {"sha": HEAD}, "labels": labels, "body": "Merge after #5"},
                               {"number": 9, "head": {"sha": BASE_SHA}, "labels": labels, "body": "no condition"},
                               {"number": 10, "head": {"sha": BASE_SHA}, "labels": [], "body": "Merge after #5"}]
        self.assertEqual([7], gate.dependents(self.api, 5))
        self.api.pr["body"] = "Merge after #5"
        self.api.others[(REPOSITORY, 5)] = {"merged": True}
        event = {"action": "closed", "pull_request": {"number": 5, "merged": True}}
        self.assertFalse(self.run_event("pull_request_target", event))
        self.assertEqual("success", self.api.statuses()[-1][0])

    def share_head(self, **changes):
        other = {**copy.deepcopy(self.api.pr), "number": 8, **changes}
        self.api.others[(REPOSITORY, 8)] = other
        self.api.open_pulls = [copy.deepcopy(self.api.pr), other]
        return gate.evaluate(self.api, FixedHistory(), 7, OWNER, APP)

    def test_a_waiting_pull_request_holds_the_head_it_shares_with_a_passing_one(self):
        result = self.share_head(base={"ref": "release"})
        self.assertEqual(("pending", "#8 has the same head and waits"), (result.state, result.reason))

    def test_a_registered_pull_request_holds_the_head_it_shares_with_an_unregistered_one(self):
        self.api.comments, self.api.events = [], []
        waiting = MemoryApi()
        waiting.reviews = []
        # Pull request 8 is registered and not approved; 7 was never registered.
        self.api.others[(REPOSITORY, 8)] = {**copy.deepcopy(self.api.pr), "number": 8}
        self.api.open_pulls = [self.api.others[(REPOSITORY, 8)]]
        self.api.numbered = {8: waiting}
        result = gate.evaluate(self.api, FixedHistory(), 7, OWNER, APP)
        self.assertEqual(("pending", False, "#8 has the same head and waits"),
                         (result.state, result.registered, result.reason))

    def test_pull_requests_that_pass_or_have_another_head_do_not_hold(self):
        self.assertEqual("success", self.share_head().state)
        self.assertEqual("success", self.share_head(head={"sha": BASE_SHA}, base={"ref": "release"}).state)

    def test_closing_without_a_merge_writes_nothing(self):
        self.run_event("pull_request_target", {"action": "closed", "pull_request": {"number": 7, "merged": False}})
        self.assertEqual([], self.api.posts)

    def test_main_reports_a_failure_with_a_non_zero_exit(self):
        with tempfile.TemporaryDirectory() as directory, mock.patch.dict(os.environ, {}, clear=True):
            event = Path(directory) / "event.json"
            event.write_text(json.dumps(self.event()), encoding="utf-8")
            with redirect_stderr(io.StringIO()):
                code = gate.main(["evaluate", "--repository", REPOSITORY, "--event", str(event), "--event-name",
                                  "pull_request_review", "--owner-login", OWNER, "--app-login", APP])
        self.assertEqual(1, code)


def run(run_id, workflow=1, path=".github/workflows/authority.yml", event="pull_request", number=1,
        conclusion="failure", status="completed", created="2026-11-01T10:00:00Z"):
    return {"id": run_id, "workflow_id": workflow, "path": path, "event": event, "run_number": number,
            "conclusion": conclusion, "status": status, "created_at": created}


class RefreshTests(unittest.TestCase):
    NAMES = {"authority.yml", "approval.yml"}

    def test_only_a_failure_replaced_by_a_later_success_is_stale(self):
        later = run(2, event="pull_request_review", number=2, conclusion="success", created="2026-11-01T11:00:00Z")
        stale, running = gate.stale_runs([run(1), later], self.NAMES)
        self.assertEqual(([1], False), ([item["id"] for item in stale], running))
        self.assertEqual([], gate.stale_runs([run(1)], self.NAMES)[0])

    def test_unlisted_workflows_and_other_events_are_never_rerun(self):
        ci = run(1, path=".github/workflows/ci.yml")
        passed = run(2, path=".github/workflows/ci.yml", number=2, event="pull_request_review", conclusion="success",
                     created="2026-11-01T11:00:00Z")
        push = run(3, event="push")
        self.assertEqual(([], False), gate.stale_runs([ci, passed, push], self.NAMES))

    def test_refresh_waits_and_then_reruns(self):
        api = MemoryApi()
        rounds = [[run(1), run(2, event="pull_request_review", number=2, conclusion=None, status="in_progress")],
                  [run(1), run(2, event="pull_request_review", number=2, conclusion="success",
                               created="2026-11-01T11:00:00Z"),
                   run(3, workflow=2, path=".github/workflows/approval.yml", conclusion="cancelled"),
                   run(4, workflow=2, path=".github/workflows/approval.yml@main", number=2,
                       event="pull_request_review", conclusion="success", created="2026-11-01T11:00:00Z")]]
        api.get = lambda path, repository=None: ({"head": {"sha": HEAD}} if path == "pulls/7"
                                                 else {"workflow_runs": rounds.pop(0)})
        with redirect_stdout(io.StringIO()):
            rerun = gate.run_refresh(api, 7, self.NAMES, sleep=lambda _: None)
        self.assertEqual([1, 3], rerun)
        self.assertEqual(["actions/runs/1/rerun-failed-jobs", "actions/runs/3/rerun"], [path for path, _ in api.posts])

    def test_refresh_gives_up_while_a_listed_run_is_going(self):
        api = MemoryApi()
        api.runs = [run(1, conclusion=None, status="queued")]
        ticks = iter([0, 700])
        with self.assertRaises(gate.GateError):
            gate.run_refresh(api, 7, self.NAMES, sleep=lambda _: None, clock=lambda: next(ticks))
        self.assertEqual([], api.posts)


class HistoryTests(unittest.TestCase):
    """The clean merge proof against a real Git repository."""

    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.directory = directory.name
        self.git("init", "--quiet", "--initial-branch=main")
        self.git("config", "uploadpack.allowAnySHA1InWant", "true")
        self.base = self.commit("base.txt", "one\n")
        self.git("checkout", "--quiet", "-b", "topic")
        self.registered = self.commit("topic.txt", "topic\n")
        self.git("checkout", "--quiet", "main")
        self.main = self.commit("main.txt", "main\n")
        self.git("checkout", "--quiet", "topic")
        self.history = gate.History(self.directory)

    def git(self, *arguments):
        environment = dict(os.environ, GIT_AUTHOR_NAME="test", GIT_AUTHOR_EMAIL="test@example.invalid",
                           GIT_COMMITTER_NAME="test", GIT_COMMITTER_EMAIL="test@example.invalid",
                           GIT_CONFIG_GLOBAL=os.devnull, GIT_CONFIG_NOSYSTEM="1")
        return subprocess.run(["git", "-C", self.directory, *arguments], check=True, capture_output=True, text=True,
                              env=environment).stdout.strip()

    def commit(self, name, text):
        Path(self.directory, name).write_text(text, encoding="utf-8", newline="\n")
        self.git("add", name)
        self.git("commit", "--quiet", "-m", name)
        return self.git("rev-parse", "HEAD")

    def merge(self):
        self.git("merge", "--quiet", "--no-ff", "--no-edit", "main")
        return self.git("rev-parse", "HEAD")

    def test_clean_base_merge(self):
        head = self.merge()
        self.assertEqual([head, self.registered], self.history.clean_chain(head, self.registered, self.main))

    def test_new_commit(self):
        head = self.commit("more.txt", "more\n")
        self.assertIsNone(self.history.clean_chain(head, self.registered, self.main))

    def test_hand_edited_merge(self):
        self.git("merge", "--quiet", "--no-ff", "--no-commit", "main")
        head = self.commit("topic.txt", "edited during the merge\n")
        self.assertIsNone(self.history.clean_chain(head, self.registered, self.main))

    def test_merge_of_a_branch_that_is_not_the_base(self):
        head = self.merge()
        self.assertIsNone(self.history.clean_chain(head, self.registered, self.base))


def parse_mappings(text):
    """Parse the block mappings of a workflow into nested dicts, without PyYAML.

    Only the subset that the callers use: plain keys, one-line values, `{}`, flow lists of plain words and nested
    mappings. A sequence is skipped with every line below it. Steps are sequences, so their content is not checked.
    Anything else raises, so that YAML cannot read a line differently from this parser:
    - a line below a one-line value, because YAML folds it into the value (for example `|| true` under `if:`);
    - a quoted or other key that is not plain, because YAML decodes escapes in it;
    - a value that starts with `{`, `[`, `&`, `*`, `!`, `|` or `>`, because a flow mapping, an anchor, an alias,
      a tag or a block scalar can hide keys from this parser;
    - a sequence under `jobs`, because GitHub requires a mapping there;
    - a duplicate key.
    """
    root = {}
    stack = [(-1, root)]
    sequence = scalar = None
    for line in text.splitlines():
        content = re.sub(r"(?:^|\s)#.*", "", line).rstrip()
        if not content:
            continue
        indent = len(content) - len(content.lstrip(" "))
        item = content.strip()
        if sequence is not None and (indent > sequence or indent == sequence and item.startswith("-")):
            continue
        if scalar is not None and indent > scalar:
            raise ValueError(f"line below a one-line value: {line!r}")
        sequence = scalar = None
        if item.startswith("-") and stack[-1][1] is root.get("jobs"):
            raise ValueError(f"sequence under jobs: {line!r}")
        while stack[-1][0] >= indent:
            stack.pop()
        if item.startswith("-"):
            sequence = indent
            continue
        key, colon, value = item.partition(":")
        key, value = key.rstrip(), value.strip()
        if not colon or not re.fullmatch(r"[A-Za-z0-9_-]+", key) or key in stack[-1][1]:
            raise ValueError(f"unsupported or duplicate line: {line!r}")
        if (value.startswith(tuple("{[&*!|>")) and value != "{}"
                and not re.fullmatch(r"\[[A-Za-z0-9_, -]*\]", value)):
            raise ValueError(f"unsupported value: {line!r}")
        if not value:
            stack[-1][1][key] = {}
            stack.append((indent, stack[-1][1][key]))
            continue
        if value.startswith("["):
            value = [part.strip() for part in value[1:-1].split(",") if part.strip()]
        stack[-1][1][key] = value
        scalar = indent
    return root


def key_paths(tree, key, prefix=()):
    for name, value in tree.items():
        if name == key:
            yield prefix + (name,)
        if isinstance(value, dict):
            yield from key_paths(value, key, prefix + (name,))


class ParseMappingsTests(unittest.TestCase):
    def test_a_line_below_a_one_line_value_raises(self):
        # YAML folds `|| true` into the fork check, so the check is always true.
        text = ("jobs:\n"
                "  evaluate:\n"
                "    if: github.event.pull_request.head.repo.full_name == github.repository\n"
                "      || true\n")
        with self.assertRaises(ValueError):
            parse_mappings(text)

    def test_a_key_that_is_not_plain_raises(self):
        # YAML reads each of these keys as `concurrency`. \x5c is a backslash.
        for key in ('"concurrency"', "'concurrency'", '"concurrenc\x5cu0079"', '"concurrenc\x5cx79"'):
            with self.subTest(key=key), self.assertRaises(ValueError):
                parse_mappings(f"{key}: owner-gate\n")

    def test_a_value_that_can_hide_keys_raises(self):
        # Each text adds a second concurrency block that the parser would read as a string.
        texts = (
            "jobs:\n  extra: {runs-on: ubuntu-latest, concurrency: owner-gate, steps: [{run: 'true'}]}\n",
            "jobs:\n  extra: &job {runs-on: ubuntu-latest, concurrency: owner-gate}\n",
            "jobs:\n  evaluate:\n    concurrency: *group\n",
        )
        for text in texts:
            with self.subTest(text=text), self.assertRaises(ValueError):
                parse_mappings(text)

    def test_a_sequence_under_jobs_raises(self):
        for text in ("jobs:\n  - evaluate\n", "jobs:\n- evaluate\n"):
            with self.subTest(text=text), self.assertRaises(ValueError):
                parse_mappings(text)


class CallerExampleTests(unittest.TestCase):
    """The repository caller and the README example keep the structure that the gate relies on."""

    TRIGGERS = {
        "pull_request": {"types": ["opened", "synchronize", "reopened", "ready_for_review", "edited", "labeled",
                                   "unlabeled", "closed"]},
        "pull_request_review": {"types": ["submitted", "edited", "dismissed"]},
    }
    SAME_REPOSITORY = "github.event.pull_request.head.repo.full_name == github.repository"
    GROUP = {"group": "owner-gate-${{ github.event.pull_request.number }}", "cancel-in-progress": "false",
             "queue": "max"}

    def callers(self):
        readme = (ROOT / "actions" / "owner-gate" / "README.md").read_text(encoding="utf-8")
        yield "README example", readme.split("```yaml\n", 1)[1].split("```", 1)[0]
        yield "owner-gate.yml", (ROOT / ".github" / "workflows" / "owner-gate.yml").read_text(encoding="utf-8")

    def test_the_callers_run_on_pull_request_events_only(self):
        # Without pull_request_review the status stays pending after the approval.
        # Any other event has no pull request number, so its runs would share one group.
        for name, caller in self.callers():
            with self.subTest(caller=name):
                self.assertEqual(self.TRIGGERS, parse_mappings(caller).get("on"))

    def test_the_callers_skip_pull_requests_of_forks(self):
        for name, caller in self.callers():
            with self.subTest(caller=name):
                evaluate = parse_mappings(caller).get("jobs", {}).get("evaluate", {})
                self.assertEqual(self.SAME_REPOSITORY, evaluate.get("if"))

    def test_the_callers_run_one_evaluation_at_a_time_per_pull_request(self):
        # The group sits on the evaluate job only. A workflow group or a group on another job is a mistake.
        for name, caller in self.callers():
            with self.subTest(caller=name):
                workflow = parse_mappings(caller)
                self.assertEqual([("jobs", "evaluate", "concurrency")], list(key_paths(workflow, "concurrency")))
                self.assertEqual(self.GROUP, workflow["jobs"]["evaluate"]["concurrency"])

    USES = re.compile(r"^ +(?:- )?uses: Dennis40816/nvt_fw_core/actions/owner-gate@(?:[0-9a-f]{40}|<full commit SHA>)$")

    def test_the_callers_run_only_the_owner_gate_action(self):
        # The callers have a write token, so they must not run pull request code. These checks read the file as
        # written. A YAML escape could hide a name from them, and the runner reads other spellings of an action
        # name, such as actions//checkout. So the callers run no commands and use no action but owner-gate.
        for name, caller in self.callers():
            with self.subTest(caller=name):
                self.assertNotIn("\\", caller, "the callers use no escapes")
                self.assertNotRegex(caller, r"(?i)(?<![\w-])run\s*['\"]?\s*:", "the callers run no commands")
                uses = [line for line in caller.splitlines() if re.search(r"(?i)(?<![\w-])uses(?![\w-])", line)]
                self.assertTrue(uses, "the caller uses the owner-gate action")
                for line in uses:
                    self.assertRegex(line, self.USES, "every step uses the owner-gate action")


class PinnedActionTests(unittest.TestCase):
    """The repository caller runs the action code that these tests load, not an older version."""

    CALLER = ".github/workflows/owner-gate.yml"
    PIN = re.compile(r"^ +(?:- )?uses: Dennis40816/nvt_fw_core/actions/owner-gate@(\S+)$", re.MULTILINE)
    RUNTIME = ("actions/owner-gate/action.yml", "actions/owner-gate/owner_gate.py")
    MAIN = "origin/main"

    def git(self, *arguments):
        return subprocess.run(["git", "-C", str(ROOT), *arguments], capture_output=True, text=True)

    def output(self, *arguments):
        result = self.git(*arguments)
        return result.stdout.strip() if result.returncode == 0 else None

    def blobs(self, revision):
        return tuple(self.output("rev-parse", "--verify", "--quiet", f"{revision}:{path}") for path in self.RUNTIME)

    def changes_owner_gate(self, main):
        """True when this branch or the working tree changes the caller or the action, or the base is unknown."""
        base = self.output("merge-base", "HEAD", main)
        return base is None or self.git("diff", "--quiet", base, "--", self.CALLER, "actions/owner-gate").returncode != 0

    def test_the_repository_caller_pins_the_tested_action(self):
        caller = (ROOT / self.CALLER).read_text(encoding="utf-8")
        pins = set(self.PIN.findall(caller))
        self.assertEqual(1, len(pins), "every step of the caller must use the same pin")
        pin = pins.pop()
        self.assertRegex(pin, r"\A[0-9a-f]{40}\Z", "pin a full commit SHA")
        main = self.output("rev-parse", "--verify", "--quiet", f"{self.MAIN}^{{commit}}")
        self.assertIsNotNone(main, f"{self.MAIN} is missing. Fetch the full history of main.")
        self.assertEqual(0, self.git("merge-base", "--is-ancestor", pin, main).returncode,
                         f"{pin} is not in {self.MAIN}. Pin a commit that main holds.")
        pinned = self.blobs(pin)
        tested = tuple(self.output("hash-object", "--", path) for path in self.RUNTIME)
        # A pull request that changes the action cannot pin its own code. It passes while main still runs the
        # pinned code, and the next pull request pins the merge commit.
        if pinned in (tested, self.blobs(main)):
            return
        line = next(number for number, text in enumerate(caller.splitlines(), 1) if pin in text)
        message = (f"The owner-gate pin {pin[:8]} is behind actions/owner-gate on {self.MAIN}. Open a pull request "
                   f"that changes line {line} of {self.CALLER} to pin {main}.")
        if self.changes_owner_gate(main):
            self.fail(message)
        # Other pull requests only warn: the deployed gate keeps the code it already ran.
        print(f"::warning file={self.CALLER},line={line}::{message}")
        self.skipTest(message)


class ActionTests(unittest.TestCase):
    def test_the_action_never_checks_out_pull_request_code(self):
        action = (ROOT / "actions/owner-gate/action.yml").read_text(encoding="utf-8")
        self.assertNotIn("actions/checkout", action)
        self.assertNotRegex(action, r"run:[^\n]*\$\{\{")


if __name__ == "__main__":
    unittest.main()
