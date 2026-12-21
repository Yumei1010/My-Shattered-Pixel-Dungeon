extends "res://tests/godot/p502_hud_smoke.gd"


func _run() -> void:
	var page := await _open_test_slot(ProjectSettings.globalize_path("res://artifacts/p5/P5-03/test"))
	if not page or not await _check_state(page, 0, 1037): return
	var quick := _find_button(page, "QuickSlotButton_1")
	var bag := _find_button(page, "Items2")
	var prompt := page.get_node("DungeonHud/ThrowPrompt") as Control
	var canvas := page.get_node("DungeonCanvas")
	if not _counts(page, 3, "5/20"): return
	await _click_control(bag, MOUSE_BUTTON_RIGHT)
	await _click_control(_find_button(page, "ActionThrow"))
	if not prompt.visible or not bag.get_node("AimSource").visible or quick.get_node("AimSource").visible or canvas.get("AimTargetCell") != 1041:
		_fail("Backpack source or enemy not highlighted")
		return
	await _sewer_key(KEY_ESCAPE)
	if prompt.visible or bag.get_node("AimSource").visible or canvas.get("AimTargetCell") != -1 or page.get("IsAimingMode"):
		_fail("Cancelled aim still visible")
		return
	if not await _check_state(page, 0, 1037) or not _counts(page, 3, "5/20"): return
	var mouse := "--mouse" in OS.get_cmdline_user_args()
	if mouse: await _click_control(quick)
	else: await _sewer_key(KEY_1)
	if not prompt.visible or not quick.get_node("AimSource").visible or bag.get_node("AimSource").visible or canvas.get("AimTargetCell") != 1041:
		_fail("Quick slot source or enemy not highlighted")
		return
	var enemy: Vector2 = canvas.call("CellCenter", 1041)
	if mouse: await _tap(enemy)
	else: await _sewer_key(KEY_1)
	if not await _check_state(page, 1, 1037) or not _counts(page, 2, "5/20"): return
	if quick.get_node("AimSource").visible or prompt.visible or canvas.get("AimTargetCell") != -1 or page.get("LiveVisibleMobCount") != 0:
		_fail("Expected the rat to die and both markers to disappear")
		return
	await _tap(enemy)
	if not await _check_state(page, 6, 1041) or not _counts(page, 3, "5/20"): return
	await _sewer_key(KEY_2)
	if not await _check_state(page, 7, 1041) or not _counts(page, 3, "4/20"): return
	print("P503 TARGET PASS mouse=", mouse)
	quit(0)


func _counts(page: Node, stones: int, water: String) -> bool:
	var badges := []
	for name in ["QuickSlotButton_1", "Items2", "QuickSlotButton_2", "Items3"]:
		badges.append(_find_button(page, name).get_node("Badge").text)
	if badges != [str(stones), str(stones), water, water] or page.get("LiveHeroMissileCount") != stones:
		_fail("Inconsistent item quantities " + str(badges))
		return false
	return true
