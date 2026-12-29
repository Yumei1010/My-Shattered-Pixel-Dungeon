extends SceneTree

# 战士 295 的桌面路线在第二次蓄力的首拍保存，次拍后可分支等待或撤离。
const GOO_CHARGE := 274
const GOO_CHARGE_HP := 78
const GOO_EXIT := 364
const GHOST_QUEST := 68
const GHOST_KILL := 93
const GHOST_REWARD := 121
const TITLE_SCENE_PATH = "res://scenes/ui/spd/title_page.tscn"


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	# 隔离测试存档目录，绝不污染玩家本机正式存档。
	var smoke_save_dir := ProjectSettings.globalize_path("res://artifacts/smoke-saves")
	_clear_directory(smoke_save_dir)
	OS.set_environment("SPD_SAVE_DIR", smoke_save_dir)
	# 历史返层、幽灵和首领表走二层入口普通门。未持有搜索页的路线单验。
	var route := false
	for flag in ["--sewer-return", "--sewer-ghost", "--sewer-goo", "--sewer-death"]:
		if flag in OS.get_cmdline_user_args():
			route = true
	preload("res://tests/godot/profile_fixture.gd").unlocked(smoke_save_dir, false, route, _route_seed() == "295")
	if "--pixel-font" in OS.get_cmdline_user_args():
		var prefs := FileAccess.open(smoke_save_dir.path_join("desktop.json"), FileAccess.WRITE)
		if not prefs:
			_fail("Cannot prepare isolated font settings")
			return
		prefs.store_string(JSON.stringify({"SystemFont": false}))
		prefs.close()

	var err := change_scene_to_file(TITLE_SCENE_PATH)
	if err != OK:
		_fail("Failed to load TitlePage: err=%d" % err)
		return

	var title_page := await _wait_for_scene_name("TitlePage")
	if title_page == null:
		return
	await _wait_frames(5)

	if not await _verify_title_page(title_page):
		return

	# 点击“进入地牢”切换到 HeroSelectPage（无存档时直达选英雄页）
	var play_btn := _find_button(title_page, "PlayButton")
	if play_btn == null:
		return
	play_btn.emit_signal("pressed")

	var hero_page := await _wait_for_scene_name("HeroSelectPage")
	if hero_page == null:
		return
	if not auto_accept_quit:
		_fail("Title page kept the close handler after leaving the tree")
		return
	await _wait_frames(5)

	if not await _verify_hero_select_and_start(hero_page):
		return

	# 进入实景地牢：执行 Wait / Search / Move / Backpack -> 保存并返回标题
	var dungeon_page := await _wait_for_scene_name("DungeonPage", 300)
	if dungeon_page == null:
		return

	var saved_state := await _verify_live_dungeon_and_save_return(dungeon_page)
	if saved_state.is_empty():
		return

	# 返回 TitlePage 后必须检测到已保存进度，点击“进入地牢”弹出继续槽位并成功读档续局！
	var title_with_save := await _wait_for_scene_name("TitlePage", 300)
	if title_with_save == null:
		return
	var save_detected := false
	for _i in range(180):
		await process_frame
		if title_with_save.get("HasCachedSave") == true:
			save_detected = true
			break
	if not save_detected:
		_fail("TitlePage did not detect saved run after SaveAndReturnButton.")
		return

	_find_button(title_with_save, "PlayButton").emit_signal("pressed")
	await _wait_frames(3)
	if title_with_save.size == Vector2(960, 600) and int(title_with_save.get_node("UiLayer").scale.x) == 2:
		if not _find_button(title_with_save, "SavedRun_slot_1").get_global_rect().has_point(Vector2(444, 267)):
			_fail("P5-01 saved run misses reference click")
			return
	await _capture_save("list")
	if title_with_save.find_child("SortButton", true, false).visible:
		_fail("Single save should not offer sorting")
		return
	if "--multi-test" in OS.get_cmdline_user_args():
		await _verify_slots(smoke_save_dir)
		return
	_find_button(title_with_save, "SavedRun_slot_1").emit_signal("pressed")
	await _wait_frames(4)
	await _capture_save("details")
	_find_button(title_with_save, "DeleteSavedRunButton").emit_signal("pressed")
	await _wait_frames(4)
	await _capture_save("confirm")
	if "--delete-test" in OS.get_cmdline_user_args():
		_find_button(title_with_save, "ConfirmButton").emit_signal("pressed")
		for i in 180:
			await process_frame
			if not title_with_save.get("HasCachedSave"):
				break
		await _wait_frames(3)
		if title_with_save.get("HasCachedSave") or not await _verify_empty_list(title_with_save) or not preload("res://tests/godot/profile_fixture.gd").no_slots(smoke_save_dir):
			_fail("Confirmed deletion did not clear the isolated slot.")
			return
		await _close_dungeon_sample("SAVE DELETION SMOKE PASS")
		return
	_find_button(title_with_save, "CancelButton").emit_signal("pressed")
	await _wait_frames(2)
	var continue_btn := _find_button(title_with_save, "ContinueSavedRunButton")
	if continue_btn == null:
		return
	continue_btn.emit_signal("pressed")

	# 验证读档恢复的 DungeonPage 与保存前的回合数和英雄格点严格一致！
	var resumed_dungeon := await _wait_for_scene_name("DungeonPage", 300)
	if resumed_dungeon == null:
		return
	var resumed_ready := false
	for _i in range(300):
		await process_frame
		if resumed_dungeon.get("HasLiveDungeonSnapshot") == true:
			resumed_ready = true
			break
	await create_timer(.32).timeout
	if resumed_dungeon.get_node("Interlevel").visible:
		_fail("Resume should skip region story")
		return
	if not resumed_ready:
		_fail("Resumed DungeonPage did not receive restored DungeonViewSnapshot.")
		return
	if int(resumed_dungeon.get("LiveTurnCount")) != int(saved_state["turn"]):
		_fail("Resumed LiveTurnCount mismatch: expected %d, got %d." % [saved_state["turn"], int(resumed_dungeon.get("LiveTurnCount"))])
		return
	if int(resumed_dungeon.get("LiveHeroCell")) != int(saved_state["cell"]):
		_fail("Resumed LiveHeroCell mismatch: expected %d, got %d." % [saved_state["cell"], int(resumed_dungeon.get("LiveHeroCell"))])
		return

	var args := OS.get_cmdline_user_args()
	if "--quit-dungeon" in args or "--close-dungeon" in args:
		var player := resumed_dungeon.get_node("DungeonMusicPlayer") as AudioStreamPlayer
		if auto_accept_quit or not player.playing:
			_fail("Exit regression requires a graphical dungeon with active music")
			return
		if "--quit-dungeon" in args:
			_find_button(resumed_dungeon, "PauseMenuButton").pressed.emit()
			await _wait_frames(2)
		root.close_requested.emit()
		for audio in resumed_dungeon.find_children("*", "AudioStreamPlayer", true, false):
			if audio.playing:
				_fail("Dungeon audio still playing after quit")
				return
		root.close_requested.emit()
		print("P5-01 DUNGEON STOP PASS")
		await create_timer(1.0).timeout
		_fail("Dungeon exit timed out")
		return

	if "--sewer-ghost" in args and "--export-ghost" in args:
		var ghost_dir := ProjectSettings.globalize_path("res://artifacts/p5/P5-08/ghost-source")
		if DirAccess.make_dir_recursive_absolute(ghost_dir) != OK or DirAccess.copy_absolute(
				smoke_save_dir.path_join("slot_1.json"), ghost_dir.path_join("slot_1.json")) != OK:
			_fail("Could not export the unclaimed ghost reward")
			return
		print("P508 GHOST EXPORT PASS")

	if "--sewer-death" in args:
		var destination := await _verify_sewer_defeat(resumed_dungeon, smoke_save_dir)
		if destination == null:
			return
		if "--death-title" in OS.get_cmdline_user_args():
			await _wait_frames(10)
			if destination.get("HasCachedSave") or not preload("res://tests/godot/profile_fixture.gd").no_slots(smoke_save_dir):
				_fail("Defeat left a resumable run on the title page")
				return
			await _click_control(_find_button(destination, "PlayButton"))
			if await _wait_for_scene_name("HeroSelectPage", 300) == null:
				return
			print("P5-01 DEATH TITLE PASS")
			quit()
			return
		resumed_dungeon = destination
	elif "--sewer-goo" in OS.get_cmdline_user_args():
		if "--export-charge" in args:
			var dest := ProjectSettings.globalize_path("res://artifacts/p5/P5-07-R7/slam")
			if not _check_goo_bar(resumed_dungeon, GOO_CHARGE_HP, 1, true): return
			if DirAccess.make_dir_recursive_absolute(dest) != OK or DirAccess.copy_absolute(
					smoke_save_dir.path_join("slot_1.json"), dest.path_join("slot_1.json")) != OK:
				_fail("Could not export the first Goo charge")
				return
			print("P507 CHARGE EXPORT PASS")
		if not _check_goo_bar(resumed_dungeon, GOO_CHARGE_HP, 1, true) or not await _play_sewer_route(resumed_dungeon, true, GOO_CHARGE + 1, GOO_EXIT):
			return
		print("P4-03 GOO EXIT PASS")
	else:
		# 读档后继续走 1 回合等待，再保存返回并经标题确认删除隔离存档。
		var turn_after_resume := int(resumed_dungeon.get("LiveTurnCount"))
		_find_button(resumed_dungeon, "WaitToolButton").emit_signal("pressed")
		if not await _wait_for_turn_at_least(resumed_dungeon, turn_after_resume + 1):
			_fail("Resumed run failed to advance turn after loading from save.")
			return

		if "--sewer-return" in OS.get_cmdline_user_args():
			if not await _verify_sewer_return(resumed_dungeon):
				return
		elif "--sewer-encounter" in OS.get_cmdline_user_args():
			if not await _verify_sewer_encounter(resumed_dungeon):
				return

	_find_button(resumed_dungeon, "PauseMenuButton").emit_signal("pressed")
	await _wait_frames(2)
	if resumed_dungeon.find_child("EndRunReturnButton", true, false):
		_fail("Direct abandonment must not be available from pause")
		return
	_find_button(resumed_dungeon, "SaveAndReturnButton").emit_signal("pressed")

	var returned_title := await _wait_for_scene_name("TitlePage", 300)
	if returned_title == null:
		return
	for i in 300:
		if returned_title.get("HasCachedSave"): break
		await process_frame
	if not returned_title.get("HasCachedSave"):
		_fail("Second save was not resumable")
		return
	for name in ["PlayButton", "SavedRun_slot_1", "DeleteSavedRunButton", "CancelButton", "DeleteSavedRunButton", "ConfirmButton"]:
		var button := _find_button(returned_title, name)
		if not button: return
		await _click_control(button)
		await _wait_frames(4)
		if name == "CancelButton" and (not returned_title.get("HasCachedSave") or not FileAccess.file_exists(smoke_save_dir.path_join("slot_1.json"))):
			_fail("Cancelling deletion lost the suspended run")
			return
	for i in 300:
		if not returned_title.get("HasCachedSave"): break
		await process_frame
	if not preload("res://tests/godot/profile_fixture.gd").no_slots(smoke_save_dir):
		_fail("Confirmed deletion left save files on disk.")
		return
	if returned_title.get("HasCachedSave") == true:
		_fail("Confirmed deletion should have cleared save slot on TitlePage.")
		return

	if not await _verify_empty_list(returned_title): return
	_clear_directory(smoke_save_dir)
	print("DESKTOP UI SMOKE PASS: TitlePage -> HeroSelectPage -> Live Sewer Floor -> Save & Suspend -> Continue Saved Run -> Resume & Advance -> Save & Suspend -> Confirm Deletion.")
	var exit_btn := _find_button(returned_title, "ExitButton")
	if exit_btn == null:
		return
	var music := returned_title.get_node("TitleMusicPlayer") as AudioStreamPlayer
	var was_playing := music.playing
	exit_btn.emit_signal("pressed")
	if music.playing:
		_fail("Title music did not stop on exit request.")
		return
	if was_playing:
		exit_btn.emit_signal("pressed")
		await create_timer(1.0).timeout
		_fail("Title exit timed out after stopping music.")


