"""
Konoha HD Anime Texture & PBR Map Upgrade Pipeline
==================================================
Processes all 10 hand-painted Genshin/Ghibli anime Konoha textures under
`Assets/Game/VerticalSlice/Textures/` and outputs:
  1. Seamlessly tileable, razor-sharp 1024x1024 Albedo maps (*_Albedo.png)
  2. Multi-scale Sobel/Scharr Tangent-Space Normal Maps (*_Normal.png, OpenGL +Y)
  3. Cavity/Crevice Ambient Occlusion maps (*_AO.png) — also packed into
     Albedo Alpha channel (RGBA) so Unity Triplanar shader gets ZERO extra
     texture-sample overhead for crisp crevice AO on Intel UHD!
  4. Mirrors all PBR textures to `Tools/ThreeLookDev/assets/textures/` so the
     Three.js WebGL HD LookDev Studio uses the EXACT same razor-sharp maps!
"""

import os
import shutil
import numpy as np
from PIL import Image, ImageFilter

PROJ_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TEX_DIR = os.path.join(PROJ_ROOT, "Assets", "Game", "VerticalSlice", "Textures")
THREE_TEX_DIR = os.path.join(PROJ_ROOT, "Tools", "ThreeLookDev", "assets", "textures")
os.makedirs(THREE_TEX_DIR, exist_ok=True)

# (prefix, normal_strength, detail_boost, sharpen_pct, seamless_band, ao_strength)
TEXTURES = [
    ("VS_Cobblestone",     2.6, 1.35, 135, 0.07, 0.58),
    ("VS_PlasterWall",     0.9, 0.80, 110, 0.08, 0.22),
    ("VS_CedarWood",       2.2, 1.25, 135, 0.07, 0.48),
    ("VS_MeadowGrass",     1.4, 1.10, 125, 0.08, 0.35),
    ("VS_StoneMasonry",    2.8, 1.40, 140, 0.07, 0.62),
    ("VS_HokageSandstone", 1.1, 0.85, 115, 0.08, 0.28),
    ("VS_TreeBark",        2.5, 1.30, 135, 0.07, 0.55),
    ("VS_LinenNoren",      0.8, 0.80, 110, 0.08, 0.18),
    ("VS_RoofTile",        2.8, 1.35, 130, 0.04, 0.60),
    ("VS_CliffRockMoss",   2.7, 1.35, 130, 0.05, 0.55),
]


