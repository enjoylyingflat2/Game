extends SceneTree

# This harness never invokes a C# method or emits a Button signal directly.
var folder := ""
var cargo_picture_seen: Dictionary={}
var free: Control
var ambient_unpaused := false

func _initialize() -> void:
	call_deferred("_run")

func _fail(text: String) -> void:
	printerr("FREE_WALKTHROUGH_FAIL: ", text)
	quit(1)

func _settle() -> void:
	for n in 4:
		await process_frame

func _key(key: int, control_held: bool=false, unicode: int=0) -> void:
	for down in [true,false]:
		var event := InputEventKey.new()
		event.keycode = key
		event.physical_keycode = key
		event.pressed = down
		event.ctrl_pressed = control_held
		event.unicode = unicode
		root.push_input(event,true)

func _click(button: Control) -> bool:
	if not button or not button.is_visible_in_tree() or (button is BaseButton and button.disabled):
		_fail("找不到可用按鈕：" + (str(button.name) if button else "（不存在）"))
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

func _ensure_details() -> bool:
	if bool(free.get_meta("details_open",false)):
		return true
	if not await _click(_button("DetailsToggle")):
		return false
	if not bool(free.get_meta("details_open",false)):
		_fail("詳情按鈕未打開抽屜")
		return false
	return true

func _do(id: String) -> bool:
	if id in ["HarborTab","MarketTab","ReportsTab","OffersTab"]:
		if not await _ensure_details():
			return false
	var button := _button(id)
	if button and not button.is_visible_in_tree() and id in ["TavernHold","TavernSilk","TavernMarkPort","BerthNotes","BerthNext","MarkRivalBerth"]:
		if not await _click(_button("TavernQuoteTab")):
			return false
	if button and not button.is_visible_in_tree() and id in ["RiverNear","RiverFar","LeaveNorthChart","CarryNorthChart","ShowNorthChart"]:
		if not await _click(_button("TavernPeopleTab")):
			return false
	if not button:
		_fail("找不到按鈕：" + id)
		return false
	if not await _click(button):
		return false
	if id=="ReturnTitle":
		var until := Time.get_ticks_msec()+3000
		while current_scene.get_meta("stage_id","")!="title" and Time.get_ticks_msec()<until:
			await process_frame
		if current_scene.get_meta("stage_id","")!="title":
			_fail("回標題等候靠港備份超過三秒")
			return false
	return true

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

func _choose(id: String, index: int, check_mixed: bool=false) -> bool:
	if not await _do(id):
		return false
	var panel := free.find_child("CargoPickerOverlay",true,false) as Control
	if not panel or not panel.is_visible_in_tree():
		_fail("同畫面選單沒有打開：" + id)
		return false
	if check_mixed:
		var silk := _button("ReportChoice0")
		var porcelain := _button("ReportChoice1")
		if not silk or not porcelain or not silk.text.contains("船上 3") or not porcelain.text.contains("船上 1"):
			_fail("海上商情沒有可選的混裝貨物")
			return false
	var prefix := "MarketChoice" if id=="GoodSelector" else "ReportChoice"
	if not cargo_picture_seen.get(id,false):
		var opener := _button(id)
		if not opener or not opener.icon or opener.icon.get_size()!=Vector2(128,128):
			_fail("貨物選擇按鈕欠水彩圖示："+id)
			return false
		for n in 8:
			var cargo := _button(prefix+str(n))
			if not cargo or not cargo.icon or cargo.icon.get_size()!=Vector2(128,128):
				_fail("八種貨之一沒有實際載入圖示："+prefix+str(n))
				return false
		if id=="GoodSelector" and not await _shot("01c-八種水彩貨圖"):
			return false
		cargo_picture_seen[id]=true
		print("FREE_CARGO_ART_OK ",id)
	if not await _keyboard_accept(prefix+str(index)):
		return false
	if panel.is_visible_in_tree():
		_fail("選完後沒有收合：" + id)
		return false
	return true

func _blocked_quantity() -> bool:
	var spin := free.find_child("TradeQuantity",true,false) as SpinBox
	var buy := _button("BuyOne")
	if not spin or not buy:
		_fail("沒有批量輸入或買入按鈕")
		return false
	var button_y := buy.get_global_rect().position.y
	if not await _click(spin.get_line_edit()):
		return false
	_key(KEY_A,true)
	_key(KEY_3,false,51)
	_key(KEY_6,false,54)
	_key(KEY_ENTER)
	await _settle()
	var label := free.find_child("TradeHint",true,false) as Label
	if int(free.get_meta("trade_qty",0))!=36 or not buy.disabled or not label or not label.text.contains("剩餘可買"):
		_fail("超過可買量時，應保留件數並說還能買幾件")
		return false
	if absf(buy.get_global_rect().position.y-button_y)>1.0:
		_fail("改件數讓買賣按鈕跳位")
		return false
	if not bool(free.get_meta("watercolor_drawer_loaded",false)):
		_fail("船務抽屜應真正載入 B 水彩帳頁，不得退成未貼圖的框")
		return false
	if not await _shot("00d-交易帳頁水彩"):
		return false
	print("FREE_TRADE_LAYOUT_OK")
	return true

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

func _check_chart_interactions() -> bool:
	var atlas := free.find_child("SeaAtlas",true,false) as Control
	if not atlas or not atlas.is_visible_in_tree() or not free.has_meta("chart_width"):
		_fail("找不到實際水彩海圖尺寸")
		return false
	var rect := atlas.get_global_rect()
	var width := float(free.get_meta("chart_width"))
	var day := int(free.get_meta("day",-1))
	var cash := int(free.get_meta("cash_cents",-1))
	var destination := str(free.get_meta("destination",""))
	if not await _do("DetailsToggle"):
		return false
	if not bool(free.get_meta("details_open",false)) or not atlas.get_global_rect().is_equal_approx(rect) or not is_equal_approx(float(free.get_meta("chart_width")),width):
		_fail("打開抽屜不應擠壓海圖")
		return false
	if not await _do("DetailsToggle"):
		return false
	if bool(free.get_meta("details_open",true)) or not atlas.get_global_rect().is_equal_approx(rect):
		_fail("收起抽屜不應移動海圖")
		return false
	if not await _click(free.find_child("Ship_player",true,false) as Control):
		return false
	if free.get_meta("inspected_ship","")!="player":
		_fail("點擊玩家船應釘選該船")
		return false
	if not await _shot("00b-海圖船名"):
		return false
	if not await _click(free.find_child("Ship_player",true,false) as Control):
		return false
	if free.get_meta("inspected_ship","missing")!="":
		_fail("再次點擊同一艘船應解除釘選")
		return false
	if int(free.get_meta("day",-1))!=day or int(free.get_meta("cash_cents",-1))!=cash or free.get_meta("destination","")!=destination:
		_fail("看船與切換抽屜不得耗時、扣銀或改航向")
		return false
	if int(atlas.get_meta("watercolor_landmarks",0))!=6:
		_fail("海圖要讀到各自不同的六個 B 水彩港圖章")
		return false
	if not await _shot("00e-六港水彩圖章"):
		return false
	print("FREE_CHART_INTERACTIONS_OK")
	return true

