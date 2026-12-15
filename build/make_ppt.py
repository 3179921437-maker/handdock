# -*- coding: utf-8 -*-
"""HandDock 开题汇报 —— 白话版
目标：老师不一定懂分子对接，组长自己是外行。每一页只讲一件事，术语第一次出现就地解释。
"""
import copy, os
from pptx import Presentation
from pptx.util import Pt, Inches, Emu
from pptx.dml.color import RGBColor
from pptx.enum.text import PP_ALIGN, MSO_ANCHOR

TPL = "/Users/redz/Documents/deepseek-harness/default-workspace/metamaverse-proposal/template.pptx"
BUILD = "/Users/redz/Documents/deepseek-harness/default-workspace/molecular-docking-vr/build/"
OUT = BUILD + "开题汇报-HandDock.pptx"

DARK = RGBColor(0x17, 0x32, 0x4D)
BODY = RGBColor(0x51, 0x64, 0x76)
ACCENT = RGBColor(0x22, 0x7F, 0x88)
LIGHT = RGBColor(0xE4, 0xEB, 0xF0)
RULE = RGBColor(0xCF, 0xD9, 0xE2)
WHITE = RGBColor(0xFF, 0xFF, 0xFF)

prs = Presentation(TPL)

# ---------- 基础工具 ----------
def set_runs(p, text):
    runs = p.runs
    if not runs:
        p.text = text
        return
    runs[0].text = text
    for r in runs[1:]:
        r._r.getparent().remove(r._r)

def rewrite(tf, lines, size=None):
    ps = list(tf.paragraphs)
    tmpl = copy.deepcopy(ps[0]._p)
    for p in ps[1:]:
        p._p.getparent().remove(p._p)
    set_runs(tf.paragraphs[0], lines[0])
    prev = tf.paragraphs[0]._p
    for line in lines[1:]:
        newp = copy.deepcopy(tmpl)
        prev.addnext(newp)
        prev = newp
    for i, line in enumerate(lines):
        set_runs(tf.paragraphs[i], line)
        if size:
            for r in tf.paragraphs[i].runs:
                r.font.size = Pt(size)

def by_name(slide, name):
    return [s for s in slide.shapes if s.name == name]

def one(slide, name, idx=0):
    return by_name(slide, name)[idx]

def fill(slide, name, lines, size=None, idx=0):
    sh = by_name(slide, name)[idx]
    rewrite(sh.text_frame, lines if isinstance(lines, list) else [lines], size)

def cells(slide, flat, size=None):
    xs = [s for s in slide.shapes if s.name == "Cell"]
    assert len(xs) == len(flat), "%d cells vs %d values" % (len(xs), len(flat))
    for sh, val in zip(xs, flat):
        rewrite(sh.text_frame, [val], size)

def drop(slide, pred):
    for sh in list(slide.shapes):
        if pred(sh):
            sh._element.getparent().remove(sh._element)

def tb(slide, x, y, w, h, lines, size=16, color=BODY, bold=False,
       align=PP_ALIGN.LEFT, anchor=MSO_ANCHOR.TOP, space=6):
    box = slide.shapes.add_textbox(Inches(x), Inches(y), Inches(w), Inches(h))
    tf = box.text_frame
    tf.word_wrap = True
    tf.vertical_anchor = anchor
    tf.margin_left = 0; tf.margin_right = 0
    tf.margin_top = 0; tf.margin_bottom = 0
    for i, line in enumerate(lines):
        p = tf.paragraphs[0] if i == 0 else tf.add_paragraph()
        p.alignment = align
        p.space_before = Pt(0 if i == 0 else space)
        p.space_after = Pt(0)
        r = p.add_run()
        r.text = line
        r.font.size = Pt(size)
        r.font.name = "Microsoft YaHei"
        r.font.bold = bold
        r.font.color.rgb = color
    return box

