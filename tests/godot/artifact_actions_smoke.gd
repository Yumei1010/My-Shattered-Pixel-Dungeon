extends "res://tests/godot/seed_actions_smoke.gd"

# SewerLab，301004 / 一层 / 战士 / backpack / none。护符另设 charges=100。
const ACTIONS := {
	"chalice_of_blood": "Prick",
	"horn_of_plenty": "Store",
	"timekeepers_hourglass": "Activate",
	"holy_tome": "Cast",
	"dried_rose": "Outfit",
	"ethereal_chains": "Chains",
	"master_thieves_armband": "Steal",
	"talisman_of_foresight": "Scry"
}


# --equip-log <语言> 只验未诅咒的零级圣杯或骷髅钥匙，避免依赖后续神器技能。
const EQUIP_LOG := {
	"chalice_of_blood": {"zhs": "你装备了 蓄血圣杯。", "zht": "你裝備了 蓄血聖盃。", "eng": "You equip chalice of blood."},
	"skeleton_key": {"zhs": "你装备了 骷髅钥匙。", "zht": "你裝備了 骷髏鑰匙。", "eng": "You equip skeleton key."},
}


# 启动时的无效输入也要等托管入口就绪，避免退出和初始化并发。
func _reject_fixture(message: String) -> void:
	if root.has_node("GameEntryPoint"):
		var probe = load("res://tools/verify/dungeon_view/DungeonViewSessionProbe.cs").new()
		root.add_child(probe)
		var deadline := Time.get_ticks_msec() + 15000
		while not probe.call("StartCapture"):
			if Time.get_ticks_msec() >= deadline:
				probe.free()
				_fail("Managed startup timed out before rejecting fixture: " + message)
				return
			await process_frame
		probe.free()
	_fail(message)


