extends SceneTree

const CATALOG_PATH = "res://resource/catalog/upstream_slice.json"
const EXPECTED_COMMIT = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6"

const HERO_ANIMATIONS = [
	{"name": "idle", "fps": 1.0, "loop": true, "frames": [0, 0, 0, 1, 0, 0, 1, 1]},
	{"name": "run", "fps": 20.0, "loop": true, "frames": [2, 3, 4, 5, 6, 7]},
	{"name": "die", "fps": 20.0, "loop": false, "frames": [8, 9, 10, 11, 12, 11]},
	{"name": "attack", "fps": 15.0, "loop": false, "frames": [13, 14, 15, 0]},
	{"name": "zap", "fps": 15.0, "loop": false, "frames": [13, 14, 15, 0]},
	{"name": "operate", "fps": 8.0, "loop": false, "frames": [16, 17, 16, 17]},
	{"name": "fly", "fps": 1.0, "loop": true, "frames": [18]},
	{"name": "read", "fps": 20.0, "loop": false, "frames": [19, 20, 20, 20, 20, 20, 20, 20, 20, 19]},
]

const RAT_ANIMATIONS = [
	{"name": "idle", "fps": 2.0, "loop": true, "frames": [0, 0, 0, 1]},
	{"name": "run", "fps": 10.0, "loop": true, "frames": [6, 7, 8, 9, 10]},
	{"name": "attack", "fps": 15.0, "loop": false, "frames": [2, 3, 4, 5, 0]},
	{"name": "die", "fps": 10.0, "loop": false, "frames": [11, 12, 13, 14]},
]

const SPRITE_SPECS = {
	"animation.hero.warrior.tier_0": {
		"source_texture": "res://assets/upstream/shattered_pixel_dungeon/sprites/warrior.png",
		"tex_width": 256,
		"tex_height": 128,
		"usable_width": 252,
		"frame_width": 12,
		"frame_height": 15,
		"row_offset_y": 0,
		"animations": HERO_ANIMATIONS,
	},
	"animation.hero.warrior.tier_1": {
		"source_texture": "res://assets/upstream/shattered_pixel_dungeon/sprites/warrior.png",
		"tex_width": 256,
		"tex_height": 128,
		"usable_width": 252,
		"frame_width": 12,
		"frame_height": 15,
		"row_offset_y": 15,
		"animations": HERO_ANIMATIONS,
	},
	"animation.mob.rat": {
		"source_texture": "res://assets/upstream/shattered_pixel_dungeon/sprites/rat.png",
		"tex_width": 256,
		"tex_height": 64,
		"usable_width": 256,
		"frame_width": 16,
		"frame_height": 15,
		"row_offset_y": 0,
		"animations": RAT_ANIMATIONS,
	},
}


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	if not FileAccess.file_exists(CATALOG_PATH):
		_fail("Catalog file not found: %s" % CATALOG_PATH)
		return

	var raw_text := FileAccess.get_file_as_string(CATALOG_PATH)
	var parsed: Variant = JSON.parse_string(raw_text)
	if typeof(parsed) != TYPE_DICTIONARY:
		_fail("Catalog JSON did not parse to a Dictionary.")
		return

	var catalog: Dictionary = parsed
	if int(catalog.get("schema_version", -1)) != 1:
		_fail("Unexpected catalog schema_version.")
		return
	if str(catalog.get("source_commit", "")) != EXPECTED_COMMIT:
		_fail("Unexpected catalog source_commit.")
		return

	var entries: Array = catalog.get("entries", [])
	if entries.size() != 21:
		_fail("Expected 21 catalog entries, got %d." % entries.size())
		return

	var texture_count := 0
	var audio_count := 0
	var sprite_frames_count := 0

	for item in entries:
		if typeof(item) != TYPE_DICTIONARY:
			_fail("Catalog entry is not a Dictionary.")
			return
		var entry: Dictionary = item
		var id := str(entry.get("id", ""))
		var kind := str(entry.get("kind", ""))
		var resource_path := str(entry.get("resource_path", ""))

		var loaded: Resource = ResourceLoader.load(resource_path)
		if loaded == null:
			_fail("Failed to load resource for %s: %s" % [id, resource_path])
			return

		match kind:
			"texture":
				if not (loaded is Texture2D):
					_fail("Resource %s is not a Texture2D." % id)
					return
				var tex: Texture2D = loaded
				var size_info: Dictionary = entry.get("pixel_size", {})
				if tex.get_width() != int(size_info.get("width", -1)) or tex.get_height() != int(size_info.get("height", -1)):
					_fail("Loaded texture size mismatch for %s: got %dx%d." % [id, tex.get_width(), tex.get_height()])
					return
				texture_count += 1
			"audio":
				if not (loaded is AudioStream):
					_fail("Resource %s is not an AudioStream." % id)
					return
				audio_count += 1
			"sprite_frames":
				if not (loaded is SpriteFrames):
					_fail("Resource %s is not a SpriteFrames." % id)
					return
				if not SPRITE_SPECS.has(id):
					_fail("Unexpected sprite_frames entry id: %s" % id)
					return
				if not _verify_sprite_frames(id, loaded as SpriteFrames, SPRITE_SPECS[id]):
					return
				sprite_frames_count += 1
			_:
				_fail("Unsupported entry kind '%s' for %s." % [kind, id])
				return

	if texture_count != 10 or audio_count != 8 or sprite_frames_count != 3:
		_fail("Unexpected kind breakdown: texture=%d audio=%d sprite_frames=%d." % [texture_count, audio_count, sprite_frames_count])
		return

	print("SLICE PASS: loaded 10 textures, 8 audio streams, and 3 SpriteFrames resources with exact frame sequences.")
	quit(0)