func _test_hall() -> bool:
	if not await _do("MarketTab") or not await _choose("GoodSelector",0):
		return false
	var cash := int(free.get_meta("cash_cents",-1))
	var day := int(free.get_meta("day",-1))
	var max_before := int(free.get_meta("buy_max",0))
	if not await _keyboard_accept("LocalHallToggle"):
		return false
	if int(free.get_meta("local_hall_level",-1))!=0 or int(free.get_meta("cash_cents",0))!=cash or int(free.get_meta("local_hall_cost",0))!=1400:
		_fail("預覽應是真正的零級商館價，不能扣款")
		return false
	if not await _keyboard_accept("LocalHallUpgrade"):
		return false
	if int(free.get_meta("local_hall_level",0))!=1 or int(free.get_meta("cash_cents",0))!=cash-1400 or int(free.get_meta("day",-1))!=day:
		_fail("商館應正好扣 14 銀且不改日期")
		return false
	if int(free.get_meta("buy_max",0))<=max_before:
		_fail("升級應帶來同港畫面可見的實際買入額")
		return false
	if not await _shot("08-水彩交易商館"):
		return false
	if not await _do("HarborTab"):
		return false
	print("FREE_HALL_REAL_INPUT_OK")
	if not await _shot("09-自家商館在海圖") or not await _do("ReportsTab"):
		return false
	var desk := free.find_child("ShipDeskScroll",true,false) as ScrollContainer
	if not desk or desk.scroll_vertical!=0:
		_fail("從交易底部的商館切商情，應看得到新頁開頭")
		return false
	print("FREE_DESK_FOCUS_STARTS_AT_TOP")
	return true

func _sample_ambient(previous: int) -> int:
	var count := int(free.get_meta("ambient_crossings",0))
	if count>previous and not bool(free.get_meta("last_crossing_decision",true)) and not bool(free.get_meta("paused",true)) and free.get_meta("port","") == "":
		if not ambient_unpaused and not folder.is_empty():
			call_deferred("_shot","02c-過船不停航")
		ambient_unpaused = true
	return count

func _check_chart_layout() -> bool:
	for company in ["ink","coral","brass"]:
		var texture := load("res://Art/People/Rivals/"+company+"-b.webp") as Texture2D
		if not texture or texture.get_size()!=Vector2(216,216):
			_fail("對手水彩頭像沒有完整封裝："+company)
			return false
	print("FREE_THREE_ORIGINAL_RIVAL_PORTRAITS")
	if not bool(free.get_meta("chart_art_ready",false)):
		_fail("實際海圖沒有載入水彩美術")
		return false
	if folder.is_empty():
		return true
	for size in [Vector2i(1280,720),Vector2i(1280,800)]:
		root.size = size
		await _settle()
		await RenderingServer.frame_post_draw
		var frame := root.get_texture().get_image()
		if not frame or frame.get_size()!=size:
			_fail("渲染截圖沒有隨視窗縮放到 %s" % size)
			return false
		for edge in 4:
			var nonblack := 0
			for n in range(1,101):
				var ix := int(n * (size.x-1) / 101.0)
				var iy := int(n * (size.y-1) / 101.0)
				var point: Vector2i = [Vector2i(1,iy),Vector2i(size.x-2,iy),Vector2i(ix,1),Vector2i(ix,size.y-2)][edge]
				var pixel := frame.get_pixelv(point)
				if maxf(pixel.r,maxf(pixel.g,pixel.b)) > 0.10:
					nonblack += 1
			if nonblack < 20:
				_fail("海圖畫面 %s 的邊緣 %d 出現黑邊" % [size,edge])
				return false
		var label := "海圖-%dx%d" % [size.x,size.y]
		if frame.save_png(folder.path_join(label+".png"))!=OK:
			_fail("無法儲存 " + label)
			return false
		print("FREE_CHART_VIEWPORT ",size.x,"x",size.y," EDGES_OK")
	root.size = Vector2i(1280,720)
	await _settle()
	return true

func _location() -> Vector2:
	return Vector2(float(free.get_meta("player_lon",0.0)),float(free.get_meta("player_lat",0.0)))

func _leave_landing() -> bool:
	if not bool(free.get_meta("harbor_landing",false)):
		return true
	var day := int(free.get_meta("day",-1))
	if not await _do("YuegangBackChart"):
		return false
	if bool(free.get_meta("harbor_landing",true)) or bool(free.get_meta("details_open",true)) or int(free.get_meta("day",-1))!=day:
		_fail("關閉月港入口不應耗時")
		return false
	return true

func _yuegang_landing() -> bool:
	if not bool(free.get_meta("harbor_landing",false)) or not bool(free.get_meta("harbor_art_ready",false)):
		_fail("開始自由航行應顯示月港 B 水彩港景")
		return false
	if not free.has_meta("details_open") or bool(free.get_meta("details_open",true)):
		_fail("進入自由航行時應收起詳情抽屜，先完整顯示港景")
		return false
	var log_view := free.find_child("HarborLog",true,false) as Control
	if log_view and log_view.is_visible_in_tree():
		_fail("航簿不應在初次打開港景時可見")
		return false
	for id in ["Port_yuegang","Port_tayouan","SailButton"]:
		var control := _button(id)
		if control and control.is_visible_in_tree():
			_fail("月港場景背後的海圖控制不應可見：" + id)
			return false
	if not await _shot("00-月港水彩入口"):
		return false
	if not await _do("YuegangMarket"):
		return false
	var buy := _button("BuyOne")
	if not buy or not buy.is_visible_in_tree() or int(free.get_meta("buy_preview_cents",0))<=0:
		_fail("月港交易所沒有接上真實市場")
		return false
	if not bool(free.get_meta("harbor_market_art_ready",false)) or bool(free.get_meta("indoor_tavern",true)):
		_fail("從月港碼頭點交易所，應進入自己水彩室內，不是酒館")
		return false
	if not await _shot("00a-月港交易所室內") or not await _do("MarketBackToDock") or bool(free.get_meta("harbor_market_art_ready",true)):
		_fail("從交易所回到實際碼頭時，交易所底圖應關閉")
		return false
	if not await _do("YuegangSupplies"):
		return false
	var cash := int(free.get_meta("cash_cents",0))
	var supplies := int(free.get_meta("supplies",0))
	var day := int(free.get_meta("day",-1))
	if not await _keyboard_accept("YuegangBuySupplies"):
		return false
	if int(free.get_meta("cash_cents",0))>=cash or int(free.get_meta("supplies",0))!=supplies+5 or int(free.get_meta("day",-1))!=day:
		_fail("補給沒有以現銀購買五日份")
		return false
	if not await _leave_landing() or not await _check_chart_layout() or not await _check_chart_interactions() or not await _do("YuegangEnterHarbor"):
		return false
	if not bool(free.get_meta("harbor_landing",false)):
		_fail("停泊月港時無法從海圖返回港景")
		return false
	return true

func _read_berth_note(day: int, cash: int) -> bool:
	if not await _do("BerthNotes"):
		return false
	var note := free.find_child("BerthNote",true,false) as Label
	if not bool(free.get_meta("rival_note_visible",false)) or not note or not note.is_visible_in_tree():
		_fail("酒館沒有打開離港紙條")
		return false
	if int(free.get_meta("rival_note_count",-1))==0:
		var unavailable := _button("MarkRivalBerth")
		if not note.text.contains("沒見到") or (unavailable and unavailable.is_visible_in_tree() and not unavailable.disabled):
			_fail("沒有競商消息時，不得製造可標記的紙條")
			return false
		print("FREE_BERTH_NOTE_EMPTY")
	else:
		var port := str(free.get_meta("rival_note_port",""))
		if port in ["","yuegang"] or not note.text.contains("可能改道") or not await _do("MarkRivalBerth"):
			_fail("離港紙條沒有可用的當時意向")
			return false
		if free.get_meta("selected_port","")!=port or bool(free.get_meta("harbor_landing",true)):
			_fail("紙條應在海圖標記其實際記錄港口")
			return false
		print("FREE_BERTH_NOTE_MARK ",port)
		if not await _do("YuegangEnterHarbor") or not await _do("YuegangTavern"):
			return false
	if int(free.get_meta("day",-1))!=day or int(free.get_meta("cash_cents",-1))!=cash or free.get_meta("destination","missing")!="":
		_fail("閱讀或標記離港紙條不應耗時、付錢或出航")
		return false
	return true

