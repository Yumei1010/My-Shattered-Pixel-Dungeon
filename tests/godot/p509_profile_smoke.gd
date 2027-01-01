extends "res://tests/godot/seed_actions_smoke.gd"

# 只在外层测试脚本为本次用例创建的隔离目录里运行。
var directory: String
var scenario: String
var slot: String
var game: Node
var saved: Dictionary
var digest: String


func _run() -> void:
	directory = OS.get_environment("SPD_SAVE_DIR")
	scenario = OS.get_cmdline_user_args()[0]
	slot = directory.path_join("slot_1.json")
	if directory.is_empty() or not FileAccess.file_exists(directory.path_join(".p509-test")) or not FileAccess.file_exists(slot):
		_fail("Missing isolated profile input")
		return
	digest = FileAccess.get_sha256(slot)
	saved = JSON.parse_string(FileAccess.get_file_as_string(slot))
	change_scene_to_file(TITLE_SCENE_PATH)
	if not await _wait_for_scene_name("TitlePage", 300): return
	if scenario == "badges":
		if not await _badges(): return
		await _close_dungeon_sample("P509 PASS badges")
		return
	if not await _tap("PlayButton") or not await _until("SavedRun_slot_1"): return
	match scenario:
		"spending":
			if not await _spending("--reload" in OS.get_cmdline_user_args()): return
		"journal":
			if not await _notes("--reload" in OS.get_cmdline_user_args()): return
		"catalog":
			if not await _run_catalog(): return
		"badge-scroll":
			if not await _badge_scroll(): return
		"language":
			if not await _language("--reload" in OS.get_cmdline_user_args()): return
		"sorting":
			if not await _sorting("--reload" in OS.get_cmdline_user_args()): return
		"invalid", "delete":
			if not await _delete(scenario == "invalid"): return
		"duplicate", "long-seed", "gated":
			if not await _new_seed(): return
		"natural", "custom", "cooldown", "legacy", "shuffle", "points", "barrier", "max", "icons":
			if not await _profile(): return
		_:
			_fail("Unexpected profile case")
			return
	if current_scene.name == "HeroSelectPage":
		await _sewer_key(KEY_ESCAPE)
		if not await _wait_for_scene_name("TitlePage", 300): return
	await _close_dungeon_sample("P509 PASS " + scenario)


func _control(control: String, parent: Node = null) -> Control:
	if not parent: parent = current_scene
	if not parent: return null
	for node in parent.find_children(control, "Control", true, false):
		if node.is_visible_in_tree(): return node
	return null


func _until(control: String, visible := true) -> bool:
	for i in 320:
		await process_frame
		if (_control(control) != null) == visible:
			await _wait_frames(4)
			return true
	_fail("Unexpected visibility: " + control)
	return false


func _tap(control: String, parent: Node = null) -> bool:
	if not parent and not await _until(control): return false
	var target := _control(control, parent) as BaseButton
	if not target or target.disabled or not _check_in_bounds(target, control):
		_fail("Cannot use " + control)
		return false
	await _click_control(target)
	await _wait_frames(5)
	return true


func _shot(name: String) -> void:
	if DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	if root.get_texture().get_image().save_png(directory.path_join(name + ".png")) != OK:
		_fail("Cannot record " + name)


func _delete(invalid: bool) -> bool:
	var remove := "DeleteCorruptSaveButton" if invalid else "DeleteSavedRunButton"
	if not await _tap("SavedRun_slot_1") or not await _until(remove): return false
	await _shot("initial")
	if invalid:
		if _control("ContinueSavedRunButton"):
			_fail("Invalid summary exposed continue")
			return false
		await _sewer_key(KEY_BACKSPACE)
		if not await _until(remove, false) or not await _tap("SavedRun_slot_1"): return false
	if not await _tap(remove) or not await _until("ConfirmButton"): return false
	var confirmation := _control("ConfirmPanel")
	var prompt := _control("Prompt", confirmation)
	var description := _control("Description", confirmation)
	var heading := prompt.get_theme_font("font") as FontVariation if prompt else null
	if not heading or heading.spacing_glyph != 1 or prompt.get_theme_constant("outline_size") != 3 \
			or not description or description.get_theme_constant("outline_size") != 2:
		_fail("Incorrect Chinese save confirmation heading or body style")
		return false
	await _shot("confirm")
	await _sewer_key(KEY_ESCAPE)
	if not await _until("ConfirmButton", false): return false
	if not _control("StartMenu") or FileAccess.get_sha256(slot) != digest or current_scene.name != "TitlePage":
		_fail("Cancelled deletion escaped or wrote the slot")
		return false
	if invalid and not await _tap("SavedRun_slot_1"): return false
	if not await _tap(remove) or not await _tap("ConfirmButton"): return false
	if not await _until("SavedRun_slot_1", false): return false
	if FileAccess.file_exists(slot) or _control("SortButton") or _control("SavedRunPanel"):
		_fail("Last-slot deletion left a stale row or file")
		return false
	await _shot("empty")
	if not await _tap("NewAdventureButton") or not await _wait_for_scene_name("HeroSelectPage", 240): return false
	if _control("CustomSeedEdit") or _control("StartButton") or _control("StartMenu"):
		_fail("Stale selection after deleting final slot")
		return false
	return true


func _live() -> bool:
	game = await _wait_for_scene_name("DungeonPage", 600)
	if not game: return false
	for i in 600:
		await process_frame
		if game.get("HasLiveDungeonSnapshot") and _control("Continue"):
			await _shot("intro")
			if not await _tap("Continue"): return false
			await create_timer(.45).timeout
		if game.get("HasLiveDungeonSnapshot") and not game.get_node("Interlevel").visible:
			await create_timer(.3).timeout
			if _control("Story"):
				await _sewer_key(KEY_ESCAPE)
				await _wait_frames(8)
			return true
	_fail("Missing live game")
	return false


