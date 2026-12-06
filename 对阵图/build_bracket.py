# -*- coding: utf-8 -*-
"""三国杀挑战者杯 · 双败淘汰赛对阵图生成器（纯文字、树状）"""
import os
from PIL import Image, ImageDraw, ImageFont, ImageFilter

S = 2                       # 超采样倍数
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)))
FONT_DIR = r"C:\Windows\Fonts"

BG, WHITE = "#FFFFFF", "#FFFFFF"
INK, MUTED, FAINT = "#101828", "#7D8798", "#AEB6C4"
BORDER, LINE = "#E2E8F2", "#AEB9CB"

BANDS = {
    'W': dict(accent="#2F6BFF", tint="#F5F8FF", rowtint="#EAF1FF", name="胜者组",  en="WINNER BRACKET"),
    'L': dict(accent="#EC6A2A", tint="#FFF7F1", rowtint="#FFEDE2", name="败者组",  en="LOSER BRACKET"),
    'F': dict(accent="#BE8A1E", tint="#FFFBEF", rowtint="#FFF3D6", name="总决赛",  en="GRAND FINAL"),
}

BW, BH = 300, 100          # 卡片宽高
ROW1_CY, ROW2_CY = 46, 82  # 相对卡片顶部的行中心


# ---------------------------------------------------------------- 数据
MATCHES = {
    'M1':  dict(band='W', rnd='首轮',       rows=[('管哥', 4, ''), ('王璐琦', 1, '')]),
    'M2':  dict(band='W', rnd='首轮 · 无录像', rows=[('徐钰程', 4, ''), ('界诸葛亮', 3, '')], star=True),
    'M3':  dict(band='W', rnd='首轮',       rows=[('仝家霖', 4, ''), ('黄盖', 1, '')]),
    'M4':  dict(band='W', rnd='首轮',       rows=[('丁宇', 4, ''), ('郑艳林', 1, '')]),
    'M5':  dict(band='W', rnd='胜者组 R2',  rows=[('管哥', 4, 'M1胜'), ('徐钰程', 1, 'M2胜')]),
    'M6':  dict(band='W', rnd='胜者组 R2',  rows=[('仝家霖', 4, 'M3胜'), ('丁宇', 1, 'M4胜')]),
    'M7':  dict(band='L', rnd='败者组 R1',  rows=[('王璐琦', 4, 'M1败'), ('界诸葛亮', 2, 'M2败')]),
    'M8':  dict(band='L', rnd='败者组 R1',  rows=[('郑艳林', 4, 'M4败'), ('黄盖', 3, 'M3败')]),
    'M9':  dict(band='L', rnd='败者组 R2',  rows=[('郑艳林', 4, 'M8胜'), ('徐钰程', 1, 'M5败')]),
    'M10': dict(band='L', rnd='败者组 R2',  rows=[('丁宇', 4, 'M6败'), ('王璐琦', 1, 'M7胜')]),
    'M11': dict(band='W', rnd='胜者组决赛', rows=[('管哥', 4, 'M5胜'), ('仝家霖', 2, 'M6胜')]),
    'M12': dict(band='L', rnd='败者组 R3',  rows=[('丁宇', 4, 'M10胜'), ('郑艳林', 0, 'M9胜')]),
    'M13': dict(band='L', rnd='败者组决赛', rows=[('丁宇', 4, 'M12胜'), ('仝家霖', 1, 'M11败')]),
    'M14': dict(band='F', rnd='总决赛',     rows=[('丁宇', 4, 'M13胜'), ('管哥', 3, 'M11胜')], crown=True),
}


# ---------------------------------------------------------------- 绘制基元
_fcache = {}
def fnt(size, bold=False):
    key = (round(size, 1), bold)
    if key not in _fcache:
        _fcache[key] = ImageFont.truetype(
            os.path.join(FONT_DIR, "msyhbd.ttc" if bold else "msyh.ttc"),
            max(6, int(round(size * S))))
    return _fcache[key]


def hx(c, a=1.0):
    c = c.lstrip('#')
    return tuple(int(int(c[i:i + 2], 16) * a + 255 * (1 - a)) for i in (0, 2, 4))


def mix(c1, c2, t):
    a, b = hx(c1), hx(c2)
    return tuple(int(a[i] * (1 - t) + b[i] * t) for i in range(3))


