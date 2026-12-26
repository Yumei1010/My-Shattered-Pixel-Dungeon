extends "res://tests/godot/p502_hud_smoke.gd"

var game: Node
var output: String


func _run() -> void:
	var scenario := OS.get_cmdline_user_args()[0]
	output = OS.get_environment("SPD_SAVE_DIR")
	game = await _open_test_slot(output)
	if not game: return
	await _wait_frames(5)
	var turn := int(game.get("LiveTurnCount"))
	var count := int(game.get("SnapshotApplyCount"))
	match scenario:
		"hero", "talents":
			if not await _hero(scenario == "talents"): return
		_:
			_fail("Unknown window scenario")
			return
	if int(game.get("LiveTurnCount")) != turn or int(game.get("SnapshotApplyCount")) != count:
		_fail("Opening and closing windows advanced time or changed the run")
		return
	await _close_dungeon_sample("P509 PASS " + scenario)


func _has(node_name: String) -> bool:
	var child := game.find_child(node_name, true, false) as Control
	return child != null and child.is_visible_in_tree()


func _press(code: int, down: bool) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.pressed = down
	root.push_input(event, true)
	await _wait_frames(3)


func _hit(code: int) -> void:
	await _press(code, true)
	await _press(code, false)


func _hero(unspent: bool) -> bool:
	var avatar := game.find_child("HeroAvatar", true, false) as TextureRect
	if unspent:
		for i in 30:
			await process_frame
			if avatar.self_modulate.b < .95: break
		if avatar.self_modulate.b >= .95:
			_fail("Missing unspent talent hint")
			return false
	await _hit(KEY_H)
	if not unspent:
		await _press(KEY_TAB, true)
		if not _has("Stats") or _has("Talents"):
			_fail("Tab advanced before key release")
			return false
		await _press(KEY_TAB, false)
	if not _has("Talents") or avatar.self_modulate != Color.WHITE:
		_fail("Talent entry, selection or flash reset failed")
		return false
	var pick := "Talent_iron_will" if unspent else "Talent_hearty_meal"
	await _click_control(game.find_child(pick, true, false))
	await _wait_frames(3)
	if not _has("TalentDetail") or _has("TrainTalent") != unspent:
		_fail("Invalid upgrade preview")
		return false
	await _hit(KEY_H)
	await _hit(KEY_TAB)
	if not _has("TalentDetail") or not _has("Talents"):
		_fail("Nested key reached lower page")
		return false
	await _hit(KEY_BACKSPACE)
	if _has("TalentDetail") or not _has("Talents"):
		_fail("Backspace closed more than one layer")
		return false
	await _hit(KEY_H)
	if _has("HeroMenu"):
		_fail("Second H did not dismiss hero")
		return false
	await _hit(KEY_H)
	if not _has("Talents"):
		_fail("Hero page memory lost")
		return false
	await _hit(KEY_ESCAPE)
	return not _has("HeroMenu")
