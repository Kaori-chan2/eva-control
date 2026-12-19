"""Draws the program icon (app/eva.ico): the EVA headset mark in LED green on a dark rounded tile.
Each size is drawn on its own (8x supersampled) so small sizes stay crisp."""
from PIL import Image, ImageDraw
import pathlib

BG, LED = (19, 20, 24, 255), (61, 220, 132, 255)

def draw(size):
    S = 8; n = size * S; u = n / 32
    im = Image.new("RGBA", (n, n), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.rounded_rectangle([0, 0, n - 1, n - 1], radius=7 * u, fill=BG)
    w = round(3.0 * u)
    # band: arc + short straight sides
    d.arc([6.5 * u, 6.0 * u, 25.5 * u, 25.0 * u], 180, 360, fill=LED, width=w)
    d.line([6.5 * u + w / 2 - u * 0.05, 15.5 * u, 6.5 * u + w / 2 - u * 0.05, 19 * u], fill=LED, width=w)
    d.line([25.5 * u - w / 2, 15.5 * u, 25.5 * u - w / 2, 19 * u], fill=LED, width=w)
    # ear cups
    d.rounded_rectangle([4.0 * u, 16.5 * u, 11.0 * u, 27.0 * u], radius=3 * u, fill=LED)
    d.rounded_rectangle([21.0 * u, 16.5 * u, 28.0 * u, 27.0 * u], radius=3 * u, fill=LED)
    return im.resize((size, size), Image.LANCZOS)

sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
imgs = [draw(s) for s in sizes]
out = pathlib.Path(__file__).resolve().parent.parent / "app" / "eva.ico"
imgs[-1].save(out, sizes=[(s, s) for s in sizes], append_images=imgs[:-1])
imgs[-1].save(out.with_name("eva-icon-preview.png"))
print("wrote", out)
