# 開發規範

**每次開發只讀：`docs/manual/00_總綱.md`（流程與進度）＋ `docs/design/00_索引.md`（企劃書索引）＋ 與工作有關的企劃書章節。**

- **企劃書 `docs/design/` 是規則唯一來源**：每次製作前先寫好或更新對應章節（規則有編號），再寫程式。

- 本計畫自 World-Library 萃取後獨立發展，不讀、不同步 World-Library 的手冊。
- 不寫工作日誌；進度記在 commit 訊息與 PR 說明，完成一步時更新總綱第 6 節狀態。
- 程式與數值由 Claude 決定；概念衝突才問使用者，**一律用選擇題**。
- 每件事一張 PR 到 main；提交前跑 `python3 tools/temp_inventory.py --check`；CI 通過後由 Claude 依序合併。

建置與測試：
```bash
dotnet restore WorldSimulation.sln
dotnet build WorldSimulation.sln --no-restore --configuration Release
dotnet test WorldSimulation.sln --no-build --configuration Release
```