func _run() -> void:
	var args := OS.get_cmdline_user_args()
	if args.is_empty() or not FileAccess.file_exists(args[0]):
		await _reject_fixture("Expected a SewerLab artifact save.")
		return
	var raw := FileAccess.get_file_as_string(args[0])
	var initial: Dictionary = JSON.parse_string(raw).dungeon.hero
	var source: Dictionary = initial.backpack.back()
	var id: String = source.definitionId
	var equip_log := args.has("--equip-log")
	if equip_log and (args.size() < 3 or args[1] != "--equip-log" or id not in EQUIP_LOG \
			or args[2] not in EQUIP_LOG[id] or source.get("cursed", false)):
		await _reject_fixture("Expected a chalice or skeleton key and --equip-log zhs, zht or eng.")
		return
	if (not equip_log and id not in ACTIONS) or initial.cell != 908 or initial.heroClassId != "warrior" or source.level != 0:
		await _reject_fixture("Unexpected artifact fixture: " + id)
		return
	if id == "dried_rose":
		# 仅对隔离副本设定任务前置，保留长整型随机状态。
		raw = raw.replace('"hero": {', '"hero": {"ghostQuestCompleted": true,')
	var folder := ProjectSettings.globalize_path("res://artifacts/smoke-artifact-" + id)
	DirAccess.make_dir_recursive_absolute(folder)
	_clear_directory(folder)
	var slot := folder.path_join("slot_1.json")
	var writer := FileAccess.open(slot, FileAccess.WRITE)
	if not writer:
		await _reject_fixture("Cannot create isolated artifact slot.")
		return
	writer.store_string(raw)
	writer.close()
	OS.set_environment("SPD_SAVE_DIR", folder)
	if equip_log:
		var prefs := FileAccess.open(folder.path_join("desktop.json"), FileAccess.WRITE)
		if not prefs:
			await _reject_fixture("Cannot prepare equipment language settings.")
			return
		prefs.store_string(JSON.stringify({"Language": args[2], "SystemFont": true, "Zoom": 2}))
		prefs.close()
	if change_scene_to_file(TITLE_SCENE_PATH) != OK:
		_fail("Cannot open title page.")
		return
	var page := await _continue_seed_slot()
	if not page or not await _press_all(page, ["Items3", "ActionEquip"]) or not await _settled(page, 1):
		return
	if equip_log:
		var hud := page.find_child("GameLogLabel", true, false) as RichTextLabel
		if not hud or not hud.is_visible_in_tree() or not hud.get_parsed_text().contains(EQUIP_LOG[id][args[2]]):
			_fail("Expected localized equipment feedback for %s in %s." % [id, args[2]])
			return
		await _capture_save("equip-" + id + "-" + args[2])
		await _close_dungeon_sample("EQUIPMENT LOG SMOKE PASS " + id + " " + args[2])
		return
	# 详情按原版省去“设快捷”。从空槽选装备，触屏可直接长按装备绑定。
	if id == "chalice_of_blood":
		if not await _press_all(page, ["QuickSlotButton_3"]):
			return
		if not _find_button(page, "Equipment2").disabled:
			_fail("The chalice does not have a default shortcut action.")
			return
		_close_top()
		await _wait_frames(4)
	elif "--touch" in args:
		await _hold_artifact(page)
	elif not await _press_all(page, ["QuickSlotButton_3", "Equipment2"]):
		return
	if not await _settled(page, 1):
		return
	if not await _press_all(page, ["Equipment2", "Action" + ACTIONS[id]]):
		return
	if id == "holy_tome":
		await _capture_save("artifact-spells")
		var spell := _find_button(page, "ChooseGuidingLight")
		if not spell:
			return
		await _click_control(spell, MOUSE_BUTTON_RIGHT)
		await _wait_frames(6)
		if not await _press_all(page, ["Spell_info"]):
			return
		if not page.find_child("SpellInfo", true, false) or page.find_child("SpellMenu", true, false) or page.get("LiveTurnCount") != 1:
			_fail("Spell context info must leave the tome open without casting.")
			return
		_close_top()
		await _wait_frames(5)
		if not await _press_all(page, ["ToggleSpellInfo", "ChooseGuidingLight"]):
			return
		if not page.find_child("SpellInfo", true, false):
			_fail("Tome info mode did not describe the spell.")
			return
		_close_top()
		await _wait_frames(5)
		if not await _press_all(page, ["ToggleSpellInfo", "ChooseGuidingLight"]):
			return
	elif id == "timekeepers_hourglass" and page.find_child("CancelArtifact", true, false):
		_fail("Hourglass must only offer stasis and freeze.")
		return
	elif id == "chalice_of_blood":
		var dialog := page.find_child("ArtifactChoice", true, false)
		var message := dialog.find_child("Message", true, false) as RichTextLabel
		if not message or not message.get_parsed_text().contains("%") or message.text.contains("%3$s"):
			_fail("Missing chalice lethality estimate.")
			return
	await _capture_save("artifact-" + id + "-choice")
	if id in ["ethereal_chains", "master_thieves_armband", "holy_tome", "talisman_of_foresight"]:
		var cancel := _find_button(page, "CancelThrow")
		if not page.get("IsAimingMode") or not cancel or not cancel.is_visible_in_tree() or page.find_child("AimBannerPanel", true, false).visible:
			_fail("Missing artifact aiming for " + id)
			return
		await _click_control(cancel)
	elif id == "timekeepers_hourglass":
		_close_top()
		await _wait_frames(4)
	elif id == "horn_of_plenty":
		if not page.find_child("SelectionPrompt", true, false).is_visible_in_tree() or not _find_button(page, "Equipment0").disabled:
			_fail("Horn storage did not start a filtered bag selection.")
			return
		await _close_top()
		await _wait_frames(4)
	elif id == "dried_rose":
		var weapon := _find_button(page, "SelectWeapon")
		var armor := _find_button(page, "SelectArmor")
		if not weapon or not armor or weapon.get_global_rect().end.x >= armor.global_position.x:
			_fail("Ghost weapon and armor must be separate slots.")
			return
		if not await _press_all(page, ["SelectWeapon"]):
			return
		if not _find_button(page, "BagSlot1").disabled or _find_button(page, "BagSlot0").disabled:
			_fail("The ghost's weapon slot did not request a melee weapon.")
			return
		_close_top()
		await _wait_frames(4)
		if not page.find_child("ArtifactPicker", true, false):
			_fail("Cancelling the weapon picker must restore the ghost outfit.")
			return
		_close_top()
		await _wait_frames(4)
	elif not await _press_all(page, ["CancelArtifact"]):
		return
	if not await _settled(page, 1):
		return
	if page.get("IsAimingMode") or page.find_child("ArtifactChoice", true, false) or page.find_child("ArtifactPicker", true, false) \
			or page.find_child("SelectionPrompt", true, false).is_visible_in_tree():
		_fail("Cancel did not close the selection for " + id)
		return
	if not await _save_slot(page):
		return
	var before: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon.hero
	var worn: Dictionary = before.equippedArtifact1
	if worn.itemId != source.itemId or not worn.identified or worn.level != 0 or worn.curCharges != source.curCharges \
			or (id != "chalice_of_blood" and before.quickSlots[2].itemId != source.itemId) \
			or before.backpack.size() != initial.backpack.size() - 1:
		_fail("Equip, bind or cancel changed the wrong item for " + id)
		return
	page = await _continue_seed_slot()
	var activation := ["Equipment2", "ActionPrick"] if id == "chalice_of_blood" else ["QuickSlotButton_3"]
	if not page or not await _press_all(page, activation):
		return
	var turn := 2
	match id:
		"chalice_of_blood":
			if not await _press_all(page, ["ChoosePrick1"]):
				return
		"horn_of_plenty":
			if page.find_child("ItemPopupLayer", true, false) or page.get("IsAimingMode"):
				_fail("An empty horn must report no food without opening an item dialog.")
				return
			if not await _press_all(page, ["Equipment2", "ActionStore", "Items1"]):
				return
		"timekeepers_hourglass":
			if not await _press_all(page, ["ChooseFreeze0"]):
				return
			turn = 1
		"holy_tome":
			if not await _press_all(page, ["ChooseHolyWard0"]):
				return
			turn = 1
		"dried_rose":
			if not await _settled(page, turn) or not await _press_all(page, ["QuickSlotButton_3"]):
				return
			if not page.get("IsAimingMode") or page.get("LiveVisibleMobCount") < 1:
				_fail("Summoning did not switch the rose to direct mode.")
				return
			await _click_control(page.find_child("DungeonCanvas", true, false))
		"ethereal_chains", "master_thieves_armband":
			if not page.get("IsAimingMode") or not _find_button(page, "CancelThrow").is_visible_in_tree():
				_fail("Shortcut did not reopen the targeting prompt for " + id)
				return
			# 西北一格靠墙，锁链可抓取，袖章不能从空地偷窃。
			_aim_northwest(page)
			if id == "master_thieves_armband":
				turn = 1
		"talisman_of_foresight":
			if not page.get("IsAimingMode"):
				_fail("The talisman shortcut should aim before scrying.")
				return
			_aim_northwest(page)
	if not await _settled(page, turn) or not await _save_slot(page):
		return
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon
	var hero: Dictionary = saved.hero
	var result: Dictionary = hero.equippedArtifact1
	var applied := false
	match id:
		"chalice_of_blood":
			applied = result.level == 1 and hero.hp < before.hp
		"horn_of_plenty":
			applied = result.level > 0 and not hero.backpack.any(func(i): return i.definitionId == "ration")
		"timekeepers_hourglass":
			applied = result.artifact.active and result.curCharges == worn.curCharges - 1
		"holy_tome":
			applied = result.curCharges == worn.curCharges - 1 and hero.buffs.any(func(b): return b.kindId == "holy_ward")
		"dried_rose":
			applied = result.curCharges == 0 and saved.floors[0].mobs.filter(func(m): return m.kindId == "ghost_hero").size() == 1
		"ethereal_chains":
			applied = hero.cell == initial.cell - saved.floors[0].width - 1 and result.curCharges == worn.curCharges - 1
		"master_thieves_armband":
			applied = hero.cell == initial.cell and result.curCharges == worn.curCharges
		"talisman_of_foresight":
			applied = result.curCharges < worn.curCharges
	if not applied or result.itemId != source.itemId:
		_fail("Incorrect saved artifact state for %s: %s" % [id, result])
		return
	page = await _continue_seed_slot()
	if not page or page.get("LiveTurnCount") != turn or page.get("IsAimingMode"):
		_fail("Artifact did not resume cleanly for " + id)
		return
	await _capture_save("artifact-" + id + "-resumed")
	if id == "timekeepers_hourglass":
		if not await _press_all(page, ["QuickSlotButton_3"]) or not await _settled(page, turn):
			return
		if not await _press_all(page, ["Equipment2", "ActionUnequip"]) or not await _settled(page, turn + 1):
			return
		if not await _save_slot(page):
			return
		var removed: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon.hero
		if removed.has("equippedArtifact1") or not removed.backpack.any(func(i): return i.itemId == source.itemId and not i.artifact.active):
			_fail("Hourglass remained active after deactivation and removal.")
			return
	await _close_dungeon_sample("ARTIFACT ACTIONS SMOKE PASS " + id)


