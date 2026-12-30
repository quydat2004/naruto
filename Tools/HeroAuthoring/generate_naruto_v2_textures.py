"""
Naruto V5 Ultra-Crisp 2K Anime Character Texture & Normal Suite (2048x2048).
Generates production-grade anime cel textures for BOTH:
  1. Hero Naruto Shippuden V2/V5 (`NarutoV2_Face/Hair/Cloth` BaseColor, ILM, SDF, Normal)
  2. Distinct Rival Sound Jonin Captain (`RivalJonin_Face/Hair/Cloth` BaseColor — NO whiskers,
     scarred fierce crimson-gold eyes, Sound Village musical-note forehead plate, dark charcoal-violet Jonin vest!)

Visual Realism Fixes over V4:
  - Face BaseColor: Larger layered sapphire-to-aqua anime iris with upper-lid shadow + twin star catchlights;
    clean subtle eyelid crease hugging close to upper lash (REMOVES floating fake double-eyebrow line!);
    sculpted warm anime nose-shadow wedge + nostril dot so nose NEVER vanishes in front lighting;
    defined confident shonen mouth contour + lower-lip cushion shadow; inner ear concha shading;
    warm honey-blonde eyebrows; crisp tapered fox whiskers.
  - Face SDF (512px): True Genshin/Storm-4 sculptural shadow threshold map spanning [0.10..0.92]
    across nose bridge, cheek planes & brow ridge so 3/4 lighting creates crisp anime face depth!
  - Hair BaseColor/ILM/Normal: Silky golden-sunburst strands (warm amber roots -> Naruto gold -> sunlit tips)
    with crisp angel-ring sheen band and smooth strand normals (ZERO muddy noise!).
  - Cloth BaseColor/ILM/Normal: Matte cotton twill charcoal-navy & vivid Shippuden orange with LOW specular
    mask (ELIMINATES plastic grey chest smudge!), iconic orange shoulder/collar accent tile,
    sleek dark-gunmetal brushed zipper (ELIMINATES zebra caterpillar aliasing!),
    PROPORTIONAL horizontal brushed-steel Konoha headband plate (ELIMINATES vertical zebra stripes!)
    with centered bold Konoha leaf spiral & perfectly circular domed rivets,
    clean subtle diagonal thigh-bandage wraps, stitched leather pouch, & embroidered crimson Uzumaki swirl!
"""

import math
import os
import shutil
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

PROJ_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(PROJ_ROOT, "Assets", "Game", "VerticalSlice", "NarutoV2", "Textures")
THREE_TEX_DIR = os.path.join(PROJ_ROOT, "Tools", "ThreeLookDev", "assets", "textures")
os.makedirs(OUT_DIR, exist_ok=True)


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


def height_to_normal_map(height, strength=2.6):
    """Convert float32 [0..1] heightfield into crisp OpenGL (+Y) Tangent-Space Normal RGB."""
    tl = np.roll(np.roll(height, 1, axis=0), 1, axis=1)
    tc = np.roll(height, 1, axis=0)
    tr = np.roll(np.roll(height, 1, axis=0), -1, axis=1)
    ml = np.roll(height, 1, axis=1)
    mr = np.roll(height, -1, axis=1)
    bl = np.roll(np.roll(height, -1, axis=0), 1, axis=1)
    bc = np.roll(height, -1, axis=0)
    br = np.roll(np.roll(height, -1, axis=0), -1, axis=1)
    gx = (3.0 * tr + 10.0 * mr + 3.0 * br - 3.0 * tl - 10.0 * ml - 3.0 * bl) / 32.0 * strength
    gy = (3.0 * bl + 10.0 * bc + 3.0 * br - 3.0 * tl - 10.0 * tc - 3.0 * tr) / 32.0 * strength
    nx, ny, nz = -gx, gy, np.ones_like(gx)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    return np.stack([(nx * inv) * 0.5 + 0.5, (ny * inv) * 0.5 + 0.5, (nz * inv) * 0.5 + 0.5], axis=-1)


def _paint_anime_iris(u, v, style="naruto"):
    """Generates a razor-sharp Storm Connections / Genshin layered anime iris."""
    iu = (u - 0.45) / 0.160
    iv = (v - 0.14) / 0.130
    ir = np.sqrt(iu * iu + iv * iv)
    iang = np.arctan2(iv, iu)

    # +iv is UP in UV space!
    upper_lid_shadow = smoothstep(0.05, 0.72, iv)
    lower_glow = smoothstep(0.10, -0.78, iv) * smoothstep(0.90, 0.28, ir)
    fibers = 0.5 + 0.5 * np.sin(iang * 28.0 + np.sin(iang * 7.0) * 1.1)
    fibers2 = 0.5 + 0.5 * np.cos(iang * 52.0 - ir * 6.5)

    if style == "rival":
        c_deep   = np.array([0.34, 0.05, 0.06], dtype=np.float32)
        c_mid    = np.array([0.78, 0.18, 0.10], dtype=np.float32)
        c_bright = np.array([1.00, 0.62, 0.18], dtype=np.float32)
        c_ring   = np.array([0.14, 0.02, 0.03], dtype=np.float32)
        c_halo   = np.array([0.38, 0.16, 0.04], dtype=np.float32)
    else:
        c_deep   = np.array([0.02, 0.11, 0.42], dtype=np.float32)
        c_mid    = np.array([0.07, 0.44, 0.94], dtype=np.float32)
        c_bright = np.array([0.48, 0.96, 1.00], dtype=np.float32)
        c_ring   = np.array([0.015, 0.05, 0.20], dtype=np.float32)
        c_halo   = np.array([0.24, 0.56, 0.68], dtype=np.float32)

    iris_col = c_mid * (1.0 - upper_lid_shadow[..., None] * 0.76) + c_deep * (upper_lid_shadow[..., None] * 0.76)
    iris_col = iris_col + (c_bright - iris_col) * (lower_glow[..., None] * (0.84 + 0.22 * fibers[..., None]))
    iris_col = iris_col * (0.86 + 0.22 * fibers2[..., None])

    # Crisp dark outer limbal ring
    limbal = smoothstep(0.70, 0.89, ir)[..., None]
    iris_col = iris_col * (1.0 - limbal * 0.92) + c_ring * (limbal * 0.92)

    # Subtle glowing inner ring around pupil
    pupil_ring = np.exp(-((ir - 0.37) / 0.058) ** 2) * smoothstep(0.38, -0.55, iv)
    iris_col = np.clip(iris_col + pupil_ring[..., None] * c_halo, 0.0, 1.0)

    # Crisp dark pupil
    pupil = smoothstep(0.34, 0.25, ir)[..., None]
    iris_col = iris_col * (1.0 - pupil) + np.array([0.02, 0.04, 0.12], dtype=np.float32) * pupil

    # Upper eyelid cast shadow darkening top 30% of iris (crucial for realistic Genshin anime depth!)
    lid_cast = smoothstep(0.24, 0.76, iv)[..., None] * 0.48
    iris_col *= (1.0 - lid_cast)

    # Razor-sharp anime specular catchlights (larger glossy top-left oval + bright lower-right sparkle + accent glint!)
    hi1 = np.exp(-(((iu + 0.32) / 0.23) ** 2 + ((iv - 0.28) / 0.18) ** 2) * 1.45)
    hi2 = np.exp(-(((iu - 0.30) / 0.115) ** 2 + ((iv + 0.30) / 0.115) ** 2) * 1.75)
    hi3 = np.exp(-(((iu - 0.20) / 0.068) ** 2 + ((iv - 0.38) / 0.068) ** 2) * 1.85)
    spec = np.clip(smoothstep(0.20, 0.58, hi1) * 1.15 + smoothstep(0.22, 0.62, hi2) * 0.96 + smoothstep(0.26, 0.68, hi3) * 0.74, 0.0, 1.0)[..., None]
    iris_col = iris_col * (1.0 - spec) + np.array([1.0, 1.0, 1.0], dtype=np.float32) * spec
    return np.clip(iris_col, 0.0, 1.0)


