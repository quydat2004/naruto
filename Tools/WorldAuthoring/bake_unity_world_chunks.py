"""
Gate 3 World Chunk Baker: Converts Assets/Map/Authoring~/exports/**/*.glb (4000x4000m, 13 villages,
256 250m chunks, roads, water, POI landmarks) into compact, streaming-ready Unity binary .nchunk files
under Assets/StreamingAssets/WorldChunks/, plus Unity-coordinate JSONs under Assets/StreamingAssets/WorldData/.

Coordinate Mapping (mathematically verified against C03_04 & Suna):
  Blender (RH, +Y North, +Z Up) -> glTF (RH, -Z North, +Y Up): (Xb, Yb, Zb) -> (Xb, Zb, -Yb)
  glTF -> Unity (LH, +Z North, +Y Up, +X East, ZERO mirroring):
      Xu = +x_gltf = +Xb
      Yu = +y_gltf = +Zb
      Zu = -z_gltf = +Yb
  Triangle winding swapped (i0, i1, i2) -> (i0, i2, i1) so normals point cleanly outward.
"""
import glob
import json
import math
import os
import struct
import time
import zlib
import numpy as np

PROJ_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
EXPORTS_DIR = os.path.join(PROJ_ROOT, "Assets", "Map", "Authoring~", "exports")
DATA_DIR = os.path.join(PROJ_ROOT, "Assets", "Map", "Data")
OUT_CHUNKS_DIR = os.path.join(PROJ_ROOT, "Assets", "StreamingAssets", "WorldChunks")
OUT_DATA_DIR = os.path.join(PROJ_ROOT, "Assets", "StreamingAssets", "WorldData")

COMP_DTYPE = {
    5120: np.int8,
    5121: np.uint8,
    5122: np.int16,
    5123: np.uint16,
    5125: np.uint32,
    5126: np.float32,
}
TYPE_COUNT = {
    "SCALAR": 1,
    "VEC2": 2,
    "VEC3": 3,
    "VEC4": 4,
    "MAT4": 16,
}


def quat_to_mat4(q):
    x, y, z, w = q
    xx, yy, zz = x * x, y * y, z * z
    xy, xz, yz = x * y, x * z, y * z
    wx, wy, wz = w * x, w * y, w * z
    return np.array([
        [1 - 2 * (yy + zz), 2 * (xy - wz),     2 * (xz + wy),     0.0],
        [2 * (xy + wz),     1 - 2 * (xx + zz), 2 * (yz - wx),     0.0],
        [2 * (xz - wy),     2 * (yz + wx),     1 - 2 * (xx + yy), 0.0],
        [0.0,               0.0,               0.0,               1.0],
    ], dtype=np.float64)


def node_local_matrix(node):
    if "matrix" in node:
        return np.array(node["matrix"], dtype=np.float64).reshape((4, 4)).T
    t = node.get("translation", [0.0, 0.0, 0.0])
    r = node.get("rotation", [0.0, 0.0, 0.0, 1.0])
    s = node.get("scale", [1.0, 1.0, 1.0])
    m = quat_to_mat4(r)
    m[:3, 0] *= s[0]
    m[:3, 1] *= s[1]
    m[:3, 2] *= s[2]
    m[0, 3], m[1, 3], m[2, 3] = t[0], t[1], t[2]
    return m


def read_glb(path):
    with open(path, "rb") as f:
        data = f.read()
    magic, ver, total_len = struct.unpack_from("<4sII", data, 0)
    assert magic == b"glTF", f"Not a valid GLB: {path}"
    jlen, jtype = struct.unpack_from("<II", data, 12)
    gltf = json.loads(data[20:20 + jlen].decode("utf-8"))
    pos = 20 + jlen
    bin_blob = b""
    if pos + 8 <= len(data):
        blen, btype = struct.unpack_from("<II", data, pos)
        bin_blob = data[pos + 8:pos + 8 + blen]
    return gltf, bin_blob


