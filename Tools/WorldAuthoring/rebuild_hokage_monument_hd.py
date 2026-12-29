"""
Monumental 3D 7-Hokage Rock Monument & Konoha Cliff Rebuild (Blender 5.2 — Art-Director Polish Pass)
====================================================================================================
Rebuilds `Assets/Game/VerticalSlice/Konoha/VS_Konoha_HokageCliff.fbx` AND
`Tools/ThreeLookDev/assets/Konoha_HokageMonument_HD.glb` with Storm 4 / Studio Pierrot monumentality:
  1. True 3D sculptural bas-relief busts of ALL 7 CANONICAL HOKAGES in exact Left -> Right order:
       1. Hashirama Senju  (X = -67.5) - Broad noble face, long straight hair, 3D carved Konoha headband
       2. Tobirama Senju   (X = -45.0) - Spiky crest, full wrap-around steel happuri, Konoha emblem
       3. Hiruzen Sarutobi (X = -22.5) - Shinobi hood, armor flaps, wisdom lines, pointed goatee
       4. Minato Namikaze  (X =   0.0) - Tall spiky crown, long jagged cheek bangs, Konoha headband
       5. Tsunade          (X = +22.5) - Parted sweeping hair, forehead Byakugo diamond (NO headband)
       6. Kakashi Hatake   (X = +45.0) - Equalized monumental scale! Swept spiky hair, tilted Konoha headband, lower mask
       7. Naruto Uzumaki   (X = +67.5) - Spiky hair, Konoha headband, 3 deep carved whiskers on BOTH cheeks
  2. Authentic Carved Sandstone Eyes & Relief Shading:
       - Subtle sculpted stone eye recesses (NO dark black dot eyes!), crisp brows/eyelids/noses/whiskers/Konoha symbols
       - Broad angular rock-hewn pillar niches & sculpted sandstone shoulder plinths fusing every head
         organically into the mountain cliff (zero floating heads or detached hair tips!)
  3. Giant Monolithic Stratified Terracotta Mountain Cliff (`sc = 0.019` macro rock strata — zero brick repetition!)
     with organic mossy rock crest + 210+ lush multi-tiered Konoha pine/oak trees & rim shrubs (no bare trunks!)
"""

import math
import os
import random
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler
from mathutils.bvhtree import BVHTree
from mathutils.noise import noise as perlin_noise

ROOT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CHAR_DIR = os.path.join(ROOT_DIR, "Assets", "Characters")
BLEND_KONOHA = os.path.join(ROOT_DIR, "Assets", "Map", "Authoring~", "build", "konoha-relief.blend")
VS_KONOHA_DIR = os.path.join(ROOT_DIR, "Assets", "Game", "VerticalSlice", "Konoha")
UNITY_TEX_DIR = os.path.join(ROOT_DIR, "Assets", "Game", "VerticalSlice", "Textures")
THREE_TEX_DIR = os.path.join(ROOT_DIR, "Tools", "ThreeLookDev", "assets", "textures")
THREE_OUT_DIR = os.path.join(ROOT_DIR, "Tools", "ThreeLookDev", "assets")
DOCS_DIR = os.path.join(ROOT_DIR, "Docs", "Hokage_Upgrade")

os.makedirs(DOCS_DIR, exist_ok=True)
os.makedirs(THREE_OUT_DIR, exist_ok=True)


def log(msg: str):
    print(msg, flush=True)


# ---------------------------------------------------------------------------
# 1. CLIFF CURVE & PROCEDURAL TERRAIN HEIGHT FUNCTIONS
# ---------------------------------------------------------------------------
def cliff_front_y(x: float) -> float:
    """Gentle concave Konoha amphitheater cliff face behind Hokage Mansion (Mansion back Y=47.3)."""
    return 54.0 + 0.00118 * (x * x)


def cliff_crest_z(x: float) -> float:
    """Natural organic mountain crest silhouette (undulating 75..81m across monument, sloping naturally down flanks)."""
    ax = abs(x)
    if ax <= 78.0:
        base = 76.2 + 2.6 * math.cos(x * 0.030) + 1.8 * math.sin(x * 0.082 + 0.6)
    else:
        t = min(1.0, (ax - 78.0) / 56.0)
        smooth_t = t * t * (3.0 - 2.0 * t)
        edge_z = 76.2 + 2.6 * math.cos(78.0 * 0.030) + 1.8 * math.sin((78.0 if x > 0 else -78.0) * 0.082 + 0.6)
        base = edge_z * (1.0 - smooth_t) + 32.0 * smooth_t
    n = perlin_noise(Vector((x * 0.040, 1.7, 0.4)))
    return base + n * 3.4


def cliff_surface_noise(x: float, z: float) -> float:
    """Grand monumental geological cliff strata + diagonal fractured rock ribs (true mountain scale)."""
    strata = (
        math.sin(z * 0.24 + 0.70 * perlin_noise(Vector((x * 0.022, z * 0.022, 1.1)))) * 1.95
        + math.sin(z * 0.62 + 0.45 * perlin_noise(Vector((x * 0.045, z * 0.035, 2.3)))) * 0.68
    )
    buttress = perlin_noise(Vector((x * 0.038, z * 0.016, 3.7))) * 4.2
    crag = perlin_noise(Vector((x * 0.11, z * 0.085, 5.2))) * 1.05
    return strata + buttress + crag


# ---------------------------------------------------------------------------
# 2. AUTHENTIC CARVED SANDSTONE VERTEX COLORS & MICRO-SCULPT RELIEF
# ---------------------------------------------------------------------------
def get_carved_stone_style(char_name: str, part_kind: str, tile):
    """
    Authentic Mount Rushmore / Naruto Storm 4 chiseled sandstone tonal range:
    Natural carved stone eye recesses (NOT dark black dots!), crisp eyebrows/eyelids/noses,
    and unmistakably engraved Konoha emblems, Byakugo diamond, wrinkles & 3 Naruto whiskers!
    """
    if part_kind == "hair":
        return ((0.79, 0.75, 0.72), 0.94, 0.0)
    if part_kind == "beard":
        return ((0.94, 0.90, 0.85), 0.96, -0.0020)

    if part_kind in ("headband", "helmet"):
        if tile == (3, 2):
            return ((0.42, 0.31, 0.24), 0.60, -0.0012)  # Crisp chiseled Konoha Leaf emblem!
        if tile in ((0, 2), (1, 2)):
            return ((0.97, 0.93, 0.87), 0.98, -0.0005)  # Forehead plate / Tobirama happuri / Hiruzen flaps
        if tile in ((7, 2), (0, 3), (2, 4), (3, 4)):
            return ((0.83, 0.77, 0.71), 0.91, 0.0)      # Cloth band / Hiruzen hood
        return ((0.89, 0.84, 0.78), 0.93, 0.0)

    if char_name == "Kakashi":
        if tile == (4, 7):
            return ((0.65, 0.60, 0.57), 0.86, -0.0014)  # Smooth chiseled lower face mask
        if tile == (3, 2):
            return ((0.58, 0.48, 0.42), 0.78, -0.0018)  # Upper mask seam / nose bridge fold

    if tile in ((1, 0), (0, 0), (2, 0)):
        return ((1.00, 0.97, 0.92), 1.00, 0.0)          # Warm sunlit carved sandstone face
    if tile == (7, 1):
        return ((1.04, 1.00, 0.95), 1.00, -0.0065)      # Bold sunlit carved nose ridge!
    if tile == (2, 1):
        # Eye Sclera -> Recessed smooth carved stone eye socket (matches stone naturally!)
        return ((0.94, 0.90, 0.84), 0.96, -0.0004)
    if tile in ((3, 1), (6, 6)):
        # Eye Iris -> AUTHENTIC CHISELED STONE RECESS (stone-colored relief, NEVER black doll dots!)
        return ((0.55, 0.48, 0.43), 0.74, -0.0010)
    if tile == (7, 0):
        # Eyebrows -> Bold carved sandstone brow ridge/shadow!
        return ((0.39, 0.31, 0.26), 0.68, -0.0028)
    if tile == (0, 1):
        # Upper Eyelid Crease & Naruto's 3 Iconic Cheek Whiskers -> crisp carved stone groove!
        if char_name == "Naruto":
            return ((0.46, 0.35, 0.27), 0.64, -0.0024)
        return ((0.50, 0.39, 0.32), 0.68, -0.0024)
    if tile == (3, 0):
        # Nose line / Hiruzen's wisdom wrinkles -> crisp carved stone groove!
        return ((0.56, 0.45, 0.37), 0.74, -0.0020)
    if tile in ((5, 1), (6, 1), (4, 1)):
        # Mouth / lips -> crisp carved stone mouth shadow!
        return ((0.47, 0.37, 0.32), 0.72, -0.0030)
    if tile == (0, 4):
        # Tobirama cheek markings -> subtle chiseled stone groove!
        return ((0.52, 0.41, 0.34), 0.74, -0.0024)
    if tile == (0, 5):
        # Tsunade forehead Byakugo diamond -> crisp chiseled stone diamond!
        return ((0.45, 0.34, 0.27), 0.64, -0.0028)

    return ((0.96, 0.92, 0.86), 0.96, 0.0)


