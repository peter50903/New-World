#!/usr/bin/env python3
"""參-22：遊戲內容的查詢、影響範圍與目錄（只讀設定檔；catalog 只寫 docs/catalog/）。

改內容前先查、改完再檢查，不必整份讀 config/rpg 的檔案：

  python3 tools/content.py find 騎士            # 名稱、編號、標題含「騎士」的內容（加 --text 連內文也搜）
  python3 tools/content.py show KN1_02          # 一個事件與它的選項、前因後果（附檔案:行號）
  python3 tools/content.py show 聖骨匣          # 一個名詞（道具、專長、怪物、種族、職業…）與誰給、誰用
  python3 tools/content.py refs 團功            # 影響範圍：哪些事件、選項、名詞、程式用到它（改名或改數值前必看）
  python3 tools/content.py series [KN]          # 事件線清單；或一條事件線的事件
  python3 tools/content.py check                # 快速檢查：登錄、編號、名詞、可達性、禁用詞、目錄同步（CI 也跑）
  python3 tools/content.py catalog [--check]    # 重新產生 docs/catalog/（--check 只檢查是否同步）

正式的載入檢查在 C#（LifeCatalog、ContentReach，CI 編譯與測試）；這裡的檢查只會比它寬，不會比它嚴。
"""
import argparse, collections, csv, pathlib, re, sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
CONFIG = ROOT / "config" / "rpg"
EVENTS = CONFIG / "events"
GLOSSARY = CONFIG / "glossary"
CATALOG = ROOT / "docs" / "catalog"
SRC = ROOT / "src" / "NewWorld.Rpg"

STAGES = ["幼年", "少年", "少年起", "成年"]
# 條件的前綴：(種類, 角色)。
COND = [("無標記:", "標記", "排除"), ("標記:", "標記", "需要"), ("多年往事:", "標記", "需要"), ("往事:", "標記", "需要"), ("近事:", "標記", "需要"), ("無道具:", "道具", "排除"), ("道具:", "道具", "需要"),
        ("無專長:", "專長", "排除"), ("專長:", "專長", "需要"), ("無特質:", "特質", "排除"), ("特質:", "特質", "需要"),
        ("無稱號:", "稱號", "排除"), ("稱號:", "稱號", "需要"), ("無部屬:", "部屬", "排除"), ("部屬:", "部屬", "需要"),
        ("熟練:", "技能", "需要"), ("專精:", "技能", "需要"), ("有殘疾:", "殘疾", "需要"), ("世界:", "世界", "需要")]
# 效果的前綴：(種類, 角色)。
EFFECT = [("移除標記:", "標記", "移除"), ("標記:", "標記", "給"), ("失去道具:", "道具", "失去"), ("道具:", "道具", "給"),
          ("專長:", "專長", "給"), ("失去部屬:", "部屬", "失去"), ("部屬:", "部屬", "給"), ("失去稱號:", "稱號", "失去"),
          ("稱號:", "稱號", "給"), ("殘疾:", "殘疾", "給"), ("治癒:", "殘疾", "治癒"), ("解咒:", "道具", "解咒"),
          ("熟練:", "技能", "提升"), ("身分:", "身分", "升到"), ("降為:", "身分", "降為"), ("船:", "船", "給")]
GIVE_ROLES = {"給", "加", "提升", "升到"}
NEED_ROLES = {"需要", "判斷", "排除"}
OPS = (">=", "<=", "!=", ">", "<", "=")


# ───────────────────────── 讀檔 ─────────────────────────

def rel(path):
    return pathlib.Path(path).relative_to(ROOT).as_posix()


def read_csv(path):
    """回傳列（dict），每列多兩個欄位：_file（相對路徑）、_line（起始行號）。"""
    rows = []
    if not path.exists():
        return rows
    with open(path, encoding="utf-8", newline="") as f:
        reader = csv.reader(f)
        header = next(reader, [])
        prev = reader.line_num
        for rec in reader:
            start, prev = prev + 1, reader.line_num
            if not any(c.strip() for c in rec):
                continue
            row = {h: (rec[i].strip() if i < len(rec) else "") for i, h in enumerate(header)}
            row["_file"], row["_line"] = rel(path), start
            rows.append(row)
    return rows


def split(text):
    return [t.strip() for t in (text or "").split(";") if t.strip()]


def batch_of(event_id):
    """參-21：批次＝編號底線前的字；早期沒有底線的取開頭字母。"""
    if "_" in event_id:
        return event_id.split("_")[0]
    m = re.match(r"^[A-Z]+", event_id)
    return m.group(0) if m else event_id


def code_strings(path, pattern):
    """從 C# 檔抓一段初始化清單裡的字串（找不到就回傳 None，check 會報錯）。"""
    text = path.read_text(encoding="utf-8") if path.exists() else ""
    m = re.search(pattern, text, re.S)
    return re.findall(r'"([^"]*)"', m.group(1)) if m else None