def build_face_textures(style="naruto"):
    S = 2048
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    u = xx / S
    v = 1.0 - (yy / S)

    if style == "rival":
        skin_mid = np.array([0.925, 0.775, 0.680], dtype=np.float32)
        skin_shd = np.array([0.825, 0.635, 0.545], dtype=np.float32)
    else:
        # Warm sunlit anime-realistic peach skin with natural subsurface warmth (eliminates dull grey cast!)
        skin_mid = np.array([0.996, 0.852, 0.742], dtype=np.float32)
        skin_shd = np.array([0.942, 0.738, 0.625], dtype=np.float32)

    grad_v = smoothstep(0.28, 0.88, v)[..., None]
    rgb = skin_shd * (1.0 - grad_v) + skin_mid * grad_v

    # Warm sunlit forehead-to-cheek luminosity gradient + gentle temple transition (ZERO grey temple band!)
    face_center_glow = np.exp(-((u - 0.5) / 0.24) ** 2) * smoothstep(0.46, 0.74, v)
    rgb = np.clip(rgb + face_center_glow[..., None] * np.array([0.018, 0.014, 0.008], dtype=np.float32), 0.0, 1.0)

    # Sculpted neck-under-chin cast shadow AO + subtle clavicle warmth
    neck_ao = smoothstep(0.465, 0.335, v) * smoothstep(0.18, 0.44, 1.0 - np.abs(u - 0.5) * 2.0)
    rgb = rgb * (1.0 - 0.13 * neck_ao[..., None]) + np.array([0.82, 0.56, 0.47], dtype=np.float32) * (0.07 * neck_ao[..., None])

    # Soft lifelike cheekbone & nose-bridge subsurface blush (warm coral-rose!)
    blush_str = 0.21 if style == "naruto" else 0.06
    cheek_l = np.exp(-((u - 0.394) / 0.052) ** 2 - ((v - 0.564) / 0.028) ** 2)
    cheek_r = np.exp(-((u - 0.606) / 0.052) ** 2 - ((v - 0.564) / 0.028) ** 2)
    nose_blush = np.exp(-((u - 0.500) / 0.026) ** 2 - ((v - 0.588) / 0.016) ** 2) * 0.38
    blush = np.clip(cheek_l + cheek_r + nose_blush, 0.0, 1.0)[..., None]
    rgb = rgb * (1.0 - blush * blush_str) + np.array([0.96, 0.56, 0.48], dtype=np.float32) * (blush * blush_str)

    # CRUCIAL ANIME REALISM: Crisp sculpted nose-bridge side shadow wedge + delicate nose-tip highlight!
    # Head mesh maps z in [1.338..1.614] -> v in [0.285..0.992]
    # Nose tip z_local = 1.456 -> (1.456-1.338)/0.276 = 0.428 -> v = 0.285 + 0.428*0.707 = 0.587!
    # Eye center z_local = 1.482 -> (1.482-1.338)/0.276 = 0.522 -> v = 0.285 + 0.522*0.707 = 0.654!
    # Mouth z_local = 1.430 -> (1.430-1.338)/0.276 = 0.333 -> v = 0.285 + 0.333*0.707 = 0.521!
    # Soft, dimensional anime nose shading (delicate sunlit anime bridge + soft under-tip — ZERO dark smudge!)
    nose_side = np.exp(-((u - 0.506) / 0.0075) ** 2 - ((v - 0.598) / 0.024) ** 2)[..., None]
    nose_under = np.exp(-((u - 0.500) / 0.009) ** 2 - ((v - 0.577) / 0.006) ** 2)[..., None]
    rgb = rgb * (1.0 - (nose_side * 0.11 + nose_under * 0.12)) + np.array([0.88, 0.62, 0.52], dtype=np.float32) * (nose_side * 0.09 + nose_under * 0.08)
    nose_hi = np.exp(-((u - 0.496) / 0.0045) ** 2 - ((v - 0.594) / 0.014) ** 2)[..., None]
    rgb = np.clip(rgb + nose_hi * 0.07, 0.0, 1.0)

    # Soft orbital eye-socket depth shading right around the eyes (NO detached high line!)
    orb_l = np.exp(-((u - 0.432) / 0.038) ** 2 - ((v - 0.660) / 0.018) ** 2)
    orb_r = np.exp(-((u - 0.568) / 0.038) ** 2 - ((v - 0.660) / 0.018) ** 2)
    orb = np.clip(orb_l + orb_r, 0.0, 1.0)[..., None]
    rgb = rgb * (1.0 - orb * 0.10) + np.array([0.85, 0.60, 0.52], dtype=np.float32) * (orb * 0.08)

    # Lower & upper lip soft natural volume + subtle lip-gloss specular + under-lip shadow dot
    lip_upper = np.exp(-((u - 0.500) / 0.022) ** 2 - ((v - 0.528) / 0.0045) ** 2)[..., None]
    lip_lower = np.exp(-((u - 0.500) / 0.024) ** 2 - ((v - 0.515) / 0.0085) ** 2)[..., None]
    rgb = rgb * (1.0 - lip_upper * 0.15) + np.array([0.90, 0.54, 0.50], dtype=np.float32) * (lip_upper * 0.15)
    rgb = rgb * (1.0 - lip_lower * 0.28) + np.array([0.94, 0.56, 0.52], dtype=np.float32) * (lip_lower * 0.28)
    lip_hi = np.exp(-((u - 0.500) / 0.011) ** 2 - ((v - 0.516) / 0.0038) ** 2)[..., None]
    rgb = np.clip(rgb + lip_hi * np.array([0.08, 0.06, 0.05], dtype=np.float32), 0.0, 1.0)
    lip_shd = np.exp(-((u - 0.500) / 0.015) ** 2 - ((v - 0.503) / 0.0058) ** 2)[..., None]
    rgb = rgb * (1.0 - lip_shd * 0.17) + np.array([0.80, 0.54, 0.46], dtype=np.float32) * (lip_shd * 0.07)

    # Sculpted inner ear concha & helix depth shading
    ear_l = np.exp(-((u - 0.235) / 0.028) ** 2 - ((v - 0.625) / 0.045) ** 2)
    ear_r = np.exp(-((u - 0.765) / 0.028) ** 2 - ((v - 0.625) / 0.045) ** 2)
    ear = np.clip(ear_l + ear_r, 0.0, 1.0)[..., None]
    rgb = rgb * (1.0 - ear * 0.24) + np.array([0.80, 0.52, 0.44], dtype=np.float32) * (ear * 0.20)

    # === BOTTOM REGION ATLAS (v < 0.28) ===
    # 1. Sclera with crisp upper-eyelid cast shadow (smooth cool lavender-blue top third)
    m_scl = (u < 0.28) & (v < 0.28)
    sv = np.clip(v / 0.28, 0.0, 1.0)
    scl_shd = smoothstep(0.54, 0.94, sv)[..., None]
    scl_col = np.array([0.995, 0.995, 1.00], dtype=np.float32) * (1.0 - scl_shd * 0.30) + \
              np.array([0.62, 0.69, 0.86], dtype=np.float32) * (scl_shd * 0.30)
    rgb = np.where(m_scl[..., None], scl_col, rgb)

    # 2. Layered Anime Iris
    m_iris = (u >= 0.28) & (u < 0.62) & (v < 0.28)
    iris_col = _paint_anime_iris(u, v, style=style)
    rgb = np.where(m_iris[..., None], iris_col, rgb)

    # 3. Lash, Eyebrow, Teeth, Mouth Interior
    m_brow  = (u >= 0.62) & (u < 0.82) & (v >= 0.14) & (v < 0.28)
    m_lash  = (u >= 0.62) & (u < 0.82) & (v < 0.14)
    m_teeth = (u >= 0.82) & (v >= 0.14) & (v < 0.28)
    m_mouth = (u >= 0.82) & (v < 0.14)
    brow_col = np.array([0.22, 0.20, 0.26], dtype=np.float32) if style == "rival" else np.array([0.74, 0.47, 0.09], dtype=np.float32)
    rgb = np.where(m_brow[..., None],  brow_col, rgb)
    rgb = np.where(m_lash[..., None],  np.array([0.055, 0.035, 0.055], dtype=np.float32), rgb)
    rgb = np.where(m_teeth[..., None], np.array([0.99, 0.98, 0.97], dtype=np.float32), rgb)
    rgb = np.where(m_mouth[..., None], np.array([0.74, 0.24, 0.28], dtype=np.float32), rgb)

    img = Image.fromarray((np.clip(rgb, 0.0, 1.0) * 255).astype(np.uint8), mode="RGB")
    draw = ImageDraw.Draw(img)

    def uv_px(ux, vx):
        return (ux * S, (1.0 - vx) * S)

    # Delicate anime nose-tip shading accent (warm soft stroke + subtle nostril dots — clean Genshin/Storm4 style!)
    draw.ellipse([0.4952 * S - 2, (1.0 - 0.580) * S - 2, 0.4952 * S + 2, (1.0 - 0.580) * S + 1], fill=(168, 110, 88))
    draw.ellipse([0.5048 * S - 2, (1.0 - 0.580) * S - 2, 0.5048 * S + 2, (1.0 - 0.580) * S + 1], fill=(168, 110, 88))
    draw.line([uv_px(0.502, 0.590), uv_px(0.504, 0.583)], fill=(176, 118, 96), width=2)

    if style == "naruto":
        # Razor-crisp tapered Naruto cheek whiskers curving smoothly across cheekbone (v ~ 0.55..0.60)
        whisker_col = (78, 44, 34)
        whisker_soft = (146, 94, 74)
        for side in (-1, 1):
            for idx, (y0, y1, dy_mid) in enumerate([(0.592, 0.585, 0.0035), (0.568, 0.562, 0.0020), (0.544, 0.539, 0.0008)]):
                x_in  = 0.5 + side * (0.048 + idx * 0.002)
                x_out = 0.5 + side * (0.112 - idx * 0.006)
                pts = []
                for k in range(21):
                    t = k / 20.0
                    ux = x_in + (x_out - x_in) * t
                    vx = y0 * (1.0 - t) + y1 * t + math.sin(t * math.pi) * dy_mid
                    pts.append(uv_px(ux, vx))
                for k in range(len(pts) - 1):
                    t = (k + 0.5) / (len(pts) - 1)
                    w_px = max(2, int(round(4.4 * math.sin(t * math.pi) + 1.0)))
                    draw.line([pts[k], pts[k + 1]], fill=whisker_soft, width=w_px + 2)
                    draw.line([pts[k], pts[k + 1]], fill=whisker_col, width=w_px)

        # Confident Naruto shonen smirk (crisp tapered ink line at v ~ 0.525, gently upturned heroic smile!)
        m_pts = []
        for k in range(25):
            t = k / 24.0
            ux = 0.462 + t * 0.076
            vx = 0.524 - math.sin(t * math.pi) * 0.0042 + ((t - 0.5) ** 2) * 0.028
            m_pts.append(uv_px(ux, vx))
        for k in range(len(m_pts) - 1):
            t = (k + 0.5) / (len(m_pts) - 1)
            w_px = max(3, int(round(5.6 * (0.38 + 0.62 * math.sin(t * math.pi)))))
            draw.line([m_pts[k], m_pts[k + 1]], fill=(142, 74, 62), width=w_px + 2)
            draw.line([m_pts[k], m_pts[k + 1]], fill=(84, 36, 30), width=w_px)
    else:
        # Rival Sound Jonin: Diagonal battle scar across right cheek/nose + stern combat scowl (NO Naruto whiskers!)
        scar_pts = [uv_px(0.418, 0.688), uv_px(0.445, 0.635), uv_px(0.468, 0.578)]
        draw.line(scar_pts, fill=(142, 72, 66), width=7)
        draw.line(scar_pts, fill=(110, 48, 46), width=3)
        # Stern battle scowl
        m_pts = []
        for k in range(21):
            t = k / 20.0
            ux = 0.468 + t * 0.064
            vx = 0.524 + math.sin(t * math.pi) * 0.004 - ((t - 0.5) ** 2) * 0.012
            m_pts.append(uv_px(ux, vx))
        draw.line(m_pts, fill=(88, 42, 38), width=5)

    # Delicate anime double-eyelid fold tucked RIGHT above upper lash (v ~ 0.688, soft warm umber — NOT a black double-brow!)
    for side in (-1, 1):
        pts = []
        for k in range(15):
            t = k / 14.0
            ux = 0.5 + side * (0.044 + t * 0.056)
            vx = 0.686 + math.sin(t * math.pi) * 0.010 - t * 0.002
            pts.append(uv_px(ux, vx))
        draw.line(pts, fill=(162, 108, 90), width=3)

    img = img.filter(ImageFilter.GaussianBlur(radius=0.28))
    prefix = "NarutoV2" if style == "naruto" else "RivalJonin"
    img.save(os.path.join(OUT_DIR, f"{prefix}_Face_BaseColor.png"))

    if style == "naruto":
        ilm = np.zeros((S, S, 4), dtype=np.float32)
        ilm[..., 0] = 0.0   # Matte skin (zero metal)
        ilm[..., 1] = 0.94  # Soft AO
        ilm[..., 2] = 0.06  # Minimal skin specular (zero oily plastic face!)
        ilm[..., 3] = 0.42  # Crisp jawline outline
        ilm[..., 1] = np.where(m_iris | m_scl, 1.0, ilm[..., 1])
        ilm[..., 2] = np.where(m_iris, 0.92, ilm[..., 2])
        ilm[..., 3] = np.where(m_iris | m_scl | m_lash | m_brow, 0.0, ilm[..., 3])
        Image.fromarray((np.clip(ilm, 0.0, 1.0) * 255).astype(np.uint8), mode="RGBA").save(
            os.path.join(OUT_DIR, "NarutoV2_Face_ILM.png")
        )

        # True Genshin / Storm Connections Sculpted Face SDF Map (spans 0.12..0.92 for crisp 3/4 anime cheek & nose shading!)
        F = 512
        fy, fx = np.mgrid[0:F, 0:F].astype(np.float32)
        fu = fx / F
        fv = 1.0 - (fy / F)
        # Signed horizontal distance from face centerline: 0 at nose -> 1 at outer temple/ear
        # Face front occupies roughly fu in [0.25 .. 0.75] (since head U spans full 360 deg!)
        face_x = np.clip(np.abs(fu - 0.5) / 0.24, 0.0, 1.0)
        # Sculpted SDF threshold: stays bright across nose & front cheek, smoothly transitions across side cheek & temple!
        nose_ridge = 0.16 * np.exp(-((fv - 0.59) / 0.085) ** 2) * np.exp(-(face_x / 0.22) ** 2)
        cheek_plane = 0.10 * np.exp(-((fv - 0.55) / 0.12) ** 2) * np.exp(-((face_x - 0.45) / 0.28) ** 2)
        forehead_flat = 0.06 * smoothstep(0.68, 0.85, fv)
        jaw_taper = 0.12 * smoothstep(0.52, 0.36, fv) * face_x
        sdf = np.clip(0.14 + face_x * 0.72 - nose_ridge - cheek_plane + forehead_flat + jaw_taper, 0.08, 0.94)
        # Keep eye area clean and open under 3/4 lighting
        eye_open = np.exp(-((face_x - 0.32) / 0.20) ** 2 - ((fv - 0.65) / 0.065) ** 2)
        sdf = np.clip(sdf - eye_open * 0.14, 0.06, 0.94)
        Image.fromarray((sdf * 255).astype(np.uint8), mode="L").save(
            os.path.join(OUT_DIR, "NarutoV2_Face_SDF.png")
        )
    print(f"[TEX] Built HD V5 {prefix}_Face textures (2048px)")