def sculpt_face(bm, tiles, center, height):
    """Shape the stone under the existing facial features, then refit their thin mesh strips."""
    skin = [f for f in bm.faces if tiles[f] == (1, 0)]
    if not skin:
        raise ValueError("Missing face surface in the character atlas")
    bm.verts.index_update()
    polygons = [[v.index for v in f.verts] for f in skin]
    original = BVHTree.FromPolygons([v.co for v in bm.verts], polygons)

    # The original eyes sit about 39% of the way up from the chin. Work in
    # head heights so the nose and brow stay aligned across different rigs.
    for v in {v for f in skin for v in f.verts}:
        p = (v.co - center) / height
        if p.y > -0.16:
            continue
        x, z = abs(p.x), p.z
        def profile(cx, cz, width, length):
            return math.exp(-((x - cx) / width)**2 - ((z - cz) / length)**2)
        bridge = 0.048 * profile(0, -0.165, 0.043, 0.116)
        tip = 0.048 * profile(0, -0.228, 0.062, 0.038)
        sockets = 0.030 * profile(0.147, -0.114, 0.092, 0.047)
        brow = 0.032 * profile(0.14, -0.048 + 0.18 * x, 0.130, 0.043)
        cheek = 0.017 * profile(0.18, -0.206, 0.090, 0.050)
        v.co.y -= height * (bridge + tip + brow + cheek - sockets)

    # Project onto the same triangles used by the face. Preserve depth order
    # between the stone eyeball, iris, lids and brow at oblique camera angles.
    surface = BVHTree.FromPolygons([v.co for v in bm.verts], polygons)
    layers = {(2, 1): 0.005, (3, 1): 0.011, (6, 6): 0.011,
              (0, 1): 0.016, (3, 0): 0.013, (7, 0): 0.014, (0, 4): 0.010,
              (4, 1): 0.006, (5, 1): 0.010, (6, 1): 0.015, (0, 5): 0.012}
    widths = {(7, 0): 1.85, (0, 1): 1.55, (3, 0): 1.65,
              (5, 1): 1.65, (6, 1): 2.25}
    original_z = {v: v.co.z for v in bm.verts}
    for v in bm.verts:
        tile = tiles[v.link_faces[0]] if v.link_faces else None
        if tile not in layers or v.co.y >= center.y:
            continue
        # The ribbon meshes use vertical edges across their width. Widen
        # around their local midline so both ends retain the source taper.
        if tile in widths:
            across = [original_z[e.other_vert(v)] for e in v.link_edges
                      if abs(e.other_vert(v).co.x - v.co.x) < 1e-6]
            if across:
                v.co.z += (v.co.z - sum(across) / len(across)) * (widths[tile] - 1) * 0.5
        origin = Vector((v.co.x, center.y - height, v.co.z))
        direction = Vector((0, 1, 0))
        hit = surface.ray_cast(origin, direction, height)[0]
        if hit is not None:
            # Wrinkles and cheek markings include narrow, closed ridges.
            # Keep their cross section instead of collapsing both sides onto
            # the same projected plane.
            if tile in ((3, 0), (0, 1), (0, 4), (0, 5)):
                old_hit = original.ray_cast(origin, direction, height)[0]
                if old_hit is not None:
                    v.co.y += hit.y - old_hit.y - height * 0.004
                    continue
            v.co.y = hit.y - height * layers[tile]


def extract_clean_konoha_headband_mesh(src_blend: str):
    """Extract Minato's clean 3D Konoha headband & standalone Leaf emblem in local centered coords."""
    with bpy.data.libraries.load(src_blend, link=False) as (data_from, data_to):
        data_to.objects = ["Gear_LOD0", "Face_LOD0"]

    gear, face = data_to.objects[0], data_to.objects[1]
    bm = bmesh.new()
    bm.from_mesh(gear.data)

    to_del = [f for f in bm.faces if f.calc_center_median().z < 1.54 or f.calc_center_median().y > 0.115]
    if to_del:
        bmesh.ops.delete(bm, geom=to_del, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context='VERTS')

    f_pts = [Vector(co) for co in face.bound_box]
    f_c = Vector((0.5 * (min(p.x for p in f_pts) + max(p.x for p in f_pts)),
                  0.5 * (min(p.y for p in f_pts) + max(p.y for p in f_pts)),
                  0.5 * (min(p.z for p in f_pts) + max(p.z for p in f_pts))))
    f_h = max(p.z for p in f_pts) - min(p.z for p in f_pts)

    bm_emb = bm.copy()
    emb_uv = bm_emb.loops.layers.uv.active
    del_non = []
    for f in bm_emb.faces:
        u = sum(l[emb_uv].uv.x for l in f.loops) / len(f.loops)
        v = sum(l[emb_uv].uv.y for l in f.loops) / len(f.loops)
        if (int(min(7, max(0, u * 8))), int(min(7, max(0, (1.0 - v) * 8)))) != (3, 2):
            del_non.append(f)
    if del_non:
        bmesh.ops.delete(bm_emb, geom=del_non, context='FACES')
    loose_e = [v for v in bm_emb.verts if not v.link_faces]
    if loose_e:
        bmesh.ops.delete(bm_emb, geom=loose_e, context='VERTS')

    for v in bm.verts:
        v.co = (v.co - f_c) / f_h

    if len(bm_emb.verts) > 0:
        ec = sum((v.co for v in bm_emb.verts), Vector((0, 0, 0))) / len(bm_emb.verts)
        for v in bm_emb.verts:
            v.co -= ec

    hb_mesh = bpy.data.meshes.new("_SharedKonohaHeadband")
    bm.to_mesh(hb_mesh)
    bm.free()
    emb_mesh = bpy.data.meshes.new("_SharedKonohaEmblem")
    bm_emb.to_mesh(emb_mesh)
    bm_emb.free()

    bpy.data.objects.remove(gear, do_unlink=True)
    bpy.data.objects.remove(face, do_unlink=True)
    return hb_mesh, emb_mesh