func _stats(panel: Control, seed: String, life: String, amount: String) -> bool:
	var expected := {"Strength":"10 + 2", "Health":life, "Gold":amount, "Seed":seed}
	for key in expected:
		var field := _control(key, panel) as Label
		if not field or field.text != expected[key] or not _check_in_bounds(field, key):
			_fail("Unexpected %s on %s: %s" % [key, panel.name, field.text if field else "missing"])
			return false
	for key in ["SeedTitle", "Seed"]:
		var label := _control(key, panel) as Label
		if (label.get_theme_color("font_color").b < .4) != (seed != "AAA-BSI-TAF"):
			_fail("Seed type not distinguished: " + label.text)
			return false
	return true


func _check_effect_icons(row: Control) -> bool:
	# BuffIndicator frames in SPD 4.0.3. Haste and stamina share a frame.
	var frames := [84, 11, 33, 41, 41, 34, 34, 24, 20, 26, 3]
	var counts := ["3", "6", "6", "20", "100", "6", "6", "2", "5", "2", "4"]
	var tints := [Color.WHITE, Color.WHITE, Color.WHITE, Color(1, .8, 0), Color(.5, 1, .5), Color.GREEN, Color.YELLOW,
			Color.WHITE, Color(1, .5, 2), Color.WHITE, Color(.6, .2, .6)]
	if row.get_child_count() != frames.size():
		_fail("Unexpected effect count in " + row.name)
		return false
	for i in frames.size():
		if row.name == "BuffBar":
			var amount := row.get_child(i).get_node("Value") as Label
			var tint := Color.RED if i in [1, 2, 9, 10] else Color.GREEN
			if amount.text != counts[i] or not amount.modulate.is_equal_approx(Color(tint, .7)) \
					or not row.get_global_rect().encloses(amount.get_global_rect()):
				_fail("Wrong effect counter at %d: %s %s" % [i, amount.text, amount.modulate])
				return false
		var glyph := row.get_child(i).get_node("Glyph") as TextureRect
		var atlas := glyph.texture as AtlasTexture
		var origin := Vector2(frames[i] % 16, floori(frames[i] / 16.0)) * 16
		if not atlas or atlas.region.position != origin or not glyph.modulate.is_equal_approx(tints[i]):
			_fail("Wrong icon or tint in %s at %d" % [row.name, i])
			return false
	return true


func _profile() -> bool:
	if not await _tap("SavedRun_slot_1") or not await _until("ContinueSavedRunButton"): return false
	var hero: Dictionary = saved.dungeon.hero
	var seed := str(hero.get("customSeed")) if hero.get("customSeed") else "AAA-BSI-TAF"
	var shield := int(hero.warrior.shield) + int(hero.warrior.barrier)
	var hp := "17" + ("+%d" % shield if shield else "") + "/%d" % hero.maxHp
	var amount := "≥51" if scenario == "legacy" else "73"
	if not _stats(_control("SavedRunPanel"), seed, hp, amount): return false
	await _shot("details")
	if not await _tap("ContinueSavedRunButton") or not await _live(): return false
	var turn := int(game.get("LiveTurnCount"))
	var before := int(game.get("SnapshotApplyCount"))
	if turn != saved.dungeon.turnCount or hero.gold != 51:
		_fail("Wrong profile state")
		return false
	await _sewer_key(KEY_H)
	if not await _until("HeroMenu"): return false
	if scenario in ["shuffle", "points", "max"]:
		if not await _train(scenario, before): return false
	if _control("Talents") and not await _tap("StatsTab"): return false
	if not _stats(_control("Stats"), seed, hp, amount): return false
	await _shot("stats")
	await _sewer_key(KEY_H)
	if not await _until("HeroMenu", false): return false
	await _sewer_key(KEY_H)
	if not await _until("Stats") or not await _tap("EffectsTab"): return false
	var name := "Barrier" if scenario == "barrier" else "WarriorShield"
	var bar := _control("BuffBar")
	var icon := _control(name, bar)
	if scenario == "icons":
		if not _check_effect_icons(bar) or not _check_effect_icons(_control("Rows", _control("Effects"))):
			return false
		await _shot("icons")
	var value := str(int(hero.warrior.barrier if scenario == "barrier" else (hero.warrior.shield if hero.warrior.shield else hero.warrior.cooldown)))
	if not icon or icon.get_node("Value").text != value or (icon.get_node("Glyph").modulate.r < .4) != (scenario == "cooldown"):
		_fail("Wrong shield value or cooldown")
		return false
	if not await _tap(name, _control("Effects")) or not await _until("EffectDetail"): return false
	var body := _control("Body", _control("EffectDetail"))
	var glyph := body.get_node("Header/Glyph") as TextureRect
	var source := icon.get_node("Glyph") as TextureRect
	if glyph.texture != source.texture or not glyph.modulate.is_equal_approx(source.modulate):
		_fail("Effect detail disagrees with the status bar")
		return false
	if scenario == "barrier" and not glyph.modulate.is_equal_approx(Color(.5, 1, 2)):
		_fail("Barrier lost its blue tint")
		return false
	var description := body.get_node("Scroll/Description") as Label
	if not description.text.contains(value) or description.text.contains("%%") or not _check_in_bounds(body, "Effect"):
		_fail("Incorrect shield duration, text or placement")
		return false
	await _shot("effect")
	await _sewer_key(KEY_BACKSPACE)
	if not await _until("EffectDetail", false) or not _control("Effects"): return false
	await _sewer_key(KEY_H)
	if not await _until("HeroMenu", false) or not await _tap(name, bar) or not await _until("EffectDetail"): return false
	await _shot("icon")
	await _sewer_key(KEY_ESCAPE)
	if not await _until("EffectDetail", false): return false
	var trained := scenario in ["shuffle", "points"]
	if turn != game.get("LiveTurnCount") or int(game.get("SnapshotApplyCount")) != before + (2 if trained else 0):
		_fail("Unexpected turn or mutation while inspecting the profile")
		return false
	if not await _save_slot(game): return false
	var resume: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon
	if resume.turnCount != turn or resume.hero.gold != 51 or (trained and resume.hero.warrior.ranks.values().reduce(func(a, b): return a + b, 0) != 2):
		_fail("Saved profile changed the turn, purse or talent count")
		return false
	return true


