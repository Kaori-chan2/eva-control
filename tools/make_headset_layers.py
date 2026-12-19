"""Builds the home-page headset layers from evafoto.png:
   eva.png        - the illustration, resized
   eva-emblem.png - mask of the cat emblem's white lines (lit in the connection colour)
   eva-mic.png    - mask of the mic capsule + boom (tinted red when muted)
Coordinates are in a 900x900 reference space measured on the source image.

Usage (from the tools folder):  python make_headset_layers.py evafoto.png ../ui/img   (needs Pillow)"""
import sys
from PIL import Image, ImageDraw, ImageFilter

src, out = sys.argv[1], sys.argv[2]
SIZE = 720
im = Image.open(src).convert("RGBA").resize((SIZE, SIZE), Image.LANCZOS)
im.save(f"{out}/eva.png", optimize=True)
k = SIZE / 900

def scaled(pts): return [(x * k, y * k) for x, y in pts]

# --- emblem: bright pixels inside the cat's box on the grey plate
em = Image.new("L", im.size, 0)
px, mp = im.load(), em.load()
x0, y0, x1, y1 = [int(v * k) for v in (643, 604, 708, 702)]
for y in range(y0, y1):
    for x in range(x0, x1):
        r, g, b, a = px[x, y]
        if a > 0 and (r + g + b) / 3 > 185:
            mp[x, y] = 255
em = em.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(0.6))
Image.merge("RGBA", (em, em, em, em)).save(f"{out}/eva-emblem.png", optimize=True)

# --- mic: capsule ellipse + boom path, limited to the drawing's own pixels
mic = Image.new("L", im.size, 0)
d = ImageDraw.Draw(mic)
d.ellipse(scaled([(131, 653), (217, 735)]), fill=255)
boom = [(200, 709), (230, 735), (265, 757), (300, 772), (350, 783), (400, 789), (455, 788), (507, 781), (555, 773), (600, 765), (612, 763)]
d.line(scaled(boom), fill=255, width=int(15 * k), joint="curve")
alpha = im.getchannel("A")
mic = Image.composite(mic, Image.new("L", im.size, 0), alpha.point(lambda a: 255 if a > 10 else 0))
mic = mic.filter(ImageFilter.GaussianBlur(0.5))
Image.merge("RGBA", (mic, mic, mic, mic)).save(f"{out}/eva-mic.png", optimize=True)
print("ok", im.size)
