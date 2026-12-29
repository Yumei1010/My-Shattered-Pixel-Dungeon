"""Negative controls for the P6-01 audit. Run from the project root with unittest."""
import unittest
from unittest.mock import patch

from tools.verify import p6_scope as scope


class ScopeTests(unittest.TestCase):
    def test_history(self):
        src = (scope.ROOT / scope.INDEX).read_text(encoding="utf-8")
        first = next(s for s in src.splitlines() if s.startswith("| [FAST-001]"))
        b = src.split("## P6-01-B ", 1)[1].split("\n## ", 1)[0]
        for target, replacement, error in (
            (first, "", "Missing rows"),
            (first, first + "\n" + first, "repeated"),
            ("| 独立 |", "| 单人 |", "attribution"),
            ("[66c2de7]", "[5f4612b6]", "report"),
            ("/P1-02-R2.md", "/P1-02.md", "wrong evidence links"),
            ("d10ee4b", "72dde74", "missing key revision"),
            ("`72dde74` `be403bd` ", "", "missing key revision"),
            ("dungeon_view_session_smoke.gd)", "p504_feedback_smoke.gd)", "replay entry"),
            ("[A、B]", "[A]", "missing acceptance IDs"),
            (b, "", "P6-01-B"),
        ):
            with self.subTest(reason=error, target=target[:24]):
                self.assertIn(target, src)
                with self.assertRaisesRegex(ValueError, error):
                    scope.check_index(src.replace(target, replacement, 1))

    def test_source_tables(self):
        read_rows = scope.rows

        def corrupted(path):
            data = read_rows(path)
            if path.endswith("excluded.tsv"):
                data[0]["rationale"] = ""
            elif path.endswith("FAST-003-states.tsv"):
                next(r for r in data if r["file"] == "413.json")["normalized"] = "0" * 64
            elif path.endswith("p5-sewers-groups.tsv"):
                data.pop()
            return data

        with patch.object(scope, "rows", corrupted):
            for check, error in ((scope.check_items, "exclusions"), (scope.check_routes, "old checkpoint"),
                                 (scope.check_ui, "incomplete index")):
                with self.subTest(reason=error), self.assertRaisesRegex(ValueError, error):
                    check()

    def test_changed_input_same_result(self):
        read_rows = scope.rows

        def changed(path):
            data = read_rows(path)
            if path.endswith("sewer_return_r7.tsv"):
                data[0]["key"] = "different"
            return data

        with patch.object(scope, "rows", changed), self.assertRaisesRegex(ValueError, "first input difference"):
            scope.check_routes()
