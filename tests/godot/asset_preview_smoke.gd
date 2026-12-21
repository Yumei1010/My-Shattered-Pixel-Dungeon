extends SceneTree

const PAGE = preload("res://scenes/ui/dev/asset_preview/asset_preview_page.tscn")


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var page = PAGE.instantiate()
	root.add_child(page)
	await _wait_frames(3)

	if not _verify_initial_state(page):
		return
	if not await _verify_actors_and_animations(page):
		return
	if not await _verify_scaling_and_single_frame(page):
		return
	if not await _verify_whole_sheet_atlas(page):
		return
	if not await _verify_audio_controls(page):
		return

	# 在动画与长音乐均处于播放状态时释放页面，验证退出清理无残留播放与释放后访问。
	var sprite: AnimatedSprite2D = page.get_node("%ActorSprite")
	var audio_player: AudioStreamPlayer = page.get_node("%AudioPlayer")
	var audio_selector: OptionButton = page.get_node("%AudioSelector")
	audio_selector.select(1)
	audio_selector.emit_signal("item_selected", 1)
	await _wait_frames(1)
	page.get_node("%AudioPlayButton").emit_signal("pressed")
	await _wait_frames(1)
	if not sprite.is_playing():
		page.get_node("%PlayPauseButton").emit_signal("pressed")
		await _wait_frames(1)
	if not sprite.is_playing() or not audio_player.playing:
		_fail("Expected both animation and audio to be playing before exit-tree check.")
		return

	page.queue_free()
	await _wait_frames(3)
	var leftover_players := root.find_children("*", "AudioStreamPlayer", true, false)
	if leftover_players.size() != 0:
		_fail("Found leaked AudioStreamPlayer nodes after page exit: %d." % leftover_players.size())
		return

	# 重新进入页面，确认状态恢复默认、按钮无重复触发，并通过真实退出按钮结束。
	page = PAGE.instantiate()
	root.add_child(page)
	await _wait_frames(3)
	if not _verify_initial_state(page):
		return

	var reopened_sprite: AnimatedSprite2D = page.get_node("%ActorSprite")
	page.get_node("%PlayPauseButton").emit_signal("pressed")
	await _wait_frames(1)
	reopened_sprite.frame = 0
	page.get_node("%NextFrameButton").emit_signal("pressed")
	await _wait_frames(1)
	if reopened_sprite.frame != 1:
		_fail("Single-step after page reentry advanced to unexpected frame %d (expected 1)." % reopened_sprite.frame)
		return

	print("ASSET PREVIEW SMOKE PASS: catalog, actors, animations, integer scaling, anchor, whole-sheet atlas, audio controls, reentry, and quit.")
	page.get_node("%QuitButton").emit_signal("pressed")


func _verify_initial_state(page: Node) -> bool:
	var title: Label = page.get_node("%TitleLabel")
	var scope: Label = page.get_node("%ScopeNoticeLabel")
	if not title.text.contains("素材验收台"):
		_fail("Page title must explicitly label itself as 素材验收台, got: %s" % title.text)
		return false
	if not scope.text.contains("非地牢 Demo"):
		_fail("Scope notice must disclaim dungeon demo status, got: %s" % scope.text)
		return false

	var players := page.find_children("*", "AudioStreamPlayer", true, false)
	if players.size() != 1:
		_fail("Expected exactly 1 AudioStreamPlayer in preview scene, got %d." % players.size())
		return false

	var audio_player: AudioStreamPlayer = page.get_node("%AudioPlayer")
	if audio_player.autoplay or audio_player.playing:
		_fail("Audio must be stopped by default on preview entry.")
		return false

	var actor_buttons: VBoxContainer = page.get_node("%ActorButtonsContainer")
	if actor_buttons.get_child_count() != 3:
		_fail("Expected 3 mapped actor buttons, got %d." % actor_buttons.get_child_count())
		return false

	var atlas_buttons: VBoxContainer = page.get_node("%AtlasButtonsContainer")
	if atlas_buttons.get_child_count() != 10:
		_fail("Expected 10 registered texture buttons, got %d." % atlas_buttons.get_child_count())
		return false

	var audio_selector: OptionButton = page.get_node("%AudioSelector")
	if audio_selector.item_count != 8:
		_fail("Expected 8 registered audio entries, got %d." % audio_selector.item_count)
		return false

	var sprite: AnimatedSprite2D = page.get_node("%ActorSprite")
	var pivot: Node2D = page.get_node("%AnchorPivot")
	if sprite.sprite_frames == null or sprite.sprite_frames.resource_path != "res://resource/animation/actors/warrior_tier_0.tres":
		_fail("Initial actor should load warrior_tier_0.tres.")
		return false
	if pivot.scale != Vector2(4, 4):
		_fail("Initial integer scale should be 4x, got %s." % str(pivot.scale))
		return false
	if sprite.texture_filter != CanvasItem.TEXTURE_FILTER_NEAREST:
		_fail("ActorSprite must enforce nearest texture filtering.")
		return false
	if sprite.position != Vector2(-6, -21):
		_fail("Warrior default anchor offset mismatch: expected (-6, -21), got %s." % str(sprite.position))
		return false

	return true


