"""Generate native art resources from the reviewed, pinned art catalog (no gameplay).

--check validates image coverage, hashes, geometry and deterministic resource bytes.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess

from generate_actor_frames import COMMIT, ROOT, local_path, render as render_frames

CATALOG = ROOT / "resource/catalog/shattered_art.json"


def rect_text(rect):
    return "Rect2(" + ", ".join(map(str, rect)) + ")"


def validate_rect(rect, size, context):
    if len(rect) != 4 or any(type(v) is not int for v in rect):
        raise ValueError(f"Invalid integer region: {context}")
    x, y, w, h = rect
    if min(x, y) < 0 or min(w, h) <= 0 or x+w > size[0] or y+h > size[1]:
        raise ValueError(f"Region outside {size}: {context} {rect}")


def render(entry, size):
    kind = entry["kind"]
    texture = entry["source_texture"]
    context = entry["resource_path"]
    if kind == "sprite_frames":
        return render_frames(entry, size)
    if kind in ("atlas_texture", "style_box_texture"):
        validate_rect(entry["region"], size, context)
        resource_type = "AtlasTexture" if kind == "atlas_texture" else "StyleBoxTexture"
        lines = [f'[gd_resource type="{resource_type}" load_steps=2 format=3]', '',
                 f'[ext_resource type="Texture2D" path="{texture}" id="1_texture"]', '', '[resource]']
        if kind == "atlas_texture":
            lines += ['atlas = ExtResource("1_texture")', 'region = ' + rect_text(entry["region"])]
        else:
            margins = entry["margins"]
            if len(margins) != 4 or min(margins) < 0 or margins[0]+margins[2] > entry["region"][2] or margins[1]+margins[3] > entry["region"][3]:
                raise ValueError(f"Invalid nine-patch margins: {context}")
            lines += ['texture = ExtResource("1_texture")', 'region_rect = ' + rect_text(entry["region"])]
            for side, margin in zip(["left", "top", "right", "bottom"], margins):
                lines += [f'texture_margin_{side} = {float(margin):.1f}', f'content_margin_{side} = {float(margin):.1f}']
        return '\n'.join(lines) + '\n'
    if kind == "tile_set":
        w, h = entry["tile_size"]
        if min(w, h) <= 0 or size[0] % w or size[1] % h:
            raise ValueError(f"Tile sheet is not a complete grid: {context}")
        columns, rows = size[0] // w, size[1] // h
        symbols = entry.get("index_symbols", {})
        if any(not key.isdigit() or int(key) >= columns*rows for key in symbols):
            raise ValueError(f"Tile symbol index outside sheet: {context}")
        lines = ['[gd_resource type="TileSet" load_steps=3 format=3]', '',
                 f'[ext_resource type="Texture2D" path="{texture}" id="1_texture"]', '',
                 '[sub_resource type="TileSetAtlasSource" id="TileSetAtlasSource_sheet"]',
                 'texture = ExtResource("1_texture")', f'texture_region_size = Vector2i({w}, {h})']
        for y in range(rows):
            for x in range(columns):
                lines += [f'{x}:{y}/0 = 0', f'{x}:{y}/0/custom_data_0 = {y*columns+x}']
                names = symbols.get(str(y*columns+x), [])
                if names:
                    lines += [f'{x}:{y}/0/custom_data_1 = ' + json.dumps("|".join(names))]
        lines += ['', '[resource]', f'tile_size = Vector2i({w}, {h})',
                  'custom_data_layer_0/name = "source_index"', 'custom_data_layer_0/type = 2',
                  'custom_data_layer_1/name = "source_symbols"', 'custom_data_layer_1/type = 4',
                  'sources/0 = SubResource("TileSetAtlasSource_sheet")']
        return '\n'.join(lines) + '\n'
    raise ValueError(f"Unknown art resource kind: {kind}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--source-root", type=Path)
    args = parser.parse_args()
    catalog = json.loads(CATALOG.read_text(encoding="utf-8"))
    manifest = json.loads((ROOT / "assets/shattered/manifest.json").read_text(encoding="utf-8"))
    if catalog["schema_version"] != 1 or catalog["source_commit"] != COMMIT or manifest["source_commit"] != COMMIT:
        raise ValueError("Unsupported art source baseline")
    assets = {"res://assets/shattered/"+f["path"]: f for f in manifest["files"]
              if f["role"] == "runtime" and f["path"].endswith((".png", ".jpg"))}
    images = {}
    for image in catalog["images"]:
        path = image["resource_path"]
        if path in images or path not in assets:
            raise ValueError(f"Duplicate or unknown image: {path}")
        digest = hashlib.sha256(local_path(path, "res://assets/shattered/").read_bytes()).hexdigest()
        if digest != image["source_sha256"] or digest != assets[path]["sha256"]:
            raise ValueError(f"Image hash mismatch: {path}")
        images[path] = image
    if images.keys() != assets.keys():
        raise ValueError("Art inventory does not cover all upstream PNG/JPEG images")
    if args.source_root:
        for path, expected in catalog["sources"].items():
            if path.startswith("assets/"):
                data = (ROOT / path).read_bytes()
            else:
                data = subprocess.check_output(["git", "-C", str(args.source_root), "show", COMMIT+":"+path])
            if hashlib.sha256(data).hexdigest() != expected["sha256"]:
                raise ValueError(f"Art definition source mismatch: {path}")
            if "git_blob" in expected:
                blob = hashlib.sha1(b"blob "+str(len(data)).encode()+b"\0"+data).hexdigest()
                if blob != expected["git_blob"]:
                    raise ValueError(f"Art source blob mismatch: {path}")
    outputs = {}
    references = {p: [] for p in images}
    item_reference = json.loads((ROOT / "resource/catalog/shattered_item_art.json").read_text(encoding="utf-8"))
    if item_reference["source_commit"] != COMMIT:
        raise ValueError("Item reference baseline mismatch")
    item_expected = {e["symbol"]: (e["index"], e["region"], "res://assets/shattered/"+e["texture"])
                     for e in item_reference["entries"]}
    item_actual = {e["source_symbol"]: (e["source_index"], e["region"], e["source_texture"])
                   for e in catalog["entries"] if e.get("source_symbol", "").startswith("ItemSpriteSheet.")}
    if item_actual != item_expected:
        raise ValueError("Item art catalog differs from Java execution reference")
    for entry in catalog["entries"]:
        texture = entry["source_texture"]
        if texture not in images or entry["source_sha256"] != images[texture]["source_sha256"]:
            raise ValueError(f"Unverified art texture: {texture}")
        for source in entry["source_files"]:
            if source not in catalog["sources"]:
                raise ValueError(f"Unregistered art source: {source}")
        prefix = "res://resource/animation/effects/" if entry["kind"] == "sprite_frames" else "res://resource/art/"
        path = local_path(entry["resource_path"], prefix)
        if path.suffix != ".tres" or path in outputs:
            raise ValueError(f"Duplicate or invalid output: {path}")
        outputs[path] = render(entry, images[texture]["pixel_size"]).encode("utf-8")
        references[texture].append(entry["resource_path"])
    for path, image in images.items():
        if sorted(references[path]) != sorted(image["derived_resources"]):
            raise ValueError(f"Image/resource coverage mismatch: {path}")
    # No writes until all hashes, geometry and cross-references have passed.
    failures = []
    for path, content in outputs.items():
        if args.check:
            if not path.exists() or path.read_bytes() != content:
                failures.append(str(path.relative_to(ROOT)))
        else:
            path.parent.mkdir(parents=True, exist_ok=True)
            if not path.exists() or path.read_bytes() != content:
                path.write_bytes(content)
    actual = set((ROOT / "resource/art").rglob("*.tres")) | set((ROOT / "resource/animation/effects").glob("*.tres"))
    extra = actual - outputs.keys()
    failures.extend(f"Uncatalogued art resource: {p.relative_to(ROOT)}" for p in sorted(extra))
    if failures:
        raise ValueError("Art resource drift:\n" + '\n'.join(failures))
    print(f"ART RESOURCES {'CHECK PASS' if args.check else 'GENERATED'}: {len(outputs)} resources, {len(images)} images")


if __name__ == "__main__":
    main()
