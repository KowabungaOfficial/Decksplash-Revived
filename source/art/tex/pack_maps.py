"""1.9.22: copies the map texture sets the maps use into the package (files/Decksplash_Data/DSR/maps).
Albedo, normal and glow maps go as they are; the mask maps (metal / occlusion / smoothness: smooth data) at half size."""
import os, re, sys, glob, shutil
import cv2
B = '/home/claude/build/'
SRC = B + 'assets/maps/'
DST = B + 'pkg/Decksplash Revived/files/Decksplash_Data/DSR/maps/'
src = open(B + 'mod/MapDesigns.cs').read() + open(B + 'mod/MapDesigns2.cs').read()
sets = sorted(set(re.findall(r'SlotDef\.Pbr\("([a-z0-9_]+)"', src)))
os.makedirs(DST, exist_ok=True)
for f in glob.glob(DST + '*'): os.remove(f)
n = 0; total = 0
for st in sets:
    for k in 'anme':
        f = SRC + st + '_' + k + '.jpg'
        if not os.path.exists(f): continue
        out = DST + os.path.basename(f)
        if k == 'm':
            im = cv2.imread(f)
            if im.shape[0] > 256: im = cv2.resize(im, (im.shape[1] // 2, im.shape[0] // 2), interpolation=cv2.INTER_AREA)
            cv2.imwrite(out, im, [cv2.IMWRITE_JPEG_QUALITY, 90])
        else:
            shutil.copy(f, out)
        n += 1; total += os.path.getsize(out)
print(len(sets), 'sets,', n, 'files,', round(total / 1e6, 1), 'MB ->', DST)
