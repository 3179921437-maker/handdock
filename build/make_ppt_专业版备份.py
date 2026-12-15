# -*- coding: utf-8 -*-
import copy, os
from pptx import Presentation
from pptx.util import Pt

TPL = "/Users/redz/Documents/deepseek-harness/default-workspace/metamaverse-proposal/template.pptx"
OUT = "/Users/redz/Documents/deepseek-harness/default-workspace/molecular-docking-vr/build/开题汇报-HandDock.pptx"

prs = Presentation(TPL)

def set_runs(p, text):
    runs = p.runs
    if not runs:
        return
    runs[0].text = text
    for r in runs[1:]:
        r._r.getparent().remove(r._r)

def rewrite(tf, lines, size=None):
    """把 text_frame 重写成 lines（每个元素一段），沿用首段格式。"""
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

def one(slide, name):
    xs = by_name(slide, name)
    assert xs, "missing %s" % name
    return xs[0]

def fill(slide, name, lines, size=None, index=0):
    sh = by_name(slide, name)[index]
    rewrite(sh.text_frame, lines if isinstance(lines, list) else [lines], size)

def cells(slide, flat, size=13):
    xs = [s for s in slide.shapes if s.name == "Cell"]
    assert len(xs) == len(flat), "%d cells vs %d values" % (len(xs), len(flat))
    for sh, val in zip(xs, flat):
        rewrite(sh.text_frame, [val], size)

FOOT = "HandDock"

# ---------------- 01 封面 ----------------
s = prs.slides[0]
fill(s, "Kicker", "课程项目开题汇报  ·  元宇宙技术基础")
fill(s, "Title", "HandDock · VR 分子对接协同工作台", 44)
fill(s, "Subtitle", "让研究者用手把配体放进蛋白口袋，把打分函数从数字变成体感", 22)
fill(s, "Team", [
    "小组成员：陈益志、韦一、邵海城、张益豪",
], 17)
fill(s, "Date", "2026 年 12 月 10 日", 15)

# ---------------- 02 项目概览 ----------------
s = prs.slides[1]
fill(s, "Title", "项目概览", 34)
fill(s, "Subtitle", "人手给出初值、机器做局部精修——把分子对接里最薄弱的一段接起来", 18)
fill(s, "Footer", FOOT); fill(s, "Page", "02")
hs = by_name(s, "Panel heading")
rewrite(hs[0].text_frame, ["目标用户与问题"], 22)
rewrite(hs[1].text_frame, ["拟交付的项目"], 22)
cs = by_name(s, "Content")
rewrite(cs[0].text_frame, [
    "服务对象：结构生物学研究者、药物发现前期的建模人员",
    "",
    "使用情境：已知道配体大致作用于哪个口袋，但说不清精确取向",
    "",
    "核心问题：全自动盲对接实测成功率 0%；而人缺乏在三维里判断“该怎么摆”的界面",
], 17)
rewrite(cs[1].text_frame, [
    "项目形态：VR 应用，同时保留桌面模式回退",
    "",
    "核心体验：抓住配体推进口袋，实时看到 kcal/mol 与 RMSD，撞到蛋白壁会泛红震动",
    "",
    "最小成果：两万原子体系实时运行、单一受体三配体、一条完整闭环的可玩原型",
], 17)

# ---------------- 03 选题背景 ----------------
s = prs.slides[2]
fill(s, "Title", "选题背景与需求依据", 34)
fill(s, "Subtitle", "不是“3D 更好看”，而是自动方法在最关键的一段上确实失效", 18)
fill(s, "Footer", FOOT); fill(s, "Page", "03")
hs = by_name(s, "Panel heading")
rewrite(hs[0].text_frame, ["当前情境"], 22); rewrite(hs[1].text_frame, ["项目切入点"], 22)
cs = by_name(s, "Content")
rewrite(cs[0].text_frame, [
    "现有做法：AutoDock Vina 等工具做全自动盲对接，或命令行做局部优化",
    "",
    "主要困难：盲对接几乎必然失败；局部优化极度依赖初值，初值差 3 Å 成功率即掉到 25%",
    "",
    "需求依据：本项目在 1HVR 上实测——盲搜索 0/20，口袋中心随机朝向仅 40%",
], 17)
rewrite(cs[1].text_frame, [
    "机会：主流工具只把“自动”做到极致，把“人先给个好初值”留给了命令行和运气",
    "",
    "改进方向：把配体操作搬进 VR，让“先放对”这一步由人的空间直觉完成",
    "",
    "适用边界：已知口袋、已知配体的精修场景；不做全新靶点发现，不做分子动力学",
], 17)

