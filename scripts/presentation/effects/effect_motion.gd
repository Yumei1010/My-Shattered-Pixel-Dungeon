class_name SpdEffectMotion
extends RefCounted
## Derived from SPD 4.0.3, commit 0fbf411d. GPL-3.0-or-later.
## Copyright (C) 2012-2015 Oleg Dolya; 2014-2026 Evan Debenham.

const PROFILES = ["flame", "elmo", "goo", "smoke", "smoke_spew", "poison", "poison_splash", "corrosion", "corrosion_splash", "spark", "spark_static", "sacrifice", "bubble", "blast", "blood", "blood_burst", "leaf", "magic", "white", "force", "ward", "ward_up", "healing", "question", "light", "shadow_up", "toxic", "corrosion_gas", "paralysis_gas", "steam", "star", "jet", "stench", "confusion", "storm", "inferno", "blizzard", "smokescreen", "snow", "shaft", "coin", "sewer_leaf", "sink", "magic_attracting", "earth", "earth_burst", "earth_attract", "shadow", "shadow_curse", "rainbow", "rock", "scream"]


static func create_particle(profile: StringName, random: Callable) -> Dictionary:
	assert(String(profile) in PROFILES, "Unknown particle profile.")
	var s := {"profile": profile, "position": Vector2.ZERO, "velocity": Vector2.ZERO, "acceleration": Vector2.ZERO, "life": 0.6, "left": 0.6, "base_size": 4.0, "size": 1.0, "alpha": 1.0, "color": Color.WHITE, "angle": 0.0, "spin": 0.0, "textured": false}
	match profile:
		&"goo":
			s.color = Color.BLACK
			s.life = 0.3
			s.acceleration = Vector2(0, 50)
			s.velocity = _polar(-random.call(0.0, PI), random.call(32.0, 48.0))
		&"sacrifice":
			s.color = Color.html("4488ee")
			s.position.y = -4.0
			s.acceleration.y = -100.0
		&"bubble":
			s.textured = true
			s.velocity.y = -15.0
			s.size = 7.0 * random.call(0.8, 1.0)
			s.life = random.call(0.8, 1.5)
		&"flame", &"elmo":
			s.color = Color.html("ee7722" if profile == &"flame" else "22ee66")
			s.acceleration = Vector2(0, -80)
		&"smoke", &"smoke_spew":
			s.color = Color.html("222222")
			s.acceleration = Vector2(0, -40)
			s.life = random.call(0.6, 1.0)
			if profile == &"smoke_spew":
				s.acceleration = Vector2(-40, 40)
				s.velocity = _polar(random.call(PI * 1.7, PI * 1.8), random.call(30.0, 60.0))
			else:
				s.velocity = Vector2(random.call(-4.0, 4.0), random.call(-8.0, 8.0))
		&"poison", &"poison_splash", &"corrosion", &"corrosion_splash":
			s.acceleration = Vector2(0, 30)
			var splash := String(profile).ends_with("splash")
			s.velocity = _polar(random.call(0.0, PI) * (1.0 if splash else -1.0), random.call(10.0, 20.0) if splash else random.call(0.0, 6.0))
		&"spark", &"spark_static":
			s.base_size = 5.0
			s.life = random.call(0.5, 1.0)
			s.velocity = _polar(-random.call(0.0, PI), random.call(20.0, 40.0))
			s.acceleration = Vector2(0, 50)
			if profile == &"spark_static":
				s.life = random.call(0.25, 0.5)
				s.velocity = Vector2.ZERO
				s.acceleration = Vector2.ZERO
		&"blast":
			s.color = Color.html("ee7722")
			s.acceleration = Vector2(0, 50)
			s.life = random.call(0.0, 1.0)
			s.base_size = 8.0
			s.velocity = _polar(-random.call(0.0, PI), random.call(32.0, 64.0))
		&"blood", &"blood_burst":
			s.life = 0.8
			s.color = Color.html("cc0000")
			s.acceleration = Vector2(0, 40)
			if profile == &"blood_burst":
				s.velocity = _polar(random.call(0.0, TAU), random.call(16.0, 32.0))
				s.base_size = 5.0
		&"rock":
			s.textured = true
			s.life = 0.2
			s.angle = random.call(0.0, 360.0)
			s.spin = random.call(-360.0, 360.0)
			s.size = 7.0 * random.call(1.0, 2.0)
			s.velocity.y = 64.0
			s.position.y -= s.velocity.y * s.life
		&"question":
			s.textured = true
			s.life = 0.8
		&"light":
			s.textured = true
			s.life = 1.0
			s.angle = random.call(0.0, 360.0)
			s.spin = 90.0
		&"shadow_up":
			s.life = 1.0
			s.base_size = 6.0
			s.velocity = Vector2(random.call(-8.0, 8.0), random.call(-48.0, -32.0))
		&"scream":
			s.textured = true
			s.life = 0.9
			s.alpha = 0.0
		&"coin":
			s.textured = true
			s.size = 7.0
			s.velocity = Vector2.from_angle(-PI * random.call(0.3, 0.7)) * random.call(48.0, 96.0)
			s.acceleration.y = 256.0
			s.life = -2.0 * s.velocity.y / s.acceleration.y
		&"shaft":
			s.life = 1.2
			s.velocity = Vector2(0, -6)
		&"sink":
			s.color = _rgb_lerp(Color.html("b6ccc2"), Color.html("3b6653"), random.call(0.0, 1.0))
			s.velocity.x = random.call(-2.0, 2.0)
			s.acceleration.y = 50
			s.size = 2.0
			s.life = 0.4
			s.alpha = 0.5
		&"leaf", &"sewer_leaf":
			if profile == &"sewer_leaf":
				s.color = _rgb_lerp(Color.html("48763c"), Color.html("59994a"), random.call(0.0, 1.0))
			else:
				s.color = _rgb_lerp(Color.html("004400"), Color.html("88cc44"), random.call(0.0, 1.0))
			s.life = 1.2
			s.acceleration = Vector2(0, 25)
			s.velocity = Vector2(random.call(-8.0, 8.0), -20)
			s.base_size = random.call(2.0, 3.0)
		&"magic", &"magic_attracting":
			s.life = 0.5
			s.color = Color.html("88ccff")
			if profile == &"magic_attracting":
				s.velocity = _polar(random.call(0.0, TAU), random.call(16.0, 32.0))
				s.position -= s.velocity * s.life
			else:
				s.velocity = Vector2(random.call(-10.0, 10.0), random.call(-10.0, 10.0))
		&"earth", &"earth_burst", &"earth_attract":
			s.life = 0.5
			s.velocity = Vector2(random.call(-10.0, 10.0), random.call(-10.0, 10.0))
			s.acceleration.y = 40
			if profile == &"earth_burst":
				s.velocity = _polar(random.call(0.0, TAU), random.call(40.0, 60.0))
			elif profile == &"earth_attract":
				s.velocity = _polar(random.call(0.0, TAU), random.call(24.0, 32.0))
				s.position -= s.velocity * s.life
			if random.call(0.0, 1.0) < 0.1:
				s.color = _rgb_lerp(Color.html("fff266"), Color.html("80771a"), random.call(0.0, 1.0))
			else:
				s.color = _rgb_lerp(Color.html("805500"), Color.html("332500"), random.call(0.0, 1.0))
		&"shadow_curse":
			s.life = 0.5
			s.base_size = 8.0
			s.velocity = _polar(random.call(0.0, TAU), random.call(16.0, 32.0))
			s.position -= s.velocity * s.life
		&"shadow":
			s.life = 0.5
			s.base_size = 6.0
			s.velocity = Vector2(random.call(-5.0, 5.0), random.call(-5.0, 5.0))
		&"rainbow":
			s.life = 0.5
			s.color = Color.hex((int(random.call(0.0, 16777216.0)) << 8) | 255)
			s.velocity = _polar(random.call(0.0, TAU), random.call(16.0, 32.0))
		&"white":
			s.life = 0.4
			s.alpha = 0.5
		&"force":
			s.color = Color.html("664422")
			s.size = 2.0
			s.velocity = Vector2(random.call(-20.0, 20.0), random.call(-20.0, 20.0))
		&"ward", &"ward_up":
			s.color = Color.html("8822ff")
			s.base_size = 8.0
			if profile == &"ward_up":
				s.velocity = Vector2(random.call(-8.0, 8.0), random.call(-32.0, -48.0))
		&"star":
			s.textured = true
			s.life = 1.0
			s.velocity = _polar(random.call(0.0, TAU), random.call(0.0, 128.0))
			s.acceleration.y = 128.0
			s.angle = random.call(0.0, 360.0)
			s.spin = random.call(-360.0, 360.0)
		&"jet":
			s.textured = true
			s.life = 0.5
			s.size = 0.0
			s.alpha = 0.0
			s.velocity.y = 32.0
			s.acceleration.y = -64.0
			s.spin = random.call(180.0, 360.0)
			s.angle = random.call(0.0, 360.0)
		&"snow":
			s.life = 1.2
			s.velocity.y = random.call(5.0, 8.0)
			s.position.y = -s.velocity.y * s.life
		&"stench", &"confusion", &"storm", &"inferno", &"blizzard", &"smokescreen":
			s.textured = true
			s.size = 7.0
			s.life = random.call(1.0, 1.5 if profile == &"smokescreen" else 3.0)
			s.angle = random.call(0.0, 360.0)
			match profile:
				&"stench":
					s.color = Color.html("003300")
					s.spin = -30.0
				&"confusion", &"storm":
					s.color = Color.html("8ad8d8")
					if profile == &"confusion":
						s.color = Color.hex(((int(random.call(0.0, 16777216.0)) | 128) << 8) | 255)
					s.spin = random.call(-20.0, 20.0)
				&"inferno", &"blizzard":
					s.color = Color.html("ee7722") if profile == &"inferno" else Color.WHITE
					s.spin = random.call(200.0, 300.0) * (-1 if random.call(0.0, 1.0) < 0.5 else 1)
				&"smokescreen":
					s.color = Color.BLACK
					s.spin = 30.0
		&"healing", &"toxic", &"corrosion_gas", &"paralysis_gas", &"steam":
			s.textured = true
			s.size = 7.0
			s.life = 1.0
			if profile == &"healing":
				s.velocity = Vector2(0, -20)
			elif profile == &"steam":
				s.velocity.y = -random.call(10.0, 15.0)
				s.spin = random.call(0.0, 180.0)
				s.angle = random.call(0.0, 360.0)
			else:
				s.color = Color.html({&"toxic": "50ff60", &"corrosion_gas": "aaaaaa", &"paralysis_gas": "ffff66"}[profile])
				s.spin = -30.0 if profile == &"paralysis_gas" else 30.0
				s.angle = random.call(0.0, 360.0)
				s.life = random.call(1.0, 3.0)
	s.left = 0.5 if profile == &"blood_burst" else s.life
	if profile == &"shaft":
		s.left += random.call(0.0, s.life)
	return s


