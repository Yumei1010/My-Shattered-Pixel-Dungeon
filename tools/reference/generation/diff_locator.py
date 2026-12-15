"""Structured stage, seed, and field diff localization for generation fixtures."""
from __future__ import annotations

from dataclasses import asdict, dataclass
import re

SEWER_TILE_CASE_RE = re.compile(r"^sewer_d(\d+)_s(-?\d+)$")

SAMPLE_DEFAULT_STAGES = {
    "room-rolls": "room-selection",
    "sewer-depth3": "painting",
    "layouts": "layout",
    "regional-layouts": "layout",
    "base-paint": "painting",
    "regional-paint": "painting",
    "regional-rooms": "painting",
    "side-rooms": "cross-floor",
    "sewer-boss": "painting",
    "tile-sheet": "tile-mapping",
}


@dataclass(frozen=True)
class DiffLocation:
    sample: str
    stage: str
    seed: str
    field: str
    line: int
    expected: str
    actual: str

    def format_message(self) -> str:
        return (
            f"[{self.sample}] stage={self.stage} seed={self.seed} "
            f"field={self.field} line={self.line}: "
            f"expected={self.expected!r} actual={self.actual!r}"
        )

    def to_dict(self) -> dict[str, object]:
        return asdict(self)


def _snippet(text: str, limit: int = 80) -> str:
    return text if len(text) <= limit else text[:limit] + f"...(len={len(text)})"


def _first_char_diff(exp: str, act: str) -> tuple[int, str, str]:
    for idx, (ce, ca) in enumerate(zip(exp, act)):
        if ce != ca:
            return idx, ce, ca
    idx = min(len(exp), len(act))
    return idx, (exp[idx:idx + 1] or "<EOL>"), (act[idx:idx + 1] or "<EOL>")


def _first_token_diff(exp_tokens: list[str], act_tokens: list[str], names: list[str], prefix: str) -> tuple[str, str, str]:
    count = max(len(exp_tokens), len(act_tokens))
    for i in range(count):
        ev = exp_tokens[i] if i < len(exp_tokens) else "<MISSING>"
        av = act_tokens[i] if i < len(act_tokens) else "<MISSING>"
        if ev != av:
            col = names[i] if i < len(names) else f"col[{i}]"
            field = f"{prefix}.{col}" if prefix else col
            return field, ev, av
    return prefix or "line", " ".join(exp_tokens), " ".join(act_tokens)


def _first_csv_diff(exp_csv: str, act_csv: str, field_name: str, width: int | None) -> tuple[str, str, str]:
    ev_list = exp_csv.split(",") if exp_csv else []
    av_list = act_csv.split(",") if act_csv else []
    count = max(len(ev_list), len(av_list))
    for pos in range(count):
        ev = ev_list[pos] if pos < len(ev_list) else "<MISSING>"
        av = av_list[pos] if pos < len(av_list) else "<MISSING>"
        if ev != av:
            if width and width > 0:
                coord = f" ({pos % width},{pos // width})"
            else:
                coord = ""
            return f"{field_name}[pos={pos}{coord}]", ev, av
    return field_name, _snippet(exp_csv), _snippet(act_csv)


def _classify_key_stage(sample_key: str, key: str) -> str:
    if sample_key == "tile-sheet":
        return "tile-mapping"
    if sample_key == "room-rolls":
        return "room-selection"
    if sample_key == "side-rooms":
        if key in ("deck", "next"):
            return "cross-floor"
        if key == "size":
            return "room-selection"
        if key in ("paint", "maze"):
            return "painting"
    if key in ("budget", "spec"):
        return "room-selection"
    if key in ("builder", "shuffle", "retry", "layout", "link", "attempts"):
        return "layout"
    if key in ("boss", "gold", "plant", "heap", "mob"):
        return "population"
    if key in ("map", "room", "edge", "trap", "trapBudget", "paintOrder", "environmentFirst", "row") or key.startswith("["):
        return "painting"
    if key == "next":
        return SAMPLE_DEFAULT_STAGES.get(sample_key, "painting")
    return SAMPLE_DEFAULT_STAGES.get(sample_key, "unknown")


