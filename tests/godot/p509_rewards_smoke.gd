extends "res://tests/godot/p509_pickup.gd"

var output: String
var slot: String
var scenario: String
var game: Node


func _run() -> void:
	output = OS.get_environment("SPD_SAVE_DIR")
	slot = output.path_join("slot_1.json")
	scenario = OS.get_cmdline_user_args()[0]
	if output.is_empty() or not FileAccess.file_exists(slot):
		_fail("Expected isolated fifth floor slot")
		return
	change_scene_to_file(TITLE_SCENE_PATH)
	game = await _continue_seed_slot()
	if not game: return
	if game.get("LiveDepth") != 5 or game.get("LiveTurnCount") != 270:
		_fail("Wrong fifth floor snapshot")
		return
	if scenario == "rat":
		if not await _king(): return
	elif scenario == "door":
		if not await _door(): return
	elif scenario in ["first", "double", "repeat", "seeded", "rage"]:
		if not await _fight(): return
	else:
		_fail("Unknown fifth floor test")
		return
	await _close_dungeon_sample("P509 PASS " + scenario)


func _has(id: String) -> bool:
	var child := game.find_child(id, true, false) as Control
	return child != null and child.is_visible_in_tree()


func _frame(tag: String) -> void:
	if DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	if root.get_texture().get_image().save_png(output.path_join(tag + ".png")) != OK:
		_fail("Cannot capture " + tag)


func _touch(cell: int) -> void:
	var pos: Vector2 = game.get_node("DungeonCanvas").CellCenter(cell)
	var move := InputEventMouseMotion.new()
	move.position = pos
	move.global_position = pos
	move.relative = pos - root.get_mouse_position()
	root.push_input(move, true)
	for down in [true, false]:
		var input := InputEventMouseButton.new()
		input.position = pos
		input.global_position = pos
		input.button_index = MOUSE_BUTTON_LEFT
		input.pressed = down
		root.push_input(input, true)
	await _wait_frames(3)


func _reload() -> bool:
	if not await _save_slot(game): return false
	game = await _continue_seed_slot()
	if not game: return false
	if _has("BossSlainBanner") or not game.find_children("Earned_*", "TextureRect", true, false).is_empty():
		_fail("Loaded game replayed a consumed reward")
		return false
	await _frame("reload")
	return true


func _talk(expected: String) -> bool:
	var revision := int(game.get("LiveHeaderRevision"))
	await _touch(1242)
	for i in 240:
		await process_frame
		if game.get("LiveHeaderRevision") > revision and not game.get("HasPendingIntentRequest"): break
	if game.get("LiveHeaderRevision") <= revision or game.get("LiveHeroCell") != 1199 or game.get("LiveTurnCount") != 270:
		_fail("Rat King interaction failed or spent time")
		return false
	await _wait_frames(5)
	var log_label := game.find_child("GameLogLabel", true, false) as RichTextLabel
	if not log_label.text.contains(expected) or not log_label.text.contains("ff0000"):
		_fail("Wrong Rat King message: " + log_label.text)
		return false
	return true


func _king() -> bool:
	if not await _talk("我可不是在睡觉"): return false
	await _frame("awake")
	if not await _talk("我的王国"): return false
	await _frame("busy")
	if not await _reload(): return false
	if not await _talk("我的王国"): return false
	await _frame("again")
	await _touch(1199)
	if not await _verify_flight(game, "BackpackToolButton", true): return false
	if not await _settled(game, 271): return false
	await _frame("pickup")
	if not await _save_slot(game): return false
	var save: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot))
	var hero: Dictionary = save.dungeon.hero
	var floor_data: Dictionary = save.dungeon.floors[-1]
	if save.run.simulationNow != 271 or hero.gold != 7 or hero.cell != 1199 or floor_data.items.any(
			func(item): return item.cell == 1199 and item.definitionId == "gold"):
		_fail("Unexpected Rat King pickup or time")
		return false
	return true


func _door() -> bool:
	await _frame("secret")
	await _sewer_action(game, "F", {})
	if not await _settled(game, 271): return false
	await _frame("found")
	if not await _save_slot(game): return false
	var save: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot))
	if save.run.simulationNow != 272 or save.dungeon.floors[-1].terrain[1153] != 5 or save.dungeon.hero.cell != 1152:
		_fail("Search did not uncover the Rat King's door in place")
		return false
	return true


