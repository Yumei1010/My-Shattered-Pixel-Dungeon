extends SceneTree


func _initialize() -> void:
	call_deferred("_capture")


func _capture() -> void:
	root.size = Vector2i(960, 1530)
	root.content_scale_size = Vector2i(960, 1530)
	var preview = load("res://scenes/ui/dev/effect_preview/effect_preview_page.tscn").instantiate()
	root.add_child(preview)
	await process_frame
	preview.set_process(false)
	for player in preview._effects:
		player.seek(0.3)
		player.set_process(false)
	for clock in preview._clocks:
		clock.autoplay = false
		clock.seek(0.3)
	await process_frame
	await RenderingServer.frame_post_draw
	var folder := ProjectSettings.globalize_path("res://artifacts/effects")
	if DirAccess.make_dir_recursive_absolute(folder) != OK:
		push_error("Cannot create effect capture directory.")
		quit(1)
		return
	var error := root.get_texture().get_image().save_png(folder.path_join("gallery.png"))
	if error != OK:
		push_error("Cannot write effect gallery capture.")
		quit(1)
		return
	print("EFFECT GALLERY CAPTURE PASS: " + folder.path_join("gallery.png"))
	preview.queue_free()
	await process_frame
	quit(0)
