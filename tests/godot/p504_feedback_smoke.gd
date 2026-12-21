extends "res://tests/godot/p502_hud_smoke.gd"


func _run() -> void:
	var args := OS.get_cmdline_user_args()
	var near := "--near" in args
	var folder := ProjectSettings.globalize_path("res://artifacts/p5/" + ("P5-04/near" if near else "P5-03/test"))
	var page := await _open_test_slot(folder)
	if not page or not await _check_state(page, 0, 1037): return
	var dock := page.get_node("DungeonHud/Dock") as Control
	var quick := _find_button(page, "QuickSlotButton_1")
	await _sewer_key(KEY_1)
	await _sewer_key(KEY_1)
	for frame in 240:
		await process_frame
		if page.get("FlyingProjectiles") == 1: break
	var launch := Time.get_ticks_usec()
	print("P504 launch=", launch, " displayed=", page.get("DisplayedTurn"), " authoritative=", page.get("LiveTurnCount"))
	if page.get("FlyingProjectiles") != 1 or not page.get("IsPresenting") or dock.modulate.a >= 1:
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
		if page.get("IsPresenting") or page.get("FlyingProjectiles") or page.get("RegisteredEventHandlerCount"):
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
	_press_now(KEY_KP_5)
	var pos := quick.get_global_rect().get_center()
	_button(pos, true)
	_button(pos, false)
	if "--skip" in args:
		_press_now(KEY_SPACE)
		if page.get("IsPresenting") or page.get("FlyingProjectiles") or page.get("DisplayedTurn") != 1:
			_fail("Skipping must immediately reveal the result")
			return
	elif "--menu" in args:
		_press_now(KEY_ESCAPE)
		if not page.find_child("ResumeGameButton", true, false) or not page.get("IsPresenting"):
			_fail("Escape should show the menu while flight continues")
			return
	for frame in 240:
		await process_frame
		if not page.get("IsPresenting"): break
	var elapsed := Time.get_ticks_usec() - launch
	print("P504 release=", Time.get_ticks_usec(), " flight_us=", elapsed, " consumed=", consumed)
	if "--skip" not in args and Engine.time_scale == 1.0 and elapsed < 225000:
		_fail("Four tiles at 240 px/s arrived early")
		return
	if page.get("IsPresenting") or page.get("DisplayedTurn") != 1 or page.get("FlyingProjectiles") or dock.modulate != Color.WHITE:
		_fail("Result, flight cleanup or toolbar release missing")
		return
	if "--menu" in args:
		_press_now(KEY_ESCAPE)
		await _wait_frames(3)
	await create_timer(.35).timeout
	if page.get("LiveContentRevision") != revision or page.get("FeedbackItemConsumedCount") != consumed or consumed != 3:
		_fail("Repeated input submitted an extra operation or replayed feedback")
		return
	if page.get("LiveHeroMissileCount") != 2 or page.get("IsAimingMode") or page.get("LiveVisibleMobCount") != 0:
		_fail("Wrong throw result or stale target")
		return
	await _sewer_key(KEY_KP_5)
	if not await _wait_for_turn_at_least(page, 2, 300) or page.get("LiveTurnCount") != 2:
		_fail("First wait after release did not resolve once")
		return
	print("P504 FEEDBACK PASS ", args)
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
	for frame in 240:
		if not page.get("IsPresenting"): break
		if attack.is_visible_in_tree():
			_fail("Attack target exposed before the enemy finished its step")
			return
		if page.get("DisplayedTurn") == 1 and not page.get("FlyingProjectiles"):
			moving = true
		await process_frame
	if not moving or not attack.is_visible_in_tree() or page.get("LiveVisibleMobCount") != 1:
		_fail("Expected the rat to approach and activate the attack button")
		return
	await _click_control(attack)
	if not await _wait_for_turn_at_least(page, 2, 300) or page.get("LiveTurnCount") != 2:
		_fail("The restored attack button did not submit exactly one action")
		return
	print("P504 APPROACH PASS")
	quit(0)