class Content:
    def __init__(self):
        self.series = read_csv(EVENTS / "series.csv")
        self.events = collections.OrderedDict()   # 編號 → 列
        self.options = collections.defaultdict(list)  # 編號 → 選項列
        self.targets = {}
        self.tags = {}
        self.folders = sorted(p.name for p in EVENTS.iterdir() if p.is_dir()) if EVENTS.exists() else []
        for folder in self.folders:
            for name in ("events.csv", "encounters.csv"):
                for r in read_csv(EVENTS / folder / name):
                    r["_series"], r["_encounter"] = folder, name == "encounters.csv"
                    self.events.setdefault(r["編號"], r) if r["編號"] not in self.events else self.events.setdefault("重複:" + r["編號"] + f"@{r['_file']}:{r['_line']}", r)
            for r in read_csv(EVENTS / folder / "event_options.csv"):
                r["_series"] = folder
                self.options[r["事件"]].append(r)
            for r in read_csv(EVENTS / folder / "event_targets.csv"):
                r["_series"] = folder
                self.targets[r["事件"]] = r
            for r in read_csv(EVENTS / folder / "event_tags.csv"):  # 賦-3
                r["_series"] = folder
                self.tags.setdefault(r["事件"], []).append(r)
        self.glossary = []
        for p in sorted(GLOSSARY.glob("*.csv")) if GLOSSARY.exists() else []:
            for r in read_csv(p):
                r["_cat_file"] = p.stem
                self.glossary.append(r)
        self.terms = {(g["類別"], g["名稱"]): g for g in self.glossary}
        self.races = read_csv(CONFIG / "races.csv")
        self.race_text = read_csv(CONFIG / "race_text.csv")
        self.monsters = read_csv(CONFIG / "monsters.csv")
        self.beings = read_csv(CONFIG / "beings.csv")
        self.actions = read_csv(CONFIG / "actions.csv")
        self.talent_actions = read_csv(CONFIG / "talent_actions.csv")
        self.cults = read_csv(CONFIG / "cults.csv")
        self.focus = read_csv(CONFIG / "focus.csv")
        self.rank_text = read_csv(CONFIG / "rank_text.csv")
        self.banned = read_csv(CONFIG / "style_banned.csv")
        self.professions = read_csv(CONFIG / "professions.csv")
        self.code_flags = code_strings(SRC / "ContentReach.cs", r"CodeFlags\s*=\s*new[^{]*\{(.*?)\}")
        self.code_counters = code_strings(SRC / "ContentReach.cs", r"CodeCounters\s*=\s*new[^{]*\{(.*?)\}")
        self.ranks = code_strings(SRC / "SocialRank.cs", r"string\[\]\s+All\s*=\s*\{(.*?)\}")
        self.rank_groups = {}
        for m in re.finditer(r'\["([^"]+)"\]\s*=\s*new\[\]\s*\{([^}]*)\}', (SRC / "SocialRank.cs").read_text(encoding="utf-8") if (SRC / "SocialRank.cs").exists() else ""):
            self.rank_groups[m.group(1)] = re.findall(r'"([^"]*)"', m.group(2))
        self.deeds = []
        deeds_cs = SRC / "LifeSession.Deeds.cs"
        if deeds_cs.exists():
            for n, line in enumerate(deeds_cs.read_text(encoding="utf-8").splitlines(), 1):
                m = re.match(r'\s*new\("([^"]+)", (true|false), "([^"]*)", s => (.*?)\),?\s*(//.*)?$', line)
                if m:
                    self.deeds.append({"名稱": m.group(1), "史書": m.group(2) == "true", "寫法": m.group(3), "條件": m.group(4), "_file": rel(deeds_cs), "_line": n})
        self.index = collections.defaultdict(list)  # (種類, 名稱) → [(角色, 出處, 原文, 檔, 行)]
        self._build_index()

    # ───────── 參照索引 ─────────
    def _add(self, kind, name, role, where, token, row):
        self.index[(kind, name)].append((role, where, token, row["_file"], row["_line"]))

    def _conditions(self, text, where, row):
        for t in split(text):
            for prefix, kind, role in COND:
                if t.startswith(prefix):
                    for v in t[len(prefix):].split("|"):
                        self._add(kind, v, role, where, t, row)
                    break
            else:
                m = re.match(r"^(.+?)(>=|<=|!=|>|<|=)(.*)$", t)
                if not m:
                    self._add("其他", t, "條件", where, t, row)
                    continue
                key, op, val = m.groups()
                if key.startswith("計數:"):
                    need = op in (">=", ">", "=") and val.lstrip("-").isdigit() and int(val) > 0
                    self._add("計數", key[3:], "需要" if need else "判斷", where, t, row)
                else:
                    self._add("條件", key, "判斷", where, t, row)
                    for v in val.split("|"):
                        self._add("值", v, "判斷", where, t, row)

    def _effects(self, text, where, row):
        for t in split(text):
            for prefix, kind, role in EFFECT:
                if t.startswith(prefix):
                    self._add(kind, t[len(prefix):], role, where, t, row)
                    break
            else:
                m = re.match(r"^(計數|屬性):(.+?)([+-]\d+)$", t)
                if m:
                    self._add("計數" if m.group(1) == "計數" else "屬性", m.group(2), "加" if m.group(3)[0] == "+" else "減", where, t, row)
                    continue
                m = re.match(r"^([^:+-]+)([+-]\d+)$", t)
                if m:
                    self._add("數值", m.group(1), "加" if m.group(2)[0] == "+" else "減", where, t, row)
                    continue
                if ":" in t:
                    key, val = t.split(":", 1)
                    self._add("效果", key, "效果", where, t, row)
                    for v in val.split(":"):
                        self._add("值", v, "效果", where, t, row)
                else:
                    self._add("效果", t, "效果", where, t, row)

    def _build_index(self):
        for eid, e in self.events.items():
            self._conditions(e.get("條件"), eid, e)
            if e.get("對象"):
                self._add("對象", e["對象"].split(":")[-1] if e["對象"].startswith("魔物:") else e["對象"], "對象", eid, e["對象"], e)
            self._effects(e.get("得到"), eid, e)
            self._effects(e.get("失去"), eid, e)
            for o in self.options.get(eid, []):
                where = f"{eid}#{o['序號']}"
                self._conditions(o.get("條件"), where, o)
                if o.get("檢定"):
                    self._add("技能", o["檢定"], "檢定", where, o["檢定"], o)
                self._effects(o.get("成功效果"), where, o)
                self._effects(o.get("失敗效果"), where, o)
        for eid, t in self.targets.items():
            self._add("對象", t["對象"], "對象", eid, t["對象"], t)
            self._effects(t.get("得到"), eid + "〔對象〕", t)
            self._effects(t.get("失去"), eid + "〔對象〕", t)
        for g in self.glossary:
            self._effects(g.get("消耗"), f"{g['類別']}:{g['名稱']}〔消耗〕", g)
        for r in self.races:
            if r.get("特長"):
                self._add("專長", r["特長"], "給", "種族:" + r["種族"], r["特長"], r)
        for b in self.beings + self.monsters:
            if b.get("馴服"):
                self._add("部屬", b["馴服"], "給", "馴服:" + b["名稱"], b["馴服"], b)
            self._effects(b.get("得到"), "對象:" + b["名稱"], b)
            self._effects(b.get("失去"), "對象:" + b["名稱"], b)
        for a in self.actions:
            where = f"行為:{a['行為']}"
            self._conditions(a.get("條件"), where, a)
            for col in ("成功效果", "失敗效果", "得到", "失去"):
                self._effects(a.get(col), where, a)
        for a in self.talent_actions:  # 賦-3
            where = f"天賦行為:{a['行為']}{a['標籤']}"
            if a.get("檢定"):
                self._add("技能", a["檢定"], "檢定", where, a["檢定"], a)
            self._effects(a.get("成功效果"), where, a)
            self._effects(a.get("失敗效果"), where, a)

    def kinds_of(self, name):
        return sorted({k for (k, n) in self.index if n == name})

    def givers(self, kind, name):
        return sorted({w.split("#")[0] for role, w, *_ in self.index.get((kind, name), []) if role in GIVE_ROLES})

    def needers(self, kind, name):
        return sorted({w.split("#")[0] for role, w, *_ in self.index.get((kind, name), []) if role == "需要"})


# ───────────────────────── 顯示 ─────────────────────────

