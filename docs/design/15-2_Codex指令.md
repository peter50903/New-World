# 15-2｜給 Codex 的事件撰寫指令（整段複製貼上）

> 用法：在 ChatGPT 的 Codex 選 repo `peter50903/New-World`，貼上下面整段送出。之後每批只改「批次」與「數量與分配」。

```
這個 repo 是文字冒險人生 RPG「New-World」。請先完整閱讀 docs/design/15-1_事件撰寫規格書.md，接下來所有內容都必須嚴格遵守它的格式與原則。
撰寫前請看過現有內容，避免重複編號與重複題材：config/rpg/events.csv、config/rpg/event_options.csv、config/rpg/glossary.csv、config/rpg/focus.csv。

【本批任務】
批次：G1（事件編號一律用 G1_001、G1_002……依序編）
數量與分配（共約 40 個事件）：
・成年／休養生息 6 個
・成年／虔信修行 6 個
・成年／營生工作 6 個
・成年／經營人脈與家庭 6 個
・幼年 4 個、少年 4 個（其中至少 3 個要留下「標記」，讓成年後的事件能呼應）
・2 條故事鏈，每條 3～5 段，用「標記」或「計數」把前後串起來（題材自選，例如：一段跨越多年的師徒情、一個家族的秘密、一場延續半生的商業對決）；故事鏈至少有一段只有好人看得到的選項，和一段只有壞人看得到的選項
・成年／不限重心 4 個

【交付】
1. 只在 inbox/events/G1/ 新增這些檔案，不要修改 repo 裡其他任何檔案：
   ・events_G1.csv
   ・event_options_G1.csv
   ・如果有新道具或新專長的提案，另加 glossary_proposal_G1.csv（欄位：類別,名稱,說明,加成）
2. CSV 用 UTF-8、含表頭、逗號分隔；欄位內有逗號時用雙引號包起來。
3. 如果環境能執行 dotnet，先跑
   dotnet run --project src/WorldSimulation.ObserverCli -- --check-events inbox/events/G1/
   修到顯示「檢查通過」為止。
4. 開一張 PR 到 main，標題「事件草稿 G1」，說明欄用三行以內寫：本批的故事鏈各是什麼、規格書第 11 節自查結果。
```