func _train(test: String, before: int) -> bool:
	if test == "max":
		if not _control("Stats") or not await _tap("TalentsTab"): return false
	if not await _until("Talents"): return false
	var stars := _control("Stars", _control("Tier1"))
	if not stars or stars.get_child_count() != 5 or (_control("Shuffle1") == null) != (test == "max"):
		_fail("Unexpected number of points or shuffle visibility")
		return false
	if test == "shuffle":
		if not await _tap("Shuffle1") or not await _tap("ShuffleLater"): return false
		if not await _until("RandomTalents", false) or game.get("SnapshotApplyCount") != before:
			_fail("Cancelling shuffle consumed points")
			return false
		for choice in ["ShuffleOne", "ShuffleAll"]:
			if not await _tap("Shuffle1") or not await _until(choice): return false
			await _shot(choice)
			if not await _tap(choice): return false
			if not await _settled(game, saved.dungeon.turnCount): return false
	else:
		for i in (range(2, 3) if test == "max" else range(3)):
			if not await _tap("Talent_hearty_meal") or not await _until("TalentDetail"): return false
			await _shot("rank-%d" % i)
			if (_control("TrainTalent") == null) != (i == 2):
				_fail("Wrong upgrade action for rank %d" % i)
				return false
			if i == 2:
				await _sewer_key(KEY_ESCAPE)
				if not await _until("TalentDetail", false): return false
			else:
				if not await _tap("TrainTalent") or not await _settled(game, saved.dungeon.turnCount): return false
	if _control("Shuffle1") or not _control("Talents") or stars.get_child(0).modulate.r >= .9:
		_fail("Talent view failed to refresh")
		return false
	return true


func _options_clear() -> bool:
	var option := _control("SeedOption")
	var panel := option.get_parent() as Control
	var hint := _control("SeedHintLabel") as Label
	var width := hint.get_theme_font("font").get_string_size(hint.text, HORIZONTAL_ALIGNMENT_LEFT,
		-1, hint.get_theme_font_size("font_size")).x
	var right := hint.position.x + (hint.size.x + minf(width, hint.size.x)) / 2
	if _control("HeroDescription").get_global_rect().intersects(panel.get_global_rect()) or right > panel.position.x:
		_fail("Game options overlap the hero description or seed")
		return false
	if scenario == "duplicate" and root.size == Vector2i(960, 600):
		# 原版中这里是种子图标。仅点按钮中心无法发现面板向右偏移。
		if not option.get_global_rect().has_point(Vector2(266, 416)):
			_fail("Seed icon no longer clickable at its original position")
			return false
	return true


func _new_seed() -> bool:
	if not await _tap("NewAdventureButton") or not await _wait_for_scene_name("HeroSelectPage", 240): return false
	if not await _tap("HeroBtn_warrior") or not await _tap("OptionsButton"): return false
	if _control("RenameOption") or (_control("RandomOption") == null) != (scenario == "gated"):
		_fail("Wrong pre-game option set")
		return false
	await _shot("options")
	if not _options_clear(): return false
	if scenario == "gated":
		for option in ["DailyOption", "ChallengeOption", "SeedOption"]:
			if not await _tap(option): return false
			if _control("CustomSeedEdit") or not _control("SpdChromeWindow"):
				_fail("Unqualified profile bypassed " + option)
				return false
			await _shot("locked-" + option)
			await _sewer_key(KEY_ESCAPE)
			if not await _until("SpdChromeWindow", false): return false
		return FileAccess.get_sha256(slot) == digest
	if not await _tap("RandomOption") or not await _tap("RandomizeCancel"): return false
	if not await _tap("SeedOption") or not await _until("CustomSeedEdit"): return false
	var edit := _control("CustomSeedEdit") as LineEdit
	if scenario == "duplicate":
		edit.text = "42"
		if not await _tap("ApplySeedButton") or not await _tap("SeedOption"): return false
		for code in ["aaa-bsi-taf", "20 260 401"]:
			edit = _control("CustomSeedEdit") as LineEdit
			edit.text = code
			if not await _tap("ApplySeedButton") or not await _until("DuplicateSeed"): return false
			if _control("CustomSeedEdit") or _control("SeedHintLabel").text != "":
				_fail("Duplicate seed retained a previous choice")
				return false
			await _shot("duplicate-" + code)
			await _sewer_key(KEY_ESCAPE)
			if not await _until("DuplicateSeed", false) or not await _tap("SeedOption"): return false
			edit = _control("CustomSeedEdit") as LineEdit
			if not edit or edit.text != "":
				_fail("Duplicate seed persisted")
				return false
	var seed := "ABCDEFGHIJKLMNOPQRST" if scenario == "long-seed" else "1 1"
	edit.text = seed
	if not await _tap("ApplySeedButton") or not await _until("CustomSeedEdit", false): return false
	if not _control("SeedHintLabel").text.ends_with(seed):
		_fail("Custom seed did not survive confirmation")
		return false
	var desc := _control("HeroDescription") as RichTextLabel
	if (not desc or desc.get_content_height() > desc.size.y
			or desc.get_global_rect().end.y > _control("SeedHintLabel").get_global_rect().position.y):
		_fail("Hero description covers the custom seed")
		return false
	if not _options_clear(): return false
	await _shot("selected")
	if not await _tap("StartButton") or not await _live(): return false
	await _sewer_key(KEY_H)
	if not await _until("Stats"): return false
	if _control("Seed", _control("Stats")).text != seed:
		_fail("New run lost custom seed")
		return false
	await _shot("custom")
	await _sewer_key(KEY_ESCAPE)
	if not await _until("HeroMenu", false) or not await _save_slot(game): return false
	var fresh := directory.path_join("slot_2.json")
	if FileAccess.get_sha256(slot) != digest or not FileAccess.file_exists(fresh):
		_fail("New custom run overwritten an existing slot")
		return false
	if JSON.parse_string(FileAccess.get_file_as_string(fresh)).dungeon.hero.customSeed != seed:
		_fail("Seed text changed on disk")
		return false
	if not await _tap("PlayButton") or not await _tap("SavedRun_slot_2") or not await _until("SavedRunPanel"): return false
	await _shot("new-details")
	if _control("Seed", _control("SavedRunPanel")).text != seed:
		_fail("Incorrect seed in resumed slot")
		return false
	return true


