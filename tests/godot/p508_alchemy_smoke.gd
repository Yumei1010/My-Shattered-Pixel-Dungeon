extends "res://tests/godot/p508_inventory_smoke.gd"

var baseline: int


func _run() -> void:
	scenario = OS.get_cmdline_user_args()[0]
	dest = OS.get_environment("SPD_SAVE_DIR")
	page = await _open_test_slot(dest)
	if not page or not await _check_state(page, 0, 1037): return
	baseline = int(page.get("SnapshotApplyCount"))
	if scenario != "catalyst-reload":
		await _tap(page.get_node("DungeonCanvas").call("CellCenter", 1038))
		if not await _wait("AlchemyPot"): return
		await _capture("bench")
	var ok: bool
	match scenario:
		"workbench": ok = await _workbench()
		"recipes": ok = await _recipes()
		"reserved": ok = await _reserved()
		"guide": ok = await _guide()
		"catalyst", "catalyst-reload": ok = await _paid()
		_: _fail("Missing alchemy scenario")
	if not ok: return
	if is_instance_valid(page) and not await _check_state(page, 0, 1037): return
	await _close_dungeon_sample("P508 PASS " + scenario)


func _wait(tag: String) -> bool:
	for i in 360:
		await process_frame
		var node := page.find_child(tag, true, false)
		if node and node.is_visible_in_tree() and not page.get("HasPendingIntentRequest"):
			await _wait_frames(2)
			return true
	_fail("Timed out waiting for " + tag)
	return false


func _select_action(tag: String) -> bool:
	if not await _wait(tag): return false
	var button := _btn(tag)
	if not _check(button != null and not button.disabled, "Enabled " + tag): return false
	await _click_control(button)
	await _wait_frames(3)
	return true


func _energy(amount: int, updates: int) -> bool:
	for i in 240:
		await process_frame
		var label := page.find_child("AlchemyEnergy", true, false) as Label
		if label and label.text == "能量：" + str(amount) and int(page.get("SnapshotApplyCount")) == baseline + updates:
			return _check(label.get_theme_font_size("font_size") == 9
					and label.get_theme_color("font_color").to_html(false) == "44ccff",
					"Energy %d after %d updates" % [amount, updates])
	_fail("Wrong energy or payment count, expected %d after %d updates" % [amount, updates])
	return false


