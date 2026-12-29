extends "res://tests/godot/seed_actions_smoke.gd"

var directory: String
var scenario: String
var game: Node
var slot: String
var turn: int
var other: String
var digest: String


func _run() -> void:
	directory = OS.get_environment("SPD_SAVE_DIR")
	scenario = OS.get_cmdline_user_args()[0]
	slot = directory.path_join("slot_3.json" if scenario == "restart" else "slot_1.json")
	if scenario in ["restart", "menu"]:
		other = directory.path_join("slot_2.json")
		digest = FileAccess.get_sha256(other)
		if digest.is_empty():
			_fail("Missing unrelated slot")
			return
	if directory.is_empty() or not FileAccess.file_exists(slot):
		_fail("Expected isolated ending fixture")
		return
	var original: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon
	if original.hero.hp != 1 or original.hero.hungerLevel != 450:
		_fail("Wrong starvation boundary")
		return
	change_scene_to_file(TITLE_SCENE_PATH)
	game = await _third_slot() if scenario == "restart" else await _continue_seed_slot()
	if not game: return
	turn = int(original.turnCount) + 1
	await _tap("WaitToolButton")
	if not await _settled(game, turn): return
	if scenario in ["revive", "short", "blessed", "water"]:
		if not await _resurrect(original): return
	elif scenario in ["restart", "menu"]:
		if not await _death(): return
	else:
		_fail("Unknown ending")
		return
	await _close_dungeon_sample("P509 PASS " + scenario)


func _visible(control: String) -> bool:
	var target := game.find_child(control, true, false) as Control
	return target != null and target.is_visible_in_tree()


func _tap(control: String) -> void:
	var target := game.find_child(control, true, false) as Button
	if not target or not target.is_visible_in_tree() or target.disabled or not _check_in_bounds(target, control):
		_fail("Cannot activate " + control)
		return
	await _click_control(target)
	await _wait_frames(4)


func _frame(name: String) -> void:
	if DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	if root.get_texture().get_image().save_png(directory.path_join(name + ".png")) != OK:
		_fail("Cannot record " + name)


func _resurrect(original: Dictionary) -> bool:
	var blessed := scenario == "blessed"
	var water := scenario == "water"
	var short := scenario == "short"
	var label := game.find_child("HpLabel", true, false) as Label
	if _visible("RestartRunButton") or _visible("ResurrectionChoice") == blessed or label.text != ("5/20" if blessed else "0/20"):
		_fail("Resurrection and death were not exclusive: " + label.text)
		return false
	if not blessed:
		await _frame("choice")
		await _sewer_key(KEY_ESCAPE)
		await _wait_frames(3)
		if not _visible("ResurrectionChoice"):
			_fail("Escape bypassed the choice")
			return false
		await _tap("KeepSlot1")
		await _frame("picker")
		var ankh := -1
		var stones := -1
		for item in original.hero.backpack:
			if item.definitionId == "ankh": ankh = int(item.itemId)
			if item.definitionId == "throwing_stone": stones = int(item.itemId)
		if not _find_button(game, "Keep%d" % ankh).disabled:
			_fail("Ankh may not select itself")
			return false
		await _sewer_key(KEY_BACKSPACE)
		await _wait_frames(4)
		if _visible("InventoryWindow") or not _visible("ResurrectionChoice"):
			_fail("Backspace reached the underlying screen")
			return false
		await _tap("KeepSlot1")
		await _tap("BagSlot1")
		await _tap("ConfirmResurrection")
		if not _visible("MissingItems") or game.get("LiveTurnCount") != turn:
			_fail("Duplicate equipment must leave a slot vacant and ask again")
			return false
		await _frame("warning")
		if short:
			await _tap("ConfirmMissing")
		else:
			await _tap("Reconsider")
			await _tap("KeepSlot2")
			await _tap("BagSlot7" if water else "Keep%d" % stones)
			await _frame("selected")
			await _tap("ConfirmResurrection")
		if not await _settled(game, turn): return false
		if _visible("ResurrectionChoice") or _visible("MissingItems") or label.text != "20/20":
			_fail("Resurrection failed")
			return false
	await _frame("revived")
	if not await _save_slot(game): return false
	var current: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon
	var hero: Dictionary = current.hero
	var bags: Array = current.floors[0].heaps.filter(func(h): return h.kindId == "lost_backpack")
	if current.turnCount != turn or hero.get("pendingResurrection", false) or hero.backpack.any(
			func(i): return i.definitionId in ["ankh", "ankh__blessed"]):
		_fail("Invalid ankh consumption or extra turn")
		return false
	if blessed:
		if hero.cell != original.hero.cell or not bags.is_empty() or hero.hp != 5:
			_fail("Blessed ankh moved the hero or dropped a backpack")
			return false
	elif (hero.equippedWeapon != null or hero.equippedArmor == null or hero.hp != 20 or hero.cell == original.hero.cell
			or bags.size() != 1 or bags[0].cell != original.hero.cell or bags[0].get("holdsWaterskin", false) == water
			or hero.backpack.size() != (0 if water or short else 1)
			or (not water and not short and hero.backpack[0].definitionId != "throwing_stone")):
		_fail("Wrong belongings after resurrection")
		return false
	game = await _continue_seed_slot()
	if not game: return false
	if _visible("ResurrectionChoice") or _visible("RestartRunButton") or game.get("LiveTurnCount") != turn:
		_fail("Resurrection repeated after loading")
		return false
	await _frame("resumed")
	return true


