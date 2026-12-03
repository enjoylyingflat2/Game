extends SceneTree

# This runner observes the actual game scene. Its only actions are GUI events;
# it never constructs a Core object, emits pressed(), or calls gameplay methods.
const PHASES := ["quotes", "cargo", "departure", "encounter", "reroute", "arrival", "settlement"]
var shot_path := ""

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	printerr("WALKTHROUGH_FAIL: ", message)
	quit(1)

func _key(pressed: bool) -> void:
	var event := InputEventKey.new()
	event.keycode = KEY_ENTER
	event.physical_keycode = KEY_ENTER
	event.pressed = pressed
	root.push_input(event, true)

func _mouse(button: Button, pressed: bool) -> void:
	var point := button.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	root.push_input(motion, true)
	var event := InputEventMouseButton.new()
	event.position = point
	event.global_position = point
	event.button_index = MOUSE_BUTTON_LEFT
	event.pressed = pressed
	root.push_input(event, true)

func _run() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--screenshot="):
			shot_path = arg.trim_prefix("--screenshot=")
	if change_scene_to_file("res://FirstVoyageView.tscn") != OK:
		_fail("無法載入正式首航場景")
		return
	await scene_changed
	var before := ""
	for i in PHASES.size():
		for frame in 3:
			await process_frame
		var phase := str(current_scene.get_meta("stage_id", "missing"))
		if phase != PHASES[i]:
			_fail("預期 %s，實際 %s" % [PHASES[i], phase])
			return
		var label := current_scene.get_node("%Dispatch") as Label
		if not label or label.text.strip_edges().is_empty() or label.text == before:
			_fail("玩家尚未看到該階段的新消息：" + phase)
			return
		before = label.text
		var action := current_scene.get_node_or_null("%Orders/Action0") as Button
		if not action or not action.is_visible_in_tree() or action.disabled or action.text.strip_edges().is_empty():
			_fail("找不到可以操作的主行動：" + phase)
			return
		print("WALK_STAGE %s | %s | %s" % [phase, current_scene.get_node("%Heading").text, action.text])
		if i == PHASES.size() - 1:
			if not bool(current_scene.get_meta("finished", false)):
				_fail("結算已顯示，但核心未完成首航")
				return
			break
		if i % 2 == 0:
			_mouse(action, true)
			_mouse(action, false)
		else:
			if root.gui_get_focus_owner() != action:
				_fail("鍵盤焦點不在主行動：" + phase)
				return
			_key(true)
			_key(false)

	if not shot_path.is_empty():
		if DisplayServer.get_name().to_lower() == "headless":
			_fail("無畫面模式不可截圖；有顯示器或 Xvfb 時再執行")
			return
		await RenderingServer.frame_post_draw
		var img := root.get_texture().get_image()
		if not img or img.is_empty() or img.get_width() < 1 or img.save_png(shot_path) != OK:
			_fail("無法將正式遊戲畫面寫入 " + shot_path)
			return
		print("WALK_SCREENSHOT ", shot_path)
	print("WALKTHROUGH_OK 7/7")
	quit(0)
