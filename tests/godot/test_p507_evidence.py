"""Regression cases for P5-07 evidence only. All inputs are synthetic."""
import contextlib
import gzip
import io
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import p507_camera as camera
import p507_desktop as desktop
import p507_evidence as evidence
import p507_focus as focus


def request(number, intent="StepOrAttack", run="r1", rejected=False):
    ids = f"RunId={run}; RequestId=q{number};"
    status = "Rejected; ReasonCode=invalid_target" if rejected else "Accepted; ReasonCode=none"
    return [f"DEBUG Dispatching SubmitHeroIntentCommand. {ids} Intent={intent}.",
            f"DEBUG Completed SubmitHeroIntent:{intent}. {ids} Status={status}; BeforeRevision=0; AfterRevision=1."]


def save_events(run, token="b" * 32):
    ids = f"RunId={run}; RequestId={token};"
    return ["Dispatching command: SaveActiveRunCommand.",
            f"Dispatching SaveActiveRunCommand. {ids} SlotId=slot_1.",
            f"Starting SaveActiveRun. RequestId={token}; ActionId=; RunId={run}; Lifecycle=Active; BeforeRevision=7.",
            f"Completed SaveActiveRun. {ids} Status=Accepted; ReasonCode=none; BeforeRevision=7; AfterRevision=7.",
            "Completed command: SaveActiveRunCommand. | Command=SaveActiveRunCommand"]


class EvidenceTests(unittest.TestCase):
    def test_interrupts_require_resume_and_no_replay_on_load(self):
        with tempfile.TemporaryDirectory() as tmp, contextlib.redirect_stdout(io.StringIO()):
            folder = Path(tmp)

            def write(case, intent, count):
                rows = [line for i in range(count) for line in request(i, intent)]
                rows.append(f"P507 INTERRUPT PASS {case}")
                (folder / f"interrupt-{case}.log").write_text("\n".join(rows))

            write("walk", "WalkToCell", 3)
            write("hold", "StepOrAttack", 1)
            write("magic", "ZapWand", 1)
            for case in ("focus", "drag", "menu", "skip", "save", "overlap"):
                write(case, "RestStep", 1)
            evidence.check_interrupts(folder)
            write("save", "RestStep", 2)
            with self.assertRaisesRegex(ValueError, "PASS save"):
                evidence.check_interrupts(folder)
            write("save", "RestStep", 1)
            write("walk", "WalkToCell", 1)
            with self.assertRaisesRegex(ValueError, "PASS walk"):
                evidence.check_interrupts(folder)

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
                            "Log appender 'FileAppender' failed: Cannot access a disposed object.",
                            "\x1b[31mFileAppender\x1b[0m failed: closed",
                            "WARNING: ObjectDB instances leaked at exit",
                            "Leaked unsafe reference", "1 RID allocations of type Texture were leaked",
                            "resources still in use at exit", 'Condition "!rc_owner" is true'):
                for log in (f"{failure}\n{raw}", f"{raw}\n{failure}"):
                    with self.subTest(log=log), self.assertRaises(ValueError):
                        audit(log)

    def test_movement_audits_queries_to_eof(self):
        marker = "P507 PASS focus"
        command = "QuerySaveSlotSummaryCommand"
        send, done = f"Dispatching command: {command}.", f"Completed command: {command}."
        query = f"Dispatching {command}. RequestId={'a' * 32}; SlotId=slot_1."
        with tempfile.TemporaryDirectory() as tmp, contextlib.redirect_stdout(io.StringIO()):
            folder = Path(tmp)

            def check(*lines):
                (folder / "p507_movement--focus.log").write_text("\n".join(lines))
                evidence.check_log("focus", [], folder)

            check(send, query, marker, done)
            for rows in ([send, query, marker], [send, marker, done], [marker, done],
                         [send, query, done, marker, send, query, done]):
                with self.subTest(rows=rows), self.assertRaisesRegex(ValueError, command):
                    check(*rows)

    def test_save_requires_each_stage_and_the_same_accepted_request(self):
        marker = "P507 PASS focus"
        run, token = "a" * 32, "b" * 32
        save = save_events(run, token)

        def audit(*lines):
            evidence.audit_requests("\n".join(lines), marker, [])

        audit(*save, marker)
        audit(*save[:3], marker, *save[3:])
        second = [row.replace(token, "c" * 32) for row in save]
        audit(*save[:3], *second[:3], marker, *second[3:], *save[3:])
        audit("Starting unrelated probe for SaveActiveRunCommand", marker, "Object name: 'FileAppender'.")
        bad = [save[:i] + save[i + 1:] for i in range(len(save))]
        bad += [save + save, save + [save[-1]], save[:2] + [save[3], save[2], save[4]],
                save[:3] + [save[4], save[3]], save[:2] + [save[2] + " " + save[3], save[4]]]
        for index, old, new in ((1, "slot_1", "slot_0"), (2, run, "c" * 32), (3, token, "c" * 32),
                                (3, "Accepted", "Rejected"), (3, "none", "unstable"),
                                (2, "BeforeRevision=7", "BeforeRevision=8"), (3, "AfterRevision=7", "AfterRevision=8"),
                                (3, "AfterRevision=7.", "AfterRevision=7. | AfterRevision=8"),
                                (4, "Command=SaveActiveRunCommand", "Command=OtherCommand")):
            rows = save.copy()
            rows[index] = rows[index].replace(old, new)
            bad.append(rows)
        for rows in bad:
            with self.subTest(rows=rows), self.assertRaisesRegex(ValueError, "SaveActiveRun"):
                audit(marker, *rows)

    def test_movement_needs_the_active_slot_even_when_no_save_lines_remain(self):
        run = "d" * 32
        for case in ("stairs", "transition", "tome"):
            marker = f"P507 PASS {case}"
            rows = request(1, run=run)
            save = save_events(run)
            evidence.audit_output("\n".join([*rows, *save, marker]), marker)
            for bad in ([], save_events("c" * 32), [s.replace("slot_1", "slot_2") for s in save],
                        save + save_events(run, "e" * 32)):
                with self.subTest(case=case, bad=bad), self.assertRaisesRegex(ValueError, "SaveActiveRun"):
                    evidence.audit_output("\n".join([*rows, *bad, marker]), marker)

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

    def test_xev_requires_one_final_release_after_only_real_repeat_pairs(self):
        def event(kind, time, code=40, window="0x600001"):
            return (f"Key{kind} event, serial 25, synthetic NO, window {window},\n"
                    f"    root 0x21f, subw 0x0, time {time}, (89,77), root:(800,500),\n"
                    f"    state 0x0, keycode {code} (keysym 0x64, d), same_screen YES,\n\n")

        first = event("Release", 20)
        repeat = first + event("Press", 20)
        last = event("Release", 60)
        self.assertEqual(focus.audit_xev(last), 0)
        self.assertEqual(focus.audit_xev(repeat + last), 1)
        for bad in ("", repeat, first + last, first + event("Press", 21) + last,
                    first + event("Press", 20, code=41) + last, repeat + event("Release", 60, window="0x4"),
                    event("Press", 40) + last, last.replace("0x64, d", "0x65, e"), last.replace("NO", "YES")):
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                focus.audit_xev(bad)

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
        taps = request(4, "WalkToCell") + request(5, "WalkToCell")
        valid = first + second + third + taps + [marker]

        def audit(rows):
            evidence.audit_requests("\n".join(rows), marker, evidence.EXPECTED["repeat"])

        audit(valid)
        audit([first[0], second[0], first[1], second[1], *third, *taps, marker])
        for rows in (first + request(2, run="r2") + third + taps + [marker],
                     first + first + third + taps + [marker], [marker] + valid[:-1],
                     first + second + third + [marker],
                     valid[:-3] + request(5) + [marker],
                     valid[:-1] + request(6, "WalkToCell") + [marker],
                     [s.replace("Intent=", "OtherIntent=") for s in valid],
                     [s.replace("Status=", "OtherStatus=") for s in valid],
                     valid[1:], valid + request(6)):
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
                    rows.extend(request(i, intent, run="a" * 32, rejected=case == "blocked" and i == 1))
                if case in ("stairs", "transition", "tome"):
                    rows.extend(save_events("a" * 32))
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


