extends "res://tests/godot/p502_hud_smoke.gd"

var page: Node
var dest: String
var scenario: String
var pane: Control
var prompt: Label


func _run() -> void:
	scenario = OS.get_cmdline_user_args()[0]
	dest = OS.get_environment("SPD_SAVE_DIR")
	page = await _open_test_slot(dest)
	if not page or not await _check_state(page, 1 if scenario == "holster-reload" else 0, 1037): return
	pane = page.find_child("InventoryPane", true, false)
	prompt = pane.get_node("SelectionPrompt")
	var ok: bool
	match scenario:
		"select": ok = await _select()
		"window": ok = await _window()
		"pages": ok = await _pages()
		"outfit": ok = await _outfit()
		"metal-pack", "metal-pack-reload": ok = await _pack_metal(scenario.ends_with("-reload"))
		"holster": ok = await _holster()
		"holster-reload": ok = await _reopen_holster()
		"liquid-metal", "liquid-metal-reload": ok = await _liquid_metal(scenario.ends_with("-reload"))
		"quick-bag": ok = await _quick_bag()
		"hold", "filled", "same-bind": ok = await _bind()
		"legacy", "edge": ok = await _edge()
		"cancel": ok = await _cancel()
		_: _fail("Missing inventory scenario")
	if not ok: return
	var turn := 1 if scenario.begins_with("holster") else 0
	if not await _check_state(page, turn, 1037): return
	await _capture("reloaded" if scenario.ends_with("-reload") else "done")
	if scenario == "holster" or scenario.begins_with("liquid-metal") or scenario.begins_with("metal-pack"):
		await _click_control(_btn("PauseMenuButton"))
		await _click_control(_btn("SaveAndReturnButton"))
		if not await _wait_for_scene_name("TitlePage", 360): return
	if scenario == "holster":
		var data: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(dest.path_join("slot_1.json")))
		var hero: Dictionary = data.dungeon.hero
		var stones: Array = hero.backpack.filter(func(i): return i.itemId == 17)
		if not _check(hero.quickSlots[3].itemId == 22 and hero.quickSlots[0].itemId == 17 and stones.size() == 1
				and stones[0].containerId == 22 and stones[0].quantity == 2, "Separate slots and contents saved"): return
	await _close_dungeon_sample("P508 PASS " + scenario)


func _capture(tag: String) -> void:
	await _wait_frames(4)
	if root.get_texture().get_image().save_png(dest.path_join(tag + ".png")) != OK:
		_fail("Cannot save " + tag)


func _check(value: bool, label: String) -> bool:
	print("P508 ", label, " ", value)
	if not value: _fail(label)
	return value


func _btn(tag: String) -> Button:
	return _find_button(page, tag)


func _key(code: int) -> void:
	await _sewer_key(code)
	await _wait_frames(5)


func _checking_selection() -> bool:
	return prompt.is_visible_in_tree() and not prompt.text.is_empty() and not pane.get_node("Coin").visible \
		and not pane.get_node("GoldLabel").visible and not page.find_child("InventoryWindow", true, false)


func _right_badge(badge: Label, text: String, top: int, inset: int) -> bool:
	var bitmap := _btn("Equipment0").get_node("StrengthBadge").get_theme_font("font") as FontFile
	return _check(badge != null and bitmap != null and bitmap.fixed_size == 8
			and badge.get_theme_font("font") == bitmap and badge.get_theme_font_size("font_size") == 8
			and badge.get_theme_constant("outline_size") == 0 and badge.texture_filter == CanvasItem.TEXTURE_FILTER_NEAREST
			and badge.text == text and badge.position.y == top and badge.position.x >= 0
			and badge.get_rect().end.x == badge.get_parent_control().size.x - inset,
			"Right-aligned bitmap badge '%s'" % text)


func _outfit() -> bool:
	await _click_control(_btn("Items3"))
	await _click_control(_btn("ActionOutfit"))
	await _capture("outfit")
	var weapon := _btn("ReclaimWeapon")
	var armor := _btn("ReclaimArmor")
	if not _right_badge(weapon.get_node_or_null("StrengthBadge"), ":9", 2, 2): return false
	if not _right_badge(weapon.get_node_or_null("UpgradeBadge"), "+1", 23, 2): return false
	if not _right_badge(armor.get_node_or_null("StrengthBadge"), "12?", 2, 2): return false
	if not _check(not armor.has_node("UpgradeBadge"), "Unknown armor level hidden"): return false
	await _key(KEY_ESCAPE)
	return _check(not page.find_child("ArtifactPicker", true, false), "Outfit closed without taking equipment")