func _workbench() -> bool:
	if not await _energy(5, 0): return false
	var x := _btn("Ingredient0").global_position.x
	await _key(KEY_J)
	if not _check(_btn("Ingredient0").global_position.x == x - 150 and _btn("AlchemyPage2").disabled,
			"Side guide shifts work area and masks locked pages"): return false
	await _capture("manual")
	await _key(KEY_F)
	if not await _wait("Material22"): return false
	if not _check(_btn("BagSlot0").disabled and not _btn("Material22").disabled, "Equipped items blocked in picker"): return false
	await _capture("mask")
	if not await _select_action("Material22"): return false
	if not await _wait("Brew_stewed_meat_one_meat"): return false
	await _hold(_btn("Ingredient0"))
	if not await _wait("ItemPopupLayer"): return false
	var title := page.find_child("ItemPopupLayer", true, false).find_child("Title", true, false) as Label
	if not _check(not title.text.contains("x4")
			and title.global_position.x < 480, "One ingredient in centered details"): return false
	await _capture("inspect")
	await _key(KEY_ESCAPE)
	if not await _select_action("Ingredient0") or not await _wait("Material22"): return false
	await _key(KEY_ESCAPE)
	if not _check(_btn("ClearIngredients").disabled and not page.find_child("Brew_stewed_meat_one_meat", true, false),
			"Replacing releases first, cancel stays empty"): return false
	await _key(KEY_I)
	if not await _select_action("Material22") or not await _wait("Brew_stewed_meat_one_meat"): return false
	await _key(KEY_C)
	if not await _energy(4, 1): return false
	if not _check(_btn("Output0").tooltip_text.contains("肉") and not _btn("RepeatIngredients").disabled,
			"Cooked output and repeat available"): return false
	await create_timer(.45).timeout
	await _capture("cooked")
	await create_timer(2.3).timeout
	await _capture("settled")
	await _key(KEY_R)
	if not await _wait("Brew_stewed_meat_one_meat"): return false
	await _capture("repeat")
	await _key(KEY_ESCAPE)
	if not _check(_btn("ClearIngredients").disabled, "Back clears materials before exit"): return false
	await _key(KEY_F)
	if not await _select_action("Material20") or not await _wait("Brew_trinket_catalyst"): return false
	if not _check(_btn("Brew_trinket_catalyst").disabled, "Unaffordable recipe disabled"): return false
	await _key(KEY_ENTER)
	if not await _energy(4, 1): return false
	await _capture("insufficient")
	await _key(KEY_X)
	if not await _select_action("EnergySource21") or not await _wait("Energize21_1"): return false
	await _capture("convert")
	await _key(KEY_ESCAPE)
	if not await _select_action("EnergySource21") or not await _select_action("Energize21_1"): return false
	if not await _energy(10, 2) or not await _wait("EnergySource21"): return false
	await _key(KEY_ENTER)
	if not _check(not page.find_child("TrinketChoice", true, false), "No craft under picker"): return false
	await _key(KEY_ESCAPE)
	if not await _wait("Brew_trinket_catalyst"): return false
	await _capture("restored")
	await _key(KEY_ENTER)
	if not await _energy(4, 3) or not await _choose(): return false
	if not await _energy(4, 4): return false
	await _capture("trinket")
	if not await _select_action("CloseToolkit"): return false
	var data := await _saved()
	if not data: return false
	var hero: Dictionary = data.dungeon.hero
	return _check(hero.alchemyEnergy == 4 and hero.alchemy.sequence == 4 and not hero.alchemy.choice
			and _count(hero, "stewed_meat") == 1 and _count(hero, "mystery_meat") == 3
			and _count(hero, "scroll_recharging") == 1 and hero.identifiedTypes.has("scroll_recharging")
			and _count(hero, "trinket_catalyst") == 0, "Inventory and fees 5 to 4 to 10 to 4")


func _count(hero: Dictionary, id: String) -> int:
	var count := 0
	for item in hero.backpack:
		if item.definitionId == id: count += int(item.quantity)
	return count


func _saved() -> Dictionary:
	if not await _check_state(page, 0, 1037): return {}
	if not await _select_action("PauseMenuButton") or not await _select_action("SaveAndReturnButton"): return {}
	if not await _wait_for_scene_name("TitlePage", 360): return {}
	var data: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(dest.path_join("slot_1.json")))
	if not _check(data.run.simulationNow == 0 and data.dungeon.turnCount == 0, "No time spent"): return {}
	return data


func _choose() -> bool:
	if not await _wait("TrinketChoice"): return false
	if not _paid_bench(): return false
	await _capture(scenario + "-choices")
	var titles: Array = []
	for i in 4:
		var button := _btn("Trinket" + str(i))
		if not _check(button.global_position.y == _btn("Trinket0").global_position.y
				and not titles.has(button.tooltip_text), "Four distinct candidates in a row"): return false
		titles.append(button.tooltip_text)
	await _key(KEY_ESCAPE)
	await _tap(Vector2(72, 85))
	if not await _select_action("Trinket0") or not await _select_action("BackToTrinkets"): return false
	if not _check(_btn("Trinket3").tooltip_text == titles[3], "Back retains fourth candidate"): return false
	if not await _select_action("Trinket3"): return false
	await _capture(scenario + "-preview")
	if not await _select_action("ConfirmTrinket"): return false
	if not await _check_state(page, 0, 1037): return false
	return _check(not page.find_child("TrinketChoice", true, false), "Exactly one trinket confirmed")


func _paid_bench() -> bool:
	var ingredient := _btn("Ingredient0")
	var arrow := page.find_child("Brew_trinket_catalyst", true, false) as Button
	return _check(not ingredient.tooltip_text.is_empty() and ingredient.disabled and arrow != null and arrow.disabled
			and not page.find_child("Brew_empty", true, false), "Paid catalyst is visible but cannot be brewed twice")