class CV:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.img = Image.new("RGB", (int(w * S), int(h * S)), BG)
        self.d = ImageDraw.Draw(self.img)

    def P(self, pts):
        return [(p[0] * S, p[1] * S) for p in pts]

    def rrect(self, x0, y0, x1, y1, r, **kw):
        if kw.get('width') is not None:
            kw['width'] = max(1, int(round(kw['width'] * S)))
        self.d.rounded_rectangle([x0 * S, y0 * S, x1 * S, y1 * S], radius=r * S, **kw)

    def line(self, pts, color=LINE, w=2.2):
        self.d.line(self.P(pts), fill=color, width=max(1, int(w * S)), joint="curve")

    def dash(self, pts, color=None, w=1.9, on=9, off=7):
        color = color or mix(LINE, "#F0A46E", .85)
        for i in range(len(pts) - 1):
            (x0, y0), (x1, y1) = pts[i], pts[i + 1]
            L = ((x1 - x0) ** 2 + (y1 - y0) ** 2) ** 0.5
            if L == 0:
                continue
            t, up = 0.0, True
            while t < L:
                seg = on if up else off
                t2 = min(L, t + seg)
                if up:
                    a = (x0 + (x1 - x0) * t / L, y0 + (y1 - y0) * t / L)
                    b = (x0 + (x1 - x0) * t2 / L, y0 + (y1 - y0) * t2 / L)
                    self.d.line([(a[0] * S, a[1] * S), (b[0] * S, b[1] * S)],
                                fill=color, width=max(1, int(w * S)))
                t, up = t2, not up

    def text(self, x, y, s, size, color, bold=False, anchor="la"):
        self.d.text((x * S, y * S), s, font=fnt(size, bold), fill=color, anchor=anchor)

    def tw(self, s, size, bold=False):
        return self.d.textlength(s, font=fnt(size, bold)) / S


