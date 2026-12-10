extends SceneTree

const TITLE_SCENE_PATH = "res://scenes/ui/spd/title_page.tscn"


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var err := change_scene_to_file(TITLE_SCENE_PATH)
	if err != OK:
		_fail("Failed to load TitlePage: err=%d" % err)
		return

	var title_page := await _wait_for_scene_name("TitlePage")
	if title_page == null:
		return
	await _wait_frames(3)

	if not await _verify_title_page(title_page):
		return

	# 点击“进入地牢”切换到 HeroSelectPage
	var play_btn := _find_button(title_page, "PlayButton")
	if play_btn == null:
		return
	play_btn.emit_signal("pressed")

	var hero_page := await _wait_for_scene_name("HeroSelectPage")
	if hero_page == null:
		return
	await _wait_frames(5)

	if not await _verify_hero_select_and_start(hero_page):
		return

	# 等待 BeginRunInitializationCommand 被接收并切换到 DungeonPage
	var dungeon_page := await _wait_for_scene_name("DungeonPage", 300)
	if dungeon_page == null:
		return

	if not await _verify_live_dungeon_and_end_run(dungeon_page):
		return

	# 等待 EndRunCommand 完成后回到 TitlePage
	var returned_title := await _wait_for_scene_name("TitlePage", 300)
	if returned_title == null:
		return
	await _wait_frames(2)

	print("DESKTOP UI SMOKE PASS: TitlePage -> Settings -> HeroSelectPage -> BeginRun -> Live Sewer Floor (Move/Wait/Search/Backpack) -> EndRun -> TitlePage.")
	var exit_btn := _find_button(returned_title, "ExitButton")
	if exit_btn == null:
		return
	exit_btn.emit_signal("pressed")


func _verify_title_page(page: Node) -> bool:
	var required_buttons := [
		"PlayButton",
		"SupportButton",
		"RankingsButton",
		"JournalButton",
		"NewsButton",
		"SettingsButton",
		"ChangesButton",
		"AboutButton",
		"ExitButton",
		"FadeButton",
	]
	for btn_name in required_buttons:
		var btn := _find_button(page, btn_name)
		if btn == null:
			return false
		if not _check_in_bounds(btn, btn_name):
			return false

	if page.find_child("TitleBanner", true, false) == null:
		_fail("TitlePage missing TitleBanner.")
		return false
	if page.find_child("TitleGlowBanner", true, false) == null:
		_fail("TitlePage missing TitleGlowBanner.")
		return false
	if page.find_child("VersionLabel", true, false) == null:
		_fail("TitlePage missing VersionLabel.")
		return false

	# 打开并关闭设置模态窗
	var settings_btn := _find_button(page, "SettingsButton")
	settings_btn.emit_signal("pressed")
	await _wait_frames(2)
	var modal := page.find_child("SpdChromeWindow", true, false)
	if modal == null:
		_fail("Clicking SettingsButton did not open SpdChromeWindow.")
		return false
	var close_btn := _find_button(modal, "ModalCloseButton")
	if close_btn == null:
		return false
	close_btn.emit_signal("pressed")
	await _wait_frames(2)
	if page.find_child("SpdChromeWindow", true, false) != null:
		_fail("Settings modal did not close after pressing ModalCloseButton.")
		return false

	return true


func _verify_hero_select_and_start(page: Node) -> bool:
	var heroes := [
		"HeroBtn_warrior",
		"HeroBtn_mage",
		"HeroBtn_rogue",
		"HeroBtn_huntress",
		"HeroBtn_duelist",
		"HeroBtn_cleric",
	]
	for hero_btn_name in heroes:
		var btn := _find_button(page, hero_btn_name)
		if btn == null:
			return false
		if not _check_in_bounds(btn, hero_btn_name):
			return false

	var name_label := page.find_child("HeroNameLabel", true, false) as Label
	if name_label == null:
		_fail("HeroSelectPage missing HeroNameLabel.")
		return false

	_find_button(page, "HeroBtn_mage").emit_signal("pressed")
	await _wait_frames(1)
	if name_label.text != "法师":
		_fail("Expected HeroNameLabel '法师' after selecting mage, got '%s'." % name_label.text)
		return false

	_find_button(page, "HeroBtn_warrior").emit_signal("pressed")
	await _wait_frames(1)
	if name_label.text != "战士":
		_fail("Expected HeroNameLabel '战士' after selecting warrior, got '%s'." % name_label.text)
		return false

	_find_button(page, "HeroInfoButton").emit_signal("pressed")
	await _wait_frames(2)
	var info_modal := page.find_child("SpdChromeWindow", true, false)
	if info_modal == null:
		_fail("HeroInfoButton did not open hero info modal.")
		return false
	_find_button(info_modal, "ModalCloseButton").emit_signal("pressed")
	await _wait_frames(2)

	_find_button(page, "OptionsButton").emit_signal("pressed")
	await _wait_frames(2)
	var opt_modal := page.find_child("SpdChromeWindow", true, false)
	if opt_modal == null:
		_fail("OptionsButton did not open custom seed modal.")
		return false
	var seed_edit := opt_modal.find_child("CustomSeedEdit", true, false) as LineEdit
	if seed_edit == null:
		_fail("Custom seed modal missing CustomSeedEdit.")
		return false
	seed_edit.text = "20260401"
	_find_button(opt_modal, "ApplySeedButton").emit_signal("pressed")
	await _wait_frames(2)

	var seed_hint := page.find_child("SeedHintLabel", true, false) as Label
	if seed_hint == null or not seed_hint.text.contains("20260401"):
		_fail("SeedHintLabel did not update after applying custom seed.")
		return false

	var start_btn := _find_button(page, "StartButton")
	if start_btn == null:
		return false
	await _wait_frames(15)
	start_btn.emit_signal("pressed")
	return true


