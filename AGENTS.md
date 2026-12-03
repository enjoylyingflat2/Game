# 給 AI 代理的說明

## 專案

原創單人 2D 航海貿易策略遊戲，目標上 Steam。主人不寫程式，所有程式由 AI 寫。

- **規格**：`docs/決策表.md`（唯一來源）＞ `docs/討論_1202/完整報告.md`（細節）。
- 其他三方原文在 `docs/討論_1202/`。舊企劃 `docs/企劃母檔_純文字.md` 只當參考。
- 文件裡出現的 `D:\...` 路徑是主人電腦上的，雲端沒有，不用找。
- 給主人看的文字（報告、提交訊息的說明段、程式註解以外的文件）一律繁體中文、白話、短、用表格；不估時間，只說做到哪。

## 現在的工作

**每次開工先讀 `docs/下一階段要求.md`**，照它的評分標準與里程碑做（第一批的 `docs/任務單_雲端.md` 已完成，只當紀錄）。做完寫 `docs/雲端回報.md`。

最重要的一句：測試綠燈只證明規則對，不證明好玩。主人要的是人類玩了覺得好玩、比《大航海時代 4》更好的遊戲。

## 技術

- Godot 4.7.2 .NET（C#），.NET SDK 10。
- 五個專案：`Voyage.Data`、`Voyage.Core`、`Voyage.Sim`、`Voyage.Tests`、`Voyage.Godot`，放 `src/`，方案檔 `src/Voyage.slnx`。
- `Voyage.Core` 是純 C#，不准引用 Godot。所有遊戲規則都在 Core；Godot 只畫畫面、轉送輸入。
- 玩家、AI、自動測試送一樣的指令（Command）。
- 亂數分系統獨立，同種子＋同指令要得到同結果。
- 金額用整數（分）。
- 遊戲資料用 JSON，放 `data/`，啟動時驗證格式。
- 渲染器用 Compatibility（主人電腦沒有獨立顯卡，只剩約 4 GB 記憶體）。

## 環境（雲端）

安裝腳本：`tools/cloud/setup.sh`（裝 .NET SDK 10 與 Godot 4.7.2 mono；匯出模板可選）。
裝好後：

```bash
export PATH="$HOME/.dotnet:$HOME/godot:$PATH"
dotnet build src/Voyage.slnx
dotnet test src/Voyage.slnx
godot --headless --path src/Voyage.Godot --build-solutions --quit
```

## 規矩

1. 測試 0 失敗、0 略過才能說完成。不准刪測試或加忽略清單讓它變綠。
2. 回報要附實際跑出來的指令與輸出，不准寫沒跑過的結果。
3. 做不到的就寫做不到、卡在哪。不要假裝完成。
4. 不要改 `docs/決策表.md`。覺得規格有問題，寫進 `docs/雲端回報.md` 的「要主人決定」。
5. 不要放進任何不是原創、或來源授權不清的圖片、音樂、字型、文字。暫代美術用程式畫的幾何圖形。
6. 不要提交大檔（模型、模板、建置輸出）。`bin/`、`obj/`、`.godot/` 不提交。

## GitHub Actions 驗收

雲端終端機若無外網，用 GitHub Actions 驗收。推送後開 Actions 頁面查同一提交的結果；頁面被拒就用 GitHub 外掛查執行紀錄。暫時查不到，不等於沒跑。保留驗收 workflow，不要在測完後刪除。
