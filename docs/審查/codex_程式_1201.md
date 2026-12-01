# 程式審查

唯讀檢查了 `Voyage.Core`、`Voyage.Sim`、`Voyage.Godot`。用既有 Release 執行檔跑了模擬，100 局 × 4 年通過內建門檻，10 局 × 2 年的最強與最弱勢力資產中位數相差約 17.6 倍，超過內建的 8 倍門檻。Godot 操作依原始碼追查，未重跑會覆蓋正式存檔的 `--human`。

## 高嚴重度

1. **真人操作測試會覆蓋玩家的正式存檔。** 有 `save1.json` 時執行 `play.bat --human`，測試會開新局，出港後送出 F5，將測試航程寫進唯一的正式存檔槽。舊進度會被取代。讓測試模式從啟動起使用獨立存檔路徑，F5 和 F9 都用該路徑。 [HumanTest.cs 第 67 行](D:/Game/src/Voyage.Godot/HumanTest.cs:67) · [HumanTest.cs 第 90 行](D:/Game/src/Voyage.Godot/HumanTest.cs:90) · [Main.cs 第 43 行](D:/Game/src/Voyage.Godot/Main.cs:43) · [Main.cs 第 67 行](D:/Game/src/Voyage.Godot/Main.cs:67)

2. **港口或貨物改順序後，舊存檔會把資料套到錯誤的對象。** 存檔後只要交換 `ports.json` 或 `goods.json` 的兩筆資料再讀檔，停泊港、庫存、貨艙和商情仍按舊索引解讀。長度相同時會無聲地載錯，維度對不上時則可能在開港口畫面或推進時間時拋出例外。存檔記錄資料版本與穩定 ID，完成映射和維度驗證後才替換目前的世界。 [Data.cs 第 37 行](D:/Game/src/Voyage.Core/Data.cs:37) · [World.cs 第 538 行](D:/Game/src/Voyage.Core/World.cs:538) · [Main.cs 第 58 行](D:/Game/src/Voyage.Godot/Main.cs:58) · [Main.cs 第 75 行](D:/Game/src/Voyage.Godot/Main.cs:75)

3. **單獨部署遊戲會在讀取資料時中斷啟動。** 把 Godot 專案或匯出成品移到另一個資料夾，若程式往上兩層所找的 `data` 不存在，`_Ready()` 會在標題畫面出現前讀檔失敗。把遊戲資料納入匯出包並從 `res://` 讀取，存檔則改走 `user://`。 [Main.cs 第 23 行](D:/Game/src/Voyage.Godot/Main.cs:23) · [Main.cs 第 43 行](D:/Game/src/Voyage.Godot/Main.cs:43) · [Data.cs 第 28 行](D:/Game/src/Voyage.Core/Data.cs:28)

4. **離港保護可以反覆刷新，讓玩家靠港邊短航程刷分紅。** 在泉州有 25% 市占、只用一艘剩 10 名水手的沙船時，反覆點近岸海面再回港，讓每趟在離港保護耗盡前結束。每月分紅 375，維護 220，補足 30 天消耗約 96，市占維持時每月淨增約 59，整段航程都受保護。讓重離同一港共用保護冷卻，短時間折返不重置保護。 [World.cs 第 136 行](D:/Game/src/Voyage.Core/World.cs:136) · [World.cs 第 272 行](D:/Game/src/Voyage.Core/World.cs:272) · [World.cs 第 301 行](D:/Game/src/Voyage.Core/World.cs:301) · [World.cs 第 361 行](D:/Game/src/Voyage.Core/World.cs:361) · [Ai.cs 第 195 行](D:/Game/src/Voyage.Core/Ai.cs:195) · [ships.json 第 2 行](D:/Game/data/ships.json:2)