def rect(slide, x, y, w, h, fill_rgb, line_rgb=None, radius=None):
    from pptx.enum.shapes import MSO_SHAPE
    shp = slide.shapes.add_shape(
        MSO_SHAPE.ROUNDED_RECTANGLE if radius else MSO_SHAPE.RECTANGLE,
        Inches(x), Inches(y), Inches(w), Inches(h))
    shp.fill.solid(); shp.fill.fore_color.rgb = fill_rgb
    if line_rgb is None:
        shp.line.fill.background()
    else:
        shp.line.color.rgb = line_rgb; shp.line.width = Pt(1)
    if radius:
        try:
            shp.adjustments[0] = radius
        except Exception:
            pass
    shp.shadow.inherit = False
    return shp

FOOT = "HandDock"

def head(s, title, sub, page):
    fill(s, "Title", title, 32)
    fill(s, "Subtitle", sub, 17)
    fill(s, "Footer", FOOT, 11)
    fill(s, "Page", page, 13)

def panels(s, left_h, right_h):
    hs = by_name(s, "Panel heading")
    rewrite(hs[0].text_frame, [left_h], 20)
    rewrite(hs[1].text_frame, [right_h], 20)


def src(slide, y, text, h=0.30):
    """页脚上方的小字出处，用来把结论钉在可查的公开来源上。"""
    box = tb(slide, 0.75, y, 11.83, h, text.split("\n"), 9.5, RGBColor(0x7A, 0x8B, 0x99))
    return box

# ================= 01 封面 =================
s = prs.slides[0]
fill(s, "Kicker", "课程项目开题汇报  ·  元宇宙技术基础", 13)
fill(s, "Title", "HandDock：用 VR 手动摆分子", 42)
fill(s, "Subtitle", "戴上头显，用手把药物小分子放进蛋白质的凹坑，分数实时显示", 21)
fill(s, "Team", ["小组成员：陈益志、韦一、邵海城、张益豪"], 16)
fill(s, "Date", "2026 年 12 月 10 日", 14)

# ================= 02 一句话先说清楚 =================
s = prs.slides[1]
head(s, "项目概览", "蛋白是把锁，小分子是钥匙；我们给“插钥匙”这一步做一个 VR 工作台", "02")
panels(s, "打个比方", "我们做的是这件事")
cs = by_name(s, "Content")
rewrite(cs[0].text_frame, [
    "蛋白质＝一把锁，表面有个凹坑",
    "凹坑叫“口袋”，小分子要从这里插进去",
    "",
    "药物小分子＝钥匙",
    "",
    "“分子对接”＝找出钥匙怎么插",
    "这是设计新药的第一步",
], 17)
rewrite(cs[1].text_frame, [
    "现在：要么全靠软件自动算，",
    "要么在命令行里敲参数硬试",
    "",
    "我们做：戴上 VR，用手把钥匙",
    "推进锁孔，屏幕上实时显示",
    "“插得好不好”的分数",
    "",
    "人负责摆个大概，机器负责最后微调",
], 17)

src(s, 6.48,
    "命令行式对接的代表是 AutoDock Vina：https://vina.scripps.edu　·　"
    "本页的名词与流程按它的官方文档表述，方便对照")

# ================= 03 为什么值得做 =================
s = prs.slides[2]
head(s, "选题背景与需求依据",
     "在公开结构上做了 80 次自动对接，软件正好卡在“中间那一段”", "03")
# 清掉原来的双栏
drop(s, lambda sh: sh.name in ("Panel heading", "Content") or sh.height < Emu(60000))
cards = [
    ("0 / 20", "完全不知道放哪\n让软件自己找", ACCENT),
    ("8 / 20", "告诉它凹坑在哪\n朝向随便", ACCENT),
    ("5 / 20", "朝向对\n位置差 3 埃", ACCENT),
    ("20 / 20", "朝向和位置都对", ACCENT),
]
x0, gap, w, h = 0.75, 0.30, 2.74, 1.62
for i, (num, label, col) in enumerate(cards):
    x = x0 + i * (w + gap)
    rect(s, x, 2.55, w, h, LIGHT, radius=0.06)
    tb(s, x, 2.70, w, 0.62, [num], 30, DARK, True, PP_ALIGN.CENTER)
    tb(s, x + 0.12, 3.35, w - 0.24, 0.72, label.split("\n"), 12, BODY, False, PP_ALIGN.CENTER, space=2)

