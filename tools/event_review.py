#!/usr/bin/env python3
"""參-8：事件逐一審核的說明卡（只讀，不修改任何檔案）。

把一批事件依時間軸排好（幼年→少年→成年；故事鏈連續排在一起），
並為每個事件寫出白話說明：何時出現、內容、每個選項的檢定與結果、
前因（哪個事件留下的記號讓它出現）與後果（它留下的記號會引出哪些事件）。

用法：
  python3 tools/event_review.py --batch G1             # 內建事件裡編號以 G1_ 開頭的，列出審核順序
  python3 tools/event_review.py --dir inbox/events/G2  # 收件匣裡的草稿，列出審核順序
  python3 tools/event_review.py --batch G1 --card 3    # 第 3 張說明卡（從 1 起算）
  python3 tools/event_review.py --batch G1 --card G1_025
"""
import argparse, csv, pathlib, re, sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
CONFIG = ROOT / "config" / "rpg"
STAGES = ["幼年", "少年", "少年起", "成年"]
STAGE_AGE = {"幼年": "3～7 歲", "少年": "8～15 歲", "少年起": "8 歲以後，神童也可能", "成年": "16 歲以後"}


def read(path):
    with open(path, encoding="utf-8", newline="") as f:
        return [r for r in csv.DictReader(f) if any(v.strip() for v in r.values())]


def split(s):
    return [x.strip() for x in (s or "").split(";") if x.strip()]


def needs(cond):
    """條件裡用到的記號：('標記'|'計數'|'道具'|'專長', 名稱)。"""
    out = []
    for c in split(cond):
        m = re.match(r"^(標記|道具|專長):(.+)$", c)
        if m:
            out.append((m.group(1), m.group(2)))
        m = re.match(r"^計數:([^<>=!]+)", c)
        if m:
            out.append(("計數", m.group(1)))
    return out


def gives(effect):
    out = []
    for e in split(effect):
        m = re.match(r"^(標記|道具|專長):(.+)$", e)
        if m:
            out.append((m.group(1), m.group(2)))
        m = re.match(r"^計數:([^+\-]+)[+\-]", e)
        if m:
            out.append(("計數", m.group(1)))
    return out


def say_cond(c):
    m = re.match(r"^(年齡|金幣|健康|善惡|善名|惡名)(>=|<=|!=|>|<|=)(-?\d+)$", c)
    if m:
        k, op, v = m.groups()
        if k == "善惡" and op == ">=":
            return f"好人限定（善惡 ≥ {v}）"
        if k == "善惡" and op == "<=":
            return f"壞人限定（善惡 ≤ {v}）"
        word = {">=": "以上", "<=": "以下", ">": "超過", "<": "不到", "=": "剛好", "!=": "不是"}[op]
        unit = {"年齡": " 歲", "金幣": " 金幣"}.get(k, "")
        return f"{k} {v}{unit}{word}" if op in (">=", "<=") else f"{k}{word} {v}{unit}"
    m = re.match(r"^(力量|敏捷|體質|智力|感知|魅力)(>=|<=|>|<|=)(\d+)$", c)
    if m:
        return f"{m.group(1)} {m.group(3)}{'以上' if m.group(2) == '>=' else m.group(2)}"
    m = re.match(r"^身分(!=|=)(.+)$", c)
    if m:
        return ("身分不是" if m.group(1) == "!=" else "身分是") + m.group(2).replace("|", "或")
    for p, t in [("熟練:", "「{}」至少熟練"), ("專精:", "「{}」專精"), ("無標記:", "還沒有記號「{}」"), ("標記:", "有記號「{}」"), ("無道具:", "沒有{}"), ("道具:", "持有{}"),
                 ("無專長:", "沒有專長「{}」"), ("專長:", "有專長「{}」"), ("世界:", "世界真的發生「{}」時"),
                 ("出身=", "出身是{}"), ("性別=", "性別是{}"), ("重心=", "人生重心是{}")]:
        if c.startswith(p):
            return t.format(c[len(p):].replace("|", "或"))
    m = re.match(r"^計數:(.+?)(>=|<=|=|>|<)(-?\d+)$", c)
    if m:
        return f"「{m.group(1)}」累積 {m.group(3)}{'以上' if m.group(2) == '>=' else m.group(2)}"
    return c


