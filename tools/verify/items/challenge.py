"""Exercise four P3-09 failures on a passing pair of TRX files without changing them."""
import argparse
import contextlib
import io
import json
import tempfile
from pathlib import Path

from audit import REFERENCE, Run, audit, require


def challenge(base):
    catalog = json.loads((REFERENCE / "item-catalog.json").read_bytes())
    debug = Run(base / "Debug.trx")
    release = Run(base / "Release.trx")

    def check(reason=None):
        with tempfile.TemporaryDirectory() as tmp, contextlib.redirect_stdout(io.StringIO()):
            try:
                result = audit(catalog, debug, release, Path(tmp))
            except ValueError as error:
                require(reason and reason in str(error), f"wrong failure: {error}")
            else:
                if reason is None:
                    require(result == 0, "expected a passing baseline")
                else:
                    require(reason == "OPEN" and result == 1, f"missed {reason}")
                    lines = (Path(tmp) / "transforms.tsv").read_text(encoding="utf-8").splitlines()
                    require("salt_cube\ttx__transmute_trinket\tOPEN" in lines, "wrong open transformation")
        print(f"Rejected: {reason}" if reason else "Baseline passed")

    check()
    case = debug.tests["LabHostedState"].pop()
    check("LabHostedState")
    debug.tests["LabHostedState"].append(case)
    case = next(test for test in release.tests["MeatDrop"] if "GreatCrab" in test)
    release.tests["MeatDrop"].remove(case)
    check("GreatCrab")
    release.tests["MeatDrop"].append(case)
    del debug.samples["trinket_scroll", "salt_cube"]
    check("source samples differ")
    del release.samples["trinket_scroll", "salt_cube"]
    check("OPEN")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    challenge(parser.parse_args().directory)