func _verify_title_page(page: Node) -> bool:
	var required_buttons := [
		"PlayButton",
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

	var settings_btn := _find_button(page, "SettingsButton")
	settings_btn.emit_signal("pressed")
	await _wait_frames(2)
	var modal := page.find_child("SpdChromeWindow", true, false)
	if modal == null:
		_fail("Clicking SettingsButton did not open SpdChromeWindow.")
		return false
	_close_top()
	await _wait_frames(2)
	if page.find_child("SpdChromeWindow", true, false) != null:
		_fail("Settings modal did not close after Escape.")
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
	if not _check_ui_font(page.get_node("HeroControls/HeroSelectTitle"), 12, true): return false
	if not _check_ui_font(name_label, 9, true): return false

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
	_close_top()
	await _wait_frames(2)

	_find_button(page, "OptionsButton").emit_signal("pressed")
	await _wait_frames(2)
	_find_button(page, "SeedOption").emit_signal("pressed")
	await _wait_frames(2)
	var opt_modal := page.find_child("SpdChromeWindow", true, false)
	if opt_modal == null:
		_fail("OptionsButton did not open custom seed modal.")
		return false
	var seed_edit := opt_modal.find_child("CustomSeedEdit", true, false) as LineEdit
	if seed_edit == null:
		_fail("Custom seed modal missing CustomSeedEdit.")
		return false
	var smoke_seed := _route_seed()
	seed_edit.text = smoke_seed
	_find_button(opt_modal, "ApplySeedButton").emit_signal("pressed")
	await _wait_frames(2)

	var seed_hint := page.find_child("SeedHintLabel", true, false) as Label
	if seed_hint == null or not seed_hint.text.contains(smoke_seed):
		_fail("SeedHintLabel did not update after applying custom seed.")
		return false

	var start_btn := _find_button(page, "StartButton")
	if start_btn == null:
		return false
	await _wait_frames(15)
	start_btn.emit_signal("pressed")
	return true


func _route_seed() -> String:
	var args := OS.get_cmdline_user_args()
	if "--sewer-ghost" in args:
		return "51"
	if "--sewer-goo" in args or "--sewer-death" in args:
		return "295"
	return "11" if "--sewer-return" in args else "20260401"


func _check_ui_font(label: Label, size: int, dialog := false) -> bool:
	var pixel := "--pixel-font" in OS.get_cmdline_user_args()
	var expected := "pixel_font.ttf" if pixel else "droid_sans_fallback.ttf"
	var font := label.get_theme_font("font") as FontVariation
	if not font or not font.base_font or not font.base_font.resource_path.ends_with(expected) \
			or label.get_theme_font_size("font_size") != size \
			or label.get_theme_constant("outline_size") != roundi(size / 3.0) \
			or (dialog and not pixel and font.spacing_glyph != 1):
		_fail("Unexpected typography for %s, expected %s at %d" % [label.get_path(), expected, size])
		return false
	return true


func _verify_live_dungeon_and_save_return(page: Node) -> Dictionary:
	var live_ready := false
	for _i in range(300):
		await process_frame
		if page.get("HasLiveDungeonSnapshot") == true:
			live_ready = true
			break
	if not live_ready:
		_fail("DungeonPage did not receive live DungeonSnapshotReadyEvent.")
		return {}

	if int(page.get("LiveDepth")) != 1:
		_fail("Expected initial LiveDepth == 1, got %s." % str(page.get("LiveDepth")))
		return {}
	if int(page.get("LiveVisibleTileCount")) <= 0:
		_fail("Expected initial ShadowCaster FOV visible tiles > 0.")
		return {}

	var entry := page.get_node("Interlevel") as Control
	var initial_turn := int(page.get("LiveTurnCount"))
	await _wait_frames(4)
	if not _find_button(entry, "Continue").is_visible_in_tree():
		_fail("New run missing interlevel story")
		return {}
	if not _check_ui_font(entry.get_node("Overlay/Story/StoryText"), 6): return {}
	if not _check_ui_font(entry.get_node("Overlay/Loading"), 9): return {}
	if not _check_ui_font(_find_button(entry, "Continue").get_node("Caption"), 9, true): return {}
	for panel in ["ThrowPrompt", "ExaminePrompt"]:
		if not _check_ui_font(page.get_node("DungeonHud/" + panel + "/Prompt"), 8): return {}
	var backdrop := entry.get_node("Sewers") as TextureRect
	if backdrop.texture == null or not backdrop.is_visible_in_tree() or backdrop.get_global_rect() != page.get_global_rect():
		_fail("Interlevel backdrop %s must cover %s" % [backdrop.get_global_rect(), page.get_global_rect()])
		return {}
	await _capture_save("entry")
	# 计时器可能在同帧的 Tween 回调之前结束，必须观察切换完成才点下一层。
	var restore := _find_button(entry, "RestoreStory")
	var proceed := _find_button(entry, "Continue")
	await _click_control(_find_button(entry, "Fold"))
	for tick in 120:
		await process_frame
		if restore.is_visible_in_tree() and not proceed.is_visible_in_tree(): break
	if not restore.is_visible_in_tree() or proceed.is_visible_in_tree():
		_fail("Story fold did not replace Continue with RestoreStory")
		return {}
	await _click_control(restore)
	for tick in 120:
		await process_frame
		if proceed.is_visible_in_tree() and not restore.is_visible_in_tree(): break
	if restore.is_visible_in_tree() or not proceed.is_visible_in_tree():
		_fail("Restoring the story did not release Continue")
		return {}
	await _click_control(proceed)
	for tick in 120:
		await process_frame
		if not entry.visible: break
	if entry.visible:
		_fail("Entry still blocks dungeon input")
		return {}
	if "--sewer-ghost" in OS.get_cmdline_user_args():
		return await _save_sewer_route(page, false)
	if "--sewer-goo" in OS.get_cmdline_user_args() or "--sewer-death" in OS.get_cmdline_user_args():
		return await _save_sewer_route(page, true)
	await _capture_save("hud")
	var pouch := _find_button(page, "SeedPouch")
	await _click_control(pouch)
	if pouch.modulate != Color.WHITE or page.find_child("Items0", true, false).tooltip_text != "绒布袋":
		_fail("Seed pouch did not replace inventory")
		return {}
	await _capture_save("pouch")
	await _click_control(_find_button(page, "MainBag"))
	await _click_control(_find_button(page, "HeroStatusButton"))
	await _wait_frames(3)
	var stats := page.find_child("HeroMenu", true, false).get_node("Stats")
	if stats.get_node("Seed").text != _route_seed() or stats.get_node("SeedTitle").text != "自定义种子":
		_fail("Hero sheet did not retain custom seed text")
		return {}
	if not _check_ui_font(stats.get_node("Name"), 9, true): return {}
	for tab in ["StatsTab", "TalentsTab", "EffectsTab"]:
		var icon := stats.get_node("../" + tab + "/Glyph") as TextureRect
		if icon.size != icon.texture.get_size():
			_fail("Hero tab distorted its icon: " + tab)
			return {}
	for field in ["StrengthTitle", "Health", "SeedTitle"]:
		if not _check_ui_font(stats.get_node(field), 8): return {}
	await _capture_save("stats")
	await _click_control(_find_button(page, "TalentsTab"))
	await _wait_frames(3)
	var talents := stats.get_node("../Talents")
	if not _check_ui_font(talents.get_node("Tier1/TierName"), 9, true): return {}
	if not _check_ui_font(talents.get_node("Lock/Hint"), 6): return {}
	await _capture_save("talents")
	var perk := page.find_child("Talent_hearty_meal", true, false) as TextureButton
	if not perk or not perk.is_visible_in_tree():
		_fail("Tier 1 talent missing")
		return {}
	await _click_control(perk)
	await _wait_frames(2)
	_close_top()
	await _wait_frames(2)
	if not perk.is_visible_in_tree() or page.find_child("TalentDetail", true, false):
		_fail("Talent detail did not close independently")
		return {}
	await _click_control(_find_button(page, "EffectsTab"))
	await _wait_frames(2)
	_close_top()
	await _wait_frames(2)
	if page.find_child("HeroMenuLayer", true, false) or int(page.get("LiveTurnCount")) != initial_turn:
		_fail("Hero layers consumed a turn or stayed open")
		return {}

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
		"QuickSlotButton_4",
		"QuickSlotButton_5",
		"QuickSlotButton_6",
		"InventoryPane",
		"BackpackToolButton",
		"PauseMenuButton",
	]
	for node_name in required_hud:
		var ctrl := page.find_child(node_name, true, false) as Control
		if ctrl == null:
			_fail("DungeonPage missing HUD control '%s'." % node_name)
			return {}
		if not _check_in_bounds(ctrl, node_name):
			return {}

	var boss_bar := page.find_child("BossHealthBarPanel", true, false) as Control
	if boss_bar == null:
		_fail("DungeonPage missing BossHealthBarPanel.")
		return {}
	if not _check_in_bounds(boss_bar, "BossHealthBarPanel"):
		return {}
	if boss_bar.visible:
		_fail("BossHealthBarPanel should be hidden on depth 1.")
		return {}
	var status_strip := page.find_child("HudStatusStrip", true, false) as Control
	var menu_pane := page.find_child("MenuPane", true, false) as Control
	if status_strip != null and boss_bar.get_global_rect().intersects(status_strip.get_global_rect()):
		_fail("BossHealthBarPanel overlaps HudStatusStrip.")
		return {}
	if menu_pane != null and boss_bar.get_global_rect().intersects(menu_pane.get_global_rect()):
		_fail("BossHealthBarPanel overlaps MenuPane.")
		return {}

	var turn0 := int(page.get("LiveTurnCount"))
	_find_button(page, "WaitToolButton").emit_signal("pressed")
	if not await _wait_for_turn_at_least(page, turn0 + 1):
		_fail("WaitToolButton did not advance real LiveTurnCount.")
		return {}

	var turn1 := int(page.get("LiveTurnCount"))
	await _click_control(_find_button(page, "SearchToolButton"))
	if not page.get("IsExamining") or page.get("LiveTurnCount") != turn1 or page.get("HasPendingIntentRequest"):
		_fail("Examining should be free and must not submit Search.")
		return {}
	await _click_control(_find_button(page, "SearchToolButton"))
	if not await _wait_for_turn_at_least(page, turn1 + 1):
		_fail("SearchToolButton did not advance real LiveTurnCount.")
		return {}
	var log_label := page.find_child("GameLogLabel", true, false) as RichTextLabel
	if log_label == null or not log_label.text.contains("搜索"):
		_fail("GameLogLabel did not record real Search intent log.")
		return {}

	var cell_before := int(page.get("LiveHeroCell"))
	var turn2 := int(page.get("LiveTurnCount"))
	var stepped := bool(page.call("TryStepTowardFirstOpenNeighbor"))
	if not stepped:
		_fail("Failed to find an open neighbor tile around hero entrance.")
		return {}
	if not await _wait_for_turn_at_least(page, turn2 + 1):
		_fail("Hero step intent did not advance LiveTurnCount.")
		return {}
	if int(page.get("LiveHeroCell")) == cell_before:
		_fail("Hero cell did not change after stepping onto open neighbor.")
		return {}

	var turn3 := int(page.get("LiveTurnCount"))
	_find_button(page, "QuickSlotButton_2").emit_signal("pressed")
	await _wait_frames(10)
	if int(page.get("LiveTurnCount")) != turn3:
		_fail("Rejected Waterskin use at full HP must not advance LiveTurnCount.")
		return {}

	if int(page.get("LiveHeroMissileCount")) <= 0:
		_fail("Expected Warrior starter ThrowingStone missile count > 0.")
		return {}

	_find_button(page, "QuickSlotButton_1").emit_signal("pressed")
	await _wait_frames(2)
	if page.get("IsAimingMode") != true:
		_fail("QuickSlotButton_1 did not enter ranged aiming mode.")
		return {}
	_find_button(page, "QuickSlotButton_1").emit_signal("pressed")
	await _wait_frames(2)
	if page.get("IsAimingMode") != false:
		_fail("Pressing QuickSlotButton_1 again did not cancel aiming mode.")
		return {}

	await _click_control(_find_button(page, "BackpackToolButton"))
	await _wait_frames(2)
	var dock := page.find_child("DesktopToolbar", true, false) as Control
	if page.find_child("InventoryPane", true, false).visible or abs(dock.get_global_rect().end.y - root.get_visible_rect().end.y) > 1:
		_fail("Collapsed toolbar not anchored to bottom")
		return {}
	await _capture_save("collapsed")
	await _click_control(_find_button(page, "BackpackToolButton"))
	await _wait_frames(3)
	# Inventory and equipped slots share gestures and must not spend turns on inspection.
	var inspection_turn = page.get("LiveTurnCount")
	var motion := InputEventMouseMotion.new()
	motion.position = _find_button(page, "Items0").get_global_rect().get_center()
	motion.global_position = motion.position
	motion.relative = Vector2.ONE
	root.push_input(motion, true)
	await create_timer(0.45).timeout
	var hint := page.find_child("ItemHint", true, false) as Control
	if not hint.visible or hint.get_node("Caption").text != "水袋":
		_fail("Missing waterskin hover hint")
		return {}
	await _capture_save("hint")
	for sample in [
		["Items2", "stone", ["Drop", "Throw"], ["Throw", "Drop"]],
		["Items1", "food", ["Drop", "Throw", "Use"], ["Use", "Drop", "Throw"]],
		["Equipment0", "sword", ["Drop", "Throw", "Unequip"], ["Drop", "Throw", "Unequip"]],
		["Equipment1", "armor", ["Drop", "Throw", "Unequip", "DetachSeal"], ["Drop", "Throw", "Unequip", "DetachSeal"]]
	]:
		for quick in [false, true]:
			await _click_control(_find_button(page, sample[0]), MOUSE_BUTTON_RIGHT if quick else MOUSE_BUTTON_LEFT)
			await _wait_frames(6)
			var popup := page.find_child("ItemContext" if quick else "ItemDetail", true, false) as Control
			if not popup or hint.visible or not _check_in_bounds(popup, sample[1]):
				_fail("Expected item popup for %s (quick=%s)" % [sample[1], quick])
				return {}
			if sample[1] == "stone" and not quick:
				if popup.get_node("Body/Header/Title").text != "投石 x3" or not "5/5" in popup.get_node("Body/Description").get_parsed_text():
					_fail("Missing missile stack size or durability")
					return {}
			var keys := []
			for row in popup.get_node("Body/Actions").get_children():
				for action in row.get_children():
					keys.append(str(action.name).trim_prefix("Action"))
			if keys != sample[3 if quick else 2]:
				_fail("Unexpected actions for %s: %s" % [sample[1], keys])
				return {}
			await _capture_save(sample[1] + ("-quick" if quick else ""))
			if quick and sample[1] == "food":
				motion.position = Vector2(20, 20)
				motion.global_position = motion.position
				root.push_input(motion, true)
				await _wait_frames(2)
				if page.find_child("ItemPopupLayer", true, false):
					_fail("Context menu stayed open after pointer exit")
					return {}
				continue
			if quick and sample[1] == "sword":
				await _click_control(_find_button(popup, "ActionThrow"))
				if not page.get("IsAimingMode"):
					_fail("Equipped item did not enter aiming mode")
					return {}
			await _close_top()
			await _wait_frames(2)
	if page.get("LiveTurnCount") != inspection_turn or page.get("IsAimingMode"):
		_fail("Inventory inspection changed turn state")
		return {}

	# M3-04: 验证动态 6 格快捷槽绑定、36 项单局识别图鉴与日志弹窗
	if int(page.get("LiveQuickSlotCount")) != 6:
		_fail("Expected LiveQuickSlotCount == 6, got %s." % str(page.get("LiveQuickSlotCount")))
		return {}
	if int(page.get("LiveIdentificationCatalogTotal")) != 36:
		_fail("Expected LiveIdentificationCatalogTotal == 36, got %s." % str(page.get("LiveIdentificationCatalogTotal")))
		return {}
	if int(page.get("LiveIdentifiedCatalogCount")) < 3:
		_fail("Expected at least 3 starter identified catalog entries, got %s." % str(page.get("LiveIdentifiedCatalogCount")))
		return {}
	if str(page.call("LiveQuickSlotDefinitionAt", 1)) != "waterskin":
		_fail("Expected QuickSlot 2 bound to waterskin by default.")
		return {}
	if str(page.call("LiveQuickSlotDefinitionAt", 0)) != "throwing_stone":
		_fail("Expected Warrior QuickSlot 1 bound to throwing_stone by default.")
		return {}

	# 展开的背包原地选物，Esc 只取消这次选择。
	_find_button(page, "QuickSlotButton_4").emit_signal("pressed")
	await _wait_frames(2)
	var prompt := page.find_child("SelectionPrompt", true, false) as Label
	if not prompt or not prompt.is_visible_in_tree() or prompt.text.is_empty():
		_fail("Empty QuickSlotButton_4 did not enter inventory selection.")
		return {}
	_close_top()
	await _wait_frames(2)
	if prompt.visible:
		_fail("Inventory selection survived Esc.")
		return {}

	# 打开冒险日志与识别图鉴弹窗并关闭
	_find_button(page, "HudJournalButton").emit_signal("pressed")
	await _wait_frames(2)
	var journal_modal := page.find_child("DungeonJournal", true, false)
	if journal_modal == null:
		_fail("HudJournalButton did not open journal & identification catalog modal.")
		return {}
	_find_button(journal_modal, "Tab3").emit_signal("pressed")
	await _wait_frames(2)
	if journal_modal.find_child("Section1", true, false) == null:
		_fail("Journal catalog sections unavailable.")
		return {}
	await _sewer_key(KEY_J)
	await _wait_frames(2)
	if page.find_child("DungeonJournal", true, false):
		_fail("Pressing J twice did not return to the floor.")
		return {}

	var snapshot_before_save := {
		"turn": int(page.get("LiveTurnCount")),
		"cell": int(page.get("LiveHeroCell")),
	}

	# 通过暂停菜单“保存并返回标题”挂起单局并写盘
	_find_button(page, "PauseMenuButton").emit_signal("pressed")
	await _wait_frames(2)
	_find_button(page, "DungeonSettingsButton").emit_signal("pressed")
	await _wait_frames(3)
	var settings := page.find_child("SettingsMenu", true, false)
	if settings == null or not settings.is_visible_in_tree():
		_fail("Dungeon settings did not open.")
		return {}
	_close_top()
	await _wait_frames(2)
	if page.find_child("SettingsMenu", true, false) != null:
		_fail("Dungeon settings did not close.")
		return {}
	_find_button(page, "PauseMenuButton").emit_signal("pressed")
	await _wait_frames(2)
	var save_return_btn := _find_button(page, "SaveAndReturnButton")
	if save_return_btn == null:
		return {}
	if page.size == Vector2(960, 600) and not save_return_btn.get_global_rect().has_point(Vector2(488, 320)):
		_fail("P5-01 main menu misses reference click " + str(save_return_btn.get_global_rect()))
		return {}
	save_return_btn.emit_signal("pressed")
	return snapshot_before_save


