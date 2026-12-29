"""
Generate Crisp Japanese Brush-Calligraphy Ichiraku Ramen Noren Curtain Texture (`一楽ラーメン`)
=============================================================================================
Outputs:
  - Assets/Game/VerticalSlice/Textures/VS_IchirakuNoren_Albedo.png (1024x512 RGBA, CreviceAO in A)
  - Assets/Game/VerticalSlice/Textures/VS_IchirakuNoren_Normal.png (1024x512 OpenGL Normal)
  - Mirrors to Tools/ThreeLookDev/assets/textures/
Designed specifically for the 5 Ichiraku noren curtain flaps:
  Flap 1: 一楽 (stacked vertically in bold traditional crimson brush kanji inside subtle seal ring!)
  Flap 2: ラ
  Flap 3: ー
  Flap 4: メ
  Flap 5: ン
"""

import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
UNITY_TEX = os.path.join(ROOT, "Assets", "Game", "VerticalSlice", "Textures")
THREE_TEX = os.path.join(ROOT, "Tools", "ThreeLookDev", "assets", "textures")
DOCS_DIR = os.path.join(ROOT, "Docs", "Hokage_Upgrade")
os.makedirs(DOCS_DIR, exist_ok=True)


def find_jp_font(size: int):
    candidates = [
        r"C:\Windows\Fonts\yuminb.ttf",   # Yu Mincho Bold (gorgeous traditional brush serifs!)
        r"C:\Windows\Fonts\yumindb.ttf",  # Yu Mincho Demibold
        r"C:\Windows\Fonts\yumin.ttf",
        r"C:\Windows\Fonts\msmincho.ttc",
        r"C:\Windows\Fonts\meiryob.ttc",
        r"C:\Windows\Fonts\YuGothB.ttc",
        r"C:\Windows\Fonts\msgothic.ttc",
    ]
    for p in candidates:
        if os.path.exists(p):
            try:
                f = ImageFont.truetype(p, size)
                print(f"[NOREN] Using Japanese font: {os.path.basename(p)} @ {size}px")
                return f
            except Exception:
                pass
    raise RuntimeError("No Japanese font found in C:\\Windows\\Fonts")


