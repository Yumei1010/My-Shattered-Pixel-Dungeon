extends SceneTree

const TITLE_SCENE = "res://scenes/ui/spd/title_page.tscn"
const CAPTURE_DIR = "res://artifacts/title-background-preview"

var _settings_clicks := 0
var _last_mouse_position := Vector2.ZERO
var _original_mouse_position := Vector2i.ZERO


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var original_content_size := root.content_scale_size
	if DisplayServer.get_name() != "headless":
		_original_mouse_position = DisplayServer.mouse_get_position()
	if not _verify_editor_layout():
		return
	# 背景预览检查常规标题。空目录欢迎页由 p509_intro_smoke 单独覆盖。
	var folder := ProjectSettings.globalize_path(CAPTURE_DIR + "/saves")
	if not _check(DirAccess.make_dir_recursive_absolute(folder) == OK, "Cannot create title profile."): return
	OS.set_environment("SPD_SAVE_DIR", folder)
	var prefs := FileAccess.open(folder.path_join("desktop.json"), FileAccess.WRITE)
	if not _check(prefs != null, "Cannot set title preview scale."): return
	prefs.store_string(JSON.stringify({"Version":2, "Zoom":3}))
	prefs.close()
	if change_scene_to_file(TITLE_SCENE) != OK:
		_fail("Failed to load TitlePage.")
		return
	await _frames(8)
	var page := current_scene
	var ui := page.get_node("UiLayer") as Control
	var fade := page.find_child("FadeButton", true, false) as Button
	var settings := page.find_child("SettingsButton", true, false) as Button
	var background := page.get_node("TitleBackground") as Control
	if not _check(background.get_rect().is_equal_approx(Rect2(Vector2.ZERO, page.size)), "Title background must fill the initial viewport."):
		return
	var moving_sprite: TextureRect
	for child in background.get_children():
		if child is TextureRect and child.texture is AtlasTexture:
			moving_sprite = child
			break
	if not _check(fade != null and settings != null and moving_sprite != null, "Title preview controls or background are missing."):
		return
	settings.pressed.connect(func(): _settings_clicks += 1)
	var play := page.find_child("PlayButton", true, false) as Button
	var zoom := clampf(floorf(minf(root.get_visible_rect().size.x / 360, root.get_visible_rect().size.y / 200)), 1, 3)
	if not _check(page.find_child("SupportButton", true, false) == null, "Reference title has one full-width Play button."):
		return
	if not _check(absf(play.get_global_rect().size.x - 234.0 * zoom) < 1.0 and absf(play.get_global_rect().size.y - 20.0 * zoom) < 1.0, "Wrong play bounds %s at %sx" % [play.get_global_rect(), zoom]):
		return
	var ui_bounds: Rect2 = ui.get_global_transform() * Rect2(Vector2.ZERO, ui.size)
	if not _check(absf(fade.get_global_rect().get_center().x - ui_bounds.get_center().x) < 1.0, "Fade button is not centered at the bottom: button=%s ui=%s." % [str(fade.get_global_rect()), str(ui_bounds)]):
		return
	if not _check(absf(fade.get_global_rect().end.y - ui_bounds.end.y) < 1.0, "Fade button is not anchored to the bottom."):
		return
	await _capture("visible")

	var background_y := moving_sprite.position.y
	# 降低此处动画时钟，避免首次图形驱动绘制的长帧跳过中间态。
	Engine.time_scale = 0.05
	await _click(fade.get_global_rect().get_center())
	await _frames(4)
	if not _check(ui.visible and ui.modulate.a > 0.0 and ui.modulate.a < 1.0, "Hide must fade over time: visible=%s alpha=%f hovered=%s." % [str(ui.visible), ui.modulate.a, str(root.gui_get_hovered_control())]):
		return
	Engine.time_scale = 1.0
	await _after_title_fade(0.6)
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
	await _after_title_fade(0.65)
	if not _check(ui.visible and is_equal_approx(ui.modulate.a, 1.0), "Pointer release did not restore the title UI."):
		return
	if not _check(_settings_clicks == 0 and page.find_child("SpdChromeWindow", true, false) == null, "Restore click leaked through to the Settings button."):
		return
	await _capture("restored")

	await _click(settings_position)
	await _frames(3)
	var settings_window := page.find_child("SpdChromeWindow", true, false)
	if not _check(_settings_clicks == 1 and settings_window != null, "The next ordinary click must still open Settings: clicks=%d hovered=%s position=%s." % [_settings_clicks, str(root.gui_get_hovered_control()), str(settings_position)]):
		return
	await _click(Vector2(40, 60))
	await _frames(2)
	if not _check(page.find_child("SpdChromeWindow", true, false) == null, "Outside click did not close settings."):
		return
	await _frames(3)

	# 原进入 / 退出按钮区域与空白区域都可以恢复，不触发导航或退出。
	var positions := [
		(page.find_child("PlayButton", true, false) as Button).get_global_rect().get_center(),
		(page.find_child("ExitButton", true, false) as Button).get_global_rect().get_center(),
		Vector2(4, 300),
	]
	for position in positions:
		await _click(fade.get_global_rect().get_center())
		await _after_title_fade(0.6)
		if not _check(not ui.visible, "Fade click did not hide UI before restore at %s (hovered=%s)." % [str(position), str(root.gui_get_hovered_control())]):
			return
		await _click(position)
		await _after_title_fade(0.6)
		if not _check(current_scene == page and ui.visible and is_equal_approx(ui.modulate.a, 1.0), "Restore gesture failed at %s: visible=%s alpha=%f scene=%s." % [str(position), str(ui.visible), ui.modulate.a, str(current_scene)]):
			return

	# 淡出期间反向恢复，应从当前 alpha 继续，而不是被旧 Tween 再次隐藏。
	await _click(fade.get_global_rect().get_center())
	await create_timer(0.1).timeout
	_restore_mouse()
	await _click(Vector2(4, 300))
	await _after_title_fade(0.65)
	if not _check(ui.visible and is_equal_approx(ui.modulate.a, 1.0), "Interrupted fade-out did not restore cleanly."):
		return

	await _click(fade.get_global_rect().get_center())
	await _after_title_fade(0.6)
	_mouse_button(Vector2(4, 300), true, MOUSE_BUTTON_WHEEL_DOWN)
	_mouse_button(Vector2(4, 300), false, MOUSE_BUTTON_WHEEL_DOWN)
	await _frames(3)
	if not _check(not ui.visible, "Scrolling must not restore title UI."):
		return
	await _click(Vector2(4, 300), MOUSE_BUTTON_RIGHT)
	await _after_title_fade(0.6)
	if not _check(ui.visible and is_equal_approx(ui.modulate.a, 1.0), "Right-click did not restore title UI."):
		return

	if DisplayServer.get_name() != "headless":
		var original_window_size := root.size
		for window_size in [Vector2i(960, 600), Vector2i(1152, 720), original_window_size]:
			root.size = window_size
			await RenderingServer.frame_post_draw
			await _frames(4)
			var canvas_size := root.get_visible_rect().size
			if not _check(absf(play.get_global_rect().get_center().x - canvas_size.x / 2.0) < 1.0, "Play button lost centering after resize."):
				return
			if not _check(absf(fade.get_global_rect().get_center().x - canvas_size.x / 2.0) < 1.0 and absf(fade.get_global_rect().end.y - canvas_size.y) < 1.0, "Fade button lost its bottom-center position after resize."):
				return
			if not _check(background.size.is_equal_approx(canvas_size), "Title background did not fill the resized viewport."):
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
	var reopened := current_scene.get_node("TitleBackground") as Control
	# 这一对渐变由背景场景持有，缩放只更新尺寸。每轮重建的图集帧仍须回收。
	var shared := _shade_refs(reopened)
	for i in 3:
		var previous := _layout_refs(reopened)
		reopened.offset_right += 1
		if not await _check_release(previous, "resize %d" % i): return
		if not _check(_same_shade(reopened, shared), "Title scene gradient replaced during resize %d" % i): return
	var last := _layout_refs(reopened)
	last.append_array(shared)
	current_scene.queue_free()
	current_scene = null
	if not await _check_release(last, "exit"): return
	if not _check(root.content_scale_size == original_content_size, "TitlePage did not restore the next page's viewport scaling."):
		return
	await create_timer(0.1).timeout
	print("TITLE BACKGROUND PREVIEW SMOKE PASS")
	quit(0)


