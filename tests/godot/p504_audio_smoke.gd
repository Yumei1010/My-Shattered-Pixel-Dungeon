extends "res://tests/godot/p502_hud_smoke.gd"


var _sounds := PackedStringArray()
var _pitches := PackedFloat32Array()
var _players: Array[WeakRef] = []


func _observe(node: Node) -> void:
	if node is not AudioStreamPlayer or not node.stream: return
	var file: String = node.stream.resource_path.get_file()
	if file not in ["miss.mp3", "hit.mp3", "hit_strong.mp3", "hit_arrow.mp3", "hit_slash.mp3"]: return
	_sounds.append(file)
	_pitches.append(node.pitch_scale)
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
	if not silent and (_sounds != PackedStringArray(["miss.mp3", "hit_strong.mp3", "hit.mp3"])
			or _pitches != PackedFloat32Array([1.5, 1.0, 1.1])):
		_fail("Incorrect stone launch or surprise impact: " + str(_sounds) + str(_pitches))
		return
	for ref in _players:
		if ref.get_ref() != null:
			_fail("A completed combat sound retained its player")
			return
	print("P504 AUDIO PASS driver=", DisplayServer.get_name(), " muted=", muted, " zero=", zero)
	quit(0)
