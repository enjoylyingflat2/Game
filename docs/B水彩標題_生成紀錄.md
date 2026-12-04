# B 水彩：海上出航（主選單）

本圖為原創 1628 年望向月港的海上場景。唯一輸入圖是本專案原創的 `docs/美術樣張/B_月港_水彩港景.jpg`，只用來對齊透明水彩、有限色盤及時代氣氛；沒有使用任何既有遊戲或外部作品素材。圖本身沒有文字、標誌、按鈕或框線。右側有紅色雙桅帆船和遠港，左上霧色留給墨綠標題，下緣深青水面留給控制提示。建議標題寬度不超過畫布約 36%，從左緣 5.5%／上緣 20% 開始；用 16:9 不另強裁。

| 項目 | 紀錄 |
|---|---|
| 生成工具 | OpenAI ImageGen（工具名稱 `image_gen__imagegen`；工具執行未回傳可公開核對的模型版號或種子） |
| 操作 | 一次文字生成，搭配上述自有風格參考，未對生成內容手改或拼接 |
| 原始輸出 | PNG 1672×941；SHA‑256 `b8337ce71300594500469db1e582f3e8895fc031ba311dd4be57db208612ecf7` |
| 交付檔 | `title-yuegang.webp`，1600×900，SHA‑256 `18f94a620e9f975cf268f3cb36f983bfe2699e07ae7e8de44448fdad9e4e01b0` |
| 編碼工具 | ImageMagick 7.1.1-43 Q16；Lanczos 小幅縮放，置中精確裁為 16:9，WebP 品質 90、壓縮方法 6、移除 metadata |
| 預覽驗收 | 640×360 JPEG 目視：紅色兩面帆、遠山和港標清楚，左上乾淨，無誤入字樣。另確認原尺寸檔格式。 |

```sh
magick 原始_海上出航.png -filter Lanczos -resize '1600x900^' -gravity center -extent 1600x900 -strip -quality 90 -define webp:method=6 title-yuegang.webp
```

## 完整生成提示（英文原文）

```text
Create ONE original landscape 16:9 painterly title-screen BACKGROUND for a historical coastal sailing game, set in the waters approaching Yuegang (southern Fujian) in 1628. This is a full-bleed seascape painting only: NO text, letters, symbols, printed marks, calligraphy, banners with writing, framing, borders, human portraits, menus, buttons, decorative UI or typographic elements. Use the provided watercolor mockup ONLY as a reference for painting texture, era, color language and atmosphere; do not copy its composition, its UI or any of its exact subject placements. No references to external artworks or games.

Art direction: a collector-grade handmade transparent watercolor on lightly toothed ivory paper; clear and carefully composed, with mineral teal shallows, richly layered indigo-green far hills, terracotta, amber light and visible fine granulation. Credible historic local nautical forms. Across the far RIGHT half, layered South Fujian hills slope down to a distant misty stone breakwater, a small tiled-roof 3-tier harbor beacon and the barely visible red-roofed harbor. Warm openings between drifting early morning clouds. On the RIGHT lower-middle, a beautiful handsome dark-hulled historic Fujian timber junk, two tall unmistakably separate masts, exactly TWO big rich oxidized cinnabar-red Chinese battened lug sails, small dark rigging, sweeping foamy wake tracing the vessel's outward voyage into open water. Seen from a lively 3/4 angle moving toward the right foreground; moderate in scale (about 31% of canvas width and 45% height), elegant real proportions, no pirate imagery, no Western square rig or modern infrastructure. Some daubs of diving birds and fine foam on the right, nuanced optical depth and atmosphere. The game is about setting sail across changing tides and has to feel welcoming, rich and memorable, not like a stark vector stock image.

Composition for live Godot UI overlay: the LEFT 43% from x=0 to x=.43, from upper edge down to about y=.63, must be a deliberately quiet naturally painted region of VERY PALE warm ivory fog / sky with only extremely soft pale cloud washes and barely-there haze. It should be light enough for large dark-green lettering and smaller subtitle captions later. Keep any high-contrast mountain contours, ships, harsh foreground textures and hard sun borders OUT of this reserved left area. The horizon's left side blends gradually into pale warm fog with no strong horizontal line, while right side is fully painted. Lower-left below y=.69 may have quiet midtone teal water, and the bottom 14% should be a calm uninterrupted deeper teal wash for separate control/footer overlay; no boats, high contrast spray or bright highlights at the bottom edge. Crucially the painting must remain complete and full-bleed with no artificial boxes, gaps, straight-panel boundaries, or explicit placeholders for title/menu. Work in true cinematic widescreen; retain generous negative space and don't crowd the camera. Pantone-like paper warm ivory, sage and jade below, ink blue-green hills, distinct scarlet sails. Not digital 3D, not oil, not hard-edged graphic, no labels.
```
