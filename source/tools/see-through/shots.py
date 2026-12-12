import sys, subprocess
from PIL import Image
# args: out.png then groups "map:ox,oy,oz:tx,ty,tz[:fov]"
out = sys.argv[1]; ims = []
for k, a in enumerate(sys.argv[2:]):
    p = a.split(":"); mi = p[0]; o = p[1].split(","); t = p[2].split(","); fov = p[3] if len(p) > 3 else "60"
    subprocess.run(["./render", "out", mi] + o + t + [f"/tmp/s{k}", fov], check=True)
    ims.append(Image.open(f"/tmp/s{k}.ppm"))
cols = 2; rows = (len(ims) + 1) // 2
g = Image.new("RGB", (480 * cols, 320 * rows))
for k, im in enumerate(ims): g.paste(im, ((k % cols) * 480, (k // cols) * 320))
g.save(out)
