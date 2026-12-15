# -*- coding: utf-8 -*-
"""在 make_ppt.py 产物上插入一页视觉证据页（第 10 页），并重编页码。"""
import copy
from pptx import Presentation
from pptx.util import Pt, Inches
from pptx.dml.color import RGBColor

PATH = ("/Users/redz/Documents/deepseek-harness/default-workspace/"
        "molecular-docking-vr/build/开题汇报-HandDock.pptx")
BUILD = "/Users/redz/Documents/deepseek-harness/default-workspace/molecular-docking-vr/build/"

prs = Presentation(PATH)
src = prs.slides[5]           # 06 页：拿 Title/Subtitle/Footer/Page 的样式
keep = ("Title", "Subtitle", "Footer", "Page")

new = prs.slides.add_slide(prs.slide_layouts[5])
for sh in src.shapes:
    if sh.name in keep:
        new.shapes._spTree.append(copy.deepcopy(sh._element))

# 移到 index 9（成为第 10 页）
sldIdLst = prs.slides._sldIdLst
ids = list(sldIdLst)
el = ids[-1]
sldIdLst.remove(el)
sldIdLst.insert(9, el)

def txt(name, s):
    for sh in new.shapes:
        if sh.name == name and sh.has_text_frame:
            tf = sh.text_frame
            p = tf.paragraphs[0]
            if p.runs:
                p.runs[0].text = s
                for r in p.runs[1:]:
                    r._r.getparent().remove(r._r)
            else:
                p.text = s
            return

txt("Title", "可运行原型与实测证据")
txt("Subtitle", "下面的画面和数字都来自已经跑通的工程，不是设想")

new.shapes.add_picture(BUILD + "pocket.png", Inches(0.75), Inches(2.42), width=Inches(5.35))
# 右侧不再重复第 6 页的柱状图，改为渲染性能的实测三项

def caption(x, y, w, s):
    tb = new.shapes.add_textbox(Inches(x), Inches(y), Inches(w), Inches(0.42))
    tf = tb.text_frame
    tf.word_wrap = True
    p = tf.paragraphs[0]
    p.text = s
    r = p.runs[0]
    r.font.size = Pt(11)
    r.font.name = "Microsoft YaHei"
    r.font.color.rgb = RGBColor(0x51, 0x64, 0x76)

caption(0.75, 5.92, 5.35, "1HVR 活性口袋：剖开蛋白壁后可见 XK2 配体（蓝＝氮，红＝氧）")

# ---------- 右栏：渲染实测三项 ----------
from pptx.enum.text import PP_ALIGN

def tbox(x, y, w, h, lines, size, color, bold=False, space=0):
    tb = new.shapes.add_textbox(Inches(x), Inches(y), Inches(w), Inches(h))
    tf = tb.text_frame
    tf.word_wrap = True
    tf.margin_left = 0; tf.margin_right = 0
    tf.margin_top = 0; tf.margin_bottom = 0
    for i, line in enumerate(lines):
        p = tf.paragraphs[0] if i == 0 else tf.add_paragraph()
        p.space_before = Pt(0 if i == 0 else space)
        p.space_after = Pt(0)
        r = p.add_run(); r.text = line
        r.font.size = Pt(size); r.font.name = "Microsoft YaHei"
        r.font.bold = bold; r.font.color.rgb = color
    return tb

def hline(y, x=7.15, w=5.43):
    from pptx.enum.shapes import MSO_SHAPE
    shp = new.shapes.add_shape(MSO_SHAPE.RECTANGLE, Inches(x), Inches(y), Inches(w), Inches(0.008))
    shp.fill.solid(); shp.fill.fore_color.rgb = RGBColor(0xCF, 0xD9, 0xE2)
    shp.line.fill.background(); shp.shadow.inherit = False

tbox(7.15, 2.44, 5.43, 0.28, ["同一台机器上的实测（Apple M4 · Unity 2022.3.62f3c1）"],
     10.5, RGBColor(0x7A, 0x8B, 0x99))

rows = [
    ("22,812", "个原子", "1HVR 蛋白的全部原子，一个没删、没降采样"),
    ("25", "次绘制", "两万多个原子被合并成 25 批，显卡只收到 25 张活"),
    ("1.23", "毫秒／帧", "60 帧的预算一共 16.7 毫秒，这项只占了 7%"),
]
y = 2.86
for num, unit, desc in rows:
    tbox(7.15, y, 1.72, 0.62, [num], 30, RGBColor(0x22, 0x7F, 0x88), True)
    tbox(8.92, y + 0.10, 0.90, 0.30, [unit], 13, RGBColor(0x51, 0x64, 0x76), True)
    tbox(7.15, y + 0.66, 5.43, 0.34, [desc], 11.5, RGBColor(0x51, 0x64, 0x76))
    y += 1.22
    if num != "1.23":
        hline(y - 0.34)

src = new.shapes.add_textbox(Inches(0.75), Inches(6.34), Inches(11.83), Inches(0.62))
tf = src.text_frame; tf.word_wrap = True
tf.margin_left = 0; tf.margin_right = 0; tf.margin_top = 0; tf.margin_bottom = 0
p = tf.paragraphs[0]; p.text = (
    "1HVR 结构：https://www.rcsb.org/structure/1HVR　·　"
    "AutoDock Vina 打分公式与原版源码：https://github.com/forlilab/AutoDock-Vina")
p2 = tf.add_paragraph(); p2.text = (
    "逐项对拍误差 < 0.0001；右侧三项性能数字，是同一个工程在 Apple M4 上的实测")
for _p in (p, p2):
    for r in _p.runs:
        r.font.size = Pt(9.5); r.font.name = "Microsoft YaHei"
        r.font.color.rgb = RGBColor(0x7A, 0x8B, 0x99)

# 全页重编页码
for i, s in enumerate(prs.slides, start=1):
    for sh in s.shapes:
        if sh.name == "Page" and sh.has_text_frame:
            p = sh.text_frame.paragraphs[0]
            if p.runs:
                p.runs[0].text = "%02d" % i
                for r in p.runs[1:]:
                    r._r.getparent().remove(r._r)

prs.save(PATH)
import os
print("slides", len(prs.slides), "bytes", os.path.getsize(PATH))
