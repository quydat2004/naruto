"""
Zero-Round-Trip Clean 60-FPS Konoha Exporter (Single-Load from konoha-relief.blend!)
====================================================================================
Opens `konoha-relief.blend` ONCE in pure native Blender Z-up coordinates (ZERO FBX
re-import rotation bugs!) and cleanly exports:
  1. VS_Konoha_TerrainRoads.fbx  (World-scale Box UVs baked -> Fast 2-tap UV shader!)
  2. VS_Konoha_Architecture.fbx  (Cleanly decimated ~210K tris + Ichiraku Noren `一楽 ラ ー メ ン`
                                  on ALL 5 white curtain flaps + alpha-card shrubs + World Box UVs!)
  3. VS_Konoha_HeroProps.fbx     (Upgraded Ichiraku stools/bowls/cauldron/lanterns + ALL 24 planter
                                  boxes upgraded from low-poly olive spheres to lush alpha-card shrubs
                                  `Canopy_shrub0/1` + World Box UVs!)
"""

import json
import math
import os
import random
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import export_konoha_vertical_slice as vs_mod

ROOT_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
BLEND_PATH = os.path.join(ROOT_DIR, "Assets", "Map", "Authoring~", "build", "konoha-relief.blend")
OUT_DIR = os.path.join(ROOT_DIR, "Assets", "Game", "VerticalSlice", "Konoha")

CATEGORY_SCALE = {
    "road": 0.30, "roof": 0.36, "hokage_relief": 0.048, "cliff": 0.020,
    "wood": 0.42, "bark": 0.52, "stone": 0.30, "grass": 0.24,
    "cloth": 0.55, "metal": 0.45, "emissive": 0.55, "foliage": 0.65, "plaster": 0.26,
}


def log(msg: str):
    print(msg, flush=True)


def get_scale(mname: str, manifest: dict) -> float:
    base = mname.split(".")[0]
    info = manifest.get(mname) or manifest.get(base)
    if info:
        return CATEGORY_SCALE.get(info.get("category", "plaster"), 0.26)
    low = base.lower()
    if "road" in low: return 0.30
    if "roof" in low or "tile" in low: return 0.36
    if "wood" in low or "plank" in low: return 0.42
    if "stone" in low or "foundation" in low: return 0.30
    if "grass" in low or "earth" in low: return 0.24
    return 0.26


def bake_world_box_uvs(obj, manifest: dict):
    """Bake crisp world-space Box UVs on all opaque faces; preserve Canopy_* & Mat_Ichiraku_Noren UVs!"""
    me = obj.data
    uv_l = me.uv_layers.active or me.uv_layers.new(name="UVMap")
    mats = list(me.materials)
    mw = obj.matrix_world
    rot_m = mw.to_3x3()
    for poly in me.polygons:
        m = mats[poly.material_index] if poly.material_index < len(mats) else None
        base = m.name.split(".")[0] if m else ""
        if base.lower().startswith("canopy_") or base == "Mat_Ichiraku_Noren":
            continue
        sc = get_scale(base, manifest)
        wn = (rot_m @ poly.normal).normalized()
        ax, ay, az = abs(wn.x), abs(wn.y), abs(wn.z)
        for li in poly.loop_indices:
            wco = mw @ me.vertices[me.loops[li].vertex_index].co
            if az >= ax and az >= ay:
                uv_l.data[li].uv = (wco.x * sc, wco.y * sc)
            elif ax >= ay:
                uv_l.data[li].uv = (wco.y * sc, wco.z * sc)
            else:
                uv_l.data[li].uv = (wco.x * sc, wco.z * sc)


