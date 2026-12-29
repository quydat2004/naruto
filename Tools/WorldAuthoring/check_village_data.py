"""Read-only audit for both map formats and their Unity references. Run after Unity imports."""
from collections import Counter
from pathlib import Path
import json
import re
import struct
import zlib

ROOT = Path(__file__).resolve().parents[2]
GAME = ROOT/'Assets/Game'
VS = GAME/'VerticalSlice'
CHUNKS = ROOT/'Assets/StreamingAssets/WorldChunks'


def read_json(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def inspect_chunks():
    entries = read_json(CHUNKS/'world_manifest.json')['entries']
    files = {e['file'] for e in entries}
    assert len(files) == len(entries)
    assert files == {f.relative_to(CHUNKS).as_posix() for f in CHUNKS.rglob('*.nchunk')}
    for e in entries:
        packed = (CHUNKS/e['file']).read_bytes()
        assert len(packed) == e['bytes'] + 8 and packed[:4] == b'NCZ1', e
        raw = zlib.decompress(packed[8:], -15)
        assert struct.unpack_from('<I', packed, 4)[0] == len(raw), e
        assert struct.unpack_from('<4sII', raw) == (b'NCHK', 1, e['submeshes']), e
        ptr = 12
        tris = 0
        for _ in range(e['submeshes']):
            vertices, indices = struct.unpack_from('<II', raw, ptr+25)
            ptr += 33 + vertices*28 + indices*4
            assert indices % 3 == 0, e
            tris += indices//3
        assert ptr == len(raw) and tris == e['tris'], e
    return Counter(e['category'] for e in entries)


def inspect_streets():
    doors = []
    for folder,name in [('Konoha','konoha_doors.json'), ('World','shinobi_world_doors.json')]:
        doc = read_json(VS/folder/name)
        assert doc == read_json(GAME/'Resources'/name)
        doors.extend(doc['doors'])
    assert len(doors) == len({d['id'] for d in doors})
    assert all(d['width']>1 and d['height']>2 for d in doors)
    stats = read_json(ROOT/'Docs/ArchitectureQA/geometry.json')
    assert len(doors)==stats['entries']
    prefab = VS/'Architecture/VillageStreets.prefab'
    text = prefab.read_text()
    boxes = read_json(VS/'Architecture/Balconies.json')['boxes']
    assert text.count('BoxCollider:') == len(boxes) == 2*stats['balconies']
    assert 'MeshCollider:' not in text
    for deck, rail in zip(boxes[::2],boxes[1::2]):
        assert min(deck['depth'], deck['width']) >= 1
        assert abs(rail['y']-deck['y']-.45)<.001
    assert text.count('LODGroup:') == text.count('MeshRenderer:') == stats['cells']
    assert len(set(re.findall(r'm_Name: ((?:Fine|Street)_\S+)',text))) == stats['cells']
    guid = re.search(r'guid: (\w+)', Path(str(prefab)+'.meta').read_text())[1]
    scene = (GAME/'Scenes/VerticalSlice_KonohaNaruto.unity').read_text()
    assert scene.count('m_SourcePrefab: {fileID: 100100000, guid: '+guid) == 1
    return Counter(d['district'] for d in doors)


if __name__ == '__main__':
    print('Door data and prefab',inspect_streets())
    print('Validated chunks',inspect_chunks())