# ---------------- 04 案例比较 ----------------
s = prs.slides[3]
fill(s, "Title", "相关案例与方案比较", 34)
fill(s, "Subtitle", "对标两个最接近的交互式对接工作，明确借鉴点与差异", 18)
fill(s, "Footer", FOOT); fill(s, "Page", "04")
hs = by_name(s, "Panel heading")
for sh, t in zip(hs, ["比较维度", "DockIT（VR）", "Udock（桌面）", "本项目 HandDock"]):
    rewrite(sh.text_frame, [t], 15)
cells(s, [
    "目标用户", "结构生物学家", "教学与公众科普", "已知口袋的建模者",
    "核心功能", "VR 柔性受体对接（含 12 人用户研究）", "交互式多体对接，简化打分", "VR 刚体对接 + Vina 打分 + 体感反馈",
    "主要局限", "需预先准备受体柔性数据", "打分为简化 LJ+Coulomb，非 Vina", "单受体单配体，规模有限",
    "可借鉴点", "用户研究的设计方法", "低门槛交互范式", "打分真实、结果可量化验收",
], 13)

# ---------------- 05 目标与范围 ----------------
s = prs.slides[4]
fill(s, "Title", "项目目标与范围", 34)
fill(s, "Subtitle", "把目标写成能现场检查的三件事，以及明确不做的边界", 18)
fill(s, "Footer", FOOT); fill(s, "Page", "05")
hs = by_name(s, "Panel heading")
rewrite(hs[0].text_frame, ["本学期必须完成"], 22); rewrite(hs[1].text_frame, ["可选扩展与边界"], 22)
cs = by_name(s, "Content")
rewrite(cs[0].text_frame, [
    "目标 1  渲染：22812 原子的蛋白在 Unity 中 25 个 draw call、1.23 ms 一帧",
    "",
    "目标 2  打分：源码级复现 Vina 打分函数，与参考实现误差 < 1e-4",
    "",
    "目标 3  闭环：拖动配体、实时分数、一键精修、RMSD 判定的完整循环",
    "",
    "验收依据：现场演示 + 录屏 + 上列三组实测记录",
], 16)
rewrite(cs[1].text_frame, [
    "可选扩展：若后续取得头显，追加真机部署与双人旁观模式",
    "",
    "暂不涉及：柔性受体、分子动力学、全新靶点发现、打分函数本身的改进",
    "",
    "限制条件：组内暂无 VR 头显（用 XR Device Simulator 开发）；教室网络不可用（交付本地包）",
], 16)

# ---------------- 06 研究内容与关键问题 ----------------
s = prs.slides[5]
fill(s, "Title", "研究内容与关键问题", 34)
fill(s, "Subtitle", "三块研究内容，最终指向一个可以用数据回答的问题", 18)
fill(s, "Footer", FOOT); fill(s, "Page", "06")
hs = by_name(s, "Panel heading")
rewrite(hs[0].text_frame, ["拟开展的研究内容"], 22); rewrite(hs[1].text_frame, ["关键问题与验证方法"], 22)
cs = by_name(s, "Content")
rewrite(cs[0].text_frame, [
    "内容 1：真实打分函数的工程化——把 Vina 的五项势函数搬进实时循环",
    "",
    "内容 2：VR 交互范式——抓取、推入、旋转与体感反馈的映射设计",
    "",
    "内容 3：人机协同有效性——人的初值加机器精修，对比纯机器",
], 17)
rewrite(cs[1].text_frame, [
    "关键问题：VR 里的人机协同，能否把“中间那一段”的成功率提上去？",
    "",
    "研究方法：同体系、同精修器，对比 随机初值 / 随机初值+精修 / 人给初值+精修",
    "",
    "验证依据：RMSD < 2 Å 成功率、收敛所需精修次数、任务完成耗时",
], 17)

