"""Validate the V2 motion comparison against the game's contact frames and camera captures."""
import csv
from pathlib import Path
import cv2

QA = Path(__file__).resolve().parents[2] / 'Docs/ActionQA'


def movie(name):
    video = cv2.VideoCapture(str(QA / (name+'.mp4')))
    assert video.isOpened() and abs(video.get(cv2.CAP_PROP_FPS)-30)<.01
    count = 0
    while True:
        ok, image = video.read()
        if not ok:
            break
        assert image.shape == (540,960,3)
        assert cv2.meanStdDev(image)[1].max() > 10
        count += 1
    video.release()
    assert count == 270
    print(name, count, 'video frames')


def poses(name):
    with (QA / name / 'joints.csv').open(encoding='utf-8-sig') as source:
        data = list(csv.DictReader(source))
    assert len(data) == 540
    for i, row in enumerate(data):
        assert i == int(row['frame'])
    rows = [d for i,d in enumerate(data) if i and data[i-1]['miss'] != d['miss']]
    assert len(rows)==4
    for row, limb, start in zip(rows,['l','r','rf','rf'],[0,23,47,111]):
        # A miss in free space marks the same simulation tick as the damage check.
        z = float(row[limb+'z'])
        height = float(row[limb+'y'])
        print(name, row['action'], row['frame'], 'reach',z, 'height',height)
        if name=='After':
            assert z>.56 and height>.85
            peak = max(float(d[limb+'z']) for d in data[start:start+20])
            assert z > peak*.82, (row['frame'],z,peak)
    return data


if __name__=='__main__':
    for version in ['Before','After']:
        poses(version)
        movie(version)
    for folder, filename, minimum in [('After','actions',15),('Skills','skills',9),
            ('Gameplay','movement_audit_report',33),('Gameplay','collision_qa_report',7),
            ('Gameplay','shinobi_world_qa_report',56),('Gameplay','door_interior_report',9)]:
        report = (QA / folder / (filename+'.txt')).read_text(encoding='utf-8-sig')
        assert '[FAIL]' not in report and report.count('[PASS]')>=minimum, filename
        print(filename,report.count('[PASS]'),'checks passed')
