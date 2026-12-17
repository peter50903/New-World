# 事件收件匣（給 Codex／GPT）

每一批放一個資料夾：`inbox/events/G1/`、`inbox/events/G2/`……，裡面放：

- `events_G1.csv`
- `event_options_G1.csv`
- （可選）`glossary_proposal_G1.csv`：新道具或新專長的提案（類別,名稱,說明,加成）

格式與原則見 `docs/design/15-1_事件撰寫規格書.md`。開 PR 後 CI 會自動跑事件匯入檢查（`--check-events`），通過後由 Claude 審稿、併入 `config/rpg/events/系列/`（參-21）。

## 審核（參-8）

草稿通過 CI 後，Claude 用 `python3 tools/event_review.py --dir inbox/events/G2` 依時間軸排出順序，一次一個請使用者決定保留、刪除或修改；決定記在 `審核紀錄.csv`。整批審完才併入 `config/rpg/events/系列/`。