func _language(reloaded: bool) -> bool:
	if not await _tap("SavedRun_slot_1") or not await _tap("ContinueSavedRunButton") or not await _live(): return false
	var before := int(game.get("SnapshotApplyCount"))
	var log_view := _control("GameLogLabel") as RichTextLabel
	var arrival := "You return to floor 1 of the dungeon." if reloaded else "你回到了地牢的第1层。"
	if log_view.get_parsed_text() != arrival:
		_fail("Wrong message on resume: " + log_view.get_parsed_text())
		return false
	var bar := _control("BuffBar")
	if not bar: return false
	var initial := "Warrior Shield" if reloaded else "战士护盾"
	if _control("WarriorShield", bar).tooltip_text != initial:
		_fail("Wrong initial HUD language")
		return false
	await _sewer_key(KEY_ESCAPE)
	if not await _tap("DungeonSettingsButton") or not await _tap("Tab5"): return false
	if not await _tap("zht" if reloaded else "eng"): return false
	if not log_view.get_parsed_text().is_empty():
		_fail("Switching language kept prior HUD messages")
		return false
	await _shot("languages-2" if reloaded else "languages-1")
	await _sewer_key(KEY_ESCAPE)
	if not await _until("SettingsMenu", false): return false
	var shield := "意念防護" if reloaded else "Warrior Shield"
	if _control("WarriorShield", bar).tooltip_text != shield:
		_fail("Stale effect tooltip after language change")
		return false
	if not await _tap("WarriorShield", bar) or not await _until("EffectDetail"): return false
	if _control("Title", _control("EffectDetail")).text != shield:
		_fail("Stale effect description after language change")
		return false
	await _shot("shield-2" if reloaded else "shield-1")
	await _sewer_key(KEY_BACKSPACE)
	if not await _until("EffectDetail", false): return false
	if bar.get_child_count() != 3:
		_fail("Missing active status icons")
		return false
	for index in [1, 2]:
		var icon := bar.get_child(index) as Button
		var expected := ["治療", "凍傷"] if reloaded else ["Healing", "Chilled"]
		if icon.tooltip_text != expected[index-1]:
			_fail("Untranslated active status " + icon.tooltip_text)
			return false
		await _click_control(icon)
		if not await _until("EffectDetail"): return false
		var desc := _control("Description", _control("EffectDetail")) as Label
		# p509.py 的 language 档预置 4 回合冻伤。Chill.desc 取实际减速，每回合 10%，最多 50%。
		var marker := (["下一回合治療量:1", "40%"] if reloaded else ["Next heal: 1", "40%"])[index-1] as String
		if not desc or marker not in desc.text or "%d" in desc.text or "%s" in desc.text:
			_fail("Missing or stale effect values")
			return false
		await _shot("status-%d-%s" % [index, "zht" if reloaded else "eng"])
		await _sewer_key(KEY_BACKSPACE)
		if not await _until("EffectDetail", false): return false
	await _sewer_key(KEY_H)
	if not await _until("Stats"): return false
	if (_control("HealthTitle", _control("Stats")).text != ("生命值" if reloaded else "Health")
			or int(game.get("LiveTurnCount")) != saved.dungeon.turnCount or game.get("SnapshotApplyCount") != before):
		_fail("Language change failed or mutated the game")
		return false
	await _shot("language-2" if reloaded else "language-1")
	await _sewer_key(KEY_ESCAPE)
	if not await _until("HeroMenu", false) or not await _save_slot(game): return false
	var actual: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot))
	if actual.run.runId != saved.run.runId or actual.dungeon.turnCount != saved.dungeon.turnCount \
			or actual.dungeon.logs != saved.dungeon.logs:
		_fail("Language switch replaced the active game")
		return false
	return true


func _slot_numbers(rows: Control) -> bool:
	for row in rows.get_children():
		for id in ["Depth", "Level"]:
			var number := _control(id, row) as Label
			var font := number.get_theme_font("font") as FontFile if number else null
			if not font or font.fixed_size != 8 or number.get_theme_font_size("font_size") != 8 \
					or number.get_theme_constant("outline_size") != 0 or number.texture_filter != CanvasItem.TEXTURE_FILTER_NEAREST:
				_fail("Expected pixel digits without a second outline on %s/%s" % [row.name, id])
				return false
	return true


