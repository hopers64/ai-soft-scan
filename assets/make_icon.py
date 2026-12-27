"""Генерирует фирменную иконку AI Soft Scan (PNG + многоразмерный ICO)."""
from pathlib import Path
from PIL import Image, ImageDraw
import numpy as np

HERE = Path(__file__).resolve().parent
S = 16
N = 64 * S

# 3.0: глубокая сине-бирюзовая гамма — визуально отличается от прежней синей иконки.
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
t = np.clip((xx + yy) / (2 * N), 0, 1)[..., None]
c0 = np.array([12, 62, 105], dtype=np.float32)
c1 = np.array([8, 128, 126], dtype=np.float32)
rgb = (c0 * (1 - t) + c1 * t).astype(np.uint8)
canvas = Image.fromarray(rgb, "RGB").convert("RGBA")

mask = Image.new("L", (N, N), 0)
md = ImageDraw.Draw(mask)
md.rounded_rectangle([0, 0, N - 1, N - 1], radius=13 * S, fill=255)
canvas.putalpha(mask)

draw = ImageDraw.Draw(canvas)
ink = (255, 255, 255, 255)


def round_line(points, width, color):
    w = max(1, int(round(width)))
    draw.line([(int(round(x)), int(round(y))) for x, y in points], fill=color, width=w, joint="curve")
    r = w / 2.0
    for x, y in points:
        draw.ellipse([x - r, y - r, x + r, y + r], fill=color)


def p(x, y):
    return (x * S, y * S)


bracket_width = 4.2 * S
for pts in [
    [(19, 28), (19, 22), (22, 19), (28, 19)],
    [(36, 19), (42, 19), (45, 22), (45, 28)],
    [(45, 36), (45, 42), (42, 45), (36, 45)],
    [(28, 45), (22, 45), (19, 42), (19, 36)],
]:
    round_line([p(x, y) for x, y in pts], bracket_width, ink)

round_line([p(15, 32), p(46, 32)], 3.8 * S, ink)
r = 3.75 * S
cx, cy = p(48, 32)
draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(186, 244, 236, 255))

# Сохраняем исходник и ICO.
master = HERE / "app-3.0.png"
canvas.resize((512, 512), Image.LANCZOS).save(master)
icosizes = [(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)]
canvas.resize((256, 256), Image.LANCZOS).save(HERE / "app-3.0.ico", format="ICO", sizes=icosizes)
print("OK", master)