func _verify_empty_list(title: Node) -> bool:
	await _wait_frames(3)
	var menu := title.find_child("StartMenu", true, false)
	var play := title.find_child("NewAdventureButton", true, false)
	if not menu or not play or not play.is_visible_in_tree() or menu.get_node("%Slots").get_child_count() != 0 or menu.get_node("%SortButton").visible:
		_fail("Deleting the last slot must leave a single new adventure entry")
		return false
	_close_top()
	await _wait_frames(3)
	if not _find_button(title, "PlayButton").is_visible_in_tree():
		_fail("Back from empty slot list did not restore title")
		return false
	return true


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


func _save_sewer_route(page: Node, goo: bool) -> Dictionary:
	# 种子 295 在第 274 条输入后处于第一拍蓄力。
	if not await _play_sewer_route(page, goo, 1, GOO_CHARGE if goo else GHOST_REWARD):
		return {}
	var saved := {"turn":page.get("LiveTurnCount"), "cell":page.get("LiveHeroCell")}
	_find_button(page, "PauseMenuButton").emit_signal("pressed")
	await _wait_frames(2)
	_find_button(page, "SaveAndReturnButton").emit_signal("pressed")
	print("P4-03 GOO CHARGE SAVE" if goo else "P4-02 GHOST PREVIEW PASS")
	return saved