func _third_slot() -> Node:
	game = await _wait_for_scene_name("TitlePage", 300)
	if not game: return null
	for i in 300:
		await process_frame
		if game.get("HasCachedSave"): break
	await _tap("PlayButton")
	await _tap("SavedRun_slot_3")
	await _tap("ContinueSavedRunButton")
	game = await _wait_for_scene_name("DungeonPage", 300)
	if not game: return null
	for i in 300:
		await process_frame
		if game.get("HasLiveDungeonSnapshot"):
			await create_timer(.35).timeout
			return game
	_fail("Third slot failed to load")
	return null


func _death() -> bool:
	var profile := directory.path_join("profile/progress.json")
	for i in 300:
		await process_frame
		if not FileAccess.file_exists(slot) and FileAccess.file_exists(profile) and _visible("GameOverBanner"): break
	if FileAccess.file_exists(slot) or FileAccess.file_exists(slot + ".bak") or not _visible("GameOverBanner"):
		_fail("Completed slot, backup or death banner in wrong state")
		return false
	var result: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(profile))
	if result.Games != 1 or result.Wins != 0 or result.Rankings.size() != 1 or result.LastGame != result.Rankings[0].Id:
		_fail("Duplicate or missing natural ranking")
		return false
	var record: Dictionary = result.Rankings[0]
	if record.Progress != 65 or record.Treasure != 68 or record.Exploration != 0 or record.Details.Badges != 1024:
		_fail("Unexpected fresh dungeon score or local badges")
		return false
	await _frame("fade")
	await create_timer(2.05).timeout
	await _frame("death")
	await _tap("GameOverMenuButton")
	await _frame("menu")
	await _sewer_key(KEY_BACKSPACE)
	await _wait_frames(4)
	if _visible("GameMenu") or not _visible("GameOverBanner"):
		_fail("Backspace crossed the menu")
		return false
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(5)
	await _tap("RestartMenuButton" if scenario == "restart" else "GameRankingsButton")
	if scenario == "restart":
		game = await _wait_for_scene_name("HeroSelectPage", 300)
		if not game: return false
		await _wait_frames(8)
		if not _visible("HeroNameLabel") or not _visible("StartButton"):
			_fail("Restart lost the chosen class")
			return false
		await _frame("selected")
		await _tap("StartButton")
		game = await _wait_for_scene_name("DungeonPage", 300)
		if not game: return false
		var fresh := directory.path_join("slot_1.json")
		for i in 300:
			await process_frame
			if game.get("HasLiveDungeonSnapshot") and FileAccess.file_exists(fresh): break
		if not FileAccess.file_exists(fresh) or FileAccess.file_exists(slot) or game.get("LiveTurnCount") != 0:
			_fail("Restart did not choose the first free slot")
			return false
		var data: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(fresh))
		if data.run.runId == result.LastGame or data.dungeon.hero.hp != 20:
			_fail("Restart retained the completed game")
			return false
		await _frame("new")
	else:
		game = await _wait_for_scene_name("TitlePage", 300)
		if not game: return false
		for i in 300:
			await process_frame
			if _visible("Record0"): break
		if not await _ranking(record): return false
	if FileAccess.get_sha256(other) != digest or JSON.parse_string(FileAccess.get_file_as_string(profile)).Rankings.size() != 1:
		_fail("Changed another slot or submitted twice")
		return false
	return true


