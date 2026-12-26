extends "res://tests/godot/p507_combat_smoke.gd"


func _run() -> void:
	var variant := OS.get_cmdline_user_args()[0].trim_prefix("--")
	var slam := variant in ["shake", "still"]
	var rockfall := variant in ["rockfall", "rockfall-still"]
	if not slam and not rockfall and variant not in ["multi", "shield"]:
		_fail("Unknown combat case: " + variant)
		return
	var base := ProjectSettings.globalize_path("res://artifacts/p5/P5-07-R8/")
	output = base.path_join("check-" + variant)
	var source := base.path_join("../P5-07-R7/slam" if slam else "samples/" + variant).path_join("slot_1.json")
	if rockfall: source = base.path_join("../P5-07-R6/traps/rockfall/slot_1.json")
	if DirAccess.make_dir_recursive_absolute(output) != OK or DirAccess.copy_absolute(source, output.path_join("slot_1.json")) != OK:
		_fail("Missing sample " + source)
		return
	var prefs := FileAccess.open(output.path_join("desktop.json"), FileAccess.WRITE)
	if not prefs:
		_fail("Cannot write test preferences")
		return
	var settings := {"Language": "zhs", "Zoom": 2, "Follow": 4, "MusicMuted": true}
	if variant in ["still", "rockfall-still"]: settings.ScreenShake = 0
	prefs.store_string(JSON.stringify(settings))
	prefs.close()
	var page := await _open_test_slot(output)
	if not page: return
	await create_timer(.6).timeout
	if slam:
		if not await _play_sewer_route(page, true, GOO_CHARGE + 1, GOO_CHARGE + 1): return
		await create_timer(.4).timeout
	if not await _shot("before"): return
	var canvas := page.get_node("DungeonCanvas")
	var hp := page.find_child("HpLabel", true, false) as Label
	if rockfall:
		if await _check_rockfall(page, canvas, hp, variant == "rockfall"):
			await _finish(variant)
		return
	var shield := page.find_child("ShieldBar", true, false) as TextureRect
	var log_label := page.find_child("GameLogLabel", true, false) as RichTextLabel
	var start_log := log_label.text
	var start_pos := hp.global_position
	var start_hp := hp.text
	var expected := ["11/20", "7/20", "7/20", "2/20"]
	var colors := [0, 24, 24, 85]
	if variant == "shield":
		expected = ["11/20", "11+1/20", "11+1/20", "7/20"]
		colors = [0, 0, 0, 31]
	var seen := -1
	var hit := false
	await _sewer_key(KEY_KP_5)
	for frame in 600:
		await process_frame
		var offset: Vector2 = canvas.get("ShakeOffset")
		var flash := page.get_node_or_null("DamageFlash") as ColorRect
		var red := flash.color.r8 if flash and flash.visible else 0
		var count: int = canvas.get("ActivePopupCount")
		if hp.global_position != start_pos or offset != Vector2.ZERO:
			_fail("Unexpected motion of status pane or map: %s at %s" % [offset, hp.text])
			return
		if page.get("IsPresenting") and log_label.text != start_log:
			_fail("The log revealed the turn before its final hit")
			return
		if slam:
			if hp.text == start_hp:
				if red > 0 or count != 0:
					_fail("Warning during windup")
					return
				continue
			if not hit:
				# 猛击 22→9 的红通道为 61，随后 9→8 不足以再次触发闪光。
				if start_hp != "22/25" or hp.text != "8/25" or red != 61 or count != 4:
					_fail("Bad slam impact %s red=%d" % [hp.text, red])
					return
				hit = true
				if not await _shot("impact"): return
			if flash and flash.color.a < .6: break
			continue
		var stage := count - 1 if count > 0 and variant == "shield" else count
		if stage != seen:
			print("P507 beat ", stage, " hp=", hp.text, " red=", red, " popups=", count)
			if stage != seen + 1 or stage > 3 or hp.text != expected[stage] or red != colors[stage] or shield.visible != hp.text.contains("+"):
				_fail("Unexpected attack, shield or warning at beat %d" % stage)
				return
			seen = stage
			if not await _shot("beat-" + str(stage)): return
		if stage == 3: break
	if slam:
		# Goo.damageRoll 在 attackProc 检查震屏前已消耗蓄力。
		if not hit:
			_fail("Missing charged hit")
			return
		print("P507 slam peak 0 hp=", hp.text)
	elif seen != 3 or not await _check_state(page, 1, 706):
		_fail("Missing combat beats")
		return
	await create_timer(1.15).timeout
	if page.get_node("DamageFlash").visible or canvas.get("ActivePopupCount") != 0 or page.get("IsPresenting") or canvas.get("ShakeOffset") != Vector2.ZERO:
		_fail("Combat effects survived the fade")
		return
	if not await _shot("settled"): return
	await _finish(variant)


func _check_rockfall(page: Node, canvas: Node, hp: Label, enabled: bool) -> bool:
	if not await _check_state(page, 1, 1015): return false
	var start := hp.global_position
	await _click_control(_find_button(page, "Items2"))
	await _wait_frames(12)
	await _click_control(_find_button(page, "ActionThrow"))
	await _wait_frames(12)
	if not page.get("IsAimingMode"):
		_fail("Stone targeting did not start")
		return false
	await _tap(canvas.CellCenter(895))
	var peak := 0.0
	var timer := create_timer(1.8)
	while timer.time_left > 0:
		await process_frame
		var offset: Vector2 = canvas.get("ShakeOffset")
		var distance := maxf(absf(offset.x), absf(offset.y))
		if hp.global_position != start or distance > 12 or (not enabled and distance > 0):
			_fail("Wrong HUD or rockfall displacement: %s" % offset)
			return false
		if distance > peak:
			if peak == 0 and not await _shot("shake"): return false
			peak = distance
	if not await _check_state(page, 2, 1015): return false
	if (peak > 0) != enabled or canvas.get("ShakeOffset") != Vector2.ZERO or hp.text != "40/40":
		_fail("Missing or stale rockfall motion, or unexpected damage")
		return false
	print("P507 rockfall peak ", peak, " hp=", hp.text)
	return await _shot("settled")


func _finish(variant: String) -> void:
	current_scene.queue_free()
	await _wait_frames(12)
	print("P507 BEATS PASS ", variant)
	quit(0)
