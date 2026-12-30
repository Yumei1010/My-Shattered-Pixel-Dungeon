"""Negative controls for the desktop input and turn evidence reader."""
import contextlib
import io
import unittest

from p506_evidence import EXPECTED, check_log


def trace(case):
    lines = []
    revision = 3
    for i, kind in enumerate(EXPECTED[case]):
        prompt = case == "jump" and i < 3
        status, reason = ("Rejected", "jump_confirmation_required") if prompt else ("Accepted", "none")
        identity = f"RunId={'a' * 32}; RequestId={i + 1:032x}; "
        lines.append(f"Dispatching SubmitHeroIntentCommand. {identity}Intent={kind}.")
        lines.append(f"Completed SubmitHeroIntent:{kind}. {identity}Status={status}; ReasonCode={reason}; "
                     f"BeforeRevision={revision}; AfterRevision={revision + int(not prompt)}.")
        revision += int(not prompt)
    lines.append(f"P506 PASS {case}")
    return lines


class InputEvidenceTests(unittest.TestCase):
    def test_actions(self):
        with contextlib.redirect_stdout(io.StringIO()):
            for case in EXPECTED:
                with self.subTest(case=case):
                    check_log(case, "\n".join(trace(case)))

    def test_incomplete_title(self):
        events = ["Dispatching command: QuerySaveSlotSummaryCommand.",
                  f"Dispatching QuerySaveSlotSummaryCommand. RequestId={'b' * 32}; SlotId=slot_1.",
                  "Completed command: QuerySaveSlotSummaryCommand."]
        with self.assertRaises(ValueError):
            check_log("menu", "\n".join(events[:2] + trace("menu")))
        with contextlib.redirect_stdout(io.StringIO()):
            check_log("menu", "\n".join(events[:2] + trace("menu") + events[2:]))

    def test_bad_trace(self):
        first, done, *rest = trace("jump")
        good = "\n".join([first, done, *rest])
        changed = [
            "\n".join([done, first, *rest]),
            "\n".join([done, *rest]),
            "\n".join([first, first, done, *rest]),
            "\n".join([rest[-1], first, done, *rest[:-1]]),
            good + "\nP506 PASS jump",
            good + "\nWARNING: ObjectDB instances leaked at exit",
            good + " later",
            good.replace("a" * 32, "b" * 32, 2),
            good.replace(f"{2:032x}", f"{1:032x}"),
            good.replace("jump_confirmation_required", "invalid_target", 1),
            good.replace("AfterRevision=3", "AfterRevision=4", 1),
            good.replace("BeforeRevision=3; AfterRevision=4", "BeforeRevision=4; AfterRevision=5"),
        ]
        for i, raw in enumerate(changed):
            with self.subTest(index=i), self.assertRaises(ValueError):
                check_log("jump", raw)