func _tayouan_landing() -> bool:
	if not bool(free.get_meta("harbor_landing",false)) or free.get_meta("harbor_port","")!="tayouan" or not bool(free.get_meta("harbor_art_ready",false)):
		_fail("實際抵達大員應打開大員水彩港景")
		return false
	if not await _shot("03-大員"):
		return false
	if not await _do("TayouanSupplies"):
		return false
	var refill := _button("YuegangBuySupplies")
	if not refill or not refill.is_visible_in_tree():
		_fail("大員碼頭沒有打開真正的補給欄")
		return false
	if not await _do("TayouanTavern"):
		return false
	var clue := _button("TavernSilk")
	if not clue or not clue.is_visible_in_tree() or clue.text!="談鹿皮":
		_fail("大員酒館應有林淺的本地話題，而非月港的生絲")
		return false
	if not bool(free.get_meta("indoor_tavern",false)) or not bool(free.get_meta("harbor_tavern_art_ready",false)) or not bool(free.get_meta("keeper_art_ready",false)) or free.get_meta("tavern_room_port","")!="tayouan":
		_fail("必須真的載入有林淺的大員專屬室內原畫")
		return false
	if not await _do("TavernSilk") or free.get_meta("tavern_good","")!="deerskin" or not await _shot("03b-大員室內"):
		_fail("點本地話題需要顯示鹿皮；保留同場實機圖")
		return false
	if not await _do("TavernBackToDock") or bool(free.get_meta("indoor_tavern",true)) or not await _do("TayouanMarket"):
		return false
	var buy := _button("BuyOne")
	if not buy or not buy.is_visible_in_tree():
		_fail("大員交易所沒有打開實際市場")
		return false
	print("TAYOUAN_LANDING_OK")
	return true

func _yuegang_tavern() -> bool:
	var cash := int(free.get_meta("cash_cents",0))
	var day := int(free.get_meta("day",-1))
	if not await _do("YuegangTavern"):
		return false
	if not bool(free.get_meta("indoor_tavern",false)) or not bool(free.get_meta("harbor_tavern_art_ready",false)) or not bool(free.get_meta("keeper_art_ready",false)):
		_fail("月港望潮酒館應同時顯示真正的室內與掌櫃肖像")
		return false
	if not await _do("TavernPeopleTab") or free.get_meta("tavern_topic","")!="people" or _button("TavernHold").is_visible_in_tree() or not _button("CourierAskRoute").is_visible_in_tree():
		_fail("月港人物頁未把交易線索與可用談話分開")
		return false
	if not await _shot("20-同一酒館人物頁") or not await _do("TavernQuoteTab") or free.get_meta("tavern_topic","")!="quotes" or _button("CourierAskRoute").is_visible_in_tree():
		_fail("酒館切回商情後不應把來信擠在下面")
		return false
	if int(free.get_meta("cash_cents",0))!=cash or int(free.get_meta("day",-1))!=day:
		_fail("切換人物和商情只改顯示")
		return false
	print("FREE_TAVERN_TABS_ARE_SEPARATE_NO_COST_OK")
	if not await _do("TavernBackToDock") or bool(free.get_meta("indoor_tavern",true)) or not await _do("YuegangTavern") or not await _do("TavernHold"):
		return false
	if not str(free.get_meta("tavern_good","")) in ["silk","porcelain"]:
		_fail("酒館沒有依目前貨艙顯示貨物線索")
		return false
	if not await _keyboard_accept("TavernSilk"):
		return false
	if free.get_meta("tavern_good","")!="silk":
		_fail("沒有切回生絲線索")
		return false
	var source := str(free.get_meta("tavern_source",""))
	var date := str(free.get_meta("tavern_quote_day",""))
	if not date.is_empty() and (source.is_empty() or date.length()!=10 or date[4]!="/" or date[7]!="/"):
		_fail("酒館商情日期與來源不完整")
		return false
	if not await _shot("01b-月港酒館"):
		return false
	print("YUEGANG_INDOOR_OK")
	if not await _read_berth_note(day,cash):
		return false
	var mark := _button("TavernMarkPort")
	if mark and mark.is_visible_in_tree() and not mark.disabled:
		if not await _do("TavernMarkPort"):
			return false
		if bool(free.get_meta("harbor_landing",true)) or free.get_meta("selected_port","") in ["","yuegang"]:
			_fail("標記線索港口應返回海圖並選定外港")
			return false
	if int(free.get_meta("cash_cents",0))!=cash or int(free.get_meta("day",-1))!=day or free.get_meta("destination","missing")!="":
		_fail("酒館線索或標港不應扣錢、耗時或替玩家出航")
		return false
	print("YUEGANG_LANDING_OK")
	return true

func _choose_offer_without_committing() -> bool:
	var day := int(free.get_meta("day",-1))
	var cash := int(free.get_meta("cash_cents",-1))
	var destination := str(free.get_meta("destination",""))
	_key(KEY_O)
	await _settle()
	if int(free.get_meta("offer_sheet_count",-1))!=2 or free.get_meta("offer_buyer_id","")!="coast2" or free.get_meta("offer_port","")!="tayouan" or free.get_meta("offer_good","")!="silk":
		_fail("固定種子起航應有兩張已知船單，先顯示大員生絲")
		return false
	if not await _do("OfferNext"):
		return false
	var dispatch := free.find_child("OfferDispatch",true,false)
	if free.get_meta("offer_buyer_id","")!="coast4" or free.get_meta("offer_port","")!="macau" or not (dispatch is Control) or not dispatch.is_visible_in_tree() or str(dispatch.get("text")).strip_edges() in ["","<null>"]:
		_fail("下一張船單應顯示澳門買家與帶話來源")
		return false
	if not await _do("OfferNext"):
		return false
	if free.get_meta("offer_buyer_id","")!="coast2" or free.get_meta("offer_port","")!="tayouan" or free.get_meta("offer_good","")!="silk":
		_fail("翻完兩張船單應回到大員生絲船單")
		return false
	if int(free.get_meta("day",-1))!=day or int(free.get_meta("cash_cents",-1))!=cash or free.get_meta("destination","")!=destination:
		_fail("單純翻閱船單不得耗時、扣銀或改航向")
		return false
	print("FREE_OFFER_PICK_OK")
	return true

func _fulfill_offer(good: String, destination: String, units: int, shot: String) -> bool:
	_key(KEY_O)
	await _settle()
	var card := free.find_child("OfferCard",true,false) as Label
	var payout := int(free.get_meta("offer_total_cents",0))
	if not card or not card.is_visible_in_tree() or not card.text.contains("渡月號") or not card.text.contains("1628/") or payout<=0:
		_fail("船單缺船名、日期或真實收購金")
		return false
	if free.get_meta("offer_good","")!=good or free.get_meta("offer_port","")!=destination:
		_fail("這張船單沒有預定貨物或交貨港")
		return false
	if not await _shot(shot+"-出發"):
		return false
	var cash := int(free.get_meta("cash_cents",0))
	var day := int(free.get_meta("day",0))
	if not await _do("OfferMarket"):
		return false
	var buying := int(free.get_meta("buy_preview_cents",0))
	if int(free.get_meta("trade_qty",0))!=units or int(free.get_meta("cash_cents",0))!=cash or buying<=0:
		_fail("查貨不能扣銀，並要帶出船單件數")
		return false
	if not await _do("BuyOne"):
		return false
	if int(free.get_meta("cash_cents",0))!=cash-buying or int(free.get_meta("cargo",0))!=units:
		_fail("以普通市場實際買足船單失敗")
		return false
	if not await _do("OffersTab") or not await _do("OfferPort"):
		return false
	if free.get_meta("destination","missing")!="" or free.get_meta("selected_port","")!=destination or int(free.get_meta("day",0))!=day:
		_fail("標港不應自動啟航或耗時")
		return false
	if not await _leave_landing() or not await _do("SailButton"):
		return false
	var guard := Time.get_ticks_msec()+25000
	var ambient := int(free.get_meta("ambient_crossings",0))
	while free.get_meta("port","")=="" and Time.get_ticks_msec()<guard:
		await process_frame
		ambient = _sample_ambient(ambient)
		if bool(free.get_meta("paused",false)) and free.get_meta("event_kind","")=="encounter":
			if not await _do("PauseButton"):
				return false
	if free.get_meta("port","")!=destination or not bool(free.get_meta("offer_can_deliver",false)):
		_fail("未在期限內與實際買家同港")
		return false
	if not await _do("OffersTab") or not await _shot(shot+"-交貨") or not await _keyboard_accept("OfferDeliver"):
		return false
	var result := str(free.get_meta("offer_result",""))
	if int(free.get_meta("cash_cents",0))!=cash-buying+payout or int(free.get_meta("cargo",0))!=0 or not result.contains("實收"):
		_fail("靠港交貨現銀和貨物沒有真正對轉")
		return false
	print("FREE_OFFER_HANDOVER ",destination," ",good," cost=",buying," paid=",payout)
	return true

