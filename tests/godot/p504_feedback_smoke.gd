extends "res://tests/godot/p502_hud_smoke.gd"


func _toolbar_matches(dock: Control, quick: Button, locked: bool) -> bool:
	var toolbar := dock.get_node("DesktopToolbar")
	for tool in ["SearchToolButton", "WaitToolButton", "BackpackToolButton"]:
		var icon := toolbar.get_node(tool + "/Icon") as TextureRect
		if not is_equal_approx(icon.self_modulate.a, 0.4 if locked else 1.0) \
				or toolbar.get_node(tool + "/Base").self_modulate != Color.WHITE:
			return false
	return dock.modulate == Color.WHITE and quick.modulate == Color.WHITE \
			and is_equal_approx(quick.get_node("Glyph").self_modulate.a, 0.3 if locked else 1.0) \
			and is_equal_approx(quick.get_node("Badge").self_modulate.a, 0.3 if locked else 1.0)


func _run() -> void:
	var args := OS.get_cmdline_user_args()
	var near := "--near" in args
	var skip := "--skip" in args or "--skip-pad" in args
	var folder := ProjectSettings.globalize_path("res://artifacts/p5/" + ("P5-04/near" if near else "P5-03/test"))
	if "--save" in args:
		var dest := ProjectSettings.globalize_path("res://artifacts/p5/P5-04/flight-save")
		DirAccess.make_dir_recursive_absolute(dest)
		for file in ["slot_1.json", "desktop.json"]:
			if DirAccess.copy_absolute(folder.path_join(file), dest.path_join(file)) != OK:
				_fail("Could not prepare isolated flight save")
				return
		folder = dest
	var page := await _open_test_slot(folder)
	if not page or not await _check_state(page, 0, 1037): return
	var dock := page.get_node("DungeonHud/Dock") as Control
	var quick := _find_button(page, "QuickSlotButton_1")
	var canvas := page.get_node("DungeonCanvas")
	if skip:
		canvas.FocusCell(1039)
	var origin: Vector2 = canvas.CellCenter(1037)
	await _sewer_key(KEY_1)
	await _sewer_key(KEY_1)
	if "--early-menu" in args:
		if not page.get("HasPendingIntentRequest"):
			_fail("Expected the throw request to be pending")
			return
		_press_now(KEY_ESCAPE)
	for frame in 240:
		await process_frame
		if page.get("FlyingProjectiles") == 1: break
	var launch := Time.get_ticks_usec()
	print("P504 launch=", launch, " displayed=", page.get("DisplayedTurn"), " authoritative=", page.get("LiveTurnCount"))
	if page.get("FlyingProjectiles") != 1 or not page.get("IsPresenting") or not _toolbar_matches(dock, quick, true):
		_fail("Flight missing or toolbar active at launch")
		return
	if page.get("LiveTurnCount") != 1 or page.get("DisplayedTurn") != 0 or page.get("IsAimingMode"):
		_fail("Impact leaked before landing or aim still active")
		return
	var consumed: int = page.get("FeedbackItemConsumedCount")
	var revision: int = page.get("LiveContentRevision")
	if near:
		await _verify_approach(page)
		return
	if "--exit" in args:
		root.remove_child(page)
		if page.get("IsPresenting") or page.get("FlyingProjectiles") or page.get("RegisteredEventHandlerCount") \
				or not _toolbar_matches(dock, quick, false):
			_fail("A detached page retained playback or subscriptions")
			return
		for child in page.get_children():
			if child is AudioStreamPlayer and child.playing:
				_fail("Audio kept playing across exit")
				return
		page.queue_free()
		await create_timer(.45).timeout
		print("P504 EXIT PASS")
		quit(0)
		return
	if "--early-menu" not in args:
		# KP 5 和空格已绑定同一个等待动作。用方向键检查无关输入仍被拦下。
		_press_now(KEY_KP_6)
		var pos := quick.get_global_rect().get_center()
		_button(pos, true)
		_button(pos, false)
	if "--save" in args:
		_press_now(KEY_ESCAPE)
		await _wait_frames(2)
		if not page.get("FlyingProjectiles"):
			_fail("Save missed the flight window")
			return
		await _click_control(_find_button(page, "SaveAndReturnButton"))
		if not await _wait_for_scene_name("TitlePage", 300): return
		page = await _open_test_slot(folder)
		if not page or not await _check_state(page, 1, 1037): return
		if page.get("LiveHeroMissileCount") != 2 or page.get("FlyingProjectiles") or page.get("FeedbackItemConsumedCount"):
			_fail("Flight save lost the turn or replayed its feedback")
			return
		await _finish_feedback("P504 FLIGHT SAVE PASS")
		return
	if skip:
		if canvas.CellCenter(1037) != origin:
			_fail("Camera moved before skip")
			return
		_press_now(KEY_KP_5 if "--skip-pad" in args else KEY_SPACE)
		if canvas.CellCenter(1037) != origin:
			_fail("Skipping a stationary throw recentered the panned camera")
			return
		if page.get("IsPresenting") or page.get("FlyingProjectiles") or page.get("DisplayedTurn") != 1:
			_fail("Skipping must immediately reveal the result")
			return
	elif "--menu" in args or "--early-menu" in args:
		if "--menu" in args: _press_now(KEY_ESCAPE)
		if not page.find_child("DungeonSettingsButton", true, false) or not page.get("IsPresenting"):
			_fail("Escape should show the menu while flight continues")
			return
	for frame in 240:
		await process_frame
		if not page.get("IsPresenting"): break
	var elapsed := Time.get_ticks_usec() - launch
	print("P504 release=", Time.get_ticks_usec(), " flight_us=", elapsed, " consumed=", consumed)
	if not skip and Engine.time_scale == 1.0 and elapsed < 225000:
		_fail("Four tiles at 240 px/s arrived early")
		return
	if page.get("IsPresenting") or page.get("DisplayedTurn") != 1 or page.get("FlyingProjectiles") \
			or not _toolbar_matches(dock, quick, false):
		_fail("Result, flight cleanup or toolbar release missing")
		return
	if "--menu" in args or "--early-menu" in args:
		_press_now(KEY_ESCAPE)
		await _wait_frames(3)
	await create_timer(.35).timeout
	# 投石、命中、巨鼠死亡、获得经验。跳过只缩短画面时间，四条反馈均只消费一次。
	var xp := page.find_child("ExpLabel", true, false) as Label
	if page.get("LiveContentRevision") != revision or page.get("FeedbackItemConsumedCount") != consumed or consumed != 4:
		_fail("Repeated input submitted an extra operation or replayed feedback")
		return
	if not xp or xp.text != "1/10":
		_fail("Expected one experience point for the defeated rat")
		return
	if page.get("LiveHeroMissileCount") != 2 or page.get("IsAimingMode") or page.get("LiveVisibleMobCount") != 0:
		_fail("Wrong throw result or stale target")
		return
	await _sewer_key(KEY_KP_5)
	if not await _wait_for_turn_at_least(page, 2, 300) or page.get("LiveTurnCount") != 2:
		_fail("First wait after release did not resolve once")
		return
	await _finish_feedback("P504 FEEDBACK PASS " + str(args))


