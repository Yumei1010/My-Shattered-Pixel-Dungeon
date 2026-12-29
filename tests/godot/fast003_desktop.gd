extends "res://tests/godot/desktop_ui_smoke.gd"

# One process per segment. Only desktop.py creates the test directory.
const KEYS := {"1": KEY_KP_1, "2": KEY_S, "3": KEY_KP_3, "4": KEY_A, "6": KEY_D,
	"7": KEY_KP_7, "8": KEY_W, "9": KEY_KP_9}
var _folder: String
var _seed: String
var _step: int
var _restart := false


func _route_seed() -> String:
	return _seed


func _run() -> void:
	var args := OS.get_cmdline_user_args()
	_folder = OS.get_environment("FAST003_DIR")
	if args.size() != 3 or not _folder.is_absolute_path() or not FileAccess.file_exists(_folder.path_join(".fast003")):
		_fail("Use tools/verify/fast_003/desktop.py with an isolated output directory")
		return
	var route := args[0]
	var first := int(args[1])
	var last := int(args[2])
	_step = first - 1
	_seed = "51" if route == "ghost" else "11" if route == "return" else "138" if route == "fall" else "295"
	var saves := _folder.path_join("saves")
	OS.set_environment("SPD_SAVE_DIR", saves)
	if first == 1:
		if DirAccess.dir_exists_absolute(saves):
			_fail("Refusing to reuse a save directory")
			return
		preload("res://tests/godot/profile_fixture.gd").unlocked(saves, false, _seed != "138", _seed == "295")
	var page := await _enter(first != 1)
	if not page: return
	if first == 1 and not await _snapshot(page, "0"): return
	match route:
		"return":
			if first <= 5 and not await _short_route(page, "5F6Q5", first, mini(last, 5)): return
			if last > 5 and not await _verify_sewer_return(page): return
		"fall":
			if not await _short_route(page, "21221221412CP2" + "5".repeat(18), first, last): return
		"death":
			if not await _play_sewer_route(page, true, 1, GOO_CHARGE): return
			page = await _verify_sewer_defeat(page, saves)
			if not page: return
			if not _restart:
				_fail("Missing restart after defeat")
				return
		_:
			if not await _play_sewer_route(page, route != "ghost", first, last): return
	await _click_control(_find_button(page, "PauseMenuButton"))
	await _wait_frames(3)
	await _click_control(_find_button(page, "SaveAndReturnButton"))
	var title := await _wait_for_scene_name("TitlePage", 500)
	if not title: return
	if not await _wait_for_slot(title): return
	print("FAST003 DESKTOP PASS %s %d %d" % [route, first, last])
	_find_button(title, "ExitButton").pressed.emit()
	await create_timer(2).timeout
	_fail("Desktop did not exit")


func _wait_for_slot(title: Node) -> bool:
	# 标题要等玩家档案和全部槽位的异步查询完成。按真实时间限制磁盘等待。
	var deadline := Time.get_ticks_msec() + 15000
	while is_instance_valid(title) and title == current_scene and Time.get_ticks_msec() < deadline:
		if title.get("HasCachedSave"): return true
		await process_frame
	_fail("Title did not report the saved run within 15 seconds")
	return false


func _enter(resume: bool) -> Node:
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Title scene failed")
		return null
	var title := await _wait_for_scene_name("TitlePage", 300)
	if not title: return null
	await _wait_frames(5)
	if resume and not await _wait_for_slot(title): return null
	for button in (["PlayButton", "SavedRun_slot_1", "ContinueSavedRunButton"] if resume else ["PlayButton"]):
		_find_button(title, button).pressed.emit()
		await _wait_frames(5)
	if not resume:
		var select := await _wait_for_scene_name("HeroSelectPage", 300)
		if not select: return null
		await _wait_frames(5)
		if not await _verify_hero_select_and_start(select): return null
	var page := await _wait_for_scene_name("DungeonPage", 500)
	if not page: return null
	for frame in 400:
		if page.get("HasLiveDungeonSnapshot"):
			await _wait_frames(5)
			if not resume:
				await _click_control(_find_button(page.get_node("Interlevel"), "Continue"))
			await create_timer(.32).timeout
			if page.get_node("Interlevel").visible:
				_fail("Unexpected interlevel overlay")
				return null
			return page
		await process_frame
	_fail("Missing live dungeon")
	return null


func _snapshot(page: Node, label: String) -> bool:
	var path := _folder.path_join("saves/slot_1.json")
	for frame in 300:
		if FileAccess.file_exists(path):
			var doc = JSON.parse_string(FileAccess.get_file_as_string(path))
			if doc and doc.run.currentFloor.depth == page.get("LiveDepth") and doc.run.stateRevision == page.get("LiveHeaderRevision"):
				if DirAccess.copy_absolute(path, _folder.path_join(label + ".json")) == OK:
					return true
				break
		await process_frame
	_fail("Missing matching autosave at " + label)
	return false


# 死亡路线也按桌面动作表逐次点时钟，单独记录等待。保留 P4-04 原冒烟的小键盘覆盖。
func _sewer_key(keycode: int) -> void:
	if keycode == KEY_ESCAPE and current_scene.get("HasAutoWalkTarget"):
		# 方向键已发出首步。按目标出现的时点中断，慢帧下再等三帧可能已经自动换层。
		for down in [true, false]:
			var event := InputEventKey.new()
			event.keycode = KEY_ESCAPE
			event.pressed = down
			root.push_input(event)
		if current_scene.get("HasAutoWalkTarget"):
			_fail("Arrival action was not cancelled")
	elif keycode == KEY_KP_5:
		await _sewer_action(current_scene, "5", KEYS)
	else:
		await super._sewer_key(keycode)


func _sewer_action(page: Node, action: String, keys: Dictionary) -> void:
	if _step > GOO_CHARGE and action != "5" and OS.get_cmdline_user_args()[0] == "death":
		_restart = true
		_step = 0
		if not await _snapshot(page, "restart-0"): return
	_step += 1
	print("FAST003 INPUT %d %s" % [_step, action])
	var depth: int = page.get("LiveDepth")
	match action:
		"Q": await _sewer_key(KEY_2)
		"C": await _sewer_key(KEY_C)
		"P":
			await _click_control(_find_button(page, "Items3"))
			await _wait_frames(5)
			await _click_control(_find_button(page, "ActionUse"))
		_: await super._sewer_action(page, action, keys)
	if action == "E":
		for frame in 300:
			if page.get("LiveDepth") != depth: break
			await process_frame
		if page.get("LiveDepth") == depth:
			_fail("Stairs did not change floors")
			return
		await _snapshot(page, str(_step))


func _short_route(page: Node, keys: String, first: int, last: int) -> bool:
	for i in range(first, last + 1):
		var revision: int = page.get("LiveHeaderRevision")
		await _sewer_action(page, keys[i - 1], KEYS)
		await _wait_frames(12)
		for frame in 400:
			if not page.get("HasPendingIntentRequest") and not page.get("IsPresenting") and not page.get("HasAutoWalkTarget"):
				if (page.get("LiveHeaderRevision") == revision) == (keys[i - 1] == "Q"): break
			await process_frame
		var expected := revision + (0 if keys[i - 1] == "Q" else 1)
		if page.get("HasPendingIntentRequest") or page.get("IsPresenting") or page.get("HasAutoWalkTarget") or page.get("LiveHeaderRevision") != expected:
			_fail("Input did not settle at %d" % i)
			return false
	return true