def build_hair_textures(style="naruto"):
    S = 2048
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    u = xx / S
    v = 1.0 - (yy / S)  # 0 = root (bottom of UV), 1 = tip (top of UV) — matches build_naruto_v2_hero UV!

    strand = (
        0.50
        + 0.22 * np.sin(u * math.tau * 20.0 + np.sin(v * 5.0) * 0.45)
        + 0.14 * np.sin(u * math.tau * 46.0 - v * 2.2)
        + 0.08 * np.cos(u * math.tau * 84.0 + v * 2.8)
    )
    strand = np.clip(strand, 0.0, 1.0)
    fine = 0.5 + 0.5 * np.sin(u * math.tau * 120.0)

    if style == "rival":
        c_root = np.array([0.09, 0.10, 0.16], dtype=np.float32)
        c_mid  = np.array([0.16, 0.18, 0.28], dtype=np.float32)
        c_tip  = np.array([0.26, 0.30, 0.44], dtype=np.float32)
        sheen_col = np.array([0.14, 0.18, 0.28], dtype=np.float32)
    else:
        # Authentic Shippuden sunlit golden blonde (rich honey-amber roots -> vibrant Naruto gold -> luminous champagne tips!)
        c_root = np.array([0.77, 0.50, 0.10], dtype=np.float32)
        c_mid  = np.array([1.00, 0.80, 0.19], dtype=np.float32)
        c_tip  = np.array([1.00, 0.95, 0.58], dtype=np.float32)
        sheen_col = np.array([0.19, 0.16, 0.07], dtype=np.float32)

    t1 = smoothstep(0.0, 0.44, v)[..., None]
    t2 = smoothstep(0.44, 1.0, v)[..., None]
    col = c_root * (1.0 - t1) + c_mid * t1
    col = col * (1.0 - t2) + c_tip * t2

    # Painterly anime strand striations + crisp dual-band Genshin angel-ring silk luster!
    angel1 = np.exp(-((v - 0.58 + 0.038 * np.sin(u * math.tau * 4.0)) / 0.068) ** 2)[..., None] * (0.58 + 0.42 * strand[..., None])
    angel2 = np.exp(-((v - 0.72 + 0.028 * np.cos(u * math.tau * 5.0)) / 0.042) ** 2)[..., None] * (0.50 + 0.50 * fine[..., None]) * 0.45
    angel = np.clip(angel1 + angel2, 0.0, 1.0)
    col = np.clip(col * (0.84 + 0.23 * strand[..., None]) + angel * sheen_col, 0.0, 1.0)

    prefix = "NarutoV2" if style == "naruto" else "RivalJonin"
    Image.fromarray((col * 255).astype(np.uint8), mode="RGB").save(
        os.path.join(OUT_DIR, f"{prefix}_Hair_BaseColor.png")
    )

    if style == "naruto":
        ilm = np.zeros((S, S, 4), dtype=np.float32)
        ilm[..., 0] = 0.0
        ilm[..., 1] = 0.62 + 0.38 * smoothstep(0.0, 0.38, v)
        ilm[..., 2] = np.clip(0.28 + 0.68 * angel[..., 0], 0.0, 1.0)
        ilm[..., 3] = 0.56
        Image.fromarray((ilm * 255).astype(np.uint8), mode="RGBA").save(
            os.path.join(OUT_DIR, "NarutoV2_Hair_ILM.png")
        )

        hair_h = np.clip(0.55 * strand + 0.25 * fine + 0.20 * v, 0.0, 1.0)
        hair_n = height_to_normal_map(hair_h, strength=1.5)
        Image.fromarray((np.clip(hair_n, 0.0, 1.0) * 255).astype(np.uint8), mode="RGB").save(
            os.path.join(OUT_DIR, "NarutoV2_Hair_Normal.png")
        )
    print(f"[TEX] Built HD V5 {prefix}_Hair textures (2048px)")


