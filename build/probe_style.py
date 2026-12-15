from pptx import Presentation
p=Presentation('开题汇报-HandDock.pptx')
s=p.slides[1]
for name in ("Title","Subtitle","Footer","Panel heading","Content"):
    sh=[x for x in s.shapes if x.name==name][0]
    r=sh.text_frame.paragraphs[0].runs[0]
    f=r.font
    col=None
    try:
        col=f.color.rgb
    except Exception as e:
        col=('theme?',)
    print(name, 'size',f.size.pt if f.size else None,'bold',f.bold,'name',f.name,'color',col)
# background
bg=s.background
print('bg fill type', bg.fill.type)
try: print('bg rgb', bg.fill.fore_color.rgb)
except Exception as e: print('bg err', e)