def short(ids, limit=8):
    ids = list(ids)
    return "、".join(ids[:limit]) + (f"…等 {len(ids)} 個" if len(ids) > limit else "") if ids else "—"


def loc(row):
    return f"{row['_file']}:{row['_line']}"


def event_gives(c, eid):
    """事件（含選項）給的東西：[(種類, 名稱)]。"""
    out = []
    for (kind, name), hits in c.index.items():
        if kind in ("標記", "道具", "專長", "稱號", "部屬", "計數", "殘疾", "身分", "船") and any(w.split("#")[0] == eid and role in GIVE_ROLES for role, w, *_ in hits):
            out.append((kind, name))
    return sorted(out)


def event_line(c, eid):
    e = c.events[eid]
    tags = [e["階段"] + (f"／{e['重心']}" if e.get("重心") else ""), f"權{e['權重']}", "一次" if e.get("只發生一次") == "是" else "可重複"]
    if e.get("_encounter"):
        tags.append(f"遭遇:{e.get('對象')}")
    gives = [f"{k}:{n}" for k, n in event_gives(c, eid) if k != "計數" or True]
    nxt = sorted({x for k, n in event_gives(c, eid) if k == "標記" for x in c.needers("標記", n) if x != eid})
    parts = [f"{eid} {e['標題']}〔{'・'.join(tags)}〕"]
    if e.get("條件"):
        parts.append("條件 " + e["條件"])
    if gives:
        parts.append("給 " + short(gives, 6))
    if nxt:
        parts.append("接 " + short(nxt, 6))
    return "｜".join(parts)


def show_event(c, eid):
    e = c.events[eid]
    s = next((x for x in c.series if x["系列"] == e["_series"]), None)
    print(f"{eid}〈{e['標題']}〉 系列 {e['_series']}{'（' + s['名稱'] + '）' if s else ''}  {loc(e)}")
    print(f"  階段 {e['階段']}｜重心 {e.get('重心') or '不限'}｜權重 {e['權重']}｜只發生一次 {e.get('只發生一次')}")
    print(f"  條件 {e.get('條件') or '—'}")
    if e.get("對象"):
        print(f"  對象 {e['對象']}｜得到 {e.get('得到') or '—'}｜失去 {e.get('失去') or '—'}")
    print(f"  內容 {e['內容']}")
    for o in c.options.get(eid, []):
        chk = f"{o['檢定']} {o['難度']}" if o.get("檢定") else "不檢定"
        print(f"  #{o['序號']} {o['選項']}〔{chk}〕{('條件 ' + o['條件']) if o.get('條件') else ''}  {loc(o)}")
        print(f"     成功 {o.get('成功效果') or '—'}｜{o.get('成功文字')}")
        if o.get("檢定") or o.get("失敗效果") or o.get("失敗文字"):
            print(f"     失敗 {o.get('失敗效果') or '—'}｜{o.get('失敗文字')}")
    if eid in c.targets:
        t = c.targets[eid]
        print(f"  掛對象 {t['對象']}｜得到 {t.get('得到') or '—'}｜失去 {t.get('失去') or '—'}｜不用 {t.get('不用') or '—'}｜比試 {t.get('比試') or '—'}  {loc(t)}")
    needs = [(k, n) for (k, n), hits in c.index.items() if k in ("標記", "道具", "專長", "稱號", "部屬", "計數") and any(w.split("#")[0] == eid and role == "需要" for role, w, *_ in hits)]
    before = [f"{k}:{n} ← {short([g for g in c.givers(k, n) if g != eid], 5)}" for k, n in sorted(needs)]
    after = [f"{k}:{n} → {short([x for x in c.needers(k, n) if x != eid], 5)}" for k, n in event_gives(c, eid) if [x for x in c.needers(k, n) if x != eid]]
    if before:
        print("  前因 " + "；".join(before))
    if after:
        print("  後果 " + "；".join(after))


def show_name(c, name):
    found = False
    for g in c.glossary:
        if g["名稱"] == name:
            found = True
            extra = "｜".join(f"{k} {g[k]}" for k in ("加成", "消耗", "欄位", "稀有度", "詛咒", "世界") if g.get(k))
            print(f"{g['類別']}「{name}」 {loc(g)}\n  {g['說明']}" + (f"\n  {extra}" if extra else ""))
    for label, rows, key in (("種族", c.races, "種族"), ("怪物", c.monsters, "名稱"), ("對象", c.beings, "名稱"), ("行為", c.actions, "行為"),
                             ("邪教", c.cults, "邪教"), ("人生重心", c.focus, "名稱"), ("職業", c.professions, "職業"), ("偉業", c.deeds, "名稱")):
        for r in rows:
            if r.get(key) == name or (label == "職業" and r.get("名號") == name):
                found = True
                print(f"{label}「{name}」 {loc(r)}\n  " + "｜".join(f"{k} {v}" for k, v in r.items() if not k.startswith("_") and v not in ("", None)))
    if name in (c.ranks or []):
        found = True
        print(f"社會階級「{name}」 第 {c.ranks.index(name)} 階（src/NewWorld.Rpg/SocialRank.cs）")
    return found


def print_refs(c, name, limit, code=True, docs=False):
    kinds = c.kinds_of(name)
    if not kinds and not code:
        return False
    for kind in kinds:
        hits = c.index[(kind, name)]
        by_role = collections.defaultdict(list)
        for role, where, token, f, line in hits:
            by_role[role].append((where, token, f, line))
        print(f"「{name}」（{kind}）共 {len(hits)} 處")
        for role, items in sorted(by_role.items(), key=lambda kv: -len(kv[1])):
            print(f"  {role} {len(items)}：")
            for where, token, f, line in items[:limit]:
                print(f"    {where:<16} {f}:{line}  {token}")
            if len(items) > limit:
                print(f"    …還有 {len(items) - limit} 處（加 --all 全列）")
    if code:
        hits = []
        for base in (ROOT / "src", ROOT / "godot"):
            for p in sorted(base.rglob("*.cs")):
                if {"obj", "bin"} & set(p.parts):
                    continue
                for n, line in enumerate(p.read_text(encoding="utf-8").splitlines(), 1):
                    if f'"{name}"' in line or f'"{name}:' in line or f':{name}"' in line:
                        hits.append(f"    {rel(p)}:{n}  {line.strip()[:110]}")
        if hits:
            print(f"「{name}」程式 {len(hits)} 處：")
            print("\n".join(hits[:limit] + ([f"    …還有 {len(hits) - limit} 處"] if len(hits) > limit else [])))
    if docs:
        for p in sorted((ROOT / "docs" / "design").glob("*.md")):
            for n, line in enumerate(p.read_text(encoding="utf-8").splitlines(), 1):
                if name in line:
                    print(f"    {rel(p)}:{n}  {line.strip()[:110]}")
    return bool(kinds)