func _shade_refs(background: Control) -> Array[WeakRef]:
	var shade := background.get_node("ArchDarkness").texture as GradientTexture2D
	return [weakref(shade), weakref(shade.gradient)]


func _same_shade(background: Control, refs: Array[WeakRef]) -> bool:
	var shade := background.get_node("ArchDarkness").texture as GradientTexture2D
	return shade != null and shade == refs[0].get_ref() and shade.gradient != null and shade.gradient == refs[1].get_ref()


# 只保存弱引用。QueueFree 当帧子节点仍可持有纹理，到第三个 process_frame 再判定。
func _layout_refs(background: Control) -> Array[WeakRef]:
	var refs: Array[WeakRef] = []
	for child in background.get_children():
		if child is TextureRect and child.texture is AtlasTexture:
			refs.append(weakref(child.texture))
	return refs


func _check_release(refs: Array[WeakRef], stage: String) -> bool:
	var live := func(ref: WeakRef) -> bool: return ref.get_ref() != null
	var queued := refs.filter(live).size()
	await _frames(3)
	var retained := refs.filter(live).size()
	print("Title layout ", stage, " queued=", queued, " frame+3=", retained)
	return _check(refs.size() > 2 and retained == 0, "Private title resources retained after " + stage)


func _click(position: Vector2, button: MouseButton = MOUSE_BUTTON_LEFT) -> void:
	if DisplayServer.get_name() != "headless":
		root.grab_focus()
		Input.warp_mouse(position)
		await process_frame
	var motion := InputEventMouseMotion.new()
	motion.position = position
	motion.global_position = position
	motion.relative = position - _last_mouse_position
	_last_mouse_position = position
	_dispatch_input(motion)
	_mouse_button(position, true, button)
	await process_frame
	_mouse_button(position, false, button)
	await process_frame