func _check_goo_bar(page: Node, hp: int, pump: int, locked: bool) -> bool:
	if page.get("LiveIsFloorLocked") != locked or page.get("LiveHasActiveBoss") != locked or page.get("LiveBossBarVisible") != locked:
		_fail("P4-03 inconsistent lock or boss bar")
		return false
	if locked:
		var bar := page.find_child("BossHealthBarPanel", true, false) as TextureRect
		var health := page.find_child("BossHpLabel", true, false) as Label
		if page.get("LiveBossPump") != pump or bar == null or bar.size != Vector2(128, 30) or health == null or health.text != "%d/100" % hp:
			_fail("P4-03 turn %d expected boss bar %d/100 pump %d" % [page.get("LiveTurnCount"), hp, pump])
			return false
		if health.get_rect() != Rect2(30, 2, 96, 9) or absf(bar.get_node("BossHpFill").size.x - 96.0 * hp / 100) > 0.5 or health.get_theme_font("font").fixed_size != 8:
			_fail("P4-03 incorrect health fill or digit font")
			return false
		var portrait := bar.get_node("BossPortrait") as AnimatedSprite2D
		if not portrait.is_playing() or bar.get_node("BossBleeding").playing != (hp <= 50):
			_fail("P4-03 incorrect boss animation at %d/100" % hp)
			return false
		var tint := portrait.material as ShaderMaterial
		if (hp <= 50) != (tint != null) or portrait.modulate != Color.WHITE:
			_fail("Expected the Goo portrait tint only at half health or below")
			return false
		if tint and (tint.get_shader_parameter("color_mul") != Vector4(.7, .7, .7, 1) \
				or tint.get_shader_parameter("color_add") != Vector4(.24, 0, 0, 0)):
			_fail("Expected a 30 percent blend toward 0xcc0000 on the large boss portrait")
			return false
		var layer := page.get_node("DungeonCanvas/EnvironmentFields")
		var warnings := layer.find_children("goo_*", "Node2D", false, false)
		if (pump == 0 and not warnings.is_empty()) or warnings.size() > (pump * 2 + 1) ** 2:
			_fail("Goo warning survived interruption or exceeded its radius")
			return false
		for effect in warnings:
			if not effect.playing or effect.preset.profile != &"goo" or effect.preset.additive:
				_fail("Expected a continuous shrinking black Goo warning")
				return false
	return true


