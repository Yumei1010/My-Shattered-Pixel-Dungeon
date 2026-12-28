extends SceneTree

const Motion = preload("res://scripts/presentation/effects/effect_motion.gd")
const Player = preload("res://scripts/presentation/effects/effect_player.gd")
const STEP := 1.0 / 60.0
var failures: Array[String] = []


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	var spray := Motion.create_particle(&"earth_burst", _midpoint)
	var inward := Motion.create_particle(&"earth_attract", _midpoint)
	_check(is_equal_approx(spray.velocity.length(), 50.0), "Living earth impact speed")
	_check(is_equal_approx(inward.position.length(), 14.0) and inward.position.dot(inward.velocity) < 0,
			"Rock armor particles move toward the caster")
	var reference = JSON.parse_string(FileAccess.get_file_as_string("res://tests/fixtures/presentation/effect_reference.json"))
	for sample in reference.cases:
		var particle := Motion.create_particle(sample.profile, _midpoint)
		for step in range(sample.steps):
			Motion.step(particle, reference.dt, _midpoint)
		_check(particle.position.distance_to(Vector2(sample.position[0], sample.position[1])) < 0.0001, "Reference particle position: " + sample.profile)
		_check(particle.velocity.distance_to(Vector2(sample.velocity[0], sample.velocity[1])) < 0.0001, "Reference particle velocity: " + sample.profile)
		_check(absf(particle.left - sample.left) < 0.0001 and absf(particle.size - sample.size) < 0.0001 and absf(particle.alpha - sample.alpha) < 0.0001, "Reference particle curve: " + sample.profile)
		var expected := Color.hex(int(sample.rgb) * 256 + 255)
		_check(absf(particle.color.r - expected.r) <= 1.001 / 255.0 and absf(particle.color.g - expected.g) <= 1.001 / 255.0 and absf(particle.color.b - expected.b) <= 1.001 / 255.0, "Reference particle color: " + sample.profile)

	# Independent source-derived discontinuities and time units.
	var goo := Motion.create_particle(&"goo", _midpoint)
	_check(goo.color == Color.BLACK and goo.velocity.is_equal_approx(Vector2(0, -40)), "Goo launch")
	Motion.step(goo, 0.075, _midpoint)
	_check(is_equal_approx(goo.size, 3.0) and is_equal_approx(goo.alpha, 0.5) and is_equal_approx(goo.velocity.y, -36.25), "Goo quarter-life")
	var release = preload("res://resource/effects/scenes/elmo.tscn").instantiate()
	release.configure_field(&"elmo", 0.04, true, 403, 10)
	root.add_child(release)
	_check(release.seek(0.1) and release.particle_snapshot().size() == 10 and release.preset.additive, "Goo slam burst")
	_check(release.seek(0.7) and release.completed and release.particle_snapshot().is_empty(), "Goo slam drain")
	release.queue_free()
	var jet := Motion.create_particle(&"jet", _midpoint)
	for frame in 15:
		Motion.step(jet, STEP, _midpoint)
	_check(jet.textured and jet.position.is_equal_approx(Vector2(0, 88.0 / 15.0)) and is_equal_approx(jet.velocity.y, 16.0), "Levitation slows downward")
	_check(is_equal_approx(jet.alpha, 1.0) and is_equal_approx(jet.size, 5.25) and is_equal_approx(jet.spin, 270.0), "Levitation midpoint")
	var trail = preload("res://resource/effects/scenes/steam.tscn").instantiate()
	trail.configure_field(&"jet", 0.02, false, 403)
	trail.position = Vector2(16, 0)
	trail.track_emitter(Rect2(18, 0, 12, 15))
	root.add_child(trail)
	trail.seek(0.1)
	trail.track_emitter(Rect2(34, 0, 12, 15))
	trail._process(0.1)
	var particles = trail.particle_snapshot()
	_check(particles.size() == 10 and particles[0].position.x < 14 and particles[-1].position.x >= 18, "Levitation leaves a trail in map space")
	trail.stop_emitting()
	trail._process(0.1)
	_check(trail.particle_snapshot().size() == 10, "Landing stops emission without erasing the trail")
	trail._process(0.5)
	_check(trail.completed and trail.particle_snapshot().is_empty(), "Landing drains remaining particles")
	trail.queue_free()
	var blast := Motion.create_particle(&"blast", func(_a, _b): return 0.9)
	Motion.step(blast, 0.05, _midpoint)
	_check(absf(blast.alpha - 0.75) < 0.00001, "Blast alpha must use absolute remaining seconds")
	var blood := Motion.create_particle(&"blood_burst", _midpoint)
	_check(blood.left == 0.5 and blood.life == 0.8, "Blood burst must retain constructor lifespan")
	_check(Motion.sprite_state("ripple", 0.25, 0.5).scale.is_equal_approx(Vector2(0.5, 0.5)), "Ripple midpoint scale")
	_check(absf(Motion.sprite_state("wound", 0.75, 1.0).alpha - 0.5) < 0.00001, "Wound sqrt alpha")
	_check(Motion.sprite_state("surprise", 0.5, 1.0).scale.is_equal_approx(Vector2(1.125, 1.5)), "Surprise anisotropic scale")
	_check(absf(Motion.sprite_state("flare", 0.5, 1.0).alpha - 0.6665) < 0.00001, "Flare retains original 1.333 constant")
	var question := Motion.create_particle(&"question", _midpoint)
	Motion.step(question, 0.4, _midpoint)
	_check(question.textured and question.position == Vector2.ZERO and is_equal_approx(question.size, 21.0 * sqrt(0.5)), "Awareness well midpoint")
	Motion.step(question, 0.2, _midpoint)
	_check(is_equal_approx(question.size, 10.5) and is_equal_approx(question.left, 0.2), "Well question shrinks in place")
	var light := Motion.create_particle(&"light", _midpoint)
	Motion.step(light, 0.2, _midpoint)
	_check(is_equal_approx(light.size, 7.0) and light.angle == 198, "Blessing light expands and rotates")
	var cleansing := Motion.create_particle(&"shadow_up", _midpoint)
	Motion.step(cleansing, 0.5, _midpoint)
	_check(cleansing.position == Vector2(0, -20) and cleansing.alpha == 1, "Uncurse shadows rise from the well")
	var sacrifice := Motion.create_particle(&"sacrifice", _midpoint)
	Motion.step(sacrifice, 0.075, _midpoint)
	_check(is_equal_approx(sacrifice.size, 3.5) and is_equal_approx(sacrifice.alpha, 0.5) and sacrifice.position.y < -4 and sacrifice.color == Color.html("4488ee"), "Sacrificial fire rises and shrinks")
	var bubble := Motion.create_particle(&"bubble", _midpoint)
	Motion.step(bubble, bubble.life * 0.9, _midpoint)
	_check(bubble.textured and bubble.position.y < -15.0 and is_equal_approx(bubble.alpha, 0.5), "Alchemy bubbles rise and fade")
	var shafts = preload("res://resource/effects/scenes/spark.tscn").instantiate()
	shafts.configure_field(&"shaft", 0.9, true, 41)
	root.add_child(shafts)
	shafts.sync_emission(1.75)
	shafts._process(0.1)
	_check(shafts.particle_snapshot().size() == 1, "Garden tiles join the next shared emission")
	shafts.stop_emitting()
	shafts._process(0.95)
	_check(shafts.particle_snapshot().size() == 1, "Existing shafts survive sight loss without fresh emission")
	shafts._process(1.5)
	_check(shafts.completed, "Garden shafts drain under fog")
	shafts.queue_free()
	var healing := Motion.create_particle(&"healing", _midpoint)
	Motion.step(healing, 0.75, _midpoint)
	_check(healing.position == Vector2(0, -15) and healing.alpha == 0.5, "Speck.HEALING motion and half-life fade")
	var toxic := Motion.create_particle(&"toxic", _midpoint)
	Motion.step(toxic, 0.5, _midpoint)
	_check(absf(toxic.alpha - sqrt(0.125)) < 0.00001 and toxic.size == 8.75 and toxic.angle == 195.0, "Speck.TOXIC rotation, scale and alpha")
	var magic := Motion.create_particle(&"magic", _midpoint)
	Motion.step(magic, 0.25, _midpoint)
	_check(magic.alpha == 0.5 and magic.size == 2.5, "MagicParticle midpoint")
	var attracting := Motion.create_particle(&"magic_attracting", _midpoint)
	Motion.step(attracting, 0.25, _midpoint)
	_check(attracting.position.is_equal_approx(Vector2(6, 0)) and attracting.size == 2.5, "Sentry charge converges on emitter")
	var shadow := Motion.create_particle(&"shadow", _midpoint)
	Motion.step(shadow, 0.375, _midpoint)
	_check(shadow.alpha == 0.25 and shadow.size == 1.5, "Corruption trail contracts and fades")
	var earth := Motion.create_particle(&"earth", _midpoint)
	Motion.step(earth, 0.25, _midpoint)
	_check(earth.velocity.y == 10 and earth.size == 2, "Living earth debris falls")
	var rainbow := Motion.create_particle(&"rainbow", _midpoint)
	Motion.step(rainbow, 0.25, _midpoint)
	_check(rainbow.velocity.is_equal_approx(Vector2(-24, 0)) and rainbow.size == 3, "Cursed wand burst")
	var coin := Motion.create_particle(&"coin", _midpoint)
	Motion.step(coin, coin.life * 0.05, _midpoint)
	_check(coin.alpha == 1, "Gold starts opaque")
	Motion.step(coin, coin.life * 0.90, _midpoint)
	_check(is_equal_approx(coin.alpha, 0.5), "Gold fades near landing")
	var alarm := Motion.create_particle(&"scream", _midpoint)
	Motion.step(alarm, 0.45, _midpoint)
	_check(alarm.textured and is_equal_approx(alarm.size, 24.5) and is_equal_approx(alarm.alpha, 1.0), "Alarm pulse midpoint")
	var rock := Motion.create_particle(&"rock", _midpoint)
	Motion.step(rock, 0.1, _midpoint)
	_check(rock.textured and is_equal_approx(rock.position.y, -6.4) and rock.size == 10.5, "Falling rocks approach the trigger tile")
	var sink := Motion.create_particle(&"sink", _midpoint)
	Motion.step(sink, 0.2, _midpoint)
	_check(sink.velocity.y == 10 and sink.size == 2 and sink.alpha == 0.5, "Sewer water drip")
	var ward := Motion.create_particle(&"ward", _midpoint)
	Motion.step(ward, 0.3, _midpoint)
	_check(ward.alpha == 0.5 and ward.size == 4.0, "WardParticle opposing alpha/size curves")
	var catalog = JSON.parse_string(FileAccess.get_file_as_string("res://resource/catalog/shattered_effects.json"))
	for entry in catalog.effects:
		var scene = load(entry.scene)
		_check(scene is PackedScene, "Effect scene load: " + entry.id)
		if not scene is PackedScene:
			continue
		var a = scene.instantiate()
		var b = scene.instantiate()
		a.autoplay = false
		b.autoplay = false
		root.add_child(a)
		root.add_child(b)
		_check(a.seek(0.25) and b.seek(0.25), "Seek succeeds: " + entry.id)
		a.set_process(false)
		b.set_process(false)
		_check(a.material != b.material, "Per-instance effect material: " + entry.id)
		if entry.id == "sun_ray":
			_check(a.material.get_shader_parameter("color_mul") == Vector4(0, 0, 0, 1) and a.material.get_shader_parameter("color_add") == Vector4(1, 1, 0.25, 0), "SunRay uses strength-one additive tint, not hardlight multiplication")
		var snapshot = a.particle_snapshot()
		_check(snapshot == b.particle_snapshot(), "Seeded replay equality: " + entry.id)
		if not snapshot.is_empty():
			snapshot[0].position = Vector2(999, 999)
			_check(a.particle_snapshot()[0].position != Vector2(999, 999), "Snapshot isolation: " + entry.id)
		a.seek(0.1)
		a.set_process(false)
		_check(b.elapsed_seconds == 15 * STEP, "Independent instance clock: " + entry.id)
		_check(a.seek(6.0) and a.completed and a.particle_snapshot().is_empty(), "Finite effect drains to completion: " + entry.id)
		_check(a.play() and not a.completed and a.elapsed_seconds == 0.0, "Restart resets state: " + entry.id)
		root.remove_child(a)
		_check(not a.playing and a.particle_snapshot().is_empty(), "Exit clears effect: " + entry.id)
		a.free()
		b.free()
	for entry in catalog.materials:
		var scene = load(entry.scene)
		_check(scene is PackedScene, "Material sample load: " + entry.id)
		if not scene is PackedScene:
			continue
		var a = scene.instantiate()
		var b = scene.instantiate()
		root.add_child(a)
		root.add_child(b)
		var ca = a.get_node("Clock")
		var cb = b.get_node("Clock")
		ca.autoplay = false
		cb.autoplay = false
		ca.seek(0.25)
		_check(a.material != b.material and b.material != load(entry.resource_path), "Per-instance material sample: " + entry.id)
		_check(a.material.get_shader_parameter("elapsed_seconds") == 0.25 and cb.elapsed_seconds == 0.0, "Independent material time: " + entry.id)
		a.free()
		b.free()
	if DisplayServer.get_name() != "headless":
		await _render_check()
	# 无渲染帧或并行构建时，托管初始化可能晚于粒子测试完成。等入口就绪后再退出。
	if root.has_node("GameEntryPoint"):
		var probe = load("res://tools/verify/dungeon_view/DungeonViewSessionProbe.cs").new()
		root.add_child(probe)
		var ready := false
		for frame in 300:
			await process_frame
			if probe.call("StartCapture"):
				ready = true
				break
		probe.free()
		_check(ready, "Managed application initialized before shutdown")
	if failures.is_empty():
		print("EFFECT RESOURCES SMOKE PASS: %d JVM samples, %d effects, %d materials, renderer=%s" % [reference.cases.size(), catalog.effects.size(), catalog.materials.size(), DisplayServer.get_name()])
		quit(0)
	else:
		for failure in failures:
			push_error(failure)
		quit(1)


