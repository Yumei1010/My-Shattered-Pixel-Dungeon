extends Node
## Owns the clock/material of one visual instance. No global TIME or shared writes.
@export var autoplay := true
var elapsed_seconds := 0.0
var _owned_material: ShaderMaterial


func _ready() -> void:
	var visual := get_parent() as CanvasItem
	if visual == null or not visual.material is ShaderMaterial:
		push_error("MaterialClock requires a CanvasItem with a ShaderMaterial.")
		set_process(false)
		return
	_owned_material = visual.material.duplicate() as ShaderMaterial
	visual.material = _owned_material
	seek(0.0)


func _process(delta: float) -> void:
	if autoplay:
		seek(elapsed_seconds + delta)


func seek(seconds: float) -> void:
	if not is_finite(seconds) or seconds < 0.0:
		push_error("Material time must be finite and non-negative.")
		return
	elapsed_seconds = seconds
	if _owned_material != null:
		_owned_material.set_shader_parameter("elapsed_seconds", elapsed_seconds)


func _exit_tree() -> void:
	set_process(false)
