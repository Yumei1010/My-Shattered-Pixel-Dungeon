"""Regression cases for P5-07 evidence only. All inputs are synthetic."""
import contextlib
import gzip
import io
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import p507_evidence as evidence
import p507_focus as focus


def request(number, intent="StepOrAttack", run="r1", rejected=False):
    ids = f"RunId={run}; RequestId=q{number};"
    status = "Rejected; ReasonCode=invalid_target" if rejected else "Accepted; ReasonCode=none"
    return [f"DEBUG Dispatching SubmitHeroIntentCommand. {ids} Intent={intent}.",
            f"DEBUG Completed SubmitHeroIntent:{intent}. {ids} Status={status}; BeforeRevision=0; AfterRevision=1."]


class EvidenceTests(unittest.TestCase):
    def test_interrupt_log_checks_touch_requests_and_shutdown(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp)
            marker = "P507 INTERRUPT PASS touch"
            rest = request(1, "RestStep")

            def check(rows, case="touch"):
                (folder / f"interrupt-{case}.log").write_text("\n".join(rows), encoding="utf-8-sig")
                args = ["audit", "--logs", str(folder), "--interrupt", case]
                with patch("sys.argv", args), contextlib.redirect_stdout(io.StringIO()):
                    evidence.main()

            check(rest + [marker])
            check(["P507 INTERRUPT PASS magic"], "magic")
            for rows in ([marker], request(1) + [marker], rest + request(2) + [marker],
                         rest + [marker, "WARNING: ObjectDB instances leaked at exit"],
                         rest + ["P507 INTERRUPT PASS menu"]):
                with self.subTest(rows=rows), self.assertRaises(ValueError):
                    check(rows)

    def test_runtime_failures_before_and_after_success(self):
        movement = "P507 PASS focus"
        combo = "\n".join(["P507 focus cycle 1 native", *request(1, "RestStep"),
                           "P507 FOCUS PASS native combo"])
        for raw, audit in [(movement, lambda log: evidence.audit_requests(log, movement, [])),
                           (combo, lambda log: focus.audit(log, "native", "combo"))]:
            audit(raw + "\nWARNING: unrelated")
            for failure in ("System.InvalidOperationException: Handle is not initialized.",
                            "Handle is not initialized.", "FATAL: interrupted",
                            "WARNING: ObjectDB instances leaked at exit",
                            "Leaked unsafe reference", "1 RID allocations of type Texture were leaked",
                            "resources still in use at exit", 'Condition "!rc_owner" is true'):
                for log in (f"{failure}\n{raw}", f"{raw}\n{failure}"):
                    with self.subTest(log=log), self.assertRaises(ValueError):
                        audit(log)

    def test_focus_requires_the_cycle_before_success(self):
        marker = "P507 FOCUS PASS native drag"
        cycle = "P507 focus cycle 1 native"
        focus.audit(f"{cycle}\n{marker}", "native", "drag")
        with self.assertRaises(ValueError):
            focus.audit(f"{marker}\n{cycle}", "native", "drag")

    def test_first_failure_identifies_the_case_and_line(self):
        with self.assertRaisesRegex(ValueError, "P507 PASS focus.*2: Handle is not initialized"):
            evidence.audit_requests("Start\nHandle is not initialized.\nP507 PASS focus\nERROR: later",
                                    "P507 PASS focus", [])

    def test_focus_rejects_mismatched_or_incomplete_evidence(self):
        cycle = "P507 focus cycle 1 native"
        marker = "P507 FOCUS PASS native hold"
        start, end = request(1)

        def audit(*rows):
            focus.audit("\n".join([cycle, *rows, marker]), "native", "hold")

        audit(start, end)
        for rows in ([start, request(1, run="r2")[1]], [start, request(2)[1]],
                     [request(1, "RestStep")[0], end], [end, start],
                     [start, end, "Dispatching SubmitHeroIntentCommand."],
                     [start, end, "P507 FOCUS PASS native combo"], [start, end, marker],
                     [start, end, "SCRIPT ERROR: exception"], [start, end, cycle]):
            with self.subTest(rows=rows), self.assertRaises(ValueError):
                audit(*rows)

    def test_no_action_still_checks_faults_and_extra_requests(self):
        marker = "P507 FOCUS PASS simulated drag"
        focus.audit(marker, "simulated", "drag")
        for rows in (["Faulted SubmitHeroIntent:StepOrAttack. RunId=r1; RequestId=q1;"],
                     ["P507 focus cycle 1 native"], request(1)):
            with self.subTest(rows=rows), self.assertRaises(ValueError):
                focus.audit("\n".join([*rows, marker]), "simulated", "drag")

    def test_single_run_request_order_and_identity(self):
        marker = "P507 PASS repeat"
        first, second, third = request(1), request(2), request(3)
        valid = first + second + third + [marker]

        def audit(rows):
            evidence.audit_requests("\n".join(rows), marker, evidence.EXPECTED["repeat"])

        audit(valid)
        audit([first[0], second[0], first[1], second[1], *third, marker])
        for rows in (first + request(2, run="r2") + third + [marker],
                     first + first + third + [marker], [marker] + valid[:-1],
                     [s.replace("Intent=", "OtherIntent=") for s in valid],
                     [s.replace("Status=", "OtherStatus=") for s in valid],
                     valid[1:], valid + request(4)):
            with self.subTest(rows=rows), self.assertRaises(ValueError):
                audit(rows)

    def test_paired_cli_uses_selected_evidence_including_both_saves(self):
        with tempfile.TemporaryDirectory() as tmp, contextlib.redirect_stdout(io.StringIO()):
            base = Path(tmp)
            folder = base / "selected"
            folder.mkdir()
            for case, intents in evidence.EXPECTED.items():
                rows = []
                for i, intent in enumerate(intents):
                    rows.extend(request(i, intent, rejected=case == "blocked" and i == 1))
                rows.append(f"P507 PASS {case}")
                (folder / f"p507_movement--{case}.log").write_text("\n".join(rows), encoding="utf-8-sig")

            def saves(root, hp):
                slot = root / "godot/saves/slot_1.json"
                steam = root / "steam/profile/AppData/Roaming/.shatteredpixel/Shattered Pixel Dungeon/game1/game.dat"
                for path in (slot, steam):
                    path.parent.mkdir(parents=True, exist_ok=True)
                slot.write_text(json.dumps({"run": {"currentFloor": {"depth": 1}, "simulationNow": 7},
                                            "dungeon": {"hero": {"cell": 1044, "hp": hp}, "turnCount": 7}}))
                with gzip.open(steam, "wt") as f:
                    json.dump({"depth": 1, "duration": 7, "hero": {"pos": 266, "HP": 20}}, f)
                return steam

            saves(base, 20)
            with patch.object(evidence, "ROOT", base), patch("sys.argv", ["audit", "--logs", str(folder), "--paired"]):
                saves(folder, 1)
                with self.assertRaisesRegex(ValueError, "HP"):
                    evidence.main()
                steam = saves(folder, 20)
                evidence.main()
                steam.unlink()
                with self.assertRaises(FileNotFoundError):
                    evidence.main()

    def test_blocked_requires_the_specific_second_rejection(self):
        with tempfile.TemporaryDirectory() as tmp, contextlib.redirect_stdout(io.StringIO()):
            folder = Path(tmp)
            log = folder / "p507_movement--blocked.log"
            for rejected in (False, True):
                rows = request(1) + request(2, rejected=rejected) + ["P507 PASS blocked"]
                log.write_text("\n".join(rows))
                with self.subTest(rejected=rejected), (contextlib.nullcontext() if rejected else self.assertRaises(ValueError)):
                    evidence.check_log("blocked", evidence.EXPECTED["blocked"], folder)


if __name__ == "__main__":
    unittest.main()