tb(s, 0.75, 4.42, 11.83, 0.40,
   ["成功率（“摆对了”＝和实验结构差 2 埃以内；1 埃约一个原子直径）"], 12, BODY)
rect(s, 0.75, 4.92, 5.60, 1.62, WHITE, RULE, radius=0.04)
tb(s, 0.98, 5.06, 5.16, 1.40, [
    "结论是",
    "软件在“有明确答案”时很准，",
    "在“要摸索”时基本靠运气。",
], 14, DARK, False, space=4)
rect(s, 6.98, 4.92, 5.60, 1.62, DARK, None, radius=0.04)
tb(s, 7.21, 5.06, 5.16, 1.40, [
    "所以要补的是",
    "人擅长“大概摆对”，缺的是一个",
    "能上手的三维界面——这正是 VR 的强项。",
], 14, WHITE, False, space=4)

src(s, 6.62,
    "1HVR 结构：https://www.rcsb.org/structure/1HVR　·　"
    "AutoDock Vina 1.1.2：https://github.com/forlilab/AutoDock-Vina　·　"
    "每档 20 次、随机种子固定，可复现")

# ================= 04 别人做过什么 =================
s = prs.slides[3]
head(s, "相关案例与方案比较",
     "交互式对接，把“真实打分”接进来", "04")
hs = by_name(s, "Panel heading")
for sh, t in zip(hs, ["对比", "DockIT（VR）", "Udock（桌面）", "我们 HandDock"]):
    rewrite(sh.text_frame, [t], 14)
cells(s, [
    "面向谁", "结构生物学家", "教学、科普", "已知凹坑的建模者",
    "主要功能", "VR 里调受体柔性\n还做了 12 人用户研究", "桌面交互式对接\n打分是简化版", "VR 里摆位\n＋Vina 真实打分＋手感",
    "短板", "要先准备柔性数据", "打分不是 Vina", "规模小：一个蛋白、几个小分子",
    "借鉴什么", "用户研究怎么做", "怎么让外行上手", "把真实分数做成手感",
], 12)

src(s, 6.10,
    "DockIT — Iakovou, Laycock & Hayward, J. Chem. Inf. Model. 2022, 62, 5855–5861"
    "　·　https://dockit.uk　·　https://doi.org/10.1021/acs.jcim.2c01274\n"
    "Udock — Levieux 等, Faraday Discuss. 2014, 169, 425–441"
    "　·　http://udock.fr　·　https://doi.org/10.1039/C3FD00147D", 0.66)

# ================= 05 这学期做出什么 =================
s = prs.slides[4]
head(s, "项目目标与范围",
     "左边是本次要交付的三件，右边是它以后的样子", "05")
panels(s, "此次项目目标", "往后能长成什么样")
cs = by_name(s, "Content")
rewrite(cs[0].text_frame, [
    "① 打开就能转得动",
    "2.3 万个原子，24 次绘制，一帧 1.01 毫秒",
    "",
    "② 分数是真的",
    "照开源软件 AutoDock Vina 的",
    "公式自己实现，和原版对得上，",
    "误差小于 0.0001",
    "",
    "③ 一条完整流程",
    "拿起→推进→看分→微调→判断对不对",
], 15)
rewrite(cs[1].text_frame, [
    "① 头显真机 + 两人同看",
    "一个摆、一个看，边摆边商量",
    "",
    "② 换成别的蛋白",
    "现在是 1HVR 一个，以后能换着加载",
    "",
    "③ 教学场景",
    "当“分子长什么样”的直观教具",
    "",
    "④ 接上更复杂的打分",
    "现在是 Vina，以后能换更好的模型",
], 14)

src(s, 6.52,
    "AutoDock Vina 打分函数：https://vina.scripps.edu　·　"
    "我们按公开公式自行实现，并与官方源码逐项对照，误差 < 0.0001")


