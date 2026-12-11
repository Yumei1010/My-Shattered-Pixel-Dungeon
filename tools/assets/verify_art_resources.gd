extends SceneTree


func _initialize() -> void:
	call_deferred("_verify")


func _verify() -> void:
	var catalog = JSON.parse_string(FileAccess.get_file_as_string("res://resource/catalog/shattered_art.json"))
	if not catalog is Dictionary or catalog.get("schema_version") != 1:
		_fail("Invalid art catalog")
		return
	var tiles := 0
	var images := {}
	for image in catalog.images:
		var texture = load(image.resource_path)
		if not texture is Texture2D or texture.get_size() != Vector2(image.pixel_size[0], image.pixel_size[1]):
			_fail("Image load or size mismatch: " + image.resource_path)
			return
		images[image.resource_path] = texture
	for entry in catalog.entries:
		var resource = load(entry.resource_path)
		var texture: Texture2D = images[entry.source_texture]
		var valid := false
		match entry.kind:
			"atlas_texture":
				valid = resource is AtlasTexture and resource.atlas == texture and resource.region == _rect(entry.region)
			"style_box_texture":
				valid = resource is StyleBoxTexture and resource.texture == texture and resource.region_rect == _rect(entry.region)
				if valid:
					for side in range(4):
						if resource.get_texture_margin(side) != entry.margins[side] or resource.get_content_margin(side) != entry.margins[side]:
							valid = false
			"tile_set":
				valid = resource is TileSet and resource.get_source_count() == 1 and resource.tile_size == Vector2i(entry.tile_size[0], entry.tile_size[1])
				if valid:
					var source = resource.get_source(0)
					var columns := int(texture.get_width() / entry.tile_size[0])
					var rows := int(texture.get_height() / entry.tile_size[1])
					valid = source is TileSetAtlasSource and source.texture == texture and source.get_tiles_count() == columns * rows
					if valid:
						for index in range(columns * rows):
							var coords := Vector2i(index % columns, int(index / columns))
							if not source.has_tile(coords) or source.get_tile_data(coords, 0).get_custom_data("source_index") != index:
								valid = false
							var symbols: Array = entry.get("index_symbols", {}).get(str(index), [])
							if source.get_tile_data(coords, 0).get_custom_data("source_symbols") != "|".join(symbols):
								valid = false
							tiles += 1
			"sprite_frames":
				valid = _frames_match(resource, entry, texture)
		if not valid:
			_fail("Native art resource mismatch: " + entry.resource_path)
			return
	print("ART RESOURCES LOAD PASS: %d resources, %d images, %d tiles" % [catalog.entries.size(), images.size(), tiles])
	quit(0)


func _frames_match(resource: Resource, entry: Dictionary, texture: Texture2D) -> bool:
	if not resource is SpriteFrames or resource.get_animation_names().size() != entry.animations.size():
		return false
	var columns := int(texture.get_width() / entry.frame_size[0])
	for animation in entry.animations:
		if not resource.has_animation(animation.name) or resource.get_frame_count(animation.name) != animation.frames.size():
			return false
		if resource.get_animation_speed(animation.name) != animation.fps or resource.get_animation_loop(animation.name) != animation.loop:
			return false
		for slot in range(animation.frames.size()):
			var frame = resource.get_frame_texture(animation.name, slot)
			var index := int(animation.frames[slot])
			var expected := Rect2((index % columns) * entry.frame_size[0], int(index / columns) * entry.frame_size[1], entry.frame_size[0], entry.frame_size[1])
			if not frame is AtlasTexture or frame.atlas != texture or frame.region != expected or resource.get_frame_duration(animation.name, slot) != 1.0:
				return false
	return true


func _rect(values: Array) -> Rect2:
	return Rect2(values[0], values[1], values[2], values[3])


func _fail(message: String) -> void:
	push_error(message)
	quit(1)
