"""Title query logs in P5-08, P5-09 and P5-10, with and without structured fields."""
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import p508
import p509
import p510_evidence


COMMAND = "QuerySaveSlotSummaryCommand"
SEND = f"Dispatching command: {COMMAND}."
DONE = f"Completed command: {COMMAND}."
TOKEN = "a" * 32
QUERY = f"Dispatching {COMMAND}. RequestId={TOKEN}; SlotId=slot_1."
FIELDS = f" | RequestId={TOKEN}, SlotId=slot_1"
RUN = "b" * 32


class SlotSummaryTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.actions = []
        for i, (kind, rev) in enumerate(zip(p510_evidence.REQUESTS, (2, 3, 4, 5, 7)), 1):
            ids = f"RunId={RUN}; RequestId={i:032x};"
            self.actions.extend([f"Dispatching SubmitHeroIntentCommand. {ids} Intent={kind}.",
                                 f"Completed SubmitHeroIntent:{kind}. {ids} Status=Accepted; ReasonCode=none; "
                                 f"BeforeRevision={rev}; AfterRevision={rev+1}."])

    def inventory(self, text):
        (self.root / "godot.log").write_text(text.replace("@", "P508 PASS cancel"), encoding="utf-8")
        with patch("builtins.print"):
            p508.audit(self.root, "cancel", [], {"run": {"runId": RUN}})

    def window(self, text):
        passed, errors = p509.check_output(text.replace("@", "P509 PASS turn-dial"), "turn-dial")
        self.assertTrue(passed)
        if errors:
            raise ValueError(errors[0])

    def desktop(self, text):
        body = "\n".join(self.actions + ["P5-10 DESKTOP PASS 720x400-eng"])
        p510_evidence.requests(text.replace("@", body), RUN)

    def test_optional_queries_can_overlap_and_finish_after_success(self):
        second = QUERY.replace(TOKEN, "c" * 32).replace("slot_1", "slot_6")
        for rows in ([], [SEND, QUERY, DONE], [SEND, QUERY, SEND, second, "@", DONE, DONE],
                     [SEND, QUERY, DONE, SEND, second.replace("slot_6", "slot_1"), DONE],
                     [SEND + f" | Command={COMMAND}", QUERY + FIELDS + "\x1b[0m", "@", DONE + f" | Command={COMMAND}"]):
            for audit in (self.inventory, self.window, self.desktop):
                with self.subTest(rows=rows, audit=audit):
                    audit("\n".join(rows if "@" in rows else rows + ["@"]))

    def test_missing_and_out_of_order_query_stages_are_rejected(self):
        for rows in ([SEND, QUERY], [SEND, DONE], [QUERY, DONE], [SEND, DONE, QUERY], [DONE, SEND, QUERY],
                     [SEND, QUERY, DONE, DONE], [SEND, QUERY, QUERY, DONE], [SEND, SEND, QUERY, DONE],
                     [SEND, QUERY, DONE + f" | Command=OtherCommand"], [SEND, QUERY + " " + DONE, DONE],
                     [SEND, QUERY, DONE, "@", SEND, QUERY.replace(TOKEN, "d" * 32)]):
            for audit in (self.inventory, self.window, self.desktop):
                with self.subTest(rows=rows, audit=audit), self.assertRaisesRegex(ValueError, COMMAND):
                    audit("\n".join(rows if "@" in rows else rows + ["@"]))

    def test_duplicate_invalid_or_conflicting_summary_fields_are_rejected(self):
        for query in (QUERY.replace(TOKEN, "0" * 32), QUERY.replace(TOKEN, "bad"), QUERY.replace("slot_1", "slot_7"),
                      QUERY + FIELDS.replace(TOKEN, "d" * 32), QUERY + FIELDS.replace("slot_1", "slot_2"),
                      QUERY + "\n" + DONE + "\n" + SEND + "\n" + QUERY.replace("slot_1", "slot_2")):
            for audit in (self.inventory, self.window, self.desktop):
                with self.subTest(query=query, audit=audit), self.assertRaisesRegex(ValueError, COMMAND):
                    audit("\n".join([SEND, query, DONE, "@"]))
