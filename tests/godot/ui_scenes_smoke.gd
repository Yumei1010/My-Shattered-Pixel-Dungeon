extends SceneTree

# Instantiate detached pages so their _ready callbacks cannot start a run or read a save.
var _count := 0
var _failed := false

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_failed = true

func _scan(folder: String) -> void:
	for directory in DirAccess.get_directories_at(folder):
		_scan(folder.path_join(directory))
	for file in DirAccess.get_files_at(folder):
		if not file.ends_with(".tscn"):
			continue
		var path := folder.path_join(file)
		var scene := load(path) as PackedScene
		if scene == null:
			_check(false, "Cannot load " + path)
			continue
		var first := scene.instantiate()
		var second := scene.instantiate()
		_check(first != null and second != null and first != second, "Invalid scene instances: " + path)
		if first is Control and second is Control:
			var initial: bool = second.visible
			first.visible = not initial
			_check(second.visible == initial, "Shared visibility: " + path)
		if first: first.free()
		if second: second.free()
		_count += 1

func _run() -> void:
	_scan("res://scenes/ui")
	_check(_count > 0, "UI scenes missing")
	var scene := preload("res://scenes/ui/panel/common/detail.tscn")
	var left := scene.instantiate() as Panel
	var right := scene.instantiate() as Panel
	root.add_child(left)
	root.add_child(right)
	var title := left.get_node("Scroll/Rows/Heading/Title") as Label
	var body := left.get_node("Scroll/Rows/Description") as RichTextLabel
	var scroll := left.get_node("Scroll") as ScrollContainer
	title.text = "独立窗口"
	body.text = "Test\n".repeat(80)
	await process_frame
	await process_frame
	_check(right.get_node("Scroll/Rows/Heading/Title").text == "", "Title leaked between windows")
	_check(title.get_theme_color("font_color").is_equal_approx(Color(1, 1, 0.267)), "Wrong title color")
	_check(body.get_theme_font_size("normal_font_size") == 6, "Wrong body size")
	_check(body.get_theme_constant("line_separation") == -2, "Wrong line separation")
	_check(left.get_theme_stylebox("panel") == preload("res://resource/art/chrome/window.tres"), "Missing frame")
	left.theme_type_variation = &"scroll_panel"
	_check(left.get_theme_stylebox("panel") != right.get_theme_stylebox("panel"), "Skin changed on both panels")
	scroll.scroll_vertical = 15
	_check(scroll.scroll_vertical > 0 and not scroll.get_v_scroll_bar().visible, "Hidden scrolling broken")
	_check(right.get_node("Scroll").scroll_vertical == 0, "Scroll leaked between instances")
	left.free()
	right.free()
	var menu := preload("res://scenes/ui/panel/dungeon/pause.tscn").instantiate()
	root.add_child(menu)
	var button := menu.get_node("DungeonSettingsButton") as Button
	for state in ["normal", "pressed", "hover", "disabled", "focus"]:
		_check(button.get_theme_stylebox(state) == preload("res://resource/art/chrome/red_button.tres"),
			"Wrong button skin: " + state)
	menu.free()
	# 双实例检查很快，避免退出时托管入口还在异步初始化。
	if root.has_node("GameEntryPoint"):
		var probe = load("res://tools/verify/dungeon_view/DungeonViewSessionProbe.cs").new()
		root.add_child(probe)
		var deadline := Time.get_ticks_msec() + 15000
		while not probe.call("StartCapture"):
			if Time.get_ticks_msec() >= deadline:
				_check(false, "Timed out waiting for application initialization before shutdown")
				break
			await process_frame
		probe.free()
	if not _failed:
		print("UI SCENES PASS: %d scenes, two instances each" % _count)
	quit(1 if _failed else 0)
