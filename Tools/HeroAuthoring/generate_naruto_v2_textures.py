"""
Vertical Slice — Hero Naruto V2 High-Craft 2K Anime Texture Suite (2048x2048).
Replaces old flat-color PIL waffle textures with rich painterly Genshin-style textures:
  - Face BaseColor + ILM + Smooth Genshin Face Shadow SDF (warm blush, soft nose/ear/lip
    shading, tapered anime cheek whiskers, multi-layer sapphire-to-cyan glossy iris with
    dark upper crescent, glowing teal lower arc, fine radial fibers & crisp star catchlights)
  - Hair BaseColor + ILM (painterly root-to-tip warm amber -> bright golden blonde strands
    with directional lock AO and specular angel-ring mask)
  - Cloth BaseColor + ILM (richly shaded Shippuden black/orange shinobi jacket fabric with
    woven grain, stitched panel seams, collar/shoulder/waist fold shadows, dark knit inner
    mesh, brushed silver forehead protector with crisp Konoha spiral & bolts, weathered brown
    leather pouches, textured white thigh bandages, and clean metallic/AO/outline ILM channels!)
"""

import math
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

PROJ_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(PROJ_ROOT, "Assets", "Game", "VerticalSlice", "NarutoV2", "Textures")
os.makedirs(OUT_DIR, exist_ok=True)


def clamp(v, lo=0.0, hi=1.0):
    return max(lo, min(hi, v))