def replace_olive_spheres_with_alpha_shrubs(obj):
    me = obj.data
    olive_idx = None
    for i, m in enumerate(me.materials):
        if m and m.name.split(".")[0] == "Mat_Foliage_Olive":
            olive_idx = i
            break
    if olive_idx is None:
        return 0

    def ensure_mat_slot(name):
        for i, m in enumerate(me.materials):
            if m and m.name.split(".")[0] == name:
                return i
        mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        me.materials.append(mat)
        return len(me.materials) - 1

    idx_s0 = ensure_mat_slot("Canopy_shrub0")
    idx_s1 = ensure_mat_slot("Canopy_shrub1")

    bm = bmesh.new()
    bm.from_mesh(me)
    uv_l = bm.loops.layers.uv.active or bm.loops.layers.uv.new("UVMap")
    olive_faces = [f for f in bm.faces if f.material_index == olive_idx]
    if not olive_faces:
        bm.free()
        return 0

    # Fast O(N) spatial-grid clustering instead of O(N^2)!
    grid = {}
    for f in olive_faces:
        c = f.calc_center_median()
        gx, gy, gz = int(math.floor(c.x / 1.2)), int(math.floor(c.y / 1.2)), int(math.floor(c.z / 1.2))
        key = (gx, gy, gz)
        if key not in grid:
            grid[key] = [c.copy(), [f]]
        else:
            cl = grid[key]
            cl[1].append(f)
    # Merge adjacent grid cells whose centers are within 1.15m
    clusters = []
    for cl in grid.values():
        flist = cl[1]
        avg = sum((f.calc_center_median() for f in flist), Vector((0, 0, 0))) / len(flist)
        hit = False
        for existing in clusters:
            if (existing[0] - avg).length < 1.15:
                existing[1].extend(flist)
                hit = True
                break
        if not hit:
            clusters.append([avg, flist])

    specs = []
    for _, flist in clusters:
        xs = [v.co.x for f in flist for v in f.verts]
        ys = [v.co.y for f in flist for v in f.verts]
        zs = [v.co.z for f in flist for v in f.verts]
        specs.append((0.5 * (min(xs) + max(xs)), 0.5 * (min(ys) + max(ys)), min(zs),
                      max(0.38, 0.5 * max(max(xs) - min(xs), max(ys) - min(ys))),
                      max(0.55, max(zs) - min(zs))))

    bmesh.ops.delete(bm, geom=olive_faces, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context='VERTS')

    rng = random.Random(404)
    for cx, cy, z0, rad, h in specs:
        w = rad * 1.18
        ch = h * 1.16
        bz = z0 - 0.06
        for k in range(5):
            ang = k * (math.pi / 5.0) + rng.uniform(-0.14, 0.14)
            tilt = rng.uniform(0.08, 0.22)
            ox, oy = rng.uniform(-0.07, 0.07), rng.uniform(-0.07, 0.07)
            dx, dy = math.cos(ang) * w, math.sin(ang) * w
            nx, ny = -math.sin(ang) * tilt * ch, math.cos(ang) * tilt * ch
            vs = [
                bm.verts.new((cx + ox - dx, cy + oy - dy, bz)),
                bm.verts.new((cx + ox + dx, cy + oy + dy, bz)),
                bm.verts.new((cx + ox + dx + nx, cy + oy + dy + ny, bz + ch)),
                bm.verts.new((cx + ox - dx + nx, cy + oy - dy + ny, bz + ch)),
            ]
            f = bm.faces.new(vs)
            f.material_index = idx_s0 if (k % 2 == 0) else idx_s1
            f.smooth = True
            for l, uv_co in zip(f.loops, [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]):
                l[uv_l].uv = uv_co
        for k in range(2):
            ang = k * (math.pi * 0.5) + 0.4
            sz = w * 0.92
            cz = bz + ch * (0.58 + 0.14 * k)
            ca, sa = math.cos(ang), math.sin(ang)
            pts = [(-sz, -sz, -0.10), (sz, -sz, 0.08), (sz, sz, 0.12), (-sz, sz, -0.06)]
            vs = [bm.verts.new((cx + px * ca - py * sa, cy + px * sa + py * ca, cz + pz)) for px, py, pz in pts]
            f = bm.faces.new(vs)
            f.material_index = idx_s1 if k == 0 else idx_s0
            f.smooth = True
            for l, uv_co in zip(f.loops, [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]):
                l[uv_l].uv = uv_co

    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    return len(specs)


