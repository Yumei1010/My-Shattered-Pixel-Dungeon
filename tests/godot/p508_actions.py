"""960x600, 2x, Simplified Chinese. Steps contain only literal keys, mouse positions, waits and frames."""
from time import monotonic, sleep

# @frame waits for the view, ~seconds controls settling time, h starts a long press, d/u hold/release a key.
KEYS = """
727,412,3 @1-pick 611,517,3 @2-right h,611,517 @3-detail Escape @4-back Escape @5-cancel
h,936,406 @6-quick h,427,519 @7-qdetails Escape @8-qback 428,520 @9-qaim Escape ~.42
F2 @10-pouch F1 @11-main i @12-hidden 723,575,3 @13-wnd F2 @14-wnd2 Escape @15-back
F2 @16-hidden-f2 F1 ~.43 h,649,516 @17-bind 610,410 @18-left Escape ~.38 d,i ~.7 @19-i u,i @20-irelease Escape @21-clean
"""
GHOST = """
448,310 @1-choices 442,374 @2-weapon Escape @3-cancel 516,374 @4-armor 540,360 @5-back
516,374 @6-armor 422,360 ~.75 @7-claim
"""
PAID = "3 @1-paid Escape @2-confirm Escape @3-blocked"
COOK = """
513,310 ~.8 @1-bench j @2-guide f @3-bag 538,242 @4-meat h,228,235 @5-hold Escape 228,235 @6-replace
Escape @7-empty i 538,242 @8-slot c ~.17 @9-cooked r @10-again
Escape @11-clear f @12-bag 364,242 @13-catalyst c @14-low x @15-energize 364,299 @16-choose
Escape @17-cancel 365,299 @18-reselect 479,315 @19-energy Return @20-blocked Escape @21-esc
Return @22-choices Escape @23-esc
"""
MULTIPLE = "513,310 ~.83 f @1-slots 364,298 @2-recipes"
SIMPLE = {
    "ghost": GHOST, "full": GHOST, "quiet": GHOST,
    "keys": KEYS,
    "holster": "4 F5 @1-holster 611,515 @2-bound F1 4 @3-quick 714,529 @4-aim 4 ~.79 @5-thrown",
    "refill": """1 @1-aim 1 ~1.1 @2-empty 1 @3-picker 608,310 @4-stayed 608,310 ~2.1
                 @5-restored 1 @6-aim Escape ~.58 @7-back""",
    "discard": PAID + " 250,220 @4-outside 772,528 ~.9 @5-discard",
    "reserved": MULTIPLE + " x @3-energy 364,298 @4-options 476,350 @5-all Escape @6-return 475,263 @7-crafted Escape ~.95 @8-exit",
    "multiple": MULTIPLE + """ c @3-c Return @4-enter Escape @5-clear x @6-energy 364,298 @7-quantity
                             476,350 @8-both Escape @9-back i @10-select 539,241 @11-only Return ~.45 @12-cook Escape ~.8 @13-end""",
    "manual": """513,310 ~.9 j @1-guide 645,126 @2-Food 651,340 @3-recipe c ~.35 @4-cook r @5-repeat
                 Escape j Escape ~.9 @6-close""",
}


def select_rat(ui, case, delay):
    ui.steps(f"Tab ~{delay} @1-tab")
    if not ui.java:
        return
    # The stock client cycles a HashSet. If its first target differs from
    # this fixture, preserve the first frame and explicitly cycle once more.
    from p508_desktop import tab_far
    far = not case.endswith("-near")
    if tab_far(ui.folder, case, "1-tab") != far:
        (ui.folder / "1-tab.png").rename(ui.folder / "1-first-tab.png")
        print("Java target order: second Tab needed for", case, flush=True)
        ui.steps(f"Tab ~{delay} @1-tab")
        if tab_far(ui.folder, case, "1-tab") != far:
            raise ValueError("Could not select the requested enemy")


