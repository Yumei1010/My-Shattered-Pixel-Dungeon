extends SceneTree

const CATALOG = "res://resource/catalog/shattered_actors.json"


func _initialize() -> void:
	call_deferred("_verify")


func _verify() -> void:
	var catalog = JSON.parse_string(FileAccess.get_file_as_string(CATALOG))
	if not catalog is Dictionary or catalog.get("schema_version") != 1:
		_fail("Invalid actor catalog")
		return
	var slots := 0
	var animations := 0
	for entry in catalog.entries:
		var frames = load(entry.resource_path)
		if not frames is SpriteFrames:
			_fail("Cannot load SpriteFrames: " + entry.resource_path)
			return
		if frames.get_animation_names().size() != entry.animations.size():
			_fail("Animation count mismatch: " + entry.resource_path)
			return
		for animation in entry.animations:
			var name: StringName = animation.name
			var context: String = entry.resource_path + ":" + name
			if not frames.has_animation(name):
				_fail("Missing animation: " + context)
				return
			if frames.get_animation_speed(name) != animation.fps or frames.get_animation_loop(name) != animation.loop:
				_fail("Animation timing mismatch: " + context)
				return
			if frames.get_frame_count(name) != animation.frames.size():
				_fail("Frame slot count mismatch: " + context)
				return
			for slot in range(animation.frames.size()):
				var texture = frames.get_frame_texture(name, slot)
				if not texture is AtlasTexture or texture.atlas == null:
					_fail("Invalid atlas: " + context)
					return
				if texture.atlas.resource_path != entry.source_texture or frames.get_frame_duration(name, slot) != 1.0:
					_fail("Texture or duration mismatch: " + context)
					return
				var index := int(animation.frames[slot])
				var expected: Rect2
				if entry.has("regions"):
					var r = entry.regions[index]
					expected = Rect2(r[0], r[1], r[2], r[3])
				else:
					var w := int(entry.frame_size[0])
					var h := int(entry.frame_size[1])
					var columns := int(texture.atlas.get_width() / w)
					expected = Rect2((index % columns) * w, int(index / columns) * h + entry.row_offset_y, w, h)
				if texture.region != expected or not Rect2(Vector2.ZERO, texture.atlas.get_size()).encloses(expected):
					_fail("Frame region mismatch: " + context + " slot " + str(slot))
					return
				slots += 1
			animations += 1
	print("ACTOR FRAMES LOAD PASS: %d resources, %d animations, %d slots" % [catalog.entries.size(), animations, slots])
	quit(0)


func _fail(message: String) -> void:
	push_error(message)
	quit(1)