func _verify_actors_and_animations(page: Node) -> bool:
	var anim_container: GridContainer = page.get_node("%AnimationButtonsContainer")
	var sprite: AnimatedSprite2D = page.get_node("%ActorSprite")
	var meta: Label = page.get_node("%MetadataLabel")

	if anim_container.get_child_count() != 8:
		_fail("Warrior tier 0 should expose 8 animation buttons, got %d." % anim_container.get_child_count())
		return false

	var zap_btn: Button = anim_container.get_node_or_null("AnimBtn_zap")
	if zap_btn == null:
		_fail("Warrior tier 0 must expose independent zap animation button.")
		return false
	zap_btn.emit_signal("pressed")
	await _wait_frames(1)
	if sprite.animation != &"zap":
		_fail("Clicking zap button did not switch animation to zap.")
		return false
	if not is_equal_approx(sprite.sprite_frames.get_animation_speed(&"zap"), 15.0) or sprite.sprite_frames.get_animation_loop(&"zap"):
		_fail("Zap animation metadata mismatch.")
		return false
	var zap_tex := sprite.sprite_frames.get_frame_texture(&"zap", 0) as AtlasTexture
	if zap_tex == null or zap_tex.region != Rect2(156, 0, 12, 15):
		_fail("Warrior tier 0 zap frame 0 region mismatch.")
		return false
	if not meta.text.contains("animation.hero.warrior.tier_0") or not meta.text.contains("12x15") or not meta.text.contains("zap"):
		_fail("Metadata label missing Warrior tier 0 zap details: %s" % meta.text)
		return false

	if not await _verify_attack(page, sprite, [13, 14, 15, 0], 12):
		return false

	var tier1_btn: Button = page.get_node("%ActorButtonsContainer").get_node_or_null("ActorBtn_animation_hero_warrior_tier_1")
	if tier1_btn == null:
		_fail("Warrior tier 1 actor button not found.")
		return false
	tier1_btn.emit_signal("pressed")
	await _wait_frames(1)
	if sprite.sprite_frames.resource_path != "res://resource/animation/actors/warrior_tier_1.tres":
		_fail("Switching to Warrior tier 1 did not load warrior_tier_1.tres.")
		return false
	var tier1_tex := sprite.sprite_frames.get_frame_texture(&"idle", 0) as AtlasTexture
	if tier1_tex == null or tier1_tex.region != Rect2(0, 15, 12, 15):
		_fail("Warrior tier 1 idle frame 0 region mismatch.")
		return false
	if sprite.position != Vector2(-6, -21):
		_fail("Warrior tier 1 anchor offset mismatch: %s" % str(sprite.position))
		return false

	var rat_btn: Button = page.get_node("%ActorButtonsContainer").get_node_or_null("ActorBtn_animation_mob_rat")
	if rat_btn == null:
		_fail("Rat actor button not found.")
		return false
	rat_btn.emit_signal("pressed")
	await _wait_frames(1)
	if sprite.sprite_frames.resource_path != "res://resource/animation/actors/rat.tres":
		_fail("Switching to Rat did not load rat.tres.")
		return false
	if anim_container.get_child_count() != 4:
		_fail("Rat should expose 4 animation buttons, got %d." % anim_container.get_child_count())
		return false
	var rat_tex := sprite.sprite_frames.get_frame_texture(&"idle", 0) as AtlasTexture
	if rat_tex == null or rat_tex.region != Rect2(0, 0, 16, 15):
		_fail("Rat idle frame 0 region mismatch.")
		return false
	if sprite.position != Vector2(-8, -21):
		_fail("Rat anchor offset mismatch: expected (-8, -21), got %s." % str(sprite.position))
		return false
	if not meta.text.contains("animation.mob.rat") or not meta.text.contains("16x15"):
		_fail("Metadata label missing Rat details: %s" % meta.text)
		return false

	return await _verify_attack(page, sprite, [2, 3, 4, 5, 0], 16)