func _render_check() -> void:
	var viewport := SubViewport.new()
	viewport.size = Vector2i(128, 16)
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	viewport.transparent_bg = false
	root.add_child(viewport)
	var background := ColorRect.new()
	background.size = Vector2(128, 16)
	background.color = Color(0.1, 0.1, 0.1)
	viewport.add_child(background)
	var image := Image.create(1, 1, false, Image.FORMAT_RGBA8)
	image.fill(Color(0.2, 0.4, 0.6, 1))
	var texture := ImageTexture.create_from_image(image)
	var names = ["normal", "invert", "white_flash", "invisibility", "additive", "white_flash"]
	for index in range(names.size()):
		var quad := Sprite2D.new()
		quad.texture = texture
		quad.centered = false
		quad.scale = Vector2(16, 16)
		quad.position.x = index * 16
		quad.material = load("res://resource/materials/" + names[index] + ".tres").duplicate()
		if names[index] == "invisibility":
			quad.material.set_shader_parameter("elapsed_seconds", 0.4)
		if index == 5:
			quad.material.set_shader_parameter("elapsed_seconds", 0.06)
		if index == 4:
			quad.modulate.a = 0.5
		viewport.add_child(quad)
	var water_image := Image.create(4, 4, false, Image.FORMAT_RGBA8)
	for y in range(4):
		for x in range(4):
			water_image.set_pixel(x, y, Color((x + 1) / 5.0, (y + 1) / 5.0, 0))
	var water := TextureRect.new()
	water.position = Vector2(96, 0)
	water.size = Vector2(16, 16)
	water.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	water.texture = ImageTexture.create_from_image(water_image)
	water.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	water.material = load("res://resource/materials/water_0.tres").duplicate()
	water.material.set_shader_parameter("surface_size_px", Vector2(16, 16))
	water.material.set_shader_parameter("elapsed_seconds", 0.2)
	viewport.add_child(water)
	await process_frame
	await RenderingServer.frame_post_draw
	var result := viewport.get_texture().get_image()
	var expected = [Color(0.2, 0.4, 0.6), Color(0.8, 0.6, 0.4), Color.WHITE, Color(0.14, 0.22, 0.3), Color(0.2, 0.3, 0.4), Color(0.2, 0.4, 0.6)]
	for index in range(names.size()):
		var actual := result.get_pixel(index * 16 + 8, 8)
		_check(absf(actual.r - expected[index].r) < 0.025 and absf(actual.g - expected[index].g) < 0.025 and absf(actual.b - expected[index].b) < 0.025, "Rendered material color: %s expected %s got %s" % [names[index], expected[index], actual])
	var water_actual := result.get_pixel(98, 2)
	_check(absf(water_actual.r - 0.6) < 0.025 and absf(water_actual.g - 0.4) < 0.025, "Water scroll must move UV by -1 source pixel after 0.2s: " + str(water_actual))
	viewport.free()


func _midpoint(low: float, high: float) -> float:
	return low + (high - low) * 0.5


func _check(condition: bool, message: String) -> void:
	if not condition:
		failures.append(message)