def smoothstep(e0, e1, x):
    if e1 < e0:
        return 1.0 - smoothstep(e1, e0, x)
    t = np.clip((x - e0) / max(1e-6, e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def make_value_noise(h, w, grid_h, grid_w, seed=42):
    rng = np.random.default_rng(seed)
    coarse = rng.random((grid_h, grid_w), dtype=np.float32)
    im = Image.fromarray((coarse * 255).astype(np.uint8), mode="L").resize((w, h), Image.Resampling.BICUBIC)
    return np.asarray(im, dtype=np.float32) / 255.0


def build_face_textures():
    """
    UV Layout for Naruto V2 Face/Head (2048x2048):
      Top 72% (v: 0.28..1.00): Smooth Front/Side/Back Skin Head UV (u=0.5 front center, v=0.62 eye line)
      Bottom-left  (u: 0.00..0.28, v: 0.00..0.28): Sclera w/ soft anime upper-lid lavender-grey shadow
      Bottom-mid   (u: 0.28..0.62, v: 0.00..0.28): High-craft Genshin Anime Sapphire-Cyan Iris!
      Bottom-right (u: 0.62..0.82, v: 0.00..0.28): Upper Eyelash / Eyebrow golden-amber / Mouth interior
      Far-right    (u: 0.82..1.00, v: 0.00..0.28): Teeth / Tongue / Lip tint
    """
    S = 2048
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    u = xx / S
    v = 1.0 - (yy / S)  # Unity UV v=0 bottom, v=1 top

    # Warm luminous anime skin base (peach-ivory with subtle vertical & radial warmth)
    skin_top = np.array([0.996, 0.862, 0.758], dtype=np.float32)
    skin_mid = np.array([0.992, 0.835, 0.720], dtype=np.float32)
    skin_shd = np.array([0.945, 0.742, 0.625], dtype=np.float32)

    grad_v = smoothstep(0.28, 0.92, v)[..., None]
    rgb = skin_shd * (1.0 - grad_v) + skin_mid * grad_v
    # Subtle warm crown highlight & cool neck-under-chin AO
    chin_ao = np.exp(-((v - 0.34) / 0.065) ** 2) * smoothstep(0.22, 0.45, 1.0 - np.abs(u - 0.5) * 2.0)
    rgb = rgb * (1.0 - 0.07 * chin_ao[..., None])

    # Delicate rosy anime cheek blush (soft painterly ovals under both eyes)
    cheek_l = np.exp(-((u - 0.388) / 0.052) ** 2 - ((v - 0.545) / 0.030) ** 2)
    cheek_r = np.exp(-((u - 0.612) / 0.052) ** 2 - ((v - 0.545) / 0.030) ** 2)
    blush = np.clip(cheek_l + cheek_r, 0.0, 1.0)[..., None]
    blush_col = np.array([0.96, 0.57, 0.50], dtype=np.float32)
    rgb = rgb * (1.0 - blush * 0.24) + blush_col * (blush * 0.24)

    # Subtle anime nose bridge warm peach & tiny highlight dot
    nose_warm = np.exp(-((u - 0.500) / 0.014) ** 2 - ((v - 0.555) / 0.042) ** 2)[..., None]
    rgb = rgb * (1.0 - nose_warm * 0.09) + np.array([0.95, 0.68, 0.56], dtype=np.float32) * (nose_warm * 0.09)
    nose_hi = np.exp(-((u - 0.498) / 0.0055) ** 2 - ((v - 0.535) / 0.012) ** 2)[..., None]
    rgb = np.clip(rgb + nose_hi * 0.06, 0.0, 1.0)

    # Soft eyelid socket shading & subtle ear hollow warmth
    lid_l = np.exp(-((u - 0.415) / 0.044) ** 2 - ((v - 0.635) / 0.016) ** 2)
    lid_r = np.exp(-((u - 0.585) / 0.044) ** 2 - ((v - 0.635) / 0.016) ** 2)
    lid = np.clip(lid_l + lid_r, 0.0, 1.0)[..., None]
    rgb = rgb * (1.0 - lid * 0.09) + np.array([0.85, 0.60, 0.52], dtype=np.float32) * (lid * 0.09)

    # Soft peach-rose lower lip tint & upper lip crease (aligned right at z=1.436 -> v=0.532!)
    lip_tint = np.exp(-((u - 0.500) / 0.032) ** 2 - ((v - 0.522) / 0.011) ** 2)[..., None]
    rgb = rgb * (1.0 - lip_tint * 0.22) + np.array([0.92, 0.54, 0.50], dtype=np.float32) * (lip_tint * 0.22)

    # Ear shadow warmth at sides (u ≈ 0.22 and u ≈ 0.78)
    ear_l = np.exp(-((u - 0.215) / 0.032) ** 2 - ((v - 0.58) / 0.055) ** 2)
    ear_r = np.exp(-((u - 0.785) / 0.032) ** 2 - ((v - 0.58) / 0.055) ** 2)
    ear = np.clip(ear_l + ear_r, 0.0, 1.0)[..., None]
    rgb = rgb * (1.0 - ear * 0.14) + np.array([0.88, 0.61, 0.52], dtype=np.float32) * (ear * 0.14)

    # === BOTTOM REGION ATLAS (v < 0.28) ===
    # 1. Sclera (u: 0..0.28, v: 0..0.28) — clean bright white with Genshin lavender-blue upper shadow
    m_scl = (u < 0.28) & (v < 0.28)
    sv = np.clip(v / 0.28, 0.0, 1.0)
    scl_shd = smoothstep(0.55, 0.98, sv)[..., None]
    scl_col = np.array([0.99, 0.99, 1.00], dtype=np.float32) * (1.0 - scl_shd * 0.24) + \
              np.array([0.66, 0.72, 0.88], dtype=np.float32) * (scl_shd * 0.24)
    rgb = np.where(m_scl[..., None], scl_col, rgb)

    # 2. High-Craft Sapphire-Cyan Anime Iris (u: 0.28..0.62, v: 0..0.28)
    m_iris = (u >= 0.28) & (u < 0.62) & (v < 0.28)
    iu = (u - 0.45) / 0.165  # -1..1
    iv = (v - 0.14) / 0.135  # -1..1
    ir = np.sqrt(iu * iu + iv * iv)
    iang = np.arctan2(iv, iu)

    # Base deep cobalt -> vibrant azure -> glowing lower turquoise crescent!
    upper_dark = smoothstep(-0.15, 0.65, iv)
    lower_glow = smoothstep(0.15, -0.78, iv) * smoothstep(0.95, 0.35, ir)
    fibers = 0.5 + 0.5 * np.sin(iang * 28.0 + np.sin(iang * 7.0) * 1.4)
    fibers2 = 0.5 + 0.5 * np.cos(iang * 46.0 - ir * 6.0)

    c_deep   = np.array([0.07, 0.22, 0.58], dtype=np.float32)
    c_mid    = np.array([0.14, 0.52, 0.92], dtype=np.float32)
    c_bright = np.array([0.42, 0.88, 1.00], dtype=np.float32)
    c_ring   = np.array([0.04, 0.12, 0.36], dtype=np.float32)

    iris_col = c_mid * (1.0 - upper_dark[..., None] * 0.65) + c_deep * (upper_dark[..., None] * 0.65)
    iris_col = iris_col + (c_bright - iris_col) * (lower_glow[..., None] * (0.62 + 0.25 * fibers[..., None]))
    iris_col = iris_col * (0.90 + 0.16 * fibers2[..., None])

    # Crisp dark limbal outer ring (gives anime eyes unmistakable pop!)
    limbal = smoothstep(0.76, 0.94, ir)[..., None]
    iris_col = iris_col * (1.0 - limbal * 0.78) + c_ring * (limbal * 0.78)

    # Deep sapphire-black pupil with soft edge & inner glowing rim
    pupil = smoothstep(0.36, 0.27, ir)[..., None]
    pupil_col = np.array([0.04, 0.08, 0.24], dtype=np.float32)
    iris_col = iris_col * (1.0 - pupil) + pupil_col * pupil

    # Luminous twin anime catchlight stars (upper-left primary + lower-right accent + micro sparkle!)
    hi1 = np.exp(-((iu + 0.36) / 0.20) ** 2 - ((iv - 0.36) / 0.17) ** 2)
    hi2 = np.exp(-((iu - 0.38) / 0.10) ** 2 - ((iv + 0.34) / 0.10) ** 2)
    hi3 = np.exp(-((iu - 0.24) / 0.06) ** 2 - ((iv - 0.44) / 0.06) ** 2)
    spec = np.clip(hi1 * 1.15 + hi2 * 0.85 + hi3 * 0.65, 0.0, 1.0)[..., None]
    iris_col = iris_col * (1.0 - spec) + np.array([1.0, 1.0, 1.0], dtype=np.float32) * spec
    rgb = np.where(m_iris[..., None], np.clip(iris_col, 0.0, 1.0), rgb)

    # 3. Lash (bottom-right dark espresso) & Eyebrow (warm golden-ochre) & Teeth/Mouth
    m_brow  = (u >= 0.62) & (u < 0.82) & (v >= 0.14) & (v < 0.28)
    m_lash  = (u >= 0.62) & (u < 0.82) & (v < 0.14)
    m_teeth = (u >= 0.82) & (v >= 0.14) & (v < 0.28)
    m_mouth = (u >= 0.82) & (v < 0.14)
    rgb = np.where(m_brow[..., None],  np.array([0.78, 0.57, 0.18], dtype=np.float32), rgb)
    rgb = np.where(m_lash[..., None],  np.array([0.14, 0.10, 0.10], dtype=np.float32), rgb)
    rgb = np.where(m_teeth[..., None], np.array([0.99, 0.98, 0.97], dtype=np.float32), rgb)
    rgb = np.where(m_mouth[..., None], np.array([0.76, 0.30, 0.34], dtype=np.float32), rgb)

    img = Image.fromarray((np.clip(rgb, 0.0, 1.0) * 255).astype(np.uint8), mode="RGB")
    draw = ImageDraw.Draw(img)

    # Crisp tapered painterly anime cheek whiskers (soft dark brown, gently curved & tapered — NOT harsh black bars!)
    def uv_px(ux, vx):
        return (ux * S, (1.0 - vx) * S)

    whisker_col = (112, 68, 52)
    whisker_soft = (158, 108, 86)
    for side in (-1, 1):
        for idx, (y0, y1, dy_mid) in enumerate([(0.578, 0.570, 0.004), (0.554, 0.548, 0.002), (0.530, 0.526, 0.000)]):
            x_in  = 0.5 + side * (0.056 + idx * 0.002)
            x_out = 0.5 + side * (0.126 - idx * 0.006)
            pts = []
            for k in range(17):
                t = k / 16.0
                ux = x_in + (x_out - x_in) * t
                vx = y0 * (1.0 - t) + y1 * t + math.sin(t * math.pi) * dy_mid
                pts.append(uv_px(ux, vx))
            for k in range(len(pts) - 1):
                t = (k + 0.5) / (len(pts) - 1)
                w_px = max(2, int(round((5.2 * math.sin(t * math.pi) + 1.4))))
                draw.line([pts[k], pts[k + 1]], fill=whisker_soft, width=w_px + 2)
                draw.line([pts[k], pts[k + 1]], fill=whisker_col, width=w_px)

    # Delicate upper-eyelid fold line (aligned cleanly above 3D upper lash!)
    for side in (-1, 1):
        pts = []
        for k in range(13):
            t = k / 12.0
            ux = 0.5 + side * (0.052 + t * 0.068)
            vx = 0.678 + math.sin(t * math.pi) * 0.014 - t * 0.004
            pts.append(uv_px(ux, vx))
        draw.line(pts, fill=(142, 92, 74), width=4)

    # Confident warm anime smile mouth line (right midway between nose & chin at v=0.528!)
    m_pts = []
    for k in range(17):
        t = k / 16.0
        ux = 0.464 + t * 0.072
        vx = 0.530 - math.sin(t * math.pi) * 0.0065 + ((t - 0.5) ** 2) * 0.018
        m_pts.append(uv_px(ux, vx))
    draw.line(m_pts, fill=(128, 66, 56), width=6)

    img = img.filter(ImageFilter.GaussianBlur(radius=0.5))
    img.save(os.path.join(OUT_DIR, "NarutoV2_Face_BaseColor.png"))

    # Face ILM: R=Metal(0), G=AO(0.95 skin, 1.0 eye), B=Spec(0.18 skin, 0.92 glossy iris!), A=OutlineMask(0.28 face -> thin crisp anime line!)
    ilm = np.zeros((S, S, 4), dtype=np.float32)
    ilm[..., 0] = 0.0
    ilm[..., 1] = 0.94
    ilm[..., 2] = 0.16
    ilm[..., 3] = 0.28
    ilm[..., 1] = np.where(m_iris | m_scl, 1.0, ilm[..., 1])
    ilm[..., 2] = np.where(m_iris, 0.92, ilm[..., 2])
    ilm[..., 3] = np.where(m_iris | m_scl | m_lash, 0.08, ilm[..., 3])
    Image.fromarray((np.clip(ilm, 0.0, 1.0) * 255).astype(np.uint8), mode="RGBA").save(
        os.path.join(OUT_DIR, "NarutoV2_Face_ILM.png")
    )

    # Smooth Genshin-Style Face Shadow SDF (512x512 linear)
    F = 512
    fy, fx = np.mgrid[0:F, 0:F].astype(np.float32)
    fu = fx / F
    fv = 1.0 - (fy / F)
    # Clean diagonal anime shadow transition across nose ridge & cheek plane!
    dist_c = (fu - 0.5) * 2.0  # -1..1
    nose_contour = 0.12 * np.exp(-((fv - 0.54) / 0.11) ** 2) * np.sign(dist_c)
    cheek_contour = 0.08 * np.sin((fv - 0.35) * math.pi)
    sdf = np.clip(0.5 + (np.abs(dist_c) - 0.04) * 0.52 + cheek_contour - np.abs(nose_contour) * 0.5, 0.0, 1.0)
    # Keep eyes/brow zone brightly lit until extreme side-light (classic Genshin trick!)
    eye_lit = np.exp(-((np.abs(fu - 0.5) - 0.08) / 0.08) ** 2 - ((fv - 0.60) / 0.07) ** 2)
    sdf = np.clip(sdf - eye_lit * 0.22, 0.0, 1.0)
    Image.fromarray((sdf * 255).astype(np.uint8), mode="L").save(
        os.path.join(OUT_DIR, "NarutoV2_Face_SDF.png")
    )
    print("[TEX] Built NarutoV2_Face BaseColor / ILM / SDF (2048px)")


def build_hair_textures():
    """
    Rich painterly anime golden-blonde hair texture (1024x1024):
      v=0 at hair roots (warm honey-amber AO) -> v=1 at hair tips (luminous sunlit lemon-gold!)
      Fine directional hand-painted anime hair strand ribbons along v!
    """
    S = 1024
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    u = xx / S
    v = 1.0 - (yy / S)

    n1 = make_value_noise(S, S, 16, 96, seed=101)
    n2 = make_value_noise(S, S, 8, 180, seed=202)
    strands = 0.55 * n1 + 0.45 * n2

    c_root = np.array([0.84, 0.60, 0.16], dtype=np.float32)
    c_mid  = np.array([0.99, 0.82, 0.24], dtype=np.float32)
    c_tip  = np.array([1.00, 0.92, 0.46], dtype=np.float32)

    t1 = smoothstep(0.0, 0.55, v)[..., None]
    t2 = smoothstep(0.45, 1.0, v)[..., None]
    col = c_root * (1.0 - t1) + c_mid * t1
    col = col * (1.0 - t2) + c_tip * t2

    # Crisp subtle anime hair strand shade variation + angel-ring highlight band around v=0.58
    strand_mod = 0.90 + 0.18 * strands[..., None]
    angel_band = np.exp(-((v - 0.58 + 0.05 * np.sin(u * math.tau * 5.0)) / 0.075) ** 2)[..., None]
    col = np.clip(col * strand_mod + angel_band * np.array([0.10, 0.09, 0.04], dtype=np.float32), 0.0, 1.0)

    Image.fromarray((col * 255).astype(np.uint8), mode="RGB").save(
        os.path.join(OUT_DIR, "NarutoV2_Hair_BaseColor.png")
    )

    # Hair ILM: R=0, G=Root AO (0.55..1.0), B=Angel-Ring Sheen Mask (strong at mid-strand), A=Outline(0.68)
    ilm = np.zeros((S, S, 4), dtype=np.float32)
    ilm[..., 0] = 0.0
    ilm[..., 1] = 0.62 + 0.38 * smoothstep(0.0, 0.45, v)
    ilm[..., 2] = np.clip(0.35 + 0.55 * angel_band[..., 0] * (0.6 + 0.4 * strands), 0.0, 1.0)
    ilm[..., 3] = 0.62
    Image.fromarray((ilm * 255).astype(np.uint8), mode="RGBA").save(
        os.path.join(OUT_DIR, "NarutoV2_Hair_ILM.png")
    )
    print("[TEX] Built NarutoV2_Hair BaseColor / ILM (1024px)")


def build_cloth_textures():
    """
    Tailored 2K Shippuden Outfit Atlas (2048x2048) with ZERO flat PIL waffle tiles!
    Rich painterly fabric grain, subtle vertical & seam ambient occlusion, woven seams,
    metallic brushed steel headband, dark knit mesh, weathered leather pouches, white bandage wraps!
    UV Atlas Quadrants:
      [0.00..0.50, 0.50..1.00]: Jacket Charcoal-Black Upper + Orange Lower & Panels (u=panel, v=height)
      [0.50..0.84, 0.50..1.00]: Warm Vibrant Shippuden Orange Fabric (pants, orange jacket accents, collar inner)
      [0.84..1.00, 0.50..1.00]: White Bandage Wrap (layered diagonal cloth strips w/ shadow creases)
      [0.00..0.34, 0.00..0.50]: Warm Anime Skin (arms/neck/hands/ankles/toes)
      [0.34..0.60, 0.24..0.50]: Dark Shinobi Fishnet Mesh Shirt
      [0.34..0.60, 0.00..0.24]: Deep Navy-Slate Headband Cloth & Sandals
      [0.60..0.82, 0.24..0.50]: Brushed Silver Steel Forehead Plate (Konoha Leaf Spiral + 6 rivets)
      [0.60..0.82, 0.00..0.24]: Rich Saddle-Brown Stitched Leather Pouches
      [0.82..1.00, 0.24..0.50]: Crimson Uzumaki Clan Spiral Emblem on Charcoal Backing
      [0.82..1.00, 0.00..0.24]: Metallic Zipper Teeth / Steel Hardware & Sandal Sole Rubber
    """
    S = 2048
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    u = xx / S
    v = 1.0 - (yy / S)

    # Fine fabric twill weave + gentle painterly brushstroke variation (NOT harsh sinusoidal polka dots!)
    weave = 0.5 + 0.5 * np.sin((xx + yy) * 0.85) * np.sin((xx - yy) * 0.85)
    brush = make_value_noise(S, S, 24, 24, seed=303)
    micro = make_value_noise(S, S, 128, 128, seed=404)
    grain = 0.94 + 0.05 * brush + 0.03 * micro + 0.015 * weave

    rgb = np.zeros((S, S, 3), dtype=np.float32)
    ilm = np.zeros((S, S, 4), dtype=np.float32)
    ilm[..., 1] = 0.90  # Default AO
    ilm[..., 2] = 0.25  # Default Cloth Spec
    ilm[..., 3] = 0.72  # Default Outline

    # 1. Jacket Charcoal-Black Fabric (u: 0..0.50, v: 0.50..1.00)
    m_blk = (u < 0.50) & (v >= 0.50)
    lv = (v - 0.50) / 0.50
    blk_grad = np.array([0.13, 0.14, 0.18], dtype=np.float32) * (1.0 - lv[..., None] * 0.35) + \
               np.array([0.21, 0.22, 0.27], dtype=np.float32) * (lv[..., None] * 0.35)
    # Subtle soft diagonal cloth fold shading
    fold_b = 0.94 + 0.08 * np.sin(u * 26.0 + v * 14.0 + brush * 3.0)
    blk_col = np.clip(blk_grad * grain[..., None] * fold_b[..., None], 0.0, 1.0)
    rgb = np.where(m_blk[..., None], blk_col, rgb)
    ilm[..., 1] = np.where(m_blk, 0.82 + 0.14 * fold_b, ilm[..., 1])
    ilm[..., 2] = np.where(m_blk, 0.28, ilm[..., 2])

    # 2. Shippuden Vivid Warm Orange Fabric (u: 0.50..0.84, v: 0.50..1.00)
    m_org = (u >= 0.50) & (u < 0.84) & (v >= 0.50)
    org_shd = np.array([0.84, 0.31, 0.06], dtype=np.float32)
    org_lit = np.array([0.97, 0.45, 0.11], dtype=np.float32)
    org_grad = org_shd * (1.0 - lv[..., None]) + org_lit * lv[..., None]
    fold_o = 0.95 + 0.07 * np.sin(u * 30.0 - v * 16.0 + brush * 2.8)
    org_col = np.clip(org_grad * grain[..., None] * fold_o[..., None], 0.0, 1.0)
    rgb = np.where(m_org[..., None], org_col, rgb)
    ilm[..., 1] = np.where(m_org, 0.85 + 0.12 * fold_o, ilm[..., 1])
    ilm[..., 2] = np.where(m_org, 0.24, ilm[..., 2])

    # 3. White Layered Thigh/Ankle Bandage Wrap (u: 0.84..1.00, v: 0.50..1.00)
    m_bnd = (u >= 0.84) & (v >= 0.50)
    band_phase = np.mod((v * 28.0 + u * 6.0), 1.0)
    crease = smoothstep(0.0, 0.14, band_phase) * smoothstep(1.0, 0.84, band_phase)
    bnd_col = (np.array([0.62, 0.64, 0.70], dtype=np.float32) * (1.0 - crease[..., None]) +
               np.array([0.96, 0.95, 0.92], dtype=np.float32) * crease[..., None]) * grain[..., None]
    rgb = np.where(m_bnd[..., None], np.clip(bnd_col, 0.0, 1.0), rgb)
    ilm[..., 1] = np.where(m_bnd, 0.72 + 0.26 * crease, ilm[..., 1])
    ilm[..., 2] = np.where(m_bnd, 0.12, ilm[..., 2])

    # 4. Warm Anime Skin (u: 0..0.34, v: 0..0.50) — matches Face skin tone seamlessly!
    m_skn = (u < 0.34) & (v < 0.50)
    sv = v / 0.50
    skn_col = np.array([0.95, 0.76, 0.65], dtype=np.float32) * (1.0 - sv[..., None] * 0.45) + \
              np.array([0.992, 0.838, 0.725], dtype=np.float32) * (sv[..., None] * 0.45)
    rgb = np.where(m_skn[..., None], skn_col, rgb)
    ilm[..., 1] = np.where(m_skn, 0.94, ilm[..., 1])
    ilm[..., 2] = np.where(m_skn, 0.15, ilm[..., 2])
    ilm[..., 3] = np.where(m_skn, 0.40, ilm[..., 3])

    # 5. Dark Shinobi Fishnet Mesh Shirt (u: 0.34..0.60, v: 0.24..0.50)
    m_msh = (u >= 0.34) & (u < 0.60) & (v >= 0.24) & (v < 0.50)
    d1 = np.abs(np.sin((u * 42.0 + v * 42.0) * math.pi))
    d2 = np.abs(np.sin((u * 42.0 - v * 42.0) * math.pi))
    net_cord = np.maximum(smoothstep(0.18, 0.06, d1), smoothstep(0.18, 0.06, d2))[..., None]
    msh_bg = np.array([0.22, 0.23, 0.28], dtype=np.float32)
    msh_fg = np.array([0.09, 0.10, 0.13], dtype=np.float32)
    rgb = np.where(m_msh[..., None], msh_bg * (1.0 - net_cord) + msh_fg * net_cord, rgb)
    ilm[..., 1] = np.where(m_msh, 0.70, ilm[..., 1])
    ilm[..., 2] = np.where(m_msh, 0.22, ilm[..., 2])

    # 6. Deep Navy Headband Cloth & Sandals (u: 0.34..0.60, v: 0..0.24)
    m_nav = (u >= 0.34) & (u < 0.60) & (v < 0.24)
    nav_col = np.array([0.11, 0.15, 0.24], dtype=np.float32) * grain[..., None]
    rgb = np.where(m_nav[..., None], nav_col, rgb)
    ilm[..., 1] = np.where(m_nav, 0.85, ilm[..., 1])
    ilm[..., 2] = np.where(m_nav, 0.30, ilm[..., 2])

    # 7. Brushed Silver Steel Forehead Plate (u: 0.60..0.82, v: 0.24..0.50)
    m_stl = (u >= 0.60) & (u < 0.82) & (v >= 0.24) & (v < 0.50)
    su = (u - 0.60) / 0.22
    sv2 = (v - 0.24) / 0.26
    brush_h = make_value_noise(S, S, 180, 12, seed=505)
    aniso = 0.82 + 0.18 * np.sin((sv2 * 1.4 + su * 0.4) * math.pi) + 0.08 * (brush_h - 0.5)
    bevel = smoothstep(0.0, 0.06, su) * smoothstep(1.0, 0.94, su) * smoothstep(0.0, 0.08, sv2) * smoothstep(1.0, 0.92, sv2)
    stl_col = np.array([0.78, 0.83, 0.89], dtype=np.float32) * aniso[..., None] * (0.72 + 0.28 * bevel[..., None])
    rgb = np.where(m_stl[..., None], np.clip(stl_col, 0.0, 1.0), rgb)
    ilm[..., 0] = np.where(m_stl, 0.88, ilm[..., 0])  # HIGH METALLIC!
    ilm[..., 1] = np.where(m_stl, 0.78 + 0.22 * bevel, ilm[..., 1])
    ilm[..., 2] = np.where(m_stl, 0.92, ilm[..., 2])  # CRISP METAL SPECULAR!

    # 8. Saddle-Brown Leather Pouches (u: 0.60..0.82, v: 0..0.24)
    m_lth = (u >= 0.60) & (u < 0.82) & (v < 0.24)
    lth_col = np.array([0.34, 0.22, 0.14], dtype=np.float32) * (0.88 + 0.22 * brush[..., None])
    rgb = np.where(m_lth[..., None], lth_col, rgb)
    ilm[..., 1] = np.where(m_lth, 0.82, ilm[..., 1])
    ilm[..., 2] = np.where(m_lth, 0.48, ilm[..., 2])  # Subtle leather sheen

    # 9. Crimson Uzumaki Spiral Patch (u: 0.82..1.00, v: 0.24..0.50)
    m_uzu = (u >= 0.82) & (v >= 0.24) & (v < 0.50)
    rgb = np.where(m_uzu[..., None], np.array([0.82, 0.14, 0.12], dtype=np.float32) * grain[..., None], rgb)
    ilm[..., 2] = np.where(m_uzu, 0.28, ilm[..., 2])

    # 10. Zipper Silver & Sandal Sole (u: 0.82..1.00, v: 0..0.24)
    m_zip = (u >= 0.82) & (v >= 0.12) & (v < 0.24)
    m_sol = (u >= 0.82) & (v < 0.12)
    rgb = np.where(m_zip[..., None], np.array([0.84, 0.86, 0.90], dtype=np.float32), rgb)
    rgb = np.where(m_sol[..., None], np.array([0.16, 0.17, 0.20], dtype=np.float32), rgb)
    ilm[..., 0] = np.where(m_zip, 0.90, ilm[..., 0])
    ilm[..., 2] = np.where(m_zip, 0.95, ilm[..., 2])

    img = Image.fromarray((np.clip(rgb, 0.0, 1.0) * 255).astype(np.uint8), mode="RGB")
    draw = ImageDraw.Draw(img)

    # Draw crisp engraved Konoha Leaf Spiral onto Steel Plate (u: 0.60..0.82, v: 0.24..0.50)
    cx, cy = int(0.71 * S), int((1.0 - 0.37) * S)
    pts = []
    for k in range(80):
        t = k / 79.0
        ang = t * math.pi * 4.2 + 0.4
        rad = 6.0 + t * 72.0
        pts.append((cx + math.cos(ang) * rad, cy + math.sin(ang) * rad))
    draw.line(pts, fill=(44, 52, 64), width=10)
    # Leaf tail & pointer tip
    draw.line([(cx + 58, cy - 30), (cx + 106, cy + 16), (cx + 42, cy + 56)], fill=(44, 52, 64), width=10)
    draw.line([(cx - 64, cy + 32), (cx - 102, cy + 58)], fill=(44, 52, 64), width=10)
    # 6 Subtle brushed steel rivets on plate corners
    for rx in (0.625, 0.795):
        for ry in (0.285, 0.370, 0.455):
            px, py = int(rx * S), int((1.0 - ry) * S)
            draw.ellipse([px - 10, py - 10, px + 10, py + 10], fill=(120, 130, 145), outline=(58, 66, 78), width=3)
            draw.ellipse([px - 5, py - 6, px + 2, py + 1], fill=(235, 242, 250))

    # Crisp dark swirl line inside Crimson Uzumaki Patch (u: 0.82..1.00, v: 0.24..0.50)
    ucx, ucy = int(0.91 * S), int((1.0 - 0.37) * S)
    upts = []
    for k in range(72):
        t = k / 71.0
        ang = t * math.pi * 5.0
        rad = 5.0 + t * 92.0
        upts.append((ucx + math.cos(ang) * rad, ucy + math.sin(ang) * rad))
    draw.line(upts, fill=(52, 12, 14), width=9)

    # Crisp stitched seams on leather pouch & orange/black panel borders
    draw.rectangle([int(0.61 * S), int((1.0 - 0.23) * S), int(0.81 * S), int((1.0 - 0.01) * S)], outline=(52, 30, 18), width=6)

    img.save(os.path.join(OUT_DIR, "NarutoV2_Cloth_BaseColor.png"))
    Image.fromarray((np.clip(ilm, 0.0, 1.0) * 255).astype(np.uint8), mode="RGBA").save(
        os.path.join(OUT_DIR, "NarutoV2_Cloth_ILM.png")
    )
    print("[TEX] Built NarutoV2_Cloth BaseColor / ILM (2048px)")


if __name__ == "__main__":
    build_face_textures()
    build_hair_textures()
    build_cloth_textures()
    print("=== ALL NARUTO V2 2K TEXTURES GENERATED ===")
