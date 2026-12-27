extends "res://tests/godot/p502_hud_smoke.gd"


var _sounds := PackedStringArray()
var _pitches := PackedFloat32Array()
var _gains := PackedFloat32Array()
var _started := PackedInt64Array()
var _players: Array[WeakRef] = []


func _observe(node: Node) -> void:
	if node is not AudioStreamPlayer or not node.stream: return
	var file: String = node.stream.resource_path.get_file()
	if file not in ["miss.mp3", "hit.mp3", "hit_strong.mp3", "hit_arrow.mp3", "hit_slash.mp3"]: return
	_sounds.append(file)
	_started.append(Time.get_ticks_usec())
	_pitches.append(node.pitch_scale)
	_gains.append(node.volume_linear)
	_players.append(weakref(node))
	print("P504 SFX ", Time.get_ticks_usec(), " ", file, " pitch=", node.pitch_scale)


func _run() -> void:
	var muted := "--muted" in OS.get_cmdline_user_args()
	var zero := "--zero" in OS.get_cmdline_user_args()
	var source := ProjectSettings.globalize_path("res://artifacts/p5/P5-03/test/slot_1.json")
	var folder := ProjectSettings.globalize_path("res://artifacts/p5/P5-04/audio-test")
	DirAccess.make_dir_recursive_absolute(folder)
	if DirAccess.copy_absolute(source, folder.path_join("slot_1.json")) != OK:
		_fail("Generate the one-hit rat slot with p503_items.py first.")
		return
	var dart := "--dart" in OS.get_cmdline_user_args()
	if dart:
		var slot := FileAccess.open(folder.path_join("slot_1.json"), FileAccess.WRITE)
		# 飞镖没有投掷石的升级组。保留原存档中随机流的整数精度。
		var contents := FileAccess.get_file_as_string(source).replace('"throwing_stone"', '"dart"')
		slot.store_string(contents.replace('"missileSetId": 17', '"missileSetId": 0'))
		slot.close()
	var settings := FileAccess.open(folder.path_join("desktop.json"), FileAccess.WRITE)
	settings.store_string(JSON.stringify({"Zoom": 2, "Follow": 4, "MusicMuted": true,
		"EffectsMuted": muted, "Effects": 0.0 if zero else 0.8}))
	settings.close()

	node_added.connect(_observe)
	var page := await _open_test_slot(folder)
	if not page or not await _check_state(page, 0, 1037): return
	if not _sounds.is_empty():
		_fail("Restoring the room replayed combat audio")
		return
	await _sewer_key(KEY_1)
	await _sewer_key(KEY_1)
	if not await _check_state(page, 1, 1037): return
	if page.get("LiveHeroMissileCount") != 2 or page.get("LiveVisibleMobCount") != 0:
		_fail("Audio settings affected the throw result")
		return
	await create_timer(1.0).timeout
	var silent := muted or zero or DisplayServer.get_name() == "headless"
	if silent and not _sounds.is_empty():
		_fail("Muted throw allocated a player")
		return
	if not silent and dart:
		if _sounds != PackedStringArray(["miss.mp3", "hit_arrow.mp3", "hit_strong.mp3"]) \
				or _started[2] - _started[1] < 85000 or _started[2] - _started[1] > 300000:
			_fail("Dart surprise sound should follow contact by 125 ms: " + str(_sounds) + str(_started))
			return
	elif not silent and (_sounds != PackedStringArray(["miss.mp3", "hit_strong.mp3", "hit.mp3"])
			or _pitches[0] != 1.5 or _pitches[1] != 1.0
			or _pitches[2] < 1.1 * 0.87 - 0.0001 or _pitches[2] > 1.1 * 1.15 + 0.0001
			or not is_equal_approx(_gains[0], 0.6 * 0.4 * 0.8 * 0.8)
			or not is_equal_approx(_gains[2], 0.4 * 0.8 * 0.8)):
		_fail("Incorrect stone launch or surprise impact: " + str(_sounds) + str(_pitches))
		return
	for ref in _players:
		if ref.get_ref() != null:
			_fail("A completed combat sound retained its player")
			return
	print("P504 AUDIO PASS driver=", DisplayServer.get_name(), " muted=", muted, " zero=", zero)
	quit(0)