func _hold_artifact(page: Node) -> void:
	Input.emulate_mouse_from_touch = true
	var point := _find_button(page, "Equipment2").get_global_rect().get_center()
	for pressed in [true, false]:
		var touch := InputEventScreenTouch.new()
		touch.pressed = pressed
		touch.position = point
		Input.parse_input_event(touch)
		if pressed:
			await create_timer(.7).timeout
	await _wait_frames(5)


func _press_all(page: Node, keys: Array) -> bool:
	for key in keys:
		var button := _find_button(page, key)
		if not button:
			return false
		if button.disabled or not button.is_visible_in_tree() or not _check_in_bounds(button, key):
			_fail("Unavailable artifact control: " + key)
			return false
		await _click_control(button)
		await _wait_frames(6)
	return true


func _aim_northwest(page: Node) -> void:
	var canvas := page.find_child("DungeonCanvas", true, false) as Control
	# 镜头靠近地图边界时，人物不在画布中心。
	var center: Vector2 = canvas.call("CellCenter", page.get("LiveHeroCell"))
	var pos := center - Vector2.ONE * 16 * int(canvas.get("TileZoom"))
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = pos
		event.global_position = pos
		event.pressed = pressed
		event.button_index = MOUSE_BUTTON_LEFT
		root.push_input(event, true)
