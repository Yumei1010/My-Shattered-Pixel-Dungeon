extends SceneTree

const PAGE = preload("res://scenes/ui/page/project_page/project_page.tscn")
const EXPECTED = "M0 · 基础工程已就绪\n下一阶段：M1 · 规则基线与地牢核心"

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var page = PAGE.instantiate()
	root.add_child(page)
	if not await _wait_for_status(page):
		_fail("Initial snapshot was not delivered.")
		return

	var status = page.get_node("%Status")
	status.text = "pending"
	page.get_node("%RefreshButton").emit_signal("pressed")
	if not await _wait_for_status(page):
		_fail("Button did not complete the command-query-event-view chain.")
		return

	# 请求尚有延迟 UI 回调时销毁页面，确认不会访问已经释放的节点。
	page.get_node("%RefreshButton").emit_signal("pressed")
	page.queue_free()
	await process_frame
	page = PAGE.instantiate()
	root.add_child(page)
	if not await _wait_for_status(page):
		_fail("Reopened page did not receive a fresh snapshot.")
		return

	print("SMOKE PASS: startup, input, CQRS, main-thread rendering, page reentry.")
	# 走真实退出按钮，验证退出路径，不由测试直接终止成功运行。
	page.get_node("%QuitButton").emit_signal("pressed")

func _wait_for_status(page: Node) -> bool:
	for frame in range(300):
		await process_frame
		if page.get_node("%Status").text == EXPECTED:
			return true
	return false

func _fail(message: String) -> void:
	push_error(message)
	quit(1)