# ---------------- 07 用户流程 ----------------
s = prs.slides[6]
fill(s, "Title", "用户流程与核心体验", 34)
fill(s, "Subtitle", "从进入场景到判定成功的四个环节", 18)
fill(s, "Footer", FOOT); fill(s, "Page", "07")
steps = by_name(s, "Step"); details = by_name(s, "Detail")
step_txt = ["① 进入 · 准备", "② 核心操作", "③ 反馈 · 交互", "④ 完成任务"]
det_txt = [
    ["加载蛋白与配体，自动对焦到结合口袋", "剖开蛋白壁，只保留口袋周围 15 Å"],
    ["抓住配体，沿视线推进口袋", "左右手分别负责平移与旋转"],
    ["HUD 实时显示 kcal/mol 与 RMSD", "压进蛋白壁时泛红并触发手柄震动"],
    ["一键触发刚体局部精修，落到最近极小", "RMSD < 2 Å 判定为对接成功"],
]
for i in range(4):
    rewrite(steps[i].text_frame, [step_txt[i]], 16)
    rewrite(details[i].text_frame, det_txt[i], 13)

# ---------------- 08 技术路线 ----------------
s = prs.slides[7]
fill(s, "Title", "总体方案与技术路线", 34)
fill(s, "Subtitle", "三层结构：交互在应用层，算力在本机，数据来自公共结构库", 18)
fill(s, "Footer", FOOT); fill(s, "Page", "08")
layers = by_name(s, "Layer"); modules = by_name(s, "Modules")
lay_txt = ["交互层", "应用层", "资源与数据层"]
mod_txt = [
    ["VR 手柄抓取 · 桌面键鼠回退", "XR Interaction Toolkit + Device Simulator"],
    ["Vina 打分 · 刚体精修", "口袋聚焦剖面 · HUD 体感反馈"],
    ["RCSB PDB 结构 · 自写 Instancing Shader", "Unity 2022.3.62f3c1"],
]
for i in range(3):
    rewrite(layers[i].text_frame, [lay_txt[i]], 18)
    rewrite(modules[i].text_frame, mod_txt[i], 13)
hs = by_name(s, "Panel heading"); cs = by_name(s, "Content")
rewrite(hs[0].text_frame, ["技术选择理由"], 20)
rewrite(cs[0].text_frame, [
    "Unity + Built-in 管线 —— 单文件两万原子实时渲染，无需重写渲染管线",
    "",
    "Vina 打分源码级复现 —— 分数可复现、可对照、可写进报告",
    "",
    "关键依赖：Unity 2022.3.62f3c1  ·  桌面模式已验证，VR 模式走 Device Simulator  ·  全程无网络依赖",
], 15)

# ---------------- 09 难点与可行性 ----------------
s = prs.slides[8]
fill(s, "Title", "现有进展与关键难点", 34)
fill(s, "Subtitle", "三个难点我们已经各用可运行的原型走过一轮，说说现在的进度", 18)
fill(s, "Footer", FOOT); fill(s, "Page", "09")
hs = by_name(s, "Panel heading"); cs = by_name(s, "Content")
rewrite(hs[0].text_frame, ["主要难点与验证"], 22); rewrite(hs[1].text_frame, ["已有条件"], 22)
rewrite(cs[0].text_frame, [
    "难点 1  两万原子实时渲染 —— 已完成：25 draw call、1.23 ms/帧",
    "",
    "难点 2  VR 交互的精度与眩晕 —— 先用 Device Simulator 测帧率，再上真机；帧率不足则降原子数",
    "",
    "难点 3  分数会“骗人” —— −99.9 未必比 −95.3 正确，故必须同时呈现几何证据",
], 16)
rewrite(cs[1].text_frame, [
    "团队基础：Unity 课程与项目经验；面向对象、图形学与线性代数基础",
    "",
    "可用资源：M4 Mac、Unity 2022.3 中国版、RCSB PDB 公共结构、XR Device Simulator",
    "",
    "初步进展：打分复现、渲染实测、可玩原型、六组闭环实验已全部完成",
], 16)

