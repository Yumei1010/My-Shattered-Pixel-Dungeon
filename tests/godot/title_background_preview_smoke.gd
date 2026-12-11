extends SceneTree

const TITLE_SCENE = "res://scenes/ui/spd/title_page.tscn"
const CAPTURE_DIR = "res://artifacts/title-background-preview"

var _settings_clicks := 0


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	OS.set_environment("SPD_SAVE_DIR", ProjectSettings.globalize_path(CAPTURE_DIR + "/saves"))
	if change_scene_to_file(TITLE_SCENE) != OK:
		_fail("Failed to load TitlePage.")
		return
	await _frames(8)
	var page := current_scene
	var ui := page.get_node("UiLayer") as Control
	var fade := page.find_child("FadeButton", true, false) as Button
	var settings := page.find_child("SettingsButton", true, false) as Button
	var background := page.get_node("TitleBackground") as Control
	var moving_sprite: TextureRect
	for child in background.get_children():
		if child is TextureRect:
			moving_sprite = child
			break
	if not _check(fade != null and settings != null and moving_sprite != null, "Title preview controls or background are missing."):
		return
	settings.pressed.connect(func(): _settings_clicks += 1)
	if not _check(absf(fade.get_global_rect().get_center().x - ui.get_global_rect().get_center().x) < 1.0, "Fade button is not centered at the bottom."):
		return
	if not _check(absf(fade.get_global_rect().end.y - ui.get_global_rect().end.y) < 1.0, "Fade button is not anchored to the bottom."):
		return
	await _capture("visible")

	var background_y := moving_sprite.position.y
	# 降低此处动画时钟，避免首次图形驱动绘制的长帧跳过中间态。
	Engine.time_scale = 0.05
	await _click(fade.get_global_rect().get_center())
	await _frames(4)
	if not _check(ui.visible and ui.modulate.a > 0.0 and ui.modulate.a < 1.0, "Hide must fade over time instead of disappearing instantly."):
		return
	Engine.time_scale = 1.0
	await create_timer(0.6).timeout
	if not _check(not ui.visible and is_zero_approx(ui.modulate.a), "Title UI did not finish fading out."):
		return
	if not _check(background.visible and moving_sprite.position.y != background_y, "Parallax background stopped while title UI was hidden."):
		return
	await _capture("background-only")

	# 恢复在松开时开始，按住超过一个过渡周期也不能把点击交给设置按钮。
	var settings_position := settings.get_global_rect().get_center()
	_mouse_button(settings_position, true)
	await create_timer(0.65).timeout
	if not _check(not ui.visible, "Pointer down should not restore or activate the hidden menu."):
		return
	_mouse_button(settings_position, false)
	await create_timer(0.65).timeout
	if not _check(ui.visible and is_equal_approx(ui.modulate.a, 1.0), "Pointer release did not restore the title UI."):
		return
	if not _check(_settings_clicks == 0 and page.find_child("SpdChromeWindow", true, false) == null, "Restore click leaked through to the Settings button."):
		return
	await _capture("restored")

	await _click(settings_position)
	await _frames(3)
	var close := page.find_child("ModalCloseButton", true, false) as Button
	if not _check(_settings_clicks == 1 and close != null, "The next ordinary click must still open Settings."):
		return
	await _click(close.get_global_rect().get_center())
	await _frames(3)

	# 原进入 / 退出按钮区域与空白区域都可以恢复，不触发导航或退出。
	var positions := [
		(page.find_child("PlayButton", true, false) as Button).get_global_rect().get_center(),
		(page.find_child("ExitButton", true, false) as Button).get_global_rect().get_center(),
		Vector2(4, 300),
	]
	for position in positions:
		await _click(fade.get_global_rect().get_center())
		await create_timer(0.6).timeout
		await _click(position)
		await create_timer(0.6).timeout
		if not _check(current_scene == page and ui.visible and is_equal_approx(ui.modulate.a, 1.0), "Restore gesture navigated away or left title UI hidden."):
			return

	# 淡出期间反向恢复，应从当前 alpha 继续，而不是被旧 Tween 再次隐藏。
	await _click(fade.get_global_rect().get_center())
	await create_timer(0.1).timeout
	await _click(Vector2(4, 300))
	await create_timer(0.65).timeout
	if not _check(ui.visible and is_equal_approx(ui.modulate.a, 1.0), "Interrupted fade-out did not restore cleanly."):
		return

	await _click(fade.get_global_rect().get_center())
	await create_timer(0.6).timeout
	_mouse_button(Vector2(4, 300), true, MOUSE_BUTTON_WHEEL_DOWN)
	_mouse_button(Vector2(4, 300), false, MOUSE_BUTTON_WHEEL_DOWN)
	await _frames(3)
	if not _check(not ui.visible, "Scrolling must not restore title UI."):
		return
	await _click(Vector2(4, 300), MOUSE_BUTTON_RIGHT)
	await create_timer(0.6).timeout
	if not _check(ui.visible and is_equal_approx(ui.modulate.a, 1.0), "Right-click did not restore title UI."):
		return

	# 在过渡中离开，下一次进入从完整可见状态开始。
	await _click(fade.get_global_rect().get_center())
	if change_scene_to_file(TITLE_SCENE) != OK:
		_fail("Failed to reopen TitlePage during fade.")
		return
	await _frames(8)
	await create_timer(0.6).timeout
	var reopened_ui := current_scene.get_node("UiLayer") as Control
	if not _check(reopened_ui.visible and is_equal_approx(reopened_ui.modulate.a, 1.0), "Reopened title inherited a hidden UI or stale fade."):
		return
	current_scene.queue_free()
	current_scene = null
	await _frames(3)
	await create_timer(0.1).timeout
	print("TITLE BACKGROUND PREVIEW SMOKE PASS")
	quit(0)


func _click(position: Vector2, button: MouseButton = MOUSE_BUTTON_LEFT) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = position
	root.push_input(motion, true)
	_mouse_button(position, true, button)
	await process_frame
	_mouse_button(position, false, button)
	await process_frame


func _mouse_button(position: Vector2, pressed: bool, button: MouseButton = MOUSE_BUTTON_LEFT) -> void:
	var event := InputEventMouseButton.new()
	event.position = position
	event.button_index = button
	event.pressed = pressed
	root.push_input(event, true)


func _frames(count: int) -> void:
	for _i in count:
		await process_frame


func _capture(label: String) -> void:
	if not "--capture" in OS.get_cmdline_user_args():
		return
	if DisplayServer.get_name() == "headless":
		_fail("Capture requires a graphical rendering driver.")
		return
	await RenderingServer.frame_post_draw
	var error := DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(CAPTURE_DIR))
	if error != OK:
		_fail("Failed to create title preview capture directory.")
		return
	var image := root.get_texture().get_image()
	if image == null or image.is_empty() or image.save_png(CAPTURE_DIR.path_join(label + ".png")) != OK:
		_fail("Failed to capture title preview: " + label)


func _check(condition: bool, message: String) -> bool:
	if not condition:
		_fail(message)
	return condition


func _fail(message: String) -> void:
	Engine.time_scale = 1.0
	push_error(message)
	quit(1)