func _verify_live_dungeon_and_end_run(page: Node) -> bool:
	# 等待 EnterDungeonCommand 完成并投递真实 DungeonViewSnapshot
	var live_ready := false
	for _i in range(300):
		await process_frame
		if page.get("HasLiveDungeonSnapshot") == true:
			live_ready = true
			break
	if not live_ready:
		_fail("DungeonPage did not receive live DungeonSnapshotReadyEvent.")
		return false

	if int(page.get("LiveDepth")) != 1:
		_fail("Expected initial LiveDepth == 1, got %s." % str(page.get("LiveDepth")))
		return false
	if int(page.get("LiveVisibleTileCount")) <= 0:
		_fail("Expected initial ShadowCaster FOV visible tiles > 0.")
		return false

	var required_hud := [
		"DungeonCanvas",
		"StatusPane",
		"MenuPane",
		"GameLogPanel",
		"DesktopToolbar",
		"WaitToolButton",
		"SearchToolButton",
		"QuickSlotButton_1",
		"QuickSlotButton_2",
		"QuickSlotButton_3",
		"QuickSlotButton_6",
		"SwapToolButton",
		"BackpackToolButton",
		"PauseMenuButton",
	]
	for node_name in required_hud:
		var ctrl := page.find_child(node_name, true, false) as Control
		if ctrl == null:
			_fail("DungeonPage missing HUD control '%s'." % node_name)
			return false
		if not _check_in_bounds(ctrl, node_name):
			return false

	# 1. 点击“等待”并验证真实回合推进
	var turn0 := int(page.get("LiveTurnCount"))
	_find_button(page, "WaitToolButton").emit_signal("pressed")
	if not await _wait_for_turn_at_least(page, turn0 + 1):
		_fail("WaitToolButton did not advance real LiveTurnCount.")
		return false

	# 2. 点击“搜索”并验证回合推进与真实日志更新
	var turn1 := int(page.get("LiveTurnCount"))
	_find_button(page, "SearchToolButton").emit_signal("pressed")
	if not await _wait_for_turn_at_least(page, turn1 + 1):
		_fail("SearchToolButton did not advance real LiveTurnCount.")
		return false
	var log_label := page.find_child("GameLogLabel", true, false) as RichTextLabel
	if log_label == null or not log_label.text.contains("搜索"):
		_fail("GameLogLabel did not record real Search intent log.")
		return false

	# 3. 执行真实 1 格移动，验证英雄格点与回合推进
	var cell_before := int(page.get("LiveHeroCell"))
	var turn2 := int(page.get("LiveTurnCount"))
	var stepped := bool(page.call("TryStepTowardFirstOpenNeighbor"))
	if not stepped:
		_fail("Failed to find an open neighbor tile around hero entrance.")
		return false
	if not await _wait_for_turn_at_least(page, turn2 + 1):
		_fail("Hero step intent did not advance LiveTurnCount.")
		return false
	if int(page.get("LiveHeroCell")) == cell_before:
		_fail("Hero cell did not change after stepping onto open neighbor.")
		return false

	# 4. 满血点击水袋（应被业务系统干净拒绝并输出中文提示，不推进回合）
	var turn3 := int(page.get("LiveTurnCount"))
	_find_button(page, "QuickSlotButton_1").emit_signal("pressed")
	await _wait_frames(10)
	if int(page.get("LiveTurnCount")) != turn3:
		_fail("Rejected Waterskin use at full HP must not advance LiveTurnCount.")
		return false

	# 5. 打开并关闭真实背包模态窗
	_find_button(page, "BackpackToolButton").emit_signal("pressed")
	await _wait_frames(2)
	var bag_modal := page.find_child("SpdChromeWindow", true, false)
	if bag_modal == null:
		_fail("BackpackToolButton did not open backpack modal.")
		return false
	_find_button(bag_modal, "ModalCloseButton").emit_signal("pressed")
	await _wait_frames(2)

	# 6. 打开暂停菜单并通过真实 EndRunCommand 结束本局返回标题页
	_find_button(page, "PauseMenuButton").emit_signal("pressed")
	await _wait_frames(2)
	var end_btn := _find_button(page, "EndRunReturnButton")
	if end_btn == null:
		return false
	end_btn.emit_signal("pressed")
	return true


func _wait_for_turn_at_least(page: Node, target_turn: int, max_frames: int = 120) -> bool:
	for _i in range(max_frames):
		await process_frame
		if int(page.get("LiveTurnCount")) >= target_turn:
			return true
	return false


func _wait_for_scene_name(expected_name: String, max_frames: int = 120) -> Node:
	for _i in range(max_frames):
		await process_frame
		if current_scene != null and current_scene.name == expected_name:
			return current_scene
	_fail("Timed out waiting for scene '%s' (current=%s)." % [expected_name, str(current_scene)])
	return null


func _find_button(root_node: Node, btn_name: String) -> Button:
	var btn := root_node.find_child(btn_name, true, false) as Button
	if btn == null:
		_fail("Missing expected Button '%s' under '%s'." % [btn_name, root_node.name])
	return btn


func _check_in_bounds(ctrl: Control, label: String) -> bool:
	var rect := ctrl.get_global_rect()
	if rect.position.x < -1.0 or rect.position.y < -1.0 or rect.end.x > 961.0 or rect.end.y > 601.0:
		_fail("Control '%s' overflowed 960x600 desktop viewport: rect=%s" % [label, str(rect)])
		return false
	return true


func _wait_frames(count: int) -> void:
	for _i in range(count):
		await process_frame


func _fail(message: String) -> void:
	push_error(message)
	quit(1)
