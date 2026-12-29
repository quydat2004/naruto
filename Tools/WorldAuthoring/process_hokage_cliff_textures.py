"""
Process Hand-Painted Anime Terracotta Konoha Cliff Texture into Seamless Engine PBR Maps
========================================================================================
Input:  Newly generated hand-painted anime stratified terracotta sandstone cliff tile
Output:
  1. Assets/Game/VerticalSlice/Textures/VS_CliffRockMoss_{Albedo,Normal,AO}.png (1024x1024, seamless!)
  2. Assets/Game/VerticalSlice/Textures/VS_HokageSandstone_{Albedo,Normal,AO}.png (1024x1024, seamless carved stone matching exact cliff palette!)
  3. Mirrors all 6 maps to Tools/ThreeLookDev/assets/textures/ for Three.js WebGL2 LookDev parity!
"""

import os
import shutil
import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC_RAW = r"C:\Users\QUY DAT\.gemini\antigravity-cli\brain\42556fc2-e546-4201-ad93-3c36b6adf895\konoha_terracotta_cliff_tile_1798210124921.jpg"
DOCS_DIR = os.path.join(ROOT, "Docs", "Hokage_Upgrade")
UNITY_TEX = os.path.join(ROOT, "Assets", "Game", "VerticalSlice", "Textures")
THREE_TEX = os.path.join(ROOT, "Tools", "ThreeLookDev", "assets", "textures")

os.makedirs(DOCS_DIR, exist_ok=True)
os.makedirs(UNITY_TEX, exist_ok=True)
os.makedirs(THREE_TEX, exist_ok=True)


