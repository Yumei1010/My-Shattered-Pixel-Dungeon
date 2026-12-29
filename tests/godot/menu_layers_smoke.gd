extends SceneTree

func _initialize() -> void:
	_run.call_deferred()

func _frames(count := 3) -> void:
	for i in count:
		await process_frame

func _click(control_name: String) -> void:
	var button := current_scene.find_child(control_name, true, false) as BaseButton
	await _press(button, control_name)

func _press(button: BaseButton, control_name: String) -> void:
	if button == null or not button.is_visible_in_tree() or button.disabled:
		push_error("Unavailable menu button: " + control_name)
		quit(1)
		await process_frame
		return
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = button.get_global_rect().get_center()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		root.push_input(event, true)
	await _frames()

func _back() -> void:
	var key := InputEventKey.new()
	key.keycode = KEY_ESCAPE
	key.pressed = true
	root.push_input(key)
	await _frames()

func _capture(id: String) -> void:
	if "--capture" in OS.get_cmdline_user_args():
		await RenderingServer.frame_post_draw
		if root.get_texture().get_image().save_png("res://artifacts/menu-" + id + ".png") != OK:
			push_error("Menu capture failed")
			quit(1)

func _run() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://artifacts/menu-saves"))
	OS.set_environment("SPD_SAVE_DIR",ProjectSettings.globalize_path("res://artifacts/menu-saves"))
	preload("res://tests/godot/profile_fixture.gd").unlocked(ProjectSettings.globalize_path("res://artifacts/menu-saves"), true)
	change_scene_to_file("res://scenes/ui/spd/title_page.tscn")
	await _frames(15)
	await _click("SettingsButton")
	var menu := current_scene.find_child("SettingsMenu", true, false) as Control
	var panels := menu.get_node("%Panels")
	var bounds := menu.get_global_rect()
	for i in 6:
		await _click("Tab%d" % i)
		var selected := menu.get_node("%Tabs").get_children().filter(func(b): return b.button_pressed)
		if selected.size() != 1 or selected[0].name != "Tab%d" % i:
			push_error("Expected a single active settings tab")
			quit(1)
			return
		var visible := panels.get_children().filter(func(p): return p.visible)
		if visible.size() != 1 or visible[0] != panels.get_child(i) or menu.get_global_rect() != bounds:
			push_error("Settings tab changed frame or selected wrong panel")
			quit(1)
			return
		var heading := visible[0].get_node("%Heading") as Label
		if heading.get_theme_font_size("font_size") != 9 or heading.get_theme_constant("outline_size") != 3:
			push_error("Unexpected settings title size or outline")
			quit(1)
			return
		await _capture("settings%d" % i)
		if i == 2:
			await _click("KeyBindings")
			await _back()
			if not menu.is_visible_in_tree() or current_scene.find_child("KeyHelp", true, false):
				push_error("Key help did not return to settings")
				quit(1)
				return
	var lang := menu.get_node("%LanguagePanel")
	var grid := lang.get_node("%Languages") as GridContainer
	if grid.get_child_count() != 24 or grid.get_rect().end.y > lang.get_node("%Attribution").position.y:
		push_error("Language grid overflows the footer")
		quit(1)
		return
	for language in ["eng", "zht", "zhs"]:
		await _click(language)
		if grid.get_node(language).get_theme_color("font_color").to_html(false) != "ffff44" \
				or (language != "zht" and grid.get_node("zht").get_theme_color("font_color").to_html(false) != "bbbbbb"):
			push_error("Incorrect active or unreviewed language color")
			quit(1)
			return
		await _click("Credits")
		await _back()
	await _click("Tab4")
	var audio := menu.get_node("%AudioPanel")
	var mute := audio.get_node("%music_mute").get_node("%Toggle") as CheckBox
	var effects := audio.get_node("%sfx_mute").get_node("%Toggle") as CheckBox
	var volume := audio.get_node("%music_vol").get_node("%Track") as HSlider
	if mute.get_global_rect().end.x > effects.get_global_rect().position.x:
		push_error("Music and SFX columns are reversed or overlap")
		quit(1)
		return
	var previous := mute.button_pressed
	await _press(mute, "music_mute")
	volume.value = 3
	await _back()
	await _click("SettingsButton")
	audio = current_scene.find_child("AudioPanel", true, false)
	mute = audio.get_node("%music_mute").get_node("%Toggle")
	volume = audio.get_node("%music_vol").get_node("%Track")
	if not audio.is_visible_in_tree() or mute.button_pressed == previous or volume.value != 3:
		push_error("Settings lost audio state or active tab after reopening")
		quit(1)
		return
	await _press(mute, "music_mute")
	await _back()
	await _click("RankingsButton")
	await _capture("rankings")
	await _back()
	await _click("JournalButton")
	await _capture("badges")
	await _click("Tab1")
	await _capture("catalog")
	for i in 4:
		await _click("Section%d" % i)
	await _click("Tab2")
	var guide_error := preload("res://tests/godot/p509_guide.gd").check(current_scene, false)
	if not guide_error.is_empty():
		push_error(guide_error)
		quit(1)
		return
	await _click("Read")
	await _capture("story")
	await _back()
	if current_scene.find_child("Story",true,false) or not current_scene.find_child("Read",true,false):
		push_error("Guide did not retain its place after closing the story")
		quit(1)
		return
	await _click("Tab3")
	for i in 9:
		await _click("Section%d" % i)
		if i == 1:
			await _capture("alchemy")
	await _back()
	await _click("PlayButton")
	await _frames(12)
	for hero in ["mage","rogue","huntress","duelist","cleric"]:
		await _click("HeroBtn_" + hero)
		await _click("HeroInfoButton")
		for tab in [1,2,3]:
			await _click("Tab%d" % tab)
		if not await _verify_skills():
			return
		await _back()
	await _click("HeroBtn_warrior")
	await _frames(25)
	var shade := current_scene.get_node("HeroShade") as TextureRect
	var fade := shade.texture as GradientTexture2D
	var rightmost := current_scene.find_child("HeroBtn_cleric", true, false) as Button
	var portrait := rightmost.get_global_rect()
	var splash := current_scene.get_node("HeroSplash") as TextureRect
	if splash.texture_filter != CanvasItem.TEXTURE_FILTER_NEAREST:
		push_error("Hero splash should preserve pixel edges")
		quit(1)
		return
	var start := maxf(portrait.position.x, splash.get_global_rect().position.x)
	var shade_rect := shade.get_global_rect()
	var fade_start := shade_rect.position.x + shade_rect.size.x * fade.fill_from.x
	var fade_end := shade_rect.position.x + shade_rect.size.x * fade.fill_to.x
	if absf(fade_start - start) > 1 or absf(fade_end - start - portrait.size.x) > 1:
		push_error("Hero shade should fade across the last portrait column")
		quit(1)
		return
	await _capture("selection")
	await _click("OptionsButton")
	await _capture("options")
	await _click("OptionsButton")
	await _click("HeroInfoButton")
	await _capture("hero")
	for i in 4:
		var tab := current_scene.find_child("Tab%d" % i, true, false) as Button
		var icon := tab.get_child(0) as TextureRect
		var skin := tab.get_theme_stylebox("normal")
		var interior := Rect2(skin.get_offset(), tab.size - skin.get_minimum_size())
		if not interior.encloses(icon.get_rect()):
			push_error("Hero tab icon overlaps the border")
			quit(1)
			return
	await _click("Tab1")
	if not current_scene.find_child("Talent_iron_stomach", true, false):
		push_error("Tier two must be visible after earning the level six badge.")
		quit(1)
		return
	await _click("Talent_hearty_meal")
	await _capture("talent")
	await _back()
	if not current_scene.find_child("Talent_hearty_meal",true,false):
		push_error("Closing talent also closed hero details")
		quit(1)
		return
	await _click("Tab2")
	await _click("Info_berserker")
	await _capture("subclass")
	await _back()
	await _click("Tab3")
	await _capture("skills")
	if not await _verify_skills():
		return
	await _back()
	await _back()
	await _frames(10)
	if current_scene.name != "TitlePage":
		push_error("Failed to return to title")
		quit(1)
		return
	current_scene.queue_free()
	await _frames(8)
	print("MENU LAYERS SMOKE PASS")
	quit()