# ───────────────────────── 指令 ─────────────────────────

def cmd_find(c, a):
    q = a.query
    n = 0
    def out(kind, key, where, text=""):
        nonlocal n
        n += 1
        if n <= a.limit:
            print(f"{kind:<4} {key:<14} {where}  {text}")
    for s in c.series:
        if q in s["系列"] or q in s["名稱"] or q in s["說明"]:
            out("系列", s["系列"], loc(s), f"{s['名稱']}：{s['說明']}")
    for eid, e in c.events.items():
        if q in eid or q in e["標題"] or (a.text and q in e.get("內容", "")):
            out("事件", eid, loc(e), e["標題"])
    if a.text:
        for eid, opts in c.options.items():
            for o in opts:
                if any(q in o.get(k, "") for k in ("選項", "成功文字", "失敗文字")):
                    out("選項", f"{eid}#{o['序號']}", loc(o), o["選項"])
    for g in c.glossary:
        if q in g["名稱"] or (a.text and q in g.get("說明", "")):
            out(g["類別"], g["名稱"], loc(g), g.get("說明", "")[:40])
    for label, rows, key in (("種族", c.races, "種族"), ("怪物", c.monsters, "名稱"), ("對象", c.beings, "名稱"), ("行為", c.actions, "行為"),
                             ("邪教", c.cults, "邪教"), ("重心", c.focus, "名稱"), ("偉業", c.deeds, "名稱")):
        for r in rows:
            if q in r.get(key, ""):
                out(label, r[key], loc(r))
    for p in c.professions:
        if q in p.get("職業", "") or q in p.get("名號", ""):
            out("職業", f"{p['職業']}:{p['名號']}", loc(p), f"門檻 {p.get('門檻') or '—'}")
    for rank in c.ranks or []:
        if q in rank:
            out("身分", rank, "src/NewWorld.Rpg/SocialRank.cs")
    for (kind, name) in sorted(c.index):
        if kind in ("標記", "計數") and q in name:
            out(kind, name, f"{len(c.index[(kind, name)])} 處", "（refs 看細節）")
    if n > a.limit:
        print(f"…共 {n} 筆，只列前 {a.limit} 筆（--limit 調整）")
    if n == 0:
        print(f"找不到「{q}」。")
    return 0


def cmd_show(c, a):
    q = a.query
    if q in c.events:
        show_event(c, q)
        return 0
    s = next((x for x in c.series if x["系列"] == q), None)
    if s:
        return cmd_series(c, a)
    if show_name(c, q):
        print_refs(c, q, a.limit if not a.all else 10 ** 9, code=False)
        return 0
    if print_refs(c, q, a.limit if not a.all else 10 ** 9, code=True):
        return 0
    print(f"找不到「{q}」；試試 find。")
    return 1


def cmd_refs(c, a):
    found = print_refs(c, a.query, a.limit if not a.all else 10 ** 9, code=True, docs=a.docs)
    show_name(c, a.query) if not found else None
    return 0


def cmd_series(c, a):
    code = getattr(a, "query", None)
    count = collections.Counter(e["_series"] for e in c.events.values())
    if not code:
        for s in c.series:
            print(f"{s['系列']:<5} {s['名稱']:<14} {count.get(s['系列'], 0):>3} 個  批次 {s['批次']}  第 {s['章節']} 章  {s['說明']}")
        return 0
    s = next((x for x in c.series if x["系列"] == code), None)
    if not s:
        print(f"沒有系列「{code}」。")
        return 1
    print(f"{s['系列']} {s['名稱']}（批次 {s['批次']}，第 {s['章節']} 章）：{s['說明']}")
    for eid, e in c.events.items():
        if e["_series"] == code:
            print("  " + event_line(c, eid))
    return 0


