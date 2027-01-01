extends "res://tests/godot/p502_hud_smoke.gd"


func _run() -> void:
	var args := OS.get_cmdline_user_args()
	var variant := "test"
	for name in ["full", "convert", "multiple"]:
		if "--" + name in args:
			variant = name
	var page := await _open_test_slot(ProjectSettings.globalize_path("res://artifacts/p5/P5-03/" + variant))
	if not page or not await _check_state(page, 0, 1037): return
	if variant == "full":
		await _full(page)
		return
	if variant == "convert":
		await _convert(page)
		return
	if variant == "multiple":
		await _multiple(page)
		return
	var quick := _find_button(page, "QuickSlotButton_1")
	var bag := _find_button(page, "Items2")
	var prompt := page.get_node("DungeonHud/ThrowPrompt") as Control
	var canvas := page.get_node("DungeonCanvas")
	if not bag.get_global_rect().has_point(Vector2(610, 519)):
		_fail("First backpack slot must match the observed stone position")
		return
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
	if mouse:
		await _click_control(_find_button(page, "QuickSlotButton_2"))
		if not await _check_cancelled(page, 0, 1037, "5/20"): return
		await _click_control(quick)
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
	if not mouse:
		await _sewer_key(KEY_1)
		if not page.get("IsAimingMode") or canvas.get("AimTargetCell") != -1:
			_fail("Expected free aim without a target")
			return
		await _sewer_key(KEY_2)
		if not await _check_cancelled(page, 7, 1041, "4/20"): return
		await _sewer_key(KEY_E)
		if not page.get("IsExamining"):
			_fail("Expected examination")
			return
		await _sewer_key(KEY_2)
		if not await _check_cancelled(page, 7, 1041, "4/20"): return
	await _close_dungeon_sample("P503 TARGET PASS mouse=" + str(mouse))


func _multiple(page: Node) -> void:
	var canvas := page.get_node("DungeonCanvas")
	await _sewer_key(KEY_1)
	if page.get("LiveVisibleMobCount") != 2 or canvas.get("AimTargetCell") != 1041:
		_fail("Expected two rats with the nearer one selected")
		return
	await _tap(canvas.call("CellCenter", 1075))
	if not await _check_state(page, 1, 1037) or not _counts(page, 2, "5/20"): return
	await _sewer_key(KEY_1)
	var target: int = canvas.get("AimTargetCell")
	print("P503 second target ", target, " visible ", page.get("LiveVisibleMobCount"))
	if page.get("LiveVisibleMobCount") != 2 or target != 1075:
		_fail("The nearer rat replaced the manually attacked survivor")
		return
	await _sewer_key(KEY_1)
	if not await _check_state(page, 2, 1037): return
	await _close_dungeon_sample("P503 MULTIPLE PASS")


func _check_cancelled(page: Node, turn: int, cell: int, water: String) -> bool:
	if not await _check_state(page, turn, cell): return false
	if (page.get("IsAimingMode") or page.get("IsExamining")
			or page.get_node("DungeonHud/ThrowPrompt").visible
			or page.get_node("DungeonCanvas").get("AimTargetCell") != -1
			or _find_button(page, "QuickSlotButton_1").get_node("AimSource").visible):
		_fail("Switching quick slots left a selection active")
		return false
	return _counts(page, 3, water)


func _counts(page: Node, stones: int, water: String) -> bool:
	var badges := []
	for name in ["QuickSlotButton_1", "Items2", "QuickSlotButton_2", "Items0"]:
		badges.append(_find_button(page, name).get_node("Badge").text)
	if badges != [str(stones), str(stones), water, water] or page.get("LiveHeroMissileCount") != stones:
		_fail("Inconsistent item quantities " + str(badges))
		return false
	return true

func _actions(page: Node, actions: Array) -> bool:
	for key in actions:
		var btn := _find_button(page, key)
		if not btn or btn.disabled:
			_fail("Missing or disabled " + key)
			return false
		await _click_control(btn)
		await _wait_frames(5)
	return true


func _full(page: Node) -> void:
	var water := _find_button(page, "Overflow")
	if not water.visible or water.get_node("Badge").text != "5/20" or _find_button(page, "Items19").disabled:
		_fail("Full bag hid an item or waterskin")
		return
	for id in [20, 21, 22]:
		var tab := _find_button(page, "ExtraBag%d" % id)
		if not tab or not tab.visible or tab.get_global_rect().intersects(water.get_global_rect()):
			_fail("Extra bag hidden by overflow")
			return
	if not await _actions(page, ["Equipment0"]): return
	if not _find_button(page, "ActionUnequip").disabled:
		_fail("Full bag allowed unequip")
		return
	await _sewer_key(KEY_ESCAPE)
	if not await _actions(page, ["SeedPouch", "Items1", "ActionUnpack"]): return
	if not await _check_state(page, 0, 1037): return
	if _find_button(page, "Items1").get_node("Badge").text != "2":
		_fail("Rejected transfer lost the seed stack")
		return
	if not await _actions(page, ["MainBag", "Items19"]): return
	if not _find_button(page, "ActionEquip"): return
	await _close_dungeon_sample("P503 FULL PASS")


func _convert(page: Node) -> void:
	var prompt := page.find_child("SelectionPrompt", true, false) as Label
	if not await _actions(page, ["Items3", "ActionConvert"]): return
	if not prompt.is_visible_in_tree() or not _find_button(page, "Items3").disabled or _find_button(page, "Equipment0").disabled:
		_fail("Infusion did not filter bag targets.")
		return
	await _sewer_key(KEY_ESCAPE)
	if prompt.is_visible_in_tree():
		_fail("Cancelling infusion left the bag selection active.")
		return
	if not await _check_state(page, 0, 1037): return
	if not await _actions(page, ["Items3", "ActionConvert", "Equipment0"]): return
	if not await _check_state(page, 0, 1037): return
	if not await _actions(page, ["ConfirmUpgrade"]): return
	if not await _check_state(page, 1, 1037): return
	if not await _actions(page, ["Equipment0"]): return
	var title: String = page.find_child("ItemDetail", true, false).get_node("Body/Header/Title").text
	if not "+1" in title:
		_fail("Infusion did not upgrade weapon " + title)
		return
	await _sewer_key(KEY_ESCAPE)
	if not await _actions(page, ["Items3", "ActionDarts", "Items1", "TipAll21"]): return
	if not await _check_state(page, 2, 1037): return
	if not await _actions(page, ["MainBag", "Items3", "ActionDarts", "CleanAll"]): return
	if not await _check_state(page, 3, 1037): return
	if _find_button(page, "Items3").get_node("Badge").text != "4":
		_fail("Dart quantity changed")
		return
	await _close_dungeon_sample("P503 CONVERT PASS")
