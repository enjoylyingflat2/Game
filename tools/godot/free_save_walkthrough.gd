extends SceneTree
# GUI walk: actual inputs, fresh scene and a separate user data directory supplied by the runner.

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	printerr("FREE_SAVE_WALK_FAIL ", message)
	quit(1)

func _frames(count: int = 5) -> void:
	for unused in count:
		await process_frame

func _look(name: String) -> Button:
	return current_scene.find_child(name,true,false) as Button

func _key(code: int) -> void:
	for pressed in [true,false]:
		var event := InputEventKey.new()
		event.keycode=code
		event.physical_keycode=code
		event.pressed=pressed
		root.push_input(event,true)

func _tap(button: Button) -> bool:
	if not button or not button.is_visible_in_tree() or button.disabled:
		return false
	var p := button.get_global_rect().get_center()
	for pressed in [true,false]:
		var event := InputEventMouseButton.new()
		event.position=p
		event.global_position=p
		event.button_index=MOUSE_BUTTON_LEFT
		event.pressed=pressed
		root.push_input(event,true)
	await _frames()
	return true

func _free() -> Control:
	return current_scene.get_node_or_null("FreeView") as Control

func _state(f: Control) -> Array:
	return [f.get_meta("port"),f.get_meta("cash_cents"),f.get_meta("cargo"),
		f.get_meta("supplies"),f.get_meta("day")]

func _run() -> void:
	# Never run this helper on the player's regular profile.
	if OS.get_environment("VOYAGE_TEST_SETTINGS")!="isolated-userdata":
		_fail("必須使用獨立暫存取代一般存檔目錄")
		return
	var main := str(ProjectSettings.get_setting("application/run/main_scene",""))
	if main.is_empty() or change_scene_to_file(main)!=OK:
		_fail("找不到入口")
		return
	await scene_changed
	await _frames()
	if _look("Action2") or not await _tap(_look("Action0")):
		_fail("暫存一開始不該有過去的航程")
		return
	if not _free():
		_fail("沒有進自由航行")
		return
	var f := _free()
	if not await _tap(_look("YuegangMarket")) or not await _tap(_look("BuyOne")):
		_fail("無法在月港載一件貨")
		return
	_key(KEY_ESCAPE)
	await _frames()
	if not await _tap(_look("Port_tayouan")) or not await _tap(_look("SailButton")):
		_fail("無法出月港")
		return
	_key(KEY_L)
	await _frames()
	var button := _look("SaveDock")
	if not button or not button.disabled:
		_fail("海上不能有可用的存檔")
		return
	for seconds in 20:
		if f.get_meta("port","")=="tayouan":
			break
		if f.get_meta("paused",false):
			_key(KEY_SPACE)
		await create_timer(0.85).timeout
	if f.get_meta("port","")!="tayouan" or _state(f)[2]!=1:
		_fail("未在大員靠泊保有貨物")
		return
	_key(KEY_L)
	await _frames()
	var baseline := _state(f)
	if not await _tap(_look("SaveDock")) or _state(f)!=baseline:
		_fail("停泊存檔不該推進時間或變動吃水")
		return
	if change_scene_to_file(main)!=OK:
		_fail("不能重建入口")
		return
	await scene_changed
	await _frames()
	if not await _tap(_look("Action2")) or not _free() or not current_scene.get_meta("free_resumed",false):
		_fail("沒有從標題續玩")
		return
	if _state(_free())!=baseline:
		_fail("重建後的港、銀、貨、糧或日期不符")
		return
	print("FREE_SAVE_RESUME_OK ", baseline)
	quit(0)