func _sorting(reloaded: bool) -> bool:
	var rows := _control("Slots")
	if _control("NewAdventureButton") or not rows or rows.get_child_count() != 6 or not _control("SortButton"):
		_fail("Wrong number of full slots")
		return false
	if not reloaded:
		for i in 6:
			if rows.get_child(i).name != "SavedRun_slot_%d" % (6 - i):
				_fail("Initial level ordering")
				return false
		if not _slot_numbers(rows): return false
		await _shot("levels")
		if not await _tap("SortButton"): return false
	# 慢机器跨过整分钟时，仍按用例实际保存时间断言。
	var start := Time.get_unix_time_from_datetime_string(str(saved.savedAtUtc).left(19))
	var minutes := floori((Time.get_unix_time_from_system() - start) / 60.0)
	var recent := "1 minute ago" if minutes < 1 else "%d minutes ago" % minutes
	var times := [recent, "%d minutes ago" % (75 + minutes), "34 hours ago", "39 days ago", "3 months ago", " "]
	for i in 6:
		var row := rows.get_child(i)
		var id := 1 if i == 0 else 7 - i
		var elapsed := _control("SavedAt", row) as Label
		if row.name != "SavedRun_slot_%d" % id or not elapsed or elapsed.text != times[i]:
			_fail("Incorrect recent order or age at %d: %s" % [i, elapsed.text if elapsed else "missing"])
			return false
		if (_control("DepthIcon", row).modulate.g > 1) != (id == 3):
			_fail("Missing or misplaced custom seed marker")
			return false
	if not _slot_numbers(rows): return false
	await _shot("recent-reload" if reloaded else "recent")
	if not reloaded: return true
	if not await _tap("SavedRun_slot_5") or not await _tap("DeleteSavedRunButton"): return false
	if not await _until("ConfirmButton"): return false
	await _sewer_key(KEY_ESCAPE)
	if not await _until("ConfirmButton", false) or not _control("SavedRunPanel"): return false
	if not await _tap("DeleteSavedRunButton") or not await _tap("ConfirmButton"): return false
	if not await _until("NewAdventureButton") or not await _until("SavedRun_slot_5", false): return false
	if rows.get_child_count() != 5 or FileAccess.get_sha256(slot) != digest or FileAccess.file_exists(directory.path_join("slot_5.json")):
		_fail("Deleted wrong row after sorting")
		return false
	await _shot("released")
	return await _check_save_fonts()


func _check_save_fonts() -> bool:
	# 关闭系统字体后重新排序，检查新实例和两层弹窗。只在隔离的英文 sorting 档中执行。
	await _sewer_key(KEY_ESCAPE)
	if not await _until("StartMenu", false): return false
	if not await _tap("SettingsButton") or not await _tap("Tab1"): return false
	if not await _until("system_font") or not await _tap("Toggle", _control("system_font")): return false
	await _sewer_key(KEY_ESCAPE)
	if not await _until("SettingsMenu", false): return false
	for action in ["PlayButton", "SortButton", "SavedRun_slot_1", "DeleteSavedRunButton"]:
		if not await _tap(action): return false
		if action == "SortButton" and not _slot_numbers(_control("Slots")): return false
	if not await _until("ConfirmButton"): return false
	for id in ["StartTitle", "HeroName", "SavedAt", "SortButton", "ClassLevel", "HealthTitle", "Prompt", "ConfirmButton"]:
		var field := _control(id)
		var font := field.get_theme_font("font") as FontVariation if field else null
		if not font or not font.base_font.resource_path.ends_with("/pixel_font.ttf"):
			_fail("Save menu ignored the font preference for " + id)
			return false
	return true


func _badges() -> bool:
	if not await _tap("JournalButton") or not await _until("BadgeArea"): return false
	var area := _control("BadgeArea")
	if (area.get_child_count() != 46 or area.get_child(0).name != "death_from_hunger"
			or area.get_child(1).name != "unlock_mage" or not _control("boss_slain_1", area)
			or _control("boss_slain_2", area) or _control("boss_challenge_1", area)):
		_fail("Wrong badge order or prerequisite filtering, count=%d" % area.get_child_count())
		return false
	if root.size.x == 960 and area.get_child(0).get_global_rect().get_center().distance_to(Vector2(300, 106)) > 4:
		_fail("Wrong position of the first badge")
		return false
	await _shot("title-badges")
	await _sewer_key(KEY_TAB)
	if _control("BadgeArea") != area:
		_fail("Title journal cycled like a dungeon window")
		return false
	for id in ["death_from_hunger", "unlock_mage"]:
		if not await _tap(id, area) or not await _until("BadgeDetail"): return false
		for label in ["BadgeTitle", "Description"]:
			var text := _control(label, _control("BadgeDetail")) as Label
			if not text or text.text.is_empty() or text.size.y < text.get_line_height() or not _check_in_bounds(text, label):
				_fail("Invisible badge text in " + label)
				return false
		await _shot(id)
		if not await _tap("DismissBadge") or not await _until("BadgeDetail", false): return false
		if _control("BadgeArea") != area:
			_fail("Badge dismissal also closed the journal")
			return false
	if not await _tap("Tab1") or not await _until("CatalogCount"): return false
	if not await _catalog(): return false
	await _sewer_key(KEY_ESCAPE)
	return await _until("JournalPage", false)