def read_accessor(gltf, blob, acc_idx):
    acc = gltf["accessors"][acc_idx]
    bv = gltf["bufferViews"][acc["bufferView"]]
    comp_dt = COMP_DTYPE[acc["componentType"]]
    n_comp = TYPE_COUNT[acc["type"]]
    count = acc["count"]
    offset = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
    stride = bv.get("byteStride", 0)
    elem_size = np.dtype(comp_dt).itemsize * n_comp

    if stride == 0 or stride == elem_size:
        arr = np.frombuffer(blob, dtype=comp_dt, count=count * n_comp, offset=offset)
        if n_comp > 1:
            arr = arr.reshape((count, n_comp))
        return arr.copy()
    else:
        raw = np.frombuffer(blob, dtype=np.uint8, count=count * stride, offset=offset).reshape((count, stride))
        arr = np.frombuffer(raw[:, :elem_size].tobytes(), dtype=comp_dt)
        if n_comp > 1:
            arr = arr.reshape((count, n_comp))
        return arr.copy()


def linear_to_srgb_u8(rgba_lin):
    rgb = np.clip(rgba_lin[..., :3], 0.0, 1.0)
    srgb = np.where(rgb <= 0.0031308, rgb * 12.92, 1.055 * np.power(rgb, 1.0 / 2.4) - 0.055)
    out = np.empty(rgba_lin.shape[:-1] + (4,), dtype=np.uint8)
    out[..., :3] = np.clip(np.round(srgb * 255.0), 0, 255).astype(np.uint8)
    if rgba_lin.shape[-1] == 4:
        out[..., 3] = np.clip(np.round(np.clip(rgba_lin[..., 3], 0.0, 1.0) * 255.0), 0, 255).astype(np.uint8)
    else:
        out[..., 3] = 255
    return out


def compute_normals_unity(pos, idx):
    """Area-weighted smooth vertex normals for Unity left-handed triangle winding."""
    tris = idx.reshape((-1, 3))
    v0 = pos[tris[:, 0]]
    v1 = pos[tris[:, 1]]
    v2 = pos[tris[:, 2]]
    # In Unity LH, outward normal = Cross(v1 - v0, v2 - v0) using LH rule = -RH_cross(v1-v0, v2-v0)
    # Wait: RH cross((1,0,0),(0,0,-1)) = (0, +1, 0)! Let's verify:
    # a=(1,0,0), b=(0,0,-1) => RH cross = (a.y*b.z - a.z*b.y, a.z*b.x - a.x*b.z, a.x*b.y - a.y*b.x) = (0, 0 - (-1), 0) = (0, +1, 0)!
    # Because numpy.cross uses the exact algebraic formula (ay*bz-az*by, az*bx-ax*bz, ax*by-ay*bx),
    # which on (B-A, C-A) gives the exact outward normal when winding was flipped!
    fn = np.cross(v1 - v0, v2 - v0)
    vn = np.zeros_like(pos, dtype=np.float32)
    np.add.at(vn, tris[:, 0], fn)
    np.add.at(vn, tris[:, 1], fn)
    np.add.at(vn, tris[:, 2], fn)
    lens = np.linalg.norm(vn, axis=1, keepdims=True)
    lens = np.where(lens < 1e-8, 1.0, lens)
    return (vn / lens).astype(np.float32)