func _verify_attack(page: Node, sprite: AnimatedSprite2D, frames: Array, width: int) -> bool:
	var sheet := sprite.sprite_frames
	if sheet.get_frame_count(&"attack") != frames.size() or sheet.get_animation_loop(&"attack"):
		_fail("Invalid attack length or loop flag")
		return false
	for i in frames.size():
		var tex := sheet.get_frame_texture(&"attack", i) as AtlasTexture
		if not tex or tex.region != Rect2(frames[i] * width, 0, width, 15):
			_fail("Wrong attack region at frame %d" % i)
			return false
	var ends := [0]
	var count_end := func(): ends[0] += 1
	sprite.animation_finished.connect(count_end)
	page.get_node("%AnimationButtonsContainer/AnimBtn_attack").emit_signal("pressed")
	await create_timer(.65).timeout
	sprite.animation_finished.disconnect(count_end)
	if sprite.animation != &"attack" or ends[0] != 1 or sprite.is_playing():
		_fail("Attack must finish exactly once")
		return false
	page.get_node("%AnimationButtonsContainer/AnimBtn_idle").emit_signal("pressed")
	await _wait_frames(1)
	return true


func _verify_scaling_and_single_frame(page: Node) -> bool:
	var pivot: Node2D = page.get_node("%AnchorPivot")
	var sprite: AnimatedSprite2D = page.get_node("%ActorSprite")

	page.get_node("%Scale1xButton").emit_signal("pressed")
	await _wait_frames(1)
	if pivot.scale != Vector2(1, 1):
		_fail("1x button did not apply Vector2(1, 1) scale.")
		return false

	page.get_node("%Scale2xButton").emit_signal("pressed")
	await _wait_frames(1)
	if pivot.scale != Vector2(2, 2):
		_fail("2x button did not apply Vector2(2, 2) scale.")
		return false

	page.get_node("%Scale4xButton").emit_signal("pressed")
	await _wait_frames(1)
	if pivot.scale != Vector2(4, 4):
		_fail("4x button did not apply Vector2(4, 4) scale.")
		return false

	# 在 Rat idle (0,0,0,1) 上验证暂停与单帧步进保留重复帧槽位。
	page.get_node("%PlayPauseButton").emit_signal("pressed")
	await _wait_frames(1)
	if sprite.is_playing():
		_fail("Play/Pause button failed to pause animation.")
		return false

	sprite.frame = 0
	var expected_regions := [
		Rect2(0, 0, 16, 15),
		Rect2(0, 0, 16, 15),
		Rect2(0, 0, 16, 15),
		Rect2(16, 0, 16, 15),
	]
	for slot in range(expected_regions.size()):
		var frame_tex := sprite.sprite_frames.get_frame_texture(sprite.animation, sprite.frame) as AtlasTexture
		if frame_tex == null or frame_tex.region != expected_regions[slot]:
			_fail("Rat idle slot %d region mismatch during single-frame step." % slot)
			return false
		page.get_node("%NextFrameButton").emit_signal("pressed")
		await _wait_frames(1)

	if sprite.frame != 0:
		_fail("Stepping 4 times on 4-frame Rat idle should wrap back to slot 0, got %d." % sprite.frame)
		return false

	page.get_node("%PrevFrameButton").emit_signal("pressed")
	await _wait_frames(1)
	if sprite.frame != 3:
		_fail("PrevFrame from slot 0 should wrap to slot 3, got %d." % sprite.frame)
		return false

	page.get_node("%PlayPauseButton").emit_signal("pressed")
	await _wait_frames(1)
	if not sprite.is_playing():
		_fail("Play/Pause button failed to resume animation.")
		return false

	return true