def problems(c):
    """快速檢查；回傳 [說明]。"""
    out = []
    # 人-2（2026-12-30）：「結識:」的關係要是遊戲認得的（之前寫了「欠你人情的人」，遊戲一開就當掉，這裡卻沒擋）。
    relations = {"朋友", "摯友", "對手", "宿敵", "戀人", "導師", "學生", "恩人", "欠你人情", "效忠", "後宮"}
    for eid, opts in c.options.items():
        for o in opts:
            for col in ("成功效果", "失敗效果"):
                for eff in (o.get(col) or "").split(";"):
                    if eff.startswith("結識:") and eff[3:].split(":")[0] not in relations:
                        out.append(f"{eid} 選項 {o.get('序號')}：「{eff}」的關係不存在，可用：{'、'.join(sorted(relations))}")
    # 15-1（2026-12-30）：不同的事件不要同一個標題（同一件事的版本「原編號·2」可以同名），不然玩家以為同一件事又來了一次。
    titles = collections.defaultdict(set)
    for eid, e in c.events.items():
        titles[e["標題"]].add(eid.split("·")[0])
    for title, ids in sorted(titles.items()):
        if len(ids) > 1:
            out.append(f"標題〈{title}〉給了不同的事件：{'、'.join(sorted(ids))}（同一件事的版本才用同一個標題）")
    folders = set(c.folders)
    registered = {s["系列"]: s for s in c.series}
    if not c.series:
        out.append("config/rpg/events/series.csv 不存在或是空的")
    batch_to = {}
    for s in c.series:
        if s["系列"] not in folders:
            out.append(f"series.csv：系列「{s['系列']}」沒有資料夾")
        for b in s["批次"].split("|"):
            if b in batch_to:
                out.append(f"series.csv：批次「{b}」同時登錄在 {batch_to[b]} 與 {s['系列']}")
            batch_to[b] = s["系列"]
    for f in folders - set(registered):
        out.append(f"config/rpg/events/{f}/ 沒有登錄在 series.csv")
    for eid, e in c.events.items():
        if eid.startswith("重複:"):
            out.append(f"{eid[3:]}：事件編號重複")
            continue
        b = batch_of(eid)
        if batch_to.get(b) != e["_series"]:
            out.append(f"{loc(e)}：{eid} 的批次「{b}」登錄在 {batch_to.get(b) or '（沒登錄）'}，卻放在 {e['_series']}")
        if e["階段"] not in STAGES:
            out.append(f"{loc(e)}：{eid} 的階段「{e['階段']}」不對")
        if not e.get("_encounter") and not c.options.get(eid):
            out.append(f"{loc(e)}：{eid} 沒有選項")
    for eid, opts in c.options.items():
        if eid not in c.events:
            out.append(f"{loc(opts[0])}：選項的事件 {eid} 不存在")
            continue
        seen = set()
        for o in opts:
            if o["_series"] != c.events[eid]["_series"]:
                out.append(f"{loc(o)}：{eid} 的選項放在 {o['_series']}，事件在 {c.events[eid]['_series']}")
            if o["序號"] in seen:
                out.append(f"{loc(o)}：{eid} 的選項序號 {o['序號']} 重複")
            seen.add(o["序號"])
    for eid, t in c.targets.items():
        if eid not in c.events:
            out.append(f"{loc(t)}：對象的事件 {eid} 不存在")
    seen = set()
    for g in c.glossary:
        if g["類別"] != g["_cat_file"]:
            out.append(f"{loc(g)}：類別「{g['類別']}」和檔名 {g['_cat_file']}.csv 不一致")
        if (g["類別"], g["名稱"]) in seen:
            out.append(f"{loc(g)}：{g['類別']}「{g['名稱']}」重複")
        seen.add((g["類別"], g["名稱"]))
    # 名詞要存在（和 C# 載入檢查同一批前綴）。
    for kind in ("道具", "專長", "特質", "稱號", "部屬", "殘疾"):
        for (k, name), hits in c.index.items():
            if k == kind and (kind, name) not in c.terms and not (kind == "殘疾" and name == "任何") and "{" not in name:
                role, where, token, f, line = hits[0]
                out.append(f"{f}:{line}：{where} 的「{token}」——{kind}「{name}」不在 glossary/{kind}.csv")
    # 參-20 可達性（同 ContentReach：只看需要的標記、道具、專長、稱號、部屬、計數）。
    for name, lst in (("CodeFlags", c.code_flags), ("CodeCounters", c.code_counters)):
        if lst is None:
            out.append(f"讀不到 ContentReach.cs 的 {name}（tools/content.py 的格式要跟著改）")
    code = {"標記": set(c.code_flags or []), "計數": set(c.code_counters or [])}
    for (kind, name), hits in c.index.items():
        if kind not in ("標記", "道具", "專長", "稱號", "部屬", "計數") or name in code.get(kind, set()):
            continue
        need = [h for h in hits if h[0] == "需要"]
        if not need:
            continue
        givers = {w.split("#")[0] for role, w, *_ in hits if role in GIVE_ROLES}
        for role, where, token, f, line in need:
            eid = where.split("#")[0]
            if eid not in c.events:
                continue
            if not givers:
                out.append(f"{f}:{line}：{where} 要「{kind}:{name}」，沒有任何事件給")
            elif kind == "標記" and givers == {eid} and ("#" not in where or c.events[eid].get("只發生一次") == "是"):
                out.append(f"{f}:{line}：{where} 要的「標記:{name}」只有同一個事件給")
    # 職-6：職業看的計數要是事件或程式用到的計數。
    known = {n for (k, n) in c.index if k == "計數"} | set(c.code_counters or [])
    for p in c.professions:
        if p.get("計數") and p["計數"] not in known:
            out.append(f"{loc(p)}：{p['職業']} 的計數「{p['計數']}」沒有任何事件或程式用到")
    # 參-7 禁用詞（同 EventStyle：事件與選項的每一欄）。
    words = [b["詞"] for b in c.banned]
    for eid, e in c.events.items():
        rows = ([] if e.get("_encounter") else [e]) + c.options.get(eid, [])
        for r in rows:
            text = "，".join(v for k, v in r.items() if not k.startswith("_") and isinstance(v, str))
            for w in words:
                if w in text:
                    out.append(f"{loc(r)}：{eid} 用了禁用詞「{w}」")
    return out


def cmd_check(c, a):
    found = problems(c)
    stale = catalog_diff(c)
    if stale:
        found.append(f"docs/catalog/ 和內容不同步（{len(stale)} 個檔）：跑 python3 tools/content.py catalog")
    for p in found:
        print("✗ " + p)
    if found:
        print(f"共 {len(found)} 個問題。")
        return 1
    print(f"✓ 內容檢查通過：{len(c.series)} 個系列、{len(c.events)} 個事件、{sum(len(v) for v in c.options.values())} 個選項、{len(c.glossary)} 個名詞；目錄已同步。")
    return 0


# ───────────────────────── 目錄 ─────────────────────────

HEAD = "<!-- 由 tools/content.py catalog 產生，請勿手改；內容改了就重跑。 -->\n"


def md_cell(s):
    """表格的格子：| 跳脫成 \\|（GitHub 顯示成 |），換行改空白。"""
    return (s or "").replace("|", "\\|").replace("\n", " ")


def gloss_table(c, cat, cols):
    rows = [g for g in c.glossary if g["類別"] == cat]
    lines = [f"| 名稱 | {' | '.join(cols)} | 誰給 | 誰要 |", "|" + "---|" * (len(cols) + 3)]
    for g in rows:
        kind = cat if cat in ("道具", "專長", "特質", "稱號", "部屬", "殘疾") else None
        give = short(c.givers(kind, g["名稱"]), 5) if kind else "—"
        need = short(sorted({w.split("#")[0] for role, w, *_ in c.index.get((kind, g["名稱"]), []) if role in NEED_ROLES}), 5) if kind else "—"
        lines.append(f"| {g['名稱']} | " + " | ".join(md_cell(g.get(k, "")) for k in cols) + f" | {give} | {need} |")
    return lines


