#!/usr/bin/env python3
"""介-30 場景小圖（第二版樣張）：逐點畫出 240×132 的索引色像素圖，輸出成 godot/Scripts/SceneArt.Data.cs。

每一格存的是「這是什麼」（天空第幾層、草、屋頂、窗……），顏色由調色盤決定：
白天／黃昏／夜晚 × 春夏秋冬 一共 12 套調色盤，所以同一張圖換調色盤就有日夜四季（冬天屋頂、草地變成雪）。
時局（戰火、瘟疫、饑荒）與霧在遊戲裡執行時再疊上去（SceneArt.cs）。

用法：python3 tools/scene_art.py [預覽圖資料夾]
"""
import base64
import random
import sys
import zlib
from pathlib import Path

from PIL import Image, ImageDraw

W, H = 240, 132

SLOTS = """
SKY0 SKY1 SKY2 SKY3 CLOUD CLOUD_SH STAR0 STAR1
MTN MTN_SH MTN_CAP HILL_FAR HILL_FAR_SH HILL HILL_SH
GRASS GRASS_HI GRASS_DK FIELD FIELD_DK PATH PATH_DK
WATER WATER_HI WATER_DK REFL
WOOD WOOD_DK PLASTER PLASTER_SH STONE STONE_HI STONE_DK
ROOF ROOF_DK ROOFTOP THATCH THATCH_DK THATCHTOP
WIN WIN_FRAME LANTERN
LEAF LEAF_HI LEAF_DK TRUNK
OUTLINE BANNER BANNER_DK SMOKE REED REED_DK ROPE
""".split()
S = {name: i for i, name in enumerate(SLOTS)}

# ── 調色盤 ──────────────────────────────────────────────

def hexc(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))

# 夏天白天的基本色。
BASE = {
    "SKY0": "#3d6fb6", "SKY1": "#5b8fd0", "SKY2": "#86b4e4", "SKY3": "#b9d8ef",
    "CLOUD": "#f4f6f8", "CLOUD_SH": "#c9d4e3",
    "STAR0": "#ffffff", "STAR1": "#ffffff",
    "MTN": "#7d8fb0", "MTN_SH": "#5f6f92", "MTN_CAP": "#e6edf5",
    "HILL_FAR": "#6f9a78", "HILL_FAR_SH": "#5a8466", "HILL": "#5f9a4e", "HILL_SH": "#4b7f3e",
    "GRASS": "#6aa84f", "GRASS_HI": "#93c96b", "GRASS_DK": "#4a8038",
    "FIELD": "#c9b45a", "FIELD_DK": "#a8923f", "PATH": "#b8976a", "PATH_DK": "#8f7150",
    "WATER": "#4f86b8", "WATER_HI": "#8fc0e6", "WATER_DK": "#35628f", "REFL": "#8fc0e6",
    "WOOD": "#9a6a42", "WOOD_DK": "#5e3c25", "PLASTER": "#e3d6b8", "PLASTER_SH": "#bfae8c",
    "STONE": "#9aa0a8", "STONE_HI": "#c3c8cf", "STONE_DK": "#6c727c",
    "ROOF": "#b0503a", "ROOF_DK": "#7c3426", "ROOFTOP": "#c96a4e",
    "THATCH": "#c9a35a", "THATCH_DK": "#94743a", "THATCHTOP": "#dcbc74",
    "WIN": "#2c3348", "WIN_FRAME": "#4a3424", "LANTERN": "#ffd27a",
    "LEAF": "#3f8a3e", "LEAF_HI": "#6fb35a", "LEAF_DK": "#2b6430", "TRUNK": "#5a3d28",
    "OUTLINE": "#1c1a26", "BANNER": "#b03a3a", "BANNER_DK": "#7a2424", "SMOKE": "#d8dbe2",
    "REED": "#8fa35a", "REED_DK": "#64773c", "ROPE": "#c9b48a",
}

