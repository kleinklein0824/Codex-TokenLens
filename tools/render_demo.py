from __future__ import annotations
import math
import random
import shutil
import subprocess
import tempfile
import wave
from array import array
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps

ROOT = Path(__file__).resolve().parents[1]
DOCS = ROOT / "docs"
W, H = 1600, 900
FPS = 24
SEGMENT = 4.5

FONT_CJK = Path(r"C:\Windows\Fonts\msyh.ttc")
FONT_CJK_BOLD = Path(r"C:\Windows\Fonts\msyhbd.ttc")
FONT_LATIN = Path(r"C:\Windows\Fonts\segoeui.ttf")
FONT_LATIN_BOLD = Path(r"C:\Windows\Fonts\seguisb.ttf")

def font(size: int, bold: bool = False, latin: bool = False):
    path = FONT_LATIN_BOLD if latin and bold else FONT_LATIN if latin else FONT_CJK_BOLD if bold else FONT_CJK
    return ImageFont.truetype(str(path), size=size)

def background(seed: int):
    im = Image.new("RGB", (W, H))
    pix = im.load()
    top = (14, 16, 28)
    bottom = (22, 28, 42)
    for y in range(H):
        t = y / (H - 1)
        c = tuple(round(top[i] * (1 - t) + bottom[i] * t) for i in range(3))
        for x in range(W):
            side = max(0.0, 1 - abs(x - W * 0.77) / (W * 0.8))
            pix[x, y] = tuple(min(255, round(c[i] + side * (7 if i == 0 else 9 if i == 1 else 18))) for i in range(3))
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse((850, 90, 1640, 900), fill=(102, 79, 232, 33))
    gd.ellipse((1180, 300, 1780, 1020), fill=(25, 181, 166, 23))
    glow = glow.filter(ImageFilter.GaussianBlur(110))
    im = Image.alpha_composite(im.convert("RGBA"), glow)
    d = ImageDraw.Draw(im)
    rng = random.Random(seed)
    for _ in range(90):
        x, y = rng.randrange(W), rng.randrange(H)
        r = rng.choice((1, 1, 1, 2))
        d.ellipse((x-r, y-r, x+r, y+r), fill=(189, 194, 226, rng.randrange(20, 76)))
    return im

def brand_mark(im, x=92, y=80, scale=1.0):
    d = ImageDraw.Draw(im)
    r = int(22 * scale)
    box = (x, y, x + 2*r, y + 2*r)
    d.arc(box, 208, 45, fill=(133, 104, 247, 255), width=max(2, int(4*scale)))
    d.arc(box, 35, 196, fill=(59, 193, 181, 255), width=max(2, int(4*scale)))
    d.text((x + 58*scale, y - 4*scale), "TokenLens", font=font(int(27*scale), True, True), fill=(244, 245, 252, 255))
    d.text((x + 59*scale, y + 31*scale), "LOCAL CODEX TELEMETRY", font=font(int(11*scale), False, True), fill=(157, 163, 184, 255))

def screenshot_card(im, filename: str, box: tuple[int, int, int, int], radius=24):
    x, y, w, h = box
    shot = Image.open(DOCS / filename).convert("RGB")
    shot = ImageOps.contain(shot, (w, h), method=Image.Resampling.LANCZOS)
    frame = Image.new("RGBA", (w, h), (19, 21, 33, 255))
    sx, sy = (w - shot.width)//2, (h - shot.height)//2
    frame.paste(shot, (sx, sy))
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, w-1, h-1), radius=radius, fill=255)
    shadow = Image.new("RGBA", (w+70, h+80), (0,0,0,0))
    sd = ImageDraw.Draw(shadow)
    sd.rounded_rectangle((28, 28, w+36, h+40), radius=radius+4, fill=(0,0,0,170))
    shadow = shadow.filter(ImageFilter.GaussianBlur(24))
    im.alpha_composite(shadow, (x-28, y-20))
    frame.putalpha(mask)
    im.alpha_composite(frame, (x, y))
    ImageDraw.Draw(im).rounded_rectangle((x, y, x+w-1, y+h-1), radius=radius, outline=(145, 150, 185, 100), width=1)

def draw_scene(index: int, kicker: str, headline: str, subhead: str, image: str | None, detail: list[str], seed: int):
    im = background(seed)
    brand_mark(im)
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((92, 166, 186, 171), radius=3, fill=(125, 99, 236, 230))
    d.text((92, 198), kicker.upper(), font=font(17, True, True), fill=(129, 207, 199, 255))
    title_font = font(58 if len(headline) < 26 else 51, True)
    d.multiline_text((92, 246), headline, font=title_font, fill=(244, 245, 252, 255), spacing=12, stroke_width=0)
    y = 410 if "\n" not in headline else 478
    d.multiline_text((95, y), subhead, font=font(23), fill=(186, 191, 211, 255), spacing=12)
    y2 = 605
    for item in detail:
        d.ellipse((98, y2+8, 107, y2+17), fill=(106, 214, 191, 255))
        d.text((124, y2), item, font=font(18), fill=(213, 216, 230, 255))
        y2 += 45
    if image:
        if image == "preview.png": box = (760, 165, 760, 570)
        elif image == "official.png": box = (1000, 120, 470, 660)
        elif image == "pricing.png": box = (1000, 145, 500, 610)
        elif image == "settings.png": box = (1000, 145, 500, 610)
        elif image == "relay.png": box = (1010, 145, 480, 610)
        else: box = (1010, 145, 480, 610)
        screenshot_card(im, image, box)
    # restrained telemetry trace along the footer
    d = ImageDraw.Draw(im)
    d.line((92, 824, 1508, 824), fill=(124, 131, 160, 48), width=1)
    d.text((94, 844), "TOKENLENS  /  NIGHTSHIFT  /  0.2.1", font=font(12, False, True), fill=(130, 137, 160, 220))
    d.text((1460, 841), f"{index:02d}", font=font(15, True, True), fill=(164, 151, 245, 240))
    return im.convert("RGB")

