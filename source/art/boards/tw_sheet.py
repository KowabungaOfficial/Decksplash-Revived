import sys, json
from PIL import Image, ImageDraw, ImageFont
res = sys.argv[1]; out = sys.argv[2]
names = [l.strip() for l in open(sys.argv[3])] if len(sys.argv) > 3 else [str(i) for i in range(25)]
font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 16)
tf = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 24)
cw, ch = 380, 230
W, H = 5 * cw + 20, 5 * ch + 70
sheet = Image.new("RGB", (W, H), (32, 32, 32))
d = ImageDraw.Draw(sheet)
d.text((14, 18), "Decksplash Revived 1.9.2 - wheel and truck designs (texture close-ups: wheel face, truck hanger)", font=tf, fill=(240, 240, 240))
for i in range(25):
    wheel = Image.open(f"{res}/board_wheel_{i:02d}.jpg").convert("RGB")
    truck = Image.open(f"{res}/board_truck_{i:02d}.jpg").convert("RGB")
    s = wheel.size[0] / 1024
    face = wheel.crop((int((282-250)*s), int((537-250)*s), int((282+250)*s), int((537+250)*s))).resize((170, 170), Image.LANCZOS)
    hanger = truck.crop((int(10*s), int(515*s), int(770*s), int(985*s))).resize((190, 118), Image.LANCZOS)
    x, y = 10 + (i % 5) * cw, 60 + (i // 5) * ch
    d.rectangle((x, y, x + cw - 10, y + ch - 10), fill=(58, 58, 58))
    sheet.paste(face, (x + 6, y + 40))
    sheet.paste(hanger, (x + 182, y + 66))
    n = names[i] if i < len(names) else str(i)
    if len(n) > 30: n = n[:29] + "."
    d.text((x + 8, y + 10), n, font=font, fill=(235, 235, 235))
sheet.save(out, quality=90)
print(out, sheet.size)
