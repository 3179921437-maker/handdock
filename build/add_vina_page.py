# -*- coding: utf-8 -*-
"""在第 10 页（可运行原型）后面插入「与官方 Vina 对拍」页，并重编页码。

做法与 add_visual.py 一致：拿第 09 页的两栏版式当模板（Title/Subtitle/Footer/Page
+ 两个 Panel heading + 两条分隔线 + 两个 Content），深拷贝后改写文字，字体与位置全部继承。
可重复执行：若已存在标题为「与官方 Vina 对拍」的页，先删掉再插入。
"""
import copy
from pptx import Presentation

PATH = ("/Users/redz/Documents/deepseek-harness/default-workspace/"
        "molecular-docking-vr/build/开题汇报-HandDock.pptx")

TITLE = "与官方 Vina 对拍"
prs = Presentation(PATH)

# --- 幂等：先删掉旧的对拍页（按标题找，按索引删，避免 slide_id 解析失败）---
for i, s in enumerate(prs.slides):
    if any(sh.has_text_frame and sh.text_frame.text.strip() == TITLE for sh in s.shapes):
        sldIdLst = prs.slides._sldIdLst
        sldIdLst.remove(list(sldIdLst)[i])
        break

tpl = prs.slides[8]                      # 09 页：两栏 + 页码，样式基准
keep_names = ("Title", "Subtitle", "Footer", "Page")

new = prs.slides.add_slide(prs.slide_layouts[5])
copied = []
for sh in tpl.shapes:
    if sh.name in keep_names or sh.name in ("Panel heading", "") or sh.name == "Content":
        new.shapes._spTree.append(copy.deepcopy(sh._element))
        copied.append(sh.name)
print("copied:", copied)

def set_text(shape, lines):
    """按段落改写；段落数不足时复制最后一段的格式补足。"""
    tf = shape.text_frame
    paras = tf.paragraphs
    while len(paras) < len(lines):
        newp = copy.deepcopy(paras[-1]._p)
        paras[-1]._p.addnext(newp)
        paras = tf.paragraphs
    for i, para in enumerate(paras):
        txt = lines[i] if i < len(lines) else ""
        if para.runs:
            para.runs[0].text = txt
            for r in para.runs[1:]:
                r._r.getparent().remove(r._r)
        else:
            para.text = txt

# 左栏 / 右栏按 x 坐标区分（左栏 left < 半宽）
LEFT = [
    "① 同一姿态 · 晶体原位",
    "Total        −13.906",
    "分子间项     −21.222",
    "配体内部项    −3.038",
    "扭转熵        +7.316",
    "",
    "② 官方程序，版本可查",
    "AutoDock Vina 1.2.7",
    "同一 PDB、同一姿态",
]
RIGHT = [
    "① 我们的实现 · 同一姿态",
    "合计         −23.285",
    "gauss1        −4.69",
    "gauss2       −12.50",
    "repuls        +2.55",
    "hydro         −5.87",
    "hbond         −2.77",
    "",
    "② 逐项与 Vina 公式对齐",
    "5 项之和 = 分子间作用",
]

heads = [sh for sh in new.shapes if sh.name == "Panel heading"]
heads.sort(key=lambda sh: sh.left)
set_text(heads[0], ["官方 AutoDock Vina"])
set_text(heads[1], ["本项目 C# 实现"])

bodies = [sh for sh in new.shapes if sh.name == "Content"]
bodies.sort(key=lambda sh: sh.left)
set_text(bodies[0], LEFT)
set_text(bodies[1], RIGHT)

for sh in new.shapes:
    if sh.name == "Title":
        set_text(sh, [TITLE])
    elif sh.name == "Subtitle":
        set_text(sh, ["不是自己说做对了，是跟官方程序在同一个姿态上逐项比过"])

# 底部说明：复制 09 页的脚注文本框，去掉它的长文献行，换成一句可复现说明
foot_src = None
for sh in tpl.shapes:
    if sh.name.startswith("TextBox"):
        foot_src = sh
        break
if foot_src is not None:
    el = copy.deepcopy(foot_src._element)
    new.shapes._spTree.append(el)
    foot = new.shapes[-1]
    set_text(foot, ["差 2.06 kcal/mol：我们输出的是分子间项，Vina 的 Total 另含内部项与扭转熵，两者不可直接比较。"
                    "复现：容器内 `python pipeline/compare_vina.py 1HVR.pdb XK2`。"])

# --- 移到 index 10（成为第 11 页）---
sldIdLst = prs.slides._sldIdLst
ids = list(sldIdLst)
el = ids[-1]
sldIdLst.remove(el)
sldIdLst.insert(10, el)

# --- 重编页码 ---
for i, s in enumerate(prs.slides, 1):
    for sh in s.shapes:
        if sh.name == "Page" and sh.has_text_frame:
            sh.text_frame.paragraphs[0].runs[0].text = "%02d" % i

prs.save(PATH)
print("saved", len(prs.slides), "slides")