SEASONS = {
    "春": {"GRASS": "#78b85a", "GRASS_HI": "#a6d77a", "GRASS_DK": "#558f3f", "LEAF": "#5aa24a", "LEAF_HI": "#f0b8c8",
          "LEAF_DK": "#3d7a3a", "FIELD": "#8fbf5a", "FIELD_DK": "#6f9f42", "HILL": "#6fa85a", "HILL_SH": "#5a8f48",
          "REED": "#9fbf62", "REED_DK": "#6f8f42"},
    "夏": {},
    "秋": {"GRASS": "#9a9a4a", "GRASS_HI": "#c2b25e", "GRASS_DK": "#76763a", "LEAF": "#c8702e", "LEAF_HI": "#e8b04a",
          "LEAF_DK": "#8f3f24", "FIELD": "#d9b24a", "FIELD_DK": "#b08a32", "HILL": "#8f8a48", "HILL_SH": "#736e3a",
          "HILL_FAR": "#8a8a62", "HILL_FAR_SH": "#72724f", "REED": "#b8a05a", "REED_DK": "#8a743c"},
    "冬": {"GRASS": "#e8eef5", "GRASS_HI": "#ffffff", "GRASS_DK": "#b9c6d6", "LEAF": "#3a5a4a", "LEAF_HI": "#f4f8fb",
          "LEAF_DK": "#26403a", "FIELD": "#e2e9f2", "FIELD_DK": "#c3cfdd", "HILL": "#dfe7f0", "HILL_SH": "#b4c2d3",
          "HILL_FAR": "#c9d5e2", "HILL_FAR_SH": "#a9b8ca", "ROOFTOP": "#f4f8fb", "THATCHTOP": "#f4f8fb",
          "PATH": "#c9c4bc", "PATH_DK": "#9a948a", "WATER": "#7f9fbf", "WATER_HI": "#c9dcef", "WATER_DK": "#5f7f9f",
          "REED": "#b9b49a", "REED_DK": "#8a8670", "MTN_CAP": "#ffffff", "MTN": "#93a2bd", "MTN_SH": "#71809e"},
}

SKIES = {
    "白天": {"SKY0": "#3d6fb6", "SKY1": "#5b8fd0", "SKY2": "#86b4e4", "SKY3": "#b9d8ef", "CLOUD": "#f4f6f8", "CLOUD_SH": "#c9d4e3"},
    "黃昏": {"SKY0": "#3a3a78", "SKY1": "#8a4f86", "SKY2": "#d9706a", "SKY3": "#f4b06a", "CLOUD": "#f7c9a2", "CLOUD_SH": "#b86a78"},
    "夜晚": {"SKY0": "#0b1030", "SKY1": "#141c48", "SKY2": "#1f2a5c", "SKY3": "#2c3a6e", "CLOUD": "#3a4674", "CLOUD_SH": "#28325c"},
}
# 天空、光源以外的顏色在黃昏、夜晚時乘上這個色調。
TINT = {"白天": (1.0, 1.0, 1.0), "黃昏": (1.0, 0.78, 0.66), "夜晚": (0.30, 0.36, 0.58)}
SKY_SLOTS = {"SKY0", "SKY1", "SKY2", "SKY3", "CLOUD", "CLOUD_SH", "STAR0", "STAR1"}
# 太陽、落日、月亮在遊戲裡執行時才畫（只畫在天空上，被山與房子擋住的部分自然看不到）。
SUN_COLORS = {"白天": "#fff3b0", "黃昏": "#ffb35a", "夜晚": "#f2efd8"}
TIMES = ["白天", "黃昏", "夜晚"]


def palette(time, season):
    colors = dict(BASE)
    colors.update(SEASONS[season])
    colors.update(SKIES[time])
    out = {}
    tr, tg, tb = TINT[time]
    for name in SLOTS:
        r, g, b = hexc(colors[name])
        if name not in SKY_SLOTS and name not in ("WIN", "LANTERN"):
            r, g, b = int(r * tr), int(g * tg), int(b * tb)
        out[name] = (min(255, r), min(255, g), min(255, b))
    sky = {k: hexc(v) for k, v in SKIES[time].items()}
    # 星星只在夜裡出現；其他時候和它所在的那層天空同色。
    out["STAR0"] = (230, 232, 255) if time == "夜晚" else sky["SKY0"]
    out["STAR1"] = (170, 180, 230) if time == "夜晚" else sky["SKY1"]
    # 窗戶：夜裡、黃昏亮燈；燈火的倒影只在暗下來時看得到。
    out["WIN"] = {"白天": hexc("#2c3348"), "黃昏": hexc("#f2b85a"), "夜晚": hexc("#ffd27a")}[time]
    out["LANTERN"] = {"白天": hexc("#e8c070"), "黃昏": hexc("#ffd27a"), "夜晚": hexc("#ffe08a")}[time]
    if time == "白天":
        out["REFL"] = out["WATER_HI"]
    else:
        out["REFL"] = hexc("#e8a04a") if time == "夜晚" else hexc("#f2c27a")
    return [out[name] for name in SLOTS]