def _parse_header_context(sample_key: str, line: str) -> tuple[str, int | None] | None:
    parts = line.split()
    if not parts:
        return None
    head = parts[0]
    if head == "seed" and len(parts) >= 2:
        raw = parts[1]
        if sample_key == "regional-layouts" and "," in raw:
            s, d, m = (raw.split(",") + ["?", "?"])[:3]
            return f"{s} (depth={d}, mode={m})", None
        if sample_key == "sewer-boss" and len(parts) >= 3:
            return f"{raw} (gooRoom={parts[2]})", None
        return raw, None
    if head == "case" and len(parts) >= 2:
        if sample_key == "regional-paint" and len(parts) >= 4:
            return f"{parts[1]} (depth={parts[2]}, feeling={parts[3]})", None
        if sample_key == "regional-rooms" and len(parts) >= 7:
            return f"{parts[6]} (case={parts[1]}, depth={parts[2]}, feeling={parts[3]})", None
        if sample_key == "tile-sheet" and len(parts) >= 5:
            name, depth, width = parts[1], parts[2], int(parts[3])
            match = SEWER_TILE_CASE_RE.match(name)
            if match:
                return f"{match.group(2)} (case={name}, depth={depth})", width
            return f"static (case={name}, depth={depth})", width
        return " ".join(parts[1:]), None
    return None


def _analyze_line_diff(
    sample_key: str,
    exp_line: str,
    act_line: str,
    current_seed: str,
    row_index: int,
    tile_width: int | None,
) -> tuple[str, str, str, str, str]:
    if sample_key == "room-rolls":
        et = exp_line.split()
        at = act_line.split()
        seed = at[0] if at else (et[0] if et else "?")
        names = ["seed", "budget", "connector", "width", "height", "next"]
        field, ev, av = _first_token_diff(et, at, names, "room_roll")
        return "room-selection", seed, field, ev, av

    et = exp_line.split()
    at = act_line.split()
    ekey = et[0] if et else "<EMPTY>"
    akey = at[0] if at else "<EMPTY>"
    key = akey if akey != "<EMPTY>" else ekey

    if sample_key == "side-rooms":
        return _analyze_side_rooms_line(et, at, current_seed)

    stage = _classify_key_stage(sample_key, key)
    seed = current_seed

    if ekey != akey:
        return stage, seed, f"recordKey({ekey}!={akey})", _snippet(exp_line), _snippet(act_line)

    if key == "row" and len(et) == 2 and len(at) == 2:
        col, ev, av = _first_char_diff(et[1], at[1])
        return stage, seed, f"row[{row_index}].col[{col}]", ev, av

    if key.startswith("["):
        ev_vals = exp_line.strip("[] ").split(",")
        av_vals = act_line.strip("[] ").split(",")
        count = max(len(ev_vals), len(av_vals))
        for col in range(count):
            ev = ev_vals[col].strip() if col < len(ev_vals) else "<MISSING>"
            av = av_vals[col].strip() if col < len(av_vals) else "<MISSING>"
            if ev != av:
                return "painting", seed, f"terrain[row={row_index},col={col}]", ev, av

    if sample_key == "tile-sheet" and key in ("map", "var", "terrain", "flat", "walls"):
        field, ev, av = _first_csv_diff(
            exp_line[len(key) + 1:] if len(exp_line) > len(key) else "",
            act_line[len(key) + 1:] if len(act_line) > len(key) else "",
            key,
            tile_width,
        )
        return "tile-mapping", seed, field, ev, av

    col_schemas: dict[str, list[str]] = {
        "seed": ["key", "seed", "meta"],
        "case": ["key", "arg1", "arg2", "arg3", "arg4", "arg5", "arg6", "arg7"],
        "builder": ["key", "builderClass"],
        "budget": ["key", "standardBudget"],
        "spec": ["key", "roomClass", "sizeCategory"],
        "retry": ["key", "attempt", "initialLinks"],
        "layout": ["key", "initialIndex", "roomClass", "left", "top", "right", "bottom"],
        "link": ["key", "fromRoom", "toRoom"],
        "attempts": ["key", "attempts"],
        "trapBudget": ["key", "trapBudget"],
        "environmentFirst": ["key", "environmentFirst"],
        "map": ["key", "width", "height", "entranceCell", "exitCell"],
        "boss": ["key", "gooPos", "ratKingPos"],
        "gold": ["key", "cell", "amount"],
        "plant": ["key", "cell"],
        "heap": ["key", "cell", "heapType"],
        "mob": ["key", "cell"],
        "next": ["key", "nextLong"],
    }
    if key == "room":
        names = (
            ["key", "id", "roomClass", "sizeCategory", "left", "top", "right", "bottom"]
            if len(at) == 8 or len(et) == 8
            else ["key", "id", "roomClass", "left", "top", "right", "bottom"]
        )
        rid = at[1] if len(at) > 1 else "?"
        field, ev, av = _first_token_diff(et[1:], at[1:], names[1:], f"room[{rid}]")
        return stage, seed, field, ev, av
    if key == "edge":
        edge_id = f"({at[1]},{at[2]})" if len(at) > 2 else "(?,?)"
        field, ev, av = _first_token_diff(et[1:], at[1:], ["roomA", "roomB", "doorX", "doorY", "doorType"], f"edge{edge_id}")
        return stage, seed, field, ev, av
    if key == "trap":
        cell_id = at[1] if len(at) > 1 else "?"
        names = ["cell", "trapClass", "visible", "active"] if max(len(et), len(at)) > 3 else ["cell", "trapClass"]
        field, ev, av = _first_token_diff(et[1:], at[1:], names, f"trap[{cell_id}]")
        return stage, seed, field, ev, av
    if key == "gold":
        cell_id = at[1] if len(at) > 1 else "?"
        field, ev, av = _first_token_diff(et[1:], at[1:], ["cell", "amount"], f"gold[{cell_id}]")
        return stage, seed, field, ev, av
    if key == "heap":
        cell_id = at[1] if len(at) > 1 else "?"
        field, ev, av = _first_token_diff(et[1:], at[1:], ["cell", "heapType"], f"heap[{cell_id}]")
        return stage, seed, field, ev, av
    if key == "retry":
        attempt = at[1] if len(at) > 1 else "?"
        field, ev, av = _first_token_diff(et[1:], at[1:], ["attempt", "initialLinks"], f"retry[{attempt}]")
        return stage, seed, field, ev, av
    if key in ("shuffle", "paintOrder"):
        for idx in range(max(len(et), len(at)) - 1):
            ev = et[idx + 1] if idx + 1 < len(et) else "<MISSING>"
            av = at[idx + 1] if idx + 1 < len(at) else "<MISSING>"
            if ev != av:
                return stage, seed, f"{key}[{idx}]", ev, av
    if key in col_schemas:
        field, ev, av = _first_token_diff(et[1:], at[1:], col_schemas[key][1:], key)
        return stage, seed, field, ev, av
    return stage, seed, key, _snippet(exp_line), _snippet(act_line)