def build_single_hokage_bust(char_name: str, slot_x: float, yaw_deg: float, relief_mat, shared_hb, shared_emb, target_col):
    bp = os.path.join(CHAR_DIR, char_name, "Authoring~", f"{char_name}.blend")
    want = ["Face_LOD0"]
    if char_name == "Hiruzen":
        want += ["Helmet_LOD0", "Beard_LOD0", "Gear_LOD0"]
    elif char_name == "Kakashi":
        want += ["Crown_LOD0", "Band_LOD0"]
    elif char_name in ("Tobirama", "Minato", "Naruto"):
        want += ["Crown_LOD0", "Gear_LOD0"]
    else:
        want += ["Crown_LOD0"]

    with bpy.data.libraries.load(bp, link=False) as (data_from, data_to):
        data_to.objects = [n for n in want if n in data_from.objects]

    loaded = {o.name: o for o in data_to.objects if o is not None}
    face_obj = loaded["Face_LOD0"]

    # Measure TRUE CRANIUM HEIGHT (exclude Kakashi's lower neck vertices z < 1.46 so ALL 7 heads have IDENTICAL monumental scale!)
    bm_meas = bmesh.new()
    bm_meas.from_mesh(face_obj.data)
    uv_m = bm_meas.loops.layers.uv.active
    head_zs = []
    head_xs = []
    head_ys = []
    for f in bm_meas.faces:
        c = f.calc_center_median()
        # Exclude Kakashi's lower neck cylinder below chin (z < 1.465) from head-height measurement!
        if char_name == "Kakashi" and c.z < 1.465:
            continue
        for v in f.verts:
            head_xs.append(v.co.x)
            head_ys.append(v.co.y)
            head_zs.append(v.co.z)
    bm_meas.free()

    fz0, fz1 = min(head_zs), max(head_zs)
    face_center = Vector((
        0.5 * (min(head_xs) + max(head_xs)),
        0.5 * (min(head_ys) + max(head_ys)),
        0.5 * (fz0 + fz1),
    ))
    face_h = max(0.18, fz1 - fz0)

    combined_bm = bmesh.new()
    col_layer = combined_bm.loops.layers.color.new("Col")

    def append_part(src_mesh, part_kind: str, filter_fn=None, transform_mat=None):
        bm = bmesh.new()
        bm.from_mesh(src_mesh)
        uv = bm.loops.layers.uv.active
        if transform_mat is not None:
            bmesh.ops.transform(bm, matrix=transform_mat, verts=bm.verts)

        if filter_fn is not None:
            to_del = []
            for f in bm.faces:
                u = sum(l[uv].uv.x for l in f.loops) / len(f.loops) if uv else 0.0
                v = sum(l[uv].uv.y for l in f.loops) / len(f.loops) if uv else 0.0
                tx = int(min(7, max(0, u * 8)))
                ty = int(min(7, max(0, (1.0 - v) * 8)))
                if not filter_fn(f, (tx, ty)):
                    to_del.append(f)
            if to_del:
                bmesh.ops.delete(bm, geom=to_del, context='FACES')
            loose = [v for v in bm.verts if not v.link_faces]
            if loose:
                bmesh.ops.delete(bm, geom=loose, context='VERTS')

        face_styles = {}
        tiles = {}
        vert_dy = {}
        for f in bm.faces:
            u = sum(l[uv].uv.x for l in f.loops) / len(f.loops) if uv else 0.0
            v = sum(l[uv].uv.y for l in f.loops) / len(f.loops) if uv else 0.0
            tx = int(min(7, max(0, u * 8)))
            ty = int(min(7, max(0, (1.0 - v) * 8)))
            rgb, ao, dy = get_carved_stone_style(char_name, part_kind, (tx, ty))
            tiles[f] = (tx, ty)
            face_styles[f] = (rgb, ao)
            if abs(dy) > 1e-6:
                for vtx in f.verts:
                    if vtx not in vert_dy or abs(dy) > abs(vert_dy[vtx]):
                        vert_dy[vtx] = dy

        for vtx, dy in vert_dy.items():
            vtx.co.y += dy
        if part_kind == "face":
            sculpt_face(bm, tiles, face_center, face_h)

        # Tuck loose lower hair strands smoothly backward into cliff rock (ZERO floating spiky hair shadows!)
        if part_kind == "hair" and char_name in ("Hashirama", "Tsunade"):
            z_cut_start = fz0 + 0.015
            z_cut_end = fz0 - 0.095
            for vtx in bm.verts:
                if vtx.co.z < z_cut_start:
                    t = min(1.0, (z_cut_start - vtx.co.z) / max(0.01, z_cut_start - z_cut_end))
                    vtx.co.y += 0.085 * t * t
                    # Pull wildly flaring outer tips inward slightly on Tsunade so hair frames chin cleanly!
                    if char_name == "Tsunade" and abs(vtx.co.x - face_center.x) > 0.11:
                        vtx.co.x = face_center.x + (vtx.co.x - face_center.x) * (1.0 - 0.28 * t)

        bm.normal_update()
        vmap = {vtx: combined_bm.verts.new(vtx.co) for vtx in bm.verts}
        detail_faces = []
        for f in bm.faces:
            rgb, ao = face_styles[f]
            try:
                nf = combined_bm.faces.new([vmap[vtx] for vtx in f.verts])
            except ValueError:
                continue
            nf.smooth = True
            if part_kind == "face" and tiles[f] not in ((0, 0), (1, 0), (2, 0)) and len(nf.verts) > 3:
                detail_faces.append(nf)
            fc = f.calc_center_median()
            rel_z = (fc.z - face_center.z) / face_h
            back_fade = 1.0 - 0.16 * max(0.0, min(1.0, (fc.y - face_center.y + 0.01) / 0.12))
            chin_ao = 0.86 if (part_kind == "face" and rel_z < -0.36 and f.normal.z < -0.25) else 1.0
            final_ao = max(0.48, min(1.0, ao * back_fade * chin_ao))
            c4 = (
                max(0.24, min(1.0, rgb[0] * back_fade)),
                max(0.18, min(1.0, rgb[1] * back_fade)),
                max(0.14, min(1.0, rgb[2] * back_fade)),
                final_ao,
            )
            for l in nf.loops:
                l[col_layer] = c4
        # Split non-planar quads on the fitted strips before Unity's FBX importer
        # can reject a folded quad and leave a gap in the engraving.
        if detail_faces:
            bmesh.ops.triangulate(combined_bm, faces=detail_faces, quad_method='BEAUTY')
        bm.free()

    # 1) Face_LOD0 (for Kakashi, clip thin neck cylinder cleanly at z >= 1.450 so sculpted rock plinth blends smoothly!)
    if char_name == "Kakashi":
        def visible_above_mask(f, tile):
            c = f.calc_center_median()
            # The tilted band covers the left eye. Its raised eyelid and iris
            # would otherwise show through the lower edge of the stone band.
            covered_eye = c.x > 0 and tile in ((2, 1), (3, 1), (0, 1), (7, 0), (3, 0))
            return c.z >= 1.450 and not covered_eye
        append_part(face_obj.data, "face", filter_fn=visible_above_mask)
    else:
        append_part(face_obj.data, "face")

    # 2) Hair (Crown_LOD0)
    if "Crown_LOD0" in loaded:
        if char_name == "Hashirama":
            append_part(loaded["Crown_LOD0"].data, "hair", filter_fn=lambda f, t: f.calc_center_median().z >= fz0 - 0.085)
        elif char_name == "Tsunade":
            append_part(loaded["Crown_LOD0"].data, "hair",
                        filter_fn=lambda f, t: f.calc_center_median().z >= fz0 - 0.075 and abs(f.calc_center_median().x - face_center.x) < 0.165)
        else:
            append_part(loaded["Crown_LOD0"].data, "hair")

    # 3) Helmet & Goatee Beard (Hiruzen)
    if "Helmet_LOD0" in loaded:
        append_part(loaded["Helmet_LOD0"].data, "helmet")
    if "Beard_LOD0" in loaded:
        append_part(loaded["Beard_LOD0"].data, "beard")

    # 4) Headband / Happuri
    if "Gear_LOD0" in loaded:
        if char_name == "Tobirama":
            append_part(loaded["Gear_LOD0"].data, "headband")
        elif char_name == "Hiruzen":
            append_part(loaded["Gear_LOD0"].data, "headband",
                        filter_fn=lambda f, t: f.calc_center_median().z > 1.44 and f.calc_center_median().y < 0.085)
        elif char_name == "Minato":
            append_part(loaded["Gear_LOD0"].data, "headband",
                        filter_fn=lambda f, t: f.calc_center_median().z > 1.54 and f.calc_center_median().y < 0.115)
        elif char_name == "Naruto":
            append_part(loaded["Gear_LOD0"].data, "headband",
                        filter_fn=lambda f, t: f.calc_center_median().z > 1.44 and f.calc_center_median().y < 0.105)

    # 5) Kakashi Tilted Headband w/ Canonical Konoha Leaf Emblem!
    if "Band_LOD0" in loaded:
        band_obj = loaded["Band_LOD0"]
        bm_tmp = bmesh.new()
        bm_tmp.from_mesh(band_obj.data)
        uv_tmp = bm_tmp.loops.layers.uv.active
        kanji_pts = []
        for f in bm_tmp.faces:
            u = sum(l[uv_tmp].uv.x for l in f.loops) / len(f.loops)
            v = sum(l[uv_tmp].uv.y for l in f.loops) / len(f.loops)
            if (int(min(7, max(0, u * 8))), int(min(7, max(0, (1.0 - v) * 8)))) == (3, 2):
                kanji_pts.append(f.calc_center_median())
        bm_tmp.free()

        append_part(band_obj.data, "headband", filter_fn=lambda f, t: t != (3, 2))
        if kanji_pts and shared_emb is not None:
            k_center = sum(kanji_pts, Vector((0, 0, 0))) / len(kanji_pts)
            tilt_mat = (
                Matrix.Translation(k_center + Vector((0.0, -0.0022, 0.0)))
                @ Euler((0.0, math.radians(17.5), 0.0), 'XYZ').to_matrix().to_4x4()
                @ Matrix.Scale(1.05, 4)
            )
            append_part(shared_emb, "headband", transform_mat=tilt_mat)

    # 6) Hashirama Canonical Konoha Forehead Protector (fitted cleanly & snugly!)
    if char_name == "Hashirama" and shared_hb is not None:
        hb_mat = (
            Matrix.Translation(face_center + Vector((0.0, -0.008, -0.004)))
            @ Matrix.Diagonal((face_h * 1.05, face_h * 1.02, face_h * 1.00, 1.0))
        )
        append_part(shared_hb, "headband", transform_mat=hb_mat)

    # Geometric Cavity AO pass
    combined_bm.normal_update()
    for f in combined_bm.faces:
        n = f.normal
        overhang_ao = 0.84 + 0.16 * max(0.0, min(1.0, n.z * 0.5 + 0.5))
        concavity = 0.0
        adj = 0
        fc = f.calc_center_median()
        for e in f.edges:
            for nf in e.link_faces:
                if nf is f:
                    continue
                d = (nf.calc_center_median() - fc).normalized()
                c_dot = d.dot(n)
                if c_dot > 0.02:
                    concavity += c_dot
                adj += 1
        crevice = max(0.72, 1.0 - (concavity / max(1, adj)) * 1.35)
        for l in f.loops:
            old = l[col_layer]
            l[col_layer] = (
                old[0] * (0.88 + 0.12 * crevice),
                old[1] * (0.86 + 0.14 * crevice),
                old[2] * (0.84 + 0.16 * crevice),
                max(0.48, min(1.0, old[3] * overhang_ao * crevice)),
            )

    # Keep the skyline and face heights fixed, giving the profiles more depth.
    target_face_h = 17.2
    scale_u = target_face_h / face_h
    depth_squash = 0.90
    for v in combined_bm.verts:
        p = v.co - face_center
        v.co = Vector((p.x * scale_u, p.y * scale_u * depth_squash, p.z * scale_u))

    # Build BROAD CARVED SANDSTONE ROCK MANTLE / NICHE PILLAR fusing each bust organically into the mountain!
    # (Eliminates "detached head on wall" look -> authentic Mount Rushmore sculpted cliff stone!)
    mantle_bm = bmesh.new()
    bmesh.ops.create_cone(
        mantle_bm,
        cap_ends=True,
        cap_tris=False,
        segments=24,
        radius1=10.6,  # Wide rock-hewn cliff shoulder plinth merging seamlessly into lower strata!
        radius2=7.8,   # Solid stone anchor hugging right behind cheeks, jaw, ears & back of hair!
        depth=22.0,
    )
    for v in mantle_bm.verts:
        # Position behind ear/jaw plane and extending down into sculpted cliff buttress
        v.co.y = v.co.y * 0.65 + 4.4
        v.co.z -= 5.8
        # Sculpt chiseled angular sandstone rock strata on the collar/shoulder buttress
        n1 = perlin_noise(Vector((v.co.x * 0.14 + slot_x * 0.12, v.co.y * 0.14, v.co.z * 0.16)))
        n2 = math.sin(v.co.z * 0.35 + slot_x * 0.05) * 0.72
        v.co.x += n1 * 1.45
        v.co.y += (n1 * 1.15 + n2)
        if v.co.z < -8.0:
            # Flare bottom smoothly backward into the lower sandstone mountain cliff
            v.co.y += (-8.0 - v.co.z) * 0.38
        # Never poke in front of the face!
        if v.co.z > -6.5 and abs(v.co.x) < 7.2:
            v.co.y = max(v.co.y, 1.4)

    mantle_vmap = {v: combined_bm.verts.new(v.co) for v in mantle_bm.verts}
    for pf in mantle_bm.faces:
        try:
            nf = combined_bm.faces.new([mantle_vmap[v] for v in pf.verts])
        except ValueError:
            continue
        nf.smooth = False  # Bold angular chiseled stone rock facets!
        fc = nf.calc_center_median()
        shade = 0.86 if fc.z > -5.0 and fc.y < 3.0 else 0.96
        for l in nf.loops:
            l[col_layer] = (shade, shade * 0.96, shade * 0.91, 0.92)
    mantle_bm.free()

    # Embed back of head & rock mantle cleanly into the curved Konoha cliff face!
    world_pos = Vector((slot_x, cliff_front_y(slot_x) - 0.45, 57.6))
    xform = Matrix.Translation(world_pos) @ Euler((0.0, 0.0, math.radians(yaw_deg)), 'XYZ').to_matrix().to_4x4()
    bmesh.ops.transform(combined_bm, matrix=xform, verts=combined_bm.verts)
    combined_bm.normal_update()

    me = bpy.data.meshes.new(f"HokageBust_{char_name}")
    combined_bm.to_mesh(me)
    combined_bm.free()
    me.materials.append(relief_mat)

    obj = bpy.data.objects.new(f"HokageBust_{char_name}", me)
    target_col.objects.link(obj)
    for o in loaded.values():
        bpy.data.objects.remove(o, do_unlink=True)

    pts = [Vector(co) for co in obj.bound_box]
    log(f"[HOKAGE_SCULPT] {char_name:10s} @ X={slot_x:+6.1f} (yaw={yaw_deg:+5.1f}deg): "
        f"{len(me.polygons):5d} polys | Z={min(p.z for p in pts):.1f}..{max(p.z for p in pts):.1f}m | Y_front={min(p.y for p in pts):.1f}m")
    return obj


