"""
Gate 2: Team 7 Hero Texture Generator (Sasuke 168cm, Sakura 161cm, Kakashi 181cm)
Generates dedicated 2K hand-painted Face, Hair, Cloth, ILM & Face SDF textures for each hero.
Zero 8x8 swatch atlases, unique eyes & faces per character!
"""

import math
import os
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from generate_naruto_textures import smoothstep, generate_face_sdf


def paint_iris_region(u, v, iris_mask, style):
    """Paints distinct layered Genshin-style anime iris for Sasuke, Sakura, or Kakashi."""
    iu = (u - 0.51) / 0.120
    iv = (v - 0.135) / 0.115
    ir = np.sqrt(iu * iu + iv * iv)
    ia = np.arctan2(iv, iu)

    fibers = 0.5 + 0.5 * np.sin(ia * 26.0 + np.sin(ia * 7.0) * 1.4)
    top_dark = smoothstep(-0.10, 0.72, iv)
    bot_glow = smoothstep(0.05, -0.78, iv) * smoothstep(0.95, 0.28, ir)

    if style == "sasuke":
        # Dramatic dark onyx + subtle crimson Sharingan inner glow & crisp pupil
        r = 0.48 + 0.34 * (1.0 - top_dark) + 0.14 * bot_glow
        g = 0.06 + 0.06 * (1.0 - top_dark) + 0.08 * bot_glow
        b = 0.08 + 0.06 * (1.0 - top_dark) + 0.08 * bot_glow
        # Subtle inner tomoe ring accent
        ring = np.exp(-((ir - 0.58) / 0.035) ** 2)
        r *= (1.0 - 0.72 * ring)
        g *= (1.0 - 0.72 * ring)
        b *= (1.0 - 0.72 * ring)
        # 3 Sharingan tomoe dots around ring
        for k in range(3):
            ang = k * math.tau / 3.0 + 0.4
            tx, ty = 0.58 * math.cos(ang), 0.58 * math.sin(ang)
            td = 1.0 - smoothstep(0.06, 0.11, np.sqrt((iu - tx) ** 2 + (iv - ty) ** 2))
            r *= (1.0 - 0.90 * td)
            g *= (1.0 - 0.90 * td)
            b *= (1.0 - 0.90 * td)
    elif style == "sakura":
        # Sparkling luminous emerald-jade anime eyes!
        r = 0.08 + 0.14 * (1.0 - top_dark) + 0.34 * bot_glow + 0.04 * fibers
        g = 0.44 + 0.34 * (1.0 - top_dark) + 0.22 * bot_glow + 0.06 * fibers
        b = 0.26 + 0.24 * (1.0 - top_dark) + 0.26 * bot_glow + 0.04 * fibers
    else:  # kakashi
        # Cool calm slate-obsidian Jonin eye
        r = 0.16 + 0.12 * (1.0 - top_dark) + 0.16 * bot_glow + 0.04 * fibers
        g = 0.17 + 0.13 * (1.0 - top_dark) + 0.18 * bot_glow + 0.04 * fibers
        b = 0.22 + 0.16 * (1.0 - top_dark) + 0.22 * bot_glow + 0.05 * fibers

    # Limbal ring
    limbal = smoothstep(0.70, 0.90, ir)
    r = r * (1.0 - 0.82 * limbal) + 0.04 * limbal
    g = g * (1.0 - 0.82 * limbal) + 0.04 * limbal
    b = b * (1.0 - 0.75 * limbal) + 0.07 * limbal

    # Crisp dark pupil
    pupil = 1.0 - smoothstep(0.28, 0.38, ir)
    r = r * (1.0 - 0.94 * pupil) + 0.02 * pupil
    g = g * (1.0 - 0.94 * pupil) + 0.02 * pupil
    b = b * (1.0 - 0.90 * pupil) + 0.04 * pupil

    # Upper lash shadow cast
    lash_cast = smoothstep(0.20, 0.78, iv) * 0.48
    r *= (1.0 - lash_cast)
    g *= (1.0 - lash_cast)
    b *= (1.0 - lash_cast * 0.8)

    # Crisp anime specular catchlights
    hl1 = 1.0 - smoothstep(0.14, 0.23, np.sqrt(((iu + 0.34) / 0.85) ** 2 + ((iv - 0.36) / 1.1) ** 2))
    hl2 = 1.0 - smoothstep(0.06, 0.11, np.sqrt((iu - 0.32) ** 2 + (iv + 0.38) ** 2))
    hl = np.clip(hl1 + hl2, 0.0, 1.0)
    r = np.clip(r * (1.0 - hl) + hl, 0, 1)
    g = np.clip(g * (1.0 - hl) + hl, 0, 1)
    b = np.clip(b * (1.0 - hl) + hl, 0, 1)
    return r, g, b