def synth_audio(path: Path, duration: float):
    rate = 48000
    pcm = array("h")
    melody = (440.0, 523.25, 659.25, 587.33, 523.25, 392.0, 440.0, 659.25, 783.99, 659.25)
    for n in range(int(rate * duration)):
        t = n / rate
        fade = min(1.0, t / 1.5, max(0.0, (duration - t) / 2.0))
        pad = 0.022*math.sin(2*math.pi*55*t) + 0.016*math.sin(2*math.pi*82.41*t) + 0.012*math.sin(2*math.pi*110*t)
        beat_t = t % 2.4
        note = melody[int(t / 2.4) % len(melody)]
        note_env = math.exp(-beat_t * 1.1)
        shimmer = 0.019 * note_env * math.sin(2*math.pi*note*t)
        pulse_t = t % 1.2
        pulse = 0.018 * math.exp(-pulse_t*5.5) * math.sin(2*math.pi*72*pulse_t)
        value = (pad + shimmer + pulse) * fade
        left = int(max(-1, min(1, value * 0.92)) * 32767)
        right = int(max(-1, min(1, value * 0.84 + 0.004*math.sin(2*math.pi*220*t)*fade)) * 32767)
        pcm.extend((left, right))
    with wave.open(str(path), "wb") as f:
        f.setnchannels(2); f.setsampwidth(2); f.setframerate(rate); f.writeframes(pcm.tobytes())

def main():
    DOCS.mkdir(exist_ok=True)
    scenes = [
        ("A NIGHTSHIFT VIEW", "Know every turn.\nKeep your focus.", "Token and context telemetry\nfor your Codex sessions.", "preview.png", ["Context, cache and token usage", "A quiet companion beside Codex" ]),
        ("THE LIVE PICTURE", "Context, made\nvisible.", "See the current turn at a glance,\nwith cache and performance together.", "relay.png", ["Input, output and reasoning", "Cache hit rate and throughput"]),
        ("MODEL PRICING", "Four rates.\nYour model.", "Set input, output, cache read and\ncache write prices per model.", "pricing.png", ["USD or CNY", "Saved separately by mode and model"]),
        ("PERFORMANCE", "Follow the\nshape of a run.", "Throughput, first-token latency,\nelapsed time and output trend.", "official.png", ["Recent request activity", "Official quota snapshots when available"]),
        ("YOUR WORKSPACE", "Small details.\nYour call.", "Choose the theme, placement,\nsession behavior and panel pinning.", "settings.png", ["Optional session following", "A compact desktop companion"]),
        ("LOCAL BY DESIGN", "Your telemetry\nstays on your PC.", "TokenLens reads local Codex session\nlogs and keeps preferences locally.", "waiting.png", ["Windows companion · MIT licensed", "github.com/kleinklein0824/Codex-TokenLens"]),
    ]
    images=[]
    for i, scene in enumerate(scenes, 1):
        frame=draw_scene(i, *scene, seed=140+i)
        tmp=Path(tempfile.gettempdir())/f"tokenlens-demo-scene-{i}.png"
        frame.save(tmp, optimize=True)
        images.append(tmp)
    shutil.copyfile(images[0], DOCS/"demo-poster.png")
    # Social card crops the cinematic poster to GitHub's 2:1 canvas.
    poster=Image.open(DOCS/"demo-poster.png").convert("RGB")
    social=ImageOps.fit(poster, (1280, 640), method=Image.Resampling.LANCZOS, centering=(0.5,0.5))
    social.save(DOCS/"social-preview.png", optimize=True)
    duration=24.5
    with tempfile.TemporaryDirectory(prefix="tokenlens-demo-") as td:
        audio=Path(td)/"ambient.wav"
        synth_audio(audio,duration)
        cmd=["ffmpeg","-y","-hide_banner","-loglevel","error"]
        for image in images: cmd += ["-loop","1","-t",str(SEGMENT),"-i",str(image)]
        cmd += ["-i",str(audio)]
        filters=[]
        for i in range(len(images)):
            filters.append(f"[{i}:v]zoompan=z='min(zoom+0.00035,1.035)':x='iw/2-(iw/zoom/2)':y='ih/2-(ih/zoom/2)':d=1:s={W}x{H}:fps={FPS},trim=duration={SEGMENT},settb=AVTB,setpts=PTS-STARTPTS,fps={FPS},format=yuv420p[v{i}]")
        previous="v0"
        for i in range(1,len(images)):
            out=f"x{i}"
            offset=(SEGMENT-0.5)*i
            filters.append(f"[{previous}][v{i}]xfade=transition=smoothleft:duration=0.5:offset={offset:.2f}[{out}]")
            previous=out
        filters.append(f"[6:a]afade=t=in:d=1.2,afade=t=out:st=22.5:d=2.0,volume=0.72[aout]")
        cmd += ["-filter_complex",";".join(filters),"-map",f"[{previous}]","-map","[aout]","-t",str(duration),"-r",str(FPS),"-c:v","libx264","-preset","medium","-crf","21","-pix_fmt","yuv420p","-c:a","aac","-b:a","128k","-movflags","+faststart",str(DOCS/"tokenlens-demo-0.2.1.mp4")]
        subprocess.run(cmd,check=True)
    print(DOCS/"tokenlens-demo-0.2.1.mp4")

if __name__ == "__main__": main()