def build_cloth_textures(style="naruto"):
    """
    Upgraded 2K (2048x2048) Shippuden Outfit & Rival Sound Jonin Atlas:
      UV Layout (100% matched to build_naruto_v2_hero.py):
        - [0.00..0.50, 0.50..1.00]: Jacket Upper Charcoal-Navy (Naruto) / Dark Slate Jonin Vest (Rival)
        - [0.50..0.84, 0.50..1.00]: Vivid Shippuden Orange (Naruto) / Deep Plum-Crimson Trim & Trousers (Rival)
        - [0.84..1.00, 0.50..1.00]: Layered White Shinobi Bandages (thigh & ankle wraps)
        - [0.00..0.34, 0.00..0.50]: Warm Anime Skin (hands, wrist, neck V, sculpted open-toe feet!)
        - [0.34..0.60, 0.24..0.50]: Dark Shinobi Fishnet Mesh Shirt
        - [0.34..0.60, 0.00..0.24]: Deep Navy Headband Cloth & Shinobi Sandal Uppers
        - [0.60..0.82, 0.24..0.50]: Brushed Silver Steel Forehead Plate (Konoha Leaf / Sound Note + 6 ROUND Rivets!)
        - [0.60..0.82, 0.00..0.24]: Stitched Saddle-Brown Leather Pouches & Belt
        - [0.82..1.00, 0.24..0.50]: Embroidered Crimson Uzumaki Clan Swirl (Naruto) / Sound Crest (Rival)
        - [0.82..1.00, 0.12..0.24]: Sleek Dark-Gunmetal Brushed Zipper Track (ZERO zebra aliasing!)
        - [0.82..1.00, 0.00..0.12]: Contoured Rubber Sandal Outsole
    """
    S = 2048
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    u = xx / S
    v = 1.0 - (yy / S)

    twill = 0.5 + 0.5 * np.sin((xx + yy * 1.1) * 0.72) * np.cos((xx - yy * 0.9) * 0.45)
    brush = make_value_noise(S, S, 24, 24, seed=303)
    micro = make_value_noise(S, S, 128, 128, seed=404)
    grain = 0.96 + 0.032 * brush + 0.018 * micro + 0.012 * twill

    rgb = np.zeros((S, S, 3), dtype=np.float32)
    ilm = np.zeros((S, S, 4), dtype=np.float32)
    height = np.full((S, S), 0.5, dtype=np.float32)

    # IMPORTANT: Matte cloth specular = 0.05..0.10 so AnimeCel NEVER draws a glossy grey plastic smudge on the chest!
    ilm[..., 0] = 0.0
    ilm[..., 1] = 0.90
    ilm[..., 2] = 0.06
    ilm[..., 3] = 0.72

    # 1. Jacket Upper Charcoal-Navy (u: 0..0.50, v: 0.50..1.00)
    m_blk = (u < 0.50) & (v >= 0.50)
    lv = (v - 0.50) / 0.50
    if style == "rival":
        c_b0 = np.array([0.13, 0.14, 0.19], dtype=np.float32)
        c_b1 = np.array([0.22, 0.24, 0.32], dtype=np.float32)
    else:
        c_b0 = np.array([0.112, 0.128, 0.190], dtype=np.float32)
        c_b1 = np.array([0.192, 0.214, 0.292], dtype=np.float32)
    blk_grad = c_b0 * (1.0 - lv[..., None] * 0.55) + c_b1 * (lv[..., None] * 0.55)
    fold_b = 0.95 + 0.06 * np.sin(u * 22.0 + v * 12.0 + brush * 2.2)
    blk_col = np.clip(blk_grad * grain[..., None] * fold_b[..., None], 0.0, 1.0)
    rgb = np.where(m_blk[..., None], blk_col, rgb)
    ilm[..., 1] = np.where(m_blk, np.clip(0.84 + 0.12 * fold_b, 0.65, 1.0), ilm[..., 1])
    ilm[..., 2] = np.where(m_blk, 0.05, ilm[..., 2])
    height = np.where(m_blk, 0.48 + 0.14 * (fold_b - 0.95) + 0.05 * twill, height)

    # 2. Shippuden Vivid Orange (Naruto) / Deep Plum-Indigo Combat Cloth (Rival) (u: 0.50..0.84, v: 0.50..1.00)
    m_org = (u >= 0.50) & (u < 0.84) & (v >= 0.50)
    if style == "rival":
        org_shd = np.array([0.24, 0.16, 0.30], dtype=np.float32)
        org_lit = np.array([0.36, 0.24, 0.44], dtype=np.float32)
    else:
        org_shd = np.array([0.84, 0.29, 0.04], dtype=np.float32)
        org_lit = np.array([1.00, 0.46, 0.075], dtype=np.float32)
    org_grad = org_shd * (1.0 - lv[..., None] * 0.65) + org_lit * (lv[..., None] * 0.65)
    fold_o = 0.95 + 0.06 * np.sin(u * 24.0 - v * 14.0 + brush * 2.2)
    org_col = np.clip(org_grad * grain[..., None] * fold_o[..., None], 0.0, 1.0)
    rgb = np.where(m_org[..., None], org_col, rgb)
    ilm[..., 1] = np.where(m_org, np.clip(0.85 + 0.12 * fold_o, 0.66, 1.0), ilm[..., 1])
    ilm[..., 2] = np.where(m_org, 0.05, ilm[..., 2])
    height = np.where(m_org, 0.48 + 0.14 * (fold_o - 0.95) + 0.05 * twill, height)

    # 3. Layered White Shinobi Cloth Bandages (u: 0.84..1.00, v: 0.50..1.00)
    m_bnd = (u >= 0.84) & (v >= 0.50)
    band_phase = np.mod((v * 18.0 + u * 3.0), 1.0)
    crease = smoothstep(0.0, 0.14, band_phase) * smoothstep(1.0, 0.86, band_phase)
    bnd_col = (np.array([0.66, 0.68, 0.74], dtype=np.float32) * (1.0 - crease[..., None]) +
               np.array([0.96, 0.95, 0.92], dtype=np.float32) * crease[..., None]) * grain[..., None]
    rgb = np.where(m_bnd[..., None], np.clip(bnd_col, 0.0, 1.0), rgb)
    ilm[..., 1] = np.where(m_bnd, 0.72 + 0.26 * crease, ilm[..., 1])
    ilm[..., 2] = np.where(m_bnd, 0.04, ilm[..., 2])
    height = np.where(m_bnd, 0.30 + 0.50 * crease + 0.05 * twill, height)

    # 4. Warm Anime Skin (u: 0..0.34, v: 0..0.50)
    m_skn = (u < 0.34) & (v < 0.50)
    sv = v / 0.50
    skn_col = np.array([0.93, 0.74, 0.63], dtype=np.float32) * (1.0 - sv[..., None] * 0.42) + \
              np.array([0.992, 0.838, 0.722], dtype=np.float32) * (sv[..., None] * 0.42)
    rgb = np.where(m_skn[..., None], skn_col, rgb)
    ilm[..., 1] = np.where(m_skn, 0.94, ilm[..., 1])
    ilm[..., 2] = np.where(m_skn, 0.05, ilm[..., 2])
    ilm[..., 3] = np.where(m_skn, 0.38, ilm[..., 3])
    height = np.where(m_skn, 0.50, height)

    # 5. Dark Shinobi Fishnet Mesh Shirt (u: 0.34..0.60, v: 0.24..0.50)
    m_msh = (u >= 0.34) & (u < 0.60) & (v >= 0.24) & (v < 0.50)
    d1 = np.abs(np.sin((u * 40.0 + v * 40.0) * math.pi))
    d2 = np.abs(np.sin((u * 40.0 - v * 40.0) * math.pi))
    net_cord = np.maximum(smoothstep(0.18, 0.06, d1), smoothstep(0.18, 0.06, d2))
    msh_bg = np.array([0.24, 0.25, 0.30], dtype=np.float32)
    msh_fg = np.array([0.07, 0.08, 0.11], dtype=np.float32)
    rgb = np.where(m_msh[..., None], msh_bg * (1.0 - net_cord[..., None]) + msh_fg * net_cord[..., None], rgb)
    ilm[..., 1] = np.where(m_msh, 0.66 + 0.22 * (1.0 - net_cord), ilm[..., 1])
    ilm[..., 2] = np.where(m_msh, 0.08, ilm[..., 2])
    height = np.where(m_msh, 0.30 + 0.48 * net_cord, height)

    # 6. Deep Navy Headband Cloth & Shinobi Sandal Uppers (u: 0.34..0.60, v: 0..0.24)
    m_nav = (u >= 0.34) & (u < 0.60) & (v < 0.24)
    nav_col = (np.array([0.11, 0.15, 0.25], dtype=np.float32) if style == "naruto"
               else np.array([0.12, 0.10, 0.18], dtype=np.float32)) * grain[..., None]
    rgb = np.where(m_nav[..., None], nav_col, rgb)
    ilm[..., 1] = np.where(m_nav, 0.86, ilm[..., 1])
    ilm[..., 2] = np.where(m_nav, 0.08, ilm[..., 2])
    height = np.where(m_nav, 0.48 + 0.08 * twill, height)

    # 7. CLEAN HORIZONTAL BRUSHED-STEEL FOREHEAD PLATE (u: 0.60..0.82, v: 0.24..0.50)
    #    FIXED: horizontal anisotropic sheen (grid_h=240, grid_w=10 -> fine horizontal micro-lines, ZERO vertical zebra blobs!)
    m_stl = (u >= 0.60) & (u < 0.82) & (v >= 0.24) & (v < 0.50)
    su = (u - 0.60) / 0.22
    sv2 = (v - 0.24) / 0.26
    brush_horiz = make_value_noise(S, S, 260, 8, seed=505)
    # Classic anime diagonal specular band across brushed steel plate (matching Portrait_Naruto_HUD.png!)
    diag_hi = np.exp(-(((su - 0.36) * 1.15 + (sv2 - 0.52) * 0.55) / 0.22) ** 2) * 0.24 \
            + np.exp(-(((su - 0.72) * 1.15 + (sv2 - 0.48) * 0.55) / 0.12) ** 2) * 0.14
    bevel = smoothstep(0.0, 0.055, su) * smoothstep(1.0, 0.945, su) * smoothstep(0.0, 0.075, sv2) * smoothstep(1.0, 0.925, sv2)
    stl_base = np.array([0.74, 0.80, 0.87], dtype=np.float32) * (0.94 + 0.08 * brush_horiz[..., None])
    stl_col = np.clip((stl_base + diag_hi[..., None]) * (0.66 + 0.34 * bevel[..., None]), 0.0, 1.0)
    rgb = np.where(m_stl[..., None], stl_col, rgb)
    ilm[..., 0] = np.where(m_stl, 0.94, ilm[..., 0])
    ilm[..., 1] = np.where(m_stl, 0.78 + 0.22 * bevel, ilm[..., 1])
    ilm[..., 2] = np.where(m_stl, 0.95, ilm[..., 2])
    height = np.where(m_stl, 0.42 + 0.32 * bevel + 0.04 * brush_horiz, height)

    # 8. Saddle-Brown Leather Pouches & Belt (u: 0.60..0.82, v: 0..0.24)
    m_lth = (u >= 0.60) & (u < 0.82) & (v < 0.24)
    lth_col = (np.array([0.34, 0.20, 0.12], dtype=np.float32) if style == "naruto"
               else np.array([0.20, 0.17, 0.22], dtype=np.float32)) * (0.88 + 0.18 * brush[..., None])
    rgb = np.where(m_lth[..., None], lth_col, rgb)
    ilm[..., 1] = np.where(m_lth, 0.82, ilm[..., 1])
    ilm[..., 2] = np.where(m_lth, 0.22, ilm[..., 2])
    height = np.where(m_lth, 0.48 + 0.10 * micro, height)

    # 9. Crimson Uzumaki Clan Spiral Patch (u: 0.82..1.00, v: 0.24..0.50)
    m_uzu = (u >= 0.82) & (v >= 0.24) & (v < 0.50)
    uzu_col = np.array([0.84, 0.13, 0.11], dtype=np.float32) if style == "naruto" else np.array([0.48, 0.16, 0.58], dtype=np.float32)
    rgb = np.where(m_uzu[..., None], uzu_col * grain[..., None], rgb)
    ilm[..., 2] = np.where(m_uzu, 0.08, ilm[..., 2])
    height = np.where(m_uzu, 0.54 + 0.06 * twill, height)

    # 10. Sleek Dark-Gunmetal Brushed Zipper Track & Sandal Outsole (u: 0.82..1.00, v: 0..0.24)
    #     V7: Subtle matte charcoal-gunmetal zipper seam (ZERO glowing white metal rod on chest!)
    m_zip = (u >= 0.82) & (v >= 0.12) & (v < 0.24)
    m_sol = (u >= 0.82) & (v < 0.12)
    zu = (u - 0.82) / 0.18
    zip_center = np.exp(-((zu - 0.5) / 0.22) ** 2)
    zip_col = np.array([0.17, 0.19, 0.24], dtype=np.float32) + zip_center[..., None] * np.array([0.24, 0.26, 0.31], dtype=np.float32)
    rgb = np.where(m_zip[..., None], np.clip(zip_col, 0.0, 1.0), rgb)
    rgb = np.where(m_sol[..., None], np.array([0.13, 0.14, 0.17], dtype=np.float32), rgb)
    ilm[..., 0] = np.where(m_zip, 0.52, ilm[..., 0])
    ilm[..., 2] = np.where(m_zip, 0.48, ilm[..., 2])
    height = np.where(m_zip, 0.46 + 0.20 * zip_center, height)

    img = Image.fromarray((np.clip(rgb, 0.0, 1.0) * 255).astype(np.uint8), mode="RGB")
    draw = ImageDraw.Draw(img)
    h_img = Image.fromarray((np.clip(height, 0.0, 1.0) * 255).astype(np.uint8), mode="L")
    h_draw = ImageDraw.Draw(h_img)

    # PROPORTIONAL ENGRAVED HEADBAND EMBLEM + PERFECTLY ROUND RIVETS!
    # Headband plate in 3D is ~11.2cm wide x 3.5cm tall (aspect ratio ~3.20:1).
    # The UV tile is 0.21 wide x 0.24 tall (aspect ratio ~0.875:1), so X is stretched ~3.65x in 3D!
    # Compensate X by 1/3.2 (rx_uv = ry_uv / 3.0) so circles & the Konoha Leaf Spiral render 100% PROPORTIONAL in 3D!
    cx, cy = int(0.71 * S), int((1.0 - 0.37) * S)
    x_comp = 0.36  # Compensates UV-to-3D horizontal stretch!

    if style == "naruto":
        # Bold, crisp, iconic Konoha Leaf Spiral (centered & proportional in 3D!)
        pts = []
        for k in range(96):
            t = k / 95.0
            ang = t * math.pi * 4.3 + 0.35
            rad = 10.0 + t * 112.0
            pts.append((cx + math.cos(ang) * rad * x_comp, cy + math.sin(ang) * rad))
        draw.line(pts, fill=(24, 30, 40), width=11)
        h_draw.line(pts, fill=24, width=13)
        # Leaf tip triangle on right
        leaf_tri = [(cx + 88 * x_comp, cy - 42), (cx + 165 * x_comp, cy + 12), (cx + 56 * x_comp, cy + 78)]
        draw.line(leaf_tri, fill=(24, 30, 40), width=11)
        h_draw.line(leaf_tri, fill=24, width=13)
        # Leaf stem tail on lower-left
        draw.line([(cx - 88 * x_comp, cy + 38), (cx - 155 * x_comp, cy + 88)], fill=(24, 30, 40), width=11)
        h_draw.line([(cx - 88 * x_comp, cy + 38), (cx - 155 * x_comp, cy + 88)], fill=24, width=13)
    else:
        # Otogakure (Sound Village) Eighth-Note Emblem for Rival Sound Jonin!
        draw.ellipse([cx - 55 * x_comp, cy + 16, cx + 18 * x_comp, cy + 92], fill=(24, 26, 36))
        draw.line([(cx + 14 * x_comp, cy + 54), (cx + 14 * x_comp, cy - 92)], fill=(24, 26, 36), width=12)
        draw.line([(cx + 14 * x_comp, cy - 92), (cx + 110 * x_comp, cy - 42), (cx + 95 * x_comp, cy + 6)], fill=(24, 26, 36), width=12)
        # Subtle rogue scratch slash across plate
        draw.line([(cx - 190 * x_comp, cy + 10), (cx + 190 * x_comp, cy - 8)], fill=(18, 20, 28), width=7)

    # 6 Perfectly Circular Domed Brushed Steel Rivets (aspect-compensated so they look 100% round in 3D!)
    riv_rx = max(4, int(round(19 * x_comp)))
    riv_ry = 19
    for rx in (0.628, 0.792):
        for ry in (0.285, 0.370, 0.455):
            px, py = int(rx * S), int((1.0 - ry) * S)
            draw.ellipse([px - riv_rx, py - riv_ry, px + riv_rx, py + riv_ry], fill=(128, 138, 154), outline=(42, 48, 60), width=3)
            draw.ellipse([px - riv_rx // 2, py - riv_ry // 2, px + riv_rx // 3, py + riv_ry // 4], fill=(242, 248, 255))
            h_draw.ellipse([px - riv_rx, py - riv_ry, px + riv_rx, py + riv_ry], fill=240, outline=70, width=2)

    # Raised Embroidered Crimson Uzumaki Clan Swirl (u: 0.82..1.00, v: 0.24..0.50)
    ucx, ucy = int(0.91 * S), int((1.0 - 0.37) * S)
    upts = []
    for k in range(84):
        t = k / 83.0
        ang = t * math.pi * 5.0
        rad = 6.0 + t * 102.0
        upts.append((ucx + math.cos(ang) * rad, ucy + math.sin(ang) * rad))
    draw.line(upts, fill=(44, 10, 12) if style == "naruto" else (210, 180, 235), width=11)
    h_draw.line(upts, fill=215, width=12)

    # Leather Pouch Stitched Flap Border & Brass Clasp
    p_x0, p_y0, p_x1, p_y1 = int(0.61 * S), int((1.0 - 0.23) * S), int(0.81 * S), int((1.0 - 0.01) * S)
    draw.rectangle([p_x0, p_y0, p_x1, p_y1], outline=(42, 22, 14), width=7)
    h_draw.rectangle([p_x0, p_y0, p_x1, p_y1], outline=40, width=8)
    flap_y = int((1.0 - 0.14) * S)
    draw.line([(p_x0 + 8, flap_y), (p_x1 - 8, flap_y)], fill=(38, 20, 12), width=8)
    h_draw.line([(p_x0 + 8, flap_y), (p_x1 - 8, flap_y)], fill=30, width=10)
    bcx = int(0.71 * S)
    draw.rectangle([bcx - 24, flap_y - 16, bcx + 24, flap_y + 18], fill=(182, 148, 86), outline=(58, 42, 22), width=4)
    h_draw.rectangle([bcx - 24, flap_y - 16, bcx + 24, flap_y + 18], fill=240, outline=60, width=4)

    prefix = "NarutoV2" if style == "naruto" else "RivalJonin"
    img.save(os.path.join(OUT_DIR, f"{prefix}_Cloth_BaseColor.png"))

    if style == "naruto":
        Image.fromarray((np.clip(ilm, 0.0, 1.0) * 255).astype(np.uint8), mode="RGBA").save(
            os.path.join(OUT_DIR, "NarutoV2_Cloth_ILM.png")
        )
        h_arr = np.asarray(h_img.filter(ImageFilter.GaussianBlur(radius=0.8)), dtype=np.float32) / 255.0
        cloth_n = height_to_normal_map(h_arr, strength=2.6)
        Image.fromarray((np.clip(cloth_n, 0.0, 1.0) * 255).astype(np.uint8), mode="RGB").save(
            os.path.join(OUT_DIR, "NarutoV2_Cloth_Normal.png")
        )
    print(f"[TEX] Built HD V5 {prefix}_Cloth textures (2048px)")


def mirror_to_threejs():
    if os.path.isdir(THREE_TEX_DIR):
        for fn in (
            "NarutoV2_Face_BaseColor.png",
            "NarutoV2_Hair_BaseColor.png",
            "NarutoV2_Hair_Normal.png",
            "NarutoV2_Cloth_BaseColor.png",
            "NarutoV2_Cloth_Normal.png",
            "NarutoV2_Cloth_ILM.png",
        ):
            src = os.path.join(OUT_DIR, fn)
            if os.path.isfile(src):
                shutil.copy2(src, os.path.join(THREE_TEX_DIR, fn))


if __name__ == "__main__":
    build_face_textures("naruto")
    build_hair_textures("naruto")
    build_cloth_textures("naruto")
    build_face_textures("rival")
    build_hair_textures("rival")
    build_cloth_textures("rival")
    mirror_to_threejs()
    print("=== ALL V5 HD NARUTO + RIVAL SOUND JONIN 2K TEXTURES GENERATED ===")