def upgrade_ichiraku_noren(arch_obj):
    """
    Upgrade Ichiraku Ramen front noren in native Blender Z-up space!
    In konoha-relief.blend: Ichiraku front faces -Y at X=7.2..16.0, Y=-34.5..-32.8, Z=1.7..3.3.
    Removes ALL broken 3D red kanji letters & maps ALL 5 white curtain flaps cleanly to `Mat_Ichiraku_Noren`
    (left->right `一楽 | ラ | ー | メ | ン`)!
    """
    me = arch_obj.data
    red_idx = None
    white_idx = None
    for i, m in enumerate(me.materials):
        if not m: continue
        b = m.name.split(".")[0]
        if b == "Mat_Cloth_Red": red_idx = i
        elif b == "Mat_Cloth_White": white_idx = i
    if white_idx is None:
        return 0, 0

    noren_mat = bpy.data.materials.get("Mat_Ichiraku_Noren") or bpy.data.materials.new("Mat_Ichiraku_Noren")
    me.materials.append(noren_mat)
    noren_idx = len(me.materials) - 1

    bm = bmesh.new()
    bm.from_mesh(me)
    uv_l = bm.loops.layers.uv.active or bm.loops.layers.uv.new("UVMap")

    del_red = []
    noren_faces = []
    for f in bm.faces:
        c = f.calc_center_median()
        if 7.0 <= c.x <= 16.2 and -35.2 <= c.y <= -32.2 and 1.60 <= c.z <= 3.35:
            if red_idx is not None and f.material_index == red_idx and c.z < 3.04:
                del_red.append(f)
            elif f.material_index == white_idx:
                noren_faces.append(f)

    if noren_faces:
        n_xs = [v.co.x for f in noren_faces for v in f.verts]
        n_zs = [v.co.z for f in noren_faces for v in f.verts]
        x0, x1 = min(n_xs), max(n_xs)
        z0, z1 = min(n_zs), max(n_zs)
        dx = max(0.1, x1 - x0)
        dz = max(0.1, z1 - z0)
        for f in noren_faces:
            f.material_index = noren_idx
            for l in f.loops:
                u = (l.vert.co.x - x0) / dx
                v = (l.vert.co.z - z0) / dz
                l[uv_l].uv = (max(0.0, min(1.0, u)), max(0.0, min(1.0, v)))
        log(f"  [ICHIRAKU_NOREN] Mapped {len(noren_faces)} white noren faces across X={x0:.2f}..{x1:.2f}, Z={z0:.2f}..{z1:.2f} -> 一楽ラーメン!")

    if del_red:
        bmesh.ops.delete(bm, geom=del_red, context='FACES')
        loose = [v for v in bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(bm, geom=loose, context='VERTS')

    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    return len(del_red), len(noren_faces)


def main():
    log(f"[CLEAN_60FPS] Opening {BLEND_PATH} ONCE (ZERO FBX round-trip!)...")
    bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)

    manifest = vs_mod.extract_material_manifest()
    manifest["Mat_Ichiraku_Noren"] = {
        "tint": [1.0, 1.0, 1.0],
        "textures": ["VS_IchirakuNoren_Albedo.png"],
        "category": "ichiraku_noren",
        "emissive": False, "foliage": False, "water": False,
    }
    with open(os.path.join(OUT_DIR, "konoha_materials.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)

    stage = bpy.data.collections.new("_Clean60Stage")
    bpy.context.scene.collection.children.link(stage)

    def col_meshes(col_name):
        c = bpy.data.collections.get(col_name)
        return [o for o in c.all_objects if o.type == 'MESH'] if c else []

    def in_box(obj, x0, x1, y0, y1):
        bx0, bx1, by0, by1, _, _ = vs_mod.world_bbox(obj)
        return bx1 >= x0 and bx0 <= x1 and by1 >= y0 and by0 <= y1

    # 1. TERRAIN & ROADS (Baked World Box UVs -> Fast 2-tap UV shader!)
    log("[CLEAN_60FPS] Step 1/3: Building TerrainRoads...")
    terrain_src = col_meshes("01_Terrain") + [o for o in col_meshes("05_River_Bridge") if "Embankment" in o.name]
    terrain_objs = vs_mod.copy_and_bake_objects(terrain_src, stage, join_by_prefix="VS_Konoha_TerrainRoads")
    for o in terrain_objs:
        bake_world_box_uvs(o, manifest)
    vs_mod.export_collection_fbx(terrain_objs, os.path.join(OUT_DIR, "VS_Konoha_TerrainRoads.fbx"))
    log("[CLEAN_60FPS] Step 1/3 DONE!")

    # 2. ARCHITECTURE (Fast bucketed decimation — 3 Decimate calls instead of 200! — + Ichiraku Noren `一楽ラーメン` + World Box UVs!)
    log("[CLEAN_60FPS] Step 2/3: Building Architecture...")
    arch_src = []
    for o in col_meshes("04_Hokage_Building") + col_meshes("05_River_Bridge"):
        if "Water" not in o.name and "Embankment" not in o.name:
            arch_src.append(o)
    for o in col_meshes("03_Houses") + col_meshes("35_Surface_Detail"):
        if "Schist" in o.name or "Canyon" in o.name or "Rock" in o.name:
            continue
        if in_box(o, -82, 82, -172, 62) or "Ichiraku" in o.name or "Gate" in o.name:
            arch_src.append(o)

    def join_and_decimate(src_list, name, dec_ratio=None):
        if not src_list:
            return None
        objs = vs_mod.copy_and_bake_objects(src_list, stage, join_by_prefix=name)
        o = objs[0]
        if dec_ratio is not None and len(o.data.polygons) > 2500:
            before = len(o.data.polygons)
            mod = o.modifiers.new("Decimate", "DECIMATE")
            mod.decimate_type = 'COLLAPSE'
            mod.ratio = dec_ratio
            bpy.context.view_layer.objects.active = o
            o.select_set(True)
            bpy.ops.object.modifier_apply(modifier="Decimate")
            o.select_set(False)
            log(f"  [DECIMATE] {name}: {before} -> {len(o.data.polygons)} polys (ratio={dec_ratio})")
        return o

    # Split into Ichiraku (100% full detail!), Hero Landmarks (0.72), North BG (0.50), South BG (0.50)
    ichiraku_src = [o for o in arch_src if "ichiraku" in o.name.lower()]
    hero_src = [o for o in arch_src if o not in ichiraku_src and any(k in o.name.lower() for k in ("hokage", "bridge", "gate"))]
    rest_north = [o for o in arch_src if o not in ichiraku_src and o not in hero_src and vs_mod.bbox_center(o).y >= -52.0]
    rest_south = [o for o in arch_src if o not in ichiraku_src and o not in hero_src and vs_mod.bbox_center(o).y < -52.0]

    o_ichi = join_and_decimate(ichiraku_src, "VS_Konoha_IchirakuHero", None)
    o_hero = join_and_decimate(hero_src, "VS_Konoha_Landmarks", 0.72)
    o_nbg = join_and_decimate(rest_north, "VS_Konoha_HousesNorth", 0.50)
    o_sbg = join_and_decimate(rest_south, "VS_Konoha_HousesSouth", 0.50)

    # Merge North parts (Ichiraku + Landmarks + HousesNorth) into VS_Konoha_ArchNorth, keep South as VS_Konoha_ArchSouth
    north_parts = [o for o in (o_ichi, o_hero, o_nbg) if o is not None]
    if len(north_parts) > 1:
        bpy.ops.object.select_all(action='DESELECT')
        for o in north_parts: o.select_set(True)
        bpy.context.view_layer.objects.active = north_parts[0]
        bpy.ops.object.join()
        an_obj = bpy.context.view_layer.objects.active
        an_obj.name = "VS_Konoha_ArchNorth"
        an_obj.select_set(False)
    else:
        an_obj = north_parts[0]
        an_obj.name = "VS_Konoha_ArchNorth"

    arch_objs = [an_obj]
    if o_sbg is not None:
        o_sbg.name = "VS_Konoha_ArchSouth"
        arch_objs.append(o_sbg)

    for o in arch_objs:
        sh = replace_olive_spheres_with_alpha_shrubs(o)
        if sh > 0:
            log(f"  [ARCH] {o.name}: replaced {sh} olive spheres -> alpha shrubs!")
        if "ArchNorth" in o.name:
            upgrade_ichiraku_noren(o)
        bake_world_box_uvs(o, manifest)
    vs_mod.export_collection_fbx(arch_objs, os.path.join(OUT_DIR, "VS_Konoha_Architecture.fbx"))
    log("[CLEAN_60FPS] Step 2/3 DONE!")

    # 3. HERO STREET PROPS (All 24 planters -> Alpha-Card Shrubs + World Box UVs!)
    log("[CLEAN_60FPS] Step 3/3: Building HeroProps...")
    ground_objs = col_meshes("01_Terrain") + [o for o in col_meshes("05_River_Bridge") if "Bridge" in o.name]
    sample_z = vs_mod.build_ground_sampler(ground_objs)
    prop_objs = vs_mod.build_hero_street_dressing(stage, sample_z)
    for o in prop_objs:
        sh = replace_olive_spheres_with_alpha_shrubs(o)
        log(f"  [PROPS] {o.name}: replaced {sh} planter olive spheres -> lush alpha-card shrubs!")
        bake_world_box_uvs(o, manifest)
    vs_mod.export_collection_fbx(prop_objs, os.path.join(OUT_DIR, "VS_Konoha_HeroProps.fbx"))
    log("[CLEAN_60FPS] Step 3/3 DONE!")

    log("=== ZERO-ROUND-TRIP 60-FPS KONOHA EXPORT COMPLETE ===")


if __name__ == "__main__":
    main()