# ---------------------------------------------------------------- 卡片
def draw_card(cv, mid, x, cy):
    m = MATCHES[mid]
    b = BANDS[m['band']]
    top, x1 = cy - BH / 2, x + BW

    sh = Image.new("RGBA", cv.img.size, (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh)
    sd.rounded_rectangle([(x + 2) * S, (top + 5) * S, (x1 - 2) * S, (top + BH + 6) * S],
                         radius=12 * S, fill=(16, 24, 40, 26))
    sh = sh.filter(ImageFilter.GaussianBlur(5 * S))
    cv.img = Image.alpha_composite(cv.img.convert("RGBA"), sh).convert("RGB")
    cv.d = ImageDraw.Draw(cv.img)

    cv.rrect(x, top, x1, top + BH, 12, fill=WHITE, outline=BORDER, width=1.5)
    cv.rrect(x + 1.4, top + 28, x1 - 1.4, top + 64, 0, fill=b['rowtint'])

    cv.text(x + 15, top + 13, mid, 18, b['accent'], bold=True, anchor="lm")
    cv.text(x1 - 15, top + 14, m['rnd'], 12.5, MUTED, anchor="rm")

    win, lose = m['rows']
    nw = cv.tw(win[0], 23, True)
    cv.text(x + 17, top + ROW1_CY, win[0], 23, INK, bold=True, anchor="lm")
    if win[2]:
        cv.text(x + 17 + nw + 7, top + ROW1_CY + 1, win[2], 11.5, mix(FAINT, b['accent'], .45), anchor="lm")
    cv.text(x1 - 17, top + ROW1_CY, str(win[1]), 23, INK, bold=True, anchor="rm")
    if m.get('crown'):
        cx = x1 - 17 - cv.tw(str(win[1]), 23, True) - 13
        cv.rrect(cx - 33, top + ROW1_CY - 10, cx, top + ROW1_CY + 10, 10, fill=hx(b['accent']))
        cv.text(cx - 16.5, top + ROW1_CY, "冠军", 12, WHITE, bold=True, anchor="mm")

    nw = cv.tw(lose[0], 22)
    cv.text(x + 17, top + ROW2_CY, lose[0], 22, mix(MUTED, WHITE, .12), anchor="lm")
    if lose[2]:
        cv.text(x + 17 + nw + 7, top + ROW2_CY + 1, lose[2], 11.5, FAINT, anchor="lm")
    cv.text(x1 - 17, top + ROW2_CY, str(lose[1]), 21, mix(MUTED, WHITE, .18), anchor="rm")


# ---------------------------------------------------------------- 连线
def link(cv, a, b, P, dx=45):
    """a 的右缘 -> 竖干 -> b 的左缘"""
    sx, sy = P[a][0] + BW, P[a][1]
    dx_, dy = P[b][0], P[b][1]
    tx = sx + dx
    cv.line([(sx, sy), (tx, sy)])
    cv.line([(tx, sy), (tx, dy)])
    cv.line([(tx, dy), (dx_, dy)])


def path(cv, pts, dashed=False, arrow=True, color=None):
    col = color or mix(LINE, "#F0A46E", .85)
    if not dashed:
        cv.line(pts)
        return
    cv.dash(pts, col)
    if not arrow:
        return
    (x0, y0), (x1, y1) = pts[-2], pts[-1]
    dx, dy = x1 - x0, y1 - y0
    L = (dx * dx + dy * dy) ** 0.5 or 1
    ux, uy = dx / L, dy / L
    ln, hw = 9, 5.2
    bx, by = x1 - ux * ln, y1 - uy * ln
    tri = [(x1, y1), (bx - uy * hw, by + ux * hw), (bx + uy * hw, by - ux * hw)]
    cv.d.polygon([(p[0] * S, p[1] * S) for p in tri], fill=col)


def panel(cv, P, ids, tint, label, accent, pad=(36, 24, 62, 36)):
    xs0 = min(P[i][0] for i in ids); xs1 = max(P[i][0] for i in ids) + BW
    ys0 = min(P[i][1] for i in ids) - BH / 2; ys1 = max(P[i][1] for i in ids) + BH / 2
    l, r, t, b = pad
    box = (xs0 - l, ys0 - t, xs1 + r, ys1 + b)
    cv.rrect(*box, 20, fill=tint)
    cv.text(box[0] + 70, box[1] + 26, label, 13, accent, bold=True, anchor="lm")
    return box


# ---------------------------------------------------------------- 页面
def page(title, sub, w, h, legend_y=122, dash_label="败者降级", dash_color=None):
    cv = CV(w, h)
    cv.text(60, 38, "三国杀挑战者杯 · 淘汰赛阶段", 15, MUTED, bold=True, anchor="lm")
    cv.text(60, 84, title, 44, INK, bold=True, anchor="lm")
    cv.text(60, 130, sub, 16.5, MUTED, anchor="lm")
    bw = cv.tw("冠军 · 丁宇", 20, True) + 44
    cv.rrect(w - 60 - bw, 60, w - 60, 112, 26, fill=hx("#BE8A1E"))
    cv.text(w - 60 - bw / 2, 86, "冠军 · 丁宇", 20, WHITE, bold=True, anchor="mm")
    cv.d.line([(60 * S, 166 * S), ((w - 60) * S, 166 * S)], fill=hx("#EDF0F6"), width=int(1.4 * S))
    legend(cv, 700, legend_y, dash_label, dash_color)
    return cv


def legend(cv, x, y, dash_label="败者降级", dash_color=None):
    cv.text(x, y, "粗体＝胜者", 13.5, INK, bold=True, anchor="lm")
    cv.text(x + 92, y, "灰字＝败者", 13.5, MUTED, anchor="lm")
    cv.text(x + 188, y, "小字＝入场来源", 13.5, FAINT, anchor="lm")
    cv.line([(x + 300, y), (x + 334, y)], LINE, 2)
    cv.text(x + 344, y, "晋级", 13.5, MUTED, anchor="lm")
    cv.dash([(x + 386, y), (x + 420, y)], dash_color or mix(LINE, "#F0A46E", .85), 2)
    cv.text(x + 430, y, dash_label, 13.5, MUTED, anchor="lm")


def footer(cv, lines, y):
    for i, t in enumerate(lines):
        cv.text(60, y + i * 27, t, 14, MUTED, anchor="lm")


def info_card(cv, x, y, w, title, rows, accent="#5B6474", row_h=34):
    h = 52 + len(rows) * row_h + 14
    cv.rrect(x, y, x + w, y + h, 16, fill="#FCFDFF", outline="#E8EDF5", width=1.4)
    cv.text(x + 24, y + 28, title, 16, INK, bold=True, anchor="lm")
    cv.d.line([((x + 24) * S, (y + 50) * S), ((x + w - 24) * S, (y + 50) * S)],
              fill=hx("#EDF1F8"), width=int(1.2 * S))
    for i, r in enumerate(rows):
        cy = y + 52 + row_h * i + row_h / 2
        if isinstance(r, tuple) and len(r) == 3:
            tag, main, good = r
            cv.text(x + 24, cy, tag, 13.5, MUTED, bold=True, anchor="lm")
            cv.text(x + 76, cy, main, 16, INK if good else MUTED, bold=good, anchor="lm")
            mark = "胜" if good else "负"
            cv.rrect(x + w - 72, cy - 11, x + w - 24, cy + 11, 11,
                     fill=(mix("#12A66A", WHITE, .88) if good else mix("#E5484D", WHITE, .9)))
            cv.text(x + w - 48, cy, mark, 11.5, "#12A66A" if good else "#E5484D", bold=True, anchor="mm")
        else:
            cv.text(x + 24, cy, r, 15, INK, anchor="lm")
    return h


def chip(cv, x, cy, text, color, w=None):
    w = w or cv.tw(text, 15.5, True) + 36
    top = cy - 26
    cv.rrect(x, top, x + w, top + 52, 10, fill=mix(color, WHITE, .94),
             outline=mix(color, WHITE, .5), width=1.5)
    cv.text(x + 18, cy, text, 15.5, mix(color, "#000000", .12), bold=True, anchor="lm")
    return w


# ---------------------------------------------------------------- 1. 总图
def build_combined():
    P = {
        'M1': (80, 300),  'M2': (80, 440),  'M3': (80, 710),  'M4': (80, 850),
        'M5': (470, 370), 'M6': (470, 780), 'M11': (860, 575),
        'M7': (80, 1120), 'M8': (80, 1410),
        'M9': (470, 1225), 'M10': (470, 1365),
        'M12': (860, 1295), 'M13': (1250, 1295),
        'M14': (1660, 950),
    }
    W, H = 2040, 1580
    cv = page("双败淘汰赛 · 总对阵图", "8 人双败　14 场　冠军：丁宇　亚军：管哥　季军：仝家霖", W, H)

    panel(cv, P, ['M1', 'M2', 'M3', 'M4', 'M5', 'M6', 'M11'], BANDS['W']['tint'],
          "胜者组  WINNER BRACKET", "#7C9BE0")
    panel(cv, P, ['M7', 'M8', 'M9', 'M10', 'M12', 'M13'], BANDS['L']['tint'],
          "败者组  LOSER BRACKET", "#E4A277", pad=(36, 24, 82, 36))
    fb = panel(cv, P, ['M14'], BANDS['F']['tint'], "总决赛  GRAND FINAL", "#C9A052", pad=(34, 34, 56, 60))

    # 冠军之路 / 最终排名
    info_card(cv, 1225, 190, 430, "冠军之路 · 丁宇", [
        ('M4', '4 : 1  郑艳林', True),
        ('M6', '1 : 4  仝家霖', False),
        ('M10', '4 : 1  王璐琦', True),
        ('M12', '4 : 0  郑艳林', True),
        ('M13', '4 : 1  仝家霖', True),
        ('M14', '4 : 3  管哥', True),
    ], row_h=32)

    # 晋级实线
    for a, b in [('M1', 'M5'), ('M2', 'M5'), ('M3', 'M6'), ('M4', 'M6'),
                 ('M5', 'M11'), ('M6', 'M11'), ('M9', 'M12'), ('M10', 'M12')]:
        link(cv, a, b, P)
    link(cv, 'M7', 'M10', P, dx=22)
    link(cv, 'M8', 'M9', P, dx=76)

    path(cv, [(P['M11'][0] + BW, P['M11'][1]), (1320, P['M11'][1]), (1320, P['M14'][1]),
              (P['M14'][0], P['M14'][1])])
    path(cv, [(P['M13'][0] + BW, P['M13'][1]), (1600, P['M13'][1]), (1600, P['M14'][1]),
              (P['M14'][0], P['M14'][1])])
    path(cv, [(P['M12'][0] + BW, P['M12'][1]), (P['M13'][0], P['M13'][1])])

    # 降级虚线
    path(cv, [(330, 350), (330, 372), (400, 372), (400, 1040), (170, 1040), (170, 1070)], True)
    path(cv, [(240, 490), (240, 512), (416, 512), (416, 1055), (290, 1055), (290, 1070)], True)
    path(cv, [(330, 760), (330, 782), (16, 782), (16, 1442), (78, 1442)], True)
    path(cv, [(240, 900), (240, 922), (30, 922), (30, 1406), (78, 1406)], True)
    path(cv, [(620, 420), (620, 442), (820, 442), (820, 1110), (680, 1110), (680, 1175)], True)
    path(cv, [(620, 830), (620, 852), (846, 852), (846, 1255), (680, 1255), (680, 1315)], True)
    path(cv, [(1000, 625), (1000, 647), (1206, 647), (1206, 1210), (1330, 1210), (1330, 1245)], True)

    for mid, (x, cy) in P.items():
        draw_card(cv, mid, x, cy)

    footer(cv, [
        "※ M2 徐钰程 vs 界诸葛亮 无录像，按 徐钰程 4:3 计；总决赛按单场定胜负（未设重置赛）。",
        "※ 每场为 4 胜制；败者组选手需连赢 M13、M14 两场才能夺冠 —— 丁宇正是从败者组一路打到冠军。",
        "※ 最终排名：1 丁宇　2 管哥　3 仝家霖　4 郑艳林　5-6 王璐琦 / 徐钰程　7-8 界诸葛亮 / 黄盖",
    ], H - 100)
    cv.img.save(os.path.join(OUT, "01_双败淘汰赛_总对阵图.png"))
    print("combined", cv.img.size)


# ---------------------------------------------------------------- 2. 胜者组
def build_winners():
    P = {'M1': (90, 290), 'M2': (90, 440), 'M3': (90, 710), 'M4': (90, 860),
         'M5': (480, 365), 'M6': (480, 785), 'M11': (870, 575), 'M14': (1290, 700)}
    W, H = 1660, 1040
    cv = page("胜者组 · 对阵图", "首轮 → 胜者组决赛 → 总决赛　·　败一场即落入败者组", W, H,
              dash_label="败者组冠军", dash_color=mix(LINE, "#F0B183", .95))
    panel(cv, P, ['M1', 'M2', 'M3', 'M4', 'M5', 'M6', 'M11'], BANDS['W']['tint'],
          "胜者组  WINNER BRACKET", "#7C9BE0", pad=(36, 24, 62, 56))

    for a, b in [('M1', 'M5'), ('M2', 'M5'), ('M3', 'M6'), ('M4', 'M6'), ('M5', 'M11'), ('M6', 'M11')]:
        link(cv, a, b, P)

    path(cv, [(P['M11'][0] + BW, P['M11'][1]), (1225, P['M11'][1]), (1225, P['M14'][1] + 32),
              (P['M14'][0], P['M14'][1] + 32)])
    cw = chip(cv, P['M14'][0], P['M14'][1] - 132, "败者组冠军 · 丁宇", "#BE8A1E")
    path(cv, [(P['M14'][0] + cw / 2, P['M14'][1] - 106), (P['M14'][0] + cw / 2, P['M14'][1] - 50)], True)

    for mid, (x, cy) in P.items():
        draw_card(cv, mid, x, cy)

    footer(cv, ["※ 胜者组头名直通总决赛；其余选手落败后进入败者组，仍有机会夺冠。"], H - 58)
    cv.img.save(os.path.join(OUT, "02_胜者组_对阵图.png"))
    print("winners", cv.img.size)


# ---------------------------------------------------------------- 3. 败者组
def build_losers():
    P = {'M7': (90, 290), 'M8': (90, 610),
         'M9': (480, 430), 'M10': (480, 770),
         'M12': (870, 600), 'M13': (1260, 660), 'M14': (1660, 760)}
    W, H = 2020, 1010
    cv = page("败者组 · 对阵图", "首轮 → 三轮淘汰 → 败者组决赛 → 总决赛　·　再败即出局", W, H,
              dash_label="跨组选手", dash_color=mix(LINE, "#7FA6F0", .9))
    panel(cv, P, ['M7', 'M8', 'M9', 'M10', 'M12', 'M13'], BANDS['L']['tint'],
          "败者组  LOSER BRACKET", "#E4A277")

    for a, b in [('M9', 'M12'), ('M10', 'M12')]:
        link(cv, a, b, P)
    link(cv, 'M7', 'M10', P, dx=22)
    link(cv, 'M8', 'M9', P, dx=76)

    path(cv, [(P['M12'][0] + BW, P['M12'][1]), (1225, P['M12'][1]), (1225, P['M13'][1]),
              (P['M13'][0], P['M13'][1])])
    path(cv, [(P['M13'][0] + BW, P['M13'][1]), (1610, P['M13'][1]), (1610, P['M14'][1] - 16),
              (P['M14'][0], P['M14'][1] - 16)])
    cw = chip(cv, 1290, 896, "胜者组冠军 · 管哥", "#2F6BFF")
    path(cv, [(1290 + cw, 896), (1636, 896), (1636, P['M14'][1] + 16), (P['M14'][0], P['M14'][1] + 16)],
         True, color=mix(LINE, "#7FA6F0", .9))

    for mid, (x, cy) in P.items():
        draw_card(cv, mid, x, cy)

    footer(cv, ["※ 标注「M5败」等小字者为胜者组降级选手；败者组每轮再败即被淘汰。"], H - 60)
    cv.img.save(os.path.join(OUT, "03_败者组_对阵图.png"))
    print("losers", cv.img.size)


if __name__ == "__main__":
    build_combined()
    build_winners()
    build_losers()