def extract_glb_buckets(glb_path, category):
    """
    Parses a GLB file, resolves all node transforms into Unity coordinates (Xu=x, Yu=y, Zu=-z),
    flips triangle winding for Unity left-handedness, bakes material baseColorFactor * COLOR_0
    into RGBA8 vertex colors, and groups geometry into compact buckets keyed by roleFlags.
    roleFlags bits:
      bit 0 (1): isSurfaceCollider (walkable ground / road / bridge / floor)
      bit 1 (2): isWater
      bit 2 (4): isFoliage
      bit 3 (8): castShadow
    """
    gltf, blob = read_glb(glb_path)
    nodes = gltf.get("nodes", [])
    meshes = gltf.get("meshes", [])
    materials = gltf.get("materials", [])

    # Build parent -> world matrix
    parent_map = {}
    for idx_n, nd in enumerate(nodes):
        for ch in nd.get("children", []):
            parent_map[ch] = idx_n

    world_mats = {}
    def get_world_mat(i):
        if i in world_mats:
            return world_mats[i]
        loc = node_local_matrix(nodes[i])
        if i in parent_map:
            m = get_world_mat(parent_map[i]) @ loc
        else:
            m = loc
        world_mats[i] = m
        return m

    # Decode material base colors (linear float4)
    mat_colors = []
    for mat in materials:
        pbr = mat.get("pbrMetallicRoughness", {})
        bc = pbr.get("baseColorFactor", [0.85, 0.85, 0.85, 1.0])
        if len(bc) == 3:
            bc = [bc[0], bc[1], bc[2], 1.0]
        mat_colors.append(np.array(bc, dtype=np.float32))

    # Cache decoded mesh primitives in local space
    mesh_cache = {}
    def get_mesh_prims(m_idx):
        if m_idx in mesh_cache:
            return mesh_cache[m_idx]
        prims_out = []
        for prim in meshes[m_idx].get("primitives", []):
            attrs = prim.get("attributes", {})
            if "POSITION" not in attrs:
                continue
            pos = read_accessor(gltf, blob, attrs["POSITION"]).astype(np.float32)
            nrm = read_accessor(gltf, blob, attrs["NORMAL"]).astype(np.float32) if "NORMAL" in attrs else None

            mat_idx = prim.get("material", -1)
            mc = mat_colors[mat_idx] if 0 <= mat_idx < len(mat_colors) else np.array([0.85, 0.85, 0.85, 1.0], dtype=np.float32)

            if "COLOR_0" in attrs:
                c_raw = read_accessor(gltf, blob, attrs["COLOR_0"])
                if c_raw.dtype == np.uint8:
                    c_lin = c_raw.astype(np.float32) / 255.0
                elif c_raw.dtype == np.uint16:
                    c_lin = c_raw.astype(np.float32) / 65535.0
                else:
                    c_lin = c_raw.astype(np.float32)
                if c_lin.shape[1] == 3:
                    c_lin = np.concatenate([c_lin, np.ones((len(c_lin), 1), dtype=np.float32)], axis=1)
                c_lin = c_lin * mc[None, :]
            else:
                c_lin = np.broadcast_to(mc[None, :], (len(pos), 4)).copy()

            col_u8 = linear_to_srgb_u8(c_lin)

            if "indices" in prim:
                idx = read_accessor(gltf, blob, prim["indices"]).astype(np.uint32).reshape(-1)
            else:
                idx = np.arange(len(pos), dtype=np.uint32)

            if len(idx) < 3:
                continue
            prims_out.append((pos, nrm, col_u8, idx))
        mesh_cache[m_idx] = prims_out
        return prims_out

    buckets = {}  # roleFlags -> list of (pos, nrm, col_u8, idx)
    for n_idx, nd in enumerate(nodes):
        if "mesh" not in nd:
            continue
        nd_name = nd.get("name", "")
        # Skip hidden collision/mist/camera helpers if any
        if nd_name.startswith("COL_") or nd_name.startswith("Mist") or nd_name.startswith("Atmo"):
            continue
        extras = nd.get("extras", {})
        role = extras.get("role", "show")
        is_water = (category == "Water") or ("Water" in nd_name) or ("River" in nd_name) or ("Ocean" in nd_name) or ("Lake" in nd_name) or ("Canal" in nd_name) or ("Pond" in nd_name)
        is_foliage = (category == "Foliage")
        is_surface = (
            not is_water and not is_foliage and (
                category in ("Terrain", "Roads")
                or role == "surface"
                or any(k in nd_name for k in ("Land", "Ground", "Terrain", "Path", "Bridge", "Platform", "Floor", "Plaza", "Deck", "Dock", "Stair", "Ramp", "Step"))
            )
        )
        # Intel UHD shadow rule: flat terrain/roads/water do NOT cast shadows; buildings/bridges/trees do!
        cast_shadow = (not is_water) and (category in ("Villages", "POI", "Foliage") or ("Bridge" in nd_name) or ("Gate" in nd_name))
        if category == "Villages" and any(k in nd_name for k in ("Terrain_Main", "Ground", "Land", "Canal")):
            cast_shadow = False

        flags = (1 if is_surface else 0) | (2 if is_water else 0) | (4 if is_foliage else 0) | (8 if cast_shadow else 0)
        wm = get_world_mat(n_idx)
        rot_scale = wm[:3, :3].astype(np.float32)
        trans = wm[:3, 3].astype(np.float32)
        det = float(np.linalg.det(rot_scale))
        flip_winding = det >= 0.0  # Normal det>0 flips once for z->-z; negative scale flips twice -> keep

        for (lpos, lnrm, col_u8, lidx) in get_mesh_prims(nd["mesh"]):
            # Transform to glTF world
            wpos = (lpos @ rot_scale.T) + trans[None, :]
            # glTF -> Unity: (x, y, -z)
            wpos[:, 2] = -wpos[:, 2]

            tris = lidx.reshape((-1, 3)).copy()
            if flip_winding:
                tris = tris[:, [0, 2, 1]]
            widx = tris.reshape(-1)

            if lnrm is not None:
                try:
                    nmat = np.linalg.inv(rot_scale).T.astype(np.float32)
                    wnrm = lnrm @ nmat.T
                except np.linalg.LinAlgError:
                    wnrm = lnrm.copy()
                wnrm[:, 2] = -wnrm[:, 2]
                lens = np.linalg.norm(wnrm, axis=1, keepdims=True)
                wnrm = wnrm / np.where(lens < 1e-8, 1.0, lens)
            else:
                wnrm = compute_normals_unity(wpos, widx)

            buckets.setdefault(flags, []).append((wpos.astype(np.float32), wnrm.astype(np.float32), col_u8, widx.astype(np.uint32)))

    # Merge each bucket into 1 contiguous mesh
    merged = []
    for flags, items in sorted(buckets.items()):
        v_off = 0
        pos_list, nrm_list, col_list, idx_list = [], [], [], []
        for (p, n, c, ix) in items:
            pos_list.append(p)
            nrm_list.append(n)
            col_list.append(c)
            idx_list.append(ix + np.uint32(v_off))
            v_off += len(p)
        all_pos = np.concatenate(pos_list, axis=0)
        all_nrm = np.concatenate(nrm_list, axis=0)
        all_col = np.concatenate(col_list, axis=0)
        all_idx = np.concatenate(idx_list, axis=0)
        bmin = all_pos.min(axis=0).tolist()
        bmax = all_pos.max(axis=0).tolist()
        merged.append((flags, bmin, bmax, all_pos, all_nrm, all_col, all_idx))
    return merged