func _check_badges(slot: Button) -> bool:
	var bitmap := pane.get_node("GoldLabel").get_theme_font("font") as FontFile
	if not bitmap or bitmap.fixed_size != 8:
		_fail("Expected the HUD bitmap font")
		return false
	for label in [slot.get_node("Badge"), slot.get_node("StrengthBadge"), slot.get_node("UpgradeBadge"),
			pane.get_node("EnergyCount")]:
		if label.get_theme_font("font") != bitmap or label.get_theme_font_size("font_size") != 8 \
				or label.get_theme_constant("outline_size") != 0:
			_fail("Expected bitmap counter in " + str(label.get_path()))
			return false
	return true


func _select() -> bool:
	await _click_control(_btn("QuickSlotButton_4"), MOUSE_BUTTON_RIGHT)
	await _capture("pick")
	if not _check(_checking_selection() and _btn("Equipment0").disabled and not _btn("Items2").disabled,
			"In-place selector and eligibility"): return false
	await _click_control(_btn("Items2"), MOUSE_BUTTON_RIGHT)
	if not _check(_checking_selection() and not page.find_child("ItemPopupLayer", true, false), "Ignore right"): return false
	await _hold(_btn("Items2"))
	await _capture("info")
	if not _check(_checking_selection() and page.find_child("ItemPopupLayer", true, false) != null
			and not page.find_child("ActionThrow", true, false), "Hold to inspect without binding"): return false
	await _key(KEY_ESCAPE)
	if not _check(_checking_selection(), "Return to selection"): return false
	await _click_control(_btn("Items2"))
	if not await _check_state(page, 0, 1037): return false
	return _check(not prompt.visible and pane.get_node("Coin").visible and not _btn("Equipment0").disabled
			and _btn("QuickSlotButton_4").get_node("Badge").text == "3"
			and not _btn("QuickSlotButton_1").get_node("Glyph").visible, "Unique assignment")


func _window() -> bool:
	await _key(KEY_I)
	if not _check(not pane.visible, "Panel hidden"): return false
	await _key(KEY_4)
	await _capture("window")
	if not _check(not pane.visible and _btn("BagSlot0").disabled and not _btn("BagSlot5").disabled, "Separate bag window"): return false
	if not _check_badges(_btn("BagSlot5")): return false
	await _key(KEY_F2)
	await _capture("window-other")
	if not _check(_btn("BagSlot6").disabled, "Separate pouch"): return false
	await _key(KEY_ESCAPE)
	if not _check(not pane.visible and not page.find_child("InventoryWindow", true, false), "Last panel state"): return false
	await _key(KEY_F2)
	if not _check(pane.visible and _btn("Items2").disabled, "Open pouch from hidden panel"): return false
	await _key(KEY_F1)
	await _key(KEY_I)
	await _key(KEY_4)
	await _key(KEY_F1)
	await _click_control(_btn("BagSlot5"))
	if not await _check_state(page, 0, 1037): return false
	return _check(not pane.visible and not page.find_child("InventoryWindow", true, false)
			and _btn("QuickSlotButton_4").get_node("Badge").text == "3", "Selection from hidden panel")


func _pages() -> bool:
	await _key(KEY_4)
	var icons: Array = []
	for index in [1, 2, 3, 4, 0]:
		await _key(KEY_F1 + index)
		await _capture("page" + str(index + 1))
		var tab := _btn(["MainBag", "SeedPouch", "ExtraBag21", "ExtraBag20", "ExtraBag22"][index])
		if not _check(_checking_selection() and tab.modulate == Color.WHITE, "Selected " + tab.name): return false
		if not _page_contents(index, "Items1"): return false
		icons.append(_btn("Items0").get_node("Glyph").texture.region)
	await _key(KEY_ESCAPE)
	await _key(KEY_I)
	await _key(KEY_4)
	for index in [1, 2, 3, 4, 0]:
		await _key(KEY_F1 + index)
		await _capture("window" + str(index + 1))
		if not _check(_btn("BagSlot5").get_node("Glyph").texture.region == icons.pop_front(),
				"Matching first item in bag window"): return false
		if not _page_contents(index, "BagSlot6"): return false
	await _key(KEY_ESCAPE)
	await _key(KEY_F1)
	await _key(KEY_1)
	await _key(KEY_F2)
	return _check(not prompt.visible and not page.get("IsAimingMode") and _btn("SeedPouch").modulate == Color.WHITE, "Bag change cancels aim")


