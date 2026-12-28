class_name SpdEffectPlayer
extends Node2D
## SPD 4.0.3 presentation adaptation. GPL-3.0-or-later.
## Copyright (C) 2012-2015 Oleg Dolya; 2014-2026 Evan Debenham.

const Motion = preload("res://scripts/presentation/effects/effect_motion.gd")
const MIX_SHADER = preload("res://resource/shaders/noosa_color.gdshader")
const ADD_SHADER = preload("res://resource/shaders/noosa_additive.gdshader")
const STEP := 1.0 / 60.0
@export var preset: SpdEffectPreset
@export var autoplay := true
@export var preview_seed: int = 403

var _continuous := false
var _draining := false
var playing := false
var elapsed_seconds := 0.0
var completed := false
var _rng := RandomNumberGenerator.new()
var _particles: Array[Dictionary] = []
var _accumulator := 0.0
var _emission_time := 0.0
var _emit_index := 0
var _age_steps := 0
var _lightning_mid := Vector2.ZERO
var _flare_texture: GradientTexture1D


# 只修改每个持续发射器的副本，避免改动预览或其它地块的共享资源。
func configure_field(profile: StringName, interval: float, light: bool, seed_value: int, burst_count := 0, centered := false, pour_count := 0) -> void:
	preset = preset.duplicate()
	preset.profile = profile
	if profile == &"bubble":
		preset.texture = preload("res://resource/art/specks/bubble.tres")
	elif profile == &"question":
		preset.texture = preload("res://resource/art/specks/question.tres")
	elif profile == &"light":
		preset.texture = preload("res://resource/art/specks/light.tres")
	elif profile == &"scream":
		preset.texture = preload("res://resource/art/specks/scream.tres")
	elif profile == &"rock":
		preset.texture = preload("res://resource/art/specks/rock.tres")
	preset.additive = light
	preset.emission_interval = interval
	preset.emission_rect = Rect2(8, 8, 0, 0) if centered or profile == &"blast" else Rect2(0, 0, 16, 16)
	preset.burst_count = burst_count
	preview_seed = seed_value
	_continuous = burst_count == 0 and pour_count == 0
	if pour_count > 0:
		preset.duration = interval * pour_count


# 只移动发射范围，已发出的粒子仍停留在地图上的原位置。
func track_emitter(bounds: Rect2) -> void:
	preset.emission_rect = Rect2(bounds.position - position, bounds.size)


# 献祭之火越来越旺时，保留已放出的粒子和发射进度。
func set_field_interval(interval: float) -> void:
	if _continuous and interval > 0.0 and preset.emission_interval != interval:
		_emission_time *= interval / preset.emission_interval
		preset.emission_interval = interval


func sync_emission(clock: float) -> void:
	if _continuous and preset.emission_interval > 0.0:
		_emission_time = fposmod(clock, preset.emission_interval)


func stop_emitting() -> void:
	_draining = true


func _ready() -> void:
	texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	if autoplay:
		play()


func play() -> bool:
	stop()
	if preset == null:
		push_error("EffectPlayer requires a preset.")
		return false
	var error := preset.validate()
	if not error.is_empty() or (preset.kind in ["particles", "missile"] and not String(preset.profile) in Motion.PROFILES):
		push_error("Invalid effect preset: " + str(preset.effect_id) + " " + error)
		return false
	_rng.seed = preview_seed
	_particles.clear()
	_accumulator = 0.0
	_age_steps = 0
	elapsed_seconds = 0.0
	_emit_index = 0
	_draining = false
	completed = false
	playing = true
	_emission_time = preset.emission_interval - _random_range(0.0, preset.emission_interval)
	var owned := ShaderMaterial.new()
	owned.shader = ADD_SHADER if preset.additive else MIX_SHADER
	if preset.replace_color:
		owned.set_shader_parameter("color_mul", Vector4(0, 0, 0, 1))
		owned.set_shader_parameter("color_add", Vector4(preset.tint.r, preset.tint.g, preset.tint.b, 0))
	material = owned
	texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR if preset.kind == "flare" else CanvasItem.TEXTURE_FILTER_NEAREST
	_lightning_mid = preset.endpoint * 0.5 + Vector2(_random_range(-4.0, 4.0), _random_range(-4.0, 4.0))
	if preset.kind == "flare":
		var gradient := Gradient.new()
		gradient.offsets = PackedFloat32Array([0.0, 0.25, 0.5, 0.75, 1.0])
		gradient.colors = PackedColorArray([Color.WHITE, Color(1, 1, 1, 187.0/255), Color(1, 1, 1, 136.0/255), Color(0, 1, 1, 0), Color(1, 1, 1, 0)])
		_flare_texture = GradientTexture1D.new()
		_flare_texture.gradient = gradient
		_flare_texture.width = 5
	set_process(true)
	queue_redraw()
	return true


func stop() -> void:
	playing = false
	completed = false
	_particles.clear()
	set_process(false)
	queue_redraw()


func seek(seconds: float) -> bool:
	if not is_finite(seconds) or seconds < 0.0 or seconds > 120.0:
		push_error("Effect seek time must be in [0, 120] seconds.")
		return false
	if not play():
		return false
	for index in range(int(floor(seconds / STEP + 0.000001))):
		if completed:
			break
		_step()
	queue_redraw()
	return true


func particle_snapshot() -> Array[Dictionary]:
	return _particles.duplicate(true)