func _verify_whole_sheet_atlas(page: Node) -> bool:
	var anim_viewport: Control = page.get_node("%AnimationViewportPanel")
	var atlas_viewport: Control = page.get_node("%AtlasViewportPanel")
	var atlas_rect: TextureRect = page.get_node("%AtlasTextureRect")
	var meta: Label = page.get_node("%MetadataLabel")

	page.get_node("%ModeAtlasButton").emit_signal("pressed")
	await _wait_frames(1)
	if anim_viewport.visible or not atlas_viewport.visible:
		_fail("ModeAtlasButton failed to switch to whole-sheet atlas viewport.")
		return false

	var sewers_btn: Button = page.get_node("%AtlasButtonsContainer").get_node_or_null("AtlasBtn_texture_environment_sewers")
	if sewers_btn == null:
		_fail("Sewers atlas button not found.")
		return false
	sewers_btn.emit_signal("pressed")
	await _wait_frames(1)
	if atlas_rect.texture == null or atlas_rect.texture.resource_path != "res://assets/shattered/environment/tiles_sewers.png":
		_fail("Selecting sewers atlas did not load tiles_sewers.png.")
		return false
	if atlas_rect.texture_filter != CanvasItem.TEXTURE_FILTER_NEAREST:
		_fail("AtlasTextureRect must enforce nearest texture filtering.")
		return false
	if not meta.text.contains("registered") or not meta.text.contains("A-003"):
		_fail("Sewers whole-sheet metadata must explicitly mark registered status and A-003 boundary.")
		return false

	page.get_node("%AtlasScale1xButton").emit_signal("pressed")
	await _wait_frames(1)
	if atlas_rect.custom_minimum_size != Vector2(256, 256):
		_fail("Sewers atlas 1x size mismatch: %s" % str(atlas_rect.custom_minimum_size))
		return false

	page.get_node("%AtlasScale2xButton").emit_signal("pressed")
	await _wait_frames(1)
	if atlas_rect.custom_minimum_size != Vector2(512, 512):
		_fail("Sewers atlas 2x size mismatch: %s" % str(atlas_rect.custom_minimum_size))
		return false
	var viewport_width := float(ProjectSettings.get_setting("display/window/size/viewport_width"))
	if page.size.x > viewport_width + 1.0 or page.get_combined_minimum_size().x > viewport_width + 1.0:
		_fail("Atlas mode overflowed viewport width: size=%s min_size=%s limit=%s" % [str(page.size), str(page.get_combined_minimum_size()), str(viewport_width)])
		return false

	var items_btn: Button = page.get_node("%AtlasButtonsContainer").get_node_or_null("AtlasBtn_texture_items")
	if items_btn == null:
		_fail("Items atlas button not found.")
		return false
	items_btn.emit_signal("pressed")
	page.get_node("%AtlasScale1xButton").emit_signal("pressed")
	await _wait_frames(1)
	if atlas_rect.texture.resource_path != "res://assets/shattered/sprites/items.png":
		_fail("Selecting items atlas did not load items.png.")
		return false
	if atlas_rect.custom_minimum_size != Vector2(256, 512):
		_fail("Items atlas 1x size mismatch: %s" % str(atlas_rect.custom_minimum_size))
		return false

	page.get_node("%ModeAnimationButton").emit_signal("pressed")
	await _wait_frames(1)
	if not anim_viewport.visible or atlas_viewport.visible:
		_fail("ModeAnimationButton failed to switch back to mapped animation viewport.")
		return false

	return true


func _verify_audio_controls(page: Node) -> bool:
	var selector: OptionButton = page.get_node("%AudioSelector")
	var player: AudioStreamPlayer = page.get_node("%AudioPlayer")
	var play_btn: Button = page.get_node("%AudioPlayButton")
	var stop_btn: Button = page.get_node("%AudioStopButton")

	if player.playing:
		_fail("AudioPlayer must remain stopped before clicking Play.")
		return false

	# 使用第 0 条长音乐 theme_1.ogg 验证播停与切换停止前一条。
	selector.select(0)
	selector.emit_signal("item_selected", 0)
	await _wait_frames(1)
	play_btn.emit_signal("pressed")
	await _wait_frames(2)
	if not player.playing or player.stream == null or player.stream.resource_path != "res://assets/shattered/music/theme_1.ogg":
		_fail("Playing theme_1.ogg did not start AudioStreamPlayer.")
		return false

	# 切换到第 2 条音效 click.mp3 时必须立刻停止前一条播放，且不自动播放。
	selector.select(2)
	selector.emit_signal("item_selected", 2)
	await _wait_frames(1)
	if player.playing:
		_fail("Switching selected audio entry must stop previous audio immediately.")
		return false
	if player.stream == null or player.stream.resource_path != "res://assets/shattered/sounds/click.mp3":
		_fail("Switching selected audio entry did not load click.mp3.")
		return false

	# 切换到第 1 条长音乐 sewers_1.ogg，验证播放后再手动停止。
	selector.select(1)
	selector.emit_signal("item_selected", 1)
	await _wait_frames(1)
	play_btn.emit_signal("pressed")
	await _wait_frames(2)
	if not player.playing or player.stream.resource_path != "res://assets/shattered/music/sewers_1.ogg":
		_fail("Playing sewers_1.ogg failed.")
		return false

	stop_btn.emit_signal("pressed")
	await _wait_frames(1)
	if player.playing:
		_fail("Stop button did not stop AudioStreamPlayer.")
		return false

	var players := page.find_children("*", "AudioStreamPlayer", true, false)
	if players.size() != 1:
		_fail("Audio controls must reuse a single AudioStreamPlayer, found %d." % players.size())
		return false

	return true


func _wait_frames(count: int) -> void:
	for _i in range(count):
		await process_frame


func _fail(message: String) -> void:
	push_error(message)
	quit(1)
