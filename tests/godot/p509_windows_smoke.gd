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
		"turn-dial":
			if not await _turn_dial(): return
			turn += 2
			count += 2
		"drag":
			if not await _drag(): return
		"hero", "talents":
			if not await _hero(scenario == "talents"): return
		"level-zhs", "level-zht", "level-eng":
			if not await _level(scenario.trim_prefix("level-")): return
			turn += 1
			count += 1
		"log-zhs", "log-zht", "log-eng":
			if not await _messages(scenario.trim_prefix("log-")): return
			turn += 2
			count += 2
		"toolbar", "seventh":
			if not await _toolbar(scenario == "seventh"): return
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


func _pointer(point: Vector2, pressed: bool) -> void:
	var move := InputEventMouseMotion.new()
	move.position = point
	move.global_position = point
	move.relative = point - root.get_mouse_position()
	move.button_mask = 0 if pressed else MOUSE_BUTTON_MASK_LEFT
	root.push_input(move, true)
	await _wait_frames(2)
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.pressed = pressed
	click.position = point
	click.global_position = point
	root.push_input(click, true)
	await _wait_frames(3)


func _drag() -> bool:
	await _hit(KEY_H)
	var inside := Vector2(474, 245)
	var outside := Vector2(725, 211)
	for pair in [[outside, inside], [Vector2(480, 428), outside], [inside, outside]]:
		await _pointer(pair[0], true)
		if not _has("Stats"):
			_fail("Mouse-down dismissed the window or selected a tab")
			return false
		await _pointer(pair[1], false)
		if _has("Stats") != (pair[0] != inside) or _has("Talents"):
			_fail("Wrong window state after drag %s" % [pair])
			return false
	await _capture_window("drag-out")
	await _hit(KEY_H)
	await _pointer(outside, true)
	await _pointer(outside, false)
	return not _has("HeroMenu")


func _level(lang: String) -> bool:
	await _hit(KEY_H)
	if not _has("Stats"):
		_fail("Initial hero page was not stats")
		return false
	await _hit(KEY_H)
	await _click_control(_find_button(game, "Items1"))
	await _wait_frames(5)
	if not _has("ActionUse"):
		await _capture_window("selected")
		_fail("No usable potion")
		return false
	var turn := int(game.get("LiveTurnCount"))
	await _click_control(_find_button(game, "ActionUse"))
	for i in 150:
		await process_frame
		if int(game.get("LiveTurnCount")) > turn: break
	await _capture_window("level-up")
	var log_view := game.find_child("GameLogLabel", true, false) as RichTextLabel
	var point := {"zhs":"天赋点+1", "zht":"+1 天賦點", "eng":"+1 Talent Point"}
	if log_view.get_parsed_text().count(point[lang]) != 1:
		_fail("Expected one talent message after level up: " + log_view.get_parsed_text())
		return false
	return await _hero(true)


func _hero(unspent: bool) -> bool:
	var avatar := game.find_child("HeroAvatar", true, false) as TextureRect
	if unspent:
		var blinking := false
		for i in 30:
			await process_frame
			if avatar.material is ShaderMaterial:
				var add: Vector4 = avatar.material.get_shader_parameter("color_add")
				var mul: Vector4 = avatar.material.get_shader_parameter("color_mul")
				blinking = add.x > .05 and add.x == add.y and add.z == 0 and mul.z < .95
				if blinking: break
		if not blinking:
			_fail("Missing unspent talent hint")
			return false
	await _hit(KEY_H)
	if not unspent:
		await _press(KEY_TAB, true)
		if not _has("Stats") or _has("Talents"):
			_fail("Tab advanced before key release")
			return false
		await _capture_window("tab-down")
		await _press(KEY_TAB, false)
	if not _has("Talents") or avatar.self_modulate != Color.WHITE or avatar.material != null:
		_fail("Talent entry, selection or flash reset failed")
		return false
	var heading := game.find_child("TierName", true, false) as Label
	if not heading or ("level-eng" in OS.get_cmdline_user_args() and heading.text != "Tier 1"):
		_fail("Missing or incorrectly capitalized talent tier")
		return false
	await _capture_window("talents")
	var pick := "Talent_iron_will" if unspent else "Talent_hearty_meal"
	await _click_control(game.find_child(pick, true, false))
	await _wait_frames(3)
	if not _has("TalentDetail") or _has("TrainTalent") != unspent:
		_fail("Invalid upgrade preview")
		return false
	await _capture_window("detail")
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
	await _capture_window("remembered")
	await _hit(KEY_ESCAPE)
	return not _has("HeroMenu")