def throw(ui, case):
    ui.steps("@0-start")
    if case in ("angle", "angle-near", "angle-bag", "blocked"):
        key, confirm = ("609,517,2", "609,517") if case == "angle-bag" else ("1", "1")
        select_rat(ui, case, .44)
        ui.steps(f"{key} ~.10 @2-aim {confirm} ~.8 @3-end")
        return
    if case in ("tab", "tab-bag", "tab-bag-near"):
        select_rat(ui, case, .28)
    if case in ("tab", "quick", "plain"):
        ui.steps("1 @2-aim 1")
    else:
        confirm = {"escape": "Escape", "empty": "720,517", "middle": "609,517,2",
                   "right": "609,517,3", "alt": "648,517"}.get(case, "609,517")
        ui.steps("609,517 ~.09 @1-detail 838,563 @2-aim " + confirm)
    ui.steps("~.91 @3-end")


def notes(ui, reload):
    targets = ("648,468", "610,517", "684,519")
    if not reload:
        book = (385, 470, 483) if ui.java else (376, 466, 484)
        for i, title in enumerate(("Worn_7", "Spare", "Share")):
            ui.steps(f"{targets[i]} @{i}-item 876,{book[i]} @{i}-input t,{title} Return @{i}-saved Escape ~.33")
    stage = "reloaded" if reload else "again"
    for i, pos in enumerate(targets):
        ui.steps(f"{pos} @{i}-{stage} Escape ~.33")


def prompt(ui):
    for i, pos in enumerate(("529,492", "550,513", "528,499", "551,499")):
        ui.steps(f"1 @{i}-aim {pos} @{i}-tap ~.75")
    ui.steps("720,517,2 @6-frost")
    ui.move(608, 310)
    sleep(.25)
    ui.xd("mousedown", 1, "mouseup", 1)
    start = monotonic()
    flight = ["frame,before_seconds,after_seconds"]
    for i in range(8):
        before = monotonic() - start
        ui.capture(f"7-flight-{i}")
        flight.append(f"{i},{before:.6f},{monotonic()-start:.6f}")
        sleep(.016)
    (ui.folder / "flight.csv").write_text("\n".join(flight) + "\n", encoding="ascii")
    ui.steps("~.95 @8-result")


def alchemy(ui):
    ui.steps(COOK)
    if not ui.java:
        ui.save_payment()
    ui.steps("395,336 @24-choice Escape @25-back 566,336 @26-fourth")
    # The random fourth trinket determines the height of its description.
    frame = ui.frame()

    def red(x, y):
        r, g, b = frame.getpixel((x, y))
        return r > 130 and r > g * 1.6 and r > b * 1.55

    rows = [y for y in range(300, 570) if all(red(x, y) for x in (374, 383, 388, 452, 462, 539, 578))]
    if len(rows) < 8:
        raise ValueError("Missing confirmation buttons on fourth trinket")
    ui.steps(f"421,{rows[len(rows)//2]} ~.6 @27-claimed f @28-bag Escape ~.35 Escape ~.85 @29-return")


def perform(ui, case):
    if case in SIMPLE:
        ui.steps(SIMPLE[case])
    elif case in ("check", "reload"):
        notes(ui, case == "reload")
    elif case == "final":
        prompt(ui)
    elif case == "first":
        alchemy(ui)
    elif case == "armor":
        ui.steps(PAID + """ 772,563 @4-reselect 648,466 @5-upgrade Escape @6-back 648,466 @7-repeat
                 712,560 ~.62 @8-more 712,560 ~.7 @9-two 646,464 @10-detach""")
        ui.steps("773,568" if ui.java else "708,565")
        ui.steps("""@11-detached 609,518 @12-next 850,566 ~.72 @13-worn 758,518 @14-seal 850,566 @15-masks
                 645,468 @16-affix""")
    elif case == "pages":
        ui.steps("4 @1-picker")
        for i in range(1, 6):
            ui.steps(f"F{i} @{i + 1}-F{i}")
        ui.steps("F1 Escape ~.42 i @7-hide 4 @8-window")
        for i in range(1, 6):
            ui.steps(f"F{i} @{i + 8}-W{i}")
        ui.steps("Escape ~.44 F1 @14-main 1 @15-aim F2 @16-another")
    else:
        throw(ui, case)