func _fight() -> bool:
	var rage := scenario == "rage"
	if not _check_goo_bar(game, 51 if rage else 1, 1, true) or not _has("LockedFloor"):
		_fail("Missing boss or locked floor indicator")
		return false
	await _frame("locked")
	await _click_control(_find_button(game, "LockedFloor"))
	await _wait_frames(5)
	if not _has("EffectDetail"):
		_fail("Cannot inspect locked floor")
		return false
	await _frame("lock")
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(4)
	await _touch(441)
	if not await _settled(game, 271): return false
	if rage:
		var bar := game.find_child("BossHpLabel", true, false) as Label
		var hp := bar.text.get_slice("/", 0).to_int()
		if hp < 1 or hp > 50 or not _check_goo_bar(game, hp, 2, true): return false
		await _frame("rage")
		if not await _reload(): return false
		return _check_goo_bar(game, hp, 2, true) and _has("LockedFloor")

	if not _check_goo_bar(game, 0, 0, false) or _has("LockedFloor"):
		_fail("Locked floor survived boss death")
		return false
	await create_timer(.32).timeout
	var count := 2 if scenario == "double" else 1 if scenario == "first" else 0
	var banner := game.find_child("BossSlainBanner", true, false) as TextureRect
	var badges := game.find_children("Earned_*", "TextureRect", true, false)
	if not banner or banner.size != Vector2(127, 68) or banner.modulate.a < .98 or badges.size() != count:
		_fail("Wrong banner or number of earned badges: %d" % badges.size())
		return false
	for badge in badges:
		if badge.get_index() <= banner.get_index() or badge.scale != Vector2(3, 3) or badge.modulate.a < .98:
			_fail("Badge did not settle over the banner")
			return false
	if count == 2 and (not _has("Earned_boss_slain_1") or not _has("Earned_boss_challenge_1") or
			absf(badges[0].position.x - badges[1].position.x) != 48):
		_fail("Challenge badge spacing or identity")
		return false
	await _frame("earned")
	var events := game.find_child("GameLogLabel", true, false) as RichTextLabel
	if (scenario == "repeat" and not events.text.contains("取得徽章")) or (scenario == "seeded" and events.text.contains("徽章")):
		_fail("Incorrect custom or repeat badge announcement")
		return false

	# 不等待横幅结束就取钥匙，验证奖励没有截获点击。
	await _touch(441)
	if not await _verify_flight(game, "HudJournalButton", false): return false
	# 点击可见的钥匙，走到目标后自动完成拾取。
	if not await _settled(game, 273): return false
	if not _has("BossSlainBanner"):
		_fail("Input interrupted the banner")
		return false
	if scenario == "first":
		await create_timer(2.8).timeout
		if not _has("BossSlainBanner") or _has("Earned_boss_slain_1"):
			_fail("Banner must outlast the badge")
			return false
		await _frame("banner")
		await create_timer(2.8).timeout
		if _has("BossSlainBanner"):
			_fail("Boss banner never finished")
			return false
		await _frame("clear")
	if not await _reload(): return false
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot))
	var floor_data: Dictionary = saved.dungeon.floors[-1]
	var drops: Array = floor_data.items.filter(func(i): return i.definitionId == "goo_blob")
	var material := 0
	for drop in drops: material += int(drop.quantity)
	var keys: Array = saved.dungeon.hero.keys.filter(func(key): return key.depth == 5 and key.kindId == "worn")
	if (not floor_data.bossDefeated or floor_data.isLocked or floor_data.terrain[439] != 7 or material < 2 or material > 4
			or keys.size() != 1 or keys[0].count != 1 or floor_data.items.any(func(i): return i.definitionId == "worn_key")):
		_fail("Wrong seal, material or key after reload")
		return false
	var progress := output.path_join("profile/progress.json")
	if not FileAccess.file_exists(progress):
		_fail("Missing journal after killing Goo")
		return false
	var profile: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(progress))
	var flags := int(profile.Badges)
	if (int(profile.SlainKinds) & 32) == 0 or (int(saved.dungeon.hero.milestones.slainKinds) & 32) == 0 or not "worn_key" in profile.Discoveries:
		_fail("Goo or the collected key was not recorded in the journal")
		return false
	if flags != (96 if scenario == "double" else 0 if scenario == "seeded" else 32):
		_fail("Wrong persistent boss badges: %d" % flags)
		return false
	if not _check_goo_bar(game, 0, 0, false): return false
	return await _badges()


func _badges() -> bool:
	var before := int(game.get("LiveTurnCount"))
	await _sewer_key(KEY_J)
	var journal := game.find_child("DungeonJournal", true, false)
	if not journal:
		_fail("Missing journal after boss reload")
		return false
	await _click_control(_find_button(journal, "Tab4"))
	await _wait_frames(4)
	var both := scenario in ["double", "seeded"]
	if (not _has("RunBadges") or not _has("boss_slain_1") or _has("boss_challenge_1") != both
			or _has("boss_slain_2") or _has("unlock_mage")):
		_fail("Local badges must match the run")
		return false
	await _frame("local")
	await _click_control(_find_button(journal, "OverallBadges"))
	await _wait_frames(4)
	if (not _has("unlock_mage") or _has("boss_slain_2") != (scenario != "seeded")
			or _has("boss_challenge_1") != (scenario != "seeded") or _has("boss_challenge_2")):
		_fail("Global badges ignored boss progression or custom seed")
		return false
	await _frame("global")
	await _click_control(_find_button(journal, "boss_slain_1"))
	await _wait_frames(3)
	if not _has("BadgeDetail"):
		_fail("No badge description")
		return false
	await _frame("badge-description")
	await _click_control(_find_button(game, "DismissBadge"))
	await _wait_frames(3)
	if not _has("BadgeArea") or _has("BadgeDetail"): return false
	await _sewer_key(KEY_J)
	if _has("DungeonJournal"): return false
	await _sewer_key(KEY_J)
	if not _has("OverallBadges") or not _has("unlock_mage"):
		_fail("Journal forgot the selected badges page")
		return false
	await _sewer_key(KEY_ESCAPE)
	if _has("DungeonJournal") or game.get("LiveTurnCount") != before:
		_fail("Badge pages changed the turn or remained open")
		return false
	return true
