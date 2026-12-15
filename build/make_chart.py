# -*- coding: utf-8 -*-
"""四种起点的成功率条形图。尺寸按幻灯片实际显示宽度（约 6.1 英寸）出图，
保证缩放后文字仍然清晰：逻辑画布 620x380，S=2 -> 1240x760。"""
from PIL import Image, ImageDraw, ImageFont

S = 2
W, H = 620 * S, 344 * S
BG = (245, 247, 250)
NAVY = (23, 50, 77)
TEAL = (44, 110, 107)
RED  = (170, 78, 70)
GREY = (66, 84, 102)

FONT = "/System/Library/Fonts/Hiragino Sans GB.ttc"
def f(sz, idx=0):
    return ImageFont.truetype(FONT, sz * S, index=idx)

im = Image.new("RGB", (W, H), BG)
d = ImageDraw.Draw(im)

rows = [
    ("全自动盲对接\n蛋白任意位置＋随机朝向", 0,   RED),
    ("口袋内随机朝向\n＋ ±3 埃 位置误差",     35,  TEAL),
    ("口袋内随机朝向\n（位置正确）",           40,  TEAL),
    ("已知口袋附近\n0.5 – 6 埃 位置误差",      100, NAVY),
]

x0 = 236 * S
x1 = 476 * S
top = 12 * S
rowh = 80 * S
barh = 42 * S

d.line([(x0, top - 8 * S), (x0, top + rowh * 4 - 40 * S)], fill=(208, 214, 222), width=2 * S)

fn_lab = f(12)
fn_val = f(19)
for i, (lab, val, col) in enumerate(rows):
    y = top + i * rowh
    d.multiline_text((x0 - 14 * S, y + 1 * S), lab, font=fn_lab, fill=GREY,
                     anchor="ra", align="right", spacing=5 * S)
    # 浅色底槽：让 0% 那一档也看得见"有这一行"，而不是像漏画了
    d.rounded_rectangle([x0, y, x1, y + barh], radius=5 * S, fill=(228, 234, 240))
    wbar = max(int((x1 - x0) * val / 100), 3 * S)
    d.rounded_rectangle([x0, y, x0 + wbar, y + barh], radius=5 * S, fill=col)
    d.text((x0 + wbar + 12 * S, y + barh / 2 - 2 * S), "%d%%" % val, font=fn_val,
           fill=col, anchor="lm")



im.save("chart_basin.png")
print(im.size)