func _finish_feedback(message: String) -> void:
	current_scene.queue_free()
	await _wait_frames(12)
	print(message)
	quit(0)


func _press_now(code: Key) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.pressed = down
		root.push_input(event)


func _verify_approach(page: Node) -> void:
	var attack := _find_button(page, "AttackButton")
	var moving := false
	var inspect_frame := DisplayServer.get_name() != "headless"
	for frame in 240:
		if not page.get("IsPresenting"): break
		if attack.is_visible_in_tree():
			_fail("Attack target exposed before the enemy finished its step")
			return
		if page.get("DisplayedTurn") == 1 and not page.get("FlyingProjectiles"):
			if not moving and inspect_frame:
				# process_frame 时上一帧已绘制命中。多等一帧可能越过 50 ms 白闪。
				# 受击瞬间鼠已换格。检查画面中的身体白闪，避开上方的伤害数字与血条。
				var center: Vector2 = page.get_node("DungeonCanvas").CellCenter(1039)
				var frame_image := root.get_texture().get_image()
				var white := 0
				for x in range(int(center.x) - 18, int(center.x) + 12):
					for y in range(int(center.y) - 10, int(center.y) + 4):
						var color := frame_image.get_pixel(x, y)
						if minf(color.r, minf(color.g, color.b)) > .9: white += 1
				print("P504 impact white pixels=", white, " center=", center)
				if white < 12:
					_fail("The approaching rat lost its hit flash")
					return
			moving = true
		await process_frame
	if not moving or not attack.is_visible_in_tree() or page.get("LiveVisibleMobCount") != 1:
		_fail("Expected the rat to approach and activate the attack button")
		return
	await _click_control(attack)
	if not await _wait_for_turn_at_least(page, 2, 300) or page.get("LiveTurnCount") != 2:
		_fail("The restored attack button did not submit exactly one action")
		return
	await _finish_feedback("P504 APPROACH PASS")