func _toolbar(seventh: bool) -> bool:
	var first := _find_button(game, "QuickSlotButton_1")
	var sixth := _find_button(game, "QuickSlotButton_6")
	var water := _find_button(game, "QuickSlotButton_2")
	if (water.get_node("Glyph").modulate != Color.WHITE or water.get_node("Badge").text != "0/20"
			or water.get_node("Badge").get_theme_color("font_color") != Color.WHITE):
		_fail("An empty waterskin should still be bright")
		return false
	var source := sixth if seventh else first
	var zoom := first.get_global_transform().get_scale().x
	var left := root.size.x - 175 * zoom
	if (first.get_global_rect().position.x != left or first.size.x != 20
			or sixth.size.x != 19 or _has("QuickSlotButton_7")):
		_fail("Unexpected quickslot bounds at %s instead of %s" % [first.get_global_rect(), left])
		return false
	var weapon := _find_button(game, "Equipment0")
	var status := source.get_node("Badge") as Label
	var upgrade := weapon.get_node("UpgradeBadge") as Label
	var strength := weapon.get_node("StrengthBadge") as Label
	if (status.text != "3" or status.modulate != Color("ff8800")
			or upgrade.text != "+2" or upgrade.modulate != Color("44ff44")
			or strength.text != ":9" or not strength.is_visible_in_tree()):
		_fail("Wrong badges %s %s %s %s" % [status.text, status.modulate, upgrade.text, strength.text])
		return false
	await _capture_window("toolbar")
	var rect := source.get_global_rect()
	for offset in 2:
		var x := rect.end.x - 1 - offset if seventh else rect.position.x + offset
		var point := Vector2(x, rect.get_center().y)
		for down in [true, false]:
			var event := InputEventMouseButton.new()
			event.button_index = MOUSE_BUTTON_LEFT
			event.position = point
			event.global_position = point
			event.pressed = down
			root.push_input(event, true)
			await process_frame
		if not game.get("IsAimingMode"):
			_fail("Edge did not start aiming at %s" % point)
			return false
		await _capture_window("edge-%d" % offset)
		await _hit(KEY_ESCAPE)
	if seventh:
		await _hit(KEY_6)
		if not game.get("IsAimingMode"):
			_fail("Seventh shortcut did not migrate to the free sixth slot")
			return false
		await _capture_window("key-6")
		await _hit(KEY_ESCAPE)
	return not game.get("IsAimingMode")


func _capture_window(tag: String) -> void:
	if DisplayServer.get_name() == "headless": return
	await _wait_frames(3)
	await RenderingServer.frame_post_draw
	if root.get_texture().get_image().save_png(output.path_join(tag + ".png")) != OK:
		_fail("Cannot record " + tag)


func _turn_dial() -> bool:
	var panel := game.get_node("DungeonHud/StatusPane") as Control
	var wheel := panel.get_node("TurnDial/BusyIndicator") as TextureRect
	var arc := panel.get_node("TurnDial/Counter") as Polygon2D
	var canvas := game.get_node("DungeonCanvas")
	if wheel.visible or arc.visible or not arc.global_position.is_equal_approx(panel.get_global_transform() * (panel.size + Vector2(5, -5))):
		_fail("Incorrect turn dial position or initial visibility")
		return false
	for hit in 2:
		var point: Vector2 = canvas.CellCenter(1038)
		_move(point)
		_button(point, true)
		_button(point, false)
		var spun := false
		for frame in 180:
			await process_frame
			if wheel.visible and game.get("IsPresenting"):
				spun = true
				if arc.visible != (hit == 1):
					_fail("The dial revealed a future turn during the attack")
					return false
			if game.get("LiveTurnCount") == hit + 1 and not game.get("IsPresenting"): break
		if not await _check_state(game, hit + 1, 1037): return false
		if not spun or wheel.visible or arc.visible != (hit == 0):
			_fail("The gloves should leave a half turn after only the first strike")
			return false
		if hit == 0 and (arc.polygon.size() < 3 or not arc.polygon[1].is_equal_approx(Vector2(0, 4.25)) or arc.polygon[2].x >= 0):
			_fail("Expected the left half of the turn dial")
			return false
		await _capture_window("half-turn" if hit == 0 else "full-turn")
	return true


func _messages(lang: String) -> bool:
	var log_view := game.find_child("GameLogLabel", true, false) as RichTextLabel
	var returned := {"eng":"You return to floor 1 of the dungeon.", "zhs":"你回到了地牢的第1层。", "zht":"你回到了地下城的第1層。"}
	if log_view.get_parsed_text() != returned[lang]:
		_fail("Previous session leaked into the HUD: " + log_view.get_parsed_text())
		return false
	await _capture_window("resume")
	for step in 2:
		await _hit(KEY_SPACE)
		if not await _check_state(game, step + 1, 1037): return false
		if game.find_child("GoldLabel", true, false).text != ["37", "49"][step]:
			_fail("Gold pickup was not credited exactly once")
			return false
	var text := log_view.get_parsed_text()
	var pickup := {"eng":"You picked up: gold.", "zhs":"你获得了：金币。", "zht":"你獲得了:金幣。"}
	var hungry := {"eng":"starving", "zhs":"饥肠辘辘", "zht":"飢腸轆轆"}
	if (text.count(pickup[lang]) != 2 or not text.contains(hungry[lang]) or text.contains("×37")
			or text.contains("×12") or text.count("\n") != 2 or not text.begins_with(returned[lang] + "\n") or not log_view.text.contains("ff0000")
			or log_view.get_content_height() > log_view.size.y + 1 or text.contains("unused")):
		_fail("Incorrectly merged or translated log %s %s" % [lang, log_view.text])
		return false
	await _capture_window("messages")
	await _hit(KEY_H)
	await _click_control(_find_button(game, "Scroll"))
	await _wait_frames(4)
	var seen := false
	for view in game.find_children("*", "RichTextLabel", true, false):
		if view != log_view and view.is_visible_in_tree() and view.get_parsed_text().contains("history-0"):
			seen = view.get_parsed_text().count(hungry[lang]) >= 2 and view.get_parsed_text().count(pickup[lang]) == 4
	if not seen:
		_fail("Trimmed or untranslated history")
		return false
	await _capture_window("history")
	await _hit(KEY_BACKSPACE)
	if not _has("HeroMenu"):
		_fail("Backspace closed history and hero")
		return false
	await _hit(KEY_ESCAPE)
	return not _has("HeroMenu")