func _back() -> void:
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(5)


func _rank_digits(parent: String, id: String, expected: String) -> bool:
	var row := game.find_child(parent, true, false)
	var label := row.find_child(id, true, false) as Label if row else null
	var font := label.get_theme_font("font") as FontFile if label else null
	if not font or font.fixed_size != 8 or label.get_theme_font_size("font_size") != 8 \
			or label.get_theme_constant("outline_size") != 0 or label.texture_filter != CanvasItem.TEXTURE_FILTER_NEAREST \
			or label.text != expected or not label.is_visible_in_tree():
		_fail("Expected pixel digits %s on %s/%s" % [expected, parent, id])
		return false
	if parent == "Record0" and label.get_rect().get_center() != Vector2(8, 9):
		_fail("Misaligned ranking icon number: " + id)
		return false
	return true


func _ranking(record: Dictionary) -> bool:
	await _frame("ranking")
	if not _rank_digits("Record0", "RankNumber", "1") or not _rank_digits("Record0", "DepthNumber", str(int(record.Depth))) \
			or not _rank_digits("Record0", "LevelNumber", str(int(record.Level))):
		return false
	await _tap("Record0")
	await _frame("record")
	if game.find_child("Stat_score", true, false).text != "133" or _visible("CopySeed"):
		_fail("Wrong score or unlocked seed copy before victory")
		return false
	await _tap("ScoreButton")
	await _frame("score")
	var total := game.find_child("Points_total", true, false) as Label
	var window := total.get_parent() as Control if total else null
	if not window or total.text != "133" or not _check_in_bounds(window, "Score") or window.get_global_rect().get_center().distance_to(root.get_visible_rect().get_center()) > 2:
		_fail("Wrong or off-center score detail")
		return false
	await _back()
	var layer := game.find_child("RankingDetails", true, false)
	for i in range(1, 4):
		await _click_control(_find_button(layer, "Tab%d" % i))
		await _wait_frames(4)
		await _frame(["record", "talents", "items", "badges"][i])
		if i == 1:
			var lock := layer.find_child("TierLock", true, false) as ColorRect
			var body := layer.find_child("TabBody", true, false) as Control
			if not lock or not body or lock.size.y < 20 or lock.get_rect().end != body.size:
				_fail("Missing locked tier background in the read-only record")
				return false
			await _click_control(layer.find_child("Talent_hearty_meal", true, false))
			await _wait_frames(5)
			if not _visible("RankedTalent") or _visible("TrainTalent"):
				_fail("Ranked talent must be read-only")
				return false
		elif i == 2:
			if not _visible("Quick1") or not _visible("Quick2") or not _visible("Equipped1"):
				_fail("Lost ranked equipment")
				return false
			if not _rank_digits("Quick1", "Quantity", "3") or not _rank_digits("Quick2", "Quantity", "0/20"):
				return false
			await _tap("Equipped0")
			if not _visible("RankedItem"):
				_fail("Missing ranked item detail")
				return false
		else:
			await _tap("death_from_hunger")
			if not _visible("BadgeDetail"):
				_fail("Missing hunger badge")
				return false
		await _back()
		if not _visible("RankingDetails"):
			_fail("Nested detail closed the record")
			return false
	await _back()
	await _back()
	await _tap("RankingsButton")
	if not _visible("Record0") or _visible("RankingDetails"):
		_fail("Title rankings reopened stale detail")
		return false
	if not _rank_digits("Record0", "RankNumber", "1"): return false
	await _back()
	return true
