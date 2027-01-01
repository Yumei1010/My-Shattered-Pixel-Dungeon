extends "res://tests/godot/p508_inventory_smoke.gd"


func _run() -> void:
	scenario = OS.get_cmdline_user_args()[0]
	dest = OS.get_environment("SPD_SAVE_DIR")
	page = await _open_test_slot(dest)
	if not page or not await _check_state(page, 0, 1037): return
	pane = page.find_child("InventoryPane", true, false)
	prompt = pane.get_node("SelectionPrompt")
	if scenario != "paid-reload": await _key(KEY_3)
	if not await _wait_picker(): return
	if scenario in ["back", "swap"]:
		await _click_control(_btn("Items4"))
		if not _check(page.find_child("UpgradePreview", true, false) != null, "Spare armor preview"): return
		await _key(KEY_ESCAPE)
		if not await _wait_picker(): return
		await _key(KEY_ESCAPE)
		if not _check(not prompt.visible and not page.find_child("ScrollDiscardConfirm", true, false), "Known cancel"): return
		if scenario == "swap":
			if not await _swap(): return
		elif not await _save_and_check(0, 2): return
	else:
		await _capture("mask")
		if not _check(not _btn("Equipment1").disabled and not _btn("Items4").disabled
				and _btn("Items1").disabled and _btn("Items3").disabled, "Upgrade mask"): return
		await _key(KEY_ESCAPE)
		var confirm := page.find_child("ScrollDiscardConfirm", true, false)
		await _capture("confirm")
		if not _check(confirm != null, "Already paid"): return
		await _key(KEY_ESCAPE)
		await _tap(Vector2(250, 220))
		if not _check(is_instance_valid(confirm) and confirm.is_visible_in_tree() and page.get("LiveTurnCount") == 0,
				"Explicit choice required after Esc and outside click"): return
		if scenario in ["discard", "paid-reload"]:
			await _click_control(_btn("DiscardScroll"))
			if not await _save_and_check(1, 1): return
		else:
			await _click_control(_btn("KeepChoosing"))
			if not await _wait_picker(): return
			if scenario == "upgrade":
				if not await _upgrade(): return
			else:
				if not await _paid_save(): return
	await _close_dungeon_sample("P508 PASS " + scenario)


func _wait_picker() -> bool:
	for i in 360:
		await process_frame
		if _checking_selection(): return true
	_fail("Inventory picker never became active")
	return false


func _paid_save() -> bool:
	for i in 240:
		await process_frame
		var data = JSON.parse_string(FileAccess.get_file_as_string(dest.path_join("slot_1.json")))
		if data and data.dungeon.hero.get("pendingScroll"):
			return _check(data.dungeon.hero.backpack[3].quantity == 1 and data.dungeon.turnCount == 0, "Paid once at turn zero")
	_fail("No durable pending scroll")
	return false


func _upgrade() -> bool:
	await _click_control(_btn("Equipment1"))
	await _capture("preview")
	await _key(KEY_ESCAPE)
	if not await _wait_picker(): return false
	await _click_control(_btn("Equipment1"))
	for i in 2:
		for frame in 300:
			await process_frame
			if page.find_child("ConfirmUpgrade", true, false): break
		await _capture("upgrade" + str(i))
		if not _right_badge(page.find_child("CurrentLevel", true, false), "" if i == 0 else "+1", 11, 0): return false
		if not _right_badge(page.find_child("NextLevel", true, false), "+" + str(i + 1), 11, 0): return false
		await _click_control(_btn("ConfirmUpgrade"))
		if not await _check_state(page, i + 1, 1037): return false
	if not _check(not page.find_child("UpgradePreview", true, false) and not prompt.visible, "No third upgrade"): return false
	await _click_control(_btn("Equipment1"))
	await _click_control(_btn("ActionDetachSeal"))
	if not await _check_state(page, 2, 1037): return false
	await _capture("detached")
	await _click_control(_btn("Items3"))
	await _click_control(_btn("ActionEquip"))
	if not await _check_state(page, 3, 1037): return false
	await _capture("equipped")
	await _click_control(_btn("Items4"))
	await _click_control(_btn("ActionAffixSeal"))
	await _capture("seal")
	if not _check(_checking_selection() and not _btn("Equipment1").disabled and _btn("Items4").disabled, "Reattach mask"): return false
	await _key(KEY_ESCAPE)
	await _click_control(_btn("Items4"))
	await _click_control(_btn("ActionAffixSeal"))
	await _click_control(_btn("Equipment1"))
	if not await _check_state(page, 3, 1037): return false
	await _capture("final")
	return await _save_and_check(3, 0)