def generate_hero_face(out_dir, prefix, skin_rgb, blush_rgb, brow_rgb, eye_style, has_byakugo=False, size=2048):
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x / (size - 1)
    v = 1.0 - (y / (size - 1))

    img = np.zeros((size, size, 3), dtype=np.float32)
    img[:, :, 0] = skin_rgb[0]
    img[:, :, 1] = skin_rgb[1]
    img[:, :, 2] = skin_rgb[2]

    # Cheek blush & nose warmth
    blush_l = np.exp(-((u - 0.355) / 0.075) ** 2 - ((v - 0.525) / 0.050) ** 2)
    blush_r = np.exp(-((u - 0.645) / 0.075) ** 2 - ((v - 0.525) / 0.050) ** 2)
    blush = np.clip(blush_l + blush_r, 0, 1) * (0.36 if eye_style == "sakura" else 0.20)
    img = img * (1.0 - blush[:, :, None]) + np.array(blush_rgb)[None, None, :] * blush[:, :, None]

    # Sclera [0..0.35, 0..0.27]
    sclera_mask = (u <= 0.35) & (v <= 0.27)
    sv = np.clip(v / 0.27, 0, 1)
    lid_sh = smoothstep(0.58, 0.96, sv)
    img[:, :, 0] = np.where(sclera_mask, 0.985 * (1.0 - 0.20 * lid_sh), img[:, :, 0])
    img[:, :, 1] = np.where(sclera_mask, 0.980 * (1.0 - 0.18 * lid_sh), img[:, :, 1])
    img[:, :, 2] = np.where(sclera_mask, 0.990 * (1.0 - 0.08 * lid_sh), img[:, :, 2])

    # Iris [0.35..0.67, 0..0.27]
    iris_mask = (u > 0.35) & (u <= 0.67) & (v <= 0.27)
    ir_r, ir_g, ir_b = paint_iris_region(u, v, iris_mask, eye_style)
    img[:, :, 0] = np.where(iris_mask, ir_r, img[:, :, 0])
    img[:, :, 1] = np.where(iris_mask, ir_g, img[:, :, 1])
    img[:, :, 2] = np.where(iris_mask, ir_b, img[:, :, 2])

    # Lashes & Brows [0.67..0.85, 0..0.27]
    lash_mask = (u > 0.67) & (u <= 0.85) & (v <= 0.135)
    brow_mask = (u > 0.67) & (u <= 0.85) & (v > 0.135) & (v <= 0.27)
    img[:, :, 0] = np.where(lash_mask, 0.10, img[:, :, 0])
    img[:, :, 1] = np.where(lash_mask, 0.08, img[:, :, 1])
    img[:, :, 2] = np.where(lash_mask, 0.10, img[:, :, 2])
    img[:, :, 0] = np.where(brow_mask, brow_rgb[0], img[:, :, 0])
    img[:, :, 1] = np.where(brow_mask, brow_rgb[1], img[:, :, 1])
    img[:, :, 2] = np.where(brow_mask, brow_rgb[2], img[:, :, 2])

    # Mouth interior [0.85..1.0, 0..0.27]
    mouth_mask = (u > 0.85) & (v <= 0.18)
    teeth_mask = (u > 0.85) & (v > 0.18) & (v <= 0.27)
    img[:, :, 0] = np.where(mouth_mask, 0.66, img[:, :, 0])
    img[:, :, 1] = np.where(mouth_mask, 0.26, img[:, :, 1])
    img[:, :, 2] = np.where(mouth_mask, 0.29, img[:, :, 2])
    img[:, :, 0] = np.where(teeth_mask, 0.97, img[:, :, 0])
    img[:, :, 1] = np.where(teeth_mask, 0.96, img[:, :, 1])
    img[:, :, 2] = np.where(teeth_mask, 0.95, img[:, :, 2])

    pil = Image.fromarray((np.clip(img, 0, 1) * 255.0).astype(np.uint8), mode="RGB")
    draw = ImageDraw.Draw(pil)

    def uv_px(uu, vv):
        return (uu * (size - 1), (1.0 - vv) * (size - 1))

    # Mouth contour line
    mpts = []
    for k in range(17):
        t = (k / 16.0) * 2.0 - 1.0
        uu = 0.50 + t * (0.040 if eye_style != "sakura" else 0.036)
        vv = 0.392 + (0.004 if eye_style == "sakura" else -0.001) * (t * t)
        mpts.append(uv_px(uu, vv))
    lip_line_col = (182, 92, 98) if eye_style == "sakura" else (120, 72, 66)
    draw.line(mpts, fill=lip_line_col, width=5)

    # Sakura's iconic violet Byakugo diamond seal on center forehead!
    if has_byakugo:
        cx, cy = uv_px(0.50, 0.725)
        dx, dy = size * 0.011, size * 0.022
        draw.polygon([(cx, cy - dy), (cx + dx, cy), (cx, cy + dy), (cx - dx, cy)],
                     fill=(108, 42, 162), outline=(48, 16, 86), width=3)

    # Kakashi's left-eye vertical scar line (subtle authentic detail!)
    if eye_style == "kakashi":
        draw.line([uv_px(0.605, 0.74), uv_px(0.605, 0.50)], fill=(176, 118, 108), width=5)

    pil.save(os.path.join(out_dir, f"{prefix}_Face_BaseColor.png"))

    ilm = np.zeros((size, size, 4), dtype=np.uint8)
    ilm[:, :, 0] = 0
    ilm[:, :, 1] = 242
    ilm[:, :, 2] = np.where(iris_mask, 165, 22).astype(np.uint8)
    ilm[:, :, 3] = 115
    Image.fromarray(ilm, mode="RGBA").save(os.path.join(out_dir, f"{prefix}_Face_ILM.png"))
    generate_face_sdf(os.path.join(out_dir, f"{prefix}_Face_SDF.png"), size=512)