def build_catalog(c):
    files = {}
    count = collections.Counter(e["_series"] for e in c.events.values())
    opt_count = collections.Counter(o["_series"] for opts in c.options.values() for o in opts)
    cats = collections.Counter(g["類別"] for g in c.glossary)
    idx = [HEAD + "# 內容目錄（參-22）", "",
           "要找或要改遊戲內容時：先看這頁，再開對應的目錄檔；細節用查詢工具，不要整份讀 `config/rpg/` 的檔案。", "",
           "```bash",
           "python3 tools/content.py find 關鍵字      # 找名稱、編號、標題（--text 連內文）",
           "python3 tools/content.py show 編號或名稱   # 事件＋選項＋前因後果，或名詞＋誰給誰要（附檔案:行號）",
           "python3 tools/content.py refs 名稱        # 改名、改數值前看影響範圍（事件、名詞、程式）",
           "python3 tools/content.py check           # 改完檢查（CI 也跑）；目錄要重產就跑 catalog",
           "```", "",
           f"共 {len(c.events)} 個事件、{sum(opt_count.values())} 個選項、{len(c.glossary)} 個名詞、{len(c.monsters)} 種怪物、{len(c.beings)} 種對象、{len(c.races)} 個種族。", "",
           "## 事件線（`config/rpg/events/系列/`，登錄在 series.csv）", "",
           "| 系列 | 名稱 | 事件 | 選項 | 批次 | 章 | 說明 |", "|---|---|---|---|---|---|---|"]
    for s in c.series:
        idx.append(f"| [{s['系列']}](事件/{s['系列']}.md) | {s['名稱']} | {count.get(s['系列'], 0)} | {opt_count.get(s['系列'], 0)} | {md_cell(s['批次'])} | {s['章節']} | {md_cell(s['說明'])} |")
    idx += ["", "## 其他目錄", "",
            "| 目錄 | 內容 | 設定檔 |", "|---|---|---|",
            f"| [名詞](名詞.md) | {'、'.join(f'{k} {v}' for k, v in cats.most_common())} | `config/rpg/glossary/類別.csv` |",
            f"| [種族](種族.md) | {len(c.races)} 族的加值、特長、傾向 | `races.csv`、`race_text.csv` |",
            f"| [怪物與對象](怪物與對象.md) | 怪物 {len(c.monsters)}、對象 {len(c.beings)} | `monsters.csv`、`beings.csv` |",
            f"| [社會階級](社會階級.md) | {len(c.ranks or [])} 階與群組、依身分換的文字 | `SocialRank.cs`、`rank_text.csv` |",
            f"| [職業](職業.md) | 各職業的名號與門檻 | `professions.csv` |",
            f"| [偉業](偉業.md) | {len(c.deeds)} 個偉業 | `LifeSession.Deeds.cs` |",
            f"| [行為、邪教與人生重心](其他設定.md) | 行為 {len(c.actions)}、邪教 {len(c.cults)}、重心 {len(c.focus)} | `actions.csv`、`cults.csv`、`focus.csv` |",
            f"| [標記與計數](標記與計數.md) | 每個標記、計數由誰給、誰要（改名前必看） | 事件效果與條件 |", ""]
    files["00_目錄.md"] = "\n".join(idx)

    for s in c.series:
        lines = [HEAD + f"# {s['系列']} {s['名稱']}", "", f"批次 {s['批次']}｜企劃書第 {s['章節']} 章｜{s['說明']}", "",
                 f"檔案：`config/rpg/events/{s['系列']}/`。一行一個事件：編號 標題〔階段・權重・次數〕｜條件｜給（選項會給的東西）｜接（要它給的標記的事件）。", ""]
        for eid, e in c.events.items():
            if e["_series"] == s["系列"]:
                lines.append("- " + event_line(c, eid).replace("\n", " ").replace("｜", " ｜ "))
        files[f"事件/{s['系列']}.md"] = "\n".join(lines) + "\n"

    g = [HEAD + "# 名詞（`config/rpg/glossary/類別.csv`）", "", "誰給、誰要＝事件編號（含選項、遭遇、種族特長、馴服）。", ""]
    layout = {"道具": ["欄位", "稀有度", "加成", "詛咒", "世界", "市集"], "專長": ["加成"], "特質": ["稀有度", "加成"], "稱號": ["加成"],
              "部屬": ["加成"], "技能": ["說明"], "屬性": ["說明"], "殘疾": ["加成"], "血脈": ["加成"], "邪神": ["說明"], "船": ["加成"]}
    for cat, _ in cats.most_common():
        g += [f"## {cat}（{cats[cat]}）", ""] + gloss_table(c, cat, layout.get(cat, ["說明"])) + [""]
    files["名詞.md"] = "\n".join(g)

    r = [HEAD + "# 種族（`config/rpg/races.csv`、`race_text.csv`）", "", "| 種族 | 加值 | 特長 | 出生計數 | 傾向 | 文字鍵 |", "|---|---|---|---|---|---|"]
    keys = collections.defaultdict(list)
    for t in c.race_text:
        keys[t["種族"]].append(t["鍵"])
    for x in c.races:
        r.append(f"| {x['種族']} | {md_cell(x.get('加值'))} | {x.get('特長')} | {md_cell(x.get('出生計數'))} | {md_cell(x.get('傾向'))} | {'、'.join(keys.get(x['種族'], [])) or '—'} |")
    files["種族.md"] = "\n".join(r) + "\n"

    m = [HEAD + "# 怪物與對象（`config/rpg/monsters.csv`、`beings.csv`）", "", "## 怪物", "",
         "| 名稱 | 類型 | 龍等級 | 棲地 | 挑戰 | 戰力 | 會說話 | 馴服 | 得到 | 失去 |", "|---|---|---|---|---|---|---|---|---|---|"]
    for x in c.monsters:
        m.append(f"| {x['名稱']} | {x.get('類型')} | {x.get('龍等級') or '—'} | {md_cell(x.get('棲地'))} | {x.get('挑戰')} | {x.get('戰力')} | {x.get('會說話')} | {x.get('馴服') or '—'} | {md_cell(x.get('得到'))} | {md_cell(x.get('失去'))} |")
    m += ["", "## 對象（遭遇與劇情事件的人）", "", "| 名稱 | 戰力 | 地位 | 惡人 | 敵意 | 不可 | 得到 | 失去 | 用到的事件 |", "|---|---|---|---|---|---|---|---|---|"]
    for x in c.beings:
        users = sorted({w for role, w, *_ in c.index.get(("對象", x["名稱"]), [])})
        m.append(f"| {x['名稱']} | {x.get('戰力')} | {x.get('地位')} | {x.get('惡人') or '—'} | {x.get('敵意') or '—'} | {md_cell(x.get('不可'))} | {md_cell(x.get('得到'))} | {md_cell(x.get('失去'))} | {short(users, 4)} |")
    files["怪物與對象.md"] = "\n".join(m) + "\n"

    k = [HEAD + "# 社會階級（`src/NewWorld.Rpg/SocialRank.cs`、`config/rpg/rank_text.csv`）", "",
         "由低到高：" + " → ".join(c.ranks or []), ""]
    for name, members in c.rank_groups.items():
        k.append(f"- 群組「{name}」：{'、'.join(members)}")
    text_keys = collections.defaultdict(list)
    for t in c.rank_text:
        text_keys[t["鍵"]].append(t["身分"])
    same = collections.defaultdict(list)
    for key, v in text_keys.items():
        same[tuple(v)].append(key)
    k += ["", "依身分換的文字（rank_text.csv，態-14）：", ""] + [f"- {'、'.join(keys)}：{'、'.join(v)}" for v, keys in same.items()]
    k += ["", "條件用 `身分=…`、效果用 `身分:…`（升到）／`降為:…`；用到各身分的事件數：", ""]
    for rank in (c.ranks or []):
        users = {w.split('#')[0] for role, w, token, *_ in c.index.get(("值", rank), []) + c.index.get(("身分", rank), []) if token.startswith(("身分", "降為"))}
        k.append(f"- {rank}：{len(users)} 個事件")
    files["社會階級.md"] = "\n".join(k) + "\n"

    p = [HEAD + "# 職業（`config/rpg/professions.csv`，職-6）", ""]
    if c.professions:
        p += ["| 職業 | 階 | 名號 | 門檻 | 計數 | 取得 |", "|---|---|---|---|---|---|"]
        for x in c.professions:
            p.append(f"| {x['職業']} | {x.get('階')} | {x['名號']} | {x.get('門檻') or '—'} | {x.get('計數') or '—'} | {md_cell(x.get('取得')) or '—'} |")
    else:
        p.append("（還沒有 professions.csv；各職業的名號與門檻寫在程式裡。）")
    files["職業.md"] = "\n".join(p) + "\n"

    d = [HEAD + "# 偉業（`src/NewWorld.Rpg/LifeSession.Deeds.cs`，業-4）", "", "| 偉業 | 寫進史書 | 史書寫法 | 條件（程式） |", "|---|---|---|---|"]
    for x in c.deeds:
        d.append(f"| {x['名稱']} | {'是' if x['史書'] else '—'} | {md_cell(x['寫法']) or '—'} | `{md_cell(x['條件'])[:120]}` |")
    files["偉業.md"] = "\n".join(d) + "\n"

    o = [HEAD + "# 行為、邪教與人生重心", "", "## 行為（`actions.csv`，行-）", "", "| 行為 | 選項 | 場合 | 檢定 | 對抗 | 違背 |", "|---|---|---|---|---|---|"]
    for x in c.actions:
        o.append(f"| {x['行為']} | {md_cell(x.get('選項'))} | {x.get('場合')} | {x.get('檢定')} {x.get('難度')} | {x.get('對抗') or '—'} | {x.get('違背') or '—'} |")
    o += ["", "## 邪教（`cults.csv`，教-）", "", "| 邪教 | 邪神 | 教派名 | 專長 |", "|---|---|---|---|"]
    for x in c.cults:
        o.append(f"| {x['邪教']} | {x.get('邪神')} | {x.get('教派名')} | {x.get('專長')} |")
    o += ["", "## 人生重心（`focus.csv`，時-5）", "", "| 名稱 | 收入 | 適用身分 | 說明 |", "|---|---|---|---|"]
    for x in c.focus:
        o.append(f"| {x['名稱']} | {x.get('收入下限')}～{x.get('收入上限')} | {x.get('適用身分') or '不限'} | {md_cell(x.get('說明'))} |")
    files["其他設定.md"] = "\n".join(o) + "\n"

    f = [HEAD + "# 標記與計數", "", "改名、刪除或改條件前看這裡（或 `refs 名稱`）。〔程式〕＝程式直接給（ContentReach.cs）。", "",
         "## 標記", "", "| 標記 | 誰給 | 誰要 | 誰排除 | 誰移除 |", "|---|---|---|---|---|"]
    def roles(kind, name, rs):
        return short(sorted({w.split("#")[0] for role, w, *_ in c.index.get((kind, name), []) if role in rs}), 6)
    for kind, title, cols in (("標記", "標記", None), ("計數", "計數", None)):
        names = sorted({n for (kk, n) in c.index if kk == kind})
        if kind == "計數":
            f += ["", "## 計數", "", "| 計數 | 誰加 | 誰減 | 誰判斷 |", "|---|---|---|---|"]
        for n in names:
            tag = "〔程式〕" if n in set((c.code_flags if kind == "標記" else c.code_counters) or []) else ""
            if kind == "標記":
                f.append(f"| {n}{tag} | {roles(kind, n, {'給'})} | {roles(kind, n, {'需要'})} | {roles(kind, n, {'排除'})} | {roles(kind, n, {'移除'})} |")
            else:
                f.append(f"| {n}{tag} | {roles(kind, n, {'加'})} | {roles(kind, n, {'減'})} | {roles(kind, n, {'需要', '判斷'})} |")
    files["標記與計數.md"] = "\n".join(f) + "\n"
    return {k: (v if v.endswith("\n") else v + "\n") for k, v in files.items()}


