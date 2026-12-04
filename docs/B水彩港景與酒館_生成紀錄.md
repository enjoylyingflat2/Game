# B 水彩：大員、月港酒館與對話人像 v1.0

- 工具：OpenAI 內建 ImageGen。三批獨立使用原創 [月港 B 水彩樣張](美術樣張/B_月港_水彩港景.jpg) 作筆觸與色調基準（SHA-256 `7b08023a9d60dc7a53d4b9153532c94cf3437fcef567fc87b3c00a68526f6a0a`），沒有既有遊戲的圖、角色、介面或地圖參與。
- 模型精確識別與隨機種子未由工具提供。v1.0 是本次圖資版號；每批一次出圖。ImageMagick 7.1.1-43 只做裁切、重採樣、透明修邊及匯出，用於引擎的字、介面與熱點都不是烘在圖上。
- 人像左為月港望潮酒館沈照汐（沿用 `FreeVoyage.cs` 的跑商酒館說話者姓名）；右為尚未命名的原創領航設計，不同角色不要誤掛成沈照汐或地方船商。灰綠衣、暗紅披巾與茶杯，對比靛青包頭、沙色背心與海圖。提供透明對話半身 PNG 與適合 96 px 顯示的透明頭像 PNG。
- 大員：以沙洲、矮紅堡、木構碼頭、鹿皮與甘蔗區分月港。交易圖示可置 (0.15,0.62)、酒館 (0.535,0.55)、補給 (0.74,0.65)；座標相對於底圖左上角，供實機裁切再校正。圖為美術設計，不宣稱考據復原。
- 月港望潮酒館：有青花杯、酒甕、穿堂光與右側可辨識的月港石堤；人在室內但仍看得到海。倚靠左側或下方可加透明人物與對話板。

## people 原始提示詞

```text
One original cohesive two-character concept sprite sheet for a 1628 Fujian port trading game. EXACTLY TWO equal-scale waist-up portrait cutouts, next to each other, each fully surrounded by a generous transparent gutter, in separate left/right square-ish cells of a wide 3:2 or 2:1 canvas. No art crosses the center. Genuine transparent alpha background; no tinted paper behind, no labels or lettering, no frame, no scene or portrait borders. Use the supplied original Yuegang sample for hand-painted pigment texture and B-watercolor color palette only; do not copy its faces, characters, ornament, layout, costume patterns or game UI. The two original characters:
LEFT: 沈照汐 (no visible text), ~42-year-old female Fujian keeper of the Yuegang tidewatch tavern and keeper of market and ship rumors. Warm, perceptive glance, faint smile with smile lines, warm tan complexion, neatly pinned low bun with one plain carved wooden hairpin; short dim red scarf around shoulders over a slate-green/gray silk-cotton cross-collar outer robe, and a plain string for a dull jade ring. Holds a tiny undecorated teacup low against her waist, do not obscure the face. Three-quarter face looking slightly toward the center. NOT a headscarf, NOT a beauty glamour portrait.
RIGHT: original fictional young adult coastal navigator (no visible text), a Fujian/Taiwan-facing maritime navigator of about 28, copper-brown complexion with freckles, dark indigo cross-collar coat, sand-colored loose work vest with practical cord fastening, faint facial hair, weather-tousled hair held by an indigo band and short shore cap (NO broad straw hat), holds a tightly rolled chart without visible writing at waist level. Slight three-quarter angle toward the center, focused and friendly, distinctive jaw and eyebrow silhouette. Unrelated to the woman.
Transparent watercolors on fine cold-press paper texture absorbed INTO each character silhouette, higher visual acuity and contrast at face than clothing, tawny daylight from upper left, neutral bottle-green shadows. Original coherent ethnic South China portraits, historical work clothes softly researched through genre-world plausibility, anatomical reliable hands. Avoid sprays or vignette from the edges: a clean cutout, suited to UI compositing. Delicately painted, not photorealistic, not anime, not painted outlines on opaque paper. Their eyes/heads align horizontally around 28% from top, faces large enough to read in a 96×96 dialogue token. No other items or people.
```

## tayouan 原始提示詞