func _inspect_extra_harbor(port: String, prefix: String, topic: String, topic_text: String, shot: String) -> bool:
	await _settle()
	if free.get_meta("port","")!=port or free.get_meta("harbor_port","")!=port or not bool(free.get_meta("harbor_landing",false)) or not bool(free.get_meta("harbor_art_ready",false)):
		_fail("真實抵達應開啟專屬港景：" + port)
		return false
	var path := "res://Art/Ports/" + port + "/harbor.webp"
	var found := false
	for node in free.find_children("*","TextureRect",true,false):
		var painting := node as TextureRect
		if painting and painting.is_visible_in_tree() and painting.texture and painting.texture.resource_path==path:
			found=true
			break
	if not found:
		_fail("停泊時必須渲染該港原創畫面：" + port)
		return false
	var cash := int(free.get_meta("cash_cents",-1))
	var day := int(free.get_meta("day",-1))
	if not await _shot(shot) or not await _do(prefix+"Supplies"):
		return false
	var replenish := _button("YuegangBuySupplies")
	if not replenish or not replenish.is_visible_in_tree():
		_fail("補給地標需要通到真正的補給欄：" + port)
		return false
	if not await _do(prefix+"Tavern"):
		return false
	# First-time Hoi An can prefer the actual ledger; select the quote tab before
	# asserting the original local-good label and using it through the real controls.
	if free.get_meta("tavern_topic","")!="quotes" and not await _do("TavernQuoteTab"):
		return false
	var paper := _button("TavernSilk")
	var painted_room := port=="nagasaki" or (port=="hoian" and ResourceLoader.exists("res://Art/Ports/hoian/tea-room-b.webp"))
	if not paper or not paper.is_visible_in_tree() or paper.text!=topic_text or bool(free.get_meta("indoor_tavern",false))!=painted_room:
		_fail("外港酒館的本地話題或場景不對：" + port)
		return false
	if not await _do("TavernSilk") or free.get_meta("tavern_good","")!=topic:
		_fail("酒館按鈕沒有翻閱當地貨物的已知消息：" + port)
		return false
	if painted_room:
		if not bool(free.get_meta("harbor_tavern_art_ready",false)) or free.get_meta("tavern_room_port","")!=port:
			_fail("茶屋應載入該港獨立室內：" + port)
			return false
		if port=="nagasaki" and free.get_meta("north_chart_phase","")!="clue":
			_fail("長崎茶屋應保留未得印記時的提示")
			return false
		if not await _shot(shot+"-茶屋") or not await _do("TavernBackToDock") or bool(free.get_meta("indoor_tavern",true)):
			_fail("離開茶屋應真實回到碼頭：" + port)
			return false
		print("FREE_NAGASAKI_TEA_HOUSE_READY" if port=="nagasaki" else "FREE_HOIAN_TEA_HOUSE_READY")
	if not await _do(prefix+"Market"):
		return false
	var buy := _button("BuyOne")
	if not buy or not buy.is_visible_in_tree():
		_fail("交易地標沒有打開真正的本地交易所：" + port)
		return false
	if int(free.get_meta("day",-1))!=day or int(free.get_meta("cash_cents",-1))!=cash or free.get_meta("destination","unexpected")!="":
		_fail("瀏覽港內各處不得花掉航程或現銀：" + port)
		return false
	if not await _leave_landing():
		return false
	print("FREE_EXTRA_PORT_ART_OK ",port)
	return true

func _sail_extra_harbor(port: String) -> bool:
	var day := int(free.get_meta("day",-1))
	if not await _do("SailButton"):
		return false
	if free.get_meta("port","missing")!="" or free.get_meta("destination","")!=port:
		_fail("沒有確實自碼頭啟航：" + port)
		return false
	var until := Time.get_ticks_msec()+30000
	while free.get_meta("port","")=="" and Time.get_ticks_msec()<until:
		await process_frame
		if bool(free.get_meta("paused",false)) and free.get_meta("event_kind","")=="encounter":
			if not await _do("PauseButton"):
				return false
	if free.get_meta("port","")!=port or free.get_meta("event_kind","")!="arrival" or int(free.get_meta("day",-1))<=day:
		_fail("未沿海圖上的實際航線抵港：" + port)
		return false
	return true

func _test_course_refill() -> bool:
	if not await _leave_landing() or not await _do("Port_nagasaki") or not await _do("SailButton"):
		return false
	if free.get_meta("port","missing")!="" or free.get_meta("destination","")!="nagasaki":
		_fail("補給驗收需要先實際航向長崎")
		return false
	var until := Time.get_ticks_msec()+25000
	while free.get_meta("port","")=="" and Time.get_ticks_msec()<until:
		await process_frame
		if bool(free.get_meta("paused",false)) and free.get_meta("event_kind","")=="encounter":
			if not await _do("PauseButton"):
				return false
	if free.get_meta("port","")!="nagasaki":
		_fail("補給驗收未抵達長崎")
		return false
	if not await _inspect_extra_harbor("nagasaki","Nagasaki","copper","談銅料","08-長崎"):
		return false
	if not await _do("Port_macau"):
		return false
	var need := int(free.get_meta("course_refill_days",0))
	var before := int(free.get_meta("supplies",-1))
	var cash := int(free.get_meta("cash_cents",-1))
	var day := int(free.get_meta("day",-1))
	if need<=0:
		_fail("長崎去澳門應顯示補給缺口")
		return false
	if not await _do("SupplyForCourse"):
		return false
	if int(free.get_meta("supplies",-1))!=before+need or int(free.get_meta("cash_cents",-1))!=cash-need*6 or int(free.get_meta("day",-1))!=day or free.get_meta("port","")!="nagasaki" or free.get_meta("destination","missing")!="":
		_fail("一鍵補足應精確加補給、按日扣銀，但不出港或耗時")
		return false
	print("FREE_SUPPLY_PLAN_OK")
	if not await _sail_extra_harbor("macau") or not await _leave_landing() or not await _do("Port_hoian"):
		return false
	if int(free.get_meta("course_refill_days",0))>0 and not await _do("SupplyForCourse"):
		return false
	if not await _sail_extra_harbor("hoian"):
		return false
	if not await _inspect_extra_harbor("hoian","HoiAn","agarwood","談沉香","09-會安"):
		return false
	if not await _test_river_ledger():
		return false
	return true

