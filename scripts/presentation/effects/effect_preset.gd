class_name SpdEffectPreset
extends Resource
## Immutable authoring data. Timing/area for standalone pours is a preview choice.

@export var effect_id: StringName
@export_enum("particles", "missile", "ripple", "wound", "surprise", "beam", "lightning", "flare") var kind: String = "particles"
@export var profile: StringName = &"flame"
@export var texture: Texture2D
@export var additive: bool = false
@export var duration: float = 1.0
@export var emission_interval: float = 0.04
@export var burst_count: int = 0
@export var emission_rect := Rect2(-4, -4, 8, 8)
@export var endpoint := Vector2(64, 0)
@export var travel_speed: float = 200.0
@export var tint := Color.WHITE
@export var replace_color := false
@export var ray_count: int = 8
@export var radius: float = 24.0


func validate() -> String:
	if not kind in ["particles", "missile", "ripple", "wound", "surprise", "beam", "lightning", "flare"]:
		return "Unknown effect kind."
	if effect_id.is_empty() or not is_finite(duration) or duration <= 0.0 or duration > 120.0:
		return "Effect ID and positive finite duration are required."
	if not endpoint.is_finite() or not emission_rect.position.is_finite() or not emission_rect.size.is_finite():
		return "Effect geometry must be finite."
	if emission_rect.size.x < 0.0 or emission_rect.size.y < 0.0 or burst_count < 0 or burst_count > 4096:
		return "Invalid emission bounds or count."
	if not is_finite(emission_interval) or emission_interval < 0.0001:
		return "Emission interval must be positive and finite."
	if kind == "missile" and (not is_finite(travel_speed) or travel_speed <= 0.0):
		return "Missile speed must be positive and finite."
	if kind in ["beam", "lightning", "ripple", "wound", "surprise"] and texture == null:
		return "Textured effect requires a texture."
	if profile in [&"healing", &"question", &"light", &"toxic", &"corrosion_gas", &"paralysis_gas", &"steam", &"star", &"jet"] and kind in ["particles", "missile"] and texture == null:
		return "Speck particle requires a texture."
	if kind == "flare" and (ray_count < 1 or ray_count > 128 or radius <= 0.0 or not is_finite(radius)):
		return "Invalid flare geometry."
	return ""