5. **玩家旗艦戰敗後，世界可以留下零艘船卻仍有水手和貨物的船隊。** 玩家帶僚艦出戰，旗艦沉沒或被奪、僚艦倖存時，戰鬥先寫回僚艦、水手及保住的貨，結束分支接著只清掉船。此時貨艙容量為零，資產計算仍會把殘貨算進去。若敗北規則要求整隊清空，在同一步結算船、水手、貨物及其成本，戰果摘要先記下實際倖存和損失。 [Battle.cs 第 189 行](D:/Game/src/Voyage.Core/Battle.cs:189) · [Ai.cs 第 233 行](D:/Game/src/Voyage.Core/Ai.cs:233) · [Ai.cs 第 264 行](D:/Game/src/Voyage.Core/Ai.cs:264) · [World.cs 第 125 行](D:/Game/src/Voyage.Core/World.cs:125)

## 中嚴重度

6. **缺員船隊進海戰會憑空增加水手。** 一艘船打到剩 1 人，回港買第二艘但不招募，再打一次無傷脫離的海戰。各船按比例分到的人數都不足 1，開戰時卻各補到 1，結算後船隊變成 2 人。用總和等於原始人數的整數分配，並讓零人船依缺員規則行動。 [World.cs 第 311 行](D:/Game/src/Voyage.Core/World.cs:311) · [Battle.cs 第 43 行](D:/Game/src/Voyage.Core/Battle.cs:43) · [Battle.cs 第 189 行](D:/Game/src/Voyage.Core/Battle.cs:189)

7. **海戰按品項取整，會把混裝的貨成批算沒。** 兩艘同艙量的船各品項只載 1 件，損失其中一艘時，每個品項都會從 1 乘以 0.5 再向下取整。即使總共載了 20 件、還有一半艙量，最後仍保住 0 件。先按存活艙量比例決定整批保留件數，再分配到各品項，同步更新成本和可掠奪量。 [Battle.cs 第 194 行](D:/Game/src/Voyage.Core/Battle.cs:194) · [Ai.cs 第 253 行](D:/Game/src/Voyage.Core/Ai.cs:253)

8. **滿編時奪船，戰果會多報船隻和掠奪價值。** 保持五艘船打贏並奪得敵船，實際入帳只有該船售價的一半，但 `Loot` 記整筆售價，戰果也把它列為奪得的船。分別結算入列船隻與折現收入，用實際入帳值更新 `Loot` 和戰果。 [Ai.cs 第 248 行](D:/Game/src/Voyage.Core/Ai.cs:248) · [Ai.cs 第 262 行](D:/Game/src/Voyage.Core/Ai.cs:262)

9. **同一時間步能互相擊沉時，攻方有固定先手。** 兩邊的殘血船已裝填完畢、同時進入彼此側舷射界時，攻方船先開火。守方若被擊沉，輪到它時就會被略過，已符合條件的一輪砲擊也被取消。先收集同一時間步可執行的射擊，再一起套用傷害與判定勝負。 [Battle.cs 第 41 行](D:/Game/src/Voyage.Core/Battle.cs:41) · [Battle.cs 第 68 行](D:/Game/src/Voyage.Core/Battle.cs:68) · [Battle.cs 第 119 行](D:/Game/src/Voyage.Core/Battle.cs:119)

10. **部分電腦勢力不用打聽就能拿到剛生成的遠港商機。** 新事件一出現，符合事件編號公式的電腦勢力，即使沒到過該港，也能立刻用真實事件倍率選貨。玩家得靠到港或打聽。反過來，未符合公式的電腦勢力，親眼看過商機後離港卻會忘掉。用各勢力自己的事件知悉紀錄，統一取得方式並保留到事件到期。 [World.cs 第 178 行](D:/Game/src/Voyage.Core/World.cs:178) · [World.cs 第 187 行](D:/Game/src/Voyage.Core/World.cs:187) · [World.cs 第 332 行](D:/Game/src/Voyage.Core/World.cs:332) · [Ai.cs 第 132 行](D:/Game/src/Voyage.Core/Ai.cs:132)