# ---------------- 10 分工 ----------------
s = prs.slides[9]
fill(s, "Title", "进度计划与团队分工", 34)
fill(s, "Subtitle", "以 12 月 10 日开题为起点往后排，具体截止时间以课程通知为准", 18)
fill(s, "Footer", FOOT); fill(s, "Page", "10")
hs = by_name(s, "Panel heading")
for sh, t in zip(hs, ["阶段", "时间", "交付物", "负责人"]):
    rewrite(sh.text_frame, [t], 15)
cells(s, [
    "需求与原型", "已完成", "开题报告 / 交互原型", "陈益志",
    "核心开发", "约 2 周", "可运行的 VR 闭环版本", "韦一、张益豪",
    "联调与测试", "约 2 周", "测试记录 / 修复版本", "邵海城",
    "展示与提交", "最后 1 周", "演示视频 / 报告 / 源码", "陈益志",
], 13)

# ---------------- 11 预期成果 ----------------
s = prs.slides[10]
fill(s, "Title", "预期成果与验收标准", 34)
fill(s, "Subtitle", "每一条都能在汇报现场检查", 18)
fill(s, "Footer", FOOT); fill(s, "Page", "11")
hs = by_name(s, "Panel heading")
for sh, t in zip(hs, ["成果", "完成标准", "验证方式"]):
    rewrite(sh.text_frame, [t], 15)
cells(s, [
    "可运行原型", "加载 → 拖动 → 实时打分 → 精修 → 判定 全流程无阻断", "现场演示 / 录屏",
    "功能与性能", "两万原子 ≥ 60 fps；打分与参考实现误差 < 1e-4", "Unity Profiler 截图 / 对照表",
    "体验与反馈", "无 VR 经验者 5 分钟内完成一次对接", "组内成员 + 同学试用记录",
    "提交材料", "源码、报告、资源授权说明齐备", "清单核对",
], 13)

# ---------------- 12 风险 ----------------
s = prs.slides[11]
fill(s, "Title", "风险与应对方案", 34)
fill(s, "Subtitle", "提前说清触发条件与降级路径", 18)
fill(s, "Footer", FOOT); fill(s, "Page", "12")
hs = by_name(s, "Panel heading"); cs = by_name(s, "Content")
rewrite(hs[0].text_frame, ["技术与资源风险"], 22); rewrite(hs[1].text_frame, ["协作与交付风险"], 22)
rewrite(cs[0].text_frame, [
    "风险：一体机帧率不达标，或始终无法在真机验证",
    "",
    "触发条件：联调阶段稳定帧率 < 72 fps，或设备不可用",
    "",
    "应对：降原子数 / 加 LOD；桌面模式本身可完整交付，VR 为增强项",
], 16)
rewrite(cs[1].text_frame, [
    "风险：联调延误导致核心闭环不完整",
    "",
    "触发条件：核心开发阶段结束时核心功能未跑通",
    "",
    "应对：收缩到单受体三配体，砍掉全部扩展功能；合规上 Vina 为 Apache-2.0、结构数据为公共数据",
], 16)

# ---------------- 13 结束页 ----------------
s = prs.slides[12]
fill(s, "Title", "请各位老师指导", 34)
fill(s, "Subtitle", "HandDock · VR 分子对接协同工作台", 18)
fill(s, "Footer", FOOT); fill(s, "Page", "13")
fill(s, "Closing", "我们计划完成", 16)
fill(s, "Summary", [
    "面向结构生物学研究者的分子对接初值确定与局部精修",
    "",
    "用可运行的 VR 原型、以 RMSD < 2 Å 的成功率验证其有效性",
], 16)
fill(s, "Discussion", "还想请老师指点：对照实验怎么设计，才能把“人的初值”单独摘出来？", 14)

os.makedirs(os.path.dirname(OUT), exist_ok=True)
prs.save(OUT)
print("saved", OUT, os.path.getsize(OUT))
