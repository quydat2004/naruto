"""
HD Anime Texture Sharpening & Polish Pass for Naruto V2 (2048x2048):
  - Face: Richer sapphire iris with deep upper limbal shadow + luminous turquoise lower glow + crisp twin catchlights,
          sharper tapered fox whiskers, richer golden-amber brows, subtle warm anime cheek blush & nose/mouth depth!
  - Hair: Clean silky golden-sunburst anime strands (warm amber roots -> bright sunlit gold -> luminous tips), ZERO noise!
  - Cloth: Lifts flat black jacket into crisp Shippuden charcoal-navy (#232838) so cel folds & golden rim light shine,
           sharpens Konoha brushed-steel headband + Leaf engraving + rivets, richer tangerine-orange & Uzumaki swirl!
"""

import os
import shutil
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageEnhance

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TEX_DIR = os.path.join(ROOT, "Assets", "Game", "VerticalSlice", "NarutoV2", "Textures")
THREE_TEX_DIR = os.path.join(ROOT, "Tools", "ThreeLookDev", "assets", "textures")


def polish_face():
    path = os.path.join(TEX_DIR, "NarutoV2_Face_BaseColor.png")
    img = Image.open(path).convert("RGBA")
    w, h = img.size  # 2048x2048
    arr = np.array(img, dtype=np.float32)

    # 1. Enrich the Eye Iris tile (bottom row, 2nd tile: x=[w*0.28..w*0.62], y=[h*0.72..h])
    # Detect exact iris bounding box dynamically from blue pixels in lower third!
    lower = arr[int(h * 0.70):, :, :]
    blue_mask = (lower[:, :, 2] > lower[:, :, 0] + 35) & (lower[:, :, 2] > 60)
    ys, xs = np.where(blue_mask)
    if len(xs) > 100:
        x0, x1 = int(xs.min()), int(xs.max())
        y0, y1 = int(ys.min() + int(h * 0.70)), int(ys.max() + int(h * 0.70))
        cx, cy = 0.5 * (x0 + x1), 0.5 * (y0 + y1)
        rad = max(12.0, 0.49 * max(x1 - x0, y1 - y0))

        # Paint an ultra-crisp Storm-4 / Genshin sapphire anime iris directly over the iris region!
        yy, xx = np.mgrid[y0:y1+1, x0:x1+1].astype(np.float32)
        dx = (xx - cx) / rad
        dy = (yy - cy) / rad  # +dy = down in image
        r = np.sqrt(dx * dx + dy * dy)
        ang = np.arctan2(dy, dx)

        # Deep navy limbal outer ring -> rich cobalt mid -> radiant sky-cyan lower crescent!
        rays = 0.5 + 0.5 * np.sin(ang * 26.0 + np.sin(ang * 7.0) * 0.8)
        top_shade = np.clip((dy + 0.55) / 1.15, 0.0, 1.0)
        lower_glow = np.exp(-((dy - 0.34) ** 2) / 0.14) * np.exp(-(dx ** 2) / 0.36) * np.clip(1.0 - (r - 0.78) * 6.0, 0.0, 1.0)

        ir_r = 16.0 + 30.0 * top_shade + 55.0 * lower_glow + 18.0 * rays * top_shade
        ir_g = 62.0 + 115.0 * top_shade + 110.0 * lower_glow + 32.0 * rays * top_shade
        ir_b = 158.0 + 88.0 * top_shade + 75.0 * lower_glow + 24.0 * rays

        # Dark outer iris ring (r in 0.72..0.98) & crisp deep-indigo pupil (r < 0.35)
        limbal = np.clip((r - 0.72) / 0.18, 0.0, 1.0)
        ir_r = ir_r * (1.0 - 0.80 * limbal) + 10.0 * limbal
        ir_g = ir_g * (1.0 - 0.78 * limbal) + 22.0 * limbal
        ir_b = ir_b * (1.0 - 0.54 * limbal) + 78.0 * limbal

        # Authentic anime upper eyelid shadow cast onto top third of iris!
        upper_lid_shade = np.clip((-dy - 0.15) / 0.55, 0.0, 1.0) * 0.58
        ir_r *= (1.0 - upper_lid_shade)
        ir_g *= (1.0 - upper_lid_shade * 0.92)
        ir_b *= (1.0 - upper_lid_shade * 0.65)

        pupil = np.clip((0.36 - r) / 0.04, 0.0, 1.0)
        ir_r = ir_r * (1.0 - pupil) + 10.0 * pupil
        ir_g = ir_g * (1.0 - pupil) + 15.0 * pupil
        ir_b = ir_b * (1.0 - pupil) + 32.0 * pupil

        # Razor-sharp anime specular catchlights (main top-left oval + crisp secondary lower-right sparkle!)
        hl1 = np.exp(-(((dx + 0.30) / 0.19) ** 2 + ((dy + 0.22) / 0.14) ** 2) * 2.2)
        hl1 = np.clip((hl1 - 0.24) * 3.8, 0.0, 1.0)
        hl2 = np.exp(-(((dx - 0.28) / 0.095) ** 2 + ((dy - 0.28) / 0.095) ** 2) * 2.5)
        hl2 = np.clip((hl2 - 0.25) * 3.5, 0.0, 1.0)
        hl3 = np.exp(-(((dx - 0.18) / 0.055) ** 2 + ((dy + 0.28) / 0.055) ** 2) * 2.5)
        hl3 = np.clip((hl3 - 0.30) * 3.5, 0.0, 1.0)
        hl = np.clip(hl1 + hl2 * 0.92 + hl3 * 0.72, 0.0, 1.0)

        ir_r = ir_r * (1.0 - hl) + 255.0 * hl
        ir_g = ir_g * (1.0 - hl) + 255.0 * hl
        ir_b = ir_b * (1.0 - hl) + 255.0 * hl

        arr[y0:y1+1, x0:x1+1, 0] = np.clip(ir_r, 0, 255)
        arr[y0:y1+1, x0:x1+1, 1] = np.clip(ir_g, 0, 255)
        arr[y0:y1+1, x0:x1+1, 2] = np.clip(ir_b, 0, 255)
        print(f"  [FACE] Upgraded sapphire anime iris at ({x0},{y0})..({x1},{y1})")

    # 2. Clean golden-honey blonde eyebrow swatch (matches Naruto's blonde hair roots cleanly!)
    bx0, bx1 = int(w * 0.622), int(w * 0.818)
    by0, by1 = int(h * 0.722), int(h * 0.858)
    arr[by0:by1, bx0:bx1, 0] = 204.0
    arr[by0:by1, bx0:bx1, 1] = 148.0
    arr[by0:by1, bx0:bx1, 2] = 44.0

    # 3. Gently warm & sharpen face skin region (top 70% of atlas: crisp whiskers, warmer blush, soft nose/mouth definition)
    skin_h = int(h * 0.70)
    skin_img = Image.fromarray(np.clip(arr[:skin_h, :, :], 0, 255).astype(np.uint8))
    # Subtle UnsharpMask makes whiskers, eye creases & smile razor-crisp without haloing!
    skin_img = skin_img.filter(ImageFilter.UnsharpMask(radius=2.2, percent=135, threshold=4))
    skin_arr = np.array(skin_img, dtype=np.float32)

    # Add subtle rosy anime cheek blush & slight warm shadow depth under chin
    yy, xx = np.mgrid[0:skin_h, 0:w].astype(np.float32)
    nx = xx / w
    ny = yy / h
    blush_l = np.exp(-(((nx - 0.39) / 0.055) ** 2 + ((ny - 0.455) / 0.032) ** 2))
    blush_r = np.exp(-(((nx - 0.61) / 0.055) ** 2 + ((ny - 0.455) / 0.032) ** 2))
    blush = np.clip(blush_l + blush_r, 0.0, 1.0) * 0.22
    skin_arr[:, :, 0] = np.clip(skin_arr[:, :, 0] * (1.0 - blush) + 245.0 * blush, 0, 255)
    skin_arr[:, :, 1] = np.clip(skin_arr[:, :, 1] * (1.0 - blush) + 158.0 * blush, 0, 255)
    skin_arr[:, :, 2] = np.clip(skin_arr[:, :, 2] * (1.0 - blush) + 138.0 * blush, 0, 255)

    # Darken existing dark whisker/mouth/crease lines clearly for crisp anime expression readability!
    luma = 0.30 * skin_arr[:, :, 0] + 0.59 * skin_arr[:, :, 1] + 0.11 * skin_arr[:, :, 2]
    ink_mask = np.clip((178.0 - luma) / 58.0, 0.0, 1.0) * (ny > 0.25) * (ny < 0.58)
    skin_arr[:, :, 0] *= (1.0 - 0.48 * ink_mask)
    skin_arr[:, :, 1] *= (1.0 - 0.52 * ink_mask)
    skin_arr[:, :, 2] *= (1.0 - 0.52 * ink_mask)

    arr[:skin_h, :, :] = skin_arr
    out = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    out.save(path)
    print(f"  [FACE] Saved sharpened HD {path}")


