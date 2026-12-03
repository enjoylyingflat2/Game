extends SceneTree

# Exercise the configured entry scene via GUI events only, not gameplay APIs or button callbacks.
const PHASES := ["title", "quotes", "cargo", "departure", "encounter", "reroute", "arrival", "settlement"]
var shot_path := ""
var settlement_path := ""
var clean_opening: Array = []
var first_round := "orders"
var first_seed := 1625
var explicit_seed := false
var first_near_quote := ""
var first_far_quote := ""

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	printerr("WALKTHROUGH_FAIL: ", message)
	quit(1)

func _key(key: int, pressed: bool) -> void:
	var event := InputEventKey.new()
	event.keycode = key
	event.physical_keycode = key
	event.pressed = pressed
	root.push_input(event, true)

func _press(key: int) -> void:
	_key(key, true)
	_key(key, false)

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

func _settle_layout() -> void:
	for frame in 4:
		await process_frame

func _state() -> Array:
	return [current_scene.get_meta("cash_cents"), current_scene.get_meta("cargo_units"),
		current_scene.get_meta("day"), current_scene.get_meta("supplies")]

func _take_screenshot(path: String) -> bool:
	if DisplayServer.get_name().to_lower() == "headless":
		_fail("無畫面模式不可截圖；有顯示器或 Xvfb 時再執行")
		return false
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	if not img or img.is_empty() or img.get_width() < 960 or img.save_png(path) != OK:
		_fail("無法將正式遊戲畫面寫入 " + path)
		return false
	print("WALK_SCREENSHOT ", path)
	return true

func _action(index: int) -> Button:
	return current_scene.get_node_or_null("%%Orders/Action%d" % index) as Button

func _play(use_mouse: bool, target: String, crates: int, round_id: String, seed: int) -> bool:
	var before := ""
	var case_name := "mouse" if use_mouse else "keyboard"
	for expected in PHASES:
		await _settle_layout()
		var phase := str(current_scene.get_meta("stage_id", "missing"))
		if phase != expected:
			_fail("%s：預期 %s，實際 %s" % [case_name, expected, phase])
			return false
		var cover := current_scene.get_node_or_null("WatercolorCover") as TextureRect
		if not cover or cover.is_visible_in_tree() != (phase == "title"):
			_fail("水彩封面出現在錯誤階段：" + phase)
			return false
		var dispatch := current_scene.get_node("%Dispatch") as Label
		if not dispatch or dispatch.text.strip_edges().is_empty() or dispatch.text == before:
			_fail("看不到新階段的可讀文字：" + phase)
			return false
		before = dispatch.text
		if current_scene.get_meta("round_key","") != round_id or current_scene.get_meta("round_seed",0) != seed:
			_fail("局別／種子與可重播設定不同：" + str([round_id,seed]))
			return false
		if phase == "quotes":
			var chapter_chart := current_scene.get_node_or_null("%Chart") as Control
			var captain := current_scene.find_child("CaptainPortrait",true,false) as TextureRect
			if not chapter_chart or not chapter_chart.get_meta("watercolor_ready",false) or not captain or not captain.texture or not captain.is_visible_in_tree():
				_fail("首航沒有載入水彩航線與紀行舟肖像")
				return false
			if use_mouse and not shot_path.is_empty():
				if not await _take_screenshot(shot_path.get_basename() + "-紀行舟.png"):
					return false
			if clean_opening.is_empty():
				clean_opening = _state()
				if clean_opening[0] <= 0 or clean_opening[1] != 0 or clean_opening[3] <= 0:
					_fail("初始帳本不合理：" + str(clean_opening))
					return false
			elif _state() != clean_opening:
				_fail("新一趟沒有重設現金、貨物、時間和補給")
				return false
			else:
				print("WALK_RESTART_OK ", round_id, "/", seed, " ", _state())
		if phase == "departure" and (current_scene.get_meta("cargo_units", -1) != crates or
			current_scene.get_meta("cash_cents", -1) >= clean_opening[0]):
			_fail("選的貨沒有實際裝船扣款")
			return false
		if phase == "reroute":
			var current_quotes: Array[String] = []
			for place in ["TaiouanCard", "ManilaCard"]:
				var card := current_scene.find_child(place, true, false) as PanelContainer
				var evidence := card.find_child("QuoteEvidence", true, false) as Label if card else null
				if not evidence or not evidence.is_visible_in_tree() or not evidence.text.contains("帶來") or not evidence.text.contains("第"):
					_fail("選航向時缺少報價日期／來源：" + place)
					return false
				var bid := card.find_child("RouteBid", true, false) as Label
				if not bid or not bid.is_visible_in_tree() or not bid.text.contains("→"):
					_fail("看不到兩封實際舊／新報價：" + place)
					return false
				current_quotes.push_back(bid.text)
			if use_mouse:
				first_near_quote = current_quotes[0]
				first_far_quote = current_quotes[1]
			elif first_near_quote == current_quotes[0] and first_far_quote == current_quotes[1]:
				_fail("第二趟行情沒有變，重玩未換局")
				return false
			if use_mouse and not shot_path.is_empty():
				if not await _take_screenshot(shot_path):
					return false
		if phase == "arrival" and (current_scene.get_meta("arrived", "") != target or current_scene.get_meta("cargo_units", -1) != crates):
			_fail("沒有實際開到所選的港，或到港前貨物已消失：" + target)
			return false
		if phase == "settlement":
			if not bool(current_scene.get_meta("finished", false)) or current_scene.get_meta("arrived", "") != target or 				current_scene.get_meta("cargo_units", -1) != 0 or not dispatch.text.contains("淨利"):
				_fail("結算缺少已完成的航程／貨物／淨利")
				return false
			print("WALK_ROUTE_OK ", target, " ", case_name, " ", crates, " crates ",
				round_id, "/", seed, " net_cents=", current_scene.get_meta("net_cents",0))
			if use_mouse and not settlement_path.is_empty():
				if not await _take_screenshot(settlement_path):
					return false
		var index := 1 if phase == "title" or (phase == "cargo" and crates == 1) or (phase == "reroute" and target == "manila") else 0
		var button := _action(index)
		if not button or not button.is_visible_in_tree() or button.disabled or button.text.strip_edges().is_empty():
			_fail("找不到可點的選項：" + phase)
			return false
		var rect := button.get_global_rect()
		if not root.get_visible_rect().encloses(rect):
			_fail("按鈕超出視窗：" + phase + " " + str(rect))
			return false
		print("WALK_STAGE %s %s | %s | %s" % [case_name, phase, current_scene.get_node("%Heading").text, button.text])
		if use_mouse:
			_mouse(button, true)
			_mouse(button, false)
		else:
			if index == 1:
				_press(KEY_TAB)
				await process_frame
			if root.gui_get_focus_owner() != button:
				_fail("鍵盤焦點不在這個選項：" + phase)
				return false
			_press(KEY_ENTER)
	await _settle_layout()
	if current_scene.get_meta("stage_id","") != "title" or _state()[1] != 0:
		_fail("結算後沒有回到乾淨標題")
		return false
	return true