func _play_sewer_route(page: Node, goo: bool, first: int, last: int) -> bool:
	var task := "P4-03" if goo else "P4-02"
	var file := "sewer_goo_p510.tsv" if goo else "sewer_ghost_r11.tsv"
	var keys := {"1":KEY_KP_1, "2":KEY_S, "3":KEY_KP_3, "4":KEY_A, "6":KEY_D,
		"7":KEY_KP_7, "8":KEY_W, "9":KEY_KP_9}
	var rows := FileAccess.get_file_as_string("res://tests/godot/" + file).split("\n", false)
	var log_label := page.find_child("GameLogLabel", true, false) as RichTextLabel
	if rows.size() != (GOO_EXIT + 1 if goo else GHOST_REWARD + 1) or log_label == null:
		_fail(task + " missing route or log")
		return false
	for i in range(first, last + 1):
		var row := rows[i].strip_edges().split("\t")
		var revision := int(page.get("LiveHeaderRevision"))
		await _sewer_action(page, row[0], keys)
		for frame in 300:
			await process_frame
			if not page.get("IsPresenting") and page.get("LiveHeaderRevision") > revision and page.get("LiveDepth") == int(row[1]) and page.get("LiveTurnCount") == int(row[2]):
				break
		if page.get("IsPresenting") or page.get("HasPendingIntentRequest"):
			_fail(task + " row %d did not finish presenting the action" % i)
			return false
		var actual := [page.get("LiveDepth"), page.get("LiveTurnCount"), page.get("LiveHeroCell"), page.get("LiveHeroHungerLevel")]
		if actual != [int(row[1]), int(row[2]), int(row[3]), int(row[5])] or page.get("LiveHeaderRevision") <= revision:
			_fail(task + " row %d expected %s, got %s" % [i, row, actual])
			return false
		print(task + " row=%d key=%s state=%s" % [i, row[0], actual])
		if goo:
			if not _check_goo_bar(page, int(row[9]), int(row[10]), row[11] == "1"):
				return false
			if i == GOO_EXIT and not log_label.text.contains("下水道出口"):
				_fail("P4-03 exit was not reached")
				return false
			continue
		if i == GHOST_KILL and not log_label.text.contains("呼唤你"):
			_fail(task + " missing ghost return cue: " + log_label.text)
			return false
		if i == GHOST_QUEST or i == GHOST_REWARD:
			var modal := "GhostQuest" if i == GHOST_QUEST else "GhostReward"
			var panel := page.get_node_or_null(modal)
			var body := panel.find_child("RewardDescription", true, false) as RichTextLabel if panel else null
			var expected := "腐臭老鼠" if i == GHOST_QUEST else "老鼠被杀"
			if not body or not body.is_visible_in_tree() or not body.get_parsed_text().contains(expected):
				_fail(task + " row %d missing %s" % [i, modal])
				return false
			if i == GHOST_QUEST and (not body.get_parsed_text().contains("战士") or not body.get_parsed_text().contains("可溶于水")):
				_fail(task + " missing class or rat countermeasure")
				return false
			var shown: int = page.get("LiveHeaderRevision")
			await _sewer_key(KEY_SPACE)
			await _wait_frames(3)
			if not is_instance_valid(panel) or not panel.is_visible_in_tree() or page.get("LiveHeaderRevision") != shown:
				_fail(task + " quest window let a dungeon key through")
				return false
			await _sewer_key(KEY_ESCAPE)
			await _wait_frames(3)
			if page.has_node(modal) or page.get("LiveHeaderRevision") != shown or page.get("HasPendingIntentRequest"):
				_fail(task + " closing " + modal + " consumed another command")
				return false
	return true


