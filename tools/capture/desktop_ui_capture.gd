extends SceneTree

const TITLE_SCENE_PATH = "res://scenes/ui/spd/title_page.tscn"
const DEFAULT_OUTPUT_DIR = "artifacts/desktop-ui"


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

	var capture_save_dir := ProjectSettings.globalize_path("res://artifacts/capture-saves")
	_clear_directory(capture_save_dir)
	OS.set_environment("SPD_SAVE_DIR", capture_save_dir)

	# 1. 截取 TitlePage
	var err := change_scene_to_file(TITLE_SCENE_PATH)
	if err != OK:
		_fail("Failed to load TitlePage: err=%d" % err)
		return
	var title_page := await _wait_for_scene_name("TitlePage")
	if title_page == null:
		return
	await _wait_rendered_frames(12)
	if not _capture(abs_dir, output_dir, "title.png"):
		return

	# 2. 截取 Settings 模态弹窗
	var settings_btn := title_page.find_child("SettingsButton", true, false) as Button
	settings_btn.emit_signal("pressed")
	await _wait_rendered_frames(4)
	if not _capture(abs_dir, output_dir, "settings.png"):
		return
	var escape := InputEventKey.new()
	escape.keycode = KEY_ESCAPE
	escape.pressed = true
	root.push_input(escape)
	await _wait_rendered_frames(2)

	# 3. 切换到 HeroSelectPage 并设置固定确定种子后截取
	var play_btn := title_page.find_child("PlayButton", true, false) as Button
	play_btn.emit_signal("pressed")
	var hero_page := await _wait_for_scene_name("HeroSelectPage")
	if hero_page == null:
		return
	(hero_page.find_child("HeroBtn_warrior", true, false) as Button).emit_signal("pressed")
	await _wait_rendered_frames(15)
	if not _capture(abs_dir, output_dir, "hero_select.png"):
		return

	# 设置固定种子以便复现实景地图
	(hero_page.find_child("OptionsButton", true, false) as Button).emit_signal("pressed")
	await _wait_rendered_frames(2)
	(hero_page.find_child("SeedOption", true, false) as Button).emit_signal("pressed")
	await _wait_rendered_frames(2)
	var seed_edit := hero_page.find_child("CustomSeedEdit", true, false) as LineEdit
	seed_edit.text = "20260401"
	(hero_page.find_child("ApplySeedButton", true, false) as Button).emit_signal("pressed")
	await _wait_rendered_frames(2)

	# 4. 点击开始，走真实 BeginRun + EnterDungeon 进入实景下水道第 1 层并截取
	var start_btn := hero_page.find_child("StartButton", true, false) as Button
	start_btn.emit_signal("pressed")
	var dungeon_page := await _wait_for_scene_name("DungeonPage", 300)
	if dungeon_page == null:
		return
	for _i in range(300):
		await process_frame
		if dungeon_page.get("HasLiveDungeonSnapshot") == true:
			break
	await _wait_rendered_frames(12)
	if not _capture(abs_dir, output_dir, "interlevel.png"):
		return
	(dungeon_page.find_child("Continue", true, false) as Button).emit_signal("pressed")
	await create_timer(.35).timeout
	if not _capture(abs_dir, output_dir, "dungeon_hud.png"):
		return

	# 5. 移动两步 + 搜索后截取探索后的实景与迷雾/日志变化
	dungeon_page.call("TryStepTowardFirstOpenNeighbor")
	await _wait_rendered_frames(10)
	(dungeon_page.find_child("SearchToolButton", true, false) as Button).emit_signal("pressed")
	await _wait_rendered_frames(10)
	if not _capture(abs_dir, output_dir, "dungeon_explored.png"):
		return

	# 5b. 切换种子袋与折叠背包
	(dungeon_page.find_child("SeedPouch", true, false) as Button).emit_signal("pressed")
	await _wait_rendered_frames(4)
	if not _capture(abs_dir, output_dir, "backpack.png"):
		return
	(dungeon_page.find_child("BackpackToolButton", true, false) as Button).emit_signal("pressed")
	await _wait_rendered_frames(2)

	# 5c. 进入远程投掷武器瞄准模式并截图
	(dungeon_page.find_child("QuickSlotButton_7", true, false) as Button).emit_signal("pressed")
	await _wait_rendered_frames(4)
	if not _capture(abs_dir, output_dir, "aim_mode.png"):
		return
	(dungeon_page.find_child("QuickSlotButton_7", true, false) as Button).emit_signal("pressed")
	await _wait_rendered_frames(2)

	# 6. 保存并返回标题页，打开“继续冒险”槽位弹窗并截图，再清理测试存档后退出
	var pause_btn := dungeon_page.find_child("PauseMenuButton", true, false) as Button
	pause_btn.emit_signal("pressed")
	await _wait_rendered_frames(3)
	var save_ret_btn := dungeon_page.find_child("SaveAndReturnButton", true, false) as Button
	save_ret_btn.emit_signal("pressed")
	var returned := await _wait_for_scene_name("TitlePage", 300)
	if returned == null:
		return
	for _i in range(180):
		await process_frame
		if returned.get("HasCachedSave") == true:
			break
	await _wait_rendered_frames(4)
	(returned.find_child("PlayButton", true, false) as Button).emit_signal("pressed")
	await _wait_rendered_frames(4)
	if not _capture(abs_dir, output_dir, "continue_slot.png"):
		return
	(returned.find_child("BackButton", true, false) as Button).emit_signal("pressed")
	await _wait_rendered_frames(2)

	_clear_directory(capture_save_dir)
	print("DESKTOP UI CAPTURE PASS: saved title.png, settings.png, hero_select.png, interlevel.png, dungeon_hud.png, dungeon_explored.png, backpack.png, aim_mode.png, continue_slot.png.")
	quit(0)


func _capture(abs_dir: String, rel_dir: String, file_name: String) -> bool:
	var image := root.get_texture().get_image()
	if image == null or image.is_empty():
		_fail("Captured viewport image was empty for %s." % file_name)
		return false
	var out_path := abs_dir.path_join(file_name)
	var save_err := image.save_png(out_path)
	if save_err != OK:
		_fail("Failed to save screenshot '%s' (err=%d)." % [out_path, save_err])
		return false
	print("CAPTURED: %s (%dx%d)" % [rel_dir.path_join(file_name), image.get_width(), image.get_height()])
	return true


func _wait_for_scene_name(expected_name: String, max_frames: int = 120) -> Node:
	for _i in range(max_frames):
		await process_frame
		if current_scene != null and current_scene.name == expected_name:
			return current_scene
	_fail("Timed out waiting for scene '%s' (current=%s)." % [expected_name, str(current_scene)])
	return null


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


func _clear_directory(abs_dir: String) -> void:
	if not DirAccess.dir_exists_absolute(abs_dir):
		return
	var dir := DirAccess.open(abs_dir)
	if dir == null:
		return
	dir.list_dir_begin()
	var name := dir.get_next()
	while name != "":
		if not dir.current_is_dir():
			dir.remove(name)
		name = dir.get_next()
	dir.list_dir_end()


func _fail(message: String) -> void:
	push_error(message)
	quit(1)
