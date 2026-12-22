"""
Hand-painted stylized anime texture generator for Hero Naruto Shippuden (166cm).
Generates:
  1. Naruto_Face_BaseColor.png (2048x2048) - Dedicated face UV + deep layered Genshin-style eyes + brows/mouth
  2. Naruto_Face_SDF.png       (512x512)   - Smooth anime face shadow SDF progression map
  3. Naruto_Hair_BaseColor.png (1024x1024) - Golden Naruto blonde hair strand flow & root-to-tip shading
  4. Naruto_Hair_ILM.png       (1024x1024) - Hair AO (G), Angel-ring sheen mask (B), Outline width (A)
  5. Naruto_Cloth_BaseColor.png(2048x2048) - Dedicated Shippuden outfit, fishnet, Uzumaki crest, headband steel + Konoha swirl, bandage, sandals, pouch, kunai
  6. Naruto_Cloth_ILM.png      (2048x2048) - Metal/Specular (R), Fold AO (G), Sheen (B), Outline width (A)
"""

import math
import os
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter


def smoothstep(edge0, edge1, x):
    t = np.clip((x - edge0) / (edge1 - edge0 + 1e-8), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def generate_face_sdf(out_path, size=512):
    """
    Generate a clean Genshin-Impact-style anime face shadow SDF map.
    UV convention: u in [0,1] (left to right, 0.5=nose center), v in [0,1] (0=chin, 1=forehead).
    Brighter values stay lit longer; darker values enter shadow first when light comes from right (u>0.5).
    """
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x / (size - 1)
    v = 1.0 - (y / (size - 1))  # PIL y=0 is top (v=1 forehead)

    # Base horizontal sweep from left cheek (0.0) to right cheek (1.0)
    # Shadow starts on left (u < 0.5) when light is on the right side
    base = 1.0 - u

    # Sculpted anime cheek triangle highlight under far eye (u ~ 0.25..0.44, v ~ 0.34..0.52)
    cheek_tri = np.exp(-((u - 0.34) / 0.11) ** 2 - ((v - 0.41) / 0.09) ** 2) * 0.22

    # Crisp nose bridge ridge line near center (u ~ 0.48..0.52, v ~ 0.35..0.60)
    nose_ridge = np.exp(-((u - 0.495) / 0.032) ** 2 - ((v - 0.46) / 0.14) ** 2) * 0.16

    # Forehead smooth arch
    forehead = smoothstep(0.62, 0.92, v) * 0.10

    # Subtle chin under-lip shadow accent
    chin_dip = np.exp(-((u - 0.50) / 0.14) ** 2 - ((v - 0.16) / 0.06) ** 2) * 0.12

    # Combine into smooth threshold in [0.06, 0.94]
    sdf = base - cheek_tri - nose_ridge - forehead + chin_dip
    sdf = np.clip(sdf * 0.86 + 0.07, 0.04, 0.96)

    img = Image.fromarray((sdf * 255.0).astype(np.uint8), mode="L")
    img = img.filter(ImageFilter.GaussianBlur(radius=size * 0.012))
    img.save(out_path)
    print(f"[TEX] Saved {out_path}")


def generate_face_textures(out_dir, size=2048):
    """
    UV layout for Naruto_Face_BaseColor (2048x2048):
      - Region [u: 0.00..1.00, v: 0.28..1.00]: Sculpted Face & Ears (cylindrical front projection centered at u=0.5, v=0.28 chin .. 0.98 crown)
      - Region [u: 0.02..0.34, v: 0.02..0.26]: Sclera (bright off-white with soft upper-lid shadow gradient)
      - Region [u: 0.36..0.66, v: 0.02..0.26]: Deep layered Naruto Blue Iris (centered at u=0.51, v=0.14)
      - Region [u: 0.68..0.84, v: 0.02..0.26]: Upper/Lower Eyelash & Eyebrow dark pigment
      - Region [u: 0.86..0.98, v: 0.02..0.26]: Mouth interior (warm rose-coral + tongue + white teeth)
    """
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x / (size - 1)
    v = 1.0 - (y / (size - 1))

    # Base warm sunlit anime skin (#FAD0B4)
    img = np.zeros((size, size, 3), dtype=np.float32)
    img[:, :, 0] = 250.0 / 255.0
    img[:, :, 1] = 208.0 / 255.0
    img[:, :, 2] = 180.0 / 255.0

    # Warm peach cheek blush & subtle nose bridge warmth (in face UV zone v in [0.28..1.0])
    # In our sculpted face UV mapping:
    #   u = 0.50 is nose center, eyes at u ~ 0.39 and 0.61, v ~ 0.62
    #   cheeks at u ~ 0.34 and 0.66, v ~ 0.51
    #   nose tip at u = 0.50, v ~ 0.52
    #   mouth at u = 0.50, v ~ 0.41
    #   ears at u ~ 0.18 and 0.82, v ~ 0.57
    blush_l = np.exp(-((u - 0.355) / 0.075) ** 2 - ((v - 0.525) / 0.050) ** 2)
    blush_r = np.exp(-((u - 0.645) / 0.075) ** 2 - ((v - 0.525) / 0.050) ** 2)
    blush_nose = np.exp(-((u - 0.50) / 0.032) ** 2 - ((v - 0.525) / 0.035) ** 2) * 0.45
    blush = np.clip(blush_l + blush_r + blush_nose, 0.0, 1.0) * 0.32
    blush_col = np.array([242.0 / 255.0, 146.0 / 255.0, 130.0 / 255.0], dtype=np.float32)
    img = img * (1.0 - blush[:, :, None]) + blush_col[None, None, :] * blush[:, :, None]

    # Soft warm shadow under forehead hairline / headband (v > 0.77)
    hair_ao = smoothstep(0.75, 0.86, v) * 0.16
    shade_col = np.array([218.0 / 255.0, 166.0 / 255.0, 146.0 / 255.0], dtype=np.float32)
    img = img * (1.0 - hair_ao[:, :, None]) + shade_col[None, None, :] * hair_ao[:, :, None]

    # Soft eyelid warmth above eye sockets
    lid_l = np.exp(-((u - 0.395) / 0.065) ** 2 - ((v - 0.675) / 0.025) ** 2)
    lid_r = np.exp(-((u - 0.605) / 0.065) ** 2 - ((v - 0.675) / 0.025) ** 2)
    lid_warm = np.clip(lid_l + lid_r, 0.0, 1.0) * 0.14
    img = img * (1.0 - lid_warm[:, :, None]) + shade_col[None, None, :] * lid_warm[:, :, None]

    # Subtle lower-lip soft shadow & peach lip tint
    lip_tint = np.exp(-((u - 0.50) / 0.042) ** 2 - ((v - 0.405) / 0.015) ** 2) * 0.24
    lip_col = np.array([232.0 / 255.0, 152.0 / 255.0, 136.0 / 255.0], dtype=np.float32)
    img = img * (1.0 - lip_tint[:, :, None]) + lip_col[None, None, :] * lip_tint[:, :, None]

    # Subtle neck/jaw underside warmth
    neck_ao = smoothstep(0.35, 0.28, v) * 0.16
    img = img * (1.0 - neck_ao[:, :, None]) + shade_col[None, None, :] * neck_ao[:, :, None]

    # Ear inner concha warm shadow (u ~ 0.17 and 0.83)
    ear_l = np.exp(-((u - 0.175) / 0.042) ** 2 - ((v - 0.565) / 0.055) ** 2)
    ear_r = np.exp(-((u - 0.825) / 0.042) ** 2 - ((v - 0.565) / 0.055) ** 2)
    ear_ao = np.clip(ear_l + ear_r, 0.0, 1.0) * 0.28
    img = img * (1.0 - ear_ao[:, :, None]) + shade_col[None, None, :] * ear_ao[:, :, None]

    # --- LOWER STRIP REGIONS (v < 0.27) ---
    # 1. Sclera region: u in [0.00..0.35], v in [0.00..0.27]
    sclera_mask = (u <= 0.35) & (v <= 0.27)
    sv = np.clip(v / 0.27, 0.0, 1.0)  # 0 bottom, 1 top of sclera
    # Crisp white lower sclera -> cool soft lavender shadow near upper eyelid (sv > 0.65)
    upper_lid_shadow = smoothstep(0.58, 0.96, sv)
    sc_r = 0.985 * (1.0 - 0.22 * upper_lid_shadow)
    sc_g = 0.980 * (1.0 - 0.20 * upper_lid_shadow)
    sc_b = 0.990 * (1.0 - 0.09 * upper_lid_shadow)
    img[:, :, 0] = np.where(sclera_mask, sc_r, img[:, :, 0])
    img[:, :, 1] = np.where(sclera_mask, sc_g, img[:, :, 1])
    img[:, :, 2] = np.where(sclera_mask, sc_b, img[:, :, 2])

    # 2. Deep Layered Naruto Cerulean Blue Iris: u in [0.35..0.67], v in [0.00..0.27]
    # Iris UV circle centered at (0.51, 0.135) with radius 0.125 in UV space
    iris_mask = (u > 0.35) & (u <= 0.67) & (v <= 0.27)
    iu = (u - 0.51) / 0.120  # [-1..1]
    iv = (v - 0.135) / 0.115  # [-1..1], +1 is top of iris
    ir = np.sqrt(iu * iu + iv * iv)
    ia = np.arctan2(iv, iu)

    # Multi-layer vibrant Shippuden Naruto cerulean-cobalt anime iris
    fibers = 0.5 + 0.5 * np.sin(ia * 26.0 + np.sin(ia * 7.0) * 1.4)
    fibers2 = 0.5 + 0.5 * np.cos(ia * 44.0 - ir * 5.0)
    fiber_pattern = 0.65 * fibers + 0.35 * fibers2

    top_dark = smoothstep(-0.10, 0.72, iv)
    bot_glow = smoothstep(0.05, -0.78, iv) * smoothstep(0.95, 0.28, ir)

    iris_r = 0.04 + 0.08 * (1.0 - top_dark) + 0.30 * bot_glow + 0.05 * fiber_pattern * (1.0 - top_dark)
    iris_g = 0.22 + 0.34 * (1.0 - top_dark) + 0.38 * bot_glow + 0.08 * fiber_pattern * (1.0 - top_dark)
    iris_b = 0.62 + 0.32 * (1.0 - top_dark) + 0.06 * bot_glow + 0.05 * fiber_pattern

    # Bold dark navy limbal outer ring (ir > 0.72)
    limbal = smoothstep(0.70, 0.90, ir)
    iris_r = iris_r * (1.0 - 0.85 * limbal) + 0.03 * limbal
    iris_g = iris_g * (1.0 - 0.82 * limbal) + 0.07 * limbal
    iris_b = iris_b * (1.0 - 0.65 * limbal) + 0.22 * limbal

    # Crisp dark-navy pupil at center (ir < 0.38 — vivid focal clarity from any distance!)
    pupil = 1.0 - smoothstep(0.30, 0.41, ir)
    iris_r = iris_r * (1.0 - 0.95 * pupil) + 0.02 * pupil
    iris_g = iris_g * (1.0 - 0.92 * pupil) + 0.04 * pupil
    iris_b = iris_b * (1.0 - 0.80 * pupil) + 0.14 * pupil

    # Strong upper crescent shadow cast by upper lashes
    lash_cast = smoothstep(0.18, 0.78, iv) * 0.55
    iris_r *= (1.0 - lash_cast)
    iris_g *= (1.0 - lash_cast * 0.9)
    iris_b *= (1.0 - lash_cast * 0.65)

    # Crisp anime specular catchlights (upper-left oval + lower-right small dot + tiny upper-right glint)
    hl1 = 1.0 - smoothstep(0.14, 0.23, np.sqrt(((iu + 0.34) / 0.85) ** 2 + ((iv - 0.36) / 1.1) ** 2))
    hl2 = 1.0 - smoothstep(0.06, 0.11, np.sqrt((iu - 0.32) ** 2 + (iv + 0.38) ** 2))
    hl3 = 1.0 - smoothstep(0.04, 0.08, np.sqrt((iu - 0.30) ** 2 + (iv - 0.42) ** 2)) * 0.7
    hl = np.clip(hl1 + hl2 + hl3, 0.0, 1.0)
    iris_r = iris_r * (1.0 - hl) + 1.0 * hl
    iris_g = iris_g * (1.0 - hl) + 1.0 * hl
    iris_b = iris_b * (1.0 - hl) + 1.0 * hl

    img[:, :, 0] = np.where(iris_mask, np.clip(iris_r, 0, 1), img[:, :, 0])
    img[:, :, 1] = np.where(iris_mask, np.clip(iris_g, 0, 1), img[:, :, 1])
    img[:, :, 2] = np.where(iris_mask, np.clip(iris_b, 0, 1), img[:, :, 2])

    # 3. Eyelash / Brow pigment region: u in [0.67..0.85], v in [0.00..0.27]
    # Bottom half (v < 0.135) = dark espresso lash/liner; Top half (v >= 0.135) = Naruto warm golden-brown brow
    lash_mask = (u > 0.67) & (u <= 0.85) & (v <= 0.135)
    brow_mask = (u > 0.67) & (u <= 0.85) & (v > 0.135) & (v <= 0.27)
    img[:, :, 0] = np.where(lash_mask, 0.14, img[:, :, 0])
    img[:, :, 1] = np.where(lash_mask, 0.09, img[:, :, 1])
    img[:, :, 2] = np.where(lash_mask, 0.10, img[:, :, 2])
    img[:, :, 0] = np.where(brow_mask, 0.72, img[:, :, 0])
    img[:, :, 1] = np.where(brow_mask, 0.49, img[:, :, 1])
    img[:, :, 2] = np.where(brow_mask, 0.17, img[:, :, 2])

    # 4. Mouth interior / teeth region: u in [0.85..1.00], v in [0.00..0.27]
    mouth_mask = (u > 0.85) & (v <= 0.18)
    teeth_mask = (u > 0.85) & (v > 0.18) & (v <= 0.27)
    img[:, :, 0] = np.where(mouth_mask, 0.68, img[:, :, 0])
    img[:, :, 1] = np.where(mouth_mask, 0.28, img[:, :, 1])
    img[:, :, 2] = np.where(mouth_mask, 0.29, img[:, :, 2])
    img[:, :, 0] = np.where(teeth_mask, 0.97, img[:, :, 0])
    img[:, :, 1] = np.where(teeth_mask, 0.96, img[:, :, 1])
    img[:, :, 2] = np.where(teeth_mask, 0.95, img[:, :, 2])

    pil = Image.fromarray((np.clip(img, 0, 1) * 255.0).astype(np.uint8), mode="RGB")
    draw = ImageDraw.Draw(pil)

    # Hand-painted crisp tapered Naruto whisker marks (3 per cheek) + delicate anime nose shadow line
    def uv_px(uu, vv):
        return (uu * (size - 1), (1.0 - vv) * (size - 1))

    # Draw 3 graceful curved tapered whiskers on each cheek (matched to face UV x=0.5+p.x*2.85, y=0.30+(z-1.387)/0.229*0.68)
    for side in (-1.0, 1.0):
        for j in range(3):
            u0 = 0.50 + side * (0.095 + 0.005 * j)
            u1 = 0.50 + side * (0.205 - 0.010 * j)
            v0 = 0.488 - 0.028 * j
            v1 = 0.500 - 0.036 * j
            steps = 24
            for k in range(steps):
                t0 = k / steps
                t1 = (k + 1) / steps
                tm = 0.5 * (t0 + t1)
                ua = u0 + (u1 - u0) * t0
                ub = u0 + (u1 - u0) * t1
                va = v0 + (v1 - v0) * t0 + 0.003 * math.sin(math.pi * t0)
                vb = v0 + (v1 - v0) * t1 + 0.003 * math.sin(math.pi * t1)
                w = max(1, int(round((2.6 + 5.8 * (math.sin(math.pi * tm) ** 0.72)) * (size / 2048.0))))
                draw.line([uv_px(ua, va), uv_px(ub, vb)], fill=(64, 36, 28), width=w)

    # Subtle anime nostril/nose-tip highlight accent
    nx, ny = uv_px(0.50, 0.518)
    draw.ellipse([nx - 4, ny - 2, nx + 4, ny + 2], fill=(255, 232, 214))

    # Subtle double-eyelid crease above eye openings
    for side in (-1.0, 1.0):
        pts = []
        for k in range(13):
            t = k / 12.0
            uu = 0.50 + side * (0.055 + t * 0.095)
            vv = 0.668 + 0.016 * math.sin(math.pi * t) - 0.006 * t
            pts.append(uv_px(uu, vv))
        draw.line(pts, fill=(178, 122, 102), width=3)

    # Crisp anime mouth center line (at z=1.418 -> v = 0.30 + (1.418-1.387)/0.229*0.68 = 0.392)
    mpts = []
    for k in range(17):
        t = (k / 16.0) * 2.0 - 1.0
        uu = 0.50 + t * 0.044
        vv = 0.392 + 0.004 * (t * t)
        mpts.append(uv_px(uu, vv))
    draw.line(mpts, fill=(122, 68, 58), width=5)

    base_path = os.path.join(out_dir, "Naruto_Face_BaseColor.png")
    pil.save(base_path)
    print(f"[TEX] Saved {base_path}")

    # Face ILM map: R=0 (non-metal), G=1.0 (clean skin), B=0.15 (gentle eye gloss), A=0.45 (thin clean anime face outline!)
    ilm = np.zeros((size, size, 4), dtype=np.uint8)
    ilm[:, :, 0] = 0
    ilm[:, :, 1] = 242
    ilm[:, :, 2] = np.where(iris_mask, 160, 20).astype(np.uint8)
    ilm[:, :, 3] = 115  # Thin delicate outline on face
    ilm_path = os.path.join(out_dir, "Naruto_Face_ILM.png")
    Image.fromarray(ilm, mode="RGBA").save(ilm_path)
    print(f"[TEX] Saved {ilm_path}")


def generate_hair_textures(out_dir, size=1024):
    """
    UV layout for sculpted hair strands:
      u in [0..1] across strand width, v in [0..1] from scalp root (v=0) to sharp tip (v=1).
    """
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x / (size - 1)
    v = 1.0 - (y / (size - 1))

    # Rich sunlit Naruto blonde: warm golden-honey root -> bright vibrant Naruto yellow -> sunlit warm tip
    root_col = np.array([228.0, 162.0, 26.0]) / 255.0
    mid_col = np.array([255.0, 206.0, 42.0]) / 255.0
    tip_col = np.array([255.0, 228.0, 86.0]) / 255.0

    t1 = smoothstep(0.0, 0.30, v)[:, :, None]
    t2 = smoothstep(0.45, 0.96, v)[:, :, None]
    col = root_col * (1.0 - t1) + mid_col * t1
    col = col * (1.0 - t2) + tip_col * t2

    # Hand-painted longitudinal hair fiber streaks
    streaks = (
        0.55 * np.sin(u * math.tau * 18.0 + np.sin(v * 6.0) * 0.5)
        + 0.30 * np.sin(u * math.tau * 42.0 - v * 3.0)
        + 0.15 * np.cos(u * math.tau * 76.0)
    )
    col = np.clip(col * (1.0 + 0.055 * streaks[:, :, None]), 0.0, 1.0)

    # Slight edge darkening along strand side margins (gives sculpted lock depth!)
    edge_ao = 1.0 - 0.14 * np.exp(-((np.minimum(u, 1.0 - u)) / 0.07) ** 2)
    col *= edge_ao[:, :, None]

    base_path = os.path.join(out_dir, "Naruto_Hair_BaseColor.png")
    Image.fromarray((col * 255.0).astype(np.uint8), mode="RGB").save(base_path)
    print(f"[TEX] Saved {base_path}")

    # Hair ILM: R=0.08, G=Root & edge AO, B=Genshin Angel-Ring sheen band (v ~ 0.38..0.56 with zigzag break!), A=0.85 outline
    zigzag = 0.045 * np.sin(u * math.tau * 14.0) + 0.02 * np.cos(u * math.tau * 29.0)
    sheen_center = 0.47 + zigzag
    sheen = np.exp(-((v - sheen_center) / 0.068) ** 2) * (0.72 + 0.28 * np.clip(streaks * 0.5 + 0.5, 0, 1))
    ao = np.clip(0.58 + 0.42 * smoothstep(0.0, 0.35, v) * edge_ao, 0.0, 1.0)

    ilm = np.zeros((size, size, 4), dtype=np.uint8)
    ilm[:, :, 0] = 20
    ilm[:, :, 1] = (ao * 255.0).astype(np.uint8)
    ilm[:, :, 2] = (np.clip(sheen, 0, 1) * 255.0).astype(np.uint8)
    ilm[:, :, 3] = 215
    ilm_path = os.path.join(out_dir, "Naruto_Hair_ILM.png")
    Image.fromarray(ilm, mode="RGBA").save(ilm_path)
    print(f"[TEX] Saved {ilm_path}")


def generate_cloth_textures(out_dir, size=2048):
    """
    Dedicated generous 2048x2048 UV atlas with semantic non-overlapping regions for Naruto's Shippuden outfit & body:
      Quadrant (u, v) layout (v=0 bottom, v=1 top):
      - [u: 0.00..0.50, v: 0.50..1.00]: Jacket (Upper Black + Lower Shippuden Orange + White Piping + Zipper + Red Uzumaki Back Swirl)
      - [u: 0.50..1.00, v: 0.50..1.00]: Trousers (Shippuden Orange with fold shading + Right-Thigh White Bandage Wrap + Cuff Hem)
      - [u: 0.00..0.34, v: 0.00..0.50]: Body Skin (Neck, Arms, Hands, Ankles, Feet with subtle warm AO shading)
      - [u: 0.34..0.64, v: 0.24..0.50]: Fishnet Mesh Undershirt (charcoal knit diamond grid)
      - [u: 0.34..0.64, v: 0.00..0.24]: Shinobi Sandals & Dark Straps (matte navy-charcoal + stitched straps)
      - [u: 0.64..1.00, v: 0.26..0.50]: Headband Cloth (dark navy) + Brushed Steel Plate with Konoha Leaf Swirl + 6 Rivets
      - [u: 0.64..1.00, v: 0.00..0.26]: Leather Pouch (brown + clasp) + Kunai (dark steel blade + white handle wrap)
    """
    base = np.zeros((size, size, 3), dtype=np.float32)
    ilm = np.zeros((size, size, 4), dtype=np.float32)
    ilm[:, :, 1] = 0.92  # Default AO
    ilm[:, :, 3] = 0.85  # Default crisp outline

    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x / (size - 1)
    v = 1.0 - (y / (size - 1))

    # 1. JACKET REGION: u in [0.00..0.50], v in [0.50..1.00]
    # Local coords: ju in [0..1] (0.0..0.5 front-left/right, 0.5..1.0 back & sleeves), jv in [0..1] (0=hem, 1=collar)
    m_jacket = (u < 0.50) & (v >= 0.50)
    ju = np.clip(u / 0.50, 0, 1)
    jv = np.clip((v - 0.50) / 0.50, 0, 1)
    # Lower half (jv < 0.48) is Shippuden Orange (#EA631C), upper half (jv >= 0.48) is Matte Charcoal-Black (#232632)
    is_black_top = smoothstep(0.474, 0.480, jv)
    orange_c = np.array([234.0, 99.0, 28.0]) / 255.0
    black_c = np.array([38.0, 41.0, 52.0]) / 255.0
    # Subtle fabric fold shading
    fold = 0.94 + 0.06 * np.sin(ju * math.tau * 7.0 + jv * 4.0) * np.cos(jv * math.tau * 3.0)
    # Collar interior subtle warm slate
    j_col = (orange_c * (1.0 - is_black_top[:, :, None]) + black_c * is_black_top[:, :, None]) * fold[:, :, None]
    # Orange trim seam line right at split (jv ~ 0.47) & vertical white/grey piping along opening
    seam_h = np.exp(-((jv - 0.475) / 0.008) ** 2)
    j_col = j_col * (1.0 - 0.35 * seam_h[:, :, None]) + np.array([0.12, 0.10, 0.14]) * (0.35 * seam_h[:, :, None])
    # Subtle bottom hem weathering/shadow
    hem_ao = smoothstep(0.0, 0.08, jv)
    j_col *= (0.82 + 0.18 * hem_ao[:, :, None])
    base = np.where(m_jacket[:, :, None], j_col, base)
    ilm[:, :, 0] = np.where(m_jacket, 0.06, ilm[:, :, 0])
    ilm[:, :, 1] = np.where(m_jacket, 0.78 + 0.22 * hem_ao * fold, ilm[:, :, 1])
    ilm[:, :, 2] = np.where(m_jacket, 0.16, ilm[:, :, 2])
    ilm[:, :, 3] = np.where(m_jacket, 0.92, ilm[:, :, 3])

    # 2. TROUSERS REGION: u in [0.50..1.00], v in [0.50..1.00]
    m_pants = (u >= 0.50) & (v >= 0.50)
    pu = np.clip((u - 0.50) / 0.50, 0, 1)
    pv = np.clip((v - 0.50) / 0.50, 0, 1)
    p_fold = 0.92 + 0.08 * np.sin(pu * math.tau * 6.0) * np.sin(pv * math.tau * 4.0)
    # Slight warm shadow at groin/waist and ankle cuffs
    p_ao = (0.85 + 0.15 * smoothstep(0.0, 0.12, pv)) * (0.88 + 0.12 * smoothstep(1.0, 0.85, pv))
    p_col = np.array([236.0, 102.0, 30.0]) / 255.0 * (p_fold * p_ao)[:, :, None]
    # White bandage wrap strip reserved at top-right sub-strip (pu > 0.78)
    m_bandage = m_pants & (pu > 0.78)
    wrap_lines = 0.90 + 0.10 * np.sin(pv * math.tau * 10.0)
    b_col = np.array([236.0, 237.0, 244.0]) / 255.0 * wrap_lines[:, :, None]
    base = np.where(m_pants[:, :, None], p_col, base)
    base = np.where(m_bandage[:, :, None], b_col, base)
    ilm[:, :, 0] = np.where(m_pants, 0.04, ilm[:, :, 0])
    ilm[:, :, 1] = np.where(m_pants, 0.82 + 0.18 * p_ao, ilm[:, :, 1])
    ilm[:, :, 2] = np.where(m_pants, 0.12, ilm[:, :, 2])
    ilm[:, :, 3] = np.where(m_pants, 0.90, ilm[:, :, 3])

    # 3. BODY SKIN REGION: u in [0.00..0.34], v in [0.00..0.50]
    m_skin = (u < 0.34) & (v < 0.50)
    sv = np.clip(v / 0.50, 0, 1)
    skin_c = np.array([248.0, 204.0, 174.0]) / 255.0 * (0.94 + 0.06 * sv)[:, :, None]
    base = np.where(m_skin[:, :, None], skin_c, base)
    ilm[:, :, 0] = np.where(m_skin, 0.0, ilm[:, :, 0])
    ilm[:, :, 1] = np.where(m_skin, 0.95, ilm[:, :, 1])
    ilm[:, :, 2] = np.where(m_skin, 0.05, ilm[:, :, 2])
    ilm[:, :, 3] = np.where(m_skin, 0.62, ilm[:, :, 3])

    # 4. FISHNET UNDERSHIRT REGION: u in [0.34..0.64], v in [0.24..0.50]
    m_net = (u >= 0.34) & (u < 0.64) & (v >= 0.24) & (v < 0.50)
    nu = (u - 0.34) / 0.30
    nv = (v - 0.24) / 0.26
    d1 = np.abs(((nu * 14.0 + nv * 14.0) % 1.0) - 0.5)
    d2 = np.abs(((nu * 14.0 - nv * 14.0) % 1.0) - 0.5)
    wire = 1.0 - smoothstep(0.06, 0.11, np.minimum(d1, d2))
    net_bg = np.array([154.0, 152.0, 162.0]) / 255.0
    net_line = np.array([52.0, 54.0, 66.0]) / 255.0
    net_col = net_bg * (1.0 - wire[:, :, None]) + net_line * wire[:, :, None]
    base = np.where(m_net[:, :, None], net_col, base)
    ilm[:, :, 0] = np.where(m_net, 0.05, ilm[:, :, 0])
    ilm[:, :, 1] = np.where(m_net, 0.85, ilm[:, :, 1])
    ilm[:, :, 2] = np.where(m_net, 0.10, ilm[:, :, 2])
    ilm[:, :, 3] = np.where(m_net, 0.72, ilm[:, :, 3])

    # 5. SHINOBI SANDALS REGION: u in [0.34..0.64], v in [0.00..0.24]
    m_sandal = (u >= 0.34) & (u < 0.64) & (v < 0.24)
    sdv = v / 0.24
    s_col = np.array([36.0, 39.0, 50.0]) / 255.0 * (0.85 + 0.15 * sdv)[:, :, None]
    base = np.where(m_sandal[:, :, None], s_col, base)
    ilm[:, :, 0] = np.where(m_sandal, 0.14, ilm[:, :, 0])
    ilm[:, :, 1] = np.where(m_sandal, 0.86, ilm[:, :, 1])
    ilm[:, :, 2] = np.where(m_sandal, 0.22, ilm[:, :, 2])
    ilm[:, :, 3] = np.where(m_sandal, 0.90, ilm[:, :, 3])

    # 6. HEADBAND CLOTH & STEEL PLATE: u in [0.64..1.00], v in [0.26..0.50]
    # Left half [0.64..0.80] = matte navy cloth; Right half [0.80..1.00] = brushed metallic plate with Konoha swirl
    m_hb_cloth = (u >= 0.64) & (u < 0.80) & (v >= 0.26) & (v < 0.50)
    m_hb_plate = (u >= 0.80) & (v >= 0.26) & (v < 0.50)
    hb_cloth_c = np.array([30.0, 34.0, 46.0]) / 255.0
    pl_u = (u - 0.80) / 0.20
    pl_v = (v - 0.26) / 0.24
    # Brushed steel horizontal sheen gradient
    steel_grad = 0.86 + 0.14 * np.sin(pl_u * math.pi) + 0.04 * np.sin(pl_v * 60.0)
    hb_plate_c = np.array([186.0, 198.0, 212.0]) / 255.0 * steel_grad[:, :, None]
    base = np.where(m_hb_cloth[:, :, None], hb_cloth_c, base)
    base = np.where(m_hb_plate[:, :, None], np.clip(hb_plate_c, 0, 1), base)
    ilm[:, :, 0] = np.where(m_hb_cloth, 0.05, ilm[:, :, 0])
    ilm[:, :, 0] = np.where(m_hb_plate, 0.95, ilm[:, :, 0])  # High metallic spec on steel plate!
    ilm[:, :, 1] = np.where(m_hb_plate, 0.96, ilm[:, :, 1])
    ilm[:, :, 2] = np.where(m_hb_plate, 0.85, ilm[:, :, 2])
    ilm[:, :, 3] = np.where(m_hb_plate, 0.95, ilm[:, :, 3])

    # 7. POUCH & KUNAI REGION: u in [0.64..1.00], v in [0.00..0.26]
    m_pouch = (u >= 0.64) & (u < 0.82) & (v < 0.26)
    m_kunai_blade = (u >= 0.82) & (v >= 0.12) & (v < 0.26)
    m_kunai_wrap = (u >= 0.82) & (v < 0.12)
    base = np.where(m_pouch[:, :, None], np.array([112.0, 72.0, 48.0]) / 255.0, base)
    base = np.where(m_kunai_blade[:, :, None], np.array([82.0, 90.0, 104.0]) / 255.0, base)
    base = np.where(m_kunai_wrap[:, :, None], np.array([234.0, 234.0, 240.0]) / 255.0, base)
    ilm[:, :, 0] = np.where(m_kunai_blade, 0.95, ilm[:, :, 0])
    ilm[:, :, 2] = np.where(m_kunai_blade, 0.90, ilm[:, :, 2])

    pil = Image.fromarray((np.clip(base, 0, 1) * 255.0).astype(np.uint8), mode="RGB")
    draw = ImageDraw.Draw(pil)

    def uv_px(uu, vv):
        return (uu * (size - 1), (1.0 - vv) * (size - 1))

    # Paint crisp RED UZUMAKI SPIRAL CREST on Jacket Back center: u=0.375, v=0.80
    cx, cy = uv_px(0.375, 0.80)
    r_crest = int(size * 0.044)
    draw.ellipse([cx - r_crest, cy - r_crest, cx + r_crest, cy + r_crest], fill=(208, 42, 36), outline=(56, 18, 20), width=5)
    # Inner white/dark spiral curve
    sp_pts = []
    for i in range(60):
        t = i / 59.0
        ang = t * math.tau * 2.15
        rr = r_crest * (0.12 + 0.68 * t)
        sp_pts.append((cx + rr * math.cos(ang), cy + rr * math.sin(ang)))
    draw.line(sp_pts, fill=(46, 14, 16), width=6)

    # Paint crisp WHITE ZIPPER PIPING along front opening of jacket (u=0.015 and u=0.235)
    for uz in (0.012, 0.242):
        draw.line([uv_px(uz, 0.52), uv_px(uz, 0.98)], fill=(235, 236, 242), width=10)
        draw.line([uv_px(uz, 0.52), uv_px(uz, 0.98)], fill=(72, 76, 88), width=3)

    # Paint crisp KONOHA LEAF SWIRL & 6 RIVETS on Headband Steel Plate (u in [0.80..1.00], v in [0.26..0.50])
    pcx, pcy = uv_px(0.90, 0.38)
    # 6 metallic rivets (3 left, 3 right)
    for rx in (0.822, 0.978):
        for ry in (0.315, 0.380, 0.445):
            px, py = uv_px(rx, ry)
            draw.ellipse([px - 9, py - 9, px + 9, py + 9], fill=(125, 136, 152), outline=(60, 68, 80), width=3)
            draw.ellipse([px - 4, py - 5, px + 2, py + 1], fill=(235, 242, 250))

    # Engraved Konoha leaf swirl emblem in plate center
    leaf_pts = []
    for i in range(64):
        t = i / 63.0
        ang = t * math.tau * 1.55 - 0.5
        rr = size * (0.005 + 0.028 * t)
        leaf_pts.append((pcx + rr * math.cos(ang), pcy + rr * math.sin(ang)))
    draw.line(leaf_pts, fill=(38, 44, 54), width=8)
    # Leaf triangular tip extending right & curved stem extending left-down
    draw.polygon([
        (pcx + size * 0.025, pcy - size * 0.018),
        (pcx + size * 0.048, pcy + size * 0.004),
        (pcx + size * 0.022, pcy + size * 0.024)
    ], outline=(38, 44, 54), width=7)
    draw.line([(pcx - size * 0.026, pcy + size * 0.008), (pcx - size * 0.048, pcy + size * 0.026)], fill=(38, 44, 54), width=8)

    base_path = os.path.join(out_dir, "Naruto_Cloth_BaseColor.png")
    pil.save(base_path)
    print(f"[TEX] Saved {base_path}")

    ilm_path = os.path.join(out_dir, "Naruto_Cloth_ILM.png")
    Image.fromarray((np.clip(ilm, 0, 1) * 255.0).astype(np.uint8), mode="RGBA").save(ilm_path)
    print(f"[TEX] Saved {ilm_path}")


def main():
    out_dir = sys.argv[1] if len(sys.argv) > 1 else os.path.join(
        os.getcwd(), "Assets", "Game", "Characters", "NarutoHero", "Textures"
    )
    os.makedirs(out_dir, exist_ok=True)
    generate_face_sdf(os.path.join(out_dir, "Naruto_Face_SDF.png"), size=512)
    generate_face_textures(out_dir, size=2048)
    generate_hair_textures(out_dir, size=1024)
    generate_cloth_textures(out_dir, size=2048)
    print("[TEX] All Hero Naruto textures generated successfully.")


if __name__ == "__main__":
    main()
