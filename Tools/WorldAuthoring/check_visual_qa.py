"""Check paired Unity captures and the corresponding Win64 reports."""
from pathlib import Path
import re
from PIL import Image, ImageChops, ImageStat

QA = Path(__file__).resolve().parents[2] / "Docs/VisualQA"


def read_frame(path):
    with Image.open(path) as frame:
        assert frame.size == (1920, 1080), path
        frame.load()
        luma = frame.convert("L")
    assert ImageStat.Stat(luma).stddev[0] > 12, f"Flat capture {path}"
    return luma


def audit():
    gallery = (QA / "index.html").read_text(encoding="utf-8")
    names = re.findall(r'\["(Academy|River|Naruto_[EQ]_\d+)",', gallery)
    assert len(set(names)) == len(names) == 10
    for name in names:
        file = name + ".png"
        old = read_frame(QA / "Before" / file)
        for folder in ["After", "Native", "High"]:
            new = read_frame(QA / folder / file)
            delta = ImageStat.Stat(ImageChops.difference(old, new)).mean[0]
            assert delta > 1, (folder, name, delta)
    print("40 distinct-path 1080p frames decoded, 30 changed pairs")
    for folder, scale in [("After", "0.86"), ("Native", "1.00"), ("High", "1.50")]:
        result = (QA / folder / "skills.txt").read_text(encoding="utf-8-sig")
        assert "[FAIL]" not in result and "Errors = 0" in result, folder
        assert "scale=" + scale + " filter=FSR" in result, folder
        assert "decks=14 rails=14" in result, folder
        assert result.count("[PASS]") == 9, folder
        print(folder, "9/9")
    for folder, report in [("Gameplay", "collision_qa_report"), ("Gameplay", "door_interior_report"),
                           ("Gameplay", "movement_audit_report"), ("Gameplay", "shinobi_world_qa_report"),
                           ("UI", "ui_qa_report")]:
        result = (QA / folder / (report + ".txt")).read_text(encoding="utf-8-sig")
        assert "[FAIL]" not in result and ", 0 FAILED" in result and "[PASS]" in result, report
        print(result.strip().splitlines()[-1])


if __name__ == "__main__":
    audit()
