"""Generate native SpriteFrames from the reviewed v4.0.3 actor catalog.

No Java parsing or runtime state selection occurs here. --check is read-only.
"""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import subprocess

ROOT = Path(__file__).resolve().parents[2]
COMMIT = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6"
CATALOG = ROOT / "resource/catalog/shattered_actors.json"


def local_path(resource, prefix):
    if not resource.startswith(prefix) or ".." in resource.split("/"):
        raise ValueError(f"Invalid resource path: {resource}")
    path = (ROOT / resource.removeprefix("res://")).resolve()
    if not path.is_relative_to(ROOT):
        raise ValueError(f"Resource escaped repository: {resource}")
    return path


def render(entry, texture_size):
    width, height = entry["frame_size"]
    if width <= 0 or height <= 0:
        raise ValueError(f"Invalid frame size: {entry['resource_path']}")
    columns = texture_size[0] // width
    regions = {}
    names = set()
    for animation in entry["animations"]:
        name = animation["name"]
        if not name or any(c not in "abcdefghijklmnopqrstuvwxyz_0123456789" for c in name) or name in names:
            raise ValueError(f"Invalid or duplicate animation name: {name}")
        names.add(name)
        if animation["fps"] < 0 or not animation["frames"] or not isinstance(animation["loop"], bool):
            raise ValueError(f"Invalid animation: {name}")
        for index in animation["frames"]:
            if type(index) is not int or index < 0:
                raise ValueError(f"Invalid frame index: {index}")
            if "regions" in entry:
                rect = entry["regions"][index]
            else:
                rect = [index % columns * width,
                        index // columns * height + entry["row_offset_y"], width, height]
            x, y, w, h = rect
            if min(x, y) < 0 or min(w, h) <= 0 or x+w > texture_size[0] or y+h > texture_size[1]:
                raise ValueError(f"Frame {index} outside {texture_size}: {entry['resource_path']} {rect}")
            regions[index] = rect
    if not names:
        raise ValueError("Empty animation resource")
    lines = [f'[gd_resource type="SpriteFrames" load_steps={len(regions)+2} format=3]', '',
             f'[ext_resource type="Texture2D" path="{entry["source_texture"]}" id="1_atlas"]', '']
    for index, rect in sorted(regions.items()):
        lines += [f'[sub_resource type="AtlasTexture" id="AtlasTexture_f{index:02}"]',
                  'atlas = ExtResource("1_atlas")',
                  'region = Rect2(' + ', '.join(map(str, rect)) + ')', '']
    blocks = []
    for animation in entry["animations"]:
        frames = [f'{{\n"duration": 1.0,\n"texture": SubResource("AtlasTexture_f{i:02}")\n}}'
                  for i in animation["frames"]]
        blocks.append('{\n"frames": [' + ', '.join(frames) + '],\n'
                      + f'"loop": {str(animation["loop"]).lower()},\n'
                      + f'"name": &"{animation["name"]}",\n"speed": {float(animation["fps"]):.1f}\n}}')
    lines += ['[resource]', 'animations = [' + ', '.join(blocks) + ']']
    return '\n'.join(lines) + '\n'


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--source-root", type=Path, help="Verify recorded Java blobs at the pinned commit")
    args = parser.parse_args()
    catalog = json.loads(CATALOG.read_text(encoding="utf-8"))
    if catalog["schema_version"] != 1 or catalog["source_commit"] != COMMIT:
        raise ValueError("Unsupported actor catalog baseline")
    if args.source_root:
        for path, expected in catalog["sources"].items():
            data = subprocess.check_output(["git", "-C", str(args.source_root), "show", COMMIT+":"+path])
            blob = hashlib.sha1(b"blob "+str(len(data)).encode()+b"\0"+data).hexdigest()
            if blob != expected["git_blob"] or hashlib.sha256(data).hexdigest() != expected["sha256"]:
                raise ValueError(f"Source mismatch: {path}")
    manifest = json.loads((ROOT / "assets/shattered/manifest.json").read_text(encoding="utf-8"))
    if manifest["source_commit"] != COMMIT:
        raise ValueError("Asset manifest baseline mismatch")
    upstream = {f["path"]: f for f in manifest["files"]}
    textures = {}
    outputs = {}
    for entry in catalog["entries"]:
        texture = entry["source_texture"]
        if texture not in textures:
            data = local_path(texture, "res://assets/shattered/sprites/").read_bytes()
            if data[:8] != b"\x89PNG\r\n\x1a\n":
                raise ValueError(f"Invalid PNG: {texture}")
            textures[texture] = (hashlib.sha256(data).hexdigest(), struct.unpack(">II", data[16:24]))
        digest, dimensions = textures[texture]
        relative = texture.removeprefix("res://assets/shattered/")
        if digest != entry["source_sha256"] or digest != upstream[relative]["sha256"]:
            raise ValueError(f"Texture hash mismatch: {texture}")
        for source in entry["source_files"]:
            if source not in catalog["sources"]:
                raise ValueError(f"Unregistered source: {source}")
        path = local_path(entry["resource_path"], "res://resource/animation/actors/")
        if path in outputs:
            raise ValueError(f"Duplicate resource: {path}")
        outputs[path] = render(entry, dimensions).encode("utf-8")
    # Validate the entire catalog before writing any output.
    failures = []
    for path, content in outputs.items():
        if args.check:
            if not path.exists() or path.read_bytes() != content:
                failures.append(str(path.relative_to(ROOT)))
        else:
            path.parent.mkdir(parents=True, exist_ok=True)
            if not path.exists() or path.read_bytes() != content:
                path.write_bytes(content)
    extra = set((ROOT / "resource/animation/actors").glob("*.tres")) - outputs.keys()
    failures.extend(f"Uncatalogued resource: {p.relative_to(ROOT)}" for p in sorted(extra))
    if failures:
        raise ValueError("Resource drift:\n" + '\n'.join(failures))
    print(f"ACTOR FRAMES {'CHECK PASS' if args.check else 'GENERATED'}: "
          f"{len(outputs)} resources, {len(textures)} textures")


if __name__ == "__main__":
    main()
