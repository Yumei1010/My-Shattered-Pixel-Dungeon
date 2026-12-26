extends "res://tests/godot/seed_actions_smoke.gd"

var directory: String
var scenario: String
var game: Node
var slot: String
var turn: int


func _run() -> void:
	directory = OS.get_environment("SPD_SAVE_DIR")
	slot = directory.path_join("slot_1.json")
	scenario = OS.get_cmdline_user_args()[0]
	if directory.is_empty() or not FileAccess.file_exists(slot):
		_fail("Expected isolated ending fixture")
		return
	var original: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon
	if original.hero.hp != 1 or original.hero.hungerLevel != 450:
		_fail("Wrong starvation boundary")
		return
	change_scene_to_file(TITLE_SCENE_PATH)
	game = await _continue_seed_slot()
	if not game: return
	turn = int(original.turnCount) + 1
	await _tap("WaitToolButton")
	if not await _settled(game, turn): return
	if scenario in ["revive", "short", "blessed", "water"]:
		if not await _resurrect(original): return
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
