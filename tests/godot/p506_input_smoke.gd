extends "res://tests/godot/p502_hud_smoke.gd"


func _send(code: int, down: bool, echo := false) -> void:
	var k := InputEventKey.new()
	k.keycode = code
	k.pressed = down
	k.echo = echo
	root.push_input(k)


func _wait_for_saved_title() -> bool:
	var title := await _wait_for_scene_name("TitlePage", 400)
	if not title: return false
	# The title can enter the tree before the slot queries have returned.
	var deadline := Time.get_ticks_msec() + 10000
	while is_instance_valid(title) and current_scene == title:
		if title.get("HasCachedSave"): return true
		if Time.get_ticks_msec() >= deadline: break
		await process_frame
	_fail("Title did not finish loading the saved run")
	return false


func _run() -> void:
	var variant := OS.get_cmdline_user_args()[0].trim_prefix("--")
	var slot := "menu" if variant == "resume" else variant
	var folder := ProjectSettings.globalize_path("res://artifacts/p5/P5-06/" + slot)
	var page := await _open_test_slot(folder)
	if not page: return
	var canvas := page.get_node("DungeonCanvas")
	var bag := page.get_node("DungeonHud/Dock/InventoryPane") as Control
	var revision: int = page.get("LiveHeaderRevision")
	match variant:
		"keys":
			_send(KEY_F, true)
			if not bag.visible or page.get("HasPendingIntentRequest"):
				_fail("F down must not search or toggle")
				return
			_send(KEY_F, false)
			if bag.visible:
				_fail("F release must collapse inventory")
				return
			await _sewer_key(KEY_I)
			await _sewer_key(KEY_TAB)
			if not bag.visible or page.get("LiveHeaderRevision") != revision:
				_fail("I/Tab changed the wrong state")
				return
			await _sewer_key(KEY_E)
			if not page.get("IsExamining"):
				_fail("E did not examine")
				return
			await _sewer_key(KEY_E)
			if not await _check_state(page, 1, 1037): return
			await _sewer_key(KEY_ESCAPE)
			await _wait_frames(4)
			await _click_control(_find_button(page, "SaveAndReturnButton"))
			if not await _wait_for_saved_title(): return
			var saved = JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("slot_1.json")))
			if saved.run.simulationNow != 2 or saved.dungeon.turnCount != 1:
				_fail("Single intentional search must cost two time units")
				return
		"hold":
			_send(KEY_E, true)
			page.notification(NOTIFICATION_APPLICATION_FOCUS_OUT)
			_send(KEY_E, false)
			if page.get("IsExamining"):
				_fail("Lost focus retained E")
				return
			for key in [KEY_E, KEY_SPACE, KEY_KP_5]:
				var expected := [KEY_E, KEY_SPACE, KEY_KP_5].find(key) + 1
				_send(key, true)
				_send(key, true, true)
				# 满血长休会继续推进。按首个回合检查触发次数，避免把自动休息误算为重复按键。
				if not await _wait_for_turn_at_least(page, expected) or page.get("LiveTurnCount") != expected:
					_fail("Hold did not fire exactly once before release")
					return
				_send(key, false)
				if key != KEY_E:
					if not page.get("IsResting"):
						_fail("Releasing a held wait key must leave rest active")
						return
					_send(KEY_ESCAPE, true)
					_send(KEY_ESCAPE, false)
				await _wait_frames(5)
				if page.get("IsResting") or page.get("LiveTurnCount") != expected:
					_fail("Release or cancelling continuous rest added a turn")
					return
			if page.get("IsExamining"):
				_fail("Hold also started examination")
				return
			if not await _check_state(page, 3, 1037): return
		"jump":
			await _tap(canvas.CellCenter(1038))
			if not await _check_state(page, 0, 1037): return
			if not page.has_node("JumpConfirm") or page.get("LiveHeaderRevision") != revision:
				_fail("Clicking the chasm must ask before changing the run")
				return
			await _capture_save("jump")
			await _sewer_key(KEY_ESCAPE)
			await _wait_frames(3)
			if page.has_node("JumpConfirm"):
				_fail("Back did not dismiss the jump prompt")
				return
			await _sewer_key(KEY_D)
			if not await _check_state(page, 0, 1037): return
			await _click_control(_find_button(page, "JumpNo"))
			await _wait_frames(3)
			if page.has_node("JumpConfirm") or page.get("LiveHeaderRevision") != revision:
				_fail("Cancel consumed a turn or left a jump pending")
				return
			await _sewer_key(KEY_D)
			if not await _check_state(page, 0, 1037): return
			await _click_control(_find_button(page, "JumpYes"))
			for i in 800:
				if page.get("LiveDepth") == 2 and not page.get("IsPresenting"): break
				await process_frame
			if page.get("LiveDepth") != 2 or page.get("LiveTurnCount") != 0 or page.has_node("JumpConfirm"):
				_fail("Confirmed jump did not land on floor two exactly once")
				return
			await _sewer_key(KEY_ESCAPE)
			await _click_control(_find_button(page, "SaveAndReturnButton"))
			if not await _wait_for_saved_title(): return
			var saved = JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("slot_1.json")))
			var buffs := []
			for buff in saved.dungeon.hero.buffs: buffs.append(buff.kindId)
			if saved.run.simulationNow != 0 or saved.run.currentFloor.depth != 2 or not buffs.has("cripple") or not buffs.has("bleeding"):
				_fail("Jump lost its landing or advanced the clock")
				return
		"gold":
			await _sewer_key(KEY_D)
			if not await _check_state(page, 2, 1038): return
			await _sewer_key(KEY_SPACE)
			if not await _check_state(page, 3, 1038): return
			await _sewer_key(KEY_ESCAPE)
			await _click_control(_find_button(page, "SaveAndReturnButton"))
			if not await _wait_for_saved_title(): return
			var saved = JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("slot_1.json")))
			if saved.run.simulationNow != 3 or saved.dungeon.hero.gold != 28 or saved.dungeon.hero.hungerLevel != 3:
				_fail("Walking, picking up the coins and waiting should each cost one turn")
				return
			for item in saved.dungeon.floors[0].items:
				if item.cell == 1038:
					_fail("The collected coins reappeared on the ground")
					return
		"rest-full", "rest-recover":
			var full := variant == "rest-full"
			if full:
				_send(KEY_SPACE, true)
				_send(KEY_SPACE, true, true)
				await create_timer(.62).timeout
				_send(KEY_SPACE, false)
			else:
				await _hold(_find_button(page, "WaitToolButton"))
			if not await _wait_for_turn_at_least(page, 4, 300):
				_fail("Rest ended early at turn %d" % page.get("LiveTurnCount"))
				return
			if not await _check_state(page, 4, 1037): return
			if page.get("IsResting") or page.get("LiveHeroHungerLevel") != (450 if full else 4):
				_fail("Rest should stop on starvation or the turn that heals to full")
				return
			await _sewer_key(KEY_A)
			if not await _check_state(page, 5, 1036): return
			await _sewer_key(KEY_ESCAPE)
			await _click_control(_find_button(page, "SaveAndReturnButton"))
			if not await _wait_for_saved_title(): return
			var saved = JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("slot_1.json")))
			if saved.run.simulationNow != 5 or saved.dungeon.hero.hp != (19 if full else 20):
				_fail("Rest or the next direction settled the wrong amount of damage, healing or time")
				return
		"plant", "space", "grass", "pickup", "enter":
			var turns := 1
			if variant == "grass":
				await _click_control(_find_button(page, "WaitToolButton"))
				if not await _check_state(page, 1, 1038): return
				turns += 1
			if variant in ["plant", "grass"]:
				await _tap(canvas.CellCenter(1038))
			else:
				await _sewer_key({"space": KEY_SPACE, "pickup": KEY_C, "enter": KEY_ENTER}[variant])
			if not await _check_state(page, turns, 1038): return
			# 踩踏或拾取后再点自己，不能再消耗时间。
			await _tap(canvas.CellCenter(1038))
			if not await _check_state(page, turns, 1038): return
		"modal":
			_send(KEY_SPACE, true)
			await _sewer_key(KEY_ESCAPE)
			_send(KEY_SPACE, false)
			await _sewer_key(KEY_E)
			await _wait_frames(4)
			if not page.find_child("GameMenu", true, false) or page.get("IsExamining"):
				_fail("Key leaked through menu")
				return
			await _sewer_key(KEY_BACKSPACE)
			await _wait_frames(4)
			if page.find_child("GameMenu", true, false):
				_fail("Backspace did not dismiss game menu")
				return
			_send(KEY_SPACE, false)
			if not await _check_state(page, 0, 1037): return
		"frontier":
			# 入口东面八格已探索。第九格是一处未知楼梯，第十格隔着迷雾。
			var edge: Vector2 = canvas.CellCenter(1046)
			await _tap(canvas.CellCenter(1047))
			await _tap(edge, MOUSE_BUTTON_RIGHT)
			if not await _check_state(page, 0, 1037): return
			await _sewer_key(KEY_E)
			if not page.get("IsExamining"):
				_fail("Right-click in fog opened a menu")
				return
			await _tap(edge)
			if page.get("IsExamining") or page.get("LiveHeaderRevision") != revision:
				_fail("Examining fog must finish without an action")
				return
			await _tap(edge)
			if not await _check_state(page, 9, 1046): return
			if page.get("LiveDepth") != 1:
				_fail("An unseen staircase was selected before discovery")
				return
			# 返回时才选中 1045 的口粮。走到该格与拾取各花一回合。
			await _sewer_key(KEY_A)
			if not await _check_state(page, 11, 1045): return
		"self":
			await _sewer_key(KEY_D)
			if not await _check_state(page, 1, 1038): return
			revision = page.get("LiveHeaderRevision")
			var point: Vector2 = canvas.CellCenter(1038)
			_move(point)
			_button(point, true)
			_button(point, false)
			if page.get("HasPendingIntentRequest") or page.get("HasAutoWalkTarget"):
				_fail("Empty self click dispatched an intent")
				return
			if not await _check_state(page, 1, 1038): return
			if page.get("LiveHeaderRevision") != revision:
				_fail("Self click sent a command")
				return
			await _click_control(_find_button(page, "WaitToolButton"))
			if not await _check_state(page, 2, 1038): return
		"replay":
			await _sewer_key(KEY_F)
			await _sewer_key(KEY_I)
			await _tap(canvas.CellCenter(1038))
			if not await _check_state(page, 1, 1038): return
			await _tap(canvas.CellCenter(1038))
			await _tap(canvas.CellCenter(1040))
			for i in 500:
				await process_frame
				if page.get("LiveDepth") == 2 and not page.get("IsPresenting"): break
			if page.get("LiveDepth") != 2:
				_fail("Replay failed to descend")
				return
			await _sewer_key(KEY_E)
			await _sewer_key(KEY_ESCAPE)
			await _sewer_key(KEY_ESCAPE)
			await _wait_frames(4)
			await _click_control(_find_button(page, "DungeonSettingsButton"))
			await _wait_frames(4)
			if not page.find_child("SpdChromeWindow", true, false):
				_fail("Settings layer missing")
				return
			await _sewer_key(KEY_BACKSPACE)
			await _wait_frames(4)
			if page.find_child("SpdChromeWindow", true, false) or page.find_child("GameMenu", true, false):
				_fail("Backspace did not return from settings to the dungeon")
				return
			await _sewer_key(KEY_ESCAPE)
			await _wait_frames(4)
			await _click_control(_find_button(page, "SaveAndReturnButton"))
			if not await _wait_for_saved_title(): return
			var result = JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("slot_1.json")))
			if result.run.simulationNow != 3 or result.dungeon.turnCount != 3 or str(result.dungeon.logs).contains("点击脚下"):
				_fail("Replay time or stairs log differs")
				return
		"stairs":
			await _tap(canvas.CellCenter(1039))
			for i in 400:
				await process_frame
				if page.get("LiveDepth") == 2 and not page.get("IsPresenting"): break
			if page.get("LiveDepth") != 2 or page.get("LiveTurnCount") != 2:
				_fail("Single click should walk and descend without another turn")
				return
			await _sewer_key(KEY_ENTER)
			await _sewer_key(KEY_E)
			if not page.get("IsExamining") or page.get("LiveDepth") != 2:
				_fail("E or Enter used the stairs")
				return
			await _sewer_key(KEY_BACKSPACE)
			if page.get("IsExamining") or page.find_child("SaveAndReturnButton", true, false):
				_fail("Backspace did not cancel exactly one layer")
				return
			await _tap(canvas.CellCenter(page.get("LiveHeroCell")))
			if not await _check_state(page, 2, 1039): return
			if page.get("LiveDepth") != 1:
				_fail("Explicit click did not ascend")
				return
		"cancel":
			# Cancel as soon as the stair target exists. The tap and key helpers
			# together wait eight frames, which can allow a second step at low FPS.
			var point: Vector2 = canvas.CellCenter(1039)
			_move(point)
			_button(point, true)
			_button(point, false)
			for frame in 120:
				if page.get("HasAutoWalkTarget"): break
				await process_frame
			if not page.get("HasAutoWalkTarget"):
				_fail("Missing stair target before cancellation")
				return
			_send(KEY_ESCAPE, true)
			_send(KEY_ESCAPE, false)
			if page.get("HasAutoWalkTarget"):
				_fail("Escape did not cancel the stair target")
				return
			if not await _check_state(page, 1, 1038): return
			await _sewer_key(KEY_E)
			if not page.get("IsExamining") or page.get("LiveDepth") != 1 or page.get("LiveHeroCell") != 1038:
				_fail("Cancelled stair target survived")
				return
			await _sewer_key(KEY_ESCAPE)
			# P5-10 — 新按键独立选中相邻楼梯。无敌人时走一步并换层，不再多耗一回合。
			await _sewer_key(KEY_D)
			for i in 400:
				await process_frame
				if page.get("LiveDepth") == 2 and not page.get("IsPresenting"): break
			if page.get("LiveDepth") != 2 or page.get("LiveTurnCount") != 2:
				_fail("New direction did not select the adjacent stairs after cancellation")
				return
		"occupied":
			await _tap(canvas.CellCenter(1039))
			if not await _check_state(page, 3, 1039): return
			if page.get("LiveDepth") != 1:
				_fail("Loot click also descended")
				return
		"danger":
			await _tap(canvas.CellCenter(1043))
			if not await _check_state(page, 5, 1042): return
			await _tap(canvas.CellCenter(1043))
			if not await _check_state(page, 6, 1043): return
			if page.get("LiveDepth") != 1:
				_fail("Enemy in sight should prevent automatic descent")
				return
		"damage":
			await _tap(canvas.CellCenter(1039))
			if not await _check_state(page, 1, 1038): return
			if page.get("LiveDepth") != 1:
				_fail("Damage did not interrupt stairs")
				return
		"resume":
			if not await _check_state(page, 1, 1038): return
			await _sewer_key(KEY_SPACE)
			if not await _check_state(page, 2, 1038): return
		"menu":
			await _sewer_key(KEY_D)
			if not await _check_state(page, 1, 1038): return
			await _sewer_key(KEY_ESCAPE)
			await _wait_frames(4)
			var menu := page.find_child("GameMenu", true, false)
			if not menu or menu.find_children("*", "Button", true, false).size() != 2 or page.find_child("EndRunReturnButton", true, false):
				_fail("Expected only settings and main menu")
				return
			await _click_control(_find_button(menu, "SaveAndReturnButton"))
			if not await _wait_for_saved_title(): return
			if not FileAccess.file_exists(folder.path_join("slot_1.json")):
				_fail("Main menu lost the save")
				return
		_:
			_fail("Unknown P506 variant")
			return
	print("P506 PASS ", variant)
	quit(0)