def generate_hero_hair(out_dir, prefix, root_rgb, mid_rgb, tip_rgb, size=1024):
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x / (size - 1)
    v = 1.0 - (y / (size - 1))

    t1 = smoothstep(0.0, 0.35, v)[:, :, None]
    t2 = smoothstep(0.48, 0.96, v)[:, :, None]
    col = np.array(root_rgb) * (1.0 - t1) + np.array(mid_rgb) * t1
    col = col * (1.0 - t2) + np.array(tip_rgb) * t2

    streaks = 0.55 * np.sin(u * math.tau * 18.0 + np.sin(v * 6.0) * 0.5) + 0.30 * np.sin(u * math.tau * 42.0)
    col = np.clip(col * (1.0 + 0.06 * streaks[:, :, None]), 0, 1)
    edge_ao = 1.0 - 0.14 * np.exp(-((np.minimum(u, 1.0 - u)) / 0.07) ** 2)
    col *= edge_ao[:, :, None]
    Image.fromarray((col * 255.0).astype(np.uint8), mode="RGB").save(os.path.join(out_dir, f"{prefix}_Hair_BaseColor.png"))

    zigzag = 0.04 * np.sin(u * math.tau * 14.0)
    sheen = np.exp(-((v - (0.48 + zigzag)) / 0.070) ** 2)
    ao = np.clip(0.58 + 0.42 * smoothstep(0.0, 0.35, v) * edge_ao, 0, 1)
    ilm = np.zeros((size, size, 4), dtype=np.uint8)
    ilm[:, :, 0] = 20
    ilm[:, :, 1] = (ao * 255.0).astype(np.uint8)
    ilm[:, :, 2] = (np.clip(sheen, 0, 1) * 255.0).astype(np.uint8)
    ilm[:, :, 3] = 215
    Image.fromarray(ilm, mode="RGBA").save(os.path.join(out_dir, f"{prefix}_Hair_ILM.png"))


