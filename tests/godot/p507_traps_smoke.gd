extends "res://tests/godot/p502_hud_smoke.gd"

var output: String


func _run() -> void:
	var variant := OS.get_cmdline_user_args()[0].trim_prefix("--")
	if variant not in ["mine", "flock"]:
		_fail("Expected --mine or --flock")
		return
	output = ProjectSettings.globalize_path("res://artifacts/p5/P5-07-R6/traps/" + variant)
	var settings := FileAccess.open(output.path_join("desktop.json"), FileAccess.WRITE)
	if not settings:
		_fail("Export MinefieldTests fixtures first")
		return
	settings.store_string(JSON.stringify({"Language": "zhs", "Zoom": 2, "Follow": 4, "MusicMuted": true}))
	settings.close()
	var page := await _open_test_slot(output)
	if not page: return
	var canvas := page.get_node("DungeonCanvas")
	var hp := page.find_child("HpLabel", true, false) as Label
	var mine := variant == "mine"
	var cell := 1204 if mine else 975
	var hero := 1205 if mine else 1015
	if not await _check_state(page, 1, hero): return
	await _capture("start")
	var turn := 1
	if mine:
		var known: int = page.get("LiveKnownTrapCount")
		if not await _inspect(page, canvas, 1258, "余烬", "embers"): return
		if not await _inspect(page, canvas, 1204, "地板", "hidden"): return
		await _sewer_key(KEY_E)
		await _sewer_key(KEY_E)
		turn += 1
		if not await _check_state(page, turn, hero): return
		await _capture("search")
		if page.get("LiveKnownTrapCount") != known + 2:
			_fail("Expected exactly two discovered traps")
			return
		if not await _inspect(page, canvas, 1204, "爆炸陷阱", "revealed"): return
	var before := hp.text
	await _click_control(_find_button(page, "Items3" if mine else "Items2"))
	await _wait_frames(12)
	if mine and not _check_spear_details(page): return
	await _click_control(_find_button(page, "ActionThrow"))
	await _wait_frames(12)
	if not page.get("IsAimingMode"):
		_fail("Expected throw targeting")
		return
	await _tap(canvas.CellCenter(cell))
	turn += 1
	if mine:
		var layer := canvas.get_node("EnvironmentFields")
		var seen := false
		for i in 180:
			await process_frame
			var blast := layer.get_node_or_null("blast_1204")
			if not blast or blast.particle_snapshot().is_empty(): continue
			var flash := page.get_node_or_null("DamageFlash") as ColorRect
			if not flash or not flash.visible or layer.find_children("smoke_*", "Node2D", false, false).is_empty():
				_fail("Missing blast smoke or damage flash")
				return
			await _capture("burst")
			seen = true
			break
		if not seen:
			_fail("No explosion during throw")
			return
	if not await _check_state(page, turn, hero): return
	await _capture("triggered")
	print("P507 TRIGGER ", variant, " hp ", before, " -> ", hp.text, " mobs ", page.get("LiveVisibleMobCount"))
	if mine:
		if hp.text == before:
			_fail("Adjacent explosion caused no damage")
			return
		if not await _inspect(page, canvas, 1257, "爆炸陷阱", "survivor"): return
		if not await _inspect(page, canvas, 1151, "余烬", "door"): return
		if not await _inspect_spent_mine(page, canvas): return
		if not await _check_state(page, turn, hero): return
		await create_timer(1.05).timeout
		if page.get_node("DamageFlash").visible or canvas.has_node("EnvironmentFields/blast_1204"):
			_fail("Transient blast effects did not expire")
			return
	else:
		var count: int = page.get("LiveVisibleMobCount")
		if count < 2:
			_fail("No flock appeared")
			return
		for i in 9:
			await _sewer_key(KEY_SPACE)
			turn += 1
			if not await _check_state(page, turn, hero): return
		await _capture("expired")
		if page.get("LiveVisibleMobCount") >= count:
			_fail("Flock never expired")
			return
	current_scene.queue_free()
	await _wait_frames(12)
	print("P507 TRAPS PASS ", variant)
	quit(0)


func _inspect(page: Node, canvas: Node, cell: int, title: String, label: String) -> bool:
	await _click_control(_find_button(page, "SearchToolButton"))
	if not page.get("IsExamining"):
		_fail("Search toolbar did not enter examine mode")
		return false
	await _tap(canvas.CellCenter(cell))
	await _wait_frames(12)
	await _capture(label)
	var details := page.find_child("ItemDetail", true, false)
	if not details or details.get_node("Body/Header/Title").text != title:
		_fail("Expected %s at cell %d" % [title, cell])
		return false
	if title == "爆炸陷阱" and "失效" in details.get_node("Body/Description").text:
		_fail("Live mine was labeled inactive")
		return false
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(12)
	return true


func _inspect_spent_mine(page: Node, canvas: Node) -> bool:
	await _sewer_key(KEY_E)
	await _tap(canvas.CellCenter(1204))
	await _wait_frames(12)
	await _capture("spent_choices")
	var spear := page.find_child("CellExamine0", true, false) as Button
	var mine := page.find_child("CellExamine1", true, false) as Button
	if not spear or spear.text != "投矛" or not mine or mine.text != "爆炸陷阱" \
			or page.find_child("CellExamine2", true, false):
		_fail("Expected the thrown spear and the revealed spent mine, in that order")
		return false
	var message := mine.get_node("../../Description") as RichTextLabel
	if spear.size.x < 144 or spear.size.x > 200 or spear.size.y != 18 or mine.size != spear.size \
			or message.get_line_count() != 1 or not _check_in_bounds(mine, "CellExamine1"):
		_fail("Expected landscape choice buttons and a single line prompt")
		return false
	await _click_control(mine)
	await _wait_frames(12)
	await _capture("spent_details")
	var details := page.find_child("ItemDetail", true, false)
	if not details or details.get_node("Body/Header/Title").text != "爆炸陷阱":
		_fail("Expected spent mine details")
		return false
	var icon := details.get_node("Body/Header/Icon").texture as AtlasTexture
	if not icon or icon.region != Rect2(128, 64, 16, 16):
		_fail("Expected the inactive black diamond trap icon")
		return false
	var description: String = details.get_node("Body/Description").text
	if not description.begins_with("这个陷阱已经失效了，且不会被再次触发。\n\n") or "炸药" not in description:
		_fail("Expected a spent mine warning before the original trap description")
		return false
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(12)
	await _sewer_key(KEY_E)
	await _tap(canvas.CellCenter(1204))
	await _wait_frames(12)
	await _click_control(_find_button(page, "CellExamine0"))
	await _wait_frames(12)
	await _capture("spent_spear")
	if not _check_spear_details(page): return false
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(12)
	return true


func _check_spear_details(page: Node) -> bool:
	var details := page.find_child("ItemDetail", true, false)
	if not details:
		_fail("Expected a spear description")
		return false
	var text: String = details.get_node("Body/Description").get_parsed_text()
	for value in ["3阶", "6~15点伤害", "13点力量", "0~2点额外伤害", "8/8"]:
		if value not in text:
			_fail("Missing spear stats %s in %s" % [value, text])
			return false
	return true


func _capture(label: String) -> void:
	if DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	if root.get_texture().get_image().save_png(output.path_join(label + ".png")) != OK:
		_fail("Cannot capture trap evidence")
