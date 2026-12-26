extends "res://tests/godot/seed_actions_smoke.gd"

var config: String
var folder: String


func _run() -> void:
	folder = OS.get_environment("SPD_SAVE_DIR")
	config = folder.path_join("desktop.json")
	if folder.is_empty() or not FileAccess.file_exists(config) or not FileAccess.file_exists(folder.path_join("slot_1.json")):
		_fail("An isolated desktop fixture and slot are required.")
		return
	change_scene_to_file(TITLE_SCENE_PATH)
	if not await _wait_for_scene_name("TitlePage", 300): return
	await _wait_frames(25)
	if "--reload" not in OS.get_cmdline_user_args():
		if not await _edit(): return
	var after: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(config))
	if int(after.Bindings.inventory[0]) != KEY_G or int(after.Bindings.inventory[1]) != KEY_I or int(after.Bindings.hero_info[0]) != KEY_H:
		_fail("Incorrect bindings on disk.")
		return
	var page := await _continue_seed_slot()
	if not page: return
	var turn := page.get("LiveTurnCount") as int
	var pack := _button("BackpackToolButton")
	var hover := InputEventMouseMotion.new()
	hover.position = pack.get_global_rect().get_center()
	hover.global_position = hover.position
	hover.relative = hover.position - root.get_mouse_position()
	root.warp_mouse(hover.position)
	await _wait_frames(5)
	root.push_input(hover, true)
	await create_timer(.65).timeout
	var hint := page.find_child("ItemHint", true, false) as Control
	if not hint.is_visible_in_tree() or not hint.get_node("Caption").text.contains("(G)"):
		await _capture_binding("missing-tip")
		_fail("Tooltip did not follow the active key. Cursor=%s Target=%s Caption=%s Visible=%s" % [root.get_mouse_position(), pack.get_global_rect(), hint.get_node("Caption").text, hint.is_visible_in_tree()])
		return
	await _capture_binding("tip")
	var inventory := page.find_child("InventoryPane", true, false) as Control
	for code in [KEY_G, KEY_F, KEY_I]:
		await _key_and_settle(code)
		if inventory.visible != (code == KEY_I) or hint.is_visible_in_tree():
			_fail("Stale key, tooltip, or wrong inventory visibility after " + str(code))
			return
	await _key_and_settle(KEY_H)
	if not _visible("HeroMenuLayer"):
		_fail("Cancelled reassignment changed hero shortcut")
		return
	await _key_and_settle(KEY_H)
	if _visible("HeroMenuLayer") or page.get("LiveTurnCount") != turn:
		_fail("Rebinding or windows consumed a turn")
		return
	await _close_dungeon_sample("P509 PASS bindings " + ("reload" if "--reload" in OS.get_cmdline_user_args() else "edit"))


func _edit() -> bool:
	var original := FileAccess.get_file_as_string(config)
	for id in ["SettingsButton", "Tab2", "KeyBindings", "Bind_inventory_0"]:
		if not await _tap(id): return false
	await _key_and_settle(KEY_F)
	if not _button("ConfirmBinding").disabled:
		_fail("Repeated binding was accepted")
		return false
	await _capture_binding("same")
	await _key_and_settle(KEY_H)
	if _button("ConfirmBinding").disabled or not _visible("BindingWarning"):
		_fail("Conflict not shown")
		return false
	await _capture_binding("conflict")
	if not await _tap("ConfirmBinding"): return false
	if not _label("Bind_inventory_0").contains("H") or _label("Bind_hero_info_0").contains("H"):
		_fail("Conflict did not remove the prior binding")
		return false
	if not await _tap("CancelBindings"): return false
	if FileAccess.get_file_as_string(config) != original:
		_fail("Outer cancel modified preferences")
		return false
	if not await _tap("KeyBindings") or not _label("Bind_inventory_0").contains("F"):
		_fail("Cancelled draft escaped")
		return false
	for id in ["Bind_inventory_0", "Unbind", "ConfirmBinding"]:
		if not await _tap(id): return false
	if not _label("Bind_inventory_0").contains("I"):
		_fail("Unbind did not promote the fallback")
		return false
	if not await _tap("DefaultBindings") or not await _tap("Bind_inventory_0"): return false
	await _key_and_settle(KEY_G)
	if not await _tap("ConfirmBinding") or not await _tap("SaveBindings"): return false
	await _key_and_settle(KEY_ESCAPE)
	return true


func _tap(id: String) -> bool:
	var button := _button(id)
	if not button or button.disabled or not button.is_visible_in_tree():
		_fail("Missing or disabled " + id)
		return false
	var parent := button.get_parent()
	while parent and not parent is ScrollContainer: parent = parent.get_parent()
	if parent: parent.ensure_control_visible(button)
	await _wait_frames(3)
	await _click_control(button)
	await _wait_frames(6)
	return true


func _key_and_settle(code: int) -> void:
	await _sewer_key(code)
	await _wait_frames(8)


func _visible(id: String) -> bool:
	var node := current_scene.find_child(id, true, false) as Control
	return node != null and node.is_visible_in_tree()


func _button(id: String) -> Button:
	return current_scene.find_child(id, true, false) as Button


func _label(id: String) -> String:
	return _button(id).get_child(0).text


func _capture_binding(id: String) -> void:
	if DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	if root.get_texture().get_image().save_png(folder.path_join(id + ".png")) != OK:
		_fail("Unable to capture " + id)