def write_nchunk(out_path, submeshes):
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    parts = [struct.pack("<4sII", b"NCHK", 1, len(submeshes))]
    total_tris = 0
    gmin = [1e9, 1e9, 1e9]
    gmax = [-1e9, -1e9, -1e9]
    for (flags, bmin, bmax, pos, nrm, col, idx) in submeshes:
        for k in range(3):
            gmin[k] = min(gmin[k], bmin[k])
            gmax[k] = max(gmax[k], bmax[k])
        total_tris += len(idx) // 3
        parts.append(struct.pack("<B6fII", flags, bmin[0], bmin[1], bmin[2], bmax[0], bmax[1], bmax[2], len(pos), len(idx)))
        parts.append(pos.tobytes())
        parts.append(nrm.tobytes())
        parts.append(col.tobytes())
        parts.append(idx.tobytes())
    raw = b"".join(parts)
    # Raw deflate stream (wbits=-15) matches C# System.IO.Compression.DeflateStream directly!
    comp = zlib.compressobj(level=6, wbits=-15)
    compressed = comp.compress(raw) + comp.flush()
    with open(out_path, "wb") as f:
        f.write(struct.pack("<4sI", b"NCZ1", len(raw)))
        f.write(compressed)
    return total_tris, len(compressed), gmin, gmax


