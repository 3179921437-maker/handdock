from pptx import Presentation
p=Presentation('开题汇报-HandDock.pptx')
m=p.slide_masters[0]
try:
    print('master bg', m.background.fill.type, m.background.fill.fore_color.rgb)
except Exception as e:
    print('master bg err', e)
l=p.slide_layouts[5]
print('blank layout', l.name)
for ph in l.placeholders: print('  ph', ph.placeholder_format.idx, ph.name)
