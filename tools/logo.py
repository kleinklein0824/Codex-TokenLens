"""Generate the small TokenLens mark used by the companion overlay."""
from pathlib import Path
from PIL import Image, ImageDraw
import math

folder = Path(__file__).resolve().parents[1] / "plugins" / "token-lens" / "assets"
size = 1024
canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
draw = ImageDraw.Draw(canvas)
scale = size / 100.0

# A pair of open, softly colored rings keeps the mark legible at 20-28 px.
def point(angle, radius):
    radians = math.radians(angle)
    return ((50 + math.cos(radians) * radius) * scale,
            (50 + math.sin(radians) * radius) * scale)


def gradient_arc(start, end, radius, width, colors):
    steps = 420
    points = [point(start + (end - start) * i / steps, radius) for i in range(steps + 1)]
    for i in range(steps):
        t = i / max(1, steps - 1)
        r = int(colors[0][0] * (1 - t) + colors[1][0] * t)
        g = int(colors[0][1] * (1 - t) + colors[1][1] * t)
        b = int(colors[0][2] * (1 - t) + colors[1][2] * t)
        draw.line([points[i], points[i + 1]], fill=(r, g, b, 245), width=int(width * scale))
    cap = width * scale / 2
    for (x, y), color in zip((points[0], points[-1]), colors):
        draw.ellipse((x - cap, y - cap, x + cap, y + cap), fill=(*color, 245))


# The gaps make the logo read as a control, rather than a filled application tile.
gradient_arc(202, 344, 30, 7.5, ((116, 82, 220), (74, 152, 235)))
gradient_arc(22, 164, 30, 7.5, ((64, 145, 235), (145, 83, 220)))

canvas.resize((256, 256), Image.Resampling.LANCZOS).save(folder / "lens.png")
canvas.save(folder / "lens.ico", sizes=[(n, n) for n in (16, 20, 24, 32, 40, 48, 64, 128, 256)])