def generate_hero_cloth(out_dir, prefix, palette, size=2048):
    """
    Semantic 2048x2048 Outfit Atlas sharing clean quadrant UV map:
      - [0.00..0.50, 0.50..1.00]: Main Top / Cloak / Flak Vest (lower vs upper + back crest)
      - [0.50..1.00, 0.50..1.00]: Trousers / Skirt + Bandage strip [pu > 0.78]
      - [0.00..0.34, 0.00..0.50]: Body Skin
      - [0.34..0.64, 0.24..0.50]: Undershirt / Accent Rope / Trim
      - [0.34..0.64, 0.00..0.24]: Boots / Sandals
      - [0.64..1.00, 0.26..0.50]: Headband Cloth / Mask [0.64..0.80] + Steel Plate [0.80..1.00]
      - [0.64..1.00, 0.00..0.26]: Pouch / Holster [0.64..0.82] + Weapon Blade & Wrap [0.82..1.00]
    """
    base = np.zeros((size, size, 3), dtype=np.float32)
    ilm = np.zeros((size, size, 4), dtype=np.float32)
    ilm[:, :, 1] = 0.90
    ilm[:, :, 3] = 0.88

    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u = x / (size - 1)
    v = 1.0 - (y / (size - 1))

    # 1. Top / Cloak / Vest
    m_top = (u < 0.50) & (v >= 0.50)
    ju = np.clip(u / 0.50, 0, 1)
    jv = np.clip((v - 0.50) / 0.50, 0, 1)
    fold = 0.93 + 0.07 * np.sin(ju * math.tau * 6.0 + jv * 3.0) * np.cos(jv * math.tau * 2.5)
    split = smoothstep(0.46, 0.49, jv)
    top_col = (np.array(palette["top_lower"]) * (1.0 - split[:, :, None]) + np.array(palette["top_upper"]) * split[:, :, None]) * fold[:, :, None]
    base = np.where(m_top[:, :, None], top_col, base)

    # 2. Trousers / Skirt + Bandage/Rope accent
    m_pants = (u >= 0.50) & (v >= 0.50)
    pu = np.clip((u - 0.50) / 0.50, 0, 1)
    pv = np.clip((v - 0.50) / 0.50, 0, 1)
    p_fold = 0.92 + 0.08 * np.sin(pu * math.tau * 5.0) * np.sin(pv * math.tau * 3.0)
    base = np.where(m_pants[:, :, None], np.array(palette["pants"]) * p_fold[:, :, None], base)
    m_accent = m_pants & (pu > 0.78)
    wrap_lines = 0.88 + 0.12 * np.sin(pv * math.tau * 10.0)
    base = np.where(m_accent[:, :, None], np.array(palette["wrap"]) * wrap_lines[:, :, None], base)

    # 3. Skin
    m_skin = (u < 0.34) & (v < 0.50)
    base = np.where(m_skin[:, :, None], np.array(palette["skin"]), base)
    ilm[:, :, 3] = np.where(m_skin, 0.62, ilm[:, :, 3])

    # 4. Undershirt / Rope / Lining
    m_under = (u >= 0.34) & (u < 0.64) & (v >= 0.24) & (v < 0.50)
    base = np.where(m_under[:, :, None], np.array(palette["under"]), base)

    # 5. Boots / Sandals
    m_boots = (u >= 0.34) & (u < 0.64) & (v < 0.24)
    base = np.where(m_boots[:, :, None], np.array(palette["boots"]), base)
    ilm[:, :, 0] = np.where(m_boots, 0.14, ilm[:, :, 0])

    # 6. Headband Cloth / Mask + Brushed Steel Plate
    m_hb_cloth = (u >= 0.64) & (u < 0.80) & (v >= 0.26) & (v < 0.50)
    m_hb_plate = (u >= 0.80) & (v >= 0.26) & (v < 0.50)
    base = np.where(m_hb_cloth[:, :, None], np.array(palette["headband"]), base)
    pl_u = (u - 0.80) / 0.20
    steel_g = 0.86 + 0.14 * np.sin(pl_u * math.pi)
    base = np.where(m_hb_plate[:, :, None], np.array([0.74, 0.78, 0.84]) * steel_g[:, :, None], base)
    ilm[:, :, 0] = np.where(m_hb_plate, 0.95, ilm[:, :, 0])
    ilm[:, :, 2] = np.where(m_hb_plate, 0.85, ilm[:, :, 2])

    # 7. Pouch & Weapon
    m_pouch = (u >= 0.64) & (u < 0.82) & (v < 0.26)
    m_blade = (u >= 0.82) & (v >= 0.12) & (v < 0.26)
    m_grip  = (u >= 0.82) & (v < 0.12)
    base = np.where(m_pouch[:, :, None], np.array(palette["pouch"]), base)
    base = np.where(m_blade[:, :, None], np.array([0.82, 0.85, 0.90]), base)
    base = np.where(m_grip[:, :, None], np.array(palette["grip"]), base)
    ilm[:, :, 0] = np.where(m_blade, 0.96, ilm[:, :, 0])
    ilm[:, :, 2] = np.where(m_blade, 0.92, ilm[:, :, 2])

    pil = Image.fromarray((np.clip(base, 0, 1) * 255.0).astype(np.uint8), mode="RGB")
    draw = ImageDraw.Draw(pil)

    def uv_px(uu, vv):
        return (uu * (size - 1), (1.0 - vv) * (size - 1))

    # Hero-specific emblems & stitching
    if prefix == "Sasuke":
        # Iconic Red/White Uchiha Fan Crest on back center (0.375, 0.80)!
        cx, cy = uv_px(0.375, 0.80)
        r_c = int(size * 0.042)
        draw.pieslice([cx - r_c, cy - r_c, cx + r_c, cy + r_c], 180, 360, fill=(214, 38, 38), outline=(36, 16, 18), width=4)
        draw.pieslice([cx - r_c, cy - r_c, cx + r_c, cy + r_c], 0, 180, fill=(242, 242, 246), outline=(36, 16, 18), width=4)
        draw.rectangle([cx - 8, cy + r_c - 6, cx + 8, cy + r_c + 26], fill=(242, 242, 246), outline=(36, 16, 18), width=3)
    elif prefix == "Sakura":
        # Crisp white circle crest on Sakura's crimson qipao back + white front zipper!
        cx, cy = uv_px(0.375, 0.80)
        r_c = int(size * 0.038)
        draw.ellipse([cx - r_c, cy - r_c, cx + r_c, cy + r_c], outline=(245, 242, 246), width=12)
        draw.line([uv_px(0.015, 0.52), uv_px(0.015, 0.98)], fill=(242, 240, 246), width=10)
        draw.line([uv_px(0.240, 0.52), uv_px(0.240, 0.98)], fill=(242, 240, 246), width=10)
    elif prefix == "Kakashi":
        # Red Uzumaki swirl on Jonin flak vest back + olive chest pocket outlines!
        cx, cy = uv_px(0.375, 0.80)
        r_c = int(size * 0.042)
        draw.ellipse([cx - r_c, cy - r_c, cx + r_c, cy + r_c], fill=(196, 38, 34), outline=(44, 16, 16), width=5)
        sp = [(cx + r_c * (0.12 + 0.68 * (i / 49.0)) * math.cos((i / 49.0) * math.tau * 2.0),
               cy + r_c * (0.12 + 0.68 * (i / 49.0)) * math.sin((i / 49.0) * math.tau * 2.0)) for i in range(50)]
        draw.line(sp, fill=(44, 16, 16), width=6)
        # Flak vest front scroll pockets & zipper
        for px0 in (0.04, 0.16):
            p1, p2 = uv_px(px0, 0.86), uv_px(px0 + 0.06, 0.72)
            draw.rectangle([p1[0], p1[1], p2[0], p2[1]], outline=(48, 58, 38), width=5)

    # Konoha steel plate engraving & rivets (for Sakura red headband & Kakashi tilted headband)
    pcx, pcy = uv_px(0.90, 0.38)
    for rx in (0.822, 0.978):
        for ry in (0.315, 0.380, 0.445):
            px, py = uv_px(rx, ry)
            draw.ellipse([px - 8, py - 8, px + 8, py + 8], fill=(128, 138, 152), outline=(58, 66, 78), width=3)
    leaf_pts = [(pcx + size * (0.005 + 0.026 * (i / 59.0)) * math.cos((i / 59.0) * math.tau * 1.5 - 0.5),
                 pcy + size * (0.005 + 0.026 * (i / 59.0)) * math.sin((i / 59.0) * math.tau * 1.5 - 0.5)) for i in range(60)]
    draw.line(leaf_pts, fill=(38, 44, 54), width=8)

    pil.save(os.path.join(out_dir, f"{prefix}_Cloth_BaseColor.png"))
    Image.fromarray((np.clip(ilm, 0, 1) * 255.0).astype(np.uint8), mode="RGBA").save(os.path.join(out_dir, f"{prefix}_Cloth_ILM.png"))