func _verify_sewer_defeat(page: Node, folder: String) -> Node:
	if not _check_goo_bar(page, GOO_CHARGE_HP, 1, true) or not await _play_sewer_route(page, true, GOO_CHARGE + 1, GOO_CHARGE + 1):
		return null
	var path := folder.path_join("slot_1.json")
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path))
	for i in 40:
		var revision := int(page.get("LiveHeaderRevision"))
		await _sewer_key(KEY_KP_5)
		for frame in 300:
			await process_frame
			if not page.get("IsPresenting") and page.get("LiveHeaderRevision") > revision:
				break
		if page.find_child("RestartRunButton", true, false) != null:
			break
		if page.get("LiveHeaderRevision") <= revision:
			_fail("P4-04 no response to wait")
			return null
	var restart := _find_button(page, "RestartRunButton")
	if restart == null:
		return null
	if page.get("LiveTurnCount") != 275:
		_fail("P4-04 defeat turn differs from the command replay")
		return null
	for frame in 300:
		await process_frame
		if preload("res://tests/godot/profile_fixture.gd").no_slots(folder):
			break
	if not preload("res://tests/godot/profile_fixture.gd").no_slots(folder):
		_fail("P4-04 defeat left an active save or backup")
		return null
	print("P4-04 defeat turn=", page.get("LiveTurnCount"))
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(3)
	var menu := page.find_child("GameMenu", true, false)
	if not menu or not restart.is_visible_in_tree() or not menu.find_child("GameOverTitleButton", true, false) or not menu.find_child("RestartMenuButton", true, false) or not menu.find_child("GameRankingsButton", true, false):
		_fail("P5-09 Escape did not open the four-action defeat menu")
		return null
	if "--death-title" in OS.get_cmdline_user_args():
		await _click_control(_find_button(menu, "GameOverTitleButton"))
		return await _wait_for_scene_name("TitlePage", 300)
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(3)
	if page.find_child("GameMenu", true, false) or not restart.is_visible_in_tree():
		_fail("P5-09 closing the menu hid the defeat banner")
		return null
	await create_timer(.55).timeout
	await _click_control(restart)
	var select := await _wait_for_scene_name("HeroSelectPage", 300)
	if select == null:
		return null
	await _wait_frames(5)
	if not await _verify_hero_select_and_start(select):
		return null
	var fresh := await _wait_for_scene_name("DungeonPage", 300)
	if fresh == null:
		return null
	for frame in 300:
		await process_frame
		if fresh.get("HasLiveDungeonSnapshot") and FileAccess.file_exists(path):
			break
	if not FileAccess.file_exists(path) or fresh.get("LiveDepth") != 1 or fresh.get("LiveTurnCount") != 0:
		_fail("P4-04 missing new run or incorrect starting floor")
		return null
	var new_save: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path))
	if new_save.run.runId == saved.run.runId or new_save.dungeon.floors.size() != 1 or new_save.dungeon.hero.hp != 20:
		_fail("P4-04 new run retained the previous identity, floors or health")
		return null
	await _click_control(_find_button(fresh.get_node("Interlevel"), "Continue"))
	await create_timer(.32).timeout
	if not await _play_sewer_route(fresh, true, 1, 1):
		return null
	print("P4-04 DEATH RESTART PASS")
	return fresh


