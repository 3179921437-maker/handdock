from pptx import Presentation
p=Presentation('开题汇报-HandDock.pptx')
for i,l in enumerate(p.slide_layouts):
    print(i, l.name, len(l.placeholders))
m=p.slide_masters[0]
print('master themes ok')