def _analyze_side_rooms_line(et: list[str], at: list[str], current_seed: str) -> tuple[str, str, str, str, str]:
    key = at[0] if at else (et[0] if et else "<EMPTY>")
    ekey = et[0] if et else "<EMPTY>"
    if ekey != key:
        return _classify_key_stage("side-rooms", key), current_seed, f"recordKey({ekey}!={key})", " ".join(et), " ".join(at)
    if key == "deck":
        s = at[1] if len(at) > 1 else "?"
        large = at[2] if len(at) > 2 else "?"
        depth = at[3] if len(at) > 3 else "?"
        seed = f"{s} (large={large}, depth={depth})"
        field, ev, av = _first_token_diff(et[1:], at[1:], ["seed", "large", "depth", "styles"], "deck")
        if field == "deck.styles":
            es = (et[4].split(",") if len(et) > 4 else [])
            as_ = (at[4].split(",") if len(at) > 4 else [])
            for idx in range(max(len(es), len(as_))):
                eitem = es[idx] if idx < len(es) else "<MISSING>"
                aitem = as_[idx] if idx < len(as_) else "<MISSING>"
                if eitem != aitem:
                    return "cross-floor", seed, f"deck.styles[{idx}]", eitem, aitem
        return "cross-floor", seed, field, ev, av
    if key == "next":
        return "cross-floor", current_seed, "deck.next", (et[1] if len(et) > 1 else "<MISSING>"), (at[1] if len(at) > 1 else "<MISSING>")
    if key == "size":
        style = at[1] if len(at) > 1 else "?"
        field, ev, av = _first_token_diff(et[1:], at[1:], ["style", "minWidth", "maxWidth", "minHeight", "maxHeight"], "size")
        return "room-selection", f"static (style={style})", field, ev, av
    if key == "paint":
        style = at[1] if len(at) > 1 else "?"
        orient = at[2] if len(at) > 2 else "?"
        s = at[3] if len(at) > 3 else "?"
        seed = f"{s} (style={style}, dir={orient})"
        field, ev, av = _first_token_diff(et[1:], at[1:], ["style", "orientation", "seed", "width", "height", "doorType", "interior"], "paint")
        if field == "paint.interior" and len(et) > 7 and len(at) > 7:
            idx, cev, cav = _first_char_diff(et[7], at[7])
            return "painting", seed, f"paint.interior[{idx}]", cev, cav
        return "painting", seed, field, ev, av
    if key == "maze":
        s = at[1] if len(at) > 1 else "?"
        w = at[2] if len(at) > 2 else "?"
        h = at[3] if len(at) > 3 else "?"
        secret = at[4] if len(at) > 4 else "?"
        seed = f"{s} (w={w}, h={h}, secret={secret})"
        last_col = "prizeCell" if secret == "true" else "next"
        field, ev, av = _first_token_diff(et[1:], at[1:], ["seed", "width", "height", "secret", "cells", last_col], "maze")
        if field == "maze.cells" and len(et) > 5 and len(at) > 5:
            idx, cev, cav = _first_char_diff(et[5], at[5])
            return "painting", seed, f"maze.cells[{idx}]", cev, cav
        return "painting", seed, field, ev, av
    return "cross-floor", current_seed, key, _snippet(" ".join(et)), _snippet(" ".join(at))


