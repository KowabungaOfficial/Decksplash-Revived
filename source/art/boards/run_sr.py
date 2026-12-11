import sys, os; sys.path.insert(0, '/home/claude/work/boards')
from decks_lib import *
cv2.setNumThreads(2)
im, boxes = load()
sr = cv2.dnn_superres.DnnSuperResImpl_create(); sr.readModel('/home/claude/work/srmodels/EDSR_x2.pb'); sr.setModel('edsr', 2)
for i, (x0, y0, x1, y1) in enumerate(boxes):
    out = 'sr/%02d.png' % i
    if os.path.exists(out): continue
    # one pixel of context around the box
    crop = im[max(0, y0 - 2):y1 + 2, max(0, x0 - 2):x1 + 2]
    cv2.imwrite(out, sr.upsample(crop)); print(i, flush=True)
