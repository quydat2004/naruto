"""Check the recorded guard, parry, unguarded hit and return combo in the Win64 build."""
import csv
import math
from statistics import mean

import check_action_pass as capture

QA = capture.QA.with_name('DuelQA')


def measure(version):
    with (QA / version / 'duel.csv').open(encoding='utf-8-sig') as source:
        data = list(csv.DictReader(source))
    assert [int(row['frame']) for row in data] == list(range(270))

    def distance(i, x, z):
        return math.hypot(*(float(data[i][key])-float(data[i-1][key]) for key in (x,z)))

    # Track the less mobile ankle on each moving frame. Does not assume a fixed lead foot.
    drift = [min(distance(i, side+'X', side+'Z') for side in ('left', 'right'))
             for i in range(10,80) if distance(i,'x','z') > .025]
    peak = max(float(d['yaw']) for d in data[8:80])
    print(version, 'peak yaw', peak, 'moving samples', len(drift),
          'mean travel of quieter ankle (mm)', round(mean(drift)*1000, 2))
    assert len(drift) >= 50
    if version == 'After':
        assert peak < 15 and mean(drift) < .005
        assert min(float(row['lowestWrist']) for row in data[93:108]) > 1.18
        assert all(row['guard']=='True' and row['action']!='Hit' for row in data[93:108])
        assert any(row['action']=='Hit' for row in data[215:226])
        assert data[118]['hp']==data[177]['hp']
    return data


if __name__ == '__main__':
    capture.QA = QA
    before, after = map(measure, ('Before','After'))
    assert all(a[k] == b[k] for a,b in zip(before[8:80], after[8:80]) for k in ('x','z'))
    for version in ('Before','After'):
        capture.movie(version)
    for folder, filename, minimum in [
            ('After','duel',11),('Actions','actions',15),('Skills','skills',9),
            ('Gameplay','movement_audit_report',33),('Gameplay','collision_qa_report',7),
            ('Gameplay','shinobi_world_qa_report',56),('Gameplay','door_interior_report',9),
            ('UI','ui_qa_report',12)]:
        report = (QA / folder / (filename+'.txt')).read_text(encoding='utf-8-sig')
        assert '[FAIL]' not in report and report.count('[PASS]')>=minimum, filename
        print(filename,report.count('[PASS]'),'checks passed')