11. **出港試算顯示「夠」，實際可能只帶六天補給出港。** 先跑長途用掉補給，再花光現金，下一趟試算仍用船的最大補給量判斷。電腦挑航線時也用同一個上限，例如現有補給低於六天、又沒錢整補時，仍會考慮預估十天的航線。用付得起的出港補給量比較航程，並以實際載重和缺員狀況修正天數。 [PortPanel.cs 第 186 行](D:/Game/src/Voyage.Godot/PortPanel.cs:186) · [Ai.cs 第 110 行](D:/Game/src/Voyage.Core/Ai.cs:110) · [World.cs 第 145 行](D:/Game/src/Voyage.Core/World.cs:145) · [World.cs 第 301 行](D:/Game/src/Voyage.Core/World.cs:301)

12. **拆單既能多買，也能壓低成交價。** 在資金、艙位足夠時一直按「最多」，每筆成交後程式會重算可買量，玩家能買到遠超過第一筆顯示的額度，電腦每次靠港則只對每種貨執行一筆買單。成交還會立即增加市占，讓下一筆更便宜。按種子 2 的泉州瓷器公式計算，一次買 40 件約 1,598.54，拆成 40 筆約 1,598.43。按同一靠港交易期間扣除已用額度，並在該期間固定市占折扣，雙方走同一套規則。 [World.cs 第 195 行](D:/Game/src/Voyage.Core/World.cs:195) · [World.cs 第 218 行](D:/Game/src/Voyage.Core/World.cs:218) · [Ai.cs 第 79 行](D:/Game/src/Voyage.Core/Ai.cs:79) · [PortPanel.cs 第 109 行](D:/Game/src/Voyage.Godot/PortPanel.cs:109)

13. **安全期內的敵船可以擋住港口點擊。** 海圖縮到最遠時，剛出港的敵船若離港口標記不到 2 像素，15 像素的船隻點擊範圍會蓋住整個 13 像素的港口範圍。左鍵只會收到「現在不能開戰」。玩家若正停泊，時間也不動，重點同一處不會讓敵船移開。不能攻擊的船和港口重疊時，優先處理港口點擊。 [MapView.cs 第 55 行](D:/Game/src/Voyage.Godot/MapView.cs:55) · [MapView.cs 第 63 行](D:/Game/src/Voyage.Godot/MapView.cs:63) · [Main.cs 第 97 行](D:/Game/src/Voyage.Godot/Main.cs:97) · [Main.cs 第 124 行](D:/Game/src/Voyage.Godot/Main.cs:124)

## 低嚴重度

14. **只跑一年時，首年獨大檢查會無條件通過。** 已用 `data 1 1` 重現，輸出同時顯示一年後第一名占 0%、結束占 35%。迴圈索引從 0 開始，一年局跑不到取樣條件，測試便拿初始值 0 判定。改用推進後的 `World.Hour` 在第 8,640 小時取樣，缺少樣本時明確回報。 [Program.cs 第 57 行](D:/Game/src/Voyage.Sim/Program.cs:57) · [Program.cs 第 85 行](D:/Game/src/Voyage.Sim/Program.cs:85)

15. **模擬局數填 0 會拋出未處理的例外。** 已用 `data 0 4` 重現。基本檢查跑完後，統計第一個勢力的存活率時除以零。啟動時驗證局數與年數都是正整數，無效輸入印出用法並回傳錯誤碼。 [Program.cs 第 4 行](D:/Game/src/Voyage.Sim/Program.cs:4) · [Program.cs 第 74 行](D:/Game/src/Voyage.Sim/Program.cs:74)

## 全世界地圖判斷

這個核心可以擴到全世界，但目前還不能直接換一張地圖就上線。第一步先隔離測試存檔並驗證舊檔相容性，再修正海戰結算，確保跨版本和戰後都能保住正確的玩家狀態。正式擴圖前，要讓跨換日線的海格相連，並用更大的港口集實測航線快取的用量，因為現在地圖左右邊界互不相通，而且每個港口都會快取一份整圖距離。 [SeaMap.cs 第 81 行](D:/Game/src/Voyage.Core/SeaMap.cs:81) · [SeaMap.cs 第 109 行](D:/Game/src/Voyage.Core/SeaMap.cs:109)