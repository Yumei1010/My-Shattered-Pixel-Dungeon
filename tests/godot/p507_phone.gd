extends Node

# 仅在独立的手机验收副本中作为自动加载项。读数保留在进程内。
const SAMPLE_DELAY := 2.0
var _title_id := 0
var _visits := 0
var _first_title_ms := -1
var _baseline := "n/a"


func _ready() -> void:
	get_tree().scene_changed.connect(_on_scene)
	_on_scene.call_deferred()


func _on_scene() -> void:
	var title := get_tree().current_scene
	if title == null or title.name != &"TitlePage" or title.get_instance_id() == _title_id:
		return
	_title_id = title.get_instance_id()
	if _first_title_ms < 0:
		_first_title_ms = Time.get_ticks_msec()
	_visits += 1
	var line := Label.new()
	line.name = &"PhoneCheck"
	line.mouse_filter = Control.MOUSE_FILTER_IGNORE
	line.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	line.add_theme_color_override("font_color", Color("ffe7ac"))
	line.add_theme_color_override("font_outline_color", Color("110f0f"))
	title.add_child(line)
	line.set_anchors_and_offsets_preset(Control.PRESET_TOP_WIDE)
	title.resized.connect(_fit.bind(line))
	_fit(line)
	line.text = _summary("...")
	get_tree().create_timer(SAMPLE_DELAY, false).timeout.connect(_sample.bind(_title_id))


func _fit(line: Label) -> void:
	var size := line.get_parent_area_size()
	var pixels := maxi(10, floori(minf(size.x / 44.0, size.y / 34.0)))
	line.add_theme_font_size_override("font_size", pixels)
	line.add_theme_constant_override("outline_size", maxi(2, roundi(pixels * 0.14)))
	line.position.y = roundf(size.y * 0.012)


func _sample(expected_id: int) -> void:
	var scene := get_tree().current_scene
	if scene == null or scene.get_instance_id() != expected_id:
		return
	var line := scene.get_node_or_null("PhoneCheck") as Label
	if line == null:
		return
	var kib := _pss_kib()
	var now := str(roundi(kib / 1024.0)) if kib > 0 else "n/a"
	if _visits == 1:
		_baseline = now
	line.text = _summary(now)


func _summary(now: String) -> String:
	return "test.4    Title #%d    %d ms    PSS %s / %s MiB" % [
		_visits, _first_title_ms, _baseline, now]


func _pss_kib() -> int:
	if not OS.has_feature("android") or not Engine.has_singleton("JavaClassWrapper"):
		return -1
	var bridge = Engine.get_singleton("JavaClassWrapper")
	var debug = bridge.wrap("android.os.Debug")
	if bridge.get_exception() != null or debug == null:
		return -1
	var result = debug.getPss()
	if bridge.get_exception() != null or not result is int:
		return -1
	return result