func _process(delta: float) -> void:
	if not playing:
		return
	_accumulator += delta
	while _accumulator + 0.0000001 >= STEP and playing:
		_accumulator -= STEP
		_step()
	queue_redraw()


func _step() -> void:
	var before := elapsed_seconds
	_age_steps += 1
	elapsed_seconds = _age_steps * STEP
	if preset.kind in ["particles", "missile"]:
		var duration := preset.duration if preset.kind == "particles" else preset.endpoint.length() / preset.travel_speed
		if not _draining and (_continuous or before < duration):
			if preset.burst_count > 0 and _emit_index == 0:
				for index in range(preset.burst_count):
					if not _emit_particle(before):
						return
			elif preset.burst_count == 0:
				_emission_time += STEP
				while _emission_time > preset.emission_interval:
					_emission_time -= preset.emission_interval
					if not _emit_particle(before):
						return
		var emitter := Vector2.ZERO
		if preset.profile == &"force":
			emitter = preset.endpoint.limit_length(before * preset.travel_speed)
		for particle in _particles:
			Motion.step(particle, STEP, _random_range, emitter)
		_particles = _particles.filter(func(p: Dictionary) -> bool: return p.left > 0.0)
		if (_draining or (not _continuous and (preset.burst_count > 0 or elapsed_seconds >= duration))) and _particles.is_empty():
			_complete()
	else:
		if preset.kind == "lightning":
			_lightning_mid = preset.endpoint * 0.5 + Vector2(_random_range(-4.0, 4.0), _random_range(-4.0, 4.0))
		if elapsed_seconds >= preset.duration:
			_complete()


func _emit_particle(age: float) -> bool:
	if _particles.size() >= 4096:
		push_error("Effect particle capacity exceeded.")
		stop()
		return false
	var particle := Motion.create_particle(preset.profile, _random_range)
	var point := preset.emission_rect.position + Vector2(_random_range(0.0, preset.emission_rect.size.x), _random_range(0.0, preset.emission_rect.size.y))
	if preset.kind == "missile" and not preset.endpoint.is_zero_approx():
		point += preset.endpoint.normalized() * minf(age * preset.travel_speed, preset.endpoint.length())
	particle.position += point
	_particles.append(particle)
	_emit_index += 1
	return true


func _complete() -> void:
	playing = false
	completed = true
	set_process(false)


func _draw() -> void:
	if preset == null or completed or not playing:
		return
	if preset.kind in ["particles", "missile"]:
		for p in _particles:
			var color: Color = p.color * preset.tint
			color.a *= clampf(p.alpha, 0.0, 1.0)
			var center: Vector2 = p.position + (Vector2.ZERO if p.textured else Vector2(0.5, 0.5))
			draw_set_transform(center, deg_to_rad(p.angle))
			var extent: Vector2 = Vector2.ONE * p.size
			if p.profile == &"coin":
				extent.x *= absf(cos(p.left * 5.0))
			elif p.profile == &"shaft":
				extent.y = 16.0 + 4.0 * p.size
			var rect := Rect2(-extent / 2.0, extent)
			if p.textured and preset.texture != null:
				draw_texture_rect(preset.texture, rect, false, color)
			else:
				draw_rect(rect, color)
	else:
		# Beam.update samples its curve before subtracting elapsed, unlike Ripple.
		var sample_age := maxf(0.0, elapsed_seconds - STEP) if preset.kind == "beam" else elapsed_seconds
		var state := Motion.sprite_state(preset.kind, sample_age, preset.duration)
		var color := Color.WHITE if preset.replace_color else preset.tint
		color.a *= state.alpha
		match preset.kind:
			"beam": _draw_beam(Vector2.ZERO, preset.endpoint, state.scale.y, color)
			"lightning":
				var offset := Vector2(0, preset.texture.get_height() / 2.0)
				_draw_beam(offset, _lightning_mid + offset, 1.0, color)
				_draw_beam(_lightning_mid + offset, preset.endpoint + offset, 1.0, color)
			"flare":
				draw_set_transform(Vector2.ZERO, deg_to_rad(45.0 + elapsed_seconds * 180.0), state.scale)
				for ray in range(preset.ray_count):
					var a := TAU * ray / preset.ray_count
					var b := a + PI / preset.ray_count
					draw_polygon(PackedVector2Array([Vector2.ZERO, Vector2(cos(a), sin(a)) * preset.radius, Vector2(cos(b), sin(b)) * preset.radius]), PackedColorArray([color, color, color]), PackedVector2Array([Vector2(0.25, 0), Vector2(0.75, 0), Vector2(0.75, 0)]), _flare_texture)
			_:
				draw_set_transform(Vector2.ZERO, 0.0, state.scale)
				draw_texture(preset.texture, -preset.texture.get_size() / 2.0, color)
	draw_set_transform(Vector2.ZERO)


func _draw_beam(start: Vector2, end: Vector2, thickness_scale: float, color: Color) -> void:
	var delta := end - start
	if delta.is_zero_approx():
		return
	draw_set_transform(start, delta.angle())
	var height := preset.texture.get_height() * thickness_scale
	draw_texture_rect(preset.texture, Rect2(0, -height / 2.0, delta.length(), height), false, color)


func _random_range(low: float, high: float) -> float:
	return low + (high - low) * _rng.randf()


func _exit_tree() -> void:
	stop()