func _verify_skills() -> bool:
	var entries := current_scene.find_children("Info_*", "Button", true, false)
	if entries.size() != 3:
		push_error("Missing armor ability previews")
		quit(1)
		return false
	for entry in entries:
		entry.emit_signal("pressed")
		await _frames(5)
		var detail := current_scene.find_child("AbilityDetail", true, false)
		var buttons := detail.find_children("Talent_*", "TextureButton", true, false)
		if buttons.size() != 4 or not detail.find_child("Talent_heroic_energy", true, false):
			push_error("Missing ability talents: " + entry.name)
			quit(1)
			return false
		var row := buttons[0].get_parent() as Control
		var gap := (row.size.x - 20 * buttons.size()) / (buttons.size() + 1)
		var right := 0.0
		for button in buttons:
			if button.size != Vector2(20,26) or button.texture_normal == null or button.get_node("%Glyph").texture == null:
				push_error("Invalid ability talent slot: " + button.name)
				quit(1)
				return false
			if absf(button.position.x - right - gap) > 1:
				push_error("Uneven ability talent spacing: " + button.name)
				quit(1)
				return false
			right = button.position.x + button.size.x
		if entry.name == "Info_heroic_leap":
			await _capture("leap")
			await _click("Talent_body_slam")
			if not current_scene.find_child("TalentDetail", true, false):
				push_error("Armor talent detail did not open")
				quit(1)
				return false
			await _back()
		await _back()
	return true
