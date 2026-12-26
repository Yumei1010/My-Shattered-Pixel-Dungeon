extends "res://tests/godot/p502_hud_smoke.gd"

const ALCHEMY := "res://artifacts/p5/P5-03-alchemy"
var dungeon: Node


func _run() -> void:
	var variant := "kit" if "--kit" in OS.get_cmdline_user_args() else ("paid" if "--paid" in OS.get_cmdline_user_args() else "pot")
	var folder := ProjectSettings.globalize_path(ALCHEMY)
	var saves := folder.path_join(variant)
	DirAccess.make_dir_recursive_absolute(saves)
	if DirAccess.copy_absolute(folder.path_join(variant + ".json"), saves.path_join("slot_1.json")) != OK:
		_fail("Prepare test slots with p503_alchemy.py")
		return
	dungeon = await _open_test_slot(saves)
	if not dungeon: return
	await _wait_frames(8)
	var baseline := int(dungeon.get("SnapshotApplyCount"))
	if variant == "pot":
		if not await _pot(baseline): return
	elif variant == "kit":
		if not await _actions(["Ingredient0", "Material20", "Brew_trinket_catalyst"]): return

	if not await _actions(["Trinket0", "BackToTrinkets"]): return
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(3)
	if not await _actions(["Trinket3", "ConfirmTrinket"]): return
	if variant != "paid":
		if not await _actions(["Ingredient0"]): return
		var energy := dungeon.find_child("AlchemyEnergy", true, false) as Label
		if not energy or not energy.text.ends_with("0+0" if variant == "kit" else "0"):
			_fail("Wrong alchemy energy after catalyst payment")
			return
		if dungeon.find_child("Material20", true, false):
			_fail("Paid catalyst was not consumed")
			return
		await _sewer_key(KEY_ESCAPE)
		await _wait_frames(4)
		if not await _actions(["CloseToolkit"]): return
	await _wait_frames(12)
	var expected := 1 if variant == "paid" else (3 if variant == "kit" else 4)
	if dungeon.get("SnapshotApplyCount") != baseline + expected or dungeon.get("LiveTurnCount") != 0:
		_fail("Unexpected alchemy submission count or time cost " + str(dungeon.get("SnapshotApplyCount")))
		return
	await _sewer_key(KEY_KP_4)
	if not await _wait_for_turn_at_least(dungeon, 1):
		_fail("Alchemy did not restore input")
		return
	await _close_dungeon_sample("P5-03 ALCHEMY PASS " + variant)


func _pot(baseline: int) -> bool:
	var canvas := dungeon.get_node("DungeonCanvas")
	var pot: Vector2 = canvas.call("CellCenter", 1038)
	await _tap(pot)
	if not await _actions(["Ingredient0", "Material20"]): return false
	var offer := _find_button(dungeon, "Brew_trinket_catalyst")
	if not offer or not offer.disabled:
		_fail("Unaffordable recipe enabled")
		return false
	await _click_control(offer)
	if not await _actions(["Ingredient1"]): return false
	if dungeon.find_child("Material20", true, false):
		_fail("Exhausted material still available")
		return false
	for i in 3:
		await _sewer_key(KEY_ESCAPE)
		await _wait_frames(3)
	if dungeon.find_child("Ingredient0", true, false) or dungeon.get("SnapshotApplyCount") != baseline:
		_fail("Cancelling selected materials spent a command")
		return false
	await _tap(pot)
	if not await _actions(["Ingredient0", "Material21"]): return false
	var unknown := _find_button(dungeon, "Brew_scroll_to_stone")
	if not unknown or unknown.tooltip_text != "未知符石":
		_fail("Recipe revealed an unidentified scroll")
		return false
	if not await _actions(["ClearIngredients", "Ingredient0", "F2", "Material22", "Ingredient1", "Material22"]): return false
	if dungeon.find_child("Brew_seed_to_potion", true, false):
		_fail("Seed potion offered with only two ingredients")
		return false
	if not await _actions(["Ingredient2", "Material22", "Brew_seed_to_potion"]): return false
	if not await _actions(["Ingredient0", "F1", "Material20", "EnergizeItem", "EnergySource21"]): return false
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(4)
	if not await _actions(["EnergySource21", "Energize21_1"]): return false
	for frame in 300:
		await process_frame
		if dungeon.find_child("InventoryWindow", true, false) and not dungeon.get("HasPendingIntentRequest"): break
	if not dungeon.find_child("InventoryWindow", true, false):
		_fail("Expected conversion to return to energy picker")
		return false
	await _sewer_key(KEY_ESCAPE)
	await _wait_frames(4)
	if not await _actions(["Brew_trinket_catalyst"]): return false
	return true


func _actions(keys: Array) -> bool:
	for key in keys:
		if key in ["F1", "F2"]:
			await _sewer_key(KEY_F1 if key == "F1" else KEY_F2)
			await _wait_frames(4)
			continue
		for i in 120:
			await process_frame
			if dungeon.find_child(key, true, false) != null: break
		var button := _find_button(dungeon, key)
		if not button: return false
		if button.disabled:
			_fail("Unexpected disabled action " + key)
			return false
		await _click_control(button)
		await _wait_frames(5)
	return true
