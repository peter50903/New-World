# 15-2｜給 Codex 的事件撰寫指令（整段複製貼上）

> 用法：在 ChatGPT 的 Codex 選 repo `peter50903/New-World`，貼上下面整段送出。每批由 Claude 填好「G?」與「數量與分配」，放在雲端硬碟給使用者複製。交件後每個事件都會逐一給使用者審核（參-8）。

```
這個 repo 是文字冒險人生 RPG「New-World」。請先完整閱讀 docs/design/15-1_事件撰寫規格書.md，接下來所有內容都必須嚴格遵守它的格式、原則與風格。
撰寫前請看過現有內容，避免重複編號與重複題材：config/rpg/events/系列/（events.csv、event_options.csv）、config/rpg/glossary/類別.csv、config/rpg/focus.csv、config/rpg/style_banned.csv。

【風格，最重要】
世界是中世紀歐洲式的魔法奇幻：騎士、領主、城堡、神殿、修道院、公會、法師塔、酒館、旅店、精靈、矮人、龍與魔物。
不要任何中式或武俠元素（江湖、門派、武功、師父徒弟、官府衙門、客棧茶館、銅錢銀兩、少爺丫鬟、道士和尚、仙丹妖怪、中式食物與節慶……）。config/rpg/style_banned.csv 的詞一個都不能出現，CI 會擋。

【本批任務】
批次：G?（事件編號一律用 G?_001、G?_002……依序編）
數量與分配：（每批填寫）

【交付】
1. 只在 inbox/events/G?/ 新增這些檔案，不要修改 repo 裡其他任何檔案：
   ・events_G?.csv
   ・event_options_G?.csv
   ・如果有新道具或新專長的提案，另加 glossary_proposal_G?.csv（欄位：類別,名稱,說明,加成）
2. CSV 用 UTF-8、含表頭、逗號分隔；欄位內有逗號時用雙引號包起來。
3. 如果環境能執行 dotnet，先跑
   dotnet run --project src/WorldSimulation.ObserverCli -- --check-events inbox/events/G?/
   修到顯示「檢查通過」為止（含風格檢查）。
4. 開一張 PR 到 main，標題「事件草稿 G?」。說明欄寫：每條故事鏈的段落順序（例：G?_031 → G?_032 → G?_040）、規格書第 11 節自查結果。
```