func _paid() -> bool:
	if scenario == "catalyst-reload":
		var before: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(dest.path_join("slot_1.json")))
		var fourth: String = before.dungeon.hero.alchemy.choice.fourth
		if not await _choose(): return false
		for i in 240:
			await process_frame
			var data = JSON.parse_string(FileAccess.get_file_as_string(dest.path_join("slot_1.json")))
			if data and data.dungeon.hero.alchemy.sequence == 2:
				var hero: Dictionary = data.dungeon.hero
				return _check(hero.get("alchemyEnergy", 0) == 0 and not hero.alchemy.choice and _count(hero, fourth) == 1
						and _count(hero, "trinket_catalyst") == 0 and not page.find_child("AlchemyPot", true, false),
						"Fourth saved option with no second payment")
		_fail("No save after trinket choice")
		return false
	await _key(KEY_I)
	if not await _select_action("Material20") or not await _select_action("Brew_trinket_catalyst"): return false
	if not await _wait("TrinketChoice"): return false
	if not _paid_bench(): return false
	var original := _btn("Trinket0").tooltip_text
	if not await _select_action("Trinket1"): return false
	await _key(KEY_ESCAPE)
	await _key(KEY_ESCAPE)
	if not _check(_btn("Trinket0").tooltip_text == original, "Paid selection cannot be abandoned"): return false
	await _capture("paid")
	for i in 240:
		await process_frame
		var data = JSON.parse_string(FileAccess.get_file_as_string(dest.path_join("slot_1.json")))
		if data and data.dungeon.hero.get("alchemy", {}).get("choice"):
			var hero: Dictionary = data.dungeon.hero
			return _check(hero.get("alchemyEnergy", 0) == 0 and hero.alchemy.sequence == 1 and _count(hero, "trinket_catalyst") == 1,
					"Paid state saved while candidates open")
	_fail("No save after payment")
	return false


func _reserved() -> bool:
	await _key(KEY_F)
	if not await _select_action("Material21") or not await _wait("Brew_scroll_to_stone"): return false
	await _key(KEY_X)
	if not await _wait("EnergySource21"): return false
	await _hold(_btn("EnergySource21"))
	if not await _wait("ItemPopupLayer"): return false
	var title := page.find_child("ItemPopupLayer", true, false).find_child("Title", true, false) as Label
	if not _check(title.text.contains("x2"), "Details exclude the reserved scroll"): return false
	await _key(KEY_ESCAPE)
	if not await _select_action("EnergySource21") or not await _wait("Energize21_2"): return false
	if not _check(_btn("Energize21_1") != null and not page.find_child("Energize21_3", true, false),
			"Only one or both unreserved scrolls can be converted"): return false
	await _capture("options")
	if not await _select_action("Energize21_2") or not await _energy(18, 1): return false
	if not await _wait("InventoryWindow"): return false
	if not _check(not page.find_child("EnergySource21", true, false), "Reserved item hidden after conversion"): return false
	await _key(KEY_ESCAPE)
	if not await _select_action("Brew_scroll_to_stone") or not await _energy(18, 2): return false
	await _capture("crafted")
	if not await _select_action("CloseToolkit"): return false
	var data := await _saved()
	if not data: return false
	var hero: Dictionary = data.dungeon.hero
	return _check(_count(hero, "scroll_recharging") == 0 and _count(hero, "stone_of_shock") == 2
			and hero.alchemy.sequence == 2 and hero.alchemyEnergy == 18, "Reserved scroll crafted exactly once")


