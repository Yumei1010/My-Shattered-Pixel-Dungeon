extends "res://tests/godot/p506_input_smoke.gd"


func _run() -> void:
	var variant := OS.get_cmdline_user_args()[0].trim_prefix("--")
	var folder := ProjectSettings.globalize_path("res://artifacts/p5/P5-07/" + ("tome" if variant == "reload" else variant))
	var page := await _open_test_slot(folder)
	if not page: return
	if page.get("LiveTurnCount") != 0 or page.get("LiveDepth") != 1 or page.get("LiveHeroCell") != 1037:
		_fail("Expected the turn-zero room. Regenerate P507 slots before each batch.")
		return
	var canvas := page.get_node("DungeonCanvas")
	var start: Vector2 = canvas.CellCenter(1037)
	var resume := _find_button(page, "ResumeButton")
	if not resume: return
	match variant:
		"roll":
			_send(KEY_D, true)
			var path := [1037]
			for frame in 500:
				await process_frame
				var cell: int = page.get("LiveHeroCell")
				if cell == path.back(): continue
				path.append(cell)
				if path.size() == 2: _send(KEY_W, true)
				if path.size() == 5: break
			_send(KEY_W, false)
			_send(KEY_D, false)
			print("Held D then W+D: ", path)
			if path != [1037, 1038, 1006, 974, 942]:
				_fail("Second direction ignored during movement")
				return
			if not await _check_state(page, 4, 942): return
		"diagonal", "arrows":
			var north := KEY_UP if variant == "arrows" else KEY_W
			var east := KEY_RIGHT if variant == "arrows" else KEY_D
			# 只阻塞按键前一帧，方向键组保留正常帧率作对照。
			if variant == "diagonal":
				OS.delay_msec(100)
				await process_frame
			var previous_delta := page.get_process_delta_time()
			var started := Time.get_ticks_usec()
			_send(north, true)
			var press_us := Time.get_ticks_usec() - started
			# 按下到首次更新的时间也会进入下一帧的 delta，验证只累计一次。
			if variant == "diagonal" and OS.get_cmdline_user_args().has("--split-stall"):
				OS.delay_msec(35)
				await process_frame
				var second_delta := page.get_process_delta_time()
				print("Split stall W us=", press_us, " second delta=", second_delta,
						" elapsed us=", Time.get_ticks_usec() - started)
				if second_delta >= .06:
					_fail("Second frame already spent the 60 ms chord window before D")
					return
			await process_frame
			var gap := Time.get_ticks_usec() - started
			_send(east, true)
			print(variant, " first delta=", previous_delta, " key gap us=", gap)
			var path := [1037]
			for frame in 500:
				await process_frame
				var cell: int = page.get("LiveHeroCell")
				if cell == path.back(): continue
				path.append(cell)
				if path.size() == 2: _send(east, true, true)
				if path.size() == 4: _send(north, false)
				if path.size() == 6: break
			_send(east, false)
			print(variant, " held diagonal then east: ", path)
			if path != [1037, 1005, 973, 941, 942, 943]:
				_fail("Incorrect held diagonal or release")
				return
			if variant == "diagonal" and (previous_delta < .06 or gap >= 60000):
				_fail("Expected a slow frame before W and a W-D gap below 60 ms")
				return
			if not await _check_state(page, 5, 943): return
		"chord":
			_send(KEY_W, true)
			_send(KEY_D, true)
			if page.get("HasPendingIntentRequest"):
				_fail("First direction did not wait for chord")
				return
			_send(KEY_W, false)
			_send(KEY_D, false)
			if not await _check_state(page, 1, 1005): return
			_send(KEY_W, true)
			_send(KEY_S, true)
			_send(KEY_W, false)
			_send(KEY_S, false)
			if not await _check_state(page, 1, 1005): return
		"repeat":
			_send(KEY_D, true)
			for i in 300:
				await process_frame
				if page.get("LiveTurnCount") >= 3: break
			_send(KEY_D, false)
			if not await _check_state(page, 3, 1040): return
			# 镜头跟随一步后，同一屏幕位置已经指向下一格。双击只在普通地面上续步。
			var next: Vector2 = canvas.CellCenter(1041)
			await _tap(next)
			if not await _check_state(page, 4, 1041): return
			_button(next, true, MOUSE_BUTTON_LEFT, true)
			_button(next, false)
			if not await _check_state(page, 5, 1042): return
			# 敌人出现在视野后不再续步。
			_button(next, true, MOUSE_BUTTON_LEFT, true)
			_button(next, false)
			if not await _check_state(page, 5, 1042): return
		"off":
			_send(KEY_D, true)
			await create_timer(.3).timeout
			if page.get("LiveTurnCount") != 0:
				_fail("Sensitivity off repeated")
				return
			_send(KEY_D, false)
			if not await _check_state(page, 1, 1038): return
		"focus":
			_send(KEY_D, true)
			page.notification(NOTIFICATION_APPLICATION_FOCUS_OUT)
			_send(KEY_D, false)
			if not await _check_state(page, 0, 1037): return
			# 放大卡顿帧的游戏时间。只按一帧的 E 仍应进入查看，避免误发搜索。
			Engine.time_scale = 8.0
			OS.delay_msec(100)
			await process_frame
			var previous_delta := page.get_process_delta_time()
			var started := Time.get_ticks_usec()
			_send(KEY_E, true)
			await process_frame
			var gap := Time.get_ticks_usec() - started
			_send(KEY_E, false)
			Engine.time_scale = 1.0
			print("Examine first delta=", previous_delta, " key gap us=", gap)
			if not page.get("IsExamining"):
				_fail("A short E press after a slow frame fired a search")
				return
			if previous_delta < .5 or gap * 8 >= 500000:
				_fail("Expected a slow frame before E and a hold below 500 ms of game time")
				return
			await _sewer_key(KEY_D)
			if page.get("IsExamining"):
				_fail("Direction did not cancel selection")
				return
			if not await _check_state(page, 0, 1037): return
		"blocked":
			_send(KEY_W, true)
			await create_timer(.95).timeout
			_send(KEY_W, false)
			if not await _check_state(page, 1, 1004): return
		"resume":
			await _tap(canvas.CellCenter(1044))
			if not await _check_state(page, 5, 1042): return
			if not resume.visible:
				_fail("A newly seen enemy did not offer resume")
				return
			await _sewer_key(KEY_R)
			if not await _check_state(page, 7, 1044): return
			await _sewer_key(KEY_R)
			if not await _check_state(page, 7, 1044): return
		"cancel":
			await _tap(canvas.CellCenter(1044))
			await _sewer_key(KEY_ESCAPE)
			await _sewer_key(KEY_R)
			await _sewer_key(KEY_X)
			if not await _check_state(page, 1, 1038): return
			if resume.visible:
				_fail("Manual cancellation left resume active")
				return
		"threshold":
			for distance in [15, 16]:
				var pos: Vector2 = canvas.CellCenter(page.get("LiveHeroCell") + 1)
				_move(pos - Vector2(distance, 0))
				_button(pos - Vector2(distance, 0), true, MOUSE_BUTTON_MIDDLE)
				_move(pos)
				_button(pos, false, MOUSE_BUTTON_MIDDLE)
				if not await _check_state(page, distance - 14, 1037 + distance - 14): return
		"pointer":
			_move(start)
			_button(start, true, MOUSE_BUTTON_MIDDLE)
			for x in [15, 16, 17]:
				_move(start + Vector2(x, 0))
				if canvas.CellCenter(1037) != start:
					_fail("Drag jumped at %d" % x)
					return
			_move(start + Vector2(37, 0))
			_button(start + Vector2(37, 0), false, MOUSE_BUTTON_MIDDLE)
			if canvas.CellCenter(1037) != start + Vector2(20, 0):
				_fail("Wrong drag origin")
				return
			await _tap(canvas.CellCenter(1038), MOUSE_BUTTON_MIDDLE)
			if not await _check_state(page, 1, 1038): return
		"mapped":
			await _tap(canvas.CellCenter(1047))
			if not await _check_state(page, 5, 1042): return
		"stack":
			await _tap(canvas.CellCenter(1038), MOUSE_BUTTON_RIGHT)
			if not page.find_child("CellExamine1", true, false):
				_fail("Plant and item should both be inspectable")
				return
			await _capture_save("cell-context")
			await _sewer_key(KEY_ESCAPE)
			if not await _check_state(page, 0, 1037): return
			await _click_control(_find_button(page, "SearchToolButton"))
			await _tap(canvas.CellCenter(1038))
			await _wait_frames(8)
			var second := _find_button(page, "CellExamine1")
			if not second or page.find_child("CellPrimary", true, false) or not _check_in_bounds(second, "Second subject"):
				_fail("Examine mode needs both subjects and no primary action")
				return
			await _capture_save("cell-choices")
			var expected := second.text
			await _click_control(second)
			await _wait_frames(8)
			var details := page.find_child("ItemDetail", true, false)
			if not details or details.get_node("Body/Header/Title").text != expected or page.find_child("CellExamine0", true, false):
				_fail("Examining the second subject did not replace the choice window")
				return
			await _capture_save("cell-detail")
			await _sewer_key(KEY_ESCAPE)
			if not await _check_state(page, 0, 1037): return
		"mimic", "ebony":
			var edge: Vector2 = canvas.CellCenter(1038) - Vector2(0, 24)
			if canvas.CellAtPoint(edge) != 1038 or canvas.CellAtPoint(edge - Vector2.DOWN) != 1005:
				_fail("Mimic four-pixel overlap was ignored")
				return
			var table = JSON.parse_string(FileAccess.get_file_as_string("res://resource/localization/zhs/scenes.json"))
			var titles := ["可疑的轮廓"] if variant == "ebony" else ["宝箱", "上锁的宝箱", "水晶宝箱"]
			for index in titles.size():
				var point: Vector2 = edge if index == 0 else canvas.CellCenter(1038 + index)
				await _tap(point, MOUSE_BUTTON_RIGHT)
				var primary := _find_button(page, "CellPrimary")
				var context := page.find_child("ItemContext", true, false)
				if not primary or primary.text != table["scenes.gamescene.interact"] or page.find_child("CellExamine1", true, false) \
						or not context or context.get_node("Body/Header/Title").text != titles[index]:
					_fail("Wrong concealed mimic title, action or object count")
					return
				await _click_control(_find_button(page, "CellExamine0"))
				await _wait_frames(16)
				var detail := page.find_child("ItemDetail", true, false)
				if not detail or detail.get_node("Body/Header/Title").text != titles[index]:
					_fail("Examining a mimic should preserve its disguise")
					return
				var body: String = detail.get_node("Body/Description").get_parsed_text()
				if variant == "ebony":
					if body != "那里似乎有什么东西，但它几乎是完全透明的。":
						_fail("Hidden ebony mimic exposed its true description")
						return
				elif not "有些不对劲" in body or (index == 2 and (not "一件神器" in body or "凉鞋" in body)):
					_fail("Missing disguise hint or revealed loot: " + body)
					return
				await _sewer_key(KEY_ESCAPE)
			if not await _check_state(page, 0, 1037): return
		"heap":
			var center: Vector2 = canvas.CellCenter(1038)
			for zoom in [2, 1, 3, 4]:
				canvas.AdjustZoom(zoom - canvas.get("TileZoom"))
				center = canvas.CellCenter(1038)
				if canvas.CellAtPoint(center - Vector2(0, 10 * zoom)) != 1038 or canvas.CellAtPoint(center - Vector2(0, 12 * zoom)) != 1005:
					_fail("Chest pick rectangle differs from its drawing at %dx" % zoom)
					return
			if not await _check_state(page, 0, 1037): return
		"held":
			_send(KEY_D, true)
			for i in 500:
				await process_frame
				if page.get("LiveTurnCount") >= 5: break
			await create_timer(.45).timeout
			_send(KEY_D, false)
			if resume.visible or not await _check_state(page, 5, 1042):
				_fail("Held direction survived interruption or created a route")
				return
		"stale":
			await _tap(canvas.CellCenter(1044))
			if not await _check_state(page, 5, 1042): return
			if not resume.visible:
				_fail("Expected a route before focus loss")
				return
			page.notification(NOTIFICATION_APPLICATION_FOCUS_OUT)
			await _sewer_key(KEY_R)
			if not await _check_state(page, 5, 1042): return
		"stairs", "transition":
			var turns := 7 if variant == "transition" else 3
			await _tap(canvas.CellCenter(1037 + turns))
			if variant == "transition":
				if not await _check_state(page, 5, 1042): return
				await _click_control(resume)
			for i in 400:
				await process_frame
				if page.get("LiveDepth") == 2: break
			_send(KEY_D, false)
			await _sewer_key(KEY_R)
			if page.get("LiveDepth") != 2 or page.get("LiveTurnCount") != turns or resume.visible:
				_fail("Floor change retained an action")
				return
			# Depth changes before the floor autosave has finished.
			var deadline := Time.get_ticks_msec() + 10000
			var slot := folder.path_join("slot_1.json")
			var saved
			while Time.get_ticks_msec() < deadline:
				await process_frame
				if not FileAccess.file_exists(slot): continue
				saved = JSON.parse_string(FileAccess.get_file_as_string(slot))
				if saved and saved.dungeon.currentFloor.depth == 2: break
			if not saved or saved.dungeon.currentFloor.depth != 2 or saved.dungeon.turnCount != turns:
				_fail("Floor autosave did not persist the arrival")
				return
			await _wait_frames(3)
		"reload":
			if not _find_button(page, "ActionButton").visible:
				_fail("Quick spell did not survive save")
				return
			await _sewer_key(KEY_X)
			if not await _check_state(page, 0, 1037): return
			if not await _set_spell(page, false): return
			await _sewer_key(KEY_X)
			if not await _check_state(page, 0, 1037): return
		"tome":
			if not await _set_spell(page, true): return
			await _sewer_key(KEY_X)
			if not await _check_state(page, 0, 1037): return
			await _sewer_key(KEY_X)
			if not await _check_state(page, 0, 1037): return
			await _sewer_key(KEY_ESCAPE)
			await _wait_frames(4)
			await _click_control(_find_button(page, "SaveAndReturnButton"))
			if not await _wait_for_saved_title(): return
			var doc = JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("slot_1.json")))
			var tome = doc.dungeon.hero.equippedArtifact1
			if tome.curCharges != 1 or not tome.artifact.has("quickSpell"):
				_fail("Quick cast did not charge once and retain binding")
				return
		_:
			_fail("Unknown P507 variant")
			return
	print("P507 PASS ", variant)
	quit(0)


func _set_spell(page: Node, expected: bool) -> bool:
	for key in ["Equipment2", "ActionCast"]:
		var control := _find_button(page, key)
		if not control: return false
		await _click_control(control)
		await _wait_frames(6)
	var spell := _find_button(page, "ChooseHolyWeapon0")
	if not spell: return false
	await _hold(spell)
	if _find_button(page, "ActionButton").visible != expected:
		_fail("Wrong quick spell binding after hold")
		return false
	return true