func _badge_scroll() -> bool:
	if not await _tap("SavedRun_slot_1") or not await _tap("ContinueSavedRunButton") or not await _live(): return false
	await _sewer_key(KEY_J)
	if not await _tap("Tab4") or not await _until("BadgeArea"): return false
	var area := _control("BadgeArea")
	var scroll := area.get_child(0) as ScrollContainer
	var last := _control("boss_slain_1", area)
	await _shot("local")
	if not scroll or not last or scroll.get_v_scroll_bar().visible \
			or scroll.get_global_rect().has_point(last.get_global_rect().get_center()):
		_fail("Expected an overflowing run badge list with no visible scrollbar")
		return false
	for i in 2:
		await _click_control(scroll, MOUSE_BUTTON_WHEEL_DOWN)
	await _wait_frames(3)
	if scroll.get_v_scroll_bar().visible or scroll.scroll_vertical <= 0 \
			or not scroll.get_global_rect().encloses(last.get_global_rect()):
		_fail("Cannot reach the last run badge with the scrollbar hidden")
		return false
	await _shot("scrolled")
	if not await _tap("boss_slain_1", area) or not await _until("BadgeDetail"): return false
	if not await _tap("DismissBadge") or not await _tap("OverallBadges"): return false
	if not await _tap("RunBadges") or not await _until("unlock_mage"): return false
	await _sewer_key(KEY_J)
	return await _until("DungeonJournal", false)


func _catalog() -> bool:
	var totals := ["6/171", "4/164", "0/16", "2/36"]
	var samples := [["worn_shortsword", "mages_staff"], ["potion_healing", "potion_strength"], ["rat"], ["lore_1", "lore_2"]]
	for section in range(4):
		if section > 0 and not await _tap("Section" + str(section)): return false
		var heading := _control("CatalogCount") as Label
		if not heading or not heading.text.ends_with("(" + totals[section] + ")"):
			_fail("Incorrect catalog count: " + (heading.text if heading else "missing"))
			return false
		await _shot("catalog-" + str(section))
		for id in samples[section]:
			var unlocked: bool = id in ["worn_shortsword", "potion_healing", "lore_1"]
			var button := "Catalog_" + str(id)
			var sprite := _control("Sprite", _control(button)) as TextureRect
			if not sprite or not sprite.texture or sprite.modulate != (Color.WHITE if unlocked else Color.BLACK):
				_fail("Incorrect silhouette for " + str(id))
				return false
			if id == "potion_healing" and sprite.texture != preload("res://resource/art/items/potion_holder.tres"):
				_fail("Title catalog displayed a run-specific potion")
				return false
			var detail := "Story" if id == "lore_1" else "CatalogDetail"
			if not await _tap(button) or not await _until(detail): return false
			var labels := _control(detail).find_children("*", "Label", true, false)
			if labels.is_empty() or labels[0].text.is_empty() or (labels[0].text == "???") == unlocked:
				_fail("Disclosed hidden catalog entry or missing identified name")
				return false
			if section == 0: await _shot("catalog-" + str(id))
			await _sewer_key(KEY_ESCAPE)
			if not await _until(detail, false) or _control("CatalogCount") != heading:
				_fail("Closing a detail discarded the current section")
				return false
	if FileAccess.get_sha256(slot) != digest:
		_fail("Browsing the catalog modified a save")
		return false
	return true


func _run_catalog() -> bool:
	if not await _tap("SavedRun_slot_1") or not await _tap("ContinueSavedRunButton") or not await _live(): return false
	var turn := int(game.get("LiveTurnCount"))
	await _sewer_key(KEY_J)
	if not await _tap("Tab3") or not await _until("CatalogCount"): return false
	var scroll := _control("DungeonJournal").find_children("*", "ScrollContainer", true, false).front() as ScrollContainer
	for group in [0, 1]:
		if group == 1 and not await _tap("Section1"): return false
		if scroll.get_v_scroll_bar().visible:
			_fail("Catalog must scroll without a visible scrollbar")
			return false
		var title := _control("CatalogTitle") as Label
		var count := _control("CatalogCount") as Label
		if not title or not count or title.get_theme_color("font_color").to_html(false) != "ffff44" \
				or count.get_theme_color("font_color") != Color.WHITE or title.get_rect().end.x > count.position.x:
			_fail("Catalog heading and progress must be separate, legible gold and white labels")
			return false
		var cells := scroll.find_children("Catalog_*", "Button", true, false)
		if cells.size() != [171, 164][group]:
			_fail("Unexpected number of catalog items")
			return false
		var last_row := cells.back().get_parent() as Control
		if last_row != last_row.get_parent().get_child(-1):
			_fail("Catalog must end with the final item grid, without a second identification list")
			return false
		if group == 0:
			var rings := scroll.find_children("Catalog_ring_*", "Button", true, false)
			var known := _control("Catalog_ring_might")
			var ring_row := known.get_parent() as Control
			var heading := ring_row.get_parent().get_child(ring_row.get_index() - 1)
			if rings.size() != 12 or not rings.all(func(b): return b.get_parent() == ring_row) \
					or not heading.get_children().any(func(c): return c is Label and c.text == "(1/12):") \
					or not known.has_node("TypeIcon") or known.get_node("Sprite").texture.region != Rect2(112, 224, 8, 10) \
					or _control("Catalog_ring_wealth").has_node("TypeIcon"):
				_fail("Expected one row of twelve rings with only the known sapphire ring identified")
				return false
			scroll.scroll_vertical = int(ring_row.position.y) - 30
			await _wait_frames(3)
			await _shot("rings")
			if not await _tap("Catalog_ring_might") or not await _until("CatalogDetail"): return false
			await _sewer_key(KEY_ESCAPE)
			if not await _until("CatalogDetail", false): return false
			if scroll.scroll_vertical <= 0:
				_fail("Closing the ring detail reset the scroll position")
				return false
		else:
			var prior := _control("Catalog_potion_strength")
			if prior.get_node("Sprite").texture != preload("res://resource/art/items/potion_holder.tres") \
					or not prior.has_node("TypeIcon") or _control("Catalog_potion_healing").get_node("Sprite").texture.region.position.y != 352:
				_fail("Catalog mixed past discoveries with the current run's identified appearances")
				return false
			await _shot("consumables")
		scroll.scroll_vertical = int(scroll.get_v_scroll_bar().max_value)
		await _wait_frames(3)
		if not scroll.get_global_rect().has_point(last_row.get_global_rect().get_center()):
			_fail("Last catalog row is not visible at the end of the scroll range")
			return false
		await _shot("end-" + str(group))
	await _sewer_key(KEY_J)
	if not await _until("DungeonJournal", false): return false
	if game.get("LiveTurnCount") != turn:
		_fail("Browsing the catalog advanced the turn")
		return false
	return true