def make_seamless_diamond(img_arr: np.ndarray, feather: float = 0.24) -> np.ndarray:
    """
    Create a 100% periodic tileable texture using a half-period shifted copy blended
    with a smooth border-only cosine window so the bold central rock slabs remain razor-crisp
    while all 4 outer edges wrap seamlessly with zero visible seams.
    """
    h, w, c = img_arr.shape
    # Equalize global low-frequency lighting gradient first so shifted seam has identical exposure
    pil_blur = Image.fromarray(np.clip(img_arr, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=w // 8))
    blur_arr = np.asarray(pil_blur, dtype=np.float32)
    mean_col = blur_arr.mean(axis=(0, 1), keepdims=True)
    # Gently remove lighting drift across the tile (keep 45% original macro variation, fix 55% drift)
    leveled = np.clip(img_arr + (mean_col - blur_arr) * 0.55, 0, 255)

    shifted = np.roll(np.roll(leveled, h // 2, axis=0), w // 2, axis=1)

    # Smooth 1D edge distance weights (0 near borders -> 1 in center)
    y = np.linspace(0.0, 1.0, h, endpoint=False)
    x = np.linspace(0.0, 1.0, w, endpoint=False)
    dy = np.minimum(y, 1.0 - y)
    dx = np.minimum(x, 1.0 - x)

    wy = np.clip(dy / feather, 0.0, 1.0)
    wx = np.clip(dx / feather, 0.0, 1.0)
    # Smoothstep
    wy = wy * wy * (3.0 - 2.0 * wy)
    wx = wx * wx * (3.0 - 2.0 * wx)

    # Mask is 1 inside center, 0 right on the tile edges (so borders come 100% from shifted interior!)
    mask = (wy[:, None] * wx[None, :])[:, :, None]
    out = leveled * mask + shifted * (1.0 - mask)
    return np.clip(out, 0, 255).astype(np.float32)


def build_normal_and_ao(rgb: np.ndarray, normal_strength: float = 2.6, ao_strength: float = 0.72):
    """Build crisp periodic OpenGL tangent-space Normal map (+Y up) & Crevice AO map."""
    lum = (0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]) / 255.0

    # Multi-scale height blend (fine chisel grain + broad rock strata bevels)
    h_fine = lum
    h_mid = np.asarray(
        Image.fromarray((lum * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=3.5)),
        dtype=np.float32,
    ) / 255.0
    h_broad = np.asarray(
        Image.fromarray((lum * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=12.0)),
        dtype=np.float32,
    ) / 255.0

    height = 0.45 * h_fine + 0.35 * h_mid + 0.20 * h_broad

    # Periodic central differences (Scharr-like 3x3 periodic gradient)
    def grad_periodic(h):
        gx = (
            (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 2.0
            + (np.roll(np.roll(h, -1, axis=1), -1, axis=0) - np.roll(np.roll(h, 1, axis=1), -1, axis=0))
            + (np.roll(np.roll(h, -1, axis=1), 1, axis=0) - np.roll(np.roll(h, 1, axis=1), 1, axis=0))
        ) / 8.0
        gy = (
            (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 2.0
            + (np.roll(np.roll(h, -1, axis=0), -1, axis=1) - np.roll(np.roll(h, 1, axis=0), -1, axis=1))
            + (np.roll(np.roll(h, -1, axis=0), 1, axis=1) - np.roll(np.roll(h, 1, axis=0), 1, axis=1))
        ) / 8.0
        return gx, gy

    gx, gy = grad_periodic(height)
    nx = -gx * normal_strength
    ny = gy * normal_strength  # OpenGL +Y up (since image row index increases downward)
    nz = np.ones_like(nx)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    nx *= inv_len
    ny *= inv_len
    nz *= inv_len

    nrm = np.stack([(nx * 0.5 + 0.5) * 255.0, (ny * 0.5 + 0.5) * 255.0, (nz * 0.5 + 0.5) * 255.0], axis=-1)
    nrm = np.clip(nrm, 0, 255).astype(np.uint8)

    # Cavity/Crevice AO: dark fissures relative to local neighborhood
    local_diff = np.clip((h_broad - lum) * 3.2, 0.0, 1.0)
    dark_fissure = np.clip((0.52 - lum) * 2.2, 0.0, 1.0)
    ao = 1.0 - ao_strength * np.clip(0.55 * local_diff + 0.45 * dark_fissure, 0.0, 1.0)
    ao = np.clip(ao * 255.0, 68.0, 255.0).astype(np.uint8)
    return nrm, ao


def build_carved_sandstone_from_cliff(cliff_rgb: np.ndarray) -> np.ndarray:
    """
    Create a matching warm golden-ochre carved sandstone texture for the 7 Hokage faces:
    uses the EXACT sunlit stone palette & fine painterly mineral grain of the cliff slabs,
    while softening deep slab fracture lines so faces look cleanly hand-chiseled out of
    the same monumental terracotta mountain!
    """
    h, w, _ = cliff_rgb.shape
    lum = (0.299 * cliff_rgb[:, :, 0] + 0.587 * cliff_rgb[:, :, 1] + 0.114 * cliff_rgb[:, :, 2]) / 255.0

    # Sample mean warm sunlit sandstone color from the bright stone facets (top 40% luminance pixels!)
    bright_mask = lum >= np.percentile(lum, 58)
    warm_stone = cliff_rgb[bright_mask].mean(axis=0)  # Exact sunlit sandstone RGB!
    print(f"[HOKAGE_TEX] Extracted exact sunlit cliff sandstone RGB: {warm_stone.round(1)}")

    # Extract fine painterly grain (high-pass) + gentle weathered strata variation
    blur_fine = np.asarray(
        Image.fromarray(cliff_rgb.astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=4.5)),
        dtype=np.float32,
    )
    high_pass = cliff_rgb - blur_fine

    # Gentle horizontal sedimentary stone banding (authentic carved sandstone strata!)
    yy = np.linspace(0, 2 * np.pi, h, endpoint=False)[:, None]
    xx = np.linspace(0, 2 * np.pi, w, endpoint=False)[None, :]
    strata = (
        0.50 * np.sin(yy * 5.0 + 0.35 * np.sin(xx * 2.0))
        + 0.30 * np.sin(yy * 11.0 - 0.25 * np.cos(xx * 3.0))
        + 0.20 * np.sin(yy * 21.0 + 0.18 * np.sin(xx * 5.0))
    )[:, :, None]

    # Subtle weathered stone mottling from low-frequency cliff brightness (clamped gently so no black cracks!)
    soft_cliff = np.asarray(
        Image.fromarray(cliff_rgb.astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=18.0)),
        dtype=np.float32,
    )
    soft_delta = np.clip(soft_cliff - soft_cliff.mean(axis=(0, 1), keepdims=True), -18.0, 18.0)

    # Combine into smooth, rich, hand-painted carved sandstone matching the cliff 100%!
    carved = warm_stone[None, None, :] * 1.01 + soft_delta * 0.55 + high_pass * 0.38 + strata * 6.5
    # Gently suppress any leftover dark crack pixels in high_pass
    carved = np.clip(carved, warm_stone[None, None, :] * 0.72, 248.0)
    return carved.astype(np.float32)


def save_map_triplet(prefix: str, rgb: np.ndarray, nrm: np.ndarray, ao: np.ndarray):
    rgba = np.dstack([np.clip(rgb, 0, 255).astype(np.uint8), ao])
    img_albedo = Image.fromarray(rgba, mode="RGBA")
    img_normal = Image.fromarray(nrm, mode="RGB")
    img_ao = Image.fromarray(ao, mode="L")

    for out_dir in (UNITY_TEX, THREE_TEX):
        img_albedo.save(os.path.join(out_dir, f"{prefix}_Albedo.png"), optimize=True)
        img_normal.save(os.path.join(out_dir, f"{prefix}_Normal.png"), optimize=True)
        img_ao.save(os.path.join(out_dir, f"{prefix}_AO.png"), optimize=True)
    print(f"[HOKAGE_TEX] Saved {prefix}_{{Albedo,Normal,AO}}.png (1024x1024) to Unity + Three.js")


def main():
    raw = Image.open(SRC_RAW).convert("RGB").resize((1024, 1024), Image.Resampling.LANCZOS)
    raw.save(os.path.join(DOCS_DIR, "konoha_terracotta_cliff_raw.png"))
    raw_arr = np.asarray(raw, dtype=np.float32)

    # 1. Seamless monumental stratified terracotta cliff rock
    cliff_seamless = make_seamless_diamond(raw_arr, feather=0.22)
    # Slight warm saturation & value balance for sunlit Konoha golden afternoon
    cliff_nrm, cliff_ao = build_normal_and_ao(cliff_seamless, normal_strength=2.9, ao_strength=0.68)
    save_map_triplet("VS_CliffRockMoss", cliff_seamless, cliff_nrm, cliff_ao)

    # Preview 2x2 tiled verification strip in Docs
    tile_2x2 = np.tile(cliff_seamless.astype(np.uint8), (2, 2, 1))
    Image.fromarray(tile_2x2).resize((1024, 1024), Image.Resampling.LANCZOS).save(
        os.path.join(DOCS_DIR, "verify_cliff_2x2_seamless.png")
    )

    # 2. Unified carved Hokage sandstone matching the exact cliff stone palette
    hokage_stone = build_carved_sandstone_from_cliff(cliff_seamless)
    hokage_stone = make_seamless_diamond(hokage_stone, feather=0.20)
    hokage_nrm, hokage_ao = build_normal_and_ao(hokage_stone, normal_strength=1.55, ao_strength=0.35)
    save_map_triplet("VS_HokageSandstone", hokage_stone, hokage_nrm, hokage_ao)

    print("=== HOKAGE & KONOHA TERRACOTTA SANDSTONE TEXTURES READY ===")


if __name__ == "__main__":
    main()
