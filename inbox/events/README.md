# 事件收件匣（給 Codex／GPT）

每一批放一個資料夾：`inbox/events/G1/`、`inbox/events/G2/`……，裡面放：

- `events_G1.csv`
- `event_options_G1.csv`
- （可選）`glossary_proposal_G1.csv`：新道具或新專長的提案（類別,名稱,說明,加成）

格式與原則見 `docs/design/15-1_事件撰寫規格書.md`。開 PR 後 CI 會自動跑事件匯入檢查（`--check-events`），通過後由 Claude 審稿、併入 `config/rpg/`。