func _new_note(button: String, target: String, title: String) -> bool:
	if not await _tap("JournalAdd") or not await _tap("NewNote" + button): return false
	if not target.is_empty():
		if not await _until(target): return false
		if button == "Inventory":
			var gold := _control("BagGold") as Label
			var digits := gold.get_theme_font("font") as FontFile if gold else null
			if not digits or digits.fixed_size != 8 \
					or gold.get_theme_color("font_color").to_html(false) != "ffff44":
				_fail("Expected a gold bitmap counter in the inventory picker")
				return false
		if button == "Type":
			var label := _control(target).tooltip_text
			if not label in ["猩红药剂", "猩紅藥劑", "Crimson Potion"]:
				_fail("Unexpected unknown appearance: " + label)
				return false
			for i in 36:
				var icon := _control("NoteType" + str(i))
				if not icon or not _check_in_bounds(icon, icon.name): return false
		await _shot("choose-" + button)
		if not await _tap(target): return false
	if not await _until("NoteInput"): return false
	var field := _control("NoteInput") as LineEdit
	if not field.has_focus() or not _control("NoteConfirm").disabled:
		_fail("Empty title enabled or missing focus")
		return false
	for character in title:
		var event := InputEventKey.new()
		event.unicode = character.unicode_at(0)
		event.keycode = event.unicode
		event.pressed = true
		root.push_input(event, true)
	await _wait_frames(3)
	if field.text != title or absf(field.get_global_rect().get_center().x - root.get_visible_rect().size.x / 2) > 2:
		_fail("Unexpected note field content or position")
		return false
	await _shot("input-" + button)
	if not await _tap("NoteConfirm") or not await _until("NoteTitle"): return false
	if _control("NoteTitle").text != title or not _control("DungeonJournal") or _control("AddJournalNote"):
		_fail("Unexpected note title or parent after creation")
		return false
	await _sewer_key(KEY_ESCAPE)
	return await _until("ItemNote", false)