func _test_river_ledger() -> bool:
	if not await _do("YuegangEnterHarbor") or not await _do("HoiAnTavern"):
		return false
	var cash := int(free.get_meta("cash_cents",-1))
	var day := int(free.get_meta("day",-1))
	if free.get_meta("river_ledger_phase","")!="pitch" or not await _shot("09b-會安兩張真帳") or not await _do("RiverNear"):
		_fail("會安茶肆需要兩條真路，選定後不自動買貨")
		return false
	if free.get_meta("river_ledger_phase","")!="active" or int(free.get_meta("day",-1))!=day or int(free.get_meta("cash_cents",-1))!=cash:
		_fail("選約不能改日期或銀")
		return false
	if not await _do("MarketTab") or not await _choose("GoodSelector",2):
		return false
	if free.get_meta("trade_good","")!="sugar" and not _button("GoodSelector").text.contains("蔗糖"):
		_fail("選定近路後應實際買蔗糖")
		return false
	if not await _do("QtyMin") or not await _do("QtyPlus") or not await _do("QtyPlus") or not await _do("BuyOne"):
		return false
	if int(free.get_meta("cargo",-1))!=3 or not await _leave_landing() or not await _do("Port_macau"):
		return false
	if int(free.get_meta("course_refill_days",0))>0 and not await _do("SupplyForCourse"):
		return false
	if not await _sail_extra_harbor("macau") or not await _do("MarketTab") or not await _do("SellMax"):
		return false
	var before := int(free.get_meta("cash_cents",-1))
	var sale := int(free.get_meta("sell_preview_cents",-1))
	if sale<=0 or not await _do("SellOne") or not await _do("JournalTab"):
		return false
	if int(free.get_meta("cash_cents",-1))!=before+sale or int(free.get_meta("cargo",-1))!=0 or free.get_meta("river_ledger_phase","")!="finished":
		_fail("真帳只能由正確港口的真交易結束，不能憑空加銀")
		return false
	if not await _shot("09c-澳門真帳實收"):
		return false
	print("FREE_RIVER_LEDGER_REAL_SETTLEMENT_OK")
	if not await _test_macau_depot():
		return false
	return true

func _test_macau_depot() -> bool:
	if not await _do("MarketTab") or not await _choose("GoodSelector",0):
		return false
	if int(free.get_meta("trade_qty",0))!=1 and not await _do("QtyMin"):
		return false
	if not await _do("BuyOne"):
		return false
	var money := int(free.get_meta("cash_cents",0))
	var day := int(free.get_meta("day",-1))
	_key(KEY_H)
	await _settle()
	if not bool(free.get_meta("macau_depot_open",false)) or not bool(free.get_meta("macau_depot_art_ready",false)) or int(free.get_meta("cargo",0))!=1 or int(free.get_meta("cash_cents",0))!=money:
		_fail("真的靠了澳門才能進水彩寄棧；看貨不等於寄放")
		return false
	if not await _do("MacauDepotPlace") or int(free.get_meta("macau_depot_used",0))!=1 or int(free.get_meta("cargo",-1))!=0 or int(free.get_meta("cash_cents",0))!=money-12 or int(free.get_meta("day",-1))!=day:
		_fail("寄放要真的空出一艙，只扣 0.12 銀，不能偷換成賣出")
		return false
	if not await _shot("21-澳門藍花寄棧") or not await _do("MacauDepotTake"):
		return false
	if int(free.get_meta("macau_depot_used",-1))!=0 or int(free.get_meta("cargo",0))!=1 or int(free.get_meta("cash_cents",0))!=money-12 or int(free.get_meta("day",-1))!=day:
		_fail("取回原貨不該再扣銀、前進日期或改變靠港")
		return false
	print("FREE_MACAU_REAL_CARGO_STORED_AND_TAKEN_OK")
	return await _do("MacauBack") and await _do("MarketTab") and await _do("SellOne")

func _verify_workshop_after_river() -> bool:
	if not await _do("HarborTab") or not await _do("Port_yuegang"):
		return false
	if int(free.get_meta("course_refill_days",0))>0 and not await _do("SupplyForCourse"):
		return false
	if not await _sail_extra_harbor("yuegang") or not await _do("YuegangWorkshop"):
		return false
	var cash := int(free.get_meta("cash_cents",-1))
	var day := int(free.get_meta("day",-1))
	var food := int(free.get_meta("supplies",-1))
	var hold := int(free.get_meta("capacity",-1))
	if not bool(free.get_meta("workshop_open",false)) or not bool(free.get_meta("workshop_art_ready",false)) or not bool(free.get_meta("workshop_can_install",false)):
		_fail("真帳完成後，回月港造船棚應看得到專屬原畫與實際改裝")
		return false
	if not await _do("RigWide") or not await _shot("17-月港真造船棚"):
		return false
	if int(free.get_meta("cash_cents",-1))!=cash or int(free.get_meta("day",-1))!=day:
		_fail("試看船裝規格不應先扣銀或改期")
		return false
	if not await _do("RigCommit") or free.get_meta("workshop_rig","")!="wide":
		return false
	if int(free.get_meta("cash_cents",0))!=cash-3000 or int(free.get_meta("day",0))!=day or int(free.get_meta("supplies",0))!=food or int(free.get_meta("capacity",0))!=hold+12:
		_fail("應只扣 30 銀真裝 12 艙，不改港、日期或船糧")
		return false
	if not await _shot("18-寬艙真正完成") or not await _do("WorkshopBack"):
		return false
	print("FREE_RIG_REFIT_ACTUAL_PAID_CONTROL_OK")
	return true

func _test_optional_survey() -> bool:
	if not await _click(current_scene.get_node_or_null("%Orders/Action0") as Button):
		return false
	free=current_scene.get_node_or_null("FreeView") as Control
	if not free or free.get_meta("port","")!="yuegang":
		_fail("觀測驗收應從正常新局開船")
		return false
	if not await _leave_landing() or not await _do("Port_tayouan") or not await _do("SailButton"):
		return false
	if not await _do("SurveyWatch"):
		return false
	var until := Time.get_ticks_msec()+12000
	while free.get_meta("survey_available","")!="white-reef" and Time.get_ticks_msec()<until:
		await process_frame
		if bool(free.get_meta("paused",false)) and free.get_meta("survey_available","")=="":
			if not await _do("PauseButton"):
				return false
	if free.get_meta("survey_available","")!="white-reef" or not bool(free.get_meta("paused",false)):
		_fail("主動瞭望未在真航線看見岸影後停下")
		return false
	var day := int(free.get_meta("day",-1))
	var supplies := int(free.get_meta("supplies",-1))
	var money := int(free.get_meta("cash_cents",-1))
	var position := _location()
	if not await _do("SurveyWatch"):
		return false
	if int(free.get_meta("survey_count",0))!=1 or not bool(free.get_meta("survey_art_ready",false)):
		_fail("停看沒有載入真水彩與海圖新印記")
		return false
	if int(free.get_meta("day",-1))!=day+1 or int(free.get_meta("supplies",-1))!=supplies-1 or int(free.get_meta("cash_cents",-1))!=money:
		_fail("停看只應用一天船糧及一天時間")
		return false
	if _location()!=position or free.get_meta("destination","")!="tayouan":
		_fail("觀測那天本船應停在原處，航向不變")
		return false
	if not await _shot("10-白潮礁水彩") or not await _do("SurveyBack") or not await _do("PauseButton"):
		return false
	until=Time.get_ticks_msec()+12000
	while free.get_meta("port","")=="" and Time.get_ticks_msec()<until:
		await process_frame
		# Arrival may happen during this frame and intentionally disables Resume.
		if free.get_meta("port","")!="" or not bool(free.get_meta("paused",false)):
			continue
		if not await _do("PauseButton"):
			return false
	if free.get_meta("port","")!="tayouan" or int(free.get_meta("survey_count",0))!=1:
		_fail("海圖新印記應保留到大員，不得強制重複")
		return false
	print("FREE_SURVEY_REAL_HOLD_AND_ARRIVAL_OK")
	var berth_day:=int(free.get_meta("day",0))
	_key(KEY_L)
	await _settle()
	if not await _do("SurveyMemo_white-reef") or not bool(free.get_meta("survey_read_only",false)):
		_fail("靠泊後應可從航簿免費重看白潮礁")
		return false
	if int(free.get_meta("day",0))!=berth_day or int(free.get_meta("survey_count",0))!=1:
		_fail("重看航簿不應再耗一天或貼第二個印記")
		return false
	if not await _do("SurveyBack"):
		return false
	print("FREE_SURVEY_MEMO_FREE_LOOK_OK")
	return await _do("ReturnTitle")