# ================= 06 用起来是什么样（原“用户流程”） =================
s = prs.slides[6]
head(s, "用户流程与核心体验", "从戴上头显到判断对错", "07")
steps = by_name(s, "Step"); details = by_name(s, "Detail")
step_txt = ["① 进去", "② 摆进去", "③ 摸得到反馈", "④ 收尾判定"]
det_txt = [
    ["打开蛋白，自动对准凹坑", "把挡视线的蛋白壁剖开，只留凹坑周围"],
    ["右手抓住小分子，往凹坑里推", "左手负责转角度"],
    ["分数在眼前实时跳", "压到蛋白壁会变红、手柄震一下"],
    ["一键让机器微调到位", "和标准答案差 2 埃以内＝成功"],
]
for i in range(4):
    rewrite(steps[i].text_frame, [step_txt[i]], 15)
    rewrite(details[i].text_frame, det_txt[i], 12)

src(s, 6.52,
    "手柄抓取与抓取高亮用 Unity XR Interaction Toolkit："
    "https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@2.6/manual/index.html")

# ================= 07 怎么做（技术路线三层） =================
s = prs.slides[7]
head(s, "总体方案与技术路线",
     "人工操作+本机运行+公开结构库", "08")
layers = by_name(s, "Layer"); modules = by_name(s, "Modules")
lay_txt = ["人在这一层", "算法在这一层", "数据和引擎"]
mod_txt = [
    ["VR 手柄抓取 · 键鼠备用", "XR Interaction Toolkit + 模拟器"],
    ["打分 / 微调 / 剖开蛋白", "分数显示 · 撞墙泛红震动"],
    ["公开结构库 RCSB PDB", "自写渲染着色器 · Unity 2022.3"],
]
for i in range(3):
    rewrite(layers[i].text_frame, [lay_txt[i]], 16)
    rewrite(modules[i].text_frame, mod_txt[i], 12)
hs = by_name(s, "Panel heading"); cs = by_name(s, "Content")
rewrite(hs[0].text_frame, ["为什么这么选"], 18)
rewrite(cs[0].text_frame, [
    "Unity",
    "Windows / macOS 都能打包，",
    "两万多原子能实时跑",
    "",
    "自己实现 Vina 打分",
    "分数可复现、能对着原版核，",
    "写进报告有据可查",
    "",
    "全程不联网",
    "教室也能当场演示",
], 13)

src(s, 6.24,
    "Unity 2022.3：https://unity.com　·　"
    "XR Interaction Toolkit：https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@2.6/manual/index.html\n"
    "RCSB PDB：https://www.rcsb.org　·　AutoDock Vina：https://vina.scripps.edu", 0.62)

# ================= 08 难点与进展 =================
s = prs.slides[8]
head(s, "关键难点与可行性",
     "实际上机跑出的内容", "09")
panels(s, "主要难点", "已有条件")
cs = by_name(s, "Content")
rewrite(cs[0].text_frame, [
    "① 两万多原子会不会卡",
    "已解决：24 次绘制，1.01 毫秒一帧",
    "",
    "② VR 交互好不好用、晕不晕",
    "先用模拟器测帧率，真机再验；",
    "帧率不够就减原子",
    "",
    "③ 分数只能排序，不能判对错",
    "差 1 Å 以上分数差得清楚（每 Å 9–60），",
    "0.5 以内分不清，必须同时看几何",
], 15)
rewrite(cs[1].text_frame, [
    "团队",
    "上过 Unity 课、做过项目，",
    "会面向对象、图形学、线代",
    "",
    "设备与环境",
    "Windows / macOS 双平台开发",
    "（Unity 跨平台打包）",
    "Unity 2022.3 中国版 · XR 模拟器",
    "",
    "已有进展",
    "打分复现、渲染实测、可玩原型、",
    "六组对照实验都已跑完",
], 14)

src(s, 6.26,
    "Vina 打分函数：Trott & Olson, J. Comput. Chem. 2010, 31, 455–461"
    "　·　https://doi.org/10.1002/jcc.21334\n"
    "Unity 引擎：https://unity.com　·　本页数字与第 10 页同源，均为工程内实测", 0.62)