func _page_contents(index: int, slot: String) -> bool:
	var expected := "5/20" if index == 3 else ("3" if index == 4 else "")
	var button := _btn(slot)
	return _check(button.get_node("Badge").text == expected and button.disabled == expected.is_empty(),
			"Waterskin on F4, stones on F5 only")


func _holster() -> bool:
	await _key(KEY_4)
	await _key(KEY_F5)
	await _click_control(_btn("Items0"))
	if not await _check_state(page, 0, 1037): return false
	await _key(KEY_F1)
	await _key(KEY_4)
	if not _check(page.find_child("QuickBag", true, false) != null
			and not page.find_child("QuickBagSlot1", true, false)
			and _btn("QuickBagSlot0").get_node("Badge").text == "3", "Only missiles in holster"): return false
	await _capture("holster")
	await _click_control(_btn("QuickBagSlot0"))
	if not _check(page.get("IsAimingMode") and _btn("QuickSlotButton_4").get_node("AimSource").visible
			and not _btn("QuickSlotButton_1").get_node("AimSource").visible, "Target on holster shortcut"): return false
	await _capture("marked")
	await _key(KEY_4)
	if not await _check_state(page, 1, 1037): return false
	return _check(page.get("LastProjectileCell") == 1041 and _btn("QuickSlotButton_1").get_node("Badge").text == "2"
			and not page.get("IsAimingMode"), "Holster confirms just one throw")


func _reopen_holster() -> bool:
	await _key(KEY_4)
	if not _check(page.find_child("QuickBag", true, false) != null and not page.find_child("QuickBagSlot1", true, false)
			and _btn("QuickBagSlot0").get_node("Badge").text == "2"
			and _btn("QuickSlotButton_1").get_node("Badge").text == "2", "Resumed holster and missile slots"): return false
	await _capture("holster-reload")
	await _key(KEY_ESCAPE)
	return _check(not page.find_child("QuickBag", true, false), "Close resumed holster")


func _pack_metal(reloaded: bool) -> bool:
	# 主包的口粮、投石和子袋的容器、水袋各占前两格。
	var metal := _btn("Items2")
	if reloaded:
		await _click_control(_btn("ExtraBag21"))
	else:
		await _key(KEY_4)
		await _click_control(metal)
		if not await _check_state(page, 0, 1037): return false
	var slot := _btn("QuickSlotButton_4")
	if not _check(metal.get_node("Badge").text == "10" and slot.get_node("Badge").text == "10",
			"Liquid metal stack and binding before transfer"): return false
	await _click_control(metal)
	var transfer := page.find_child("ActionUnpack" if reloaded else "ActionPack", true, false) as Button
	if not _check(transfer != null and transfer.is_visible_in_tree() and not transfer.disabled,
			"Liquid metal transfer action"): return false
	await _capture("unpack" if reloaded else "pack")
	await _click_control(transfer)
	if not await _check_state(page, 0, 1037): return false
	var tab := _btn("MainBag" if reloaded else "ExtraBag21")
	await _click_control(tab)
	return _check(tab.modulate == Color.WHITE and metal.get_node("Badge").text == "10"
			and slot.get_node("Badge").text == "10", "Liquid metal moved without changing binding or quantity")


func _liquid_metal(reloaded: bool) -> bool:
	var metal := _btn("Items3")
	var slot := _btn("QuickSlotButton_4")
	if not reloaded:
		await _key(KEY_4)
		if not _check(_checking_selection() and not metal.disabled, "Liquid metal is selectable"): return false
		await _click_control(metal)
		if not await _check_state(page, 0, 1037): return false
	if not _check(slot.get_node("Badge").text == "10" and not prompt.visible, "Liquid metal shortcut"): return false
	await _click_control(slot)
	await _capture("repair-reload" if reloaded else "repair")
	var stone := _btn("Items2")
	if not _check(_checking_selection() and prompt.text == "选择一个投掷武器" and not stone.disabled
			and metal.disabled and _btn("Items1").disabled and not page.get("IsAimingMode"), "Repair targets"): return false
	if reloaded:
		await _click_control(stone)
		if not await _check_state(page, 0, 1037): return false
	else:
		await _key(KEY_ESCAPE)
	var count := "5" if reloaded else "10"
	return _check(not prompt.visible and slot.get_node("Badge").text == count
			and metal.get_node("Badge").text == count, "Liquid metal inventory and shortcut agree")