func _notes(reloaded: bool) -> bool:
	if not await _tap("SavedRun_slot_1") or not await _tap("ContinueSavedRunButton") or not await _live(): return false
	var before := int(game.get("SnapshotApplyCount"))
	await _sewer_key(KEY_J)
	if not await _until("JournalAdd"): return false
	var text := "route509" + "W".repeat(42)
	var body := "[b]page5[/b]\n_x_"
	if not reloaded:
		if not await _tap("JournalIronKey1") or not await _until("JournalKey"): return false
		await _shot("where")
		await _sewer_key(KEY_ESCAPE)
		if not await _until("JournalKey", false) or not _control("JournalCrystalKey1"): return false
		if not await _tap("JournalAdd") or not await _until("NewNoteFloor"): return false
		await _shot("source")
		if not await _tap("NewNoteFloor") or not await _tap("NoteFloor1"): return false
		if not await _tap("NoteCancel") or not await _until("NoteInput", false): return false
		if not _control("NoteFloor1"):
			_fail("Cancelling a floor note must return to floor selection")
			return false
		await _sewer_key(KEY_ESCAPE)
		if not await _until("NoteFloors", false) or not _control("NewNoteFloor"): return false
		await _sewer_key(KEY_ESCAPE)
		if not await _until("AddJournalNote", false): return false
		if int(game.get("SnapshotApplyCount")) != before:
			_fail("Cancelling a new journal note changed the run")
			return false
		if not await _new_note("Text", "", text): return false
		if not await _new_note("Floor", "NoteFloor1", "one"): return false
		if not await _new_note("Type", "NoteType0", "red"): return false
		if not await _tap("JournalAdd") or not await _tap("NewNoteType") or not await _until("NoteType0"): return false
		if not _control("NoteType0").disabled or _control("NoteType1").disabled:
			_fail("Incorrect duplicate appearance selection")
			return false
		await _sewer_key(KEY_ESCAPE)
		if not await _tap("NewNoteInventory") or not await _until("InventoryWindow"): return false
		await _sewer_key(KEY_ESCAPE)
		if not await _until("InventoryWindow", false) or not await _until("AddJournalNote"): return false
		await _sewer_key(KEY_ESCAPE)
		if not await _new_note("Inventory", "BagSlot0", "blade"): return false
		if not await _new_note("Text", "", "extra"): return false
		if not await _tap("JournalAdd") or not await _until("ItemNoteFull"): return false
		await _shot("limit")
		if not await _tap("NoteDismiss"): return false

	if not await _until("JournalNoteCount"): return false
	var last_x := -1.0
	var names := ["JournalNote0", "JournalNote1", "JournalNote2", "JournalItemNote0", "JournalNote3"]
	var titles := [text, "one", "red", "blade", "extra"]
	for index in names.size():
		var b := _control(names[index])
		if not b or b.tooltip_text != titles[index] or b.global_position.x <= last_x:
			_fail("Journal creation order or label changed: " + names[index])
			return false
		last_x = b.global_position.x
	var floor_note := _control("JournalNote1")
	var iron_key := _control("JournalIronKey1")
	var depth := floor_note.get_node_or_null("Quantity") as Label
	var count := iron_key.get_node_or_null("Quantity") as Label
	if not depth or not count or depth.text != "1" or count.text != "2" \
			or depth.get_theme_font("font") != game.find_child("GoldLabel", true, false).get_theme_font("font") \
			or count.get_theme_font("font") != depth.get_theme_font("font") \
			or floor_note.size != iron_key.size or floor_note.position.y != iron_key.position.y:
		_fail("Expected matching bitmap counters and aligned journal cells")
		return false
	await _shot("resumed" if reloaded else "five")
	if not await _tap("JournalNote0") or not await _until("NoteTitle"): return false
	var heading := _control("NoteTitle") as Label
	var below := _control("NoteBody" if reloaded else "NoteEdit")
	if heading.get_line_count() < 3 or heading.get_global_rect().end.y > below.get_global_rect().position.y:
		_fail("Long note title overlaps its body or edit controls")
		return false
	if not reloaded:
		if not await _tap("NoteWrite") or not await _until("NoteInput"): return false
		var edit := _control("NoteInput") as TextEdit
		edit.text = "x".repeat(500)
		await _wait_frames(2)
		if _control("NoteConfirm").disabled:
			_fail("500 character body rejected")
			return false
		edit.insert_text_at_caret("x")
		await _wait_frames(2)
		if not _control("NoteConfirm").disabled:
			_fail("Confirm button enabled for 501 characters")
			return false
		edit.text = "x".repeat(501)
		await _wait_frames(2)
		if not _control("NoteConfirm").disabled:
			_fail("Invalid body enabled after text replacement")
			return false
		edit.text = body
		if not await _tap("NoteConfirm"): return false
	if not await _until("NoteBody"): return false
	if _control("NoteBody").text != body or _control("NoteBody").bbcode_enabled or _control("NoteTitle").text != text:
		_fail("Player text lost or interpreted as markup")
		return false
	await _shot("readback" if reloaded else "written")
	await _sewer_key(KEY_ESCAPE)
	if reloaded:
		if not await _tap("JournalNote3") or not await _tap("NoteDelete") or not await _tap("NoteCancel"): return false
		if not await _until("NoteDelete") or _control("NoteTitle").text != "extra": return false
		if not await _tap("NoteDelete") or not await _tap("NoteConfirm"): return false
		if not await _until("JournalNoteCount") or not await _until("ItemNote", false): return false
		if _control("JournalNote3") or not _control("JournalNoteCount").text.ends_with("(4/5)"):
			_fail("Incorrect journal after confirmed removal")
			return false
		await _shot("four")
	await _sewer_key(KEY_ESCAPE)
	if not await _until("DungeonJournal", false): return false
	if game.get("LiveTurnCount") != saved.dungeon.turnCount or game.get("LiveHeroCell") != saved.dungeon.hero.cell \
			or int(game.get("SnapshotApplyCount")) - before != (1 if reloaded else 6):
		_fail("Notes spent time, moved the hero, or duplicated a command")
		return false
	if not await _save_slot(game): return false
	var dungeon: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon
	var hero: Dictionary = dungeon.hero
	var notes: Array = hero.get("journalNotes", [])
	if dungeon.turnCount != saved.dungeon.turnCount or hero.cell != saved.dungeon.hero.cell \
			or notes.size() != (3 if reloaded else 4) or notes[0].body != body or notes[1].depth != 1 \
			or notes[2].definitionId != "potion_experience" or "potion_experience" in hero.identifiedTypes \
			or hero.itemNotes.size() != 1 or hero.itemNotes[0].itemId != hero.equippedWeapon.itemId \
			or (not reloaded and notes[3].itemsBefore != 1) or hero.keys != saved.dungeon.hero.keys:
		_fail("Wrong saved journal, keys, item binding or identified appearance")
		return false
	return true


func _spending(reloaded: bool) -> bool:
	if not await _tap("SavedRun_slot_1") or not await _until("SavedRunPanel"): return false
	var total := _control("Gold", _control("SavedRunPanel")) as Label
	if not total or total.text != "73":
		_fail("Slot total used the purse balance")
		return false
	await _shot("after-details" if reloaded else "before-details")
	if not await _tap("ContinueSavedRunButton") or not await _live(): return false
	var label := _control("GoldLabel") as Label
	if not label or label.text != str(int(saved.dungeon.hero.gold)):
		_fail("Inventory balance does not match the saved purse")
		return false
	var turn := int(saved.dungeon.turnCount)
	if not reloaded:
		await _shot("purse-before")
		for i in 20:
			await _sewer_key(KEY_SPACE)
			turn += 1
			for frame in 480:
				await process_frame
				if game.get("LiveTurnCount") == turn and not game.get("IsPresenting") and not game.get("HasPendingIntentRequest"):
					break
			if game.get("LiveTurnCount") != turn:
				_fail("Waiting for the armband did not take one turn")
				return false
			if label.text != "73": break
	if label.text != "72":
		_fail("Expected the first real armband deduction, got " + label.text)
		return false
	await _sewer_key(KEY_H)
	if not await _until("Stats"): return false
	if _control("Gold", _control("Stats")).text != "73" or label.text != "72":
		_fail("One lost coin changed the collected total")
		return false
	await _shot("stats-restored" if reloaded else "purse-after")
	await _sewer_key(KEY_H)
	if not await _until("HeroMenu", false) or not await _save_slot(game): return false
	var dungeon: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(slot)).dungeon
	if dungeon.turnCount != turn or dungeon.hero.gold != 72 or dungeon.hero.goldCollected != 73:
		_fail("Saving changed the armband debit, total or turn")
		return false
	return true
