"""
Assemble Crisp Side-by-Side BEFORE (Previous Vertical Slice) vs AFTER (Blender + URP HD Upgrade)
Comparison Images for Visual Verification.
"""
import os
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
BEFORE_DIR = os.path.join(ROOT, "Docs", "VerticalSlice_Evidence")
AFTER_DIR = os.path.join(ROOT, "Docs", "HD_Upgrade_Evidence")
os.makedirs(AFTER_DIR, exist_ok=True)

PAIRS = [
    ("after_01_closeup_face_1080p.png", "compare_hd_01_face.png", "NARUTO V2 CLOSE-UP: BEFORE vs HD UPGRADE"),
    ("after_04_konoha_main_street_1080p.png", "compare_hd_02_street.png", "KONOHA STREET & COBBLESTONES: BEFORE vs HD UPGRADE"),
    ("after_05_konoha_panorama_hokage_1080p.png", "compare_hd_03_hokage.png", "7-HOKAGE MONUMENT (CLEAN SKY + SANDSTONE): BEFORE vs HD UPGRADE"),
    ("after_06_ichiraku_ramen_1080p.png", "compare_hd_04_ichiraku.png", "ICHIRAKU RAMEN (UNBLOCKED NOREN + STOOLS/BOWLS): BEFORE vs HD UPGRADE"),
    ("after_07_combat_rasengan_1080p.png", "compare_hd_05_combat.png", "HOKAGE PLAZA COMBAT & SHADOWS: BEFORE vs HD UPGRADE"),
]


def make_compare(before_path, after_path, out_path, title):
    if not os.path.exists(before_path) or not os.path.exists(after_path):
        print(f"[SKIP] Missing pair for {out_path}")
        return
    b = Image.open(before_path).convert("RGB").resize((960, 540), Image.Resampling.LANCZOS)
    a = Image.open(after_path).convert("RGB").resize((960, 540), Image.Resampling.LANCZOS)
    canvas = Image.new("RGB", (1920, 584), (16, 20, 28))
    canvas.paste(b, (0, 44))
    canvas.paste(a, (960, 44))
    draw = ImageDraw.Draw(canvas)
    draw.line([(960, 44), (960, 584)], fill=(245, 158, 11), width=4)
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/segoeuib.ttf", 22)
        badge_f = ImageFont.truetype("C:/Windows/Fonts/segoeuib.ttf", 18)
    except Exception:
        font = ImageFont.load_default()
        badge_f = font
    draw.text((24, 10), title, fill=(253, 230, 138), font=font)
    draw.rectangle([16, 56, 200, 88], fill=(20, 24, 34))
    draw.text((28, 61), "BEFORE (Old VS)", fill=(220, 224, 235), font=badge_f)
    draw.rectangle([976, 56, 1270, 88], fill=(234, 88, 12))
    draw.text((988, 61), "AFTER (Blender + URP HD)", fill=(15, 18, 25), font=badge_f)
    canvas.save(out_path)
    print(f"[COMPARE] Saved {out_path}")


def main():
    for src_name, out_name, title in PAIRS:
        make_compare(
            os.path.join(BEFORE_DIR, src_name),
            os.path.join(AFTER_DIR, src_name),
            os.path.join(AFTER_DIR, out_name),
            title,
        )


if __name__ == "__main__":
    main()