def main():
    W, H = 1024, 512
    # Start from our hand-painted VS_LinenNoren_Albedo.png fabric texture for rich woven linen grain!
    linen_path = os.path.join(UNITY_TEX, "VS_LinenNoren_Albedo.png")
    if os.path.exists(linen_path):
        linen = Image.open(linen_path).convert("RGB").resize((W, H), Image.Resampling.LANCZOS)
        base = np.asarray(linen, dtype=np.float32)
        # Brighten softly to authentic clean cream-white Japanese noren linen
        base = np.clip(base * 0.28 + np.array([248.0, 242.0, 229.0]) * 0.75, 0, 255)
    else:
        base = np.full((H, W, 3), [245.0, 239.0, 226.0], dtype=np.float32)

    # Subtle vertical cloth fold shading across the 5 curtain panels
    xx = np.linspace(0, 5.0 * np.pi * 2.0, W, endpoint=False)[None, :]
    yy = np.linspace(0, 1.0, H)[:, None]
    fold = 1.0 - 0.045 * (0.5 - 0.5 * np.cos(xx)) - 0.04 * (yy ** 1.8)
    base = np.clip(base * fold[:, :, None], 0, 255).astype(np.uint8)

    img = Image.fromarray(base, mode="RGB")
    draw = ImageDraw.Draw(img)

    # Traditional crimson top trim band & subtle bottom border accent
    crimson = (182, 26, 22)
    ink_dark = (36, 24, 20)
    draw.rectangle([0, 0, W, 38], fill=crimson)
    draw.rectangle([0, 38, W, 44], fill=(135, 18, 16))
    draw.rectangle([0, H - 14, W, H], fill=(224, 212, 192))

    # Subtle panel divider seam lines so each flap reads crisply
    pw = W / 5.0
    for i in range(1, 5):
        sx = int(round(i * pw))
        draw.line([(sx, 44), (sx, H)], fill=(195, 184, 168), width=4)

    # Render crisp authentic Japanese calligraphy centered in each of the 5 noren flaps:
    # Flap 0: 一楽 (classic Ichiraku stacked seal!) | Flap 1: ラ | Flap 2: ー | Flap 3: メ | Flap 4: ン
    font_ichiraku = find_jp_font(124)
    font_kana = find_jp_font(168)

    # Flap 0: Traditional red emblem ring + stacked bold 一 楽
    cx0 = int(pw * 0.50)
    cy0 = int(H * 0.54)
    # Subtle red crest frame around 一楽
    draw.rounded_rectangle([cx0 - 78, 72, cx0 + 78, H - 44], radius=18, outline=crimson, width=6)
    for ch, cy in [("一", 174), ("楽", 334)]:
        bbox = draw.textbbox((0, 0), ch, font=font_ichiraku)
        tw, th = bbox[2] - bbox[0], bbox[3] - bbox[1]
        tx = cx0 - tw // 2 - bbox[0]
        ty = cy - th // 2 - bbox[1]
        # Bold brush stroke pass (slight offset thickening for true calligraphic weight!)
        for ox, oy in [(-2, 0), (2, 0), (0, -2), (0, 2), (0, 0)]:
            draw.text((tx + ox, ty + oy), ch, font=font_ichiraku, fill=crimson)

    # Flaps 1..4: Bold crimson katakana ラ ー メ ン
    for idx, ch in enumerate(["ラ", "ー", "メ", "ン"], start=1):
        cx = int(pw * (idx + 0.50))
        cy = int(H * 0.54)
        bbox = draw.textbbox((0, 0), ch, font=font_kana)
        tw, th = bbox[2] - bbox[0], bbox[3] - bbox[1]
        tx = cx - tw // 2 - bbox[0]
        ty = cy - th // 2 - bbox[1]
        for ox, oy in [(-2, 0), (2, 0), (0, -2), (0, 2), (0, 0)]:
            draw.text((tx + ox, ty + oy), ch, font=font_kana, fill=crimson)

    # Blend subtle linen weave texture gently over the crimson ink so ink looks genuinely dyed into cloth!
    final_rgb = np.asarray(img, dtype=np.float32)
    weave = (base.mean(axis=-1, keepdims=True) / 235.0)
    final_rgb = np.clip(final_rgb * (0.86 + 0.14 * weave), 0, 255).astype(np.uint8)

    # Pack Crevice AO in Alpha (bright crisp linen = 242, subtle seam AO = 205)
    ao = np.full((H, W), 244, dtype=np.uint8)
    for i in range(1, 5):
        sx = int(round(i * pw))
        ao[:, max(0, sx - 3):min(W, sx + 4)] = 195
    rgba = np.dstack([final_rgb, ao])

    # Crisp linen normal map from cloth folds
    lum = (0.299 * final_rgb[:, :, 0] + 0.587 * final_rgb[:, :, 1] + 0.114 * final_rgb[:, :, 2]) / 255.0
    gx = (np.roll(lum, -1, axis=1) - np.roll(lum, 1, axis=1)) * 0.65
    gy = (np.roll(lum, -1, axis=0) - np.roll(lum, 1, axis=0)) * 0.65
    nx, ny, nz = -gx, gy, np.ones_like(gx)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    nrm = np.clip(np.stack([(nx * inv * 0.5 + 0.5) * 255, (ny * inv * 0.5 + 0.5) * 255, (nz * inv * 0.5 + 0.5) * 255], axis=-1), 0, 255).astype(np.uint8)

    for out_d in (UNITY_TEX, THREE_TEX):
        Image.fromarray(rgba, "RGBA").save(os.path.join(out_d, "VS_IchirakuNoren_Albedo.png"), optimize=True)
        Image.fromarray(nrm, "RGB").save(os.path.join(out_d, "VS_IchirakuNoren_Normal.png"), optimize=True)
    Image.fromarray(final_rgb, "RGB").save(os.path.join(DOCS_DIR, "verify_ichiraku_noren.png"))
    print("[NOREN] Saved VS_IchirakuNoren_{Albedo,Normal}.png (1024x512)!")


if __name__ == "__main__":
    main()
