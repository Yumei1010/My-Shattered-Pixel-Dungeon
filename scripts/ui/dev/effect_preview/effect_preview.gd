extends Control
## Standalone authoring surface. No application services or game events.

var _effects: Array[Node] = []
var _clocks: Array[Node] = []
var _cycle := 0.0
var _paused := false


func _ready() -> void:
	var grid: GridContainer = $Layout/Scroll/Grid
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
	var cell := preload("res://scenes/ui/dev/effect_preview/cell.tscn").instantiate() as Panel
	cell.get_node("Caption").text = text + "\n" + kind
	grid.add_child(cell)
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