def generate_all_team7_textures(repo_root):
    # 1. SASUKE (168cm)
    s_dir = os.path.join(repo_root, "Assets", "Game", "Characters", "SasukeHero", "Textures")
    os.makedirs(s_dir, exist_ok=True)
    generate_hero_face(s_dir, "Sasuke", skin_rgb=(0.96, 0.84, 0.76), blush_rgb=(0.90, 0.65, 0.62), brow_rgb=(0.10, 0.11, 0.16), eye_style="sasuke")
    generate_hero_hair(s_dir, "Sasuke", root_rgb=(0.06, 0.07, 0.12), mid_rgb=(0.10, 0.12, 0.20), tip_rgb=(0.16, 0.20, 0.32))
    generate_hero_cloth(s_dir, "Sasuke", {
        "top_lower": (0.16, 0.17, 0.20), "top_upper": (0.14, 0.15, 0.18),  # Dark Wandering Cloak
        "pants": (0.14, 0.16, 0.28), "wrap": (0.48, 0.31, 0.58),          # Navy trousers + Purple rope obi!
        "skin": (0.96, 0.84, 0.76), "under": (0.86, 0.86, 0.90),          # Pale lavender-white inner shirt
        "boots": (0.16, 0.17, 0.21), "headband": (0.46, 0.44, 0.30),      # Olive-gold cloak lining
        "pouch": (0.18, 0.16, 0.20), "grip": (0.14, 0.15, 0.20),
    })

    # 2. SAKURA (161cm)
    k_dir = os.path.join(repo_root, "Assets", "Game", "Characters", "SakuraHero", "Textures")
    os.makedirs(k_dir, exist_ok=True)
    generate_hero_face(k_dir, "Sakura", skin_rgb=(0.98, 0.84, 0.76), blush_rgb=(0.96, 0.62, 0.64), brow_rgb=(0.76, 0.40, 0.48), eye_style="sakura", has_byakugo=True)
    generate_hero_hair(k_dir, "Sakura", root_rgb=(0.86, 0.44, 0.55), mid_rgb=(0.96, 0.62, 0.72), tip_rgb=(0.99, 0.76, 0.83))
    generate_hero_cloth(k_dir, "Sakura", {
        "top_lower": (0.56, 0.13, 0.24), "top_upper": (0.58, 0.14, 0.25),  # Crimson qipao top
        "pants": (0.86, 0.60, 0.68), "wrap": (0.94, 0.94, 0.96),          # Pale pink skirt + white thigh bandage
        "skin": (0.98, 0.84, 0.76), "under": (0.16, 0.16, 0.20),          # Black inner bike shorts
        "boots": (0.31, 0.19, 0.30), "headband": (0.68, 0.12, 0.20),      # Tall purple boots + Red headband!
        "pouch": (0.32, 0.18, 0.30), "grip": (0.92, 0.92, 0.95),
    })

    # 3. KAKASHI (181cm)
    c_dir = os.path.join(repo_root, "Assets", "Game", "Characters", "KakashiHero", "Textures")
    os.makedirs(c_dir, exist_ok=True)
    generate_hero_face(c_dir, "Kakashi", skin_rgb=(0.95, 0.81, 0.72), blush_rgb=(0.88, 0.64, 0.60), brow_rgb=(0.64, 0.67, 0.72), eye_style="kakashi")
    generate_hero_hair(c_dir, "Kakashi", root_rgb=(0.62, 0.66, 0.72), mid_rgb=(0.82, 0.86, 0.90), tip_rgb=(0.94, 0.96, 0.98))
    generate_hero_cloth(c_dir, "Kakashi", {
        "top_lower": (0.42, 0.48, 0.31), "top_upper": (0.44, 0.50, 0.33),  # Olive Konoha Jonin flak jacket!
        "pants": (0.15, 0.17, 0.22), "wrap": (0.92, 0.92, 0.95),          # Dark Jonin pants + leg bandages
        "skin": (0.95, 0.81, 0.72), "under": (0.14, 0.16, 0.22),          # Dark navy shinobi turtleneck
        "boots": (0.14, 0.15, 0.20), "headband": (0.13, 0.15, 0.22),      # Navy face mask & tilted headband
        "pouch": (0.44, 0.36, 0.24), "grip": (0.90, 0.90, 0.94),
    })
    print("[TEAM7_TEX] Generated all dedicated 2K textures for Sasuke, Sakura, and Kakashi!")


if __name__ == "__main__":
    generate_all_team7_textures(os.getcwd())