def say_effect(e):
    m = re.match(r"^(金幣|健康|健康上限|善名|惡名)([+\-]\d+)$", e)
    if m:
        return f"{m.group(1)} {m.group(2)}"
    m = re.match(r"^善惡([+\-]\d+)$", e)
    if m:
        return f"{'善' if m.group(1)[0] == '+' else '惡'} {m.group(1)[1:]}（隱藏）"
    m = re.match(r"^暗中惡行\+(\d+)$", e)
    if m:
        return f"暗中惡行 {m.group(1)}（可能曝光）"
    for p, t in [("熟練:", "「{}」提升一階"), ("移除標記:", "抹掉記號「{}」"), ("標記:", "留下記號「{}」"),
                 ("身分:", "身分提升為{}"), ("降為:", "身分跌落為{}"), ("失去道具:", "失去{}"), ("道具:", "得到道具「{}」"), ("專長:", "得到專長「{}」"), ("死亡:", "死亡（{}）")]:
        if e.startswith(p):
            return t.format(e[len(p):])
    m = re.match(r"^屬性:(.+)$", e)
    if m:
        return f"屬性 {m.group(1)}"
    m = re.match(r"^計數:(.+?)([+\-]\d+)$", e)
    if m:
        return f"「{m.group(1)}」{m.group(2)}"
    return e


def strip_markup(t):
    return re.sub(r"\[\[[^:\]]+:([^\]]+)\]\]", r"\1", t or "")


class Catalog:
    def __init__(self, events, options):
        self.events = {e["編號"]: e for e in events}
        self.options = {}
        for o in options:
            self.options.setdefault(o["事件"], []).append(o)
        self.need = {i: set(needs(e["條件"])) | {n for o in self.options.get(i, []) for n in needs(o["條件"])} for i, e in self.events.items()}
        self.trigger = {i: set(needs(e["條件"])) for i, e in self.events.items()}
        self.give = {i: {g for o in self.options.get(i, []) for g in gives(o["成功效果"]) + gives(o["失敗效果"])} for i in self.events}

    def causes(self, i):
        """前因：留下這個事件出現條件所需記號的其他事件。"""
        out = []
        for key in sorted(self.trigger[i]):
            src = [j for j in self.events if j != i and key in self.give[j]]
            if src:
                out.append((key, src))
        return out

    def effects(self, i):
        out = []
        for key in sorted(self.give[i]):
            dst = [j for j in self.events if j != i and key in self.need[j]]
            if dst:
                out.append((key, dst))
        return out


def order(cat, ids):
    ids = set(ids)
    link = {i: set() for i in ids}
    for i in ids:
        for _, src in cat.causes(i):
            for j in src:
                if j in ids:
                    link[i].add(j)
                    link[j].add(i)
    seen, units = set(), []
    for i in sorted(ids):
        if i in seen:
            continue
        comp, stack = [], [i]
        while stack:
            x = stack.pop()
            if x in seen:
                continue
            seen.add(x)
            comp.append(x)
            stack.extend(link[x] - seen)
        units.append(comp)

    def rank(i):
        return STAGES.index(cat.events[i]["階段"])

    def topo(comp):
        comp = set(comp)
        done, out = set(), []
        while len(out) < len(comp):
            ready = [i for i in comp - done
                     if all(j in done for _, src in cat.causes(i) for j in src if j in comp and j not in done and rank(j) <= rank(i))]
            ready = ready or list(comp - done)
            nxt = min(ready, key=lambda i: (rank(i), i))
            done.add(nxt)
            out.append(nxt)
        return out

    units = [topo(u) for u in units]
    units.sort(key=lambda u: (min(rank(i) for i in u), len(u) == 1, u[0]))
    return [(i, len(u) > 1, n + 1, len(u)) for u in units for n, i in enumerate(u)]


