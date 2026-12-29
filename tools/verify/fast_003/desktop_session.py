"""Match the source desktop host's run and persistence lifecycle in log order."""
from collections import Counter
import re

COMMANDS = ("BeginRunInitialization", "EnterDungeon", "LoadSavedRun", "SaveActiveRun",
            "SuspendRun", "DeleteSaveSlot", "EndRun")
OPERATIONS = {"LoadSavedRun": "ResumeRunInitialization", "SuspendRun": "SuspendRunToMenu"}
NAMES = "|".join((*COMMANDS, *OPERATIONS.values(), "ResetRandomModelForRun", "RestoreRandomModelForRun"))
LIFECYCLE = re.compile(rf"(?:Dispatching|Starting|Completed) (?:{NAMES})(?:Command)?\.")
UI = re.compile(rf"(Dispatching|Completed) command: ({NAMES})Command\.")
FIELDS = re.compile(r"\b(RunId|RequestId|BeforeRevision|AfterRevision|Status|ReasonCode|SlotId|RootSeed)=(\w*)")


def require(condition, detail):
    if not condition:
        raise ValueError(detail)


class Session:
    def __init__(self, body, seed, seen):
        self.seed, self.seen = seed, seen
        self.records = []
        self.pos = 0
        self.ui = []
        self.done = Counter()
        active = Counter()
        for line in body.splitlines():
            match = UI.search(line)
            if match:
                if match[1] == "Dispatching":
                    self.ui.append(match[2])
                    active[match[2]] += 1
                else:
                    require(active[match[2]] > 0, f"UI completed before dispatch: {line}")
                    active[match[2]] -= 1
                    self.done[match[2]] += 1
            record = LIFECYCLE.search(line)
            if record:
                self.records.append(line[record.start():].split(" | ", 1)[0])
            if record or "SubmitHeroIntent" in line:
                # The structured fields after the separator must agree with the message.
                fields = {}
                for key, value in FIELDS.findall(line):
                    require(fields.setdefault(key, value) == value, f"Conflicting {key}: {line}")

    def expect(self, message):
        # A notification can dispatch SuspendRun before SaveActiveRun finishes logging.
        # Keep the order of starts and completions strict, including the actual RequestId.
        if (message.startswith("Completed ") and self.pos + 1 < len(self.records)
                and self.records[self.pos].startswith("Dispatching ") and self.records[self.pos + 1] == message):
            self.records.insert(self.pos, self.records.pop(self.pos + 1))
        actual = self.records[self.pos] if self.pos < len(self.records) else None
        require(actual == message, f"Lifecycle #{self.pos + 1}: expected {message}, got {actual}")
        self.pos += 1

    def command(self, name, run, before, after, *, prior="", phase="Active"):
        require(self.ui and self.ui.pop(0) == name and self.done[name] > 0, f"Missing UI command {name}")
        self.done[name] -= 1
        record = self.records[self.pos] if self.pos < len(self.records) else ""
        match = re.search(r"RequestId=([0-9a-f]{32})\b", record)
        require(match and int(match[1], 16) and match[1] not in self.seen,
                f"Missing or duplicate lifecycle request: {record}")
        request = match[1]
        self.seen.add(request)
        owner = "" if name in ("BeginRunInitialization", "LoadSavedRun", "DeleteSaveSlot") else f"RunId={run}; "
        suffix = {"EnterDungeon": "; HeroClass=warrior", "EndRun": "; EndReason=hero_died"}.get(name, "")
        if name in ("SaveActiveRun", "LoadSavedRun", "DeleteSaveSlot"):
            suffix = "; SlotId=slot_1"
        self.expect(f"Dispatching {name}Command. {owner}RequestId={request}{suffix}.")
        operation = OPERATIONS.get(name, name)
        old = prior if name in ("BeginRunInitialization", "LoadSavedRun") else run
        self.expect(f"Starting {operation}. RequestId={request}; ActionId=; RunId={old}; "
                    f"Lifecycle={phase}; BeforeRevision={before}.")
        if name in ("BeginRunInitialization", "LoadSavedRun"):
            verb = "Reset" if name == "BeginRunInitialization" else "Restore"
            self.expect(f"Completed {verb}RandomModelForRunCommand. RunId={run}; RootSeed={self.seed}.")
        current = "" if name == "SuspendRun" else run
        self.expect(f"Completed {operation}. RunId={current}; RequestId={request}; Status=Accepted; "
                    f"ReasonCode=none; BeforeRevision={before}; AfterRevision={after}.")

    def enter(self, run, prior="", rev=0):
        self.command("BeginRunInitialization", run, rev, 1, prior=prior, phase="Ended" if prior else "NoRun")
        self.command("EnterDungeon", run, 1, 2, phase="Starting")
        self.save(run, 2)

    def save(self, run, revision):
        self.command("SaveActiveRun", run, revision, revision)

    def finish(self, run, revision):
        self.save(run, revision)
        self.command("SuspendRun", run, revision, 0)
        require(self.pos == len(self.records) and not self.ui and not any(self.done.values()),
                "Extra lifecycle records")
