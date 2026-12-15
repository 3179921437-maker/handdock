# -*- coding: utf-8 -*-
"""导出前量一遍版面：文本是否超出自身框、是否压到页脚线、文本框之间是否重叠。

不依赖眼睛（纯文本模型也能用），但**不能**判断视觉重心好不好。
用法：$PY check_layout.py [pptx]
"""
import sys
from pptx import Presentation
from pptx.util import Emu
from PIL import ImageFont

FONT = "/Applications/Microsoft PowerPoint.app/Contents/Resources/DFonts/msyh.ttc"
LINE = 1.22          # 单倍行距 ≈ 1.22 × 字号
BOTTOM_LIMIT = 6.96  # 页脚线的位置（英寸），正文不许越过

_c = {}
def font(pt):
    k = round(pt * 4)
    if k not in _c:
        _c[k] = ImageFont.truetype(FONT, int(max(pt * 4, 4)))
    return _c[k]

def text_pt(s, pt):
    return font(pt).getlength(s) / 4.0

def need_height(tf, width_in):
    avail = (width_in - Emu(tf.margin_left).inches - Emu(tf.margin_right).inches) * 72
    total = 0.0
    for para in tf.paragraphs:
        pt = 16
        if para.runs and para.runs[0].font.size:
            pt = para.runs[0].font.size.pt
        t = "".join(r.text for r in para.runs)
        if not t:
            total += pt * LINE
            continue
        n = max(1, int(-(-text_pt(t, pt) // avail)))
        total += n * pt * LINE
    return total / 72.0

def main(path):
    prs = Presentation(path)
    bad = 0
    for i, sl in enumerate(prs.slides, 1):
        boxes = []
        for sh in sl.shapes:
            if not sh.has_text_frame or not sh.text_frame.text.strip():
                continue
            if sh.name in ("Page", "Footer"):
                continue
            tf = sh.text_frame
            left = Emu(sh.left).inches
            top = Emu(sh.top).inches
            w = Emu(sh.width).inches
            need = need_height(tf, w)
            if need > Emu(sh.height).inches + 0.06:
                print("TIGHT p%02d %-14s need=%.2f box=%.2f  %s"
                      % (i, sh.name, need, Emu(sh.height).inches, tf.text[:44]))
                bad += 1
            boxes.append((left, top, left + w, top + need, sh.name))
        for b in boxes:
            if b[3] > BOTTOM_LIMIT:
                print("LOW   p%02d %-14s %.2f-%.2f" % (i, b[4], b[1], b[3]))
                bad += 1
        for a in range(len(boxes)):
            for c in range(a + 1, len(boxes)):
                A, B = boxes[a], boxes[c]
                if (min(A[2], B[2]) - max(A[0], B[0]) > 0.08
                        and min(A[3], B[3]) - max(A[1], B[1]) > 0.04):
                    print("OVER  p%02d %s(%.2f-%.2f) x %s(%.2f-%.2f)"
                          % (i, A[4], A[1], A[3], B[4], B[1], B[3]))
                    bad += 1
    print("pages", len(prs.slides), "issues", bad)
    return 1 if bad else 0

if __name__ == "__main__":
    sys.exit(main(sys.argv[1] if len(sys.argv) > 1 else "开题汇报-HandDock.pptx"))