def polish_hair():
    path = os.path.join(TEX_DIR, "NarutoV2_Hair_BaseColor.png")
    img = Image.open(path).convert("RGBA")
    w, h = img.size
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u = xx / w
    v = yy / h  # 0 = top (tips), 1 = bottom (roots)

    # Silky, clean, hand-painted Storm-4 anime blonde hair strands (ZERO muddy spots!)
    strand = (
        0.50
        + 0.22 * np.sin(u * 2.0 * np.pi * 24.0 + np.sin(v * 6.0) * 0.45)
        + 0.14 * np.sin(u * 2.0 * np.pi * 53.0 - v * 2.5)
        + 0.08 * np.cos(u * 2.0 * np.pi * 96.0 + v * 3.0)
    )
    strand = np.clip(strand, 0.0, 1.0)

    # Rich authentic Shippuden sunlit golden-amber hair (warm honey-amber roots -> vibrant Naruto gold -> warm sunlit tips, NEVER flat neon lemon!)
    root_col = np.array([196.0, 122.0, 18.0])
    mid_col  = np.array([244.0, 184.0, 34.0])
    tip_col  = np.array([255.0, 222.0, 92.0])

    t_low = np.clip((1.0 - v) * 2.0, 0.0, 1.0)[..., None]
    t_hi  = np.clip(((1.0 - v) - 0.48) * 1.95, 0.0, 1.0)[..., None]
    col = root_col * (1.0 - t_low) + mid_col * t_low
    col = col * (1.0 - t_hi) + tip_col * t_hi

    # Clean silk strand contrast + bright anime angel-ring band around v ~ 0.34
    angel = np.exp(-((v - 0.34) ** 2) / 0.0085) * (0.55 + 0.45 * strand)
    col = col * (0.86 + 0.22 * strand[..., None]) + angel[..., None] * np.array([38.0, 32.0, 14.0])

    rgba = np.zeros((h, w, 4), dtype=np.uint8)
    rgba[:, :, :3] = np.clip(col, 0, 255).astype(np.uint8)
    rgba[:, :, 3] = 255
    Image.fromarray(rgba).save(path)
    print(f"  [HAIR] Saved clean silky anime blonde {path}")