def card(cat, seq, pos):
    i, chained, step, total = seq[pos]
    e = cat.events[i]
    lines = [f"**第 {pos + 1}／{len(seq)} 個：{e['標題']}**（{i}）" + (f"　故事鏈第 {step}／{total} 段" if chained else "")]
    if chained and step == 1:
        chain = [seq[k][0] for k in range(pos, pos + total)]
        lines.append("- 整條故事鏈：" + " → ".join(f"{cat.events[j]['標題']}（{cat.events[j]['階段']}）" for j in chain))
    when = [f"{e['階段']}（{STAGE_AGE.get(e['階段'], '')}）"]
    if e["重心"]:
        when.append(f"人生重心選「{e['重心']}」時")
    when += [say_cond(c) for c in split(e["條件"])]
    lines.append("- 何時出現：" + "；".join(when) + ("；一生只發生一次" if e["只發生一次"] == "是" else ""))
    for key, src in cat.causes(i):
        lines.append(f"- 前因：記號「{key[1]}」來自 " + "、".join(f"{cat.events[j]['標題']}（{j}）" for j in src))
    lines.append(f"- 內容：{strip_markup(e['內容'])}")
    lines.append("- 選項：")
    for o in sorted(cat.options.get(i, []), key=lambda o: int(o["序號"])):
        head = f"  {o['序號']}. {o['選項']}"
        if o["條件"]:
            head += "【" + "；".join(say_cond(c) for c in split(o["條件"])) + "】"
        if o["檢定"]:
            head += f"　擲骰：{o['檢定']} 難度 {o['難度']}"
        lines.append(head)
        ok = "、".join(say_effect(x) for x in split(o["成功效果"]))
        lines.append(f"     {'成功' if o['檢定'] else '結果'}：{strip_markup(o['成功文字'])}" + (f"（{ok}）" if ok else ""))
        if o["檢定"]:
            bad = "、".join(say_effect(x) for x in split(o["失敗效果"]))
            lines.append(f"     失敗：{strip_markup(o['失敗文字']) or '（沒有文字）'}" + (f"（{bad}）" if bad else ""))
    for key, dst in cat.effects(i):
        lines.append(f"- 後果：記號「{key[1]}」會引出 " + "、".join(f"{cat.events[j]['標題']}（{j}）" for j in dst))
    return "\n".join(lines)


def main():
    ap = argparse.ArgumentParser()
    g = ap.add_mutually_exclusive_group(required=True)
    g.add_argument("--batch")
    g.add_argument("--dir")
    ap.add_argument("--card")
    a = ap.parse_args()
    # 參-21：事件依系列分資料夾（config/rpg/events/系列/）。
    events = [r for f in sorted((CONFIG / "events").glob("*/events.csv")) for r in read(f)]
    options = [r for f in sorted((CONFIG / "events").glob("*/event_options.csv")) for r in read(f)]
    if a.dir:
        d = pathlib.Path(a.dir)
        new_e = [r for f in sorted(d.glob("events_*.csv")) for r in read(f)]
        new_o = [r for f in sorted(d.glob("event_options_*.csv")) for r in read(f)]
        ids = [r["編號"] for r in new_e]
        events, options = events + new_e, options + new_o
    else:
        ids = [r["編號"] for r in events if r["編號"].startswith(a.batch + "_")]
    cat = Catalog(events, options)
    seq = order(cat, ids)
    if a.card is None:
        for n, (i, chained, step, total) in enumerate(seq, 1):
            print(f"{n:>3}. {i} {cat.events[i]['階段']} {cat.events[i]['標題']}" + (f"  〔鏈 {step}/{total}〕" if chained else ""))
        return 0
    pos = int(a.card) - 1 if a.card.isdigit() else [s[0] for s in seq].index(a.card)
    print(card(cat, seq, pos))
    return 0


if __name__ == "__main__":
    sys.exit(main())
