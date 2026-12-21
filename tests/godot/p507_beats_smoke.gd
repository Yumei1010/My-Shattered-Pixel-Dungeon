extends "res://tests/godot/p507_combat_smoke.gd"


func _run() -> void:
	var variant := OS.get_cmdline_user_args()[0].trim_prefix("--")
	var slam := variant in ["shake", "still"]
	if not slam and variant not in ["multi", "shield"]:
		_fail("Expected --multi, --shield, --shake or --still")
		return
	var base := ProjectSettings.globalize_path("res://artifacts/p5/P5-07-R8/")
	output = base.path_join("check-" + variant)
	var source := base.path_join("../P5-07-R7/slam" if slam else "samples/" + variant).path_join("slot_1.json")
	if DirAccess.make_dir_recursive_absolute(output) != OK or DirAccess.copy_absolute(source, output.path_join("slot_1.json")) != OK:
		_fail("Missing sample " + source)
		return
	var prefs := FileAccess.open(output.path_join("desktop.json"), FileAccess.WRITE)
	if not prefs:
		_fail("Cannot write test preferences")
		return
	var settings := {"Language": "zhs", "Zoom": 2, "Follow": 4, "MusicMuted": true}
	if variant == "still": settings.ScreenShake = 0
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
	var peak := 0.0
	var hit := false
	await _sewer_key(KEY_KP_5)
	for frame in 600:
		await process_frame
		var offset: Vector2 = canvas.get("ShakeOffset")
		var flash := page.get_node_or_null("DamageFlash") as ColorRect
		var red := flash.color.r8 if flash and flash.visible else 0
		var count: int = canvas.get("ActivePopupCount")
		if hp.global_position != start_pos or (variant != "shake" and offset != Vector2.ZERO):
			_fail("Unexpected motion of status pane or map")
			return
		if page.get("IsPresenting") and log_label.text != start_log:
			_fail("The log revealed the turn before its final hit")
			return
		if slam:
			if hp.text == start_hp:
				if offset != Vector2.ZERO or red > 0 or count != 0:
					_fail("Warning or camera shake during windup")
					return
				continue
			if not hit:
				# 猛击 22→9 的红通道为 61，随后 9→8 不足以再次触发闪光。
				if start_hp != "22/25" or hp.text != "8/25" or red != 61 or count != 4:
					_fail("Bad slam impact %s red=%d" % [hp.text, red])
					return
				hit = true
				if not await _shot("impact"): return
			var distance := maxf(absf(offset.x), absf(offset.y))
			if distance > peak:
				peak = distance
				if not await _shot("shake"): return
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
		print("P507 peak ", peak, " hp=", hp.text)
		if not hit or (variant == "shake" and peak <= 0) or peak > 12 or canvas.get("ShakeOffset") != Vector2.ZERO:
			_fail("Missing, excessive or stale camera shake")
			return
	elif seen != 3 or not await _check_state(page, 1, 706):
		_fail("Missing combat beats")
		return
	await create_timer(1.15).timeout
	if page.get_node("DamageFlash").visible or canvas.get("ActivePopupCount") != 0 or page.get("IsPresenting"):
		_fail("Combat effects survived the fade")
		return
	if not await _shot("settled"): return
	current_scene.queue_free()
	await _wait_frames(12)
	print("P507 BEATS PASS ", variant)
	quit(0)
