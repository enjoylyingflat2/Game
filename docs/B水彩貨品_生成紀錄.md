# B 水彩：八種交易貨品

為遊戲畫面使用的八枚原創去背圖示。只以本專案樣張 [月港 B 水彩樣張](美術樣張/B_月港_水彩港景.jpg) 的色料、時代與水彩質地作參考，沒有引用任何競品圖像或外部作品。每枚 **128×128 RGBA PNG**，最長可見邊約 110px，四邊透明；32px 顯示仍保留材料和剪影。

| 遊戲 ID | 繁體中文 | 32 像素辨識點 |
|---|---|---|
| `silk` | 生絲 | 橫向象牙白圈紗、短紅繩 |
| `porcelain` | 瓷器 | 直立圓肚、青花白瓷與蓋紐 |
| `sugar` | 蔗糖 | 矮方琥珀糖塊，上方斜放青色切莖 |
| `deerskin` | 鹿皮 | 矮而展開的不規則棕皮，白斑 |
| `copper` | 銅料 | 三疊扁平橘銅錠，少量青綠銅鏽 |
| `camphor` | 樟腦 | 低圓深碟，白色結晶和小綠葉 |
| `agarwood` | 沉香 | 暖褐色尖高碎木束、淺色繩 |
| `rice` | 稻米 | 高圓米色袋、淺白米口、側邊短稻穗 |

## 生成與技術復現

- **OpenAI ImageGen**（工具欄名稱 `image_gen__imagegen`；生成回傳未提供可核對模型版號或種子）。一次生成八格 RGBA atlas，設定透明背景。唯一參考圖如上。生成沒有素材重繪、重配色或其它外部輸入。
- 原始 atlas：`原始_貨品圖集.png`，**1774×887 RGBA**。原始圖集與預覽留作製作底稿，未放進遊戲或倉庫。正式圖示位於 [Art/Cargo](../src/Voyage.Godot/Art/Cargo/)，可從儲存庫根目錄執行 `sha256sum src/Voyage.Godot/Art/Cargo/*.png` 核對。
- 製作時用 `export-icons.py` 輸出（裁切工具未放進遊戲）。Python 3.12.16／Pillow 13.0.0 只估計 alpha ≥12 邊界（留 2 原像素）；ImageMagick 7.1.1-43 Q16 負責裁出 atlas 原畫、以 Lanczos 縮到 110px 內、置中填透明邊並轉存 RGBA。不修改圖形、紋理或色彩。
- 實際開圖檢查 `preview-paper-32.png`（底色 #F3E7CC）、`preview-deep-32.png`（底色 #24464C）及 `preview-paper-96.png`。八個檔通過尺寸、PNG 完整性和 alpha 極值驗證。最容易混淆的樟腦／沉香及蔗糖／稻米，在兩種底色均可用材料和剪影區別。建議遊戲用 32–42 像素、名稱仍留在旁邊，不能只依賴顏色。

## 完整生成提示（英文原文）

```text
Create a PRODUCTION GAME SPRITE ATLAS for a warm hand-painted historical maritime trading game. Exactly eight original separate cargo commodity icon drawings on fully transparent background, one icon in each of an exactly regular 4-column by 2-row rectangular grid, exact reading order below. This is NOT an illustrated menu: NO frames, dots, backgrounds, graphic panels, labels, writing, alphabet, numbers, signatures, bands or text of any kind. There must be large completely empty gutters: each isolated icon fits within the CENTRAL 66% WIDTH AND HEIGHT of its own cell, fully visible, centered, does not overlap neighboring cells and does not touch any edge. Equal visual sizes with silhouette designed to read at 32x32 pixels. No cast shadows outside the item. No scenery, hands, people or modern packaging.

Visual language: 17th century coastal Fujian trade goods. Beautiful transparent handmade B-style watercolor texture, selective tiny precise ink accents on shape corners, visible but restrained paper granulation limited WITHIN the objects, deep indigo and warm transparent ochre pigments, dark outlines only where silhouette needs them, jewel-like subtle highlights, warm light from upper left, same front three-quarter viewing angle and physically plausible material. Each has ONE immediate silhouette and unmistakable accent color; avoid little scattered decorative fragments. Use supplied original B watercolor mockup for color and texture ONLY; never reproduce its UI, panel labels or copy its individual drawings. Do not draw from any existing game or external images.

Exact grid:
Top row, LEFT to RIGHT:
1. 生絲 raw silk: one loosely coiled pale ivory silk skein with looped pearlescent strands tied in its middle with a single faded vermilion thread. Horizontal / oval, no container.
2. 瓷器 porcelain: one large squat but upright cobalt-blue-and-white glazed porcelain jar with lidded profile, pale neck and clearly painted floral wave bands. No other vessels.
3. 蔗糖 cane sugar: two golden amber brown palm-sized compressed irregular cane-sugar cakes bound from below in crossed bamboo leaves, plus ONE clearly attached split pale green sugarcane stalk lying diagonally across the back. Make the overall object a compact angular block / wedge, saturated honey-gold, NO bowl or sack and NOT white crystals. You should recognize the sugarcane silhouette.
4. 鹿皮 deer hide: one folded or draped flat tan-russet deerskin sheet with wide irregular lobes and authentic light spots visible on fur; one curled corner showing brown suede backing. No head, antlers, animal face or gore, NO tied sack or container. Silhouette flattened and broad.
Bottom row, LEFT to RIGHT:
5. 銅料 copper: three substantial orange copper ingots offset in a horizontal stack, classic rectangular flattened cast slabs, dark oxidized turquoise pits in the edges, instantly recognizable as metal. No coins or crock.
6. 樟腦 camphor: an indigo-black LOW circular open shallow ceramic dish full of distinctly BRIGHT snowy translucent crystalline camphor chunks, with TWO muted cool sage-green elliptical camphor leaves tucked under the left rim, not anything upright or wooden. The bright white crystal center and very dark low bowl make this visibly distinct even at 32 pixels; no translucent background painted rectangle, no incense.
7. 沉香 agarwood: rough reddish-brown dark resinous wooden splinters standing in a tight diagonal high bundle with pointed ends, black grain streaks, held together ONLY by a small beige fiber tie; no bowl, no leaves, no smoke, no crystals. Tall asymmetric angular triangular silhouette in rust and near-black; immediately distinct from white circular camphor dish.
8. 稻米 rice: a tall cream undyed bulging braided burlap sack of ivory rice, folded open at top with rice texture inside and ONE small curved golden rice stalk tucked flush along the sack's side. Cream color and bag shape, no golden slabs, no sugar cane, no spilled rice grains away from sack.

Exact 4 columns by 2 rows. Ensure every cell is isolated with real transparent pixels around each painted icon. The entire atlas should remain horizontally landscape; no gridded paper, fake transparency squares, or unpainted paper behind the objects.
```
