extends SceneTree

const PAGE = preload("res://scenes/ui/dev/asset_preview/asset_preview_page.tscn")
const DEFAULT_OUTPUT_DIR = "artifacts/a-002"


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	if DisplayServer.get_name() == "headless":
		_fail("Screenshot capture requires a real rendering driver, not --headless.")
		return

	var output_dir := _parse_output_dir()
	var abs_dir := ProjectSettings.globalize_path("res://" + output_dir)
	var mk_err := DirAccess.make_dir_recursive_absolute(abs_dir)
	if mk_err != OK:
		_fail("Failed to create screenshot output directory: %s (err=%d)" % [abs_dir, mk_err])
		return

	var page = PAGE.instantiate()
	root.add_child(page)
	await _wait_rendered_frames(3)

	var captures := [
		{"button": "ActorBtn_animation_hero_warrior_tier_0", "file": "warrior_tier_0.png"},
		{"button": "ActorBtn_animation_hero_warrior_tier_1", "file": "warrior_tier_1.png"},
		{"button": "ActorBtn_animation_mob_rat", "file": "rat.png"},
	]

	for item in captures:
		var actor_btn: Button = page.get_node("%ActorButtonsContainer").get_node_or_null(item["button"])
		if actor_btn == null:
			_fail("Missing actor button for screenshot capture: %s" % item["button"])
			return
		actor_btn.emit_signal("pressed")
		page.get_node("%Scale4xButton").emit_signal("pressed")
		await _wait_rendered_frames(1)

		var sprite: AnimatedSprite2D = page.get_node("%ActorSprite")
		if sprite.is_playing():
			page.get_node("%PlayPauseButton").emit_signal("pressed")
		sprite.frame = 0
		await _wait_rendered_frames(2)

		var image := root.get_texture().get_image()
		if image == null or image.is_empty():
			_fail("Captured viewport image was empty for %s." % item["file"])
			return
		var out_path := abs_dir.path_join(item["file"])
		var save_err := image.save_png(out_path)
		if save_err != OK:
			_fail("Failed to save screenshot '%s' (err=%d)." % [out_path, save_err])
			return
		print("CAPTURED: %s (%dx%d)" % [output_dir.path_join(item["file"]), image.get_width(), image.get_height()])

	# 额外截取一张完整图集模式（tiles_sewers.png），验证整图预览与已映射角色动画区分清晰。
	page.get_node("%ModeAtlasButton").emit_signal("pressed")
	await _wait_rendered_frames(1)
	var sewers_btn: Button = page.get_node("%AtlasButtonsContainer").get_node_or_null("AtlasBtn_texture_environment_sewers")
	if sewers_btn != null:
		sewers_btn.emit_signal("pressed")
		page.get_node("%AtlasScale1xButton").emit_signal("pressed")
		await _wait_rendered_frames(2)
		var atlas_image := root.get_texture().get_image()
		var atlas_out := abs_dir.path_join("atlas_sewers_registered.png")
		var atlas_err := atlas_image.save_png(atlas_out)
		if atlas_err != OK:
			_fail("Failed to save atlas screenshot (err=%d)." % atlas_err)
			return
		print("CAPTURED: %s (%dx%d)" % [output_dir.path_join("atlas_sewers_registered.png"), atlas_image.get_width(), atlas_image.get_height()])

	print("CAPTURE PASS: saved warrior_tier_0, warrior_tier_1, rat, and atlas_sewers_registered screenshots.")
	page.get_node("%QuitButton").emit_signal("pressed")


func _parse_output_dir() -> String:
	var args := OS.get_cmdline_user_args()
	for i in range(args.size()):
		if args[i] == "--output-dir" and i + 1 < args.size():
			return args[i + 1]
	return DEFAULT_OUTPUT_DIR


func _wait_rendered_frames(count: int) -> void:
	for _i in range(count):
		await process_frame
		await RenderingServer.frame_post_draw


func _fail(message: String) -> void:
	push_error(message)
	quit(1)