def catalog_diff(c):
    want = build_catalog(c)
    have = {p.relative_to(CATALOG).as_posix(): p.read_text(encoding="utf-8") for p in CATALOG.rglob("*.md")} if CATALOG.exists() else {}
    return sorted(k for k in set(want) | set(have) if want.get(k) != have.get(k))


def cmd_catalog(c, a):
    stale = catalog_diff(c)
    if a.check:
        for k in stale:
            print("✗ docs/catalog/" + k)
        print("✓ 目錄已同步" if not stale else f"共 {len(stale)} 個檔不同步：跑 python3 tools/content.py catalog")
        return 1 if stale else 0
    want = build_catalog(c)
    for k in stale:
        path = CATALOG / k
        if k in want:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(want[k], encoding="utf-8")
        else:
            path.unlink()
    print(f"docs/catalog/：更新 {len(stale)} 個檔（共 {len(want)} 個）。")
    return 0


def cmd_talents(c, a):
    """賦-6：每個天賦在幾個事件裡派得上用場（手寫的天賦選項＋標籤帶出的行為），另列專屬事件（事件條件寫著它）。"""
    count = collections.Counter()
    own = collections.Counter()
    names = [g["名稱"] for g in c.glossary if g["類別"] == "特質"] + [g["名稱"] for g in c.glossary if g["類別"] == "專長"]
    abilities = {"力量", "敏捷", "體質", "智力", "感知", "魅力"}
    skills = sorted(({r["檢定"] for rows in c.options.values() for r in rows if r.get("檢定")} | {a["檢定"] for a in c.talent_actions}) - abilities)
    kinds = {m["名稱"]: m.get("類型", "") for m in c.monsters}
    prefixes = ("天賦:", "特質:", "專長:", "熟練:", "專精:")
    for eid, rows in c.options.items():
        for r in rows:
            for cond in (r.get("條件") or "").split(";"):
                for prefix in prefixes:
                    if cond.startswith(prefix):
                        for n in cond[len(prefix):].split("|"):
                            count[n] += 1
    for eid, e in c.events.items():
        for cond in (e.get("條件") or "").split(";"):
            for prefix in prefixes:
                if cond.startswith(prefix):
                    for n in cond[len(prefix):].split("|"):
                        own[n] += 1
    tagged = collections.Counter()
    for eid, rows in c.tags.items():
        for r in rows:
            tagged[r["標籤"]] += 1
    for eid, e in c.events.items():
        target = e.get("對象") or c.targets.get(eid, {}).get("對象", "")
        if target and kinds.get(target):
            tagged["動物" if kinds[target] == "野獸" else "怪物"] += 1
            if kinds[target] in ("不死", "魔族"):
                tagged["邪物"] += 1
    for a in c.talent_actions:
        for n in a["天賦"].split("|"):
            count[n] += tagged[a["標籤"]]
    rows = [(count[n], own[n], n) for n in dict.fromkeys(names + skills)]
    print("選項  專屬  天賦")
    for n_, o_, name in sorted(rows):
        print(f"{n_:4d}  {o_:4d}  {name}")
    print(f"標籤：" + "、".join(f"{k} {v}" for k, v in tagged.most_common()))
    return 0


