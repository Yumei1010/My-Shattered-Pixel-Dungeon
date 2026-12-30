"""Synthetic controls for both P5-10 command audits. No game or saved run required."""
import tempfile
import unittest
from pathlib import Path

import p510_evidence as evidence
from p510_route import commands


RUN = "1" * 32
OTHER = "2" * 32


def pair(number, action, before, *, run=RUN, reject=None):
    ids = f"RunId={run}; RequestId={number:032x};"
    result = f"Rejected; ReasonCode={reject}" if reject else "Accepted; ReasonCode=none"
    return (f"Dispatching SubmitHeroIntentCommand. {ids} Intent={action}.",
            f"Completed SubmitHeroIntent:{action}. {ids} Status={result}; "
            f"BeforeRevision={before}; AfterRevision={before + int(not reject)}.")


class CommandTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.folder = Path(tmp.name)
        self.lines = [line for i, (name, rev) in enumerate(zip(evidence.REQUESTS, (2, 3, 4, 5, 7)), 1)
                      for line in pair(i, name, rev)]

    def route(self, log, *args):
        (self.folder / "app.log").write_text(log, encoding="utf-8-sig")
        return commands(self.folder, *(args or ({RUN: 5},)))

    def reject_both(self, log):
        with self.subTest(entry="requests"), self.assertRaises(ValueError):
            evidence.requests(log, RUN)
        with self.subTest(entry="commands"), self.assertRaises(ValueError):
            self.route(log)

    def test_dispatch_can_overlap_publication_of_previous_result(self):
        a, b, c, d, *tail = self.lines
        for lines in (self.lines, [a, c, b, d, *tail]):
            log = "\n".join(["WARNING: unrelated", *lines])
            evidence.requests(log, RUN)
            self.assertEqual(self.route(log), evidence.REQUESTS)

    def test_missing_reversed_duplicated_or_malformed_events(self):
        a, b, c, d, *tail = self.lines
        for rows in (self.lines[1::2], self.lines[1::2] + self.lines[::2], [a, b, d, c, *tail],
                     [a, c, d, b, *tail], [a, b + " " + c, d, *tail], self.lines[:-1],
                     [a, *self.lines], [*self.lines, d], [*self.lines, "Dispatching SubmitHeroIntentCommand."],
                     [*self.lines, "Completed SubmitHeroIntent:"], [a.replace("Intent=", "Wrong="), b, c, d, *tail]):
            with self.subTest(rows=rows[:4]):
                self.reject_both("\n".join(rows))

    def test_identity_and_revision_corruption(self):
        log = "\n".join(self.lines)
        for term, value, n in ((RUN, OTHER, 1), (RUN, OTHER, -1), ("WalkToCell", "PickUp", 1),
                               (f"{1:032x}", f"{2:032x}", 1), (f"{1:032x}", f"{2:032x}", -1),
                               (f"{1:032x}", "0" * 32, -1), (f"{1:032x}", "bad", -1),
                               ("AfterRevision=3.", "AfterRevision=2.", 1),
                               ("BeforeRevision=7; AfterRevision=8.", "BeforeRevision=4; AfterRevision=5.", 1)):
            with self.subTest(term=term, value=value, n=n):
                self.reject_both(log.replace(term, value, n))

    def test_structured_fields_must_agree_with_message(self):
        log = "\n".join(self.lines)
        consistent = log + f" | Operation=SubmitHeroIntent:RestStep, RunId={RUN}, AfterRevision=8\x1b[0m"
        evidence.requests(consistent, RUN)
        self.assertEqual(self.route(consistent), evidence.REQUESTS)
        for field in (f"RunId={OTHER}", "Kind=PickUp", "Operation=SubmitHeroIntent:PickUp",
                      "Status=Rejected", "AfterRevision=7", "RequestId=wrong"):
            with self.subTest(field=field):
                self.reject_both(log + " | " + field)

    def test_runtime_failures_anywhere(self):
        log = "\n".join(self.lines)
        for error in ("ERROR: rejected", "FATAL: late", "WARNING: ObjectDB instances leaked at exit",
                      "Notification subscriber failed after result dispatch began for SubmitHeroIntent:WalkToCell.",
                      "resources still in use at exit", "Unhandled exception", "1 RID allocations were leaked",
                      "System.InvalidOperationException: Handle is not initialized.", "Condition '!rc_owner' is true.",
                      "WARNING: ObjectDB instances le\x1b[31maked\x1b[0m at exit", "Faulted SubmitHeroIntent:PickUp."):
            for raw in (error + "\n" + log, log + "\nPASS\n" + error):
                with self.subTest(error=error):
                    self.reject_both(raw)

    def test_route_restart_resume_and_expected_rejections(self):
        rows = [*pair(1, "RestStep", 22), *pair(2, "StepOrAttack", 2, run=OTHER, reject="jump_confirmation_required"),
                *pair(3, "WalkToCell", 2, run=OTHER, reject="invalid_target"), *pair(4, "RestStep", 3, run=OTHER)]
        log = "\n".join(rows)
        counts = {RUN: 1, OTHER: 3}
        reasons = {"jump_confirmation_required": 1, "invalid_target": 1}
        self.assertEqual(self.route(log, counts, reasons), ["RestStep", "StepOrAttack", "WalkToCell", "RestStep"])
        with self.assertRaisesRegex(ValueError, "mutation"):
            self.route(log.replace("AfterRevision=2.", "AfterRevision=3.", 1), counts, reasons)
        with self.assertRaisesRegex(ValueError, "rejections"):
            self.route(log.replace("jump_confirmation_required", "invalid_target"), counts, reasons)
        with self.assertRaises(ValueError):
            self.route(log, counts)
        single = self.route("\n".join(rows[2:4]), {OTHER: 1}, 1, "jump_confirmation_required")
        self.assertEqual(single, ["StepOrAttack"])

    def test_existing_evidence_rejection_labels(self):
        log = "\n".join(self.lines)
        for old, new, reason in (
            (f"{2:032x}", f"{1:032x}", "duplicate request"),
            ("SubmitHeroIntent:PickUp.", "SubmitHeroIntent:RestStep.", "unexpected or rejected intent"),
            ("BeforeRevision=7; AfterRevision=8.", "BeforeRevision=6; AfterRevision=7.", "wrong revisions"),
        ):
            with self.assertRaisesRegex(ValueError, reason):
                evidence.requests(log.replace(old, new), RUN)