def locate_first_diff(sample_key: str, expected_text: str, actual_text: str) -> DiffLocation | None:
    """Return the first structured stage/seed/field mismatch, or None if identical."""
    if expected_text == actual_text:
        return None
    exp_lines = expected_text.splitlines()
    act_lines = actual_text.splitlines()
    current_seed = "?"
    row_index = 0
    tile_width: int | None = None

    for line_no, (exp_line, act_line) in enumerate(zip(exp_lines, act_lines), 1):
        # Update context from the authoritative actual line first (or expected if actual differs on header).
        header = _parse_header_context(sample_key, act_line) or _parse_header_context(sample_key, exp_line)
        if header is not None:
            current_seed, maybe_width = header
            row_index = 0
            if maybe_width is not None:
                tile_width = maybe_width
        elif sample_key == "side-rooms" and act_line.startswith("deck "):
            parts = act_line.split()
            if len(parts) >= 4:
                current_seed = f"{parts[1]} (large={parts[2]})"

        if exp_line != act_line:
            stage, seed, field, ev, av = _analyze_line_diff(
                sample_key, exp_line, act_line, current_seed, row_index, tile_width
            )
            return DiffLocation(sample_key, stage, seed, field, line_no, ev, av)

        if act_line.startswith("row ") or act_line.startswith("["):
            row_index += 1

    if len(exp_lines) != len(act_lines):
        line_no = min(len(exp_lines), len(act_lines)) + 1
        ev = _snippet(exp_lines[line_no - 1]) if line_no <= len(exp_lines) else "<EOF>"
        av = _snippet(act_lines[line_no - 1]) if line_no <= len(act_lines) else "<EOF>"
        ref = act_lines[line_no - 1] if line_no <= len(act_lines) else exp_lines[line_no - 1]
        key = ref.split()[0] if ref.split() else "EOF"
        return DiffLocation(
            sample_key,
            _classify_key_stage(sample_key, key),
            current_seed,
            "lineCount/EOF",
            line_no,
            ev,
            av,
        )

    return DiffLocation(
        sample_key,
        SAMPLE_DEFAULT_STAGES.get(sample_key, "unknown"),
        current_seed,
        "lineEndings/finalNewline",
        len(act_lines),
        repr(expected_text[-4:]),
        repr(actual_text[-4:]),
    )
