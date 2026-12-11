extends Control
## Standalone authoring surface. No application services or game events.

var _effects: Array[Node] = []
var _clocks: Array[Node] = []
var _cycle := 0.0
var _paused := false


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var background := ColorRect.new()
	background.color = Color.html("131b27")
	background.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(background)
	var layout := VBoxContainer.new()
	layout.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layout.add_theme_constant_override("separation", 8)
	add_child(layout)
	var bar := HBoxContainer.new()
	layout.add_child(bar)
	var title := Label.new()
	title.text = "SPD 4.0.3 | Effects and materials | 60 Hz cosmetic preview"
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	bar.add_child(title)
	var pause := Button.new()
	pause.text = "Pause / Resume"
	pause.pressed.connect(_toggle_pause)
	bar.add_child(pause)
	var replay := Button.new()
	replay.text = "Replay"
	replay.pressed.connect(_restart)
	bar.add_child(replay)
	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	layout.add_child(scroll)
	var grid := GridContainer.new()
	grid.columns = 5
	grid.add_theme_constant_override("h_separation", 6)
	grid.add_theme_constant_override("v_separation", 6)
	scroll.add_child(grid)
	var catalog = JSON.parse_string(FileAccess.get_file_as_string("res://resource/catalog/shattered_effects.json"))
	for entry in catalog.effects:
		var cell := _cell(grid, entry.id, entry.kind)
		var player = load(entry.scene).instantiate()
		cell.add_child(player)
		player.position = Vector2(22, 70) if entry.kind in ["beam", "lightning", "missile"] else Vector2(91, 85)
		player.scale = Vector2.ONE * (2.0 if entry.kind in ["beam", "lightning", "missile"] else 3.0)
		_effects.append(player)
	for entry in catalog.materials:
		var cell := _cell(grid, entry.id, "material")
		var visual = load(entry.scene).instantiate()
		cell.add_child(visual)
		visual.position = Vector2(59, 50) if entry.id.begins_with("water_") else Vector2(91, 85)
		if not entry.id.begins_with("water_"):
			visual.scale = Vector2.ONE * 4
		_clocks.append(visual.get_node("Clock"))


func _cell(grid: GridContainer, text: String, kind: String) -> Control:
	var cell := Panel.new()
	cell.custom_minimum_size = Vector2(181, 140)
	cell.clip_contents = true
	var style := StyleBoxFlat.new()
	style.bg_color = Color.html("263140")
	style.border_color = Color.html("52667b")
	style.set_border_width_all(1)
	cell.add_theme_stylebox_override("panel", style)
	grid.add_child(cell)
	var label := Label.new()
	label.position = Vector2(6, 4)
	label.text = text + "\n" + kind
	label.add_theme_font_size_override("font_size", 12)
	cell.add_child(label)
	return cell


func _process(delta: float) -> void:
	if not _paused:
		_cycle += delta
		if _cycle >= 5.0:
			_restart()


func _toggle_pause() -> void:
	_paused = not _paused
	for player in _effects:
		player.set_process(not _paused and player.playing)
	for clock in _clocks:
		clock.autoplay = not _paused


func _restart() -> void:
	_cycle = 0.0
	for player in _effects:
		player.play()
		player.set_process(not _paused)
	for clock in _clocks:
		clock.seek(0.0)


func _exit_tree() -> void:
	_effects.clear()
	_clocks.clear()