def convert_world_data_jsons():
    os.makedirs(OUT_DATA_DIR, exist_ok=True)

    # 1. POI JSON -> Unity coords (Xu=Xb, Yu=Zb, Zu=Yb)
    pois_raw = json.load(open(os.path.join(DATA_DIR, "poi.json"), encoding="utf-8"))
    pois_u = []
    for p in pois_raw:
        xb, yb, zb = p["xyz"]
        pois_u.append({
            "name": p["name"],
            "type": p["type"],
            "village": p.get("village", ""),
            "x": round(xb, 2),
            "y": round(zb, 2),
            "z": round(yb, 2),
            "radius": p.get("radius", 0),
            "weather": p.get("weather", ""),
        })
    with open(os.path.join(OUT_DATA_DIR, "poi_unity.json"), "w", encoding="utf-8") as f:
        json.dump({"pois": pois_u}, f, separators=(",", ":"))

    # 2. Routes JSON -> Unity coords
    routes_raw = json.load(open(os.path.join(DATA_DIR, "routes.json"), encoding="utf-8"))
    nodes_u = []
    for k, (xb, yb, zb) in routes_raw["nodes"].items():
        nodes_u.append({"id": k, "x": round(xb, 2), "y": round(zb, 2), "z": round(yb, 2)})
    edges_u = []
    for e in routes_raw["edges"]:
        # Subsample every 5th point (~10m spacing) for fast runtime navigation / travel verification
        pts = e["xyz"]
        sampled = pts[::5]
        if sampled[-1] != pts[-1]:
            sampled.append(pts[-1])
        edges_u.append({
            "a": e["a"],
            "b": e["b"],
            "length": round(e["length"], 1),
            "pts": [[round(p[0], 2), round(p[2], 2), round(p[1], 2)] for p in sampled],
        })
    with open(os.path.join(OUT_DATA_DIR, "routes_unity.json"), "w", encoding="utf-8") as f:
        json.dump({"nodes": nodes_u, "edges": edges_u}, f, separators=(",", ":"))

    # 3. Colliders JSON -> Unity coords
    # Blender format: [collection, name, [xb, yb, zb, width, depth, height, rotZ_rad]]
    cols_raw = json.load(open(os.path.join(EXPORTS_DIR, "colliders.json"), encoding="utf-8"))
    cols_u = []
    for coll, name, box in cols_raw:
        xb, yb, zb, w, d, h, rz = box
        # In Unity LH (+Y up), Blender +Z CCW rotation becomes -Y CW rotation (degrees)
        cols_u.append({
            "col": coll,
            "name": name,
            "x": round(xb, 2),
            "y": round(zb, 2),
            "z": round(yb, 2),
            "sx": round(w, 2),
            "sy": round(h, 2),
            "sz": round(d, 2),
            "rotY": round(-math.degrees(rz), 2),
        })
    with open(os.path.join(OUT_DATA_DIR, "colliders_unity.json"), "w", encoding="utf-8") as f:
        json.dump({"colliders": cols_u}, f, separators=(",", ":"))

    print(f"[WORLD_DATA] Exported {len(pois_u)} POIs, {len(edges_u)} route edges, {len(cols_u)} box colliders (Unity coords).")