func _recipes() -> bool:
	await _key(KEY_F)
	if not await _select_action("Material21") or not await _wait("Brew_scroll_to_exotic"): return false
	if not _check(not _btn("Brew_scroll_to_stone").disabled and not _btn("Brew_scroll_to_exotic").disabled
			and _btn("Output0").tooltip_text == "未知符石", "Two valid recipes, hidden result"): return false
	await _capture("multiple")
	await _key(KEY_C)
	await _key(KEY_ENTER)
	if not await _energy(6, 0): return false
	await _key(KEY_ESCAPE)
	await _key(KEY_X)
	if not await _select_action("EnergySource21") or not await _select_action("Energize21_2"): return false
	if not await _energy(18, 1) or not await _wait("InventoryWindow"): return false
	if not _check(not page.find_child("EnergySource21", true, false), "Whole stack removed from picker"): return false
	await _key(KEY_ESCAPE)
	await _key(KEY_I)
	if not await _select_action("Material22") or not await _wait("Brew_stewed_meat_one_meat"): return false
	await _key(KEY_ENTER)
	return await _energy(17, 2)


func _guide() -> bool:
	if not await _select_action("AlchemyGuide"): return false
	for i in [0, 1, 3, 4, 5, 6, 7, 8, 2]:
		if not await _select_action("AlchemyPage" + str(i)) or not await _wait("GuideText"): return false
		if not _check(page.find_child("GuideText", true, false).text.length() > 0, "Unlocked guide body"): return false
		if i == 4:
			var hidden := 0
			for j in 12:
				var slot := _btn("GuideInput%d_0" % j)
				if slot.disabled and slot.tooltip_text.is_empty() and _btn("GuideProduct" + str(j)).disabled:
					hidden += 1
				if not _check(_btn("GuideRecipe" + str(j)).disabled, "No identified scroll available"): return false
			if not _check(hidden == 10, "Only two known types have identity hints"): return false
		if i == 6:
			if not _check(not _btn("GuideRecipe0").disabled and _btn("GuideRecipe1").disabled,
					"Missile available without a wand"): return false
	var cost := page.find_child("GuideCost2", true, false) as Label
	var digits := cost.get_theme_font("font") as FontFile
	if not _check(digits and digits.fixed_size == 8 and cost.get_theme_constant("outline_size") == 0,
			"Bitmap recipe cost without a second outline"): return false
	if not _check(_btn("GuideRecipe0").position.y == _btn("GuideRecipe1").position.y
			and _btn("GuideRecipe0").get_parent() == _btn("GuideRecipe1").get_parent()
			and _btn("GuideRecipe2").get_parent() != _btn("GuideRecipe1").get_parent()
			and cost.text == "2", "Food layout and cost"): return false
	await _capture("guide-food")
	for item in ["GuideInput2_0", "GuideProduct2"]:
		if not await _select_action(item) or not await _wait("DismissOutput"): return false
		if not await _select_action("DismissOutput"): return false
		if not _check(_btn("ClearIngredients").disabled, "Inspect without adding ingredients"): return false
	if not await _select_action("GuideRecipe2") or not await _wait("Brew_stewed_meat_three_meat"): return false
	await _capture("guide-filled")
	if not _check(not _btn("GuideRecipe0").disabled and _btn("GuideRecipe1").disabled and _btn("GuideRecipe2").disabled,
			"Three reserved units leave only one for guide recipes"): return false
	if not await _energy(5, 0): return false
	if not await _select_action("Brew_stewed_meat_three_meat") or not await _energy(3, 1): return false
	if not _check(not _btn("RepeatIngredients").disabled, "Repeat when one of three units remains"): return false
	await _key(KEY_R)
	if not await _wait("Brew_stewed_meat_one_meat") or not await _energy(3, 1): return false
	if not _check(not _btn("ClearIngredients").disabled and _btn("RepeatIngredients").disabled
			and _btn("GuideRecipe0").disabled,
			"Repeat fills the remaining unit once"): return false
	await _capture("guide-partial")
	await _key(KEY_ESCAPE)
	if not _check(not _btn("GuideRecipe0").disabled, "Guide sees the cleared unit again"): return false
	await _key(KEY_J)
	await _key(KEY_ESCAPE)
	var data := await _saved()
	if not data: return false
	var hero: Dictionary = data.dungeon.hero
	return _check(_count(hero, "stewed_meat") == 3 and _count(hero, "mystery_meat") == 1, "Guide selection charged three units")
