# B 水彩月港：進港原型 v1.0

單一港口可用底圖。原創生圖，無文字、控制項或既有遊戲素材；港內文字與可點設施由遊戲實際呈現。地標是美術配置，不宣稱為歷史考據圖。此案不含其他港口量產。

- 工具：OpenAI 內建 ImageGen，使用原創 B 案作單張自家風格參考。不提供其他遊戲的圖、介面或人設。
- 參考圖：`docs/美術樣張/B_月港_水彩港景.jpg`，SHA-256 `7b08023a9d60dc7a53d4b9153532c94cf3437fcef567fc87b3c00a68526f6a0a`。只有同世界觀的港燈、坡屋與海灣／紙紋／用色要保留，未把樣張版面當遊戲素材使用。
- 模型版本／隨機種子：工具未提供；v1.0 是本圖資交付版本。
- 修改：一次生圖，原稿 PNG 保留完整畫幅。ImageMagick 7.1.1-43 只做取景、重採樣與 WebP 輸出，無重繪或疊字。遊戲場景圖 `harbor-b.webp` 1280×960，以 4:3 取中央偏左，保住市場、酒館和碼頭補給地標；`harbor-b-wide.webp` 1280×720 保留廣景與完整外港剪影，備選構圖，無需一起進遊戲。
- 遊戲版熱點參考（左上為原點、百分比）：交易帳篷與青花瓷 x11%／y68%；酒館紅燈籠門 x36%／y56%；補給桶袋 x84%／y78%。保持底部石板路可安放控件。

## 完整提示詞

```text
Paint one full-bleed widescreen, 16:9 video game location background ONLY: YUEGANG, 17th-century Fujian maritime trading port. Use only the supplied original watercolor concept as continuity reference; look only at its harbor landscape (the large upper-left area) for style, palette, the distinctive layered white stone signal tower, red-tile warehouses, blue sea and mountain shoulders. Do not reproduce its UI, language, titles, symbols, portraits, fleet strip, panels, decorative borders, overlays, map, prices or lettering. Redesign the entire composition into one cohesive, original full-screen location illustration that feels like stepping down from a boat onto the quay. No words, writing, calligraphy, numbers, faux typography, logos, watermark, foggy blank canvas, panel, frame or vignette anywhere. No imagery from any existing game.

Use the following map of the canvas to ensure three visually separated and intuitive in-engine click targets. LEFT foreground, about 20% across and 63% down: a broad cream-and-ochre market canopy on timber poles, with bright blue and white ceramic bowls, bolts of silk and two little vendor figures underneath (TRADING, the main focal point). CENTER-LEFT/center midground, about 47% across and 48% down: independently readable inviting open tavern doorway recessed in a separate deep walnut red-roofed building with an unlettered pair of round crimson lanterns on either side, doorway dark against a pale threshold (NEWS/TAVERN). RIGHT foreground, about 75% across and 74% down: three distinct barrels, burlap water or rice sacks and a coil of rope piled beside a short stone bollard on the harbor apron (SUPPLIES). Leave a broad contiguous central pale flagstone footpath, unobstructed so the spatial relationships make sense; no character closeups, 6–10 tiny pedestrians and workers only for life and scale. Near the upper-left in middle distance show the familiar three-tier signal lantern on the pale stone beacon. Right half opens to the harbor and layered hills, with one handsomely silhouetted two-masted batten-sail junk in middle distance. Keep the lower 12% flat / low contrast apricot-gray flagstones and the upper right quiet pale sky so a separately built in-game HUD can sit on top of them. No UI baked in.

Visual direction: transparent early morning watercolors on natural fine-grain cold-press paper, richly descriptive architecture and locality, wide tonal separation within an uncluttered scene. Upper-left warm sunlight; sun itself out of frame; restrained deep bottle-green neutral shadows, golden washed plaster, terracotta tile roofs, sea-glass teal over cobalt tide, dry brush for the sparkle on stone and water, visibly hand-painted wash edges and airy layered hills. No pixel art, comic contours, rendered 3D or photorealism. Natural historic dock proportions and plausible architecture. Art-direct the large shapes first so market, doorway and stacks stay unmistakably readable when viewed across the room at 1280 by 720, no need to rely on tiny details. Let the final color and brushwork feel premium and immersive, without compromising the clean negative space.
```