# ── 畫圖工具 ─────────────────────────────────────────────

BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]


class Canvas:
    def __init__(self, seed):
        self.img = Image.new("L", (W, H), S["SKY0"])
        self.d = ImageDraw.Draw(self.img)
        self.px = self.img.load()
        self.rand = random.Random(seed)

    def set(self, x, y, slot):
        if 0 <= x < W and 0 <= y < H:
            self.px[x, y] = S[slot]

    def get(self, x, y):
        return SLOTS[self.px[x, y]]

    def rect(self, x0, y0, x1, y1, slot):
        self.d.rectangle([x0, y0, x1, y1], fill=S[slot])

    def poly(self, pts, slot):
        self.d.polygon(pts, fill=S[slot])

    def ellipse(self, x0, y0, x1, y1, slot):
        self.d.ellipse([x0, y0, x1, y1], fill=S[slot])

    def line(self, pts, slot, width=1):
        self.d.line(pts, fill=S[slot], width=width)

    def sky(self, bands):
        """bands：[(到第幾列為止, 層)]，層與層之間用 Bayer 抖色過渡。"""
        prev = 0
        for i, (end, slot) in enumerate(bands):
            for y in range(prev, end):
                for x in range(W):
                    self.set(x, y, slot)
            if i + 1 < len(bands):
                nxt = bands[i + 1][1]
                for y in range(max(0, end - 6), min(H, end + 6)):
                    t = (y - (end - 6) + 0.5) / 12.0
                    for x in range(W):
                        if BAYER[y % 4][x % 4] / 16.0 < t:
                            self.set(x, y, nxt)
                        else:
                            self.set(x, y, slot)
            prev = end

    def stars(self, count, y0, y1, slot):
        for _ in range(count):
            x, y = self.rand.randrange(W), self.rand.randrange(y0, y1)
            self.set(x, y, slot)

    def cloud(self, cx, cy, w, slot="CLOUD", shade="CLOUD_SH"):
        r = self.rand
        puffs = [(cx + dx, cy + r.randint(-2, 1), r.randint(4, 7)) for dx in range(-w // 2, w // 2 + 1, 5)]
        for x, y, rad in puffs:
            self.ellipse(x - rad, y - rad // 2 - 1, x + rad, y + rad // 2 + 1, shade)
        for x, y, rad in puffs:
            self.ellipse(x - rad + 1, y - rad // 2 - 2, x + rad - 1, y + rad // 2 - 1, slot)

    def ridge(self, y_of_x, slot, shade=None, top=None, below=H, cap=None, cap_level=0):
        """畫一條起伏的山稜：每一欄從 y_of_x(x) 畫到 below。
        shade＝背光面（往右下的斜坡，看前後幾欄的走勢，用抖色漸層）；top＝稜線那一點；cap＝高過 cap_level 的山頭積雪。"""
        ys = [int(y_of_x(x)) for x in range(W)]
        for x in range(W):
            y = ys[x]
            for yy in range(max(0, y), below):
                self.set(x, yy, slot)
            if shade:
                ahead = ys[min(W - 1, x + 3)] - ys[max(0, x - 3)]
                if ahead > 0:
                    depth = min(below - y, 10 + ahead * 3)
                    for yy in range(max(0, y), min(below, y + depth)):
                        if (yy - y) < depth * 0.7 or BAYER[yy % 4][x % 4] < 8:
                            self.set(x, yy, shade)
            if cap and y < cap_level:
                for yy in range(max(0, y), min(below, y + (cap_level - y) // 1 + 1)):
                    if yy - y < 2 or BAYER[yy % 4][x % 4] < 16 - (yy - y) * 3:
                        self.set(x, yy, cap)
            if top and y < H:
                self.set(x, y, top)

    def texture(self, x0, y0, x1, y1, base, specks, density):
        for y in range(y0, y1):
            for x in range(x0, x1):
                if 0 <= x < W and 0 <= y < H and self.get(x, y) == base and self.rand.random() < density:
                    self.set(x, y, self.rand.choice(specks))

    def tree(self, x, y, size, kind="round"):
        """x、y＝樹幹底部。"""
        trunk_h = max(3, size // 2)
        self.rect(x - 1, y - trunk_h, x + 1 if size > 6 else x, y, "TRUNK")
        if kind == "pine":
            for i in range(size + 3):
                half = (i * size) // (size + 3) // 1 + 1
                yy = y - trunk_h - size - 3 + i
                self.line([(x - half // 1, yy), (x + half, yy)], "LEAF_DK" if i % 3 == 2 else "LEAF")
            for i in range(0, size + 3, 3):
                yy = y - trunk_h - size - 3 + i
                self.set(x - (i * size) // (size + 3), yy, "LEAF_HI")
                self.set(x, yy - 1, "LEAF_HI")
            return
        cy = y - trunk_h - size // 2
        self.ellipse(x - size, cy - size // 1 + 2, x + size, cy + size // 2 + 2, "LEAF_DK")
        self.ellipse(x - size + 1, cy - size + 2, x + size - 2, cy + size // 2, "LEAF")
        self.ellipse(x - size + 2, cy - size + 2, x, cy - 1, "LEAF_HI")
        self.texture(x - size, cy - size, x + size, cy + size // 2 + 3, "LEAF", ["LEAF_DK", "LEAF_HI"], 0.12)

    def cottage(self, x, y, w, h, roof="THATCH", door=True, windows=1, chimney=False):
        """x、y＝牆的左下角。"""
        top = y - h
        self.rect(x, top, x + w, y, "PLASTER")
        self.rect(x + w - 2, top, x + w, y, "PLASTER_SH")
        # 木架
        self.line([(x, top), (x, y)], "WOOD_DK")
        self.line([(x + w, top), (x + w, y)], "WOOD_DK")
        self.line([(x, top + h // 2), (x + w, top + h // 2)], "WOOD_DK")
        roof_dk = roof + "_DK" if roof in ("THATCH", "ROOF") else roof
        roof_top = {"THATCH": "THATCHTOP", "ROOF": "ROOFTOP"}[roof]
        peak = top - (w // 2 + 2)
        self.poly([(x - 3, top + 1), (x + w // 2, peak), (x + w + 3, top + 1)], roof)
        self.poly([(x + w // 2, peak), (x + w + 3, top + 1), (x + w // 2 + 2, top + 1)], roof_dk)
        for i in range(0, w // 2 + 3, 1):  # 屋脊上緣（冬天積雪）
            self.set(x + w // 2 - i, peak + i, roof_top)
            self.set(x + w // 2 + i, peak + i, roof_top)
        self.line([(x - 3, top + 1), (x + w + 3, top + 1)], roof_dk)
        if chimney:
            cx = x + w - 5
            self.rect(cx, peak + 2, cx + 2, top - 2, "STONE_DK")
            self.set(cx, peak + 2, roof_top)
            self.set(cx + 1, peak + 2, roof_top)
            self.set(cx + 2, peak + 2, roof_top)
            r = self.rand
            for k in range(5):
                sx, sy = cx + 1 + k * 2 + r.randint(-1, 1), peak - 1 - k * 3
                self.ellipse(sx - 1 - k // 2, sy - 1, sx + 1 + k // 2, sy + 1, "SMOKE")
        if door:
            dx = x + w // 2 - 2
            self.rect(dx, y - 6, dx + 3, y, "WOOD_DK")
            self.set(dx + 3, y - 3, "LANTERN")
        for i in range(windows):
            wx = x + 3 + i * (w - 9) if windows > 1 else x + 3
            self.rect(wx - 1, top + 2, wx + 3, top + 6, "WIN_FRAME")
            self.rect(wx, top + 3, wx + 2, top + 5, "WIN")


def encode(canvas):
    return base64.b64encode(zlib.compress(canvas.img.tobytes(), 9)).decode("ascii")


# ── 三張樣張 ─────────────────────────────────────────────

def sky_and_land(c, horizon=70, clouds=True):
    c.sky([(18, "SKY0"), (38, "SKY1"), (56, "SKY2"), (horizon + 2, "SKY3")])
    c.stars(60, 0, 18, "STAR0")
    c.stars(30, 18, 34, "STAR1")
    if clouds:
        c.cloud(150, 16, 30)
        c.cloud(80, 30, 22)


def village():
    c = Canvas(11)
    sky_and_land(c)
    import math
    c.ridge(lambda x: 62 - 13 * abs(math.sin(x / 27.0 + 0.4)) - 5 * abs(math.sin(x / 8.5)) + 1.5 * math.sin(x / 2.7), "MTN", "MTN_SH", cap="MTN_CAP", cap_level=52, below=80)
    c.ridge(lambda x: 69 + 4 * math.sin(x / 23.0 + 2) + 2 * math.sin(x / 9.0), "HILL_FAR", "HILL_FAR_SH", below=90)
    c.ridge(lambda x: 80 + 3 * math.sin(x / 31.0 + 0.5), "GRASS", None, "GRASS_HI")
    # 田：左邊斜斜的幾畦
    for i, y in enumerate(range(84, 104, 3)):
        c.poly([(0, y), (70 - i * 4, y), (66 - i * 4, y + 2), (0, y + 2)], "FIELD" if i % 2 == 0 else "FIELD_DK")
    # 路：從畫面下方中間彎進村子
    c.poly([(112, 132), (138, 132), (132, 112), (124, 98), (118, 90), (113, 90), (115, 99), (118, 112)], "PATH")
    c.poly([(128, 132), (138, 132), (132, 112), (126, 100)], "PATH_DK")
    # 遠一點的樹林
    for x in range(150, 240, 9):
        c.tree(x, 84 + (x % 3), 5)
    c.tree(14, 112, 9)
    c.tree(222, 118, 11)
    c.tree(200, 98, 7)
    # 房子
    c.cottage(150, 104, 22, 12, "THATCH", windows=2, chimney=True)
    c.cottage(82, 98, 18, 10, "ROOF", windows=1, chimney=True)
    c.cottage(176, 94, 16, 9, "THATCH", windows=1)
    c.cottage(98, 92, 12, 7, "THATCH", door=False, windows=1)
    # 井
    c.ellipse(60, 110, 74, 116, "STONE_DK")
    c.ellipse(61, 108, 73, 113, "STONE")
    c.rect(61, 100, 62, 110, "WOOD_DK")
    c.rect(72, 100, 73, 110, "WOOD_DK")
    c.poly([(58, 101), (67, 95), (76, 101)], "ROOF")
    c.line([(58, 101), (67, 95), (76, 101)], "ROOFTOP")
    c.line([(67, 101), (67, 106)], "ROPE")
    # 籬笆
    for x in range(140, 200, 6):
        c.rect(x, 116 - (x - 140) // 12, x, 121 - (x - 140) // 12, "WOOD")
    c.line([(140, 118), (198, 113)], "WOOD")
    # 前景草叢
    c.texture(0, 80, W, H, "GRASS", ["GRASS_DK", "GRASS_HI"], 0.10)
    for x in range(0, W, 7):
        c.line([(x, 131), (x + 1, 126 + (x % 3))], "GRASS_DK")
    return c


def castle():
    c = Canvas(23)
    sky_and_land(c, horizon=74)
    import math
    c.ridge(lambda x: 70 - 12 * abs(math.sin(x / 22.0 + 1.1)) - 4 * abs(math.sin(x / 7.0)) + 1.5 * math.sin(x / 2.9), "MTN", "MTN_SH", cap="MTN_CAP", cap_level=60, below=86)
    c.ridge(lambda x: 78 + 3 * math.sin(x / 19.0 + 1), "HILL_FAR", "HILL_FAR_SH", below=H)
    # 城堡所在的岩丘
    c.poly([(70, 132), (92, 92), (112, 80), (176, 78), (196, 92), (226, 132)], "STONE_DK")
    c.poly([(84, 132), (100, 96), (116, 86), (170, 84), (188, 96), (210, 132)], "HILL")
    c.texture(84, 84, 212, 132, "HILL", ["HILL_SH", "GRASS_HI"], 0.12)
    c.ridge(lambda x: 112 + 4 * math.sin(x / 15.0), "GRASS", None, "GRASS_HI")
    # 城牆
    c.rect(110, 62, 178, 86, "STONE")
    c.rect(110, 82, 178, 86, "STONE_DK")
    for x in range(110, 179, 6):
        c.rect(x, 58, x + 3, 62, "STONE")
        c.set(x, 58, "MTN_CAP")
    for y in range(66, 82, 5):
        for x in range(112 + (y % 2) * 3, 176, 7):
            c.line([(x, y), (x + 3, y)], "STONE_DK")
    # 主堡
    c.rect(128, 36, 160, 62, "STONE_HI")
    c.rect(154, 36, 160, 62, "STONE")
    for x in range(128, 161, 5):
        c.rect(x, 32, x + 2, 36, "STONE_HI")
    c.rect(142, 42, 146, 50, "WIN_FRAME")
    c.rect(143, 43, 145, 49, "WIN")
    c.rect(133, 52, 135, 56, "WIN")
    c.rect(151, 52, 153, 56, "WIN")
    # 兩座塔與尖頂
    for tx in (104, 172):
        c.rect(tx, 48, tx + 12, 86, "STONE")
        c.rect(tx + 9, 48, tx + 12, 86, "STONE_DK")
        c.poly([(tx - 2, 48), (tx + 6, 28), (tx + 14, 48)], "ROOF")
        c.poly([(tx + 6, 28), (tx + 14, 48), (tx + 8, 48)], "ROOF_DK")
        for i in range(0, 21):
            c.set(tx + 6 - (i * 8) // 20, 28 + i, "ROOFTOP")
        c.line([(tx + 6, 28), (tx + 6, 20)], "OUTLINE")
        c.poly([(tx + 7, 20), (tx + 13, 22), (tx + 7, 24)], "BANNER")
        c.set(tx + 7, 23, "BANNER_DK")
        c.rect(tx + 5, 58, tx + 7, 62, "WIN")
        c.rect(tx + 5, 70, tx + 7, 74, "WIN")
    # 城門
    c.rect(136, 70, 152, 86, "OUTLINE")
    c.ellipse(136, 64, 152, 76, "OUTLINE")
    for x in range(138, 152, 3):
        c.line([(x, 70), (x, 86)], "STONE_DK")
    c.set(134, 74, "LANTERN")
    c.set(154, 74, "LANTERN")
    # 上坡的路
    c.poly([(140, 86), (150, 86), (164, 104), (120, 120), (112, 132), (96, 132), (108, 116), (150, 100)], "PATH")
    c.line([(150, 86), (164, 104), (120, 120), (112, 132)], "PATH_DK")
    # 樹
    for x, y, s in ((24, 120, 10), (48, 126, 8), (214, 122, 9), (232, 128, 7), (6, 110, 7)):
        c.tree(x, y, s)
    for x in range(30, 80, 8):
        c.tree(x, 102, 4, "pine")
    c.texture(0, 108, W, H, "GRASS", ["GRASS_DK", "GRASS_HI"], 0.10)
    return c


def ferry():
    c = Canvas(37)
    sky_and_land(c, horizon=58)
    import math
    c.ridge(lambda x: 50 - 7 * abs(math.sin(x / 30.0 + 0.8)) + 2 * math.sin(x / 9.0), "HILL_FAR", "HILL_FAR_SH", below=70)
    # 對岸：遠處的村子屋頂與樹林
    for x in range(176, 214, 11):
        c.rect(x, 58, x + 7, 62, "PLASTER_SH")
        c.poly([(x - 1, 58), (x + 3, 54), (x + 8, 58)], "ROOF_DK")
    for x in range(0, W, 5):
        if 172 <= x <= 216:
            continue
        c.tree(x + (x % 3), 63 + (x // 5) % 2, 3 + (x * 7) % 3, "pine" if x % 15 == 0 else "round")
    c.rect(0, 63, W - 1, 65, "GRASS_DK")
    # 河：近處顏色深、遠處淺，水紋越近越長
    c.rect(0, 65, W - 1, 100, "WATER")
    c.rect(0, 65, W - 1, 66, "WATER_HI")
    for y in range(68, 100, 2):
        step = 30 - (y - 66) // 2
        for x in range(c.rand.randrange(0, 10), W, max(10, step)):
            c.line([(x, y), (x + 2 + (y - 66) // 6 + c.rand.randrange(0, 3), y)], "WATER_HI" if y < 82 else "WATER_DK")
    # 過河的纜繩：從近岸的木樁拉到對岸
    c.line([(98, 84), (240, 60)], "ROPE")
    # 渡船（平底船）、船伕與燈
    c.poly([(104, 86), (190, 86), (182, 94), (112, 94)], "WOOD_DK")
    c.rect(106, 83, 188, 86, "WOOD")
    c.line([(106, 83), (188, 83)], "THATCHTOP")
    for x in range(112, 186, 8):
        c.set(x, 85, "WOOD_DK")
    c.rect(176, 66, 177, 83, "WOOD_DK")
    c.rect(173, 62, 180, 67, "OUTLINE")
    c.rect(174, 63, 179, 66, "LANTERN")
    for k, y in enumerate(range(95, 100)):
        c.line([(175 - k, y), (178 + k, y)], "REFL")
    c.rect(140, 70, 144, 83, "OUTLINE")       # 船伕
    c.ellipse(139, 65, 145, 71, "OUTLINE")
    c.poly([(137, 66), (147, 66), (142, 61)], "OUTLINE")  # 斗篷的兜帽
    c.line([(134, 56), (150, 98)], "WOOD_DK")  # 撐篙
    # 近岸：泥灘、路與棧橋
    c.ridge(lambda x: 99 + 2 * math.sin(x / 13.0 + 1), "PATH", None, "PATH_DK")
    c.ridge(lambda x: 108 + 3 * math.sin(x / 19.0) - (8 if x < 70 else 0) * (1 - min(1, max(0, (x - 50) / 20))), "GRASS", None, "GRASS_HI")
    c.poly([(60, 132), (92, 132), (96, 104), (86, 100)], "PATH")
    c.line([(92, 132), (96, 104)], "PATH_DK")
    c.rect(84, 92, 132, 95, "WOOD")
    c.line([(84, 92), (132, 92)], "THATCHTOP")
    for x in range(86, 132, 9):
        c.rect(x, 95, x + 1, 104, "WOOD_DK")
    c.rect(96, 80, 99, 104, "WOOD_DK")      # 纜繩的木樁
    c.set(97, 80, "THATCHTOP")
    # 擺渡人的小屋（左邊前景）
    c.cottage(10, 112, 30, 16, "THATCH", windows=1, chimney=True)
    c.rect(44, 104, 46, 112, "WOOD_DK")     # 屋前的燈柱
    c.rect(42, 100, 48, 104, "OUTLINE")
    c.rect(43, 101, 47, 103, "LANTERN")
    # 蘆葦（兩岸）
    for x in list(range(136, 240, 3)) + list(range(0, 8, 3)):
        h = 7 + (x * 7) % 6
        base = 104 + (x % 4)
        c.line([(x, base), (x + (x % 2), base - h)], "REED" if x % 2 else "REED_DK")
        c.rect(x + (x % 2), base - h - 2, x + (x % 2), base - h, "WOOD")
    c.texture(0, 100, W, H, "GRASS", ["GRASS_DK", "GRASS_HI"], 0.10)
    for x in range(0, W, 6):
        c.line([(x, 131), (x + 1, 125 + (x % 4))], "GRASS_DK")
    return c


SCENES = {"村莊": village, "城堡": castle, "渡口": ferry}
# 太陽（白天）、落日（黃昏，貼著地平線，下半被山擋住）、月亮（夜晚）的位置與半徑。
SUNS = {"村莊": ((198, 26, 5), (66, 58, 9), (40, 22, 4)), "城堡": ((210, 24, 5), (40, 66, 9), (36, 20, 4)),
        "渡口": ((200, 22, 5), (120, 52, 9), (52, 18, 4))}


def write_cs(path, images):
    pal_lines = []
    for time in TIMES:
        for season in SEASONS:
            colors = palette(time, season)
            words = ", ".join(f"0x{r:02x}{g:02x}{b:02x}" for r, g, b in colors)
            pal_lines.append(f'        [("{time}", "{season}")] = new uint[] {{ {words} }},')
    slot_lines = "\n".join(f"    internal const int {name} = {i};" for i, name in enumerate(SLOTS))
    img_lines = "\n".join(f'        ["{k}"] = "{v}",' for k, v in images.items())
    sun_lines = "\n".join(f'        ["{k}"] = new[] {{ {", ".join(str(n) for t in v for n in t)} }},' for k, v in SUNS.items())
    sun_colors = "\n".join(f'        ["{k}"] = 0x{v.lstrip("#")},' for k, v in SUN_COLORS.items())
    text = f"""// 這個檔案由 tools/scene_art.py 產生，不要手改。
using System.Collections.Generic;

namespace NewWorld.GodotClient;

/// <summary>介-30 場景小圖（第二版樣張）的資料：240×132 的索引圖（zlib＋base64）與 12 套調色盤（白天、黃昏、夜晚 × 春夏秋冬）。</summary>
internal static partial class SceneArt
{{
    internal const int Width = {W}, Height = {H};

{slot_lines}

    private static readonly Dictionary<string, string> Indexed = new()
    {{
{img_lines}
    }};

    /// <summary>太陽（白天）、落日（黃昏）、月亮（夜晚）的 x、y、半徑，各三個數。</summary>
    private static readonly Dictionary<string, int[]> Suns = new()
    {{
{sun_lines}
    }};

    private static readonly Dictionary<string, uint> SunColors = new()
    {{
{sun_colors}
    }};

    private static readonly Dictionary<(string Time, string Season), uint[]> Palettes = new()
    {{
{chr(10).join(pal_lines)}
    }};
}}
"""
    Path(path).write_text(text, encoding="utf-8")


def preview(folder, canvases):
    folder = Path(folder)
    folder.mkdir(parents=True, exist_ok=True)
    for name, c in canvases.items():
        sheet = Image.new("RGB", (W * 4 + 30, H * 3 + 20), (10, 13, 26))
        for ti, time in enumerate(TIMES):
            for si, season in enumerate(SEASONS):
                pal = palette(time, season)
                flat = [v for rgb in pal for v in rgb] + [0] * (768 - 3 * len(pal))
                im = c.img.copy().convert("P")
                im.putpalette(flat)
                rgb = im.convert("RGB")
                sx, sy, sr = SUNS[name][ti]
                px = rgb.load()
                for y in range(sy - sr, sy + sr + 1):
                    for x in range(sx - sr, sx + sr + 1):
                        if 0 <= x < W and 0 <= y < H and (x - sx) ** 2 + (y - sy) ** 2 <= sr * sr + sr and SLOTS[c.px[x, y]] in SKY_SLOTS:
                            px[x, y] = hexc(SUN_COLORS[time])
                sheet.paste(rgb, (si * (W + 10), ti * (H + 10)))
        sheet = sheet.resize((sheet.width * 2, sheet.height * 2), Image.NEAREST)
        sheet.save(folder / f"{name}.png")


if __name__ == "__main__":
    canvases = {name: make() for name, make in SCENES.items()}
    root = Path(__file__).resolve().parent.parent
    write_cs(root / "godot" / "Scripts" / "SceneArt.Data.cs", {k: encode(c) for k, c in canvases.items()})
    if len(sys.argv) > 1:
        preview(sys.argv[1], canvases)
    print("寫好 godot/Scripts/SceneArt.Data.cs：" + "、".join(canvases))
