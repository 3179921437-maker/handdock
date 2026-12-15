import sys
from pptx import Presentation
p=Presentation(sys.argv[1] if len(sys.argv)>1 else '开题汇报-HandDock.pptx')
print('size', p.slide_width/914400, p.slide_height/914400, 'slides', len(p.slides))
for i,s in enumerate(p.slides):
    print('== slide', i+1)
    for sh in s.shapes:
        t=sh.text_frame.text.replace('\n','|')[:26] if sh.has_text_frame else ''
        print(f'  {sh.name:12s} x={sh.left/914400:5.2f} y={sh.top/914400:5.2f} w={sh.width/914400:5.2f} h={sh.height/914400:5.2f}  {t}')