def main():
    t0 = time.time()
    os.makedirs(OUT_CHUNKS_DIR, exist_ok=True)
    convert_world_data_jsons()

    manifest = {"entries": []}
    total_bytes = 0
    total_tris = 0

    def bake_one(rel_glb, rel_out, category, lod_level=0, group_id=""):
        nonlocal total_bytes, total_tris
        src = os.path.join(EXPORTS_DIR, rel_glb)
        if not os.path.exists(src):
            return
        submeshes = extract_glb_buckets(src, category)
        if not submeshes:
            return
        out_path = os.path.join(OUT_CHUNKS_DIR, rel_out)
        tris, nbytes, bmin, bmax = write_nchunk(out_path, submeshes)
        total_bytes += nbytes
        total_tris += tris
        cx = 0.5 * (bmin[0] + bmax[0])
        cy = 0.5 * (bmin[1] + bmax[1])
        cz = 0.5 * (bmin[2] + bmax[2])
        rad = 0.5 * math.sqrt((bmax[0] - bmin[0])**2 + (bmax[1] - bmin[1])**2 + (bmax[2] - bmin[2])**2)
        manifest["entries"].append({
            "file": rel_out.replace("\\", "/"),
            "category": category,
            "groupId": group_id,
            "lod": lod_level,
            "tris": tris,
            "bytes": nbytes,
            "submeshes": len(submeshes),
            "cx": round(cx, 1),
            "cy": round(cy, 1),
            "cz": round(cz, 1),
            "radius": round(rad, 1),
        })

    # 1. Terrain: 256 chunks (250x250m) + Stitch
    terrain_glbs = sorted(glob.glob(os.path.join(EXPORTS_DIR, "Terrain", "*.glb")))
    for p in terrain_glbs:
        bn = os.path.splitext(os.path.basename(p))[0]
        bake_one(f"Terrain/{bn}.glb", f"Terrain/{bn}.nchunk", "Terrain", 0, bn)
    print(f"[BAKE] Terrain done ({len(terrain_glbs)} chunks).")

    # 2. Foliage: use _LOD1 where available (fast Intel UHD budget!), fallback to non-LOD1
    fol_all = sorted(glob.glob(os.path.join(EXPORTS_DIR, "Foliage", "*.glb")))
    fol_seen = set()
    for p in fol_all:
        bn = os.path.splitext(os.path.basename(p))[0]
        base = bn[:-5] if bn.endswith("_LOD1") else bn
        if base in fol_seen:
            continue
        lod1_path = os.path.join(EXPORTS_DIR, "Foliage", f"{base}_LOD1.glb")
        pick = f"Foliage/{base}_LOD1.glb" if os.path.exists(lod1_path) else f"Foliage/{base}.glb"
        fol_seen.add(base)
        bake_one(pick, f"Foliage/{base}.nchunk", "Foliage", 1 if os.path.exists(lod1_path) else 0, base)
    print(f"[BAKE] Foliage done ({len(fol_seen)} chunks).")

    # 3. Villages: all 13 villages (LOD0 + LOD1 + Spurs)
    vil_glbs = sorted(glob.glob(os.path.join(EXPORTS_DIR, "Villages", "*.glb")))
    for p in vil_glbs:
        bn = os.path.splitext(os.path.basename(p))[0]
        is_lod1 = bn.endswith("_LOD1")
        gid = bn[:-5] if is_lod1 else bn
        bake_one(f"Villages/{bn}.glb", f"Villages/{bn}.nchunk", "Villages", 1 if is_lod1 else 0, gid)
    print(f"[BAKE] Villages done ({len(vil_glbs)} files).")

    # 4. Roads (base + detail)
    road_glbs = sorted(glob.glob(os.path.join(EXPORTS_DIR, "Roads", "*.glb")))
    for p in road_glbs:
        bn = os.path.splitext(os.path.basename(p))[0]
        bake_one(f"Roads/{bn}.glb", f"Roads/{bn}.nchunk", "Roads", 0, bn)
    print(f"[BAKE] Roads done ({len(road_glbs)} segments).")

    # 5. Water (base + detail + polish)
    water_glbs = sorted(glob.glob(os.path.join(EXPORTS_DIR, "Water", "*.glb")))
    for p in water_glbs:
        bn = os.path.splitext(os.path.basename(p))[0]
        bake_one(f"Water/{bn}.glb", f"Water/{bn}.nchunk", "Water", 0, bn)
    print(f"[BAKE] Water done ({len(water_glbs)} meshes).")

    # 6. POI Landmarks (SouthGate, ValleyOfTheEnd, ForestOfDeath, HeroesCemetery, TrainingGrounds, etc.)
    poi_glbs = sorted(glob.glob(os.path.join(EXPORTS_DIR, "POI", "*.glb")))
    for p in poi_glbs:
        bn = os.path.splitext(os.path.basename(p))[0]
        bake_one(f"POI/{bn}.glb", f"POI/{bn}.nchunk", "POI", 0, bn)
    print(f"[BAKE] POI done ({len(poi_glbs)} landmarks).")

    manifest_path = os.path.join(OUT_CHUNKS_DIR, "world_manifest.json")
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, separators=(",", ":"))

    dt = time.time() - t0
    print(f"[BAKE_DONE] Baked {len(manifest['entries'])} streaming chunks | {total_tris:,} total tris | {total_bytes/(1024*1024):.2f} MB compressed | {dt:.1f}s")


if __name__ == "__main__":
    main()