# ---------------------------------------------------------------------------
# 3. MONOLITHIC CURVED TERRACOTTA KONOHA MOUNTAIN CLIFF + ORGANIC MOSSY CROWN
# ---------------------------------------------------------------------------
def build_monolithic_konoha_cliff(cliff_mat, grass_mat, target_col):
    bm = bmesh.new()
    nx, nz_front, ny_top = 193, 70, 14
    xs = [-134.0 + (254.0 * i / (nx - 1)) for i in range(nx)]
    rows = []
    for x in xs:
        col_verts = []
        fy = cliff_front_y(x)
        cz = cliff_crest_z(x)
        in_monument = max(0.0, 1.0 - max(0.0, abs(x) - 75.0) / 14.0)
        # Sculpted cliff pilasters rising naturally BETWEEN the 7 Hokages!
        pilaster = math.cos((x / 22.5) * 2.0 * math.pi + math.pi) * 0.5 + 0.5

        for iz in range(nz_front):
            t = iz / (nz_front - 1)
            z = -5.0 + (cz + 5.0) * t
            batter = (1.0 - t) ** 1.60 * (-7.2)
            mansion_clear = max(0.0, 1.0 - max(0.0, abs(x) - 24.0) / 16.0)
            batter *= (1.0 - 0.55 * mansion_clear)

            # Sculptural rock niche hugging closely behind each Hokage bust + bold projecting pilasters between them!
            z_mon = math.exp(-((z - 57.5) / 14.8) ** 2) * in_monument
            niche_push = z_mon * (2.6 - 3.2 * pilaster)
            noise_amp = 1.0 - 0.45 * z_mon * (1.0 - 0.6 * pilaster)
            disp = cliff_surface_noise(x, z) * noise_amp

            # Monumental stepped sandstone ledge right under the 7 Hokages
            shelf = -2.0 * math.exp(-((z - 39.5) / 3.8) ** 2) * in_monument
            top_round = 3.8 * (t ** 7)

            y = fy + batter + niche_push + disp + shelf + top_round
            # A continuous, fluted rock mass under the jaw tapers into the
            # ledge. Keep it behind the chin even on the noisy outer bays.
            apron = math.exp(-((z - 46.0) / 6.4) ** 2) * in_monument
            y -= apron * (1.0 - pilaster**2) * (4.6 + 0.48 * math.cos(x * 1.45))
            clearance = 5.5 - 0.43 * (z - 46.0) + 0.35 * abs(disp)
            y += z_mon * max(0.0, fy - clearance - y) * min(1.0, max(0.0, (62.0 - z) / 8.0))
            if abs(x) < 26.5 and z < 34.0:
                y = max(y, 48.5)
            col_verts.append(bm.verts.new((x, y, z)))

        crest_v = col_verts[-1]
        for iy in range(1, ny_top + 1):
            ty = iy / ny_top
            y = crest_v.co.y + ty * (162.0 - crest_v.co.y)
            hill = math.sin(ty * math.pi * 0.85) * (10.5 + 3.5 * math.cos(x * 0.038))
            hill += perlin_noise(Vector((x * 0.032, y * 0.032, 7.1))) * 4.2
            back_drop = -24.0 * max(0.0, (ty - 0.72) / 0.28) ** 2
            col_verts.append(bm.verts.new((x, y, cz + hill + back_drop)))
        rows.append(col_verts)

    for ix in range(nx - 1):
        for ir in range(len(rows[0]) - 1):
            f = bm.faces.new((rows[ix][ir], rows[ix + 1][ir], rows[ix + 1][ir + 1], rows[ix][ir + 1]))
            # Grass spills slightly over the rounded brow ledge for organic green-to-rock transition!
            f.material_index = 1 if ir >= nz_front - 1 else 0
            f.smooth = True

    bm.normal_update()
    col_layer = bm.loops.layers.color.new("Col")
    for f in bm.faces:
        for l in f.loops:
            l[col_layer] = (1.0, 1.0, 1.0, 1.0)

    me = bpy.data.meshes.new("Konoha_Monolith_Cliff")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(cliff_mat)
    me.materials.append(grass_mat)

    obj = bpy.data.objects.new("Konoha_Monolith_Cliff", me)
    target_col.objects.link(obj)
    log(f"[CLIFF_BUILD] Konoha_Monolith_Cliff: {len(me.polygons)} polys")
    return obj


