"""Synthetic process output for inventory and window evidence, including failures after PASS."""
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

import p508
import p509
import p509_audit


FAILURES = (
    "ERROR: synthetic failure",
    "FATAL: synthetic failure",
    "Unhandled exception. System.Exception: synthetic",
    "WARNING: ObjectDB instances leaked at exit (run with --verbose for details).",
    "Leaked unsafe reference to object",
    "WARNING: 1 RID allocations of type CanvasItem were leaked at exit.",
    "WARNING: 1 resources still in use at exit (run with --verbose for details).",
    "System.InvalidOperationException: Handle is not initialized.",
    "System.InvalidOperationException: synthetic",
    "Handle is not initialized.",
    "Condition '!rc_owner' is true.",
    "\x1b[31mFATAL:\x1b[0m interrupted",
)
WARNING = "WARNING: Cannot clear frozen container"
FLIGHT = "P509 FLIGHT BackpackToolButton start=(0, 0) point=(3, 0.125) target=(6, 0) error=0.125"
WINDOW = f"{FLIGHT}\nP509 PASS rat\n{WARNING}"
RUN = "1" * 32
IDS = f"RunId={RUN}; RequestId=abc;"
RELOAD = (f"Dispatching SubmitHeroIntentCommand. {IDS} Intent=TransferItem.\n"
          f"Completed SubmitHeroIntent:TransferItem. {IDS} Status=Accepted; ReasonCode=none; BeforeRevision=0; AfterRevision=1.\n"
          "P508 PASS metal-pack-reload")


class ProcessLogTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        quiet = patch("builtins.print")
        quiet.start()
        self.addCleanup(quiet.stop)

    def inventory(self, text, case="cancel"):
        p508.log_path(self.root, case).write_text(text, encoding="utf-8")
        p508.audit(self.root, case, [] if case == "cancel" else ["TransferItem"], {"run": {"runId": RUN}})

    def recorded(self, text, status=0):
        p509.write(self.root / "result.json", dict(case="rat", lang="zhs", size="720x400", zoom=2,
                   runs=[dict(script="rewards", args=["rat"], expected="rat", status=status, matched=True, errors=[])]))
        (self.root / "1.log").write_text(text, encoding="utf-8")
        with patch.object(p509_audit, "checkpoints", return_value=set()), patch.object(p509_audit, "check_save"):
            p509_audit.check_case(self.root, "rat")

    def live(self, text, status=0):
        def run(command, *, stdout, **kwargs):
            stdout.write(text.encode())
            return subprocess.CompletedProcess(command, status)

        with tempfile.TemporaryDirectory(dir=self.root) as tmp, \
                patch.object(p509, "prepare", lambda folder, *_: folder.mkdir()), \
                patch("p509.subprocess.run", run):
            p509.replay("rat", "unused", Path(tmp), False)

    def test_success_does_not_hide_runtime_errors(self):
        for check, clean, error in ((self.inventory, f"{WARNING}\nP508 PASS cancel", ValueError),
                                    (lambda raw: self.inventory(raw, "metal-pack-reload"), RELOAD, ValueError),
                                    (self.recorded, WINDOW, ValueError), (self.live, WINDOW, RuntimeError)):
            check(clean)
            for failure in FAILURES:
                for text in (f"{failure}\n{clean}", f"{clean}\n{failure}"):
                    with self.subTest(check=check, text=text), self.assertRaises(error):
                        check(text)

    def test_flight_error_is_only_a_numeric_measurement(self):
        for check, error in ((self.recorded, ValueError), (self.live, RuntimeError)):
            check(WINDOW.replace("error=0.125", "error=1.25e-1"))
            for text in (WINDOW.replace("start=", "FATAL: start="), WINDOW.replace("error=0.125", "error=bad"),
                         WINDOW + "\nERROR: failed error=0.125"):
                with self.subTest(text=text), self.assertRaises(error):
                    check(text)
        with self.assertRaisesRegex(ValueError, "pickup missed"):
            self.recorded(WINDOW.replace("error=0.125", "error=0.5"))

    def test_exit_markers_and_requests_still_matter(self):
        for check, error in ((self.recorded, ValueError), (self.live, RuntimeError)):
            with self.assertRaises(error):
                check(WINDOW, 139)
            for text in (FLIGHT, WINDOW + "\nP509 PASS rat", WINDOW + "\nP509 PASS door",
                         WINDOW.replace("PASS rat", "PASS door")):
                with self.subTest(check=check, text=text), self.assertRaises(error):
                    check(text)
        for text in ("P508 PASS cancel\nFaulted SubmitHeroIntent:ThrowItem.", "P508 PASS empty", "",
                     "P508 PASS cancel\nNotification subscriber failed after result dispatch began for SubmitHeroIntent:"):
            with self.assertRaises(ValueError):
                self.inventory(text)
        for text in (RELOAD + "\nP508 PASS metal-pack-reload", RELOAD.replace(RUN, "2" * 32),
                     RELOAD.replace("Accepted", "Rejected"), RELOAD.replace("TransferItem", "ThrowItem"),
                     RELOAD.replace("RequestId=abc", "RequestId=xyz", 1)):
            with self.assertRaises(ValueError):
                self.inventory(text, "metal-pack-reload")
