extends SceneTree


class Probe extends "res://tests/godot/p507_phone.gd":
	var kib := 125952

	func _pss_kib() -> int:
		return kib


func _initialize() -> void:
	_run.call_deferred()


func _switch(page: String) -> Control:
	var node := Control.new()
	node.name = page
	node.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var packed := PackedScene.new()
	var status := packed.pack(node)
	node.free()
	assert(status == OK)
	var changed := change_scene_to_packed(packed)
	assert(changed == OK)
	await scene_changed
	await process_frame
	return current_scene as Control


func _run() -> void:
	root.content_scale_size = Vector2i.ZERO
	root.size = Vector2i(2400, 1080)
	var probe := Probe.new()
	root.add_child(probe)
	var page := await _switch("TitlePage")
	var line := page.get_node("PhoneCheck") as Label
	var initial := page.get_instance_id()
	var first := probe._first_title_ms
	assert(line.mouse_filter == Control.MOUSE_FILTER_IGNORE)
	assert(first >= 0 and line.text.contains("Title #1"))
	await create_timer(2.2).timeout
	assert(line.text.ends_with("PSS 123 / 123 MiB"))
	for dimensions in [Vector2i(2400, 1080), Vector2i(960, 600), Vector2i(1280, 720)]:
		root.size = dimensions
		await process_frame
		await process_frame
		assert(line.size.x <= page.size.x and line.position.y + line.size.y < page.size.y * 0.1)
		assert(probe._visits == 1)
	page = await _switch("DungeonPage")
	assert(not page.has_node("PhoneCheck"))
	page = await _switch("TitlePage")
	line = page.get_node("PhoneCheck") as Label
	probe._sample(initial)
	assert(line.text.contains("...") and probe._first_title_ms == first)
	probe.kib = 157696
	probe._sample(page.get_instance_id())
	assert(line.text.contains("Title #2") and line.text.ends_with("PSS 123 / 154 MiB"))
	probe.kib = -1
	probe._sample(page.get_instance_id())
	assert(line.text.ends_with("PSS 123 / n/a MiB"))
	print("P507 PHONE PASS: layout, input, scene lifetime and memory samples")
	quit(0)