func _test_origin_and_archive() -> bool:
	var choice:=current_scene.find_child("FreeOriginChoice",true,false) as Button
	if not choice:
		_fail("標題缺三種可略過的出身")
		return false
	for i in 5:
		if root.gui_get_focus_owner()==choice:
			break
		_key(KEY_TAB)
		await process_frame
	if root.gui_get_focus_owner()!=choice:
		_fail("出身選擇不能只靠滑鼠")
		return false
	_key(KEY_ENTER)
	await _settle()
	if current_scene.get_meta("opening_origin","")!="sail-loft":
		_fail("鍵盤選擇第一次應切到帆房")
		return false
	_key(KEY_ENTER)
	await _settle()
	if current_scene.get_meta("opening_origin","")!="warehouse":
		_fail("出身沒有套用到標題的起手預覽")
		return false
	if not await _click(current_scene.get_node_or_null("%Orders/Action0") as Button):
		return false
	free=current_scene.get_node_or_null("FreeView") as Control
	if not free or current_scene.get_meta("free_origin","")!="warehouse" or int(free.get_meta("cash_cents",0))!=19600 or int(free.get_meta("supplies",0))!=60:
		_fail("貨棧出身須真實帶入起手資源")
		return false
	_key(KEY_O)
	await _settle()
	for i in 48:
		var archive:=_button("OfferArchive")
		if archive and archive.is_visible_in_tree():
			break
		if not await _do("HarborTab") or not await _do("WaitDay"):
			return false
		_key(KEY_O)
		await _settle()
	var before:=int(free.get_meta("day",0))
	if not await _do("OfferArchive") or not bool(free.get_meta("offer_archive_open",false)):
		_fail("實際過期船單應有可翻閱的舊頁")
		return false
	var card:=free.find_child("OfferCard",true,false) as Label
	if not card or not card.text.contains("已逾期"):
		_fail("舊頁必須看得到過期日期狀態")
		return false
	if not await _do("OfferArchive") or bool(free.get_meta("offer_archive_open",true)) or int(free.get_meta("day",0))!=before:
		_fail("回現行船單不應消耗時間")
		return false
	print("FREE_ORIGIN_AND_PAPER_ARCHIVE_OK")
	return await _do("ReturnTitle")

func _test_deck_lens() -> bool:
	if not await _click(current_scene.get_node_or_null("%Orders/Action0") as Button):
		return false
	free=current_scene.get_node_or_null("FreeView") as Control
	if not free or not await _leave_landing() or not await _do("Port_tayouan") or not await _do("SailButton"):
		return false
	if not await _do("PauseButton"):
		return false
	var date:=int(free.get_meta("day",0))
	var located:=_location()
	if not await _do("DeckSwitch") or not bool(free.get_meta("deck_active",false)) or not bool(free.get_meta("deck_art_ready",false)):
		_fail("航行中開甲板應看得到實際裝入的水彩船艏")
		return false
	if _location()!=located or int(free.get_meta("day",0))!=date:
		_fail("暫停時換視角不應改航路或耗時")
		return false
	if not await _shot("11-前甲板水彩"):
		return false
	var destination := str(free.get_meta("destination",""))
	var food := int(free.get_meta("supplies",0))
	var cash := int(free.get_meta("cash_cents",0))
	_key(KEY_G)
	await _settle()
	if not bool(free.get_meta("helm_open",false)) or not await _do("HelmPort0"):
		_fail("甲板應能打開舵圖並靠真實糧日選替代線")
		return false
	var proposed := str(free.get_meta("helm_preview",""))
	if proposed.is_empty() or proposed==destination or free.get_meta("destination","")!=destination or _location()!=located or int(free.get_meta("day",0))!=date or int(free.get_meta("supplies",0))!=food:
		_fail("甲板上試算不得偷偷改航、移船、扣糧")
		return false
	if not await _shot("12-甲板舵圖") or not await _do("HelmCommit"):
		return false
	if free.get_meta("destination","")!=proposed or free.get_meta("event_kind","")!="turn" or int(free.get_meta("cash_cents",0))!=cash or not bool(free.get_meta("deck_active",false)):
		_fail("明確確認之後應還在甲板上，而且真的改變航向")
		return false
	print("FREE_DECK_HELM_REAL_COURSE_OK")
	_key(KEY_K)
	await _settle()
	if bool(free.get_meta("deck_active",true)) or not _button("Port_tayouan").is_visible_in_tree():
		_fail("K 應回到可點的航線圖")
		return false
	print("FREE_DECK_LENS_ACTUAL_INPUT_OK")
	return await _do("ReturnTitle")

func _desk_button(id: String) -> bool:
	var button := _button(id)
	if button and not button.is_visible_in_tree() and id in ["CourierAskRoute","CourierAccept","CourierDecline","CourierDeliver","CourierRelay","RecruitLin"]:
		if not await _click(_button("TavernPeopleTab")):
			return false
	var scroll := free.find_child("ShipDeskScroll",true,false) as ScrollContainer
	if not button or not scroll or not button.is_visible_in_tree():
		_fail("船務欄缺可用操作：" + id)
		return false
	scroll.ensure_control_visible(button)
	await _settle()
	return await _click(button)