static func step(s: Dictionary, dt: float, random: Callable, emitter := Vector2.ZERO) -> void:
	# Visual.updateMotion is semi-implicit Euler, before particle age/curves.
	s.velocity += s.acceleration * dt
	s.position += s.velocity * dt
	s.angle += s.spin * dt
	s.left -= dt
	if s.left <= 0.0 or s.life <= 0.0:
		return
	var p: float = s.left / s.life
	var t := 1.0 - p
	match s.profile:
		&"sacrifice":
			s.size = s.base_size * p
			s.alpha = minf(4.0 * t, 1.0)
		&"bubble":
			s.alpha = minf(5.0 * p, 1.0)
		&"goo":
			s.size = s.base_size * p
			s.alpha = minf(2.0 * t, 1.0)
		&"flame", &"elmo":
			s.size = s.base_size * p
			s.alpha = (1.0 - p) * 5.0 if p > 0.8 else 1.0
		&"smoke", &"smoke_spew":
			s.alpha = 2.0 - 2.0 * p if p > 0.8 else p * 0.5
			s.size = 16.0 - p * 8.0
		&"poison", &"poison_splash", &"corrosion", &"corrosion_splash":
			s.alpha = p
			s.size = 4.0 - p * 3.0
			s.color = _rgb_lerp(Color.html("ff8800"), Color.html("aaaaaa"), p) if String(s.profile).begins_with("corrosion") else _rgb_lerp(Color.GREEN, Color.html("8844ff"), p)
		&"spark", &"spark_static":
			s.size = random.call(0.0, s.base_size * p)
		&"blast":
			s.size = s.base_size * p
			# Original checks absolute left, not normalized remaining lifetime.
			s.alpha = (1.0 - s.left) * 5.0 if s.left > 0.8 else 1.0
		&"blood", &"blood_burst":
			s.size = s.base_size * p
			s.alpha = (1.0 - p) * 2.5 if p > 0.6 else 1.0
		&"rock":
			s.alpha = minf(1.0, t * 5.0)
		&"scream":
			s.size = t * 49.0
			s.alpha = sqrt(maxf(0.0, 2.0 * minf(t, p)))
		&"coin":
			var brightness := (absf(cos(s.left * 5.0)) + 1.0) * 0.5
			s.color = Color(brightness, brightness, brightness)
			s.alpha = minf(p * 10.0, 1.0)
		&"shaft":
			s.alpha = maxf(0.0, minf(t, p))
			s.size = maxf(0.0, 4.0 * t)
		&"leaf", &"sewer_leaf", &"earth", &"earth_burst", &"earth_attract": s.size = s.base_size * p
		&"shadow", &"shadow_up", &"shadow_curse":
			s.color = _rgb_lerp(Color.BLACK, Color.html("440044"), p)
			s.alpha = p * p * 4.0 if p < 0.5 else t * 2.0
			s.size = s.base_size * p
		&"rainbow":
			s.alpha = p
			s.size = 5.0 - p * 4.0
		&"magic", &"magic_attracting":
			s.alpha = p
			s.size = 4.0 - p * 3.0
		&"white": s.size = p * 3.0
		&"force":
			s.alpha = p
			s.acceleration = (emitter - s.position) * 10.0
		&"ward", &"ward_up":
			s.size = s.base_size * p
			s.alpha = t
		&"question": s.size = 7.0 * 3.0 * sqrt(minf(t, p))
		&"light":
			s.alpha = minf(t * 5.0, p * 1.25)
			s.size = 7.0 * s.alpha
		&"healing": s.alpha = 1.0 if t < 0.5 else 2.0 - 2.0 * t
		&"snow": s.alpha = minf(t, p) * 1.5
		&"star":
			s.size = 7.0 * p
			s.alpha = t * 5.0 if t < 0.2 else p * 1.25
		&"jet":
			s.alpha = minf(t, p) * 2.0
			s.size = 7.0 * 1.5 * t
		&"stench", &"smokescreen":
			s.alpha = sqrt(minf(t, p))
			s.size = 7.0 * (1.0 + t)
		&"steam", &"toxic", &"paralysis_gas", &"storm", &"blizzard", &"inferno", &"confusion":
			s.alpha = sqrt(minf(t, 1.0 - t) * 0.5)
			s.size = 7.0 * (1.0 + t)
		&"corrosion_gas":
			s.alpha = sqrt(minf(t, 1.0 - t))
			s.size = 7.0 * (1.0 + t)
			s.color = _rgb_lerp(Color.html("aaaaaa"), Color.html("ff8800"), t)