func _run() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--screenshot="):
			shot_path = arg.trim_prefix("--screenshot=")
		elif arg.begins_with("--settlement="):
			settlement_path = arg.trim_prefix("--settlement=")
		elif arg.begins_with("--demo-scenario="):
			first_round = arg.trim_prefix("--demo-scenario=")
		elif arg.begins_with("--demo-seed="):
			first_seed = int(arg.trim_prefix("--demo-seed="))
			explicit_seed = true
	if first_round not in ["orders", "ordinary"]:
		_fail("不支援的測試局別：" + first_round)
		return
	if first_round == "ordinary" and not explicit_seed:
		first_seed = 1626
	var scene := str(ProjectSettings.get_setting("application/run/main_scene",""))
	if scene.is_empty() or change_scene_to_file(scene) != OK:
		_fail("無法載入遊戲入口")
		return
	await scene_changed
	await _settle_layout()
	var cover := current_scene.get_node_or_null("WatercolorCover") as TextureRect
	if not cover or not cover.is_visible_in_tree() or not cover.texture or cover.texture.get_width() < 1280:
		_fail("正確寬度的水彩封面未載入標題")
		return
	if not cover.get_global_rect().encloses(root.get_visible_rect()):
		_fail("水彩封面沒有填滿視窗")
		return
	print("WALK_WATERCOLOR_COVER_OK ", cover.texture.get_size())
	if not shot_path.is_empty():
		if not await _take_screenshot(shot_path.get_basename() + "-水彩標題.png"):
			return
	var first_destination := "tayouan" if first_round == "orders" else "manila"
	var second_destination := "manila" if first_round == "orders" else "tayouan"
	var second_round := "ordinary" if first_round == "orders" else "orders"
	var second_seed := -2147483648 if first_seed == 2147483647 else first_seed + 1
	if not await _play(true,first_destination,3,first_round,first_seed):
		return
	if not await _play(false,second_destination,1,second_round,second_seed):
		return
	var third_seed := -2147483648 if second_seed == 2147483647 else second_seed + 1
	if current_scene.get_meta("round_key","") != first_round or current_scene.get_meta("round_seed",0) != third_seed:
		_fail("再次回標題時未遞增種子")
		return
	print("WALK_NEXT_ROUND ", first_round, "/", third_seed)
	print("WALKTHROUGH_OK 2/2 + restart")
	quit(0)