def make_seamless_border(arr, band=0.07):
    """
    Gentle toroidal cosine cross-fade along outer edges ONLY when needed,
    preserving 100% of crisp interior features without ghosting!
    """
    h, w, _ = arr.shape
    # Check existing edge discontinuity first
    diff_x = np.mean(np.abs(arr[:, 0, :] - arr[:, -1, :]))
    diff_y = np.mean(np.abs(arr[0, :, :] - arr[-1, :, :]))
    if diff_x < 0.035 and diff_y < 0.035:
        return arr

    out = arr.copy()
    bx = max(8, int(w * band))
    by = max(8, int(h * band))

    # Horizontal seam repair via half-shift blend only inside narrow band
    if diff_x >= 0.035:
        rolled_x = np.roll(out, w // 2, axis=1)
        wx = np.zeros(w, dtype=np.float32)
        ramp = 0.5 * (1.0 - np.cos(np.linspace(0.0, np.pi, bx, dtype=np.float32)))
        wx[:bx] = 1.0 - ramp
        wx[-bx:] = ramp
        wx = wx[None, :, None]
        # Feather smoothly so interior stays untouched
        out = out * (1.0 - wx * 0.55) + rolled_x * (wx * 0.55)

    if diff_y >= 0.035:
        rolled_y = np.roll(out, h // 2, axis=0)
        wy = np.zeros(h, dtype=np.float32)
        ramp = 0.5 * (1.0 - np.cos(np.linspace(0.0, np.pi, by, dtype=np.float32)))
        wy[:by] = 1.0 - ramp
        wy[-by:] = ramp
        wy = wy[:, None, None]
        out = out * (1.0 - wy * 0.55) + rolled_y * (wy * 0.55)

    return out


def box_blur_tileable(field, radius):
    """Fast tileable separable blur via periodic roll padding."""
    if radius <= 0:
        return field
    h, w = field.shape
    r = int(radius)
    # Use PIL with toroidal wrap padding so borders stay 100% seamless!
    padded = np.pad(field, ((r * 3, r * 3), (r * 3, r * 3)), mode="wrap")
    im = Image.fromarray(np.clip(padded * 255.0, 0, 255).astype(np.uint8), mode="L")
    im = im.filter(ImageFilter.GaussianBlur(radius=radius))
    res = np.asarray(im, dtype=np.float32) / 255.0
    return res[r * 3 : r * 3 + h, r * 3 : r * 3 + w]


def compute_multiscale_normal_and_ao(rgb, strength=2.2, detail_boost=1.2, ao_strength=0.45):
    """
    Compute crisp OpenGL (+Y) Tangent-Space Normal Map and Crevice Ambient Occlusion
    from hand-painted anime Albedo using multi-scale Scharr gradients (fine + medium + macro).
    """
    # Perceptual luminance acts as strong proxy for stylized hand-painted height/grout/crevices
    lum = (0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]).astype(np.float32)
    # Normalize dynamic range gently
    lo, hi = np.percentile(lum, 2), np.percentile(lum, 98)
    height = np.clip((lum - lo) / max(0.08, hi - lo), 0.0, 1.0)

    def scharr_grad(f):
        # Periodic (toroidal) Scharr operator -> 100% seamless normals!
        tl = np.roll(np.roll(f, 1, axis=0), 1, axis=1)
        tc = np.roll(f, 1, axis=0)
        tr = np.roll(np.roll(f, 1, axis=0), -1, axis=1)
        ml = np.roll(f, 1, axis=1)
        mr = np.roll(f, -1, axis=1)
        bl = np.roll(np.roll(f, -1, axis=0), 1, axis=1)
        bc = np.roll(f, -1, axis=0)
        br = np.roll(np.roll(f, -1, axis=0), -1, axis=1)
        gx = (3.0 * tr + 10.0 * mr + 3.0 * br - 3.0 * tl - 10.0 * ml - 3.0 * bl) / 32.0
        gy = (3.0 * bl + 10.0 * bc + 3.0 * br - 3.0 * tl - 10.0 * tc - 3.0 * tr) / 32.0
        return gx, gy

    h_fine = height
    h_med = box_blur_tileable(height, 2.0)
    h_mac = box_blur_tileable(height, 6.0)

    gx1, gy1 = scharr_grad(h_fine)
    gx2, gy2 = scharr_grad(h_med)
    gx3, gy3 = scharr_grad(h_mac)

    # Combine fine crisp seams + medium bevels + macro relief
    dx = (gx1 * 0.52 * detail_boost + gx2 * 0.34 + gx3 * 0.14) * strength
    dy = (gy1 * 0.52 * detail_boost + gy2 * 0.34 + gy3 * 0.14) * strength

    # OpenGL tangent-space normal: X = -dx, Y = +dy (since image Y grows downward -> +Y is up), Z = 1
    nx = -dx
    ny = dy
    nz = np.ones_like(nx)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    nx *= inv_len
    ny *= inv_len
    nz *= inv_len

    normal_rgb = np.stack([nx * 0.5 + 0.5, ny * 0.5 + 0.5, nz * 0.5 + 0.5], axis=-1)

    # Crevice AO: dark mortar grooves & concave dips compared to local macro average
    cavity = np.clip((height - h_mac) * 2.4 + 0.72, 0.0, 1.0)
    grout = np.clip(height * 1.35, 0.0, 1.0)
    ao = 1.0 - ao_strength * (1.0 - np.minimum(cavity, grout))
    ao = np.clip(ao, 0.32, 1.0)

    return normal_rgb, ao


def process_one(prefix, strength, detail_boost, sharpen_pct, band, ao_strength):
    albedo_path = os.path.join(TEX_DIR, f"{prefix}_Albedo.png")
    if not os.path.exists(albedo_path):
        print(f"[SKIP] Missing {albedo_path}")
        return False

    im = Image.open(albedo_path).convert("RGB")
    if im.size != (1024, 1024):
        im = im.resize((1024, 1024), Image.Resampling.LANCZOS)

    # Crisp edge-preserving sharpen pass
    im = im.filter(ImageFilter.UnsharpMask(radius=1.15, percent=sharpen_pct, threshold=2))
    rgb = np.asarray(im, dtype=np.float32) / 255.0

    # Natural realistic-anime color grading pass per surface (tames harsh neon grass & deepens stone warmth!)
    if prefix == "VS_MeadowGrass":
        # Shift harsh neon turf green toward rich sunlit Ghibli/Konoha warm olive-emerald meadow grass!
        lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
        # Reduce hyper-saturation smoothly (26%) & warm highlights slightly with golden sunlight
        rgb = rgb * 0.74 + lum[..., None] * 0.26
        rgb[..., 0] = np.clip(rgb[..., 0] * 1.12 + 0.025, 0.0, 1.0)
        rgb[..., 1] = np.clip(rgb[..., 1] * 0.90 + 0.015, 0.0, 1.0)
        rgb[..., 2] = np.clip(rgb[..., 2] * 0.78, 0.0, 1.0)
        # Subtle organic macro meadow dappling (sunlit patches + cool shaded clover variation)
        h_px, w_px = rgb.shape[:2]
        yy, xx = np.mgrid[0:h_px, 0:w_px].astype(np.float32)
        dapple = 0.94 + 0.08 * np.sin(xx / w_px * np.pi * 4.0) * np.cos(yy / h_px * np.pi * 4.0) \
                      + 0.04 * np.cos((xx + yy) / w_px * np.pi * 6.0)
        rgb = np.clip(rgb * dapple[..., None], 0.0, 1.0)
    elif prefix == "VS_Cobblestone":
        # Deepen stone mortar contrast slightly & warm sandstone tones for lifelike afternoon glow
        rgb[..., 0] = np.clip(rgb[..., 0] * 1.03, 0.0, 1.0)
        rgb[..., 1] = np.clip(rgb[..., 1] * 1.00, 0.0, 1.0)
        rgb[..., 2] = np.clip(rgb[..., 2] * 0.95, 0.0, 1.0)
    elif prefix == "VS_HokageSandstone":
        # Warm golden carved sandstone so the 7 Hokage faces read with crisp sculptural relief!
        rgb[..., 0] = np.clip(rgb[..., 0] * 1.06 + 0.015, 0.0, 1.0)
        rgb[..., 1] = np.clip(rgb[..., 1] * 1.02 + 0.010, 0.0, 1.0)
        rgb[..., 2] = np.clip(rgb[..., 2] * 0.94, 0.0, 1.0)

    # Ensure 100% seamless borders
    rgb = make_seamless_border(rgb, band=band)

    # Compute matched Normal & Crevice AO
    normal_rgb, ao = compute_multiscale_normal_and_ao(
        rgb, strength=strength, detail_boost=detail_boost, ao_strength=ao_strength
    )

    # Save RGBA Albedo (Alpha = Crevice AO for ZERO-extra-sample AO in Unity Triplanar shader!)
    rgba = np.concatenate([rgb, ao[..., None]], axis=-1)
    albedo_rgba_im = Image.fromarray((np.clip(rgba, 0.0, 1.0) * 255.0).astype(np.uint8), mode="RGBA")
    albedo_rgba_im.save(albedo_path)

    normal_path = os.path.join(TEX_DIR, f"{prefix}_Normal.png")
    normal_im = Image.fromarray((np.clip(normal_rgb, 0.0, 1.0) * 255.0).astype(np.uint8), mode="RGB")
    normal_im.save(normal_path)

    ao_path = os.path.join(TEX_DIR, f"{prefix}_AO.png")
    ao_im = Image.fromarray((np.clip(ao, 0.0, 1.0) * 255.0).astype(np.uint8), mode="L")
    ao_im.save(ao_path)

    # Copy RGB + Normal + AO to Three.js LookDev Studio textures folder
    Image.fromarray((np.clip(rgb, 0.0, 1.0) * 255.0).astype(np.uint8), mode="RGB").save(
        os.path.join(THREE_TEX_DIR, f"{prefix}_Albedo.png")
    )
    shutil.copy2(normal_path, os.path.join(THREE_TEX_DIR, f"{prefix}_Normal.png"))
    shutil.copy2(ao_path, os.path.join(THREE_TEX_DIR, f"{prefix}_AO.png"))

    print(f"[PBR_UPGRADE] {prefix:20s} -> 1024x1024 RGBA(Albedo+AO) + Normal + AO")
    return True


def main():
    ok = 0
    for spec in TEXTURES:
        if process_one(*spec):
            ok += 1
    print(f"=== KONOHA PBR TEXTURE UPGRADE COMPLETE: {ok}/{len(TEXTURES)} sets ===")


if __name__ == "__main__":
    main()