func _save_and_check(turn: int, remaining: int) -> bool:
	if not await _check_state(page, turn, 1037): return false
	await _click_control(_btn("PauseMenuButton"))
	await _click_control(_btn("SaveAndReturnButton"))
	if not await _wait_for_scene_name("TitlePage", 360): return false
	var data: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(dest.path_join("slot_1.json")))
	var hero: Dictionary = data.dungeon.hero
	var scrolls: Array = hero.backpack.filter(func(i): return i.definitionId == "scroll_upgrade")
	var qty: int = 0 if scrolls.is_empty() else int(scrolls[0].quantity)
	if not _check(qty == remaining and not hero.get("pendingScroll") and data.dungeon.turnCount == turn
			and data.run.simulationNow == (4 if scenario == "upgrade" else turn), "Saved scroll charge and time"): return false
	var worn: Dictionary = hero.equippedArmor
	if scenario == "upgrade":
		var old: Array = hero.backpack.filter(func(i): return i.itemId == 13)
		return _check(worn.itemId == 21 and worn.level == 1 and worn.seal.itemId == 14 and worn.seal.level == 1
				and old.size() == 1 and old[0].level == 1 and not old[0].get("seal"), "Two different cloth armors and one seal")
	return _check(worn.itemId == 13 and worn.level == 0 and worn.seal.itemId == 14 and worn.seal.level == 0,
			"Cancellation left armor and seal untouched")


func _swap() -> bool:
	await _click_control(_btn("Equipment1"))
	await _click_control(_btn("ActionDetachSeal"))
	if not await _check_state(page, 0, 1037): return false
	await _click_control(_btn("Items5"))
	await _click_control(_btn("ActionAffixSeal"))
	if not await _wait_picker(): return false
	await _key(KEY_ESCAPE)
	if not _check(not _checking_selection(), "Affix cancelled"): return false
	await _click_control(_btn("Items4"))
	await _click_control(_btn("ActionEquip"))
	if not await _check_state(page, 1, 1037): return false
	await _capture("swapped")
	if not _check(not page.find_child("UpgradePreview", true, false) and not _checking_selection(),
			"Picker closed after equipment moved"): return false
	await _click_control(_btn("PauseMenuButton"))
	await _click_control(_btn("SaveAndReturnButton"))
	if not await _wait_for_scene_name("TitlePage", 360): return false
	var data: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(dest.path_join("slot_1.json")))
	var hero: Dictionary = data.dungeon.hero
	var old: Array = hero.backpack.filter(func(i): return i.itemId == 13)
	var loose: Array = hero.backpack.filter(func(i): return i.itemId == 14)
	var stack: Array = hero.backpack.filter(func(i): return i.itemId == 20)
	return _check(hero.equippedArmor.itemId == 21 and hero.equippedArmor.level == 0 and not hero.equippedArmor.get("seal")
			and old.size() == 1 and old[0].level == 0 and not old[0].get("seal")
			and stack.size() == 1 and stack[0].quantity == 2 and loose.size() == 1 and loose[0].level == 0
			and data.run.simulationNow == 2 and not hero.get("pendingScroll"), "Reordered armor and seal unchanged after cancel")