func _try_fog_deck() -> bool:
	if not await _click(current_scene.get_node_or_null("%Orders/Action0") as Button):
		return false
	free=current_scene.get_node_or_null("FreeView") as Control
	if not free or not await _do("YuegangTavern") or not await _desk_button("CourierAskRoute") or not await _desk_button("CourierAccept"):
		return false
	if not await _leave_landing() or not await _do("Port_tayouan") or not await _sail_extra_harbor("tayouan"):
		return false
	if not await _do("TayouanTavern") or not await _desk_button("CourierDeliver"):
		return false
	var after_delivery_day := int(free.get_meta("day",-1))
	_key(KEY_C)
	await _settle()
	if not await _do("CaptainMarket1") or bool(free.get_meta("crew_lin_aboard",true)) or int(free.get_meta("day",-1))!=after_delivery_day or free.get_meta("tavern_topic","")!="people":
		_fail("船長室去找林淺只開門，沒有替玩家招募或等潮")
		return false
	print("FREE_CAPTAIN_CAN_FIND_LIN_WITHOUT_AUTO_RECRUIT_OK")
	if not await _desk_button("RecruitLin"):
		return false
	if not await _do("MarketTab") or not await _choose("GoodSelector",3):
		return false
	if int(free.get_meta("trade_qty",0))!=1 or not await _do("QtyPlus") or not await _do("BuyOne"):
		_fail("要先真的裝兩件新貨，霧潮才有實際損失")
		return false
	if not await _do("JournalTab") or not await _desk_button("PrepareTideWatch"):
		return false
	if not await _leave_landing() or not await _do("Port_nagasaki") or not await _do("SailButton"):
		return false
	var cutoff := Time.get_ticks_msec()+23000
	while free.get_meta("port","")=="" and free.get_meta("tide_phase","")!="pending" and Time.get_ticks_msec()<cutoff:
		await process_frame
		if bool(free.get_meta("paused",false)) and free.get_meta("event_kind","")=="encounter":
			if not await _do("PauseButton"):
				return false
	if free.get_meta("tide_phase","")!="pending" or not bool(free.get_meta("tide_art_ready",false)):
		_fail("有帶貨、有準備，北上途中應等候霧潮選擇")
		return false
	var now := int(free.get_meta("day",-1))
	var money := int(free.get_meta("cash_cents",-1))
	var food := int(free.get_meta("supplies",-1))
	var goods := int(free.get_meta("cargo",-1))
	var pos := _location()
	if not await _do("TideDeckView") or not bool(free.get_meta("deck_fog_visible",false)):
		_fail("霧真正出現時，切到甲板得渲染海霧而非晴天")
		return false
	var fog := free.find_child("DeckPainting",true,false) as TextureRect
	if not fog or not fog.texture or fog.texture.resource_path!="res://Art/Ui/sailing-deck-fog-b.webp":
		_fail("甲板沒顯示同一艘船的水彩霧景")
		return false
	var card := free.find_child("FogTideWatercolor",true,false) as TextureRect
	if not card or card.is_visible_in_tree():
		_fail("已換全幅畫時不應又在選單放相似縮圖")
		return false
	if free.get_meta("tide_phase","")!="pending" or _location()!=pos or int(free.get_meta("day",-1))!=now or int(free.get_meta("supplies",-1))!=food or int(free.get_meta("cash_cents",-1))!=money:
		_fail("看霧只可改畫面，不可偷做選擇、移船、扣糧")
		return false
	if not await _shot("13-水彩海霧與實際選擇"):
		return false
	_key(KEY_1)
	await _settle()
	if free.get_meta("tide_phase","")!="direct" or free.get_meta("destination","")!="nagasaki" or int(free.get_meta("cargo",-1))!=goods-1 or int(free.get_meta("day",-1))!=now or not bool(free.get_meta("deck_fog_visible",false)):
		_fail("照航需實損一件貨，不可立刻放晴、改航或加日")
		return false
	print("FREE_EARLY_LIN_AND_FOG_DECK_OK")
	return await _do("ReturnTitle")

func _try_full_sail() -> bool:
	if not await _click(current_scene.get_node_or_null("%Orders/Action0") as Button):
		return false
	free=current_scene.get_node_or_null("FreeView") as Control
	if not free or not await _leave_landing() or not await _do("Port_manila") or not await _do("SailButton"):
		return false
	_key(KEY_K)
	await _settle()
	if not bool(free.get_meta("full_sail_ready",false)) or not await _shot("14-順風可借風"):
		_fail("順風的真實航段應在甲板能借風")
		return false
	var date := int(free.get_meta("day",-1))
	var food := int(free.get_meta("supplies",-1))
	var pos := _location()
	_key(KEY_U)
	await _settle()
	if int(free.get_meta("day",-1))!=date+1 or int(free.get_meta("supplies",-1))!=food-3 or _location()==pos or free.get_meta("destination","")!="manila" or bool(free.get_meta("full_sail_ready",true)):
		_fail("借風要有真實位移、日曆與糧帳，只能用一回")
		return false
	if not await _shot("15-順風真實前進"):
		return false
	print("FREE_TAILWIND_REAL_VOYAGE_WITH_EXTRA_RATIONS_OK")
	return await _do("ReturnTitle")