# ================= 09 实测证据（改造原“研究内容”页） =================
s = prs.slides[5]
drop(s, lambda sh: sh.name in ("Panel heading", "Content") or sh.height < Emu(60000))
fill(s, "Title", "研究内容与关键问题", 32)
fill(s, "Subtitle", "研究内容就是这组对照实验：软件在哪种起点下能成功", 15)
fill(s, "Footer", FOOT, 11); fill(s, "Page", "09", 13)

def pic(path, x, width):
    from PIL import Image
    iw, ih = Image.open(path).size
    w = width; h = w * ih / iw
    s.shapes.add_picture(path, Inches(x), Inches(2.28), width=Inches(w))
    return 2.28 + h

bottom = pic(BUILD + "shot_hero.png", 0.75, 5.05)
pic(BUILD + "chart_basin.png", 6.45, 5.85)
tb(s, 0.75, 5.95, 5.30, 0.62,
   ["应用实际运行的一帧：左上角是实时打分面板，底部是操作提示，", "中间那颗带蓝、红标记的小分子就是正被拖进凹坑的配体"], 10.5, BODY)
tb(s, 6.45, 5.95, 6.10, 0.70,
   ["四种起点的成功率（n = 20 / 档，RMSD < 2 埃判成功）：",
    "只有下面两种“知道凹坑在哪”，才明显好转"], 10.5, BODY)

src(s, 6.66,
    "结构 1HVR：https://www.rcsb.org/structure/1HVR　·　"
    "打分与局部优化用 AutoDock Vina 同一套公式：https://vina.scripps.edu")

# ================= 10 分工与时间 =================
s = prs.slides[9]
head(s, "进度计划与团队分工",
     "具体截止时间以课程通知为准", "10")
hs = by_name(s, "Panel heading")
for sh, t in zip(hs, ["阶段", "时间", "要交的东西", "谁负责"]):
    rewrite(sh.text_frame, [t], 14)
cells(s, [
    "需求与原型", "已完成", "开题报告 / 交互原型", "陈益志",
    "核心开发", "约 2 周", "能跑通全流程的 VR 版", "韦一、张益豪",
    "联调与测试", "约 2 周", "测试记录 / 修好的版本", "邵海城",
    "展示与提交", "最后 1 周", "演示视频 / 报告 / 源码", "陈益志",
], 12)

# ================= 11 怎么算做成了 =================
s = prs.slides[10]
# 拆掉原来的表格（表头条 / 三列表头 / 12 个单元格 / 3 条分隔线）
drop(s, lambda sh: sh.name in ("Panel heading", "Cell")
     or sh.height < Emu(60000)
     or (sh.name == "" and sh.width > Inches(11) and sh.height > Inches(0.5)))
head(s, "预期成果与验收标准",
     "每条都有通过线，也都有当场验法", "12")
cards = [
    ("目标 ①", "转得动",
     ["2.3 万个原子稳定 60 帧以上，", "打开即用，没有加载等待"],
     ["现场打开工程，", "看左上角的帧率读数"]),
    ("目标 ②", "分数是真的",
     ["与 AutoDock Vina 原版逐项对照，", "误差小于 0.0001"],
     ["现场跑一遍对拍脚本，", "当场出误差表"]),
    ("目标 ③", "流程走得通",
     ["没玩过 VR 的同学，5 分钟内", "能独立完成一次对接"],
     ["请一位同学当场操作，", "掐表计时"]),
]
gap, w, h = 0.35, 3.71, 3.42
Y0 = 2.62
for i, (tag, title, body, check) in enumerate(cards):
    x = 0.75 + i * (w + gap)
    rect(s, x, Y0, w, h, LIGHT, radius=0.05)
    tb(s, x + 0.28, Y0 + 0.26, w - 0.56, 0.28, [tag], 11.5, ACCENT, True)
    tb(s, x + 0.28, Y0 + 0.60, w - 0.56, 0.50, [title], 24, DARK, True)
    tb(s, x + 0.28, Y0 + 1.24, w - 0.56, 0.24, ["通过线"], 10.5, ACCENT, True)
    tb(s, x + 0.28, Y0 + 1.52, w - 0.56, 0.72, body, 12.5, BODY, space=5)
    tb(s, x + 0.28, Y0 + 2.34, w - 0.56, 0.24, ["当场验"], 10.5, ACCENT, True)
    tb(s, x + 0.28, Y0 + 2.62, w - 0.56, 0.72, check, 12.5, BODY, space=5)