def polish_cloth():
    path = os.path.join(TEX_DIR, "NarutoV2_Cloth_BaseColor.png")
    img = Image.open(path).convert("RGBA")
    w, h = img.size
    arr = np.array(img, dtype=np.float32)

    # 1. CLEAN UNIFORM SHIPPUDEN CHARCOAL-NAVY FABRIC (0..w/2, 0..h/2)
    #    Removes stray baked vertical dashed stitch lines & sleeve rib artifact so the jacket looks AAA clean!
    hw, hh = w // 2, h // 2
    yy, xx = np.mgrid[0:hh, 0:hw].astype(np.float32)
    twill_n = 1.0 + 0.028 * np.sin((xx + yy) * 0.42) + 0.018 * np.sin((xx - yy) * 0.25)
    soft_n = 1.0 + 0.045 * np.sin(xx * 0.018) * np.cos(yy * 0.022)
    arr[:hh, :hw, 0] = np.clip(38.0 * twill_n * soft_n, 0, 255)
    arr[:hh, :hw, 1] = np.clip(44.0 * twill_n * soft_n, 0, 255)
    arr[:hh, :hw, 2] = np.clip(62.0 * twill_n * soft_n, 0, 255)

    # 2. CLEAN UNIFORM VIVID SHIPPUDEN TANGERINE-ORANGE TRACKSUIT FABRIC (w/2..0.84w, 0..h/2)
    #    Removes vertical dashed belly/crotch seam lines so orange jacket & pants are razor-clean!
    ox0, ox1 = hw, int(w * 0.84)
    yy2, xx2 = np.mgrid[0:hh, 0:(ox1 - ox0)].astype(np.float32)
    twill_o = 1.0 + 0.024 * np.sin((xx2 + yy2) * 0.40) + 0.015 * np.cos((xx2 - yy2) * 0.22)
    soft_o = 1.0 + 0.035 * np.sin(xx2 * 0.020) * np.cos(yy2 * 0.024)
    arr[:hh, ox0:ox1, 0] = np.clip(246.0 * twill_o * soft_o, 0, 255)
    arr[:hh, ox0:ox1, 1] = np.clip(104.0 * twill_o * soft_o, 0, 255)
    arr[:hh, ox0:ox1, 2] = np.clip(18.0  * twill_o * soft_o, 0, 255)

    # 3. Sharpen brushed-steel Konoha headband metal plate & Uzumaki red swirl (lower-right half)
    out = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    out = out.filter(ImageFilter.UnsharpMask(radius=1.5, percent=125, threshold=4))
    out.save(path)
    print(f"  [CLOTH] Saved 100% clean Shippuden charcoal-navy & orange fabric + crisp headband {path}")


def main():
    print("[NARUTO_HD_POLISH] Polishing 2K Anime Face, Hair & Cloth textures...")
    polish_face()
    polish_hair()
    polish_cloth()
    # Mirror to ThreeLookDev if directory exists
    if os.path.isdir(THREE_TEX_DIR):
        for fn in ("NarutoV2_Face_BaseColor.png", "NarutoV2_Hair_BaseColor.png", "NarutoV2_Cloth_BaseColor.png"):
            src = os.path.join(TEX_DIR, fn)
            if os.path.isfile(src):
                shutil.copy2(src, os.path.join(THREE_TEX_DIR, fn))
    print("[NARUTO_HD_POLISH] DONE!")


if __name__ == "__main__":
    main()
