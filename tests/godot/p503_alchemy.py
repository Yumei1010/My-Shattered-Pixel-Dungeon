"""Build disposable P5-03 alchemy slots from the unmodified P5-02 pointer fixture."""
from pathlib import Path
import json


def prepare(source: Path, output: Path) -> None:
    data = json.loads(source.read_text(encoding="utf-8-sig"))
    dungeon = data["dungeon"]
    hero = dungeon["hero"]
    assert (dungeon["turnCount"], hero["cell"], dungeon["nextItemId"]) == (0, 1037, 20)
    dungeon["floors"][0]["terrain"][1038] = 28
    template = next(i for i in hero["backpack"] if i["definitionId"] == "ration")
    hero["backpack"].extend([
        dict(template, itemId=20, definitionId="trinket_catalyst"),
        dict(template, itemId=21, definitionId="scroll_recharging", identified=False),
        dict(template, itemId=22, definitionId="seed_sungrass", quantity=3, containerId=15),
    ])
    dungeon["nextItemId"] = 23
    output.mkdir(parents=True, exist_ok=True)

    def save(name):
        (output / (name + ".json")).write_text(json.dumps(data), encoding="utf-8")

    save("pot")
    hero["alchemy"] = {"sequence": 1, "healingCooked": 0, "choice": {
        "catalyst": 20, "first": "salt_cube", "second": "rat_skull",
        "third": "petrified_seed", "fourth": "mossy_clump"}}
    save("paid")
    del hero["alchemy"]
    hero["equippedArtifact1"] = dict(template, itemId=23, definitionId="alchemists_toolkit",
                                     artifact={}, curCharges=4, curChargeKnown=True, cursedKnown=True)
    hero.update(toolkitId=23, alchemyEnergy=2, artifactIds={"alchemists_toolkit": 23})
    dungeon["nextItemId"] = 24
    save("kit")


if __name__ == "__main__":
    root = Path(__file__).resolve().parents[2] / "artifacts/p5"
    prepare(root / "P5-02-A-01/test-saves/slot_1.json", root / "P5-03-alchemy")