func _verify_sewer_return(page: Node) -> bool:
	var keys := {"1":KEY_KP_1, "2":KEY_S, "3":KEY_KP_3, "4":KEY_A, "6":KEY_D,
		"7":KEY_KP_7, "8":KEY_W, "9":KEY_KP_9}
	var rows := FileAccess.get_file_as_string("res://tests/godot/sewer_return_r7.tsv").split("\n", false)
	if rows.size() != 105 or page.get("LiveHeroCell") != 487 or page.get("LiveTurnCount") != 4:
		_fail("P4-01 invalid route or resume checkpoint")
		return false
	for i in range(1, rows.size()):
		var row := rows[i].strip_edges().split("\t")
		await _sewer_action(page, row[0], keys)
		for frame in 300:
			await process_frame
			if not page.get("IsPresenting") and page.get("LiveDepth") == int(row[1]) and page.get("LiveTurnCount") == int(row[2]):
				break
		var actual := [page.get("LiveDepth"), page.get("LiveTurnCount"), page.get("LiveHeroCell"), page.get("LiveHeroHungerLevel")]
		if actual != [int(row[1]), int(row[2]), int(row[3]), int(row[5])]:
			_fail("P4-01 row %d expected %s, got %s" % [i, row, actual])
			return false
		print("P4-01 row=%d key=%s state=%s" % [i, row[0], actual])
	print("P4-01 SEWER RETURN PASS")
	return true


# 历史路线表记录动作。E 表示使用当前楼梯，F 表示主动搜索。
func _sewer_action(page: Node, action: String, keys: Dictionary) -> void:
	match action:
		"5":
			# 路线表指定原地等待。小键盘 5 会优先拾取或踩踏，改变后续战斗。
			await _click_control(_find_button(page, "WaitToolButton"))
		"E":
			await _wait_frames(3)
			var point: Vector2 = page.get_node("DungeonCanvas").CellCenter(page.get("LiveHeroCell"))
			var move := InputEventMouseMotion.new()
			move.position = point
			move.global_position = point
			move.relative = point - root.get_mouse_position()
			root.push_input(move, true)
			for down in [true, false]:
				var click := InputEventMouseButton.new()
				click.position = point
				click.global_position = point
				click.button_index = MOUSE_BUTTON_LEFT
				click.pressed = down
				root.push_input(click, true)
		"F":
			await _sewer_key(KEY_E)
			await _sewer_key(KEY_E)
		_:
			# ! 表示移动已开始，按 Esc 取消落点拾取或自动下楼，分开断言落点与下一次操作。
			await _sewer_key(keys[action.trim_suffix("!")])
			if action.ends_with("!"):
				if not page.get("HasAutoWalkTarget"):
					_fail("Missing movement before arrival cancellation")
					return
				await _sewer_key(KEY_ESCAPE)


func _sewer_key(keycode: int) -> void:
	await _wait_frames(3)
	for pressed in [true, false]:
		var event := InputEventKey.new()
		event.keycode = keycode
		event.pressed = pressed
		root.push_input(event)


# P4-01 同 SewerExplorationTests，从战士续局后的第 4 回合开始。
func _verify_sewer_encounter(page: Node) -> bool:
	var keys := [KEY_W, KEY_W, KEY_W, KEY_W, KEY_KP_9, KEY_KP_1, KEY_A, KEY_A,
		KEY_A, KEY_KP_1, KEY_KP_1, KEY_KP_7, KEY_W, KEY_KP_7, KEY_KP_7]
	var cells := [1005, 972, 939, 906, 874, 906, 905, 904, 903, 935, 967, 933, 900, 900, 900]
	if page.get("LiveHeroCell") != 1038 or page.get("LiveTurnCount") != 4:
		_fail("P4-01 unexpected resume checkpoint")
		return false
	for i in keys.size():
		await _sewer_key(keys[i])
		if not await _wait_for_turn_at_least(page, i + 5, 300):
			_fail("P4-01 input stalled at step %d" % i)
			return false
		if page.get("LiveTurnCount") != i + 5 or page.get("LiveHeroCell") != cells[i]:
			_fail("P4-01 step %d landed at %s, expected %d" % [i, page.get("LiveHeroCell"), cells[i]])
			return false
		print("P4-01 turn=%d cell=%d visible=%d hunger=%d" % [i+5, cells[i], page.get("LiveVisibleTileCount"), page.get("LiveHeroHungerLevel")])
	var log_label := page.find_child("GameLogLabel", true, false) as RichTextLabel
	if page.get("LiveHeroHungerLevel") != 24 or log_label == null or log_label.text.count("击败了") != 1:
		_fail("P4-01 missing unique defeat or incorrect hunger")
		return false
	print("P4-01 SEWER ENCOUNTER PASS")
	return true


func _wait_for_turn_at_least(page: Node, target_turn: int, max_frames: int = 120) -> bool:
	for _i in range(max_frames):
		await process_frame
		if int(page.get("LiveTurnCount")) >= target_turn and not page.get("IsPresenting"):
			return true
	return false


func _wait_for_scene_name(expected_name: String, max_frames: int = 120) -> Node:
	for _i in range(max_frames):
		await process_frame
		if current_scene != null and current_scene.name == expected_name:
			return current_scene
	_fail("Timed out waiting for scene '%s' (current=%s)." % [expected_name, str(current_scene)])
	return null


func _click_control(target: Control, button_index := MOUSE_BUTTON_LEFT) -> void:
	await process_frame
	var center := target.get_global_rect().get_center()
	var move := InputEventMouseMotion.new()
	move.position = center
	move.global_position = center
	move.relative = center - root.get_mouse_position()
	root.push_input(move, true)
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = button_index
		event.position = center
		event.global_position = center
		event.pressed = pressed
		root.push_input(event, true)
	await process_frame


func _find_button(root_node: Node, btn_name: String) -> Button:
	var btn := root_node.find_child(btn_name, true, false) as Button
	if btn == null:
		_fail("Missing expected Button '%s' under '%s'." % [btn_name, root_node.name])
	return btn


func _check_in_bounds(ctrl: Control, label: String) -> bool:
	var rect := ctrl.get_global_rect()
	var viewport_size := root.get_visible_rect().size
	if rect.position.x < -1.0 or rect.position.y < -1.0 or rect.end.x > viewport_size.x + 1.0 or rect.end.y > viewport_size.y + 1.0:
		_fail("Control '%s' overflowed desktop viewport %s: rect=%s" % [label, str(viewport_size), str(rect)])
		return false
	return true


func _wait_frames(count: int) -> void:
	for _i in range(count):
		await process_frame


func _close_dungeon_sample(marker: String) -> void:
	# 直接 quit 会绕过 DesktopExit，可能在混音线程仍引用音效时销毁场景。
	if auto_accept_quit:
		_fail("Missing desktop exit handler")
		return
	root.close_requested.emit()
	for audio in current_scene.find_children("*", "AudioStreamPlayer", true, false):
		if audio.playing:
			_fail("Playback survived window close")
			return
	print(marker)
	await create_timer(1.0).timeout
	_fail("Desktop exit timed out")