# ---------------------------------------------------------------------------
# 4. LUSH MULTI-TIERED GREEN KONOHA PINE & OAK FOREST CROWN + RIM FOLIAGE!
# ---------------------------------------------------------------------------
def build_forested_mountain_crown_fast(cliff_obj, target_col):
    with bpy.data.libraries.load(BLEND_KONOHA, link=False) as (data_from, data_to):
        pines_avail = [n for n in data_from.objects if n.startswith("Pine_")][:4]
        oaks_avail = [n for n in data_from.objects if n.startswith("Oak_")][:4]
        data_to.objects = pines_avail + oaks_avail

    pine_objs = [o for o in data_to.objects if o and o.name.startswith("Pine_") and o.type == 'MESH']
    oak_objs = [o for o in data_to.objects if o and o.name.startswith("Oak_") and o.type == 'MESH']

    mat_list = []
    mat_idx_map = {}

    def get_mat_idx(m):
        if m is None:
            return 0
        key = m.name.split(".")[0]
        if key not in mat_idx_map:
            m.name = key
            mat_idx_map[key] = len(mat_list)
            mat_list.append(m)
        return mat_idx_map[key]

    def cache_template(src_obj):
        me = src_obj.data.copy()
        me.transform(src_obj.matrix_world)
        pts = [v.co for v in me.vertices]
        cx = 0.5 * (min(p.x for p in pts) + max(p.x for p in pts))
        cy = 0.5 * (min(p.y for p in pts) + max(p.y for p in pts))
        z0 = min(p.z for p in pts)
        me.transform(Matrix.Translation(Vector((-cx, -cy, -z0))))
        slot_remap = [get_mat_idx(m) for m in me.materials]
        verts = [v.co.copy() for v in me.vertices]
        uv_l = me.uv_layers.active
        polys = []
        for p in me.polygons:
            v_idx = list(p.vertices)
            uvs = [uv_l.data[li].uv.copy() for li in p.loop_indices] if uv_l else [(0.0, 0.0)] * len(v_idx)
            mi = slot_remap[p.material_index] if p.material_index < len(slot_remap) else 0
            polys.append((v_idx, uvs, mi))
        bpy.data.meshes.remove(me)
        return (verts, polys)

    pine_tmpls = [cache_template(o) for o in pine_objs]
    oak_tmpls = [cache_template(o) for o in oak_objs]
    for o in pine_objs + oak_objs:
        bpy.data.objects.remove(o, do_unlink=True)

    bpy.context.view_layer.update()
    inv_cliff = cliff_obj.matrix_world.inverted()

    def ray_cliff_z(x, y):
        ok, loc, nrm, _ = cliff_obj.ray_cast(inv_cliff @ Vector((x, y, 130.0)), Vector((0.0, 0.0, -1.0)), distance=160.0)
        return ((cliff_obj.matrix_world @ loc).z, nrm.z) if ok else (None, 0.0)

    rng = random.Random(7007)
    placements = []

    # Row 0: Low overhanging emerald bush/canopy fringe RIGHT ALONG THE CLIFF RIM (hides bare trunks -> lush anime crest!)
    x = -120.0
    while x <= 108.0:
        jx = x + rng.uniform(-1.1, 1.1)
        y_off = rng.uniform(3.2, 6.2) if abs(jx) < 76.0 else rng.uniform(1.8, 5.8)
        # Sunk -3.4m so leafy green crown hugs right onto the rocky brow!
        placements.append((jx, cliff_front_y(jx) + y_off, rng.uniform(0.95, 1.35), rng.uniform(0, 6.283), False, -3.4))
        x += rng.uniform(3.2, 4.4)

    # Row 1: Front skyline tall pines & oaks right behind rim fringe (sunk -2.0m for lush grounded silhouette!)
    x = -118.0
    while x <= 106.0:
        jx = x + rng.uniform(-1.3, 1.3)
        y_off = rng.uniform(6.2, 12.5) if abs(jx) < 76.0 else rng.uniform(4.2, 10.5)
        placements.append((jx, cliff_front_y(jx) + y_off, rng.uniform(1.35, 2.05), rng.uniform(0, 6.283), rng.random() < 0.72, -2.0))
        x += rng.uniform(3.8, 5.0)

    # Row 2: Mid-ridge lush forest canopy
    x = -120.0
    while x <= 108.0:
        jx = x + rng.uniform(-1.8, 1.8)
        placements.append((jx, cliff_front_y(jx) + rng.uniform(14.0, 26.0), rng.uniform(1.65, 2.45), rng.uniform(0, 6.283), rng.random() < 0.68, -1.8))
        x += rng.uniform(5.0, 6.5)

    # Row 3: High backdrop mountain peak forest
    x = -112.0
    while x <= 100.0:
        jx = x + rng.uniform(-2.0, 2.0)
        placements.append((jx, cliff_front_y(jx) + rng.uniform(28.0, 46.0), rng.uniform(1.95, 2.85), rng.uniform(0, 6.283), rng.random() < 0.80, -1.5))
        x += rng.uniform(6.5, 8.5)

    # Row 4: Flanking mountain shoulder groves cascading gracefully down left & right cliffs!
    for side in (-1.0, 1.0):
        for _ in range(22):
            jx = side * rng.uniform(80.0, 114.0)
            placements.append((jx, cliff_front_y(jx) + rng.uniform(-2.0, 16.0), rng.uniform(1.15, 1.90), rng.uniform(0, 6.283), rng.random() < 0.62, -1.8))

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Col")
    planted = 0
    for tx, ty, sc, rot_z, is_pine, z_sink in placements:
        gz, nz = ray_cliff_z(tx, ty)
        if gz is None or nz < 0.24:
            continue
        tlist = pine_tmpls if (is_pine and pine_tmpls) else oak_tmpls
        if not tlist:
            continue
        t_verts, t_polys = rng.choice(tlist)
        mat = Matrix.Translation(Vector((tx, ty, gz + z_sink))) @ Matrix.Rotation(rot_z, 4, 'Z') @ Matrix.Scale(sc, 4)
        new_vs = [bm.verts.new(mat @ v) for v in t_verts]
        for v_idx, uvs, mi in t_polys:
            try:
                f = bm.faces.new([new_vs[i] for i in v_idx])
            except ValueError:
                continue
            f.material_index = mi
            f.smooth = True
            for l, uv_co in zip(f.loops, uvs):
                l[uv_layer].uv = uv_co
                l[col_layer] = (1.0, 1.0, 1.0, 1.0)
        planted += 1

    bm.normal_update()
    me = bpy.data.meshes.new("Konoha_CrownForest")
    bm.to_mesh(me)
    bm.free()
    for m in mat_list:
        me.materials.append(m)

    obj = bpy.data.objects.new("Konoha_CrownForest", me)
    target_col.objects.link(obj)
    log(f"[FOREST_CROWN] Planted {planted} lush Konoha pine, oak & rim-fringe trees ({len(me.polygons)} polys)!")
    return obj