src(s, 6.62,
    "对拍基准用 AutoDock Vina 官方源码：https://github.com/forlilab/AutoDock-Vina　·　"
    "参考构象取晶体结构 1HVR：https://www.rcsb.org/structure/1HVR")

# ================= 12 可能出问题的地方 =================
s = prs.slides[11]
head(s, "风险与应对方案", "触发条件和退路", "12")
panels(s, "技术与资源风险", "协作与交付风险")
cs = by_name(s, "Content")
rewrite(cs[0].text_frame, [
    "风险：头显帧率不够，或暂时没有设备",
    "",
    "例：联调时稳定不到 60 帧，",
    "或者设备不到位",
    "",
    "怎么办：减原子数、加细节分级；",
    "桌面版本身就能完整交付，",
    "VR 是额外功能",
], 14)
rewrite(cs[1].text_frame, [
    "风险：时间不够，主流程没跑通",
    "",
    "例：核心开发阶段结束时，",
    "主流程还断着",
    "",
    "怎么办：收缩到一个蛋白、三个小分子，",
    "砍掉部分扩展功能",
    "",
    "合规：Vina 是 Apache-2.0 开源，",
    "结构数据来自公开库，报告里附授权说明",
], 14)

src(s, 6.50,
    "AutoDock Vina 许可证（Apache-2.0）：https://www.apache.org/licenses/LICENSE-2.0　·　"
    "Vina 项目：https://vina.scripps.edu　·　结构数据：https://www.rcsb.org")

# ================= 13 结束页：保留模板版式，但不编造问题 =================
# 用户明确说“没什么需要问老师的”，所以这一页不做提问页，
# 只做收束：把“我们要做成什么”和“怎么算做成”再压成一句话，
# 最后一行是邀请指正，不是预设好的问题。
s = prs.slides[12]
fill(s, "Title", "请各位老师指导", 32)
fill(s, "Subtitle", "HandDock · 用 VR 手动摆分子", 17)
fill(s, "Footer", FOOT, 11)
# 模板的 Summary / Discussion 两个占位框不用（位置和行距不合适），改用精确摆放的文本框
for nm in ("Summary", "Discussion"):
    for sh in by_name(s, nm):
        sh._element.getparent().remove(sh._element)

fill(s, "Closing", "临走前，三句话", 20)

recap = [
    ("问题在哪", "自动对接在“不知道该往哪放”的时候，20 次里一次都没进对口袋；"
              "而人只要给出一个大致正确的初值，机器就能把它修到 2 埃以内。"),
    ("我们要做什么", "一个戴上就能用手摆初值的 VR 工作台——分数实时反馈，"
                "几何看得见，摆错了当场就能感觉到。"),
    ("怎么算做成", "60 帧、打分误差 < 0.0001、没玩过的人 5 分钟上手。三条都能当场验。"),
]
y = 3.40
for lead, body in recap:
    tb(s, 0.75, y - 0.01, 0.24, 0.32, ["·"], 16, ACCENT, True)
    tb(s, 1.02, y, 11.56, 0.32, [lead], 15, DARK, True)
    tb(s, 1.02, y + 0.36, 11.56, 0.62, [body], 13.5, BODY, space=6)
    y += 0.98

rect(s, 0.75, 6.42, 11.83, 0.012, RULE)
tb(s, 0.75, 6.56, 11.83, 0.30,
   ["以上是我们的开题设想。哪里想窄了、走偏了，请老师直接指出。"],
   14, RGBColor(0x7A, 0x8B, 0x99))


# ---------- 按实际顺序重编页码 ----------
for i, sl in enumerate(prs.slides):
    for sh in sl.shapes:
        if sh.name == "Page" and sh.has_text_frame:
            set_runs(sh.text_frame.paragraphs[0], "%02d" % (i + 1))

prs.save(OUT)
print("saved", OUT, len(prs.slides), "slides", os.path.getsize(OUT), "bytes")