func _quick_bag() -> bool:
	await _hold(_btn("BackpackToolButton"))
	await _capture("quick")
	if not _check(pane.visible and _btn("QuickBagSlot0").get_node("Badge").text == "3"
			and not page.find_child("QuickBagSlot3", true, false), "Quick bag items"): return false
	# 一行三个格子，检查按钮命中区域、底色和格间的一个逻辑像素。
	for i in 3:
		var slot := _btn("QuickBagSlot" + str(i))
		var expected := Rect2(6 + 17 * i, 16, 16, 20)
		if not _check(slot.get_rect() == expected and slot.get_node("Background").get_rect() == Rect2(Vector2.ZERO, expected.size),
				"Quick bag slot %d bounds %s, expected %s" % [i, slot.get_rect(), expected]): return false
	if not _check_badges(_btn("QuickBagSlot0")): return false
	await _hold(_btn("QuickBagSlot0"))
	await _capture("details")
	if not _check(page.find_child("ActionThrow", true, false) != null, "Quick bag hold"): return false
	await _key(KEY_ESCAPE)
	await _click_control(_btn("QuickBagSlot0"))
	await _capture("aim")
	if not _check(page.get("IsAimingMode") and page.get_node("DungeonCanvas").get("AimTargetCell") == -1 and not page.find_child("QuickBag", true, false), "Quick bag primary"): return false
	await _key(KEY_ESCAPE)
	for down in [true, false]:
		var key := InputEventKey.new()
		key.keycode = KEY_I
		key.pressed = down
		root.push_input(key)
		await create_timer(.65 if down else .2).timeout
	if not _check(pane.visible and page.find_child("QuickBag", true, false) != null, "Long I release"): return false
	await _key(KEY_ESCAPE)
	return _check(not page.find_child("QuickBag", true, false), "Dismiss quick bag")


func _bind() -> bool:
	var already := scenario == "same-bind"
	var target := _btn("Items2" if already else "Items1")
	var index := 3 if scenario == "hold" else 1
	var icon := target.get_node("Glyph").texture as AtlasTexture
	await _hold(target)
	if not await _check_state(page, 0, 1037): return false
	var bound := _btn("QuickSlotButton_" + str(index)).get_node("Glyph").texture as AtlasTexture
	return _check(bound != null and bound.region == icon.region and not page.find_child("QuickSlotButton_7", true, false)
			and not page.find_child("ItemPopupLayer", true, false) and not page.get("IsAimingMode"), "Automatic binding")


func _edge() -> bool:
	var seventh := page.find_child("QuickSlotButton_7", true, false)
	var first := _btn("QuickSlotButton_1")
	var legacy := scenario == "legacy"
	if not _check(not seventh and _btn("QuickSlotButton_6").size.x == 19, "Last visible frame"): return false
	if legacy:
		await _key(KEY_7)
		if not _check(not page.get("IsAimingMode"), "Removed key 7"): return false
		await _key(KEY_1)
		if not _check(first.get_node("AimSource").visible, "Legacy item moved to first free slot"): return false
	else:
		print("P508 first ", first.get_global_rect())
		for x in [610, 611]:
			await _tap(Vector2(x, 410))
			if not _check(first.get_node("AimSource").visible, "Border x=" + str(x)): return false
			await create_timer(.65).timeout
			await _key(KEY_ESCAPE)
			if not _check(not page.get("IsAimingMode"), "Escape on hover"): return false
	if legacy: await _key(KEY_ESCAPE)
	return _check(not page.get("IsAimingMode"), "Return to exploration")


func _cancel() -> bool:
	await _hold(_btn("QuickSlotButton_1"))
	if not _check(_checking_selection(), "Hold quick slot"): return false
	await _tap(Vector2(598, 311))
	if not _check(not prompt.visible, "Outside click"): return false
	await _key(KEY_4)
	await _key(KEY_D)
	if not _check(not prompt.visible, "Movement key consumed"): return false
	await _key(KEY_4)
	await _key(KEY_ESCAPE)
	return _check(not prompt.visible and not page.find_child("PauseMenu", true, false), "Escape consumed")