```text
Paint an ORIGINAL full-bleed 4:3 or 3:2 landscape watercolor location background only, no UI, no lettering, no text or labels, no frame or decorative border. For a nautical game coastal trading port named Tayouan (大員), about 1628 on western Taiwan; port of sandy harbor, stilt work sheds and goods trans-shipment. Use the supplied original in-house Yuegang scene only for hand-painted B watercolor, terracotta/cream/cold-pressed texture, cool bottle-green neutral shadows, golden upper-left light, deep depth, and sea-glass/cobalt watercolor; do not copy the outline, UI or architecture. The port must unmistakably feel like a separate place from steep-hill stone beacon mainland Yuegang: flat lagoon and sand spit horizon with long low dunes and casuarina windswept green; far shore has a low small unfinished angular brick bastion with no great towers, quiet sea and distant lighter boats, not a recreation of a specific century-later monument. Main view from boardwalk walking toward the coast market; foreground geometric wood boards softened by pale dust and light. Clearly separated playable places with no floating labels: (trade) at x28% y65%, left-midground a large low orange ochre canvas over a salt-worn wooden shed, folded bundles of plain cured deer hide, cane sticks and reed baskets as goods, pedestrian talking; (tavern) at x52% y49%, the unusually dark sheltered doorway of standalone slate-green/timber tea hut with two warm muted orange cloth lanterns, room threshold distinct, small stools; (supplies) at x72% y73%, low landing boards and clearly silhouetted stacks of barrels and ivory sacks and mellow ochre rope coil on short posts leading to a small real moored junk. Keep all three designs in CENTER 72% width to retain after panel crops. Treat harbor as active and inhabited, but small simple figures, not close-up character art. Beauty and structure: early daylight, quiet sea ochres, muted jade and pale greens, layered granulating wash, delicate fine paper texture, light shimmering reflections on the right, radiant warm highlights from upper left and dark neutral green shadows. Reserve quiet strip along bottom for compact game labels and keep far sky open. No reuse of existing games, portraits, maps, trademarks, style references besides original supplied, no faux words on buildings. Rich evocative premium watercolor matte illustration with crisp silhouette where facilities are interactive, not photorealistic. Entire single contiguous original composition.
```

## tavern 原始提示詞

```text
Paint an ORIGINAL full-bleed landscape interior of the Yuegang Tidewatch Tavern in 1628 Fujian, intended as a warm small gameplay location painting, wide 4:3 crop safe, no lettering, interface, labels, portraits, or frame. Use the attached original Yuegang style sample only for B watercolor pigment, cold-press paper, teal greens, terracotta and pale warm light, not for design. Cozy working waterfront tavern in daylight: across the foreground lower-left corner a worn dark timber counter with small ceramic teacups and loose paper without visible marks; at center an unobstructed floor leading to deep timber architecture; at right an arch-like square open doorway through which one sees a short sunlit view of watercolor turquoise tide and bustling quay. A couple of small distant seated figures as anonymous scale but no close character; a muted red lantern, clay jars and a folded cloth; spare wood, not ornate palace. Warm pale shafts from the upper left, shadow in bottle-green, sunlit ochre, pale cream short streaks on wooden floor; watercolors alternating reserved bare paper and rich soft pigment, atmospheric depth, strongly readable dark/ light masses. Keep center and left-bottom suitable for a separate runtime portrait overlay and right-bottom uncluttered for dialogue panel. No animation marks, letters, gameplay controls, text artefacts, copies or reference to any existing game. Original drawing only.
```


## 交付檢查

本次入庫僅以下前三個可點檔案；其他是確認風格時的試作，未入庫。未命名領航不是主人公紀行舟。

| 檔案 | 確認尺寸／格式 | 大小 |
|---|---|---:|
| [tayouan-harbor-b.webp](../src/Voyage.Godot/Art/Ports/tayouan/harbor.webp) | 1280×960 WebP | 464,896 B |
| [yuegang-tavern-b.webp](../src/Voyage.Godot/Art/Yuegang/tavern.webp) | 1280×960 WebP | 381,200 B |
| [shen-zhaoxi-avatar-b.png](../src/Voyage.Godot/Art/Yuegang/tavern-keeper.png) | 256×256 RGBA | 108,296 B |
| `navigator-avatar-b.png` | 256×256 RGBA | 113,497 B |
| `shen-zhaoxi-portrait-b.png` | 512×640 RGBA | 481,053 B |
| `navigator-portrait-b.png` | 512×640 RGBA | 509,716 B |

大員與酒館已目視 734×578 模擬裁切。人物分別放深綠底 96 px、淺色底 220 px 檢查；透明邊緣、眼神與不同衣色可讀。原稿中大員為 1536×1024 PNG，置中偏右等比裁切到 4:3；酒館 1448×1086 PNG 全幅縮小。人像 1536×1024 RGBA 從中央分切，低於 10% 透明度去殘色，沒有以程式畫臉或合成既有角色。此為資產查驗，不是實機遊玩或整合測試報告。
