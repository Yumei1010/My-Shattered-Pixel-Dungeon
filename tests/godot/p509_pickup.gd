extends "res://tests/godot/seed_actions_smoke.gd"


# 用连续两帧的位移与按钮中心核对方向，避免把仅仅出现过的物品当成飞向了正确入口。
func _verify_flight(page: Node, target_id: String, status: bool) -> bool:
	var button := _find_button(page, target_id)
	var canvas := page.get_node("DungeonCanvas")
	if not button or not button.is_visible_in_tree():
		_fail("Invisible pickup destination " + target_id)
		return false
	var target := button.get_global_rect().get_center()
	var start := Vector2.INF
	for tick in 700:
		await process_frame
		var item := page.get_node_or_null("PickedUpItem") as Sprite2D
		if not item or not item.visible:
			if start != Vector2.INF: break
			continue
		if start == Vector2.INF:
			start = item.global_position
			continue
		var point := item.global_position
		if point.distance_to(start) < 5: continue
		var distance := Geometry2D.get_closest_point_to_segment(point, start, target).distance_to(point)
		if DisplayServer.get_name() != "headless":
			await RenderingServer.frame_post_draw
			var file := OS.get_environment("SPD_SAVE_DIR").path_join("flight.png")
			if root.get_texture().get_image().save_png(file) != OK:
				_fail("Cannot capture pickup flight")
				return false
		print("P509 FLIGHT %s start=%s point=%s target=%s error=%s" % [target_id, start, point, target, distance])
		if distance > 1 or point.distance_to(target) >= start.distance_to(target):
			_fail("Pickup did not fly toward " + target_id)
			return false
		if status and not int(canvas.get("ActivePopupCount")):
			_fail("Missing status text during pickup")
			return false
		return true
	_fail("No live pickup flight toward " + target_id)
	return false