# ---------------------------------------------------------------------------
# 5. EXPORT THREE.JS HD GLB (Hokage Mansion + Plaza + NEW 7-Hokage Monument!)
# ---------------------------------------------------------------------------
def export_threejs_hokage_glb(new_cliff_obj, mansion_objs, terrain_obj):
    def load_img(path, is_data=False):
        if not os.path.exists(path):
            return None
        img = bpy.data.images.load(path, check_existing=True)
        if is_data:
            img.colorspace_settings.name = "Non-Color"
        return img

    def make_glb_mat(name, tex_prefix, tint, rough=0.78, nrm_str=0.85, use_vcol=False, alpha_tex=None):
        mat = bpy.data.materials.new(name=f"GLB_{name}")
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.inputs["Roughness"].default_value = rough
        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

        if alpha_tex:
            img = load_img(os.path.join(VS_KONOHA_DIR, "Textures", alpha_tex), is_data=False)
            if img:
                t = nt.nodes.new("ShaderNodeTexImage")
                t.image = img
                mix = nt.nodes.new("ShaderNodeMix")
                mix.data_type = 'RGBA'
                mix.blend_type = 'MULTIPLY'
                mix.inputs[0].default_value = 1.0
                mix.inputs[7].default_value = (tint[0], tint[1], tint[2], 1.0)
                nt.links.new(t.outputs["Color"], mix.inputs[6])
                nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
                nt.links.new(t.outputs["Alpha"], bsdf.inputs["Alpha"])
                mat.blend_method = 'CLIP'
                mat.alpha_threshold = 0.36
            return mat

        alb = load_img(os.path.join(THREE_TEX_DIR, f"{tex_prefix}_Albedo.png"), is_data=False)
        nrm = load_img(os.path.join(THREE_TEX_DIR, f"{tex_prefix}_Normal.png"), is_data=True)
        base_out = None
        if alb:
            t = nt.nodes.new("ShaderNodeTexImage")
            t.image = alb
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = 'RGBA'
            mix.blend_type = 'MULTIPLY'
            mix.inputs[0].default_value = 1.0
            mix.inputs[7].default_value = (tint[0], tint[1], tint[2], 1.0)
            nt.links.new(t.outputs["Color"], mix.inputs[6])
            base_out = mix.outputs[2]
        if use_vcol and base_out is not None:
            vc = nt.nodes.new("ShaderNodeVertexColor")
            vc.layer_name = "Col"
            mix2 = nt.nodes.new("ShaderNodeMix")
            mix2.data_type = 'RGBA'
            mix2.blend_type = 'MULTIPLY'
            mix2.inputs[0].default_value = 1.0
            nt.links.new(base_out, mix2.inputs[6])
            nt.links.new(vc.outputs["Color"], mix2.inputs[7])
            nt.links.new(mix2.outputs[2], bsdf.inputs["Base Color"])
        elif base_out is not None:
            nt.links.new(base_out, bsdf.inputs["Base Color"])
        else:
            bsdf.inputs["Base Color"].default_value = (tint[0], tint[1], tint[2], 1.0)

        if nrm:
            tn = nt.nodes.new("ShaderNodeTexImage")
            tn.image = nrm
            nmap = nt.nodes.new("ShaderNodeNormalMap")
            nmap.inputs["Strength"].default_value = nrm_str
            nt.links.new(tn.outputs["Color"], nmap.inputs["Color"])
            nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
        return mat

    # MONUMENTAL CLIFF SCALE: sc = 0.019 (huge 50m geological strata — ZERO brick-wall repetition!)
    mat_cache = {
        "Relief • weathered gold sandstone": (make_glb_mat("HokageRelief", "VS_HokageSandstone", (1.02, 0.98, 0.92), 0.78, 0.42, use_vcol=True), 0.048),
        "Mat_cliff_rock":     (make_glb_mat("CliffRock", "VS_CliffRockMoss", (0.98, 0.94, 0.88), 0.84, 0.90), 0.019),
        "Mat_Ground_Grass":   (make_glb_mat("GrassCrown", "VS_MeadowGrass", (0.78, 0.92, 0.72), 0.88, 0.55), 0.12),
        "Nature_bark_76533a": (make_glb_mat("PineBark", "VS_TreeBark", (0.86, 0.80, 0.74), 0.86, 0.80), 0.45),
        "Canopy_pine0":       (make_glb_mat("Pine0", None, (0.84, 0.96, 0.82), 0.85, 0.0, alpha_tex="pine0.png"), None),
        "Canopy_pine1":       (make_glb_mat("Pine1", None, (0.82, 0.94, 0.80), 0.85, 0.0, alpha_tex="pine1.png"), None),
        "Canopy_oak0":        (make_glb_mat("Oak0",  None, (0.92, 1.00, 0.84), 0.85, 0.0, alpha_tex="oak0.png"), None),
        "Canopy_oak1":        (make_glb_mat("Oak1",  None, (0.90, 0.98, 0.82), 0.85, 0.0, alpha_tex="oak1.png"), None),
        "Mat_Hokage_Red":     (make_glb_mat("HokageRed", "VS_PlasterWall", (0.86, 0.22, 0.17), 0.76, 0.45), 0.26),
        "Mat_Hokage_Roof":    (make_glb_mat("HokageRoof", "VS_RoofTile", (0.76, 0.84, 0.90), 0.48, 0.90), 0.34),
        "Mat_Hokage_Trim":    (make_glb_mat("HokageTrim", "VS_PlasterWall", (0.98, 0.95, 0.89), 0.75, 0.40), 0.26),
        "Mat_Hokage_Stack":   (make_glb_mat("HokageStack", "VS_PlasterWall", (0.92, 0.89, 0.82), 0.78, 0.40), 0.26),
        "Mat_Emblem_Red":     (make_glb_mat("EmblemRed", "VS_PlasterWall", (0.90, 0.16, 0.14), 0.65, 0.30), 0.28),
        "Mat_Emblem_Rim":     (make_glb_mat("EmblemRim", "VS_PlasterWall", (0.99, 0.96, 0.86), 0.65, 0.30), 0.28),
        "Mat_Emblem_Kanji":   (make_glb_mat("EmblemKanji", "VS_PlasterWall", (0.99, 0.96, 0.88), 0.65, 0.30), 0.28),
        "Mat_Road_Stone":     (make_glb_mat("RoadStone", "VS_Cobblestone", (0.96, 0.92, 0.86), 0.74, 0.85), 0.28),
        "Mat_Stone_Wall":     (make_glb_mat("StoneWall", "VS_StoneMasonry", (0.90, 0.88, 0.84), 0.70, 0.85), 0.28),
        "Mat_Window_Dark":    (make_glb_mat("WinDark", "VS_PlasterWall", (0.18, 0.25, 0.35), 0.28, 0.20), 0.28),
        "Mat_Wood_Dark":      (make_glb_mat("WoodDark", "VS_CedarWood", (0.44, 0.32, 0.22), 0.64, 0.75), 0.40),
        "Mat_Wood_Mid":       (make_glb_mat("WoodMid", "VS_CedarWood", (0.76, 0.62, 0.46), 0.64, 0.75), 0.40),
    }
    fallback_m = make_glb_mat("Fallback", "VS_PlasterWall", (0.92, 0.88, 0.82), 0.78, 0.40)

    stage = bpy.data.collections.new("_ThreeGLB_Hokage")
    bpy.context.scene.collection.children.link(stage)
    center_offset = Vector((0.0, 42.0, 1.5))

    srcs = [new_cliff_obj] + list(mansion_objs) + ([terrain_obj] if terrain_obj else [])
    created = []
    for src in srcs:
        me = src.data.copy()
        me.transform(src.matrix_world)

        if src is terrain_obj:
            bm = bmesh.new()
            bm.from_mesh(me)
            to_del = [f for f in bm.faces if not (-85 <= f.calc_center_median().x <= 85 and -10 <= f.calc_center_median().y <= 56)]
            if to_del:
                bmesh.ops.delete(bm, geom=to_del, context='FACES')
                loose = [v for v in bm.verts if not v.link_faces]
                if loose:
                    bmesh.ops.delete(bm, geom=loose, context='VERTS')
            bm.to_mesh(me)
            bm.free()

        me.transform(Matrix.Translation(-center_offset))

        uv_layer = me.uv_layers.active or me.uv_layers.new(name="UVMap")
        for poly in me.polygons:
            m = me.materials[poly.material_index] if poly.material_index < len(me.materials) else None
            base_mname = m.name.split(".")[0] if m else ""
            if base_mname.startswith("Canopy_"):
                continue
            sc = mat_cache[base_mname][1] if (base_mname in mat_cache and mat_cache[base_mname][1]) else 0.24
            n = poly.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            for li in poly.loop_indices:
                co = me.vertices[me.loops[li].vertex_index].co
                if az >= ax and az >= ay:
                    uv_layer.data[li].uv = (co.x * sc, co.y * sc)
                elif ax >= ay:
                    uv_layer.data[li].uv = (co.y * sc, co.z * sc)
                else:
                    uv_layer.data[li].uv = (co.x * sc, co.z * sc)

        for i, m in enumerate(me.materials):
            base_mname = m.name.split(".")[0] if m else ""
            me.materials[i] = mat_cache[base_mname][0] if base_mname in mat_cache else fallback_m

        o = bpy.data.objects.new(f"GLB_{src.name}", me)
        stage.objects.link(o)
        created.append(o)

    bpy.ops.object.select_all(action='DESELECT')
    for o in created:
        o.select_set(True)
    bpy.context.view_layer.objects.active = created[0]

    glb_path = os.path.join(THREE_OUT_DIR, "Konoha_HokageMonument_HD.glb")
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        export_format='GLB',
        use_selection=True,
        export_texcoords=True,
        export_normals=True,
        export_tangents=False,
        export_materials='EXPORT',
        export_image_format='JPEG',
        export_image_quality=90,
        export_yup=True,
    )
    log(f"[THREE_GLB] Exported NEW Konoha_HokageMonument_HD.glb ({os.path.getsize(glb_path)/1048576:.2f} MB)")
    return created