func _mouse_button(position: Vector2, pressed: bool, button: MouseButton = MOUSE_BUTTON_LEFT) -> void:
	var event := InputEventMouseButton.new()
	event.position = position
	event.global_position = position
	event.button_index = button
	event.pressed = pressed
	if pressed:
		if button == MOUSE_BUTTON_LEFT:
			event.button_mask = MOUSE_BUTTON_MASK_LEFT
		elif button == MOUSE_BUTTON_RIGHT:
			event.button_mask = MOUSE_BUTTON_MASK_RIGHT
	_dispatch_input(event)


func _dispatch_input(event: InputEvent) -> void:
	if DisplayServer.get_name() == "headless":
		root.push_input(event, true)
	else:
		Input.parse_input_event(event)


func _restore_mouse() -> void:
	if DisplayServer.get_name() != "headless":
		DisplayServer.warp_mouse(_original_mouse_position)


func _after_title_fade(seconds: float) -> void:
	await create_timer(seconds).timeout
	# 同一帧内 SceneTreeTimer 先于 Tween 回调，等淡入淡出更新透明度和可见性。
	await process_frame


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


func _verify_editor_layout() -> bool:
	# Check the serialized layout before any _Ready callback can build or repair it.
	var page := (load(TITLE_SCENE) as PackedScene).instantiate()
	# 仅指定子场景根锚点时，父场景重新打包可能写回左上角预设。
	var backdrop := page.get_node_or_null("TitleBackground") as Control
	if backdrop == null or backdrop.anchors_preset != Control.PRESET_FULL_RECT:
		page.free()
		return _check(false, "Title page must preserve the background full-rect preset on export.")
	var menu := page.get_node_or_null("UiLayer") as Control
	var valid := menu != null and not menu.scene_file_path.is_empty()
	if valid:
		for action in ["Play", "Rankings", "Journal", "News", "Settings", "Changes", "About"]:
			var button := menu.get_node_or_null("%" + action + "Button") as Button
			if button == null or button.scene_file_path.is_empty() or button.theme == null:
				valid = false
				break
			var caption := button.get_node_or_null("%Caption") as Label
			if caption == null or caption.text.is_empty():
				valid = false
				break
	page.free()
	return _check(valid, "Title menu and labeled buttons must be editable before entering the tree.")


func _check(condition: bool, message: String) -> bool:
	if not condition:
		_fail(message)
	return condition


func _fail(message: String) -> void:
	Engine.time_scale = 1.0
	_restore_mouse()
	push_error(message)
	quit(1)
