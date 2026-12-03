extends SceneTree

# This harness never invokes a C# method or emits a Button signal directly.
var folder := ""
var free: Control

func _initialize() -> void:
	call_deferred("_run")

func _fail(text: String) -> void:
	printerr("FREE_WALKTHROUGH_FAIL: ", text)
	quit(1)

func _settle() -> void:
	for n in 4:
		await process_frame

func _key(key: int) -> void:
	for down in [true,false]:
		var event := InputEventKey.new()
		event.keycode = key
		event.physical_keycode = key
		event.pressed = down
		root.push_input(event,true)

func _click(button: Button) -> bool:
	if not button or not button.is_visible_in_tree() or button.disabled:
		_fail("找不到可用按鈕")
		return false
	var point := button.get_global_rect().get_center()
	if not root.get_visible_rect().has_point(point):
		_fail("按鈕不在畫面內：" + str(button.name) + " " + str(point))
		return false
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	root.push_input(motion,true)
	for down in [true,false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.global_position = point
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		root.push_input(event,true)
	await _settle()
	return true

func _button(id: String) -> Button:
	return free.find_child(id,true,false) as Button

func _do(id: String) -> bool:
	var button := _button(id)
	if not button:
		_fail("找不到按鈕：" + id)
		return false
	return await _click(button)

func _keyboard_accept(id: String) -> bool:
	var button := _button(id)
	if not button or not button.is_visible_in_tree() or button.disabled:
		_fail("無法以鍵盤找到：" + id)
		return false
	for n in 55:
		if root.gui_get_focus_owner() == button:
			_key(KEY_ENTER)
			await _settle()
			return true
		_key(KEY_TAB)
		await process_frame
	_fail("Tab 到不了：" + id)
	return false

func _shot(name: String) -> bool:
	if folder.is_empty():
		return true
	if DisplayServer.get_name().to_lower()=="headless":
		_fail("指定截圖卻沒有顯示器")
		return false
	await RenderingServer.frame_post_draw
	var frame := root.get_texture().get_image()
	if not frame or frame.get_width()<960 or frame.save_png(folder.path_join(name+".png"))!=OK:
		_fail("無法截出畫面：" + name)
		return false
	print("FREE_SCREENSHOT ",name)
	return true

func _location() -> Vector2:
	return Vector2(float(free.get_meta("player_lon",0.0)),float(free.get_meta("player_lat",0.0)))

func _run() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--screenshots="):
			folder = arg.trim_prefix("--screenshots=")
	var path := str(ProjectSettings.get_setting("application/run/main_scene",""))
	if path.is_empty() or change_scene_to_file(path)!=OK:
		_fail("載入遊戲入口失敗")
		return
	await scene_changed
	await _settle()
	if not await _click(current_scene.get_node_or_null("%Orders/Action0") as Button):
		return
	free = current_scene.get_node_or_null("FreeView") as Control
	if not free or free.get_meta("port","")!="yuegang" or int(free.get_meta("ship_count",0))<8:
		_fail("自由航行沒有載入月港及商船")
		return
	for port in ["yuegang","tayouan","manila","macau","nagasaki","hoian"]:
		if not _button("Port_"+port):
			_fail("地圖缺少港口：" + port)
			return
	var start_day := int(free.get_meta("day",-1))
	var start_cash := int(free.get_meta("cash_cents",-1))
	var start_point := _location()
	if start_day<0 or start_point==Vector2.ZERO or int(free.get_meta("moving_ships",0))<1:
		_fail("缺少可信的船位、時間或正在航行的對手")
		return
	if not await _do("MarketTab") or not await _do("BuyOne"):
		return
	if int(free.get_meta("cargo",-1))!=1 or int(free.get_meta("cash_cents",-1))>=start_cash:
		_fail("買貨沒有同時加貨和扣現金")
		return
	if not await _shot("01-月港"):
		return
	if not await _do("Port_manila") or not await _do("SailButton"):
		return
	if free.get_meta("port","missing")!="" or free.get_meta("destination","")!="manila":
		_fail("選了馬尼拉但未出港")
		return
	var wait_for_movement := Time.get_ticks_msec()+15000
	while int(free.get_meta("day",start_day))<=start_day and Time.get_ticks_msec()<wait_for_movement:
		await process_frame
	if _location()==start_point or int(free.get_meta("day",start_day))<=start_day:
		_fail("出港後船位或日期未前進")
		return
	if not bool(free.get_meta("paused",false)):
		if not await _do("PauseButton"):
			return
	if not await _do("Port_tayouan"):
		return
	if free.get_meta("destination","")!="manila" or free.get_meta("selected_port","")!="tayouan":
		_fail("預選大員應先比較，不該直接切掉目前航線")
		return
	if not await _shot("02-航行"):
		return
	if not await _do("SailButton"):
		return
	if free.get_meta("destination","")!="tayouan" or free.get_meta("event_kind","")!="turn":
		_fail("海中無法真正改道至大員")
		return
	print("FREE_MIDCOURSE manila→tayouan day=",free.get_meta("day",0))
	if not await _do("SpeedButton") or not await _do("SpeedButton"):
		return
	if int(free.get_meta("speed",0))!=8:
		_fail("沒有切到八倍速")
		return
	var moved := false
	var guard := Time.get_ticks_msec()+25000
	var last_contact := -1
	while free.get_meta("port","")=="" and Time.get_ticks_msec()<guard:
		await process_frame
		var now := int(free.get_meta("day",start_day))
		if now>start_day and _location()!=start_point:
			moved=true
		if bool(free.get_meta("paused",false)) and free.get_meta("event_kind","")=="encounter" and now!=last_contact:
			print("FREE_ENCOUNTER_PAUSED day=",now)
			last_contact=now
			if not await _do("PauseButton"):
				return
	if free.get_meta("port","")!="tayouan" or not moved or not bool(free.get_meta("paused",false)):
		_fail("船沒前進、沒有到大員，或到港時未自動停下")
		return
	var arrival_day := int(free.get_meta("day",start_day))
	if arrival_day<=start_day or free.get_meta("event_kind","")!="arrival":
		_fail("到港日期或自動暫停事件錯誤")
		return
	if not await _shot("03-大員"):
		return
	if not await _do("MarketTab"):
		return
	var pre_sale := int(free.get_meta("cash_cents",-1))
	if not await _keyboard_accept("SellOne"):
		return
	if int(free.get_meta("cargo",-1))!=0 or int(free.get_meta("cash_cents",-1))<=pre_sale:
		_fail("鍵盤賣貨沒有同時減貨和收錢")
		return
	if not await _do("ReportsTab"):
		return
	if int(free.get_meta("report_count",0))<=0:
		_fail("沒有實際送達的船傳商情")
		return
	if not await _shot("04-船傳商情"):
		return
	print("FREE_PLAY yuegang→tayouan input=mouse+keyboard arrival_day=",arrival_day)
	if not await _do("ReturnTitle"):
		return
	if current_scene.get_meta("stage_id","")!="title":
		_fail("無法返回標題或選擇舊首航教學")
		return
	print("FREE_WALKTHROUGH_OK")
	quit(0)