func _verify_sprite_frames(id: String, sf: SpriteFrames, spec: Dictionary) -> bool:
	var expected_anims: Array = spec["animations"]
	var actual_names := sf.get_animation_names()
	if actual_names.size() != expected_anims.size():
		_fail("%s animation count mismatch: expected %d, got %d (%s)." % [id, expected_anims.size(), actual_names.size(), str(actual_names)])
		return false

	# 禁止残留 Godot 默认生成的空 "default" 动画。
	if sf.has_animation(&"default"):
		_fail("%s must not contain a default animation." % id)
		return false

	var fw: int = spec["frame_width"]
	var fh: int = spec["frame_height"]
	var row_y: int = spec["row_offset_y"]
	var tex_w: int = spec["tex_width"]
	var tex_h: int = spec["tex_height"]
	var usable_w: int = spec["usable_width"]
	var expected_source: String = spec["source_texture"]

	for anim_spec in expected_anims:
		var anim_name := StringName(anim_spec["name"])
		if not sf.has_animation(anim_name):
			_fail("%s missing required animation '%s'." % [id, anim_name])
			return false

		var actual_fps := sf.get_animation_speed(anim_name)
		if not is_equal_approx(actual_fps, float(anim_spec["fps"])):
			_fail("%s animation '%s' fps mismatch: expected %s, got %s." % [id, anim_name, str(anim_spec["fps"]), str(actual_fps)])
			return false

		var actual_loop := sf.get_animation_loop(anim_name)
		if actual_loop != bool(anim_spec["loop"]):
			_fail("%s animation '%s' loop mismatch: expected %s, got %s." % [id, anim_name, str(anim_spec["loop"]), str(actual_loop)])
			return false

		var expected_frames: Array = anim_spec["frames"]
		var actual_count := sf.get_frame_count(anim_name)
		if actual_count != expected_frames.size():
			_fail("%s animation '%s' frame count mismatch: expected %d, got %d." % [id, anim_name, expected_frames.size(), actual_count])
			return false

		for slot_index in range(expected_frames.size()):
			var duration := sf.get_frame_duration(anim_name, slot_index)
			if not is_equal_approx(duration, 1.0):
				_fail("%s animation '%s' slot %d duration mismatch: got %s." % [id, anim_name, slot_index, str(duration)])
				return false

			var frame_tex := sf.get_frame_texture(anim_name, slot_index)
			if not (frame_tex is AtlasTexture):
				_fail("%s animation '%s' slot %d is not an AtlasTexture." % [id, anim_name, slot_index])
				return false

			var atlas_tex: AtlasTexture = frame_tex
			if atlas_tex.atlas == null or atlas_tex.atlas.resource_path != expected_source:
				_fail("%s animation '%s' slot %d atlas mismatch." % [id, anim_name, slot_index])
				return false

			var frame_idx: int = expected_frames[slot_index]
			var expected_rect := Rect2(fw * frame_idx, row_y, fw, fh)
			if atlas_tex.region != expected_rect:
				_fail("%s animation '%s' slot %d region mismatch: expected %s, got %s." % [id, anim_name, slot_index, str(expected_rect), str(atlas_tex.region)])
				return false

			if atlas_tex.region.position.x < 0.0 or atlas_tex.region.position.y < 0.0 \
					or atlas_tex.region.end.x > float(usable_w) or atlas_tex.region.end.x > float(tex_w) \
					or atlas_tex.region.end.y > float(tex_h):
				_fail("%s animation '%s' slot %d region out of valid bounds: %s." % [id, anim_name, slot_index, str(atlas_tex.region)])
				return false

	return true


func _fail(message: String) -> void:
	push_error(message)
	quit(1)