class DesktopEvidenceTests(unittest.TestCase):
    def test_only_visible_rockfall_shakes_and_the_hud_never_moves(self):
        still = [(t, 0, 0, 0, 0) for t in range(0, 1501, 100)]
        moving = still.copy()
        for i in range(5, 11):
            moving[i] = (i * 100, -3, 13 - i, 0, 0)
        self.assertEqual(0, camera.audit_motion(still, False))
        self.assertEqual(8, camera.audit_motion(moving, True))
        for frames, enabled in ((still, True), (moving, False), (moving[:-5], True), (moving[1:], True),
                                (still[:2] + still[6:], False), (moving + [(1600, 1, 1, 0, 0)], True),
                                (moving[:6] + still[6:], True), (moving + [(1600, 14, 1, 0, 0)], True),
                                (moving + [(1600, 0, 0, 1, 0)], True)):
            with self.subTest(frames=frames, enabled=enabled), self.assertRaises(ValueError):
                camera.audit_motion(frames, enabled)

    def test_three_hits_require_the_dodge_between_contacts_and_the_right_flash(self):
        frame = [(0, 11, 0, 0, 0), (400, 11, 1, 0, 0), (700, 11, 1, 156, 0),
                 (1000, 7, 0, 154, 31), (1500, 7, 0, 0, 10)]
        self.assertEqual(desktop.check_beats(frame, True), ([400, 700, 1000], [0, 0, 31]))
        for index, replacement in ((0, (0, 11, 0, 80, 0)), (1, (400, 11, 0, 0, 0)),
                                   (2, (700, 11, 1, 0, 0)), (2, (400, 11, 1, 156, 0)),
                                   (2, (700, 11, 0, 156, 0)), (3, (1000, 7, 0, 154, 24))):
            with self.subTest(replacement=replacement), self.assertRaises(ValueError):
                desktop.check_beats(frame[:index] + [replacement] + frame[index + 1:], True)
        with self.assertRaises(ValueError):
            desktop.check_beats(frame, False)

    def test_desktop_save_binds_to_the_original_run_after_the_last_result(self):
        run = "1" * 32
        commit = f"Completed CommitRunSuspendCommand. RunId={run}."
        start, end = request(1, run=run, rejected=True)

        def audit(*lines):
            desktop.check_log("\n".join(lines), run, [evidence.STEP], rejected_index=0)

        audit(start, end, commit)
        for lines in ((start, end), (start, commit, end), (start, end, commit, commit),
                      (start, end, commit.replace(run, "0" * 32)), (start, end, commit, start),
                      (*request(1, run="2" * 32, rejected=True), commit),
                      (*request(1, run=run), commit),
                      (start, end.replace("invalid_target", "invalid_item"), commit)):
            with self.subTest(lines=lines), self.assertRaises(ValueError):
                audit(*lines)
        desktop.check_log(commit, run, [])
        with self.assertRaises(ValueError):
            desktop.check_log("\n".join((start, end, commit)), run, [])

    def test_desktop_chord_requires_ordered_steps_and_an_exact_final_cell(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp)
            inputs = [[1, "w", 1], [10, "d", 1], [340, "w", 0], [560, "d", 0]]
            (folder / "input.json").write_text(json.dumps(inputs))
            frames = [(0, 0, 0), (100, 32, 32), (220, 64, 64), (330, 96, 96), (450, 128, 96), (610, 160, 96)]

            def audit(rows):
                trace = "ms\teast_px\tnorth_px\n" + "".join(f"{t}\t{x}\t{y}\n" for t, x, y in rows)
                (folder / "trace.tsv").write_text(trace)
                desktop.check_trace(folder, "diagonal")

            audit(frames)
            for bad in (frames[:2] + frames[3:], frames[:-1] + [(610, 159, 96)],
                        frames[:-1] + [(560, 160, 96)], frames[:2] + frames[1:]):
                with self.subTest(bad=bad), self.assertRaises(ValueError):
                    audit(bad)
            inputs[0], inputs[1] = inputs[1], inputs[0]
            (folder / "input.json").write_text(json.dumps(inputs))
            with self.assertRaisesRegex(ValueError, "input order"):
                audit(frames)

    def test_entrance_reports_first_map_difference_and_rejects_unrelated_visibility(self):
        game = {"version": 937, "seed": 494175135946, "depth": 1, "duration": 0,
                "hero": {"class": "WARRIOR", "pos": 476}}
        level = {"width": 40, "height": 33, "map": [1] * 1320, "mapped": [False] * 1320,
                 "visited": [453 <= cell <= 499 for cell in range(1320)]}
        floor = dict(level, entranceCell=476, terrain=list(level["map"]), visible=list(level["visited"]))
        slot = {"random": {"rootSeedHex": format(game["seed"], "x")},
                "run": {"currentFloor": {"depth": 1}, "simulationNow": 0},
                "dungeon": {"turnCount": 0, "hero": {"heroClassId": "warrior", "cell": 476}, "floors": [floor]}}

        def audit():
            with patch.object(desktop, "read", side_effect=[game, {"level": level}, slot]), \
                    contextlib.redirect_stdout(io.StringIO()):
                desktop.check_entrance(Path("seed"))

        audit()
        floor["terrain"][9:11] = [2, 2]
        with self.assertRaisesRegex(ValueError, "terrain differs at 9"):
            audit()
        floor["terrain"] = list(level["map"])
        floor["visible"][453], floor["visible"][500] = False, True
        with self.assertRaisesRegex(ValueError, "observation"):
            audit()
        floor["visible"] = list(level["visited"])
        for mask in (floor["visible"], floor["visited"]):
            mask[476], mask[500] = False, True
        with self.assertRaisesRegex(ValueError, "observation"):
            audit()

    def test_spent_mine_keeps_the_spear_visible_and_the_neighbor_active(self):
        traps = [{"pos": 1204, "active": False, "visible": True},
                 {"pos": 1257, "active": True, "visible": True}]
        level = {"traps": traps, "heaps": [{"pos": 1204, "seen": True,
                                            "items": [{"__className": "missiles.ThrowingSpear"}]}]}
        floor = {"traps": [dict(t, cell=t["pos"]) for t in traps], "visible": [True] * 1300,
                 "items": [{"cell": 1204, "definitionId": "throwing_spear"}], "terrain": [9] * 1300}
        desktop.check_spent_mine(level, floor)
        for target, field, change in ((floor["traps"][0], "visible", False), (traps[0], "active", True),
                                      (traps[1], "active", False), (level["heaps"][0], "seen", False),
                                      (floor["items"][0], "cell", 1203), (floor, "items", [])):
            with self.subTest(field=field, change=change), patch.dict(target, {field: change}), \
                    self.assertRaises(ValueError):
                desktop.check_spent_mine(level, floor)


if __name__ == "__main__":
    unittest.main()
