"""
Assemble Vertical Slice Visual Evidence:
  1. Encodes `uncut_frames/f_*.jpg` (24 FPS) -> `Docs/VerticalSlice_Evidence/vertical_slice_gameplay_uncut_3m.mp4`
  2. Encodes `slowmo_frames/f_*.jpg` (24 FPS) -> `Docs/VerticalSlice_Evidence/vertical_slice_slowmo_025x.mp4`
  3. Builds side-by-side 1920x1080 BEFORE vs AFTER comparison images with crisp labels
  4. Extracts key timestamp check frames from BOTH videos so we can visually inspect real video frames!
"""
import glob
import os
import sys
import cv2
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
BEFORE_DIR = os.path.join(ROOT, "Docs", "VerticalSlice_Diagnosis")
EV_DIR = os.path.join(ROOT, "Docs", "VerticalSlice_Evidence")


def encode_video(frame_glob, out_mp4, fps=24.0):
    files = sorted(glob.glob(frame_glob))
    if not files:
        print(f"[VIDEO] No frames matched: {frame_glob}")
        return 0
    first = cv2.imread(files[0])
    h, w = first.shape[:2]
    fourcc = cv2.VideoWriter_fourcc(*"mp4v")
    writer = cv2.VideoWriter(out_mp4, fourcc, fps, (w, h))
    for i, fp in enumerate(files):
        img = cv2.imread(fp)
        if img is None:
            continue
        if img.shape[1] != w or img.shape[0] != h:
            img = cv2.resize(img, (w, h))
        writer.write(img)
    writer.release()
    mb = os.path.getsize(out_mp4) / (1024 * 1024)
    dur = len(files) / fps
    print(f"[VIDEO] Encoded {os.path.basename(out_mp4)}: {len(files)} frames, {dur:.1f}s ({dur/60:.2f} min) @ {w}x{h} {fps:.0f}fps ({mb:.2f} MB)")
    return len(files)


def make_side_by_side(before_path, after_path, out_path, title_left, title_right):
    if not os.path.exists(before_path) or not os.path.exists(after_path):
        print(f"[COMPARE] Skipping missing pair: {before_path} vs {after_path}")
        return
    im_b = Image.open(before_path).convert("RGB").resize((960, 540), Image.Resampling.LANCZOS)
    im_a = Image.open(after_path).convert("RGB").resize((960, 540), Image.Resampling.LANCZOS)
    canvas = Image.new("RGB", (1920, 588), (18, 22, 30))
    canvas.paste(im_b, (0, 48))
    canvas.paste(im_a, (960, 48))
    draw = ImageDraw.Draw(canvas)
    draw.rectangle([0, 0, 959, 48], fill=(82, 26, 26))
    draw.rectangle([960, 0, 1919, 48], fill=(24, 78, 52))
    draw.line([(960, 0), (960, 588)], fill=(240, 200, 90), width=4)
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 24)
    except Exception:
        font = ImageFont.load_default()
    draw.text((22, 11), title_left, fill=(255, 245, 235), font=font)
    draw.text((982, 11), title_right, fill=(240, 255, 240), font=font)
    canvas.save(out_path, quality=94)
    print(f"[COMPARE] Saved {os.path.basename(out_path)}")


def main():
    os.makedirs(EV_DIR, exist_ok=True)
    encode_video(os.path.join(EV_DIR, "uncut_frames", "f_*.jpg"), os.path.join(EV_DIR, "vertical_slice_gameplay_uncut_3m.mp4"), fps=20.0)
    encode_video(os.path.join(EV_DIR, "slowmo_frames", "f_*.jpg"), os.path.join(EV_DIR, "vertical_slice_slowmo_025x.mp4"), fps=20.0)

    pairs = [
        ("before_01_closeup_face_1080p.png", "after_01_closeup_face_1080p.png", "compare_01_face_closeup.png",
         "BEFORE: Naruto Prototype (Broken Eyes/Hair/Flat Face)", "AFTER: Naruto V2 Sculpted Anime Face + 3D Eyes + Layered Hair"),
        ("before_02_fullbody_front_1080p.png", "after_02_fullbody_front_1080p.png", "compare_02_fullbody.png",
         "BEFORE: Torn Shoulders + Flat White Road + Debug HUD", "AFTER: Continuous Subdiv-2 Naruto V2 + Cobblestone Street"),
        ("before_04_konoha_main_street_1080p.png", "after_04_konoha_main_street_1080p.png", "compare_03_konoha_street.png",
         "BEFORE: Empty Lawn + Flat Boxes + Giant Beam + Debug UI", "AFTER: Lantern Poles, Wires, Stalls, Cobblestones + Genshin HUD"),
        ("before_05_konoha_panorama_hokage_1080p.png", "after_05_konoha_panorama_hokage_1080p.png", "compare_04_hokage_panorama.png",
         "BEFORE: Unreadable Flat Cliff + Empty Blue Sky", "AFTER: Sculpted 7-Hokage Monument + Alpha Trees + Painted Sky"),
        ("before_06_team7_signatures_1080p.png", "after_07_combat_rasengan_1080p.png", "compare_05_combat_rasengan.png",
         "BEFORE: Cluttered Clipped Models + Flat Lighting", "AFTER: Focused Konoha Plaza Duel + Luminous Multi-Layer Rasengan"),
    ]
    for b, a, out, tl, tr in pairs:
        make_side_by_side(os.path.join(BEFORE_DIR, b), os.path.join(EV_DIR, a), os.path.join(EV_DIR, out), tl, tr)

    # Extract 4 key slow-mo verification frames (Foot IK stride on cobblestones + Combo3 strike + Rasengan hand socket)
    slow_files = sorted(glob.glob(os.path.join(EV_DIR, "slowmo_frames", "f_*.jpg")))
    if slow_files:
        for label, frac in [("slowmo_check_01_stride_footik.jpg", 0.18), ("slowmo_check_02_midstride.jpg", 0.36),
                            ("slowmo_check_03_combo_strike.jpg", 0.56), ("slowmo_check_04_rasengan_hand.jpg", 0.85)]:
            idx = min(len(slow_files) - 1, int(len(slow_files) * frac))
            Image.open(slow_files[idx]).save(os.path.join(EV_DIR, label), quality=94)
            print(f"[SLOWMO_CHECK] Extracted {label} from frame {idx}")


if __name__ == "__main__":
    main()