static func sprite_state(kind: String, age: float, duration: float) -> Dictionary:
	var t := clampf(age / duration, 0.0, 1.0)
	var p := 1.0 - t
	var result := {"alpha": p, "scale": Vector2.ONE}
	match kind:
		"ripple": result.scale = Vector2.ONE * t
		"wound":
			result.alpha = sqrt(p)
			result.scale.x = 1.0 + p
		"surprise":
			result.alpha = sqrt(p)
			result.scale = Vector2(1.0 + p / 4.0, 1.0 + p)
		"beam": result.scale.y = p
		"flare":
			var value := t * 4.0 if t < 0.25 else (1.0 - t) * 1.333
			result.alpha = value
			result.scale = Vector2.ONE * value
	return result


static func _polar(angle: float, length: float) -> Vector2:
	return Vector2(cos(angle), sin(angle)) * length


static func _rgb_lerp(a: Color, b: Color, value: float) -> Color:
	# ColorMath.interpolate truncates each 8-bit channel.
	return Color(floorf(lerpf(a.r * 255.0, b.r * 255.0, value) + 0.00001) / 255.0, floorf(lerpf(a.g * 255.0, b.g * 255.0, value) + 0.00001) / 255.0, floorf(lerpf(a.b * 255.0, b.b * 255.0, value) + 0.00001) / 255.0, 1.0)