func _fail(message: String) -> void:
	push_error(message)
	quit(1)


func _capture_save(id: String) -> void:
	if "--capture" in OS.get_cmdline_user_args():
		await RenderingServer.frame_post_draw
		if root.get_texture().get_image().save_png("res://artifacts/save-" + id + ".png") != OK:
			_fail("Save UI capture failed")


func _close_top() -> void:
	var event := InputEventKey.new()
	event.keycode = KEY_ESCAPE
	event.pressed = true
	root.push_input(event)

func _verify_slots(folder: String) -> void:
	var original := FileAccess.get_file_as_string(folder.path_join("slot_1.json"))
	_find_button(current_scene, "NewAdventureButton").emit_signal("pressed")
	var selection := await _wait_for_scene_name("HeroSelectPage", 300)
	if selection == null:
		return
	await _wait_frames(5)
	_find_button(selection, "HeroBtn_mage").emit_signal("pressed")
	await _wait_frames(3)
	_find_button(selection, "StartButton").emit_signal("pressed")
	var second := await _wait_for_scene_name("DungeonPage", 300)
	if second == null:
		return
	for i in 300:
		await process_frame
		if second.get("HasLiveDungeonSnapshot"):
			break
	await _click_control(_find_button(second, "Continue"))
	await create_timer(.32).timeout
	_find_button(second, "PauseMenuButton").emit_signal("pressed")
	await _wait_frames(3)
	_find_button(second, "SaveAndReturnButton").emit_signal("pressed")
	if await _wait_for_scene_name("TitlePage", 300) == null:
		return
	_find_button(current_scene, "PlayButton").emit_signal("pressed")
	for i in 300:
		await process_frame
		if current_scene.find_child("StartMenu", true, false):
			break
	if not current_scene.find_child("SavedRun_slot_2", true, false) or not _find_button(current_scene, "SortButton").visible or FileAccess.get_file_as_string(folder.path_join("slot_1.json")) != original:
		_fail("New adventure did not preserve the first save or enable two-slot sorting")
		return
	# Edit only the fixture fields to preserve 64-bit random state.
	var date := RegEx.create_from_string('"savedAtUtc": "[^"]+"')
	var level := RegEx.create_from_string('"level": [0-9]+')
	for i in range(2, 7):
		var fixture := date.sub(original, '"savedAtUtc": "2024-01-0%dT00:00:00Z"' % i)
		fixture = level.sub(fixture, '"level": %d' % (8 - i), false, fixture.find('"heroClassId"'))
		if i == 3:
			var buffs := RegEx.create_from_string(r'"buffs": \[\]')
			fixture = buffs.sub(fixture, '"buffs": [{"kindId": "healing", "remaining": 20, "flatPerTick": 1}]', false, fixture.find('"heroClassId"'))
		var file := FileAccess.open(folder.path_join("slot_%d.json" % i), FileAccess.WRITE)
		file.store_string(fixture)
		file.close()
	change_scene_to_file(TITLE_SCENE_PATH)
	await _wait_frames(4)
	_find_button(current_scene, "PlayButton").emit_signal("pressed")
	for i in 300:
		await process_frame
		if current_scene.find_child("StartMenu", true, false):
			break
	await _wait_frames(5)
	var rows := current_scene.find_child("Slots", true, false)
	var new_game := _find_button(current_scene, "NewAdventureButton")
	var sort := _find_button(current_scene, "SortButton")
	if rows == null or rows.get_child_count() != 6 or rows.get_child(0).name != "SavedRun_slot_2" or new_game.visible or not sort.visible:
		_fail("Full list or initial level sort is wrong")
		return
	if not root.get_visible_rect().encloses(sort.get_global_rect()) or rows.get_global_rect().position.y < current_scene.find_child("StartTitle", true, false).get_global_rect().end.y:
		_fail("Six slots overlap the heading or push sorting off screen")
		return
	await _capture_save("six")
	sort.emit_signal("pressed")
	await _wait_frames(4)
	if rows.get_child(0).name != "SavedRun_slot_1" or rows.get_child(1).name != "SavedRun_slot_6":
		_fail("Recent save ordering is wrong")
		return
	_find_button(current_scene, "SavedRun_slot_6").emit_signal("pressed")
	await _wait_frames(2)
	_find_button(current_scene, "DeleteSavedRunButton").emit_signal("pressed")
	await _wait_frames(2)
	_find_button(current_scene, "ConfirmButton").emit_signal("pressed")
	for i in 180:
		await process_frame
		if rows.get_child_count() == 5:
			break
	if not new_game.visible or FileAccess.file_exists(folder.path_join("slot_6.json")) or rows.get_child_count() != 5:
		_fail("Delete after sorting did not release slot 6")
		return
	_find_button(current_scene, "SavedRun_slot_3").emit_signal("pressed")
	await _wait_frames(3)
	_find_button(current_scene, "ContinueSavedRunButton").emit_signal("pressed")
	var dungeon := await _wait_for_scene_name("DungeonPage", 300)
	if dungeon == null:
		return
	for i in 300:
		await process_frame
		if dungeon.get("HasLiveDungeonSnapshot"):
			break
	await create_timer(.32).timeout
	if dungeon.get_node("Interlevel").visible:
		_fail("Resume should skip region story")
		return
	await _click_control(_find_button(dungeon, "HeroStatusButton"))
	await _click_control(_find_button(dungeon, "EffectsTab"))
	await _wait_frames(3)
	var rows_effect := dungeon.find_child("Effects", true, false).get_node("Rows") as Control
	if rows_effect.get_child_count() != 1:
		_fail("Restored healing effect missing")
		return
	if not _check_ui_font(rows_effect.get_child(0).get_node("Name"), 8): return
	await _capture_save("effects")
	await _click_control(rows_effect.get_child(0))
	await _wait_frames(3)
	var detail := dungeon.find_child("EffectDetail", true, false)
	if not detail or not detail.find_child("Description", true, false).text.contains("20"):
		_fail("Effect detail did not show remaining healing")
		return
	await _capture_save("effect-detail")
	_close_top()
	await _wait_frames(2)
	if not rows_effect.is_visible_in_tree() or dungeon.find_child("EffectDetail", true, false):
		_fail("Effect detail did not return to the effects tab")
		return
	_close_top()
	await _wait_frames(2)
	_find_button(dungeon, "PauseMenuButton").emit_signal("pressed")
	await _wait_frames(3)
	_find_button(dungeon, "SaveAndReturnButton").emit_signal("pressed")
	if await _wait_for_scene_name("TitlePage", 300) == null:
		return
	var resaved := FileAccess.get_file_as_string(folder.path_join("slot_3.json"))
	if FileAccess.get_file_as_string(folder.path_join("slot_1.json")) != original or not resaved.contains('"level": 5') or resaved.contains("2024-01-03"):
		_fail("Resume or save used the wrong slot")
		return
	await _close_dungeon_sample("MULTI SLOT SMOKE PASS")