# ---------------------------------------------------------------------------
# 6. ULTRA-FAST CYCLES CPU VERIFICATION PREVIEW
# ---------------------------------------------------------------------------
def render_cycles_verification(glb_objs, out_pano, out_close):
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 10
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 600
    scene.render.image_settings.file_format = 'PNG'

    world = bpy.data.worlds.new("_VerifyWorld")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.45, 0.68, 0.95, 1.0)
        bg.inputs[1].default_value = 0.75
    scene.world = world

    sun_data = bpy.data.lights.new("_VerifySun", type='SUN')
    sun_data.energy = 4.2
    sun_data.color = (1.0, 0.93, 0.80)
    sun = bpy.data.objects.new("_VerifySun", sun_data)
    scene.collection.objects.link(sun)
    sun.rotation_euler = Euler((math.radians(52), math.radians(-22), math.radians(-38)), 'XYZ')

    cam_data = bpy.data.cameras.new("_VerifyCam")
    cam_data.clip_end = 600.0
    cam = bpy.data.objects.new("_VerifyCam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam

    keep = set(glb_objs) | {cam, sun}
    for o in bpy.data.objects:
        o.hide_render = (o not in keep)

    cam.location = Vector((0.0, -96.0, 26.0))
    cam.rotation_euler = (Vector((0.0, 14.0, 50.0)) - cam.location).normalized().to_track_quat('-Z', 'Y').to_euler()
    cam_data.lens = 24.0
    scene.render.filepath = out_pano
    bpy.ops.render.render(write_still=True)
    log(f"[PREVIEW] Rendered {out_pano}")

    cam.location = Vector((0.0, -90.0, 56.0))
    cam.rotation_euler = (Vector((0.0, 14.0, 56.0)) - cam.location).normalized().to_track_quat('-Z', 'Y').to_euler()
    cam_data.lens = 29.0
    scene.render.filepath = out_close
    bpy.ops.render.render(write_still=True)
    log(f"[PREVIEW] Rendered {out_close}")


# ---------------------------------------------------------------------------
# MAIN PIPELINE
# ---------------------------------------------------------------------------
def bake_stone_occlusion(stone_parts):
    """Store visibility in Col.a so the carving reads beyond the realtime shadow distance."""
    vertices, polygons = [], []
    for obj in stone_parts:
        mesh = obj.data
        mesh.update()
        offset = len(vertices)
        vertices.extend(v.co.copy() for v in mesh.vertices)
        polygons.extend([offset + index for index in p.vertices] for p in mesh.polygons)
    tree = BVHTree.FromPolygons(vertices, polygons)
    sky = [Vector((x, -1, z)).normalized() for x in (-1.3, -0.45, 0.45, 1.3)
           for z in (-0.55, 0.30, 1.15, 2.4)]
    key = [Vector((x, -1, z)).normalized() for x in (-1.05, -0.78, -0.51)
           for z in (0.57, 0.85, 1.13)]
    for obj in stone_parts:
        mesh = obj.data
        colors = mesh.color_attributes["Col"].data
        cliff = obj == stone_parts[0]
        visibility = []
        for v in mesh.vertices:
            n = v.normal
            # Clear the small offsets between the face and its layered carvings.
            origin = v.co + n * (0.13 if cliff else 0.27)
            if origin.y > 82 or n.y > 0.5:
                visibility.append(1.0)
                continue
            # Wide sky fill and a softer directional penumbra at the village sun angle.
            def blocked(rays, distance):
                hits = sum(1 for d in rays if n.dot(d) > 0.01 and
                           tree.ray_cast(origin, d, distance)[0] is not None)
                return hits / len(rays)
            cover = 0.49 * blocked(sky, 12) + 0.34 * blocked(key, 16)
            form = max(0.0, n.dot(key[4]))
            visibility.append(max(0.30, (1.0 - cover) * (0.68 + 0.32 * form)))
        for loop in mesh.loops:
            colors[loop.index].color[3] *= visibility[loop.vertex_index]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    stage = bpy.data.collections.new("_HokageMonumentHD")
    bpy.context.scene.collection.children.link(stage)

    relief_mat = bpy.data.materials.new("Relief • weathered gold sandstone")
    cliff_mat = bpy.data.materials.new("Mat_cliff_rock")
    grass_mat = bpy.data.materials.new("Mat_Ground_Grass")

    shared_hb, shared_emb = extract_clean_konoha_headband_mesh(
        os.path.join(CHAR_DIR, "Minato", "Authoring~", "Minato.blend")
    )

    hokage_specs = [
        ("Hashirama", -67.5, +11.5),
        ("Tobirama",  -45.0,  +7.5),
        ("Hiruzen",   -22.5,  +3.5),
        ("Minato",      0.0,   0.0),
        ("Tsunade",   +22.5,  -3.5),
        ("Kakashi",   +45.0,  -7.5),
        ("Naruto",    +67.5, -11.5),
    ]
    bust_objs = [
        build_single_hokage_bust(cname, sx, yaw, relief_mat, shared_hb, shared_emb, stage)
        for cname, sx, yaw in hokage_specs
    ]
    bpy.data.meshes.remove(shared_hb)
    bpy.data.meshes.remove(shared_emb)

    cliff_obj = build_monolithic_konoha_cliff(cliff_mat, grass_mat, stage)
    bake_stone_occlusion([cliff_obj] + bust_objs)
    crown_obj = build_forested_mountain_crown_fast(cliff_obj, stage)

    all_parts = [cliff_obj] + bust_objs + [crown_obj]
    bpy.ops.object.select_all(action='DESELECT')
    for o in all_parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = cliff_obj
    bpy.ops.object.join()
    merged = bpy.context.view_layer.objects.active
    merged.name = "VS_Konoha_HokageCliff"
    if merged.data.color_attributes:
        merged.data.color_attributes.active_color = merged.data.color_attributes[0]

    log(f"[HOKAGE_FINAL] Merged VS_Konoha_HokageCliff: {len(merged.data.polygons)} polys ({len(merged.data.materials)} materials)")

    # Bake exact world-scale Box UVs onto rock/relief/grass/bark (preserving Canopy_* alpha-card leaf UVs!)
    # Enables FAST 2-tap UV Albedo+Normal in Unity with ZERO FBX round-trip rotation!
    # Joining a UV-less cliff with foliage can leave active unset even though
    # UVMap exists. Creating UVMap.001 here leaves the stone at (0,0) in Unity.
    layers = merged.data.uv_layers
    uv_l = layers[0] if len(layers) else layers.new(name="UVMap")
    layers.active_index = 0
    uv_l.active_render = True
    uv_scales = {
        "Relief • weathered gold sandstone": 0.048,
        "Mat_cliff_rock": 0.016,
        "Mat_Ground_Grass": 0.14,
        "Nature_bark_76533a": 0.52,
    }
    for poly in merged.data.polygons:
        m = merged.data.materials[poly.material_index] if poly.material_index < len(merged.data.materials) else None
        mn = m.name.split(".")[0] if m else ""
        if mn.lower().startswith("canopy_"):
            continue
        sc = uv_scales.get(mn, 0.048)
        n = poly.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for li in poly.loop_indices:
            co = merged.data.vertices[merged.data.loops[li].vertex_index].co
            if mn == relief_mat.name:
                # A single continuous grain across the forehead, cheeks and
                # headband avoids box-projection seams on the facial planes.
                uv_l.data[li].uv = ((co.x + 0.21 * co.y) * sc, (co.z + 0.16 * co.y) * sc)
            elif mn == "Mat_cliff_rock":
                # Continuous strata across the facade. Vary the bedding and width
                # gradually so a repeating fracture does not align behind every head.
                u = co.x + 5.5 * math.sin(co.x * 0.066 + co.z * 0.052)
                v = co.z + 3.6 * math.sin(co.x * 0.078) + 0.23 * (co.y - cliff_front_y(co.x))
                uv_l.data[li].uv = (u * sc * 0.79, v * sc * 1.52)
            elif az >= ax and az >= ay:
                uv_l.data[li].uv = (co.x * sc, co.y * sc)
            elif ax >= ay:
                uv_l.data[li].uv = (co.y * sc, co.z * sc)
            else:
                uv_l.data[li].uv = (co.x * sc, co.z * sc)

    for slot in (cliff_mat, relief_mat):
        mi = merged.data.materials.find(slot.name)
        coords = [uv_l.data[li].uv for p in merged.data.polygons if p.material_index == mi for li in p.loop_indices]
        if not coords or any(max(v[i] for v in coords) - min(v[i] for v in coords) < 0.5 for i in (0, 1)):
            raise RuntimeError(f"Invalid UV0 for {slot.name}")
    fbx_out = os.path.join(VS_KONOHA_DIR, "VS_Konoha_HokageCliff.fbx")
    bpy.ops.object.select_all(action='DESELECT')
    merged.select_set(True)
    bpy.context.view_layer.objects.active = merged
    bpy.ops.export_scene.fbx(
        filepath=fbx_out,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=True,
        object_types={'MESH'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        colors_type='SRGB',
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='AUTO',
        axis_forward='-Z',
        axis_up='Y',
    )
    log(f"[HOKAGE_FBX] Exported {fbx_out} ({os.path.getsize(fbx_out)/1048576:.2f} MB)")
    if "--unity-only" in sys.argv:
        return

    with bpy.data.libraries.load(BLEND_KONOHA, link=False) as (data_from, data_to):
        data_to.collections = ["04_Hokage_Building"]
        data_to.objects = ["Terrain_Main"]
    mansion_objs = []
    if data_to.collections and data_to.collections[0]:
        bpy.context.scene.collection.children.link(data_to.collections[0])
        mansion_objs = [o for o in data_to.collections[0].all_objects if o.type == 'MESH']
    terrain_obj = data_to.objects[0] if data_to.objects else None
    if terrain_obj:
        bpy.context.scene.collection.objects.link(terrain_obj)

    glb_objs = export_threejs_hokage_glb(merged, mansion_objs, terrain_obj)

    render_cycles_verification(
        glb_objs,
        os.path.join(DOCS_DIR, "blender_hokage_panorama.png"),
        os.path.join(DOCS_DIR, "blender_hokage_7faces_closeup.png"),
    )
    log("=== MONUMENTAL 7-HOKAGE CLIFF POLISH PASS COMPLETE ===")


if __name__ == "__main__":
    main()
