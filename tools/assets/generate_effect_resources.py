"""Emit independent presentation presets/scenes and material presets, without game wiring."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[2]
COMMIT = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6"
BASE = "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/"
SPD = "SPD-classes/src/main/java/com/watabou/"
PROFILES = {
    "flame": ("FlameParticle", True), "elmo": ("ElmoParticle", True),
    "smoke": ("SmokeParticle", False), "smoke_spew": ("SmokeParticle", False),
    "poison": ("PoisonParticle", True), "poison_splash": ("PoisonParticle", True),
    "corrosion": ("CorrosionParticle", False), "corrosion_splash": ("CorrosionParticle", False),
    "spark": ("SparkParticle", True), "spark_static": ("SparkParticle", True),
    "blast": ("BlastParticle", True), "blood": ("BloodParticle", False),
    "blood_burst": ("BloodParticle", True), "leaf": ("LeafParticle", False),
    "magic": ("MagicMissile", True), "white": ("MagicMissile", True),
    "ward": ("MagicMissile", True), "ward_up": ("MagicMissile", True),
    "healing": ("Speck", False), "toxic": ("Speck", False),
    "corrosion_gas": ("Speck", False), "paralysis_gas": ("Speck", False), "steam": ("Speck", False),
}


def scalar(value):
    if isinstance(value, bool):
        return str(value).lower()
    if isinstance(value, str):
        return json.dumps(value)
    if isinstance(value, list):
        return "Color(" + ", ".join(map(str, value)) + ")"
    return str(value)


def build():
    outputs, effects, materials = {}, [], []
    sources = {SPD + p for p in ["noosa/Visual.java", "noosa/NoosaScript.java", "noosa/PseudoPixel.java",
               "noosa/particles/PixelParticle.java", "noosa/particles/Emitter.java", "glwrap/Blending.java",
               "utils/ColorMath.java", "noosa/SkinnedBlock.java", "noosa/tweeners/AlphaTweener.java", "gltextures/TextureCache.java"]}
    sources |= {BASE + p for p in ["effects/MagicMissile.java", "effects/Speck.java", "effects/Beam.java",
                "effects/Lightning.java", "effects/Ripple.java", "effects/Wound.java", "effects/Surprise.java",
                "effects/Flare.java", "sprites/CharSprite.java", "scenes/GameScene.java", "actors/blobs/ToxicGas.java"]}
    for owner, _ in PROFILES.values():
        if owner not in ["MagicMissile", "Speck"]:
            sources.add(BASE + "effects/particles/" + owner + ".java")

    def effect(name, kind, source, texture=None, **properties):
        path = f"resource/effects/presets/{name}.tres"
        scene = f"resource/effects/scenes/{name}.tscn"
        lines = ['[gd_resource type="Resource" script_class="SpdEffectPreset" load_steps=' + str(3 if texture else 2) + ' format=3]', '',
                 '[ext_resource type="Script" path="res://scripts/presentation/effects/effect_preset.gd" id="1_definition"]']
        if texture:
            lines.append(f'[ext_resource type="Texture2D" path="{texture}" id="2_texture"]')
        lines += ['', '[resource]', 'script = ExtResource("1_definition")', f'effect_id = &"{name}"', f'kind = "{kind}"']
        if texture:
            lines.append('texture = ExtResource("2_texture")')
        lines += [key + " = " + scalar(value) for key, value in properties.items()]
        outputs[path] = '\n'.join(lines) + '\n'
        outputs[scene] = f'''[gd_scene load_steps=3 format=3]

[ext_resource type="Script" path="res://scripts/presentation/effects/effect_player.gd" id="1_player"]
[ext_resource type="Resource" path="res://{path}" id="2_preset"]

[node name="{''.join(p.title() for p in name.split('_'))}" type="Node2D"]
script = ExtResource("1_player")
preset = ExtResource("2_preset")
'''
        effects.append({"id": name, "kind": kind, "preset": "res://"+path, "scene": "res://"+scene,
                        "source_files": source, "properties": properties, "texture": texture,
                        "emitter_policy": "Finite 1-second preview pour / 8x8 area unless source-specific; burst counts and preview seed are presentation authoring choices."})

    for profile, (owner, additive) in PROFILES.items():
        source = BASE + "effects/" + ("particles/" if owner not in ["MagicMissile", "Speck"] else "") + owner + ".java"
        texture = None
        if profile == "healing":
            texture = "res://resource/art/specks/healing.tres"
        elif profile in ["toxic", "corrosion_gas", "paralysis_gas", "steam"]:
            texture = "res://resource/art/specks/steam.tres"
        props = {"profile": profile, "additive": additive}
        if profile in ["blast", "blood_burst", "poison_splash", "corrosion_splash"]:
            props["burst_count"] = 24
        if profile == "flame":
            props["emission_interval"] = 0.06  # CharSprite BURNING
        if profile == "toxic":
            props["emission_interval"] = 0.4  # ToxicGas.use
        effect(profile, "particles", [source], texture, **props)
    for name, duration, tint in [("death_ray", 0.5, [1, 1, 1, 1]), ("light_ray", 1.0, [1, 1, 1, 1]),
                                 ("health_ray", 0.75, [1, 1, 1, 1]), ("sun_ray", 1.0, [1, 1, 0.25, 1])]:
        tex = "light_ray" if name == "sun_ray" else name
        effect(name, "beam", [BASE+"effects/Beam.java"], f"res://resource/art/effects/{tex}.tres", duration=duration, additive=True, tint=tint, replace_color=(name == "sun_ray"))
    for kind, tex, duration in [("ripple", "ripple", 0.5), ("wound", "wound", 1.0), ("surprise", "exclamation", 1.0), ("lightning", "lightning", 0.3)]:
        effect(kind, kind, [BASE+"effects/"+kind.title()+".java"], f"res://resource/art/effects/{tex}.tres",
               duration=duration, additive=(kind == "lightning"), tint=[1, 0, 0, 1] if kind == "wound" else [1, 1, 1, 1])
    effect("flare", "flare", [BASE+"effects/Flare.java"], additive=True)
    for profile, size, additive in [("flame", 4, True), ("magic", 0, True), ("poison", 3, True), ("corrosion", 3, False), ("white", 4, True), ("ward", 4, True)]:
        name = "missile_"+profile
        effect(name, "missile", [BASE+"effects/MagicMissile.java"], profile=profile, additive=additive, emission_interval=0.01)
        # Keep MagicMissile's size() centered rectangular emitter.
        outputs[f"resource/effects/presets/{name}.tres"] += f"emission_rect = Rect2({-size/2}, {-size/2}, {size}, {size})\n"

    def material(name, shader, params, source, texture=None):
        path = "resource/materials/"+name+".tres"
        text = f'''[gd_resource type="ShaderMaterial" load_steps=2 format=3]

[ext_resource type="Shader" path="res://resource/shaders/{shader}.gdshader" id="1_shader"]

[resource]
resource_local_to_scene = true
shader = ExtResource("1_shader")
'''
        text += ''.join(f'shader_parameter/{key} = ' + ("Vector4(" + ", ".join(map(str, value)) + ")" if isinstance(value, list) else scalar(value)) + '\n' for key, value in params.items())
        outputs[path] = text
        scene = "resource/effects/material_samples/"+name+".tscn"
        tex = texture or "res://resource/animation/actors/warrior_tier_1.tres"
        lines = ['[gd_scene load_steps=5 format=3]', '',
                 f'[ext_resource type="Material" path="res://{path}" id="1_material"]',
                 '[ext_resource type="Script" path="res://scripts/presentation/effects/material_clock.gd" id="2_clock"]',
                 f'[ext_resource type="{"Texture2D" if texture else "SpriteFrames"}" path="{tex}" id="3_texture"]', '',
                 f'[node name="{name}" type="{"TextureRect" if texture else "AnimatedSprite2D"}"]',
                 'texture_filter = 1', 'material = ExtResource("1_material")']
        if texture:
            lines += ['offset_right = 64.0', 'offset_bottom = 64.0', 'texture = ExtResource("3_texture")', 'expand_mode = 1']
        else:
            lines += ['sprite_frames = ExtResource("3_texture")', 'animation = &"idle"']
        lines += ['', '[node name="Clock" type="Node" parent="."]', 'script = ExtResource("2_clock")']
        # Three external resources + scene itself.
        lines[0] = '[gd_scene load_steps=4 format=3]'
        outputs[scene] = '\n'.join(lines) + '\n'
        materials.append({"id": name, "resource_path": "res://"+path, "scene": "res://"+scene,
                          "source_files": source, "shader": shader, "parameters": params})

    visual = [SPD+"noosa/Visual.java", SPD+"noosa/NoosaScript.java"]
    material("normal", "noosa_color", {}, visual)
    material("additive", "noosa_additive", {}, visual+[SPD+"glwrap/Blending.java"])
    material("invert", "noosa_color", {"color_mul": [-1, -1, -1, 1], "color_add": [1, 1, 1, 0]}, visual)
    material("half_lightness", "noosa_color", {"color_mul": [0.5, 0.5, 0.5, 1]}, visual)
    material("white_flash", "noosa_color", {"flash_duration": 0.05}, [BASE+"sprites/CharSprite.java"]+visual)
    material("invisibility", "noosa_color", {"fade_duration": 0.4, "fade_from": 1.0, "fade_to": 0.4}, [BASE+"sprites/CharSprite.java", SPD+"noosa/tweeners/AlphaTweener.java"]+visual)
    material("fade_out", "noosa_color", {"fade_duration": 1.0, "fade_from": 1.0, "fade_to": 0.0}, [SPD+"noosa/tweeners/AlphaTweener.java"]+visual)
    for i in range(5):
        material("water_"+str(i), "scrolling_water", {}, [BASE+"scenes/GameScene.java", SPD+"noosa/SkinnedBlock.java"], "res://assets/shattered/environment/water"+str(i)+".png")
    return outputs, effects, materials, sorted(sources)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--source-root", type=Path)
    args = parser.parse_args()
    outputs, effects, materials, sources = build()
    catalog_path = ROOT / "resource/catalog/shattered_effects.json"
    if args.source_root:
        source_records = {}
        for path in sources:
            data = subprocess.check_output(["git", "-C", str(args.source_root), "show", COMMIT+":"+path])
            source_records[path] = {"git_blob": hashlib.sha1(b"blob "+str(len(data)).encode()+b"\0"+data).hexdigest(), "sha256": hashlib.sha256(data).hexdigest()}
    else:
        if not catalog_path.exists():
            raise ValueError("First generation requires --source-root")
        source_records = json.loads(catalog_path.read_text(encoding="utf-8"))["sources"]
    if set(source_records) != set(sources):
        raise ValueError("Effect source set changed; regenerate with --source-root")
    catalog = {"schema_version": 1, "source_commit": COMMIT, "license": "GPL-3.0-or-later", "sources": source_records,
               "simulation_step": 1/60, "random_policy": "Independent seeded cosmetic RNG; preserves ranges, not Java random stream identity.",
               "effects": effects, "materials": materials}
    outputs["resource/catalog/shattered_effects.json"] = json.dumps(catalog, indent=2) + '\n'
    failures = []
    for rel, content in outputs.items():
        path = ROOT / rel
        data = content.encode("utf-8")
        if args.check:
            if not path.exists() or path.read_bytes() != data:
                failures.append(rel)
        else:
            path.parent.mkdir(parents=True, exist_ok=True)
            if not path.exists() or path.read_bytes() != data:
                path.write_bytes(data)
    expected = {ROOT/p for p in outputs}
    actual = {p for folder in ["resource/effects", "resource/materials"] for p in (ROOT/folder).rglob("*") if p.suffix in [".tscn", ".tres"]}
    failures += [str(p.relative_to(ROOT)) for p in sorted(actual-expected)]
    if failures:
        raise ValueError("Effect resource drift:\n"+'\n'.join(failures))
    print(f"EFFECT RESOURCES {'CHECK PASS' if args.check else 'GENERATED'}: {len(effects)} effects, {len(materials)} materials")


if __name__ == "__main__":
    main()
