extends "res://tests/godot/p508_inventory_smoke.gd"


func _run() -> void:
	scenario = OS.get_cmdline_user_args()[0]
	dest = OS.get_environment("SPD_SAVE_DIR")
	page = await _open_test_slot(dest)
	var full := scenario == "ghost-full"
	if not page or not await _check_state(page, 122, 427): return
	await _tap(Vector2(448, 310))
	var parent := page.find_child("GhostReward", true, false)
	if not _check(parent != null and _btn("GhostWeapon").get_global_rect().end.x < _btn("GhostArmor").global_position.x,
			"Two rewards side by side"): return
	var bitmap := _btn("Equipment0").get_node("StrengthBadge").get_theme_font("font") as FontFile
	for key in ["GhostWeapon", "GhostArmor"]:
		var button := _btn(key)
		var badge := button.get_node_or_null("StrengthBadge") as Label
		if not _check(badge != null and bitmap != null and bitmap.fixed_size == 8
				and badge.get_theme_font("font") == bitmap and badge.get_theme_font_size("font_size") == 8
				and badge.get_theme_constant("outline_size") == 0 and badge.texture_filter == CanvasItem.TEXTURE_FILTER_NEAREST
				and badge.get_theme_color("font_color") == Color("ff8800")
				and badge.text == ("14?" if key == "GhostWeapon" else "12?")
				and badge.position.y == 2 and badge.get_rect().end.x == button.size.x - 2,
				key + " bitmap strength badge"): return
	await _capture("choices")
	for i in 3:
		var slot := "GhostWeapon" if i == 0 else "GhostArmor"
		await _click_control(_btn(slot))
		var preview := page.find_child("RewardPreview", true, false)
		if not _check(preview != null and preview.find_child("RewardTitle", true, false).text == ("双钗" if slot == "GhostWeapon" else "皮甲"),
				"Unidentified reward preview"): return
		if slot == "GhostWeapon":
			await _capture("weapon")
			await _click_control(_btn("CancelReward"))
		elif i == 1:
			await _capture("armor")
			await _key(KEY_ESCAPE)
		else:
			await _click_control(_btn("ConfirmReward"))
			break
		if not _check(parent.is_visible_in_tree() and not page.get("HasPendingIntentRequest")
				and page.get("LiveTurnCount") == 122 and not page.find_child("RewardPreview", true, false),
				"Preview cancellation returns to original rewards"): return
	var turn := 122 if full else 123
	if not await _check_state(page, turn, 427): return
	await _capture("reward")
	await _click_control(_btn("PauseMenuButton"))
	await _click_control(_btn("SaveAndReturnButton"))
	if not await _wait_for_scene_name("TitlePage", 360): return
	var data: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(dest.path_join("slot_1.json")))
	var hero: Dictionary = data.dungeon.hero
	var floor_data: Dictionary = data.dungeon.floors[-1]
	var rewards: Array = (hero.backpack + floor_data.items).filter(func(i): return int(i.itemId) in [22, 23])
	if not _check(hero.ghostQuestCompleted and data.run.simulationNow == turn and rewards.size() == 1
			and rewards[0].itemId == 23 and rewards[0].level == 1 and rewards[0].identified
			and rewards[0].get("cell", -1) == (426 if full else -1)
			and not floor_data.mobs.any(func(m): return m.kindId == "sad_ghost"), "One identified armor, ownership and time"): return
	await _close_dungeon_sample("P508 PASS " + scenario)