func _try_captain_brief() -> bool:
	if not await _click(current_scene.get_node_or_null("%Orders/Action0") as Button):
		return false
	free=current_scene.get_node_or_null("FreeView") as Control
	if not free:
		return false
	var date := int(free.get_meta("day",-1))
	var silver := int(free.get_meta("cash_cents",-1))
	var supplies := int(free.get_meta("supplies",-1))
	_key(KEY_C)
	await _settle()
	if not bool(free.get_meta("captain_cabin_open",false)) or not bool(free.get_meta("captain_art_ready",false)) or int(free.get_meta("captain_brief_count",0))<1:
		_fail("新局船長室應印出原創紀行舟和一條有根據的路")
		return false
	if not await _shot("16-船長室與真下一步"):
		return false
	var port := str(_button("CaptainMark0").get_meta("captain_target",""))
	_key(KEY_TAB)
	await _settle()
	if port.is_empty() or root.gui_get_focus_owner()!=_button("CaptainMark0"):
		_fail("用 Tab 可從關閉移到第一個可用地圖標記")
		return false
	_key(KEY_ENTER)
	await _settle()
	if bool(free.get_meta("captain_cabin_open",true)) or free.get_meta("selected_port","")!=port or free.get_meta("port","")!="yuegang" or free.get_meta("destination","missing")!="" or int(free.get_meta("day",0))!=date or int(free.get_meta("supplies",0))!=supplies or int(free.get_meta("cash_cents",0))!=silver:
		_fail("在船長室讀報、標記，只應指路，不扣錢或真的出港")
		return false
	print("FREE_CAPTAIN_BRIEF_REAL_KEYBOARD_AND_MARK_OK")
	return await _do("ReturnTitle")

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
	if not await _yuegang_landing():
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
	if not await _do("MarketTab") or not await _blocked_quantity() or not await _do("BuyMax"):
		return
	if int(free.get_meta("trade_qty",-1))!=int(free.get_meta("buy_max",0)) or int(free.get_meta("cash_cents",-1))!=start_cash:
		_fail("買上限應只填件數，不應當場扣款")
		return
	if not await _do("QtyMin") or not await _do("QtyPlus") or not await _do("QtyPlus"):
		return
	var silk_buy := int(free.get_meta("buy_preview_cents",-1))
	if int(free.get_meta("trade_qty",-1))!=3 or silk_buy<=0:
		_fail("三件貨應顯示整單預估")
		return
	if not await _do("BuyOne"):
		return
	if int(free.get_meta("cargo",-1))!=3 or int(free.get_meta("cash_cents",-1))!=start_cash-silk_buy:
		_fail("一次買三件的成交不符預估")
		return
	if not await _choose("GoodSelector",1) or not await _do("QtyMin"):
		return
	var other_buy := int(free.get_meta("buy_preview_cents",-1))
	if other_buy<=0:
		_fail("第二種貨沒有一件報價")
		return
	_key(KEY_B)
	await _settle()
	if int(free.get_meta("cargo",-1))!=4 or int(free.get_meta("cash_cents",-1))!=start_cash-silk_buy-other_buy:
		_fail("鍵盤 B 未買入第二種貨")
		return
	print("FREE_BATCH_BUY 3+1 cents=",silk_buy,"+",other_buy)
	if not await _shot("01-月港"):
		return
	if not bool(free.get_meta("harbor_market_art_ready",false)) or not await _do("MarketBackToDock") or bool(free.get_meta("harbor_market_art_ready",true)):
		_fail("買完要先從真正的月港交易所回到碼頭，才能進酒館")
		return
	if not await _yuegang_tavern() or not await _leave_landing() or not await _do("Port_manila") or not await _do("SailButton"):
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
	if not await _do("ReportsTab"):
		return
	if free.get_meta("report_focus","")!="manila" or int(free.get_meta("report_focus_eta",-1))<=0:
		_fail("目前航向馬尼拉，即使沒有新報價也應保留列")
		return
	if not await _choose("ReportGoodSelector",1,true):
		return
	if free.get_meta("report_good","")!="porcelain" or free.get_meta("report_focus","")!="manila":
		_fail("海上選瓷器後仍應保留馬尼拉")
		return
	var report := free.find_child("ReportCards",true,false) as Label
	if not report or not report.text.contains("馬尼拉"):
		_fail("主要航向沒有出現在玩家可見的報價列")
		return
	if bool(free.get_meta("report_focus_known",false)):
		if not report.text.contains("1628/") or int(free.get_meta("report_focus_age_at_arrival",-1))<int(free.get_meta("report_focus_eta",0)):
			_fail("已知報價缺日期或到港報齡")
			return
	elif not report.text.contains("未知：尚無"):
		_fail("沒有送達報價時必須明說未知")
		return
	if not await _choose("ReportGoodSelector",0):
		return
	if free.get_meta("report_good","")!="silk":
		_fail("海上不能切回生絲")
		return
	print("FREE_MIXED_INTEL silk+porcelain focus=",free.get_meta("report_focus",""))
	if not await _shot("02b-海上換貨"):
		return
	if not await _do("HarborTab"):
		return
	if not await _leave_landing() or not await _do("SailButton"):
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
	var ambient := int(free.get_meta("ambient_crossings",0))
	while free.get_meta("port","")=="" and Time.get_ticks_msec()<guard:
		await process_frame
		ambient = _sample_ambient(ambient)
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
	if not await _tayouan_landing():
		return
	if not await _do("MarketTab"):
		return
	if not await _choose("GoodSelector",0):
		return
	var pre_sale := int(free.get_meta("cash_cents",-1))
	if not await _do("SellMax"):
		return
	var sell_preview := int(free.get_meta("sell_preview_cents",-1))
	if int(free.get_meta("trade_qty",-1))!=3 or int(free.get_meta("cash_cents",-1))!=pre_sale or sell_preview<=0:
		_fail("全賣量只應填好三件、等確認並預覽總額")
		return
	if not await _keyboard_accept("SellOne"):
		return
	if int(free.get_meta("cargo",-1))!=1 or int(free.get_meta("cash_cents",-1))!=pre_sale+sell_preview:
		_fail("鍵盤一次賣三件未對上總價")
		return
	if not await _choose("GoodSelector",1) or not await _do("SellMax"):
		return
	var last_sale := int(free.get_meta("sell_preview_cents",-1))
	_key(KEY_S)
	await _settle()
	if last_sale<=0 or int(free.get_meta("cargo",-1))!=0 or int(free.get_meta("cash_cents",-1))!=pre_sale+sell_preview+last_sale:
		_fail("鍵盤 S 沒有賣出最後一件")
		return
	print("FREE_BATCH_SELL 3+1 cents=",sell_preview,"+",last_sale)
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
	var recovery := current_scene.get_node_or_null("FreeBerthBackup") as Button
	if not recovery:
		recovery=current_scene.get_node_or_null("%Orders/Action2") as Button
	if not await _click(recovery):
		return
	free=current_scene.get_node_or_null("FreeView") as Control
	if not free or not bool(current_scene.get_meta("free_resumed",false)) or free.get_meta("port","")!="tayouan" or int(free.get_meta("day",0))!=arrival_day or int(free.get_meta("cargo",0))!=4 or int(free.get_meta("cash_cents",-1))!=pre_sale:
		_fail("靠港備份應從剛到大員、尚未賣貨的時點讀回，不應被港內交易覆蓋")
		return
	print("FREE_TRUE_BERTH_BACKUP_KEEPS_ARRIVAL_CARGO_OK")
	if not await _do("ReturnTitle"):
		return
	# The first play above freely ignored the buyer. The second chooses to pursue both whole lots.
	if not await _click(current_scene.get_node_or_null("%Orders/Action0") as Button):
		return
	free=current_scene.get_node_or_null("FreeView") as Control
	if not free or not await _do("SpeedButton") or not await _do("SpeedButton"):
		return
	if not await _choose_offer_without_committing():
		return
	if not await _fulfill_offer("silk","tayouan",4,"05-生絲船單"):
		return
	if not await _fulfill_offer("sugar","manila",5,"06-蔗糖船單"):
		return
	if bool(free.get_meta("harbor_landing",false)):
		_fail("馬尼拉仍先落在海圖，不能誤標成已有完整港景")
		return
	var manila_day := int(free.get_meta("day",0))
	var manila_cash := int(free.get_meta("cash_cents",0))
	_key(KEY_H)
	await _settle()
	if not bool(free.get_meta("manila_room_open",false)) or not bool(free.get_meta("manila_art_ready",false)):
		_fail("馬尼拉真到港按 H 未能進原畫收貨所")
		return
	if int(free.get_meta("day",0))!=manila_day or int(free.get_meta("cash_cents",0))!=manila_cash or free.get_meta("manila_dispatch","")!="":
		_fail("看馬尼拉出港簿不應推時間、扣銀或自動接信")
		return
	if int(free.get_meta("manila_leads",-1))==0 and not bool(free.get_meta("manila_local_visible",false)):
		_fail("沒有快信時，應該直接看到本港收貨簿")
		return
	if not await _do("ManilaBookTab") or not bool(free.get_meta("manila_local_visible",false)) or not bool(free.get_meta("manila_local_has_offer",false)):
		_fail("羅莎收貨簿須顯示剛在本港實際交付的蔗糖船單")
		return
	if not await _do("ManilaLocalTrade"):
		return
	if bool(free.get_meta("manila_room_open",true)) or int(free.get_meta("day",-1))!=manila_day or int(free.get_meta("cash_cents",-1))!=manila_cash or free.get_meta("port","")!="manila":
		_fail("從羅莎的帳簿去交易所只是本港導航，不得成交或開船")
		return
	_key(KEY_H)
	await _settle()
	if not bool(free.get_meta("manila_room_open",false)):
		_fail("由交易所可再回到同一天的收貨簿")
		return
	print("FREE_MANILA_LOCAL_BOOK_GROUNDED_NO_ACTION_OK")
	if not await _shot("19-馬尼拉河口收貨所") or not await _do("ManilaBack"):
		return
	if bool(free.get_meta("manila_room_open",true)) or free.get_meta("port","")!="manila":
		_fail("收貨所能返回海圖而不離港")
		return
	print("FREE_MANILA_REAL_ARRIVAL_ROOM_NO_CHARGE_OK")
	if not await _do("HarborTab") or not await _do("Port_yuegang") or not await _do("SailButton"):
		return
	if free.get_meta("port","missing")!="" or free.get_meta("destination","")!="yuegang" or bool(free.get_meta("harbor_landing",false)):
		_fail("離開馬尼拉後應先在海上往月港航行")
		return
	var return_deadline := Time.get_ticks_msec()+25000
	ambient = int(free.get_meta("ambient_crossings",0))
	while free.get_meta("port","")=="" and Time.get_ticks_msec()<return_deadline:
		await process_frame
		ambient = _sample_ambient(ambient)
		if bool(free.get_meta("paused",false)) and free.get_meta("event_kind","")=="encounter":
			if not await _do("PauseButton"):
				return
	await _settle()
	if free.get_meta("port","")!="yuegang" or free.get_meta("destination","missing")!="" or free.get_meta("event_kind","")!="arrival" or not bool(free.get_meta("harbor_landing",false)) or not bool(free.get_meta("harbor_art_ready",false)):
		_fail("實際抵達並停泊月港時，水彩港景應自動重開")
		return
	if not await _shot("07-回到月港"):
		return
	print("YUEGANG_ARRIVAL_OK")
	if not await _test_course_refill():
		return
	if not await _test_hall():
		return
	if not await _verify_workshop_after_river():
		return
	if not await _do("ReturnTitle") or current_scene.get_meta("stage_id","")!="title":
		_fail("完成兩張船單後應仍可回標題")
		return
	if not ambient_unpaused:
		_fail("實際航行時未觀測到一個不暫停的無決策交會")
		return
	print("FREE_AMBIENT_CONTINUES_OK")
	if not await _test_optional_survey():
		return
	if not await _test_origin_and_archive():
		return
	if not await _test_deck_lens():
		return
	if not await _try_fog_deck():
		return
	if not await _try_full_sail():
		return
	if not await _try_captain_brief():
		return
	print("FREE_WALKTHROUGH_OK")
	quit(0)