def cmd_marks(c, a):
    """線-9：給了卻沒有任何事件接的標記（沒有條件看它、程式也沒用到）。"""
    code = "\n".join(p.read_text(encoding="utf-8") for p in sorted((ROOT / "src" / "NewWorld.Rpg").glob("*.cs")))
    dead = []
    for (kind, name), hits in sorted(c.index.items()):
        if kind != "標記":
            continue
        roles = {role for role, *_ in hits}
        if "給" not in roles or roles & {"需要", "排除"} or f'"{name}"' in code:
            continue
        givers = sorted({w.split("#")[0] for role, w, *_ in hits if role == "給"})
        dead.append((name, givers))
    for name, givers in dead:
        print(f"標記:{name}　給的：{'、'.join(givers[:6])}{'…' if len(givers) > 6 else ''}")
    print(f"共 {len(dead)} 個標記給了卻沒有事件接（也沒有程式用到）。")
    return 0


# 時-27（2026-12-27 遊玩反饋第 25 條：「帶著戀人遠走」卻還在原地）：文字說了，效果就要真的做。
PROMISES = [
    ("搬家", r"(搬到|搬去|遷到|移居|落了腳|遠走他鄉|遠走高飛|離開了家鄉|離開了故鄉|搬了家|連夜離開了村子)", ("遷居", "降為", "開拓")),
    ("從軍", r"(報名從軍|被編進|入了伍|被拖去當兵|成了士兵)", ("標記:從軍", "身分:士兵", "標記:傭兵", "加入騎士團")),
    ("成婚", r"(成了婚|成了親|結了婚|嫁給了|娶了)", ("標記:已婚", "成婚", "配偶:")),
    ("通緝", r"(被通緝|懸賞你|貼出了你的畫像|你的畫像貼)", ("通緝",)),
]


def cmd_promises(c, a):
    """時-27：選項的文字說了搬家、從軍、成婚、被通緝，效果卻沒有做的。"""
    n = 0
    for eid, opts in c.options.items():
        for o in opts:
            for text_col, eff_col in (("成功文字", "成功效果"), ("失敗文字", "失敗效果")):
                text, eff = o.get(text_col) or "", o.get(eff_col) or ""
                if not text or text_col == "失敗文字" and not o.get("檢定"):
                    continue
                for name, pat, need in PROMISES:
                    if re.search(pat, text) and not any(x in eff for x in need):
                        n += 1
                        print(f"{name}　{eid}#{o['序號']}（{text_col[:2]}）{loc(o)}　{text[:40]}")
    print(f"共 {n} 處（有些是在說別人，看過再決定要不要補效果）。")
    return 0


def cmd_nocost(c, a):
    """15-1 第 8 點：要檢定、失敗卻沒有任何效果的選項（童年、少年的小事與本身就是失去的故事可以保留）。"""
    young, adult = [], []
    for eid, opts in c.options.items():
        stage = (c.events.get(eid) or {}).get("階段", "")
        for o in opts:
            if (o.get("檢定") or "").strip() and not (o.get("失敗效果") or "").strip():
                (young if stage in ("幼年", "少年", "少年起") else adult).append(f"{eid}#{o['序號']}〔{stage}〕{loc(o)}　{(o.get('失敗文字') or '（沒有失敗文字）')[:40]}")
    for line in adult + young:
        print(line)
    print(f"共 {len(adult) + len(young)} 個（成年以後 {len(adult)}、童年與少年 {len(young)}）。")
    return 0


# 參-24 銜接檢查器「開頭沒交代你為什麼在這裡」的同一套判斷（Coherence.cs），不用跑人生就能列出全部。
COMES_TO_YOU = ("上門", "來到", "找上", "登門", "敲門", "捎信", "送來", "傳來", "來找", "帶來", "貼著", "貼出", "家裡", "父親", "母親", "祖母", "祖父", "傳遍", "招人", "召集")


def cmd_openings(c, a):
    """15-1：第一句沒有「你」、也不是事情找上門、世界大事、家裡的事的事件（銜接檢查器只列遇到的，這裡列全部）。"""
    found = []
    for eid, e in c.events.items():
        text = (e.get("內容") or "").strip()
        first = re.split("[。！？]", text)[0]
        cond = e.get("條件") or ""
        if re.search(r"(^|;)(世界|瘟疫|時局|時局類|民怨)", cond):
            continue
        if "你" in first or first.startswith("{") or any(w in first for w in COMES_TO_YOU):
            continue
        found.append(f"{eid}〈{e.get('標題', '')}〉〔{e.get('階段', '')}〕　{first[:40]}")
    for line in found:
        print(line)
    print(f"共 {len(found)} 個。")
    return 0


def main(argv=None):
    ap = argparse.ArgumentParser(description="遊戲內容的查詢、影響範圍與目錄（參-22）")
    sub = ap.add_subparsers(dest="cmd", required=True)
    for name in ("find", "show", "refs"):
        p = sub.add_parser(name)
        p.add_argument("query")
        p.add_argument("--limit", type=int, default=40)
        p.add_argument("--all", action="store_true")
        p.add_argument("--text", action="store_true", help="find：連內文、選項文字、名詞說明也搜")
        p.add_argument("--docs", action="store_true", help="refs：也列出企劃書提到的行")
    p = sub.add_parser("series")
    p.add_argument("query", nargs="?")
    sub.add_parser("check")
    sub.add_parser("marks")
    sub.add_parser("promises")
    sub.add_parser("nocost")
    sub.add_parser("openings")
    sub.add_parser("talents")
    p = sub.add_parser("catalog")
    p.add_argument("--check", action="store_true")
    a = ap.parse_args(argv)
    c = Content()
    return {"find": cmd_find, "show": cmd_show, "refs": cmd_refs, "series": cmd_series, "check": cmd_check, "catalog": cmd_catalog, "marks": cmd_marks, "promises": cmd_promises, "nocost": cmd_nocost, "openings": cmd_openings, "talents": cmd_talents}[a.cmd](c, a)


if __name__ == "__main__":
    sys.exit(main())
