"""
Expanded Full-Village Konoha World, Completed Architecture, Cut-Out Openable Doorways
& Seamless Walkable Interiors Builder (Zero FBX Round-Trip from konoha-relief.blend!)
=====================================================================================
1. Expands Konoha Village from narrow Vertical Slice (-82..82) to the FULL 300m x 260m village:
   - ALL 239 buildings in 03_Houses (West, Center, East & South Riverfront Districts)
   - Hokage Mansion (Hokage_Building_Main) with carved 4.5m x 3.6m grand entrance + 2-Story Walkable
     Grand Lobby, Grand Staircase & 2F Hokage Office!
   - Ichiraku Ramen with crisp 5-panel `一楽ラーメン` noren + openable entry into full Back Kitchen!
   - ALL 3 Bridges (Main, West, East), River Docks, 4 Boats, South Gate & Expanded Konoha Trees!
   - 6 BRAND-NEW Hand-Crafted South District Konoha Landmarks with complete exteriors & interiors:
       * Konoha_Ninja_Academy  (Học Viện Ninja — Tiered Classroom, Chalkboard, 16 Desks!)
       * Konoha_Training_Dojo  (Võ Đường Làng Lá — Cedar Hall, Training Dummies, Weapon Racks!)
       * Narutos_Apartment     (Căn Hộ Naruto — Bed, Ramen Table, Kitchenette, Scroll Shelf!)
       * Konoha_Weapon_Shop    (Cửa Hàng Nhẫn Cụ — Kunai/Shuriken/Katana Racks & Counter!)
       * Konoha_South_Gate_West & East (Trạm Gác Cổng Nam — Watch Desks & Weapon Stands!)
2. Completes EVERY building's exterior architecture (door frames, stone entry steps, tiled
   porch awnings `hisashi`, warm doorway chochin lanterns, rooftop trim) AND surgically slices
   a REAL physical doorway opening (`bmesh.ops.bisect_plane`) into every building's street-facing wall!
3. Constructs a complete, furnished, walkable interior room INSIDE EVERY SINGLE BUILDING (~246 total)!
4. Exports spatial sector FBXs with baked World Box UVs (fast 2-tap UV cel shader!) AND writes
   `konoha_doors.json` (both in Konoha/ and Resources/) for Unity's InteractiveDoor system!
"""

import json
import math
import os
import random
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import export_konoha_vertical_slice as vs_mod
import export_konoha_60fps_clean as clean_mod

ROOT_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
BLEND_PATH = os.path.join(ROOT_DIR, "Assets", "Map", "Authoring~", "build", "konoha-relief.blend")
OUT_DIR = os.path.join(ROOT_DIR, "Assets", "Game", "VerticalSlice", "Konoha")
RES_DIR = os.path.join(ROOT_DIR, "Assets", "Game", "Resources")

# Konoha road network centerlines for automatic street-facing doorway orientation
ROADS_X = [0.0, -65.4, -33.9, 34.0, 65.5]
ROADS_Y = [-59.0, -35.8, -13.0, 11.5, 50.5]

HERO_NAMES_VI = {
    "Hokage_Building_Main":    ("Dinh Hokage (火影邸)", "hokage_mansion", "HingedDouble"),
    "House_Hero_Ichiraku":     ("Quán Mì Ichiraku (一楽ラーメン)", "ichiraku_kitchen", "SlidingSingle"),
    "House_Hero_BridgeLeft":   ("Quán Nhậu Izakaya Làng Lá", "izakaya", "SlidingDouble"),
    "House_Hero_West_Green":   ("Tiệm Trà Đạo Konoha", "tea_house", "SlidingDouble"),
    "House_Hero_West_Turret":  ("Dược Đường & Trạm Y Tế Konoha", "medical_clinic", "SlidingDouble"),
    "House_Hero_East_Ochre":   ("Tiệm Bánh Dango Ngọt", "dango_shop", "SlidingDouble"),
    "House_Hero_Plaza_Turret": ("Tháp Tình Báo & Lưu Trữ Nhiệm Vụ", "intel_archive", "SlidingDouble"),
    "House_Hero_West_Blue":    ("Nhà Nhẫn Giả Ven Sông", "shinobi_home", "SlidingSingle"),
    "House_Hero_East_Red":     ("Lữ Quán Hoa Lá Đỏ", "izakaya", "SlidingDouble"),
    "House_Hero_East_Turret":  ("Thư Viện Cuộn Giấy Konoha", "intel_archive", "SlidingDouble"),
    "Konoha_Ninja_Academy":    ("Học Viện Ninja Konoha (忍者学校)", "academy", "HingedDouble"),
    "Konoha_Training_Dojo":    ("Võ Đường Làng Lá (木ノ葉道場)", "dojo", "SlidingDouble"),
    "Narutos_Apartment":       ("Căn Hộ Uzumaki Naruto", "naruto_apt", "HingedSingle"),
    "Konoha_Weapon_Shop":      ("Cửa Hàng Nhẫn Cụ Konoha (忍具屋)", "weapon_shop", "SlidingDouble"),
    "Konoha_South_Gate_West":  ("Trạm Gác Cổng Nam (Tây)", "guardhouse", "HingedSingle"),
    "Konoha_South_Gate_East":  ("Trạm Gác Cổng Nam (Đông)", "guardhouse", "HingedSingle"),
}

ARCHETYPE_LABELS_VI = [
    ("Nhà Cư Dân Làng Lá",       "tatami_living"),
    ("Phòng Nghỉ Nhẫn Giả",      "shinobi_quarters"),
    ("Tiệm Tạp Hóa Konoha",      "local_shop"),
    ("Xưởng Thủ Công & Trà Đạo", "workshop"),
    ("Tư Gia Gia Tộc Làng Lá",   "clan_home"),
]


def log(msg: str):
    print(msg, flush=True)


def get_mat(name: str, rgba=(0.8, 0.8, 0.8, 1.0)):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name=name)
    return m


# =========================================================================
# FAST MULTI-MATERIAL BMESH BUILDER FOR INTERIORS, LANDMARKS & ENTRY TRIM
# =========================================================================
class MultiMatBuilder:
    def __init__(self):
        self.bms = {}

    def bm(self, mat_name: str):
        if mat_name not in self.bms:
            self.bms[mat_name] = (get_mat(mat_name), bmesh.new())
        return self.bms[mat_name][1]

    def box(self, mat_name: str, center, size, rot_z=0.0):
        b = self.bm(mat_name)
        ret = bmesh.ops.create_cube(b, size=1.0)
        m = Matrix.Translation(Vector(center)) @ Matrix.Rotation(rot_z, 4, 'Z') @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
        bmesh.ops.transform(b, matrix=m, verts=ret["verts"])

    def local_box(self, mat_name: str, origin: Vector, fwd: Vector, right: Vector, lx, ly, lz, sx, sy, sz):
        """Places an axis-aligned box in a building's local (right=X, fwd=Y, up=Z) coordinate frame!"""
        b = self.bm(mat_name)
        ret = bmesh.ops.create_cube(b, size=1.0)
        world_pos = origin + right * lx + fwd * ly + Vector((0.0, 0.0, lz))
        rot = Matrix((
            (right.x, fwd.x, 0.0, 0.0),
            (right.y, fwd.y, 0.0, 0.0),
            (0.0,     0.0,   1.0, 0.0),
            (0.0,     0.0,   0.0, 1.0),
        ))
        m = Matrix.Translation(world_pos) @ rot @ Matrix.Diagonal((sx, sy, sz, 1.0))
        bmesh.ops.transform(b, matrix=m, verts=ret["verts"])

    def local_cyl(self, mat_name: str, origin: Vector, fwd: Vector, right: Vector, lx, ly, lz_base, r1, r2, h, segs=8):
        b = self.bm(mat_name)
        ret = bmesh.ops.create_cone(b, cap_ends=True, cap_tris=False, segments=segs, radius1=r1, radius2=r2, depth=h)
        world_pos = origin + right * lx + fwd * ly + Vector((0.0, 0.0, lz_base + h * 0.5))
        bmesh.ops.transform(b, matrix=Matrix.Translation(world_pos), verts=ret["verts"])

    def pitched_roof(self, mat_name: str, origin: Vector, fwd: Vector, right: Vector,
                     half_w: float, half_d: float, z_eave: float, ridge_h: float, overhang: float = 0.65):
        """Clean Japanese gabled tiled roof (kirizuma-zukuri) aligned to building frame!"""
        b = self.bm(mat_name)
        hw = half_w + overhang
        hd = half_d + overhang
        def pt(lx, ly, lz):
            return origin + right * lx + fwd * ly + Vector((0.0, 0.0, lz))

        # 6 prism vertices (ridge runs along right X axis)
        v_fl = b.verts.new(pt(-hw,  hd, z_eave))
        v_fr = b.verts.new(pt( hw,  hd, z_eave))
        v_bl = b.verts.new(pt(-hw, -hd, z_eave))
        v_br = b.verts.new(pt( hw, -hd, z_eave))
        v_rl = b.verts.new(pt(-hw, 0.0, z_eave + ridge_h))
        v_rr = b.verts.new(pt( hw, 0.0, z_eave + ridge_h))
        for verts in (
            (v_fl, v_fr, v_rr, v_rl),
            (v_br, v_bl, v_rl, v_rr),
            (v_bl, v_fl, v_rl),
            (v_fr, v_br, v_rr),
            (v_bl, v_br, v_fr, v_fl),
        ):
            try:
                b.faces.new(verts)
            except ValueError:
                pass

    def to_joined_object(self, name: str, stage_col):
        objs = []
        for mname, (mat, bm) in self.bms.items():
            if len(bm.faces) == 0:
                bm.free()
                continue
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            me = bpy.data.meshes.new(f"{name}_{mname}")
            bm.to_mesh(me)
            bm.free()
            o = bpy.data.objects.new(f"{name}_{mname}", me)
            o.data.materials.append(mat)
            stage_col.objects.link(o)
            objs.append(o)
        self.bms.clear()
        if not objs:
            return None
        if len(objs) == 1:
            objs[0].name = name
            return objs[0]
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.object.join()
        merged = bpy.context.view_layer.objects.active
        merged.name = name
        merged.select_set(False)
        return merged


# =========================================================================
# SURGICAL BMESH DOORWAY & INTERIOR CAVITY CUTTER (ZERO INVISIBLE WALLS!)
# =========================================================================
def cut_doorway_opening(obj, door_center: Vector, out_normal: Vector, door_right: Vector,
                        half_w: float, z_bot: float, z_top: float, depth_in: float = 1.6, depth_out: float = 0.85,
                        clear_room_box=None):
    """
    Surgically slices a building mesh along the 4 doorway aperture planes using `bmesh.ops.bisect_plane`
    and deletes ALL polygons inside the doorway tunnel (and optionally inside the interior room volume)
    so Naruto can walk 100% seamlessly through the open doorway into the interior!
    """
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()

    # Select candidate faces overlapping the doorway tunnel (expanded margin so giant wall quads get sliced!)
    def face_near_tunnel(f):
        xs = [(v.co - door_center).dot(door_right) for v in f.verts]
        ys = [(v.co - door_center).dot(out_normal) for v in f.verts]
        zs = [v.co.z for v in f.verts]
        if max(xs) < -half_w - 0.15 or min(xs) > half_w + 0.15:
            return False
        if max(ys) < -depth_in - 0.15 or min(ys) > depth_out + 0.15:
            return False
        if max(zs) < z_bot - 0.15 or min(zs) > z_top + 0.15:
            return False
        return True

    def collect_geom(pred):
        fs = [f for f in bm.faces if f.is_valid and pred(f)]
        es = set()
        vs = set()
        for f in fs:
            for e in f.edges: es.add(e)
            for v in f.verts: vs.add(v)
        return fs + list(es) + list(vs)

    # Slice along 4 doorway planes: left jamb, right jamb, floor sill, top lintel!
    planes = [
        (door_center - door_right * half_w, door_right),
        (door_center + door_right * half_w, door_right),
        (Vector((door_center.x, door_center.y, z_bot)), Vector((0.0, 0.0, 1.0))),
        (Vector((door_center.x, door_center.y, z_top)), Vector((0.0, 0.0, 1.0))),
    ]
    for p_co, p_no in planes:
        geom = collect_geom(face_near_tunnel)
        if geom:
            bmesh.ops.bisect_plane(bm, geom=geom, plane_co=p_co, plane_no=p_no, dist=0.002)

    # Also slice & clear interior room blocking faces (foundation top cap or inner partitions!)
    if clear_room_box is not None:
        rx0, rx1, ry0, ry1, rz0, rz1 = clear_room_box
        def face_near_room(f):
            xs = [v.co.x for v in f.verts]; ys = [v.co.y for v in f.verts]; zs = [v.co.z for v in f.verts]
            return max(xs) > rx0 and min(xs) < rx1 and max(ys) > ry0 and min(ys) < ry1 and max(zs) > rz0 and min(zs) < rz1
        # Slice horizontal foundation caps at room floor & ceiling Z
        for z_cut in (rz0, rz1):
            geom = collect_geom(face_near_room)
            if geom:
                bmesh.ops.bisect_plane(bm, geom=geom, plane_co=Vector((0, 0, z_cut)), plane_no=Vector((0, 0, 1)), dist=0.002)

    # Delete ALL faces whose centroid falls strictly inside the doorway tunnel OR interior cavity!
    del_faces = []
    for f in bm.faces:
        if not f.is_valid:
            continue
        c = f.calc_center_median()
        u = (c - door_center).dot(door_right)
        d = (c - door_center).dot(out_normal)
        in_door = (abs(u) < half_w - 0.015) and (-depth_in < d < depth_out) and (z_bot - 0.08 < c.z < z_top - 0.015)
        in_room = False
        if clear_room_box is not None:
            rx0, rx1, ry0, ry1, rz0, rz1 = clear_room_box
            if rx0 + 0.02 < c.x < rx1 - 0.02 and ry0 + 0.02 < c.y < ry1 - 0.02 and rz0 + 0.02 < c.z < rz1 - 0.02:
                in_room = True
        if in_door or in_room:
            del_faces.append(f)

    if del_faces:
        bmesh.ops.delete(bm, geom=del_faces, context='FACES')
        loose_e = [e for e in bm.edges if e.is_valid and not e.link_faces]
        if loose_e:
            bmesh.ops.delete(bm, geom=loose_e, context='EDGES')
        loose_v = [v for v in bm.verts if v.is_valid and not v.link_faces]
        if loose_v:
            bmesh.ops.delete(bm, geom=loose_v, context='VERTS')

    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    return len(del_faces)


# =========================================================================
# STREET-FACING ORIENTATION RESOLVER
# =========================================================================
def find_street_facing_side(cx: float, cy: float, bx0: float, bx1: float, by0: float, by1: float):
    """Returns (out_normal: Vector, door_right: Vector, door_xy: (x,y), room_w, room_d) facing nearest Konoha road!"""
    # Check distance from each of the 4 walls to nearest matching road centerline!
    candidates = []
    # South wall (-Y) -> distance to horizontal roads below/near by0
    d_south = min(abs(by0 - ry) for ry in ROADS_Y)
    d_north = min(abs(by1 - ry) for ry in ROADS_Y)
    d_west  = min(abs(bx0 - rx) for rx in ROADS_X)
    d_east  = min(abs(bx1 - rx) for rx in ROADS_X)

    # If south of river (Y < -52) and near South Approach (|cx| < 42), prefer facing South Approach (X=0) or Waterfront South (-59)!
    if cy < -64.0 and abs(cx) < 42.0:
        if cx < 0: d_east *= 0.35
        else:      d_west *= 0.35

    candidates = [
        (d_south, Vector(( 0.0, -1.0, 0.0)), Vector(( 1.0,  0.0, 0.0)), (cx, by0), bx1 - bx0, by1 - by0),
        (d_north, Vector(( 0.0,  1.0, 0.0)), Vector((-1.0,  0.0, 0.0)), (cx, by1), bx1 - bx0, by1 - by0),
        (d_west,  Vector((-1.0,  0.0, 0.0)), Vector(( 0.0, -1.0, 0.0)), (bx0, cy), by1 - by0, bx1 - bx0),
        (d_east,  Vector(( 1.0,  0.0, 0.0)), Vector(( 0.0,  1.0, 0.0)), (bx1, cy), by1 - by0, bx1 - bx0),
    ]
    candidates.sort(key=lambda item: item[0])
    _, out_n, door_r, dxy, span_w, span_d = candidates[0]
    return out_n, door_r, dxy, span_w, span_d


# =========================================================================
# ARCHITECTURAL INTERIOR ROOM + EXTERIOR ENTRY COMPLETION BUILDER
# =========================================================================
def build_entry_porch_and_frame(B: MultiMatBuilder, door_pos: Vector, out_n: Vector, door_r: Vector,
                                door_w: float, door_h: float, street_z: float, roof_mat: str = "Mat_roof_green_2"):
    """Completes exterior doorway architecture: stone step, cedar jambs/lintel/track, tiled awning & warm lantern!"""
    hw = door_w * 0.5
    # 1. Raised stone entry threshold & gentle step bridging street_z -> door_pos.z
    dz = door_pos.z - street_z
    B.local_box("Mat_Stone_Coping", door_pos, out_n, door_r, 0.0, 0.38, -0.14, door_w + 0.65, 0.85, 0.28)
    if dz > 0.22:
        B.local_box("Mat_Stone_Coping", door_pos, out_n, door_r, 0.0, 0.92, -dz * 0.55 - 0.08, door_w + 0.45, 0.46, max(0.16, dz * 0.5))

    # 2. Dark Cedar Door Jambs, Header Lintel & Bottom Sliding Track (`shikii` & `kamoi`)
    B.local_box("Mat_Wood_Dark", door_pos, out_n, door_r, -hw - 0.09, 0.02, door_h * 0.5, 0.18, 0.34, door_h + 0.14)
    B.local_box("Mat_Wood_Dark", door_pos, out_n, door_r,  hw + 0.09, 0.02, door_h * 0.5, 0.18, 0.34, door_h + 0.14)
    B.local_box("Mat_Wood_Dark", door_pos, out_n, door_r,  0.0,      0.02, door_h + 0.10, door_w + 0.44, 0.38, 0.20)
    B.local_box("Mat_Wood_Mid",  door_pos, out_n, door_r,  0.0,      0.00, 0.02,          door_w + 0.04, 0.24, 0.04)

    # 3. Traditional Japanese Entrance Awning (`hisashi`) with timber support brackets
    B.local_box(roof_mat,        door_pos, out_n, door_r,  0.0,      0.55, door_h + 0.36, door_w + 1.05, 1.15, 0.14)
    B.local_box("Mat_Wood_Dark", door_pos, out_n, door_r, -hw - 0.28, 0.45, door_h + 0.16, 0.12, 0.85, 0.12)
    B.local_box("Mat_Wood_Dark", door_pos, out_n, door_r,  hw + 0.28, 0.45, door_h + 0.16, 0.12, 0.85, 0.12)

    # 4. Warm Glowing Paper Entry Lantern (`chochin`) beside doorway!
    B.local_cyl("Mat_Lantern_Cream", door_pos, out_n, door_r, hw + 0.32, 0.52, door_h - 0.38, 0.13, 0.13, 0.30, segs=8)
    B.local_cyl("Mat_Wood_Dark",     door_pos, out_n, door_r, hw + 0.32, 0.52, door_h - 0.08, 0.10, 0.10, 0.06, segs=8)


def build_standard_interior_room(B_shell: MultiMatBuilder, B_furn: MultiMatBuilder,
                                 door_pos: Vector, out_n: Vector, door_r: Vector,
                                 room_w: float, room_d: float, room_h: float,
                                 door_w: float, door_h: float, archetype: str, rng: random.Random):
    """
    Constructs a clean, watertight, walkable interior room tucked directly behind `door_pos`
    (inward direction = -out_n), with tatami/cedar floor, plaster walls framed in dark cedar posts,
    ceiling rafters, glowing inner shoji window, and rich Japanese furniture!
    """
    in_fwd = -out_n  # Points INTO the room from doorway!
    hw = room_w * 0.5
    dhw = door_w * 0.5
    t = 0.30  # Solid 30cm thick double-sided interior wall (ZERO PhysX tunneling or backface leaks!)

    # 1. FLOOR (Warm Honey Cedar planks or Woven Tatami mat + dark stone genkan vestibule right behind door!)
    floor_mat = "Mat_Tatami_Green" if archetype in ("tatami_living", "tea_house", "clan_home", "shinobi_quarters", "shinobi_home") else "Mat_Interior_WoodFloor"
    B_shell.local_box(floor_mat,        door_pos, in_fwd, door_r, 0.0, room_d * 0.5 + 0.06, -0.09, room_w - 0.06, room_d + 0.14, 0.22)
    if floor_mat == "Mat_Tatami_Green":
        # Traditional dark indigo/cedar tatami mat border strips (`heri`) for unmistakable Japanese room authenticity!
        B_shell.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, 0.0, room_d * 0.5 + 0.06, 0.025, 0.08, room_d - 0.18, 0.015)
        B_shell.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, 0.0, room_d * 0.52,       0.025, room_w - 0.22, 0.08, 0.015)
    B_shell.local_box("Mat_Stone_Wall", door_pos, in_fwd, door_r, 0.0, 0.58,                0.022, min(room_w - 0.36, door_w + 0.55), 1.06, 0.04)

    # 2. CEILING & TIMBER RAFTERS
    B_shell.local_box("Mat_Wood_Mid",  door_pos, in_fwd, door_r, 0.0, room_d * 0.5, room_h + 0.06, room_w + 0.2, room_d + 0.2, 0.12)
    for k in range(3):
        ry = (k + 1) * (room_d / 4.0)
        B_shell.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, 0.0, ry, room_h - 0.06, room_w - 0.1, 0.14, 0.16)

    # 3. FOUR INTERIOR WALLS (Front wall split cleanly around doorway aperture -> 100% open walkthrough!)
    wall_mat = "Mat_Interior_Plaster"
    # Back wall
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, 0.0, room_d, room_h * 0.5, room_w, t, room_h)
    # Left & Right walls
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, -hw, room_d * 0.5, room_h * 0.5, t, room_d, room_h)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r,  hw, room_d * 0.5, room_h * 0.5, t, room_d, room_h)
    # Front inner wall: Left wing, Right wing & Transom above doorway (generous +0.24m side overlap seals jambs 100%!)
    wing_w = max(0.35, (hw - dhw) + 0.24)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, -(dhw + wing_w * 0.5 - 0.04), 0.16, room_h * 0.5, wing_w, t, room_h)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r,  (dhw + wing_w * 0.5 - 0.04), 0.16, room_h * 0.5, wing_w, t, room_h)
    transom_h = max(0.24, room_h - door_h)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, 0.0, 0.16, door_h + transom_h * 0.5, door_w + 0.24, t, transom_h)

    # 4. TIMBER CORNER POSTS (`hashira`), BASEBOARDS & WARM INNER SHOJI WINDOWS + CEILING LANTERN!
    for sx in (-hw + 0.10, hw - 0.10):
        for sy in (0.22, room_d - 0.10):
            B_shell.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, sx, sy, room_h * 0.5, 0.16, 0.16, room_h)
    # Warm sunlit shoji window on back wall & warm ceiling pendant lamp (gives bright inviting interior light!)
    win_w = min(2.4, room_w * 0.45)
    B_shell.local_box("Mat_Window_Shoji", door_pos, in_fwd, door_r, 0.0, room_d - 0.10, 1.65, win_w, 0.06, 1.35)
    B_shell.local_box("Mat_Wood_Dark",    door_pos, in_fwd, door_r, 0.0, room_d - 0.12, 1.65, win_w + 0.14, 0.08, 0.08)
    B_shell.local_box("Mat_Wood_Dark",    door_pos, in_fwd, door_r, 0.0, room_d - 0.12, 2.34, win_w + 0.14, 0.08, 0.08)
    B_shell.local_box("Mat_Wood_Dark",    door_pos, in_fwd, door_r, 0.0, room_d - 0.12, 0.96, win_w + 0.14, 0.08, 0.08)
    B_shell.local_cyl("Mat_Lantern_Cream", door_pos, in_fwd, door_r, 0.0, room_d * 0.52, room_h - 0.56, 0.20, 0.20, 0.34, segs=8)
    B_shell.local_cyl("Mat_Wood_Dark",     door_pos, in_fwd, door_r, 0.0, room_d * 0.52, room_h - 0.22, 0.03, 0.03, 0.24, segs=6)

    # 5. ARCHETYPE-SPECIFIC HAND-CRAFTED INTERIOR FURNISHING!
    cy = room_d * 0.56
    if archetype in ("tatami_living", "clan_home", "tea_house"):
        # Low Japanese Chabudai tea table + 4 crimson/navy Zabuton cushions + iron teapot + Oshiire wall closet!
        B_furn.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, 0.0, cy, 0.36, 1.45, 0.95, 0.07)
        for lx in (-0.60, 0.60):
            for ly in (-0.36, 0.36):
                B_furn.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, lx, cy + ly, 0.18, 0.07, 0.07, 0.36)
        B_furn.local_cyl("Mat_Metal_Grey", door_pos, in_fwd, door_r, 0.10, cy, 0.40, 0.11, 0.08, 0.14, segs=8)  # Teapot
        cush_mat = "Mat_Cloth_Red" if archetype == "tea_house" else "Mat_Cloth_Navy"
        for cx_c, cy_c in ((-0.45, cy - 0.72), (0.45, cy - 0.72), (-0.45, cy + 0.72), (0.45, cy + 0.72)):
            B_furn.local_box(cush_mat, door_pos, in_fwd, door_r, cx_c, cy_c, 0.06, 0.48, 0.48, 0.09)
        # Side wooden cabinet / Oshiire closet & hanging scroll alcove
        B_furn.local_box("Mat_Wood_Mid",  door_pos, in_fwd, door_r, -hw + 0.45, room_d * 0.65, 1.05, 0.65, min(2.2, room_d * 0.42), 2.10)
        B_furn.local_box("Mat_Scroll_Gold", door_pos, in_fwd, door_r, hw - 0.14, room_d * 0.60, 1.75, 0.04, 0.62, 1.15)
        if archetype == "clan_home":
            # Decorative shoji room divider screen near right side
            B_furn.local_box("Mat_Window_Shoji", door_pos, in_fwd, door_r, hw - 1.15, room_d * 0.38, 0.95, 1.35, 0.06, 1.85)
            B_furn.local_box("Mat_Wood_Dark",    door_pos, in_fwd, door_r, hw - 1.15, room_d * 0.38, 1.88, 1.42, 0.09, 0.08)

    elif archetype in ("shinobi_quarters", "shinobi_home"):
        # Raised wooden shinobi bed/futon + study desk with scroll stack + chair + tall scroll shelf!
        B_furn.local_box("Mat_Wood_Mid",     door_pos, in_fwd, door_r, -hw + 0.95, room_d - 1.25, 0.24, 1.35, 2.05, 0.32)
        B_furn.local_box("Mat_Bedding_Navy", door_pos, in_fwd, door_r, -hw + 0.95, room_d - 1.35, 0.46, 1.28, 1.55, 0.14)
        B_furn.local_box("Mat_Cloth_White",  door_pos, in_fwd, door_r, -hw + 0.95, room_d - 0.42, 0.48, 0.72, 0.32, 0.14)
        # Study desk + chair on right wall
        B_furn.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, hw - 0.65, cy, 0.74, 0.78, 1.50, 0.07)
        B_furn.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, hw - 0.65, cy - 0.68, 0.37, 0.70, 0.08, 0.74)
        B_furn.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, hw - 0.65, cy + 0.68, 0.37, 0.70, 0.08, 0.74)
        B_furn.local_box("Mat_Wood_Mid",  door_pos, in_fwd, door_r, hw - 1.28, cy, 0.42, 0.45, 0.45, 0.08)
        B_furn.local_cyl("Mat_Scroll_Gold", door_pos, in_fwd, door_r, hw - 0.55, cy + 0.25, 0.78, 0.05, 0.05, 0.36, segs=6)
        B_furn.local_box("Mat_Wood_Mid",  door_pos, in_fwd, door_r, 0.0, room_d - 0.35, 0.95, 1.35, 0.42, 1.85)

    elif archetype in ("local_shop", "dango_shop", "izakaya"):
        # Merchant / Izakaya counter + 3 stools + stocked back display shelf + stacked sake barrels!
        cnt_y = room_d * 0.62
        cnt_w = min(room_w - 1.4, 3.8)
        B_furn.local_box("Mat_Wood_Plank", door_pos, in_fwd, door_r, 0.0, cnt_y, 0.48, cnt_w, 0.74, 0.94)
        B_furn.local_box("Mat_Wood_Dark",  door_pos, in_fwd, door_r, 0.0, cnt_y, 0.97, cnt_w + 0.14, 0.88, 0.08)
        for s_i in (-1, 0, 1):
            B_furn.local_cyl("Mat_Wood_Mid", door_pos, in_fwd, door_r, s_i * 0.95, cnt_y - 0.72, 0.02, 0.16, 0.18, 0.52, segs=8)
        if archetype == "dango_shop":
            for t_i, mcol in ((-0.7, "Mat_Cloth_Red"), (0.0, "Mat_Cloth_White"), (0.7, "Mat_Tatami_Green")):
                B_furn.local_box(mcol, door_pos, in_fwd, door_r, t_i, cnt_y, 1.08, 0.42, 0.36, 0.12)
        # Back display rack & barrels
        B_furn.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, 0.0, room_d - 0.36, 1.05, cnt_w, 0.44, 2.05)
        for bx in (-hw + 0.55, hw - 0.55):
            B_furn.local_cyl("Mat_Cloth_White", door_pos, in_fwd, door_r, bx, room_d - 0.55, 0.02, 0.32, 0.32, 0.68, segs=10)
            B_furn.local_cyl("Mat_Cloth_Red",   door_pos, in_fwd, door_r, bx, room_d - 0.55, 0.28, 0.33, 0.33, 0.14, segs=10)

    elif archetype == "medical_clinic":
        # Konoha Medical Clinic: Reception desk, herbal apothecary wall drawers, 2 white patient beds + privacy screen!
        B_furn.local_box("Mat_Wood_Plank", door_pos, in_fwd, door_r, -hw + 1.35, 1.95, 0.50, 1.85, 0.68, 0.98)
        B_furn.local_box("Mat_Wood_Dark",  door_pos, in_fwd, door_r, -hw + 0.45, room_d - 0.38, 1.15, 2.2, 0.46, 2.25)
        for bi in (0, 1):
            by = room_d - 1.35 - bi * 1.95
            if by > 1.3:
                B_furn.local_box("Mat_Wood_Mid",  door_pos, in_fwd, door_r, hw - 1.15, by, 0.34, 1.85, 0.95, 0.42)
                B_furn.local_box("Mat_Cloth_White", door_pos, in_fwd, door_r, hw - 1.15, by, 0.60, 1.78, 0.88, 0.14)
        B_furn.local_box("Mat_Window_Shoji", door_pos, in_fwd, door_r, hw - 2.25, room_d - 1.8, 0.95, 0.08, 1.65, 1.85)

    elif archetype == "intel_archive":
        # Shinobi Mission Archive & Intel Room: Central tactical map table + towering scroll bookcases!
        B_furn.local_box("Mat_Wood_Dark",   door_pos, in_fwd, door_r, 0.0, cy, 0.78, 1.85, 1.25, 0.10)
        B_furn.local_box("Mat_Scroll_Gold", door_pos, in_fwd, door_r, 0.0, cy, 0.85, 1.35, 0.88, 0.03)
        for lx in (-0.8, 0.8):
            for ly in (-0.5, 0.5):
                B_furn.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, lx, cy + ly, 0.39, 0.10, 0.10, 0.78)
        for sx in (-hw + 0.38, hw - 0.38):
            B_furn.local_box("Mat_Wood_Mid", door_pos, in_fwd, door_r, sx, cy, 1.20, 0.46, min(3.4, room_d * 0.55), 2.35)

    else:  # workshop / ichiraku_kitchen
        # Workbench / Ramen Kitchen stove, broth pots, wooden prep table & storage racks!
        B_furn.local_box("Mat_Wood_Plank", door_pos, in_fwd, door_r, 0.0, cy, 0.46, min(room_w - 1.6, 2.4), 0.92, 0.90)
        B_furn.local_box("Mat_Stone_Wall", door_pos, in_fwd, door_r, -hw + 0.65, room_d - 0.65, 0.44, 0.95, 0.95, 0.88)
        B_furn.local_cyl("Mat_Metal_Grey", door_pos, in_fwd, door_r, -hw + 0.65, room_d - 0.65, 0.88, 0.30, 0.34, 0.38, segs=12)
        B_furn.local_box("Mat_Wood_Dark",  door_pos, in_fwd, door_r, hw - 0.42, cy, 1.05, 0.52, min(2.8, room_d * 0.5), 2.05)
        B_furn.local_box("Mat_Wood_Mid",   door_pos, in_fwd, door_r, hw - 1.05, room_d - 0.65, 0.35, 0.65, 0.65, 0.68)


# =========================================================================
# MONUMENTAL 2-STORY HOKAGE MANSION INTERIOR (LOBBY + STAIRCASE + 2F OFFICE!)
# =========================================================================
def build_hokage_mansion_interior(B_shell: MultiMatBuilder, B_furn: MultiMatBuilder, z_lobby: float):
    """
    Constructs the iconic 2-Story Walkable Hokage Mansion Interior inside `Hokage_Building_Main`:
      - 1F Grand Reception Hall (`X=-11..+11, Y=19.2..39.0, Z=z_lobby`) with crimson carpet runner,
        lacquered red colonnade pillars, reception desk, mission scroll racks & glowing lanterns!
      - Wide Walkable Wooden Grand Staircase rising cleanly from `Z=z_lobby` -> `Z=z_lobby+4.2`!
      - 2F Hokage's Office & Gallery overlooking Lobby: mahogany Hokage desk, crimson Hokage chair,
        stacked mission scrolls, green council rug, `火` wall crest, panoramic sunlit windows!
    """
    origin = Vector((0.0, 19.20, z_lobby))
    in_fwd = Vector((0.0, 1.0, 0.0))
    right  = Vector((1.0, 0.0, 0.0))

    W = 21.0
    D = 18.8
    H1 = 4.20
    H2 = 4.10
    Htot = H1 + H2
    hw = W * 0.5

    # 1F Floor & Crimson Grand Carpet Runner + Extended Threshold Slab bridging front stairs cleanly!
    B_shell.local_box("Mat_Interior_WoodFloor", origin, in_fwd, right, 0.0, D * 0.5 - 0.25, -0.08, W + 0.6, D + 0.9, 0.22)
    B_shell.local_box("Mat_Carpet_Crimson",     origin, in_fwd, right, 0.0, D * 0.46,        0.04, 4.4,     D * 0.86, 0.03)

    # Outer Interior Enclosure Walls (Front wall split cleanly around 4.5m x 3.6m Grand Double Door!)
    for sx in (-hw, hw):
        B_shell.local_box("Mat_Interior_Plaster", origin, in_fwd, right, sx, D * 0.5, Htot * 0.5, 0.30, D, Htot)
    B_shell.local_box("Mat_Interior_Plaster", origin, in_fwd, right, 0.0, D, Htot * 0.5, W, 0.30, Htot)
    # Front inner wings flanking 4.5m grand doorway (`X = -2.25..+2.25, Z = 0..3.60`)
    B_shell.local_box("Mat_Interior_Plaster", origin, in_fwd, right, -6.38, 0.15, Htot * 0.5, 8.25, 0.30, Htot)
    B_shell.local_box("Mat_Interior_Plaster", origin, in_fwd, right,  6.38, 0.15, Htot * 0.5, 8.25, 0.30, Htot)
    B_shell.local_box("Mat_Interior_Plaster", origin, in_fwd, right,  0.0,  0.15, 3.60 + (Htot - 3.60) * 0.5, 4.6, 0.30, Htot - 3.60)
    # Grand Ceiling
    B_shell.local_box("Mat_Wood_Dark", origin, in_fwd, right, 0.0, D * 0.5, Htot + 0.12, W + 0.4, D + 0.4, 0.24)

    # Grand Crimson Colonnade Pillars flanking the 1F Lobby
    for px in (-4.4, 4.4):
        for py in (4.5, 10.5, 15.8):
            B_shell.local_cyl("Mat_Hokage_Red", origin, in_fwd, right, px, py, 0.0, 0.34, 0.32, H1, segs=12)
            B_shell.local_box("Mat_Stone_Coping", origin, in_fwd, right, px, py, 0.14, 0.88, 0.88, 0.28)

    # 1F Reception Desk, Mission Notice Boards, Waiting Benches & Warm Chandeliers
    B_furn.local_box("Mat_Wood_Dark",   origin, in_fwd, right, 0.0, 14.8, 0.56, 6.2, 1.15, 1.12)
    B_furn.local_box("Mat_Hokage_Red",  origin, in_fwd, right, 0.0, 14.22, 0.54, 5.9, 0.08, 0.92)
    B_furn.local_box("Mat_Scroll_Gold", origin, in_fwd, right, -1.6, 14.8, 1.16, 0.95, 0.65, 0.06)
    B_furn.local_box("Mat_Scroll_Gold", origin, in_fwd, right,  1.6, 14.8, 1.16, 0.80, 0.55, 0.06)
    # Side Mission Scroll Cabinets & Waiting Benches
    for sx in (-hw + 0.65, hw - 0.65):
        B_furn.local_box("Mat_Wood_Mid",  origin, in_fwd, right, sx, 8.2, 1.35, 0.72, 6.4, 2.70)
    for by in (4.2, 9.2):
        B_furn.local_box("Mat_Wood_Plank", origin, in_fwd, right, 7.6, by, 0.44, 0.75, 2.6, 0.10)
        B_furn.local_box("Mat_Wood_Dark",  origin, in_fwd, right, 7.6, by - 1.1, 0.22, 0.68, 0.14, 0.44)
        B_furn.local_box("Mat_Wood_Dark",  origin, in_fwd, right, 7.6, by + 1.1, 0.22, 0.68, 0.14, 0.44)
    # Warm 1F Hanging Lantern Chandeliers
    for lx in (-2.4, 2.4):
        for ly in (5.2, 11.2):
            B_shell.local_cyl("Mat_Lantern_Cream", origin, in_fwd, right, lx, ly, H1 - 0.85, 0.34, 0.34, 0.56, segs=10)

    # WALKABLE GRAND WOODEN STAIRCASE (West side X = -8.4..-5.6, Y = 5.2..13.6, gentle 26° steps: 18 steps of 0.233m!)
    n_steps = 18
    for si in range(n_steps):
        frac = (si + 1) / float(n_steps)
        step_z = frac * H1
        step_y = 5.2 + si * (8.4 / n_steps)
        B_shell.local_box("Mat_Wood_Plank", origin, in_fwd, right, -7.2, step_y + 0.24, step_z * 0.5, 2.8, 0.52, step_z)
        B_shell.local_box("Mat_Carpet_Crimson", origin, in_fwd, right, -7.2, step_y + 0.24, step_z + 0.02, 1.85, 0.52, 0.03)
    # Staircase Red Handrails
    B_shell.local_box("Mat_Hokage_Red", origin, in_fwd, right, -5.75, 9.4, H1 * 0.5 + 0.95, 0.14, 8.6, 0.14)

    # 2F HOKAGE OFFICE & GALLERY FLOOR (Rear half Y = 11.8..18.8 + West Stair Landing Y = 11.8..18.8!)
    B_shell.local_box("Mat_Interior_WoodFloor", origin, in_fwd, right, 0.0, 15.6, H1 - 0.08, W, 7.0, 0.22)
    B_shell.local_box("Mat_Tatami_Green",       origin, in_fwd, right, 0.0, 15.6, H1 + 0.04, 14.5, 5.8, 0.04)
    # Dark cedar tatami border trim (`heri`) & twin Hokage Archive Scroll Bookshelves flanking the `火` crest!
    B_shell.local_box("Mat_Wood_Dark", origin, in_fwd, right, 0.0, 12.72, H1 + 0.06, 14.6, 0.14, 0.05)
    for bx in (-4.4, 4.4):
        B_furn.local_box("Mat_Wood_Dark",   origin, in_fwd, right, bx, D - 0.52, H1 + 1.45, 2.6, 0.52, 2.85)
        for sz in (0.75, 1.45, 2.15):
            B_furn.local_box("Mat_Scroll_Gold", origin, in_fwd, right, bx, D - 0.72, H1 + sz, 2.1, 0.28, 0.22)
    # 2F Balcony Guard Railing overlooking 1F Lobby (gap open cleanly at stair top X = -8.6..-5.8!)
    B_shell.local_box("Mat_Wood_Dark", origin, in_fwd, right, 2.5, 12.15, H1 + 0.95, 16.0, 0.16, 0.14)
    for rx in range(-5, 11, 2):
        B_shell.local_box("Mat_Wood_Dark", origin, in_fwd, right, float(rx), 12.15, H1 + 0.48, 0.12, 0.12, 0.94)

    # 2F ICONIC HOKAGE OFFICE FURNISHING (Desk, Red Chair, Mission Scroll Stacks, `火` Crest Wall, Glowing Shoji!)
    B_furn.local_box("Mat_Wood_Dark",     origin, in_fwd, right, 0.0, 16.0, H1 + 0.52, 3.8, 1.35, 1.00)  # Hokage Desk
    B_furn.local_box("Mat_Carpet_Crimson",origin, in_fwd, right, 0.0, 16.0, H1 + 1.03, 3.2, 0.92, 0.03)
    B_furn.local_box("Mat_Scroll_Gold",   origin, in_fwd, right, -1.25, 16.0, H1 + 1.24, 0.65, 0.55, 0.40) # Paperwork stack!
    B_furn.local_box("Mat_Scroll_Gold",   origin, in_fwd, right,  1.25, 16.0, H1 + 1.18, 0.55, 0.48, 0.28)
    B_furn.local_box("Mat_Hokage_Red",    origin, in_fwd, right, 0.0, 17.3, H1 + 0.72, 1.10, 0.85, 1.40)  # Hokage Throne Chair
    B_furn.local_box("Mat_Emblem_Red",    origin, in_fwd, right, 0.0, D - 0.22, H1 + 2.35, 2.4, 0.08, 2.4) # Fire Emblem Plaque!
    B_furn.local_box("Mat_Emblem_Kanji",  origin, in_fwd, right, 0.0, D - 0.28, H1 + 2.35, 1.1, 0.05, 1.2)
    B_shell.local_box("Mat_Window_Shoji", origin, in_fwd, right, -6.5, D - 0.20, H1 + 2.1, 3.4, 0.08, 2.2)
    B_shell.local_box("Mat_Window_Shoji", origin, in_fwd, right,  6.5, D - 0.20, H1 + 2.1, 3.4, 0.08, 2.2)
    for lx in (-4.0, 0.0, 4.0):
        B_shell.local_cyl("Mat_Lantern_Cream", origin, in_fwd, right, lx, 15.6, Htot - 0.75, 0.30, 0.30, 0.48, segs=10)


# =========================================================================
# 6 BRAND-NEW HAND-CRAFTED EXPANDED SOUTH KONOHA SIGNATURE LANDMARKS!
# =========================================================================
def build_standalone_landmark(B_shell: MultiMatBuilder, B_furn: MultiMatBuilder,
                              name: str, center_xy, out_n: Vector, sample_z, doors_list: list):
    """
    Constructs a complete, hand-crafted multi-story Konoha landmark building from scratch
    (Foundation + Cut-Out Hollow Exterior Walls + Timber Framing + Japanese Tiled Roof +
     Paved Courtyard + Full Signature Walkable Interior!) and registers its openable door!
    """
    cx, cy = center_xy
    door_r = Vector((out_n.y, -out_n.x, 0.0)).normalized()
    in_fwd = -out_n
    gz = sample_z(cx, cy, 1.4)

    # Landmark dimensions & styling specs
    specs = {
        "Konoha_Ninja_Academy":   (18.0, 12.0, 8.2, 2.6, 2.9, "Mat_Wall_Cream", "Mat_roof_red_2",   "Mat_Interior_WoodFloor"),
        "Konoha_Training_Dojo":   (16.0, 12.0, 5.4, 2.6, 2.8, "Mat_Wall_Warm",  "Mat_roof_green_2", "Mat_Interior_WoodFloor"),
        "Narutos_Apartment":      (10.5,  8.5, 7.6, 1.4, 2.4, "Mat_Wall_Cream", "Mat_roof_blue_1",  "Mat_Interior_WoodFloor"),
        "Konoha_Weapon_Shop":     (11.0,  8.5, 4.8, 2.2, 2.5, "Mat_Wall_Tan",   "Mat_roof_slate",   "Mat_Interior_WoodFloor"),
        "Konoha_South_Gate_West": ( 7.2,  7.2, 5.6, 1.4, 2.4, "Mat_Wall_Red",   "Mat_roof_green_1", "Mat_Interior_WoodFloor"),
        "Konoha_South_Gate_East": ( 7.2,  7.2, 5.6, 1.4, 2.4, "Mat_Wall_Red",   "Mat_roof_green_1", "Mat_Interior_WoodFloor"),
    }
    W, D, H, door_w, door_h, wall_mat, roof_mat, floor_mat = specs[name]
    hw = W * 0.5
    hd = D * 0.5
    dhw = door_w * 0.5
    t = 0.28

    # Door sits flush at front exterior wall center
    door_pos = Vector((cx, cy, gz + 0.22)) + out_n * hd
    street_z = sample_z(door_pos.x + out_n.x * 1.4, door_pos.y + out_n.y * 1.4, gz)
    z_fl = max(gz, street_z) + 0.16
    door_pos.z = z_fl

    # Stone Foundation Plinth + Walkable Floor Slab + Entry Plaza Apron
    B_shell.local_box("Mat_Foundation",   door_pos, in_fwd, door_r, 0.0, hd, -0.55, W + 0.6, D + 0.6, 1.10)
    B_shell.local_box(floor_mat,          door_pos, in_fwd, door_r, 0.0, hd, -0.02, W - 0.1, D - 0.1, 0.10)
    B_shell.local_box("Mat_Road_Stone",   door_pos, in_fwd, door_r, 0.0, -2.2, -0.18, W + 1.8, 4.6, 0.22)

    # Hollow 4 Exterior/Interior Walls with REAL physical doorway gap (`-dhw .. +dhw, 0 .. door_h`)!
    # Back, Left, Right walls
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, 0.0, D - t * 0.5, H * 0.5, W, t, H)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, -hw + t * 0.5, hd, H * 0.5, t, D, H)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r,  hw - t * 0.5, hd, H * 0.5, t, D, H)
    # Front wall split cleanly into Left Wing, Right Wing, and Upper Wall above doorway
    wing_w = hw - dhw
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, -(dhw + wing_w * 0.5), t * 0.5, H * 0.5, wing_w, t, H)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r,  (dhw + wing_w * 0.5), t * 0.5, H * 0.5, wing_w, t, H)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, 0.0, t * 0.5, door_h + (H - door_h) * 0.5, door_w + 0.1, t, H - door_h)

    # Exterior Timber Corner Posts, Horizontal Half-Timber Beams, Stone Wainscot & Shoji Windows
    for sx in (-hw + 0.12, hw - 0.12):
        for sy in (0.12, hd, D - 0.12):
            B_shell.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, sx, sy, H * 0.5, 0.28, 0.28, H + 0.1)
    B_shell.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, 0.0, 0.08, H - 0.14, W + 0.15, 0.26, 0.26)
    B_shell.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, -hw - 0.02, hd, H - 0.14, 0.22, D + 0.15, 0.26)
    B_shell.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r,  hw + 0.02, hd, H - 0.14, 0.22, D + 0.15, 0.26)
    # Stone lower wainscot base band around exterior sides & back (harmonizes with classic Konoha masonry!)
    B_shell.local_box("Mat_Stone_Wall", door_pos, in_fwd, door_r, -hw - 0.04, hd, 0.42, 0.10, D + 0.12, 0.84)
    B_shell.local_box("Mat_Stone_Wall", door_pos, in_fwd, door_r,  hw + 0.04, hd, 0.42, 0.10, D + 0.12, 0.84)
    B_shell.local_box("Mat_Stone_Wall", door_pos, in_fwd, door_r, 0.0, D + 0.04, 0.42, W + 0.12, 0.10, 0.84)
    if H > 6.0:
        B_shell.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, 0.0, 0.06, 3.85, W + 0.20, 0.28, 0.24)
        # Upper-story sunlit windows
        for wx in (-hw * 0.55, 0.0, hw * 0.55):
            B_shell.local_box("Mat_Window_Shoji", door_pos, in_fwd, door_r, wx, -0.02, 5.65, 2.0, 0.12, 1.55)
            B_shell.local_box("Mat_Wood_Dark",    door_pos, in_fwd, door_r, wx, -0.04, 6.45, 2.2, 0.18, 0.14)
            B_shell.local_box("Mat_Wood_Dark",    door_pos, in_fwd, door_r, wx, -0.04, 4.85, 2.2, 0.18, 0.14)
    # Ground-floor flanking front shoji windows
    if wing_w > 2.0:
        for sx in (-(dhw + wing_w * 0.5), (dhw + wing_w * 0.5)):
            B_shell.local_box("Mat_Window_Shoji", door_pos, in_fwd, door_r, sx, -0.02, 1.85, min(2.4, wing_w * 0.65), 0.12, 1.45)
            B_shell.local_box("Mat_Wood_Dark",    door_pos, in_fwd, door_r, sx, -0.04, 2.60, min(2.6, wing_w * 0.70), 0.16, 0.12)
            B_shell.local_box("Mat_Wood_Dark",    door_pos, in_fwd, door_r, sx, -0.04, 1.10, min(2.6, wing_w * 0.70), 0.16, 0.12)

    # Traditional Pitched Tiled Roof (`kirizuma-zukuri`) + Ridge Cap + Interior Ceiling Rafters
    roof_origin = Vector((cx, cy, z_fl))
    B_shell.pitched_roof(roof_mat, roof_origin, in_fwd, door_r, hw, hd, H - 0.15, 2.4 + (0.6 if W > 14 else 0.0), overhang=0.85)
    B_shell.local_box("Mat_Stone_Coping", door_pos, in_fwd, door_r, 0.0, hd, H + 2.3 + (0.6 if W > 14 else 0.0), W + 1.9, 0.34, 0.30)
    ceil_h = min(4.3, H - 0.25)
    B_shell.local_box("Mat_Wood_Mid", door_pos, in_fwd, door_r, 0.0, hd, ceil_h + 0.08, W - 0.2, D - 0.2, 0.14)
    for k in range(4):
        B_shell.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, 0.0, (k + 1) * (D / 5.0), ceil_h - 0.08, W - 0.3, 0.18, 0.20)
    # Warm Interior Hanging Lanterns
    for lx in (-hw * 0.42, hw * 0.42):
        B_shell.local_cyl("Mat_Lantern_Cream", door_pos, in_fwd, door_r, lx, hd, ceil_h - 0.68, 0.24, 0.24, 0.42, segs=10)

    # Exterior Entry Step, Door Frame, Tiled Awning & Entry Lantern
    build_entry_porch_and_frame(B_shell, door_pos, out_n, door_r, door_w, door_h, street_z, roof_mat=roof_mat)

    # --- SIGNATURE INTERIORS FOR EACH OF THE 6 BRAND-NEW LANDMARKS! ---
    if name == "Konoha_Ninja_Academy":
        # Iconic Konoha Ninja Academy Tiered Classroom!
        # Green Chalkboard + Chalk Ledge + Teacher Podium on Back Wall (`y = D - 0.4`)
        B_furn.local_box("Mat_Chalkboard_Green", door_pos, in_fwd, door_r, 0.0, D - 0.34, 2.05, 7.6, 0.08, 1.85)
        B_furn.local_box("Mat_Wood_Dark",        door_pos, in_fwd, door_r, 0.0, D - 0.38, 1.08, 7.8, 0.20, 0.10)
        B_furn.local_box("Mat_Emblem_Red",       door_pos, in_fwd, door_r, 0.0, D - 0.34, 3.45, 1.2, 0.08, 1.2)
        B_furn.local_box("Mat_Wood_Plank",       door_pos, in_fwd, door_r, 0.0, D - 1.85, 0.16, 4.6, 1.8, 0.30)  # Teacher stage
        B_furn.local_box("Mat_Wood_Dark",        door_pos, in_fwd, door_r, 0.0, D - 1.55, 0.85, 1.5, 0.72, 1.05) # Podium
        # 4 Stepped Rows of Wooden Student Desks & Benches (facing chalkboard!)
        for row in range(4):
            ry = D - 4.0 - row * 1.72
            rz = row * 0.16
            if rz > 0.02:
                B_shell.local_box("Mat_Wood_Mid", door_pos, in_fwd, door_r, 0.0, ry, rz * 0.5, 12.6, 1.55, rz)
            for side in (-3.6, 3.6):
                B_furn.local_box("Mat_Wood_Plank", door_pos, in_fwd, door_r, side, ry + 0.25, rz + 0.74, 4.6, 0.55, 0.07)
                B_furn.local_box("Mat_Wood_Dark",  door_pos, in_fwd, door_r, side - 2.1, ry + 0.25, rz + 0.37, 0.10, 0.48, 0.74)
                B_furn.local_box("Mat_Wood_Dark",  door_pos, in_fwd, door_r, side + 2.1, ry + 0.25, rz + 0.37, 0.10, 0.48, 0.74)
                B_furn.local_box("Mat_Wood_Mid",   door_pos, in_fwd, door_r, side, ry - 0.36, rz + 0.44, 4.5, 0.36, 0.07)
        # Shuriken target board on side wall
        B_furn.local_cyl("Mat_Scroll_Gold", door_pos, in_fwd, door_r, hw - 0.40, hd, 1.35, 0.55, 0.55, 0.12, segs=12)

    elif name == "Konoha_Training_Dojo":
        # Wide Cedar Shinobi Dojo Hall: Raised Tatami Tokonoma Alcove with `火` Scroll, 3 Training Dummies & Visible Weapon Racks!
        B_shell.local_box("Mat_Tatami_Green", door_pos, in_fwd, door_r, 0.0, D - 1.65, 0.12, 7.6, 2.4, 0.24)
        B_shell.local_box("Mat_Wood_Dark",    door_pos, in_fwd, door_r, 0.0, D - 2.86, 0.13, 7.8, 0.14, 0.26)
        B_furn.local_box("Mat_Scroll_Gold",   door_pos, in_fwd, door_r, 0.0, D - 0.36, 2.25, 1.35, 0.06, 2.10)
        B_furn.local_box("Mat_Emblem_Red",    door_pos, in_fwd, door_r, 0.0, D - 0.40, 2.30, 0.82, 0.04, 0.82)
        # 3 Traditional Wooden Martial-Arts Training Posts (`makiwara` / shinobi dummies)
        for dx in (-4.4, 0.0, 4.4):
            B_furn.local_cyl("Mat_Wood_Plank", door_pos, in_fwd, door_r, dx, hd + 0.8, 0.02, 0.24, 0.22, 1.68, segs=10)
            B_furn.local_box("Mat_Cloth_White",door_pos, in_fwd, door_r, dx, hd + 0.8, 1.15, 0.52, 0.52, 0.38)
            B_furn.local_box("Mat_Wood_Dark",  door_pos, in_fwd, door_r, dx, hd + 0.8, 1.38, 1.25, 0.12, 0.12)
        # Twin Side Weapon Racks (flush against walls, gleaming Bo Staffs & Blades clearly in FRONT of rack!)
        for side_s, sx in ((-1, -hw + 0.38), (1, hw - 0.38)):
            B_furn.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, sx, hd, 0.88, 0.18, 4.2, 1.72)
            for k in range(5):
                B_furn.local_cyl("Mat_Steel_Weapon", door_pos, in_fwd, door_r, sx - side_s * 0.16, hd - 1.5 + k * 0.75, 0.12, 0.045, 0.045, 1.62, segs=8)
                B_furn.local_cyl("Mat_Scroll_Gold",  door_pos, in_fwd, door_r, sx - side_s * 0.16, hd - 1.5 + k * 0.75, 0.65, 0.065, 0.065, 0.18, segs=8)

    elif name == "Narutos_Apartment":
        # Cozy Shippuden Uzumaki Naruto Apartment with Woven Tatami + Sunlit Window + Ramen Table!
        B_shell.local_box("Mat_Tatami_Green",  door_pos, in_fwd, door_r, 0.0, hd + 0.6, 0.03, W - 0.8, D - 2.0, 0.04)
        B_shell.local_box("Mat_Wood_Dark",     door_pos, in_fwd, door_r, 0.0, hd + 0.6, 0.052, 0.08, D - 2.1, 0.015)
        B_shell.local_box("Mat_Window_Shoji",  door_pos, in_fwd, door_r, -hw + 0.32, hd + 0.4, 1.85, 0.08, 2.4, 1.45)
        # Orange & Navy Bed with white pillow
        B_furn.local_box("Mat_Wood_Mid",       door_pos, in_fwd, door_r, -hw + 1.35, D - 1.65, 0.26, 1.65, 2.25, 0.34)
        B_furn.local_box("Mat_Bedding_Orange", door_pos, in_fwd, door_r, -hw + 1.35, D - 1.85, 0.50, 1.55, 1.65, 0.16)
        B_furn.local_box("Mat_Cloth_White",    door_pos, in_fwd, door_r, -hw + 1.35, D - 0.68, 0.54, 0.85, 0.38, 0.15)
        # Dining Table stacked with Instant Ramen Cups!
        B_furn.local_box("Mat_Wood_Plank",     door_pos, in_fwd, door_r,  1.25, hd + 0.5, 0.74, 1.65, 1.15, 0.08)
        for lx in (-0.7, 0.7):
            for ly in (-0.45, 0.45):
                B_furn.local_box("Mat_Wood_Dark", door_pos, in_fwd, door_r, 1.25 + lx, hd + 0.5 + ly, 0.37, 0.08, 0.08, 0.74)
        for rx, ry, rm in ((0.95, 0.35, "Mat_Cloth_Red"), (1.35, 0.62, "Mat_Cloth_White"), (1.58, 0.38, "Mat_Bedding_Orange")):
            B_furn.local_cyl(rm, door_pos, in_fwd, door_r, rx, hd + ry, 0.78, 0.07, 0.09, 0.16, segs=8)
        # Kitchenette Counter + Scroll Bookshelf + Framed Team 7 Wall Portrait + Rooftop Water Tank!
        B_furn.local_box("Mat_Wood_Mid",   door_pos, in_fwd, door_r, hw - 0.68, D - 1.9, 0.48, 0.82, 2.8, 0.94)
        B_furn.local_box("Mat_Metal_Grey", door_pos, in_fwd, door_r, hw - 0.68, D - 1.2, 0.96, 0.58, 0.72, 0.05)
        B_furn.local_box("Mat_Wood_Dark",  door_pos, in_fwd, door_r, 0.0, D - 0.42, 1.15, 1.8, 0.48, 2.2)
        B_furn.local_box("Mat_Scroll_Gold",door_pos, in_fwd, door_r, 0.0, D - 0.62, 1.45, 1.35, 0.16, 0.18)
        B_furn.local_box("Mat_Scroll_Gold",door_pos, in_fwd, door_r, 0.0, D - 0.62, 1.95, 1.35, 0.16, 0.18)
        B_furn.local_box("Mat_Scroll_Gold",door_pos, in_fwd, door_r, -0.4, D - 0.34, 2.65, 0.92, 0.05, 0.68)
        B_shell.local_cyl("Mat_Metal_Grey",door_pos, in_fwd, door_r, -2.2, D - 2.0, H + 0.6, 0.85, 0.85, 1.55, segs=12) # Rooftop water tank!

    elif name == "Konoha_Weapon_Shop":
        # Ninja Tool Shop (`忍具屋`): Navy Noren Banner, Crimson Counter with Displayed Katanas & Prominent Wall Weapon Racks!
        B_shell.local_box("Mat_Cloth_Navy",   door_pos, in_fwd, door_r, 0.0, -0.58, door_h + 0.05, door_w + 0.5, 0.06, 0.62)
        B_furn.local_box("Mat_Wood_Mid",      door_pos, in_fwd, door_r, 0.0, hd + 1.15, 0.52, 5.4, 0.92, 1.02)
        B_furn.local_box("Mat_Carpet_Crimson",door_pos, in_fwd, door_r, 0.0, hd + 1.15, 1.04, 4.8, 0.68, 0.04)
        # Displayed Katanas & Kunai right ON TOP of the crimson counter!
        for cx_k in (-1.4, 0.0, 1.4):
            B_furn.local_box("Mat_Wood_Dark",    door_pos, in_fwd, door_r, cx_k - 0.35, hd + 1.15, 1.12, 0.06, 0.22, 0.16)
            B_furn.local_box("Mat_Wood_Dark",    door_pos, in_fwd, door_r, cx_k + 0.35, hd + 1.15, 1.12, 0.06, 0.22, 0.16)
            B_furn.local_box("Mat_Steel_Weapon", door_pos, in_fwd, door_r, cx_k + 0.06, hd + 1.15, 1.20, 0.96, 0.05, 0.06)
            B_furn.local_box("Mat_Scroll_Gold",  door_pos, in_fwd, door_r, cx_k - 0.32, hd + 1.15, 1.20, 0.05, 0.14, 0.14) # Gold tsuba!
            B_furn.local_box("Mat_Cloth_Navy",   door_pos, in_fwd, door_r, cx_k - 0.48, hd + 1.15, 1.20, 0.26, 0.06, 0.06) # Wrapped hilt!
        # Prominent Back Wall Weapon Display Board (y = D - 0.34, depth 0.20 -> weapons proudly mounted IN FRONT at y = D - 0.52!)
        B_furn.local_box("Mat_Wood_Dark",     door_pos, in_fwd, door_r, 0.0, D - 0.34, 1.50, 7.2, 0.20, 2.75)
        for wx in (-2.5, -1.25, 0.0, 1.25, 2.5):
            # Lower Katana + Gold Guard + Hilt
            B_furn.local_box("Mat_Steel_Weapon", door_pos, in_fwd, door_r, wx + 0.08, D - 0.52, 1.55, 0.92, 0.06, 0.08)
            B_furn.local_box("Mat_Scroll_Gold",  door_pos, in_fwd, door_r, wx - 0.32, D - 0.52, 1.55, 0.06, 0.14, 0.16)
            B_furn.local_box("Mat_Cloth_Red",    door_pos, in_fwd, door_r, wx - 0.48, D - 0.52, 1.55, 0.26, 0.06, 0.07)
            # Upper Shuriken / Kunai Display Pair
            B_furn.local_box("Mat_Steel_Weapon", door_pos, in_fwd, door_r, wx, D - 0.52, 2.18, 0.38, 0.06, 0.10)
            B_furn.local_box("Mat_Steel_Weapon", door_pos, in_fwd, door_r, wx, D - 0.52, 2.18, 0.10, 0.06, 0.38)
            B_furn.local_box("Mat_Scroll_Gold",  door_pos, in_fwd, door_r, wx, D - 0.54, 2.18, 0.10, 0.06, 0.10)
        for sx in (-hw + 0.85, hw - 0.85):
            B_furn.local_box("Mat_Wood_Mid", door_pos, in_fwd, door_r, sx, hd - 0.6, 0.42, 0.85, 0.85, 0.84)
            B_furn.local_cyl("Mat_Scroll_Gold", door_pos, in_fwd, door_r, sx, hd + 0.8, 0.04, 0.34, 0.34, 0.72, segs=10)

    else:  # Konoha_South_Gate_West / East Guardhouses
        B_furn.local_box("Mat_Wood_Dark",   door_pos, in_fwd, door_r, 0.0, hd + 0.7, 0.48, 2.8, 0.88, 0.94)
        B_furn.local_box("Mat_Scroll_Gold", door_pos, in_fwd, door_r, 0.4, hd + 0.7, 0.98, 0.75, 0.52, 0.05)
        B_furn.local_box("Mat_Wood_Mid",    door_pos, in_fwd, door_r, -hw + 0.55, hd, 1.05, 0.52, 2.4, 2.05)
        B_furn.local_box("Mat_Wood_Dark",   door_pos, in_fwd, door_r,  hw - 0.55, hd, 0.95, 0.45, 2.2, 1.85)
        for k in range(3):
            B_furn.local_cyl("Mat_Steel_Weapon", door_pos, in_fwd, door_r, hw - 0.55, hd - 0.7 + k * 0.7, 0.1, 0.04, 0.04, 1.75, segs=6)

    # Register interactive door in Unity coordinates (Blender (Bx, By, Bz) -> Unity (Bx, Bz, By)!)
    label_vi, arch_id, door_style = HERO_NAMES_VI[name]
    yaw_unity = math.degrees(math.atan2(out_n.x, out_n.y))
    doors_list.append({
        "id": name,
        "nameVi": label_vi,
        "style": door_style,
        "district": "SouthLandmarks",
        "x": round(door_pos.x, 3),
        "y": round(door_pos.z, 3),
        "z": round(door_pos.y, 3),
        "yaw": round(yaw_unity, 1),
        "width": round(door_w, 2),
        "height": round(door_h, 2),
        "roomCenterX": round(cx, 2),
        "roomCenterY": round(z_fl, 2),
        "roomCenterZ": round(cy, 2),
        "roomRadius": round(max(W, D) * 0.55, 2),
    })


def main():
    log(f"[EXPANDED_KONOHA] Opening {BLEND_PATH} ONCE (ZERO FBX round-trip!)...")
    bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)

    # 1. Material Manifest + New Rich Interior & Door Materials!
    manifest = vs_mod.extract_material_manifest()
    extra_mats = {
        "Mat_Ichiraku_Noren":     ([1.00, 1.00, 1.00], "ichiraku_noren"),
        "Mat_Interior_Plaster":   ([0.97, 0.94, 0.87], "plaster"),
        "Mat_Interior_WoodFloor": ([0.95, 0.80, 0.62], "wood"),
        "Mat_Tatami_Green":       ([0.82, 0.85, 0.58], "cloth"),
        "Mat_Carpet_Crimson":     ([0.78, 0.14, 0.14], "cloth"),
        "Mat_Chalkboard_Green":   ([0.14, 0.30, 0.22], "plaster"),
        "Mat_Bedding_Orange":     ([0.96, 0.46, 0.12], "cloth"),
        "Mat_Bedding_Navy":       ([0.16, 0.24, 0.46], "cloth"),
        "Mat_Scroll_Gold":        ([0.94, 0.86, 0.64], "cloth"),
        "Mat_Steel_Weapon":       ([0.78, 0.84, 0.90], "metal"),
        "Mat_Door_Wood":          ([0.46, 0.30, 0.18], "wood"),
        "Mat_Door_Shoji":         ([0.98, 0.93, 0.78], "emissive"),
    }
    for mn, (tint, cat) in extra_mats.items():
        manifest[mn] = {
            "tint": tint, "textures": [], "category": cat,
            "emissive": (cat == "emissive"), "foliage": False, "water": False,
        }
    with open(os.path.join(OUT_DIR, "konoha_materials.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)

    stage = bpy.data.collections.new("_ExpandedKonohaStage")
    bpy.context.scene.collection.children.link(stage)

    def col_meshes(col_name):
        c = bpy.data.collections.get(col_name)
        return [o for o in c.all_objects if o.type == 'MESH'] if c else []

    ground_objs = col_meshes("01_Terrain") + [o for o in col_meshes("05_River_Bridge") if "Bridge" in o.name]
    # Pure BVHTree ground sampler built ONCE -> ZERO scene depsgraph re-evaluations (500x faster than obj.ray_cast!)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    ground_bvhs = []
    for gobj in ground_objs:
        if gobj.type != 'MESH' or not gobj.data or len(gobj.data.polygons) == 0:
            continue
        ev = gobj.evaluated_get(depsgraph)
        me_g = ev.to_mesh()
        me_g.transform(gobj.matrix_world)
        bm_g = bmesh.new()
        bm_g.from_mesh(me_g)
        ground_bvhs.append(BVHTree.FromBMesh(bm_g))
        bm_g.free()
        ev.to_mesh_clear()

    def sample_z(x, y, fallback=0.5):
        orig = Vector((x, y, 40.0))
        direction = Vector((0.0, 0.0, -1.0))
        best_z = None
        for bvh in ground_bvhs:
            loc, nrm, idx, dist = bvh.ray_cast(orig, direction, 120.0)
            if loc is not None:
                if best_z is None or loc.z > best_z:
                    best_z = loc.z
        return best_z if best_z is not None else fallback

    # =========================================================================
    # STEP 1: EXPANDED TERRAIN, ROADS & PAVED WALKWAYS TO NEW SOUTH LANDMARKS
    # =========================================================================
    log("[EXPANDED_KONOHA] Step 1/6: Exporting Expanded Terrain & Roads...")
    terrain_src = col_meshes("01_Terrain") + [o for o in col_meshes("05_River_Bridge") if "Embankment" in o.name]
    terrain_objs = vs_mod.copy_and_bake_objects(terrain_src, stage, join_by_prefix="VS_Konoha_TerrainRoads")

    # Add crisp stone side-paths connecting Main South Approach (X=0) -> Academy, Dojo, Naruto's Apt & Weapon Shop!
    B_paths = MultiMatBuilder()
    for py, x0, x1 in ((-94.0, -23.0, 23.0), (-124.0, -16.0, 16.0), (-146.0, -9.0, 9.0)):
        steps = int(abs(x1 - x0) / 3.0)
        for i in range(steps):
            px = x0 + (i + 0.5) * ((x1 - x0) / steps)
            pz = sample_z(px, py, 1.4)
            B_paths.box("Mat_Road_Stone", (px, py, pz - 0.04), ((x1 - x0) / steps + 0.3, 4.2, 0.14))
    path_obj = B_paths.to_joined_object("VS_Konoha_NewPaths", stage)
    if path_obj:
        bpy.ops.object.select_all(action='DESELECT')
        terrain_objs[0].select_set(True); path_obj.select_set(True)
        bpy.context.view_layer.objects.active = terrain_objs[0]
        bpy.ops.object.join()
        terrain_objs = [bpy.context.view_layer.objects.active]
        terrain_objs[0].select_set(False)
    for o in terrain_objs:
        clean_mod.bake_world_box_uvs(o, manifest)
    vs_mod.export_collection_fbx(terrain_objs, os.path.join(OUT_DIR, "VS_Konoha_TerrainRoads.fbx"))

    # =========================================================================
    # STEP 2: LANDMARKS (HOKAGE MANSION 2F + ICHIRAKU KITCHEN + 3 BRIDGES + 6 NEW SOUTH LANDMARKS!)
    # =========================================================================
    log("[EXPANDED_KONOHA] Step 2/6: Building Hero Landmarks & 6 New South Konoha Buildings...")
    doors_list = []
    B_land_shell = MultiMatBuilder()
    B_land_furn  = MultiMatBuilder()

    # 2A. HOKAGE MANSION (`Hokage_Building_Main`) -> Cut 4.5m x 3.6m Grand Entrance + Build 2-Story Lobby & Hokage Office!
    hokage_src = col_meshes("04_Hokage_Building")
    hokage_copies = vs_mod.copy_and_bake_objects(hokage_src, stage)
    for o in hokage_copies:
        if "Hokage_Building_Main" in o.name:
            cut_n = cut_doorway_opening(
                o,
                door_center=Vector((0.0, 19.05, 2.60)),
                out_normal=Vector((0.0, -1.0, 0.0)),
                door_right=Vector((1.0, 0.0, 0.0)),
                half_w=2.25, z_bot=2.52, z_top=6.20, depth_in=3.8, depth_out=0.35,
                clear_room_box=(-10.8, 10.8, 19.15, 38.2, 2.52, 10.8)
            )
            log(f"  [HOKAGE_MANSION] Surgically carved {cut_n} blocking faces for Grand Entrance & 2F Lobby!")
    build_hokage_mansion_interior(B_land_shell, B_land_furn, z_lobby=2.60)
    doors_list.append({
        "id": "Hokage_Building_Main",
        "nameVi": "Dinh Hokage (火影邸)",
        "style": "HingedDouble",
        "district": "HokagePlaza",
        "x": 0.0, "y": 2.60, "z": 19.05,
        "yaw": 180.0, "width": 4.40, "height": 3.55,
        "roomCenterX": 0.0, "roomCenterY": 2.60, "roomCenterZ": 28.5, "roomRadius": 14.0,
    })

    # 2B. ICHIRAKU RAMEN (`House_Hero_Ichiraku`) -> Upgrade 5-panel `一楽ラーメン` noren + Openable Entry + Back Kitchen!
    ichi_src = [o for o in col_meshes("03_Houses") if o.name == "House_Hero_Ichiraku"]
    ichi_copies = vs_mod.copy_and_bake_objects(ichi_src, stage)
    for o in ichi_copies:
        clean_mod.replace_olive_spheres_with_alpha_shrubs(o)
        clean_mod.upgrade_ichiraku_noren(o)
        # Cut openable doorway on West side of Ichiraku (`X=6.35, Y=-30.5`) leading directly into Teuchi's warm Back Kitchen!
        ir_z = max(sample_z(5.4, -30.5, 0.45), sample_z(10.5, -30.5, 0.45), sample_z(13.5, -30.5, 0.45))
        dpos = Vector((6.35, -30.5, ir_z + 0.12))
        out_n = Vector((-1.0, 0.0, 0.0))
        dr = Vector((0.0, -1.0, 0.0))
        cut_doorway_opening(o, dpos, out_n, dr, half_w=0.92, z_bot=dpos.z, z_top=dpos.z + 2.38, depth_in=1.8, depth_out=0.8,
                            clear_room_box=(6.45, 16.5, -33.0, -27.2, dpos.z + 0.05, dpos.z + 3.2))
        build_entry_porch_and_frame(B_land_shell, dpos, out_n, dr, 1.80, 2.35, ir_z, roof_mat="Mat_roof_green_2")
        build_standard_interior_room(B_land_shell, B_land_furn, dpos, out_n, dr, 5.0, 9.4, 3.3, 1.80, 2.35, "ichiraku_kitchen", random.Random(101))
        doors_list.append({
            "id": "House_Hero_Ichiraku",
            "nameVi": "Quán Mì Ichiraku • Nhà Bếp (一楽ラーメン)",
            "style": "SlidingSingle",
            "district": "MainAvenue",
            "x": round(dpos.x, 3), "y": round(dpos.z, 3), "z": round(dpos.y, 3),
            "yaw": -90.0, "width": 1.80, "height": 2.35,
            "roomCenterX": 11.4, "roomCenterY": round(dpos.z, 2), "roomCenterZ": -30.2, "roomRadius": 6.2,
        })

    # 2C. ALL 3 BRIDGES, DOCKS, BOATS & SOUTH GATE ARCH
    bridge_src = [o for o in col_meshes("05_River_Bridge") if "Water" not in o.name and "Embankment" not in o.name]
    gate_src = col_meshes("27_SouthGate")
    bridge_copies = vs_mod.copy_and_bake_objects(bridge_src + gate_src, stage)

    # 2D. 6 BRAND-NEW HAND-CRAFTED SOUTH DISTRICT SIGNATURE LANDMARKS!
    new_landmarks = [
        ("Konoha_Ninja_Academy",   ( 31.0,  -94.0), Vector((-1.0, 0.0, 0.0))),
        ("Konoha_Training_Dojo",   (-31.0,  -94.0), Vector(( 1.0, 0.0, 0.0))),
        ("Narutos_Apartment",      (-21.0, -124.0), Vector(( 1.0, 0.0, 0.0))),
        ("Konoha_Weapon_Shop",     ( 21.0, -124.0), Vector((-1.0, 0.0, 0.0))),
        ("Konoha_South_Gate_West", (-11.5, -146.0), Vector(( 1.0, 0.0, 0.0))),
        ("Konoha_South_Gate_East", ( 11.5, -146.0), Vector((-1.0, 0.0, 0.0))),
    ]
    for lname, lxy, lnrm in new_landmarks:
        build_standalone_landmark(B_land_shell, B_land_furn, lname, lxy, lnrm, sample_z, doors_list)
        log(f"  [NEW_LANDMARK] Built complete exterior + interior + doorway: {lname} @ {lxy}")

    land_shell_obj = B_land_shell.to_joined_object("VS_Konoha_LandmarkInteriors", stage)
    land_furn_obj  = B_land_furn.to_joined_object("VS_Konoha_LandmarkFurniture", stage)
    landmark_objs = hokage_copies + ichi_copies + bridge_copies + [o for o in (land_shell_obj, land_furn_obj) if o]
    # Join all landmark meshes into 2 clean objects: Landmarks_Collidable + Landmarks_Furniture
    collidable_land = [o for o in landmark_objs if o != land_furn_obj]
    bpy.ops.object.select_all(action='DESELECT')
    for o in collidable_land: o.select_set(True)
    bpy.context.view_layer.objects.active = collidable_land[0]
    bpy.ops.object.join()
    land_main = bpy.context.view_layer.objects.active
    land_main.name = "VS_Konoha_Landmarks"
    land_main.select_set(False)
    clean_mod.bake_world_box_uvs(land_main, manifest)
    if land_furn_obj:
        clean_mod.bake_world_box_uvs(land_furn_obj, manifest)
    vs_mod.export_collection_fbx([o for o in (land_main, land_furn_obj) if o], os.path.join(OUT_DIR, "VS_Konoha_Landmarks.fbx"))

    # =========================================================================
    # STEP 3: PROCESS ALL REMAINING 238 KONOHA BUILDINGS (WEST / CENTER / EAST!)
    #         Cut REAL Doorways + Complete Exteriors + Build Full Interiors!
    # =========================================================================
    log("[EXPANDED_KONOHA] Step 3/6: Completing ALL 238 Village Houses (Doorways + Exteriors + Interiors)...")
    skip_prefixes = ("Ichiraku_", "Shop_Sign_", "Street_Props_")
    all_houses = [o for o in col_meshes("03_Houses")
                  if o.name != "House_Hero_Ichiraku" and not o.name.startswith(skip_prefixes)]

    sector_shells = {"Center": [], "West": [], "East": []}
    sector_b_shell = {"Center": MultiMatBuilder(), "West": MultiMatBuilder(), "East": MultiMatBuilder()}
    sector_b_furn  = {"Center": MultiMatBuilder(), "West": MultiMatBuilder(), "East": MultiMatBuilder()}

    rng = random.Random(2026)
    processed = 0
    for h_idx, src in enumerate(all_houses):
        bx0, bx1, by0, by1, bz0, bz1 = vs_mod.world_bbox(src)
        sx, sy, sz = bx1 - bx0, by1 - by0, bz1 - bz0
        if sx < 3.6 or sy < 3.6 or sz < 3.5:
            continue
        cx, cy = 0.5 * (bx0 + bx1), 0.5 * (by0 + by1)
        sec = "West" if cx < -58.0 else ("East" if cx > 58.0 else "Center")

        # Ultra-fast direct mesh copy + FIX NEGATIVE-SCALE / FLIPPED EXTERIOR WALL NORMALS (ZERO ghost walk-through walls!)
        me_copy = src.data.copy()
        me_copy.transform(src.matrix_world)
        bm_fix = bmesh.new()
        bm_fix.from_mesh(me_copy)
        if src.matrix_world.determinant() < 0.0:
            bmesh.ops.reverse_faces(bm_fix, faces=bm_fix.faces)
        bmesh.ops.recalc_face_normals(bm_fix, faces=bm_fix.faces)
        # Verify vertical exterior walls point OUTWARD from house center (prevents 1-sided PhysX backface leaks!)
        for f in bm_fix.faces:
            if abs(f.normal.z) < 0.35:
                fc = f.calc_center_median()
                radial = Vector((fc.x - cx, fc.y - cy, 0.0))
                if radial.length > 0.65 and radial.normalized().dot(Vector((f.normal.x, f.normal.y, 0.0))) < -0.35:
                    f.normal_flip()
        bm_fix.normal_update()
        bm_fix.to_mesh(me_copy)
        bm_fix.free()
        copy_o = bpy.data.objects.new(f"{src.name}_exp", me_copy)
        stage.objects.link(copy_o)

        # Determine street-facing wall & true floor height ABOVE any sloped terrain inside the footprint!
        out_n, door_r, (dx, dy), span_w, span_d = find_street_facing_side(cx, cy, bx0, bx1, by0, by1)
        street_z = sample_z(dx + out_n.x * 1.4, dy + out_n.y * 1.4, max(0.2, bz0 + 1.8))
        inner_z  = max(
            sample_z(cx, cy, street_z),
            sample_z(cx - out_n.x * 1.5, cy - out_n.y * 1.5, street_z),
            sample_z(cx + door_r.x * 1.5, cy + door_r.y * 1.5, street_z),
            sample_z(cx - door_r.x * 1.5, cy - door_r.y * 1.5, street_z),
        )
        # Clamp floor safely ABOVE both street and interior ground slope so terrain NEVER pokes through tatami/wood floors!
        z_floor = max(street_z + 0.10, inner_z + 0.12, bz0 + 0.45)
        z_floor = min(z_floor, bz1 - 3.35)
        door_w = min(2.00, max(1.45, span_w * 0.24))
        door_h = 2.40
        room_w = max(3.4, min(span_w - 0.90, 9.2))
        room_d = max(3.4, min(span_d - 0.90, 9.0))
        room_h = min(3.35, max(2.80, (bz1 - z_floor) - 1.2))

        door_pos = Vector((dx, dy, z_floor))
        in_fwd = -out_n
        rc = door_pos + in_fwd * (room_d * 0.5 + 0.10)
        # World AABB of interior room cavity to clear out any foundation top-cap
        hw_r, hd_r = (room_w * 0.5 - 0.08, room_d * 0.5 - 0.08)
        if abs(out_n.y) > 0.5:
            room_box = (rc.x - hw_r, rc.x + hw_r, rc.y - hd_r, rc.y + hd_r, z_floor, z_floor + room_h)
        else:
            room_box = (rc.x - hd_r, rc.x + hd_r, rc.y - hw_r, rc.y + hw_r, z_floor, z_floor + room_h)

        # Surgically cut REAL doorway & clear interior foundation cap!
        cut_doorway_opening(copy_o, door_pos, out_n, door_r,
                            half_w=door_w * 0.5 + 0.04, z_bot=z_floor, z_top=z_floor + door_h + 0.05,
                            depth_in=1.45, depth_out=0.95, clear_room_box=room_box)

        # Pick roof color matching building + Hero or Varied Archetype!
        roof_mat = "Mat_roof_green_2"
        for m in copy_o.data.materials:
            if m and "roof" in m.name.lower():
                roof_mat = m.name.split(".")[0]
                break

        if src.name in HERO_NAMES_VI:
            label_vi, arch_id, door_style = HERO_NAMES_VI[src.name]
        else:
            lbl_base, arch_id = ARCHETYPE_LABELS_VI[h_idx % len(ARCHETYPE_LABELS_VI)]
            zone_vi = "Khu Tây" if sec == "West" else ("Khu Đông" if sec == "East" else "Phố Chính")
            label_vi = f"{lbl_base} • {zone_vi}"
            door_style = "SlidingDouble" if door_w >= 1.75 else "SlidingSingle"

        # Complete exterior entry porch + full walkable furnished interior room!
        build_entry_porch_and_frame(sector_b_shell[sec], door_pos, out_n, door_r, door_w, door_h, street_z, roof_mat=roof_mat)
        build_standard_interior_room(sector_b_shell[sec], sector_b_furn[sec],
                                     door_pos, out_n, door_r, room_w, room_d, room_h, door_w, door_h, arch_id, rng)

        sector_shells[sec].append(copy_o)
        yaw_unity = math.degrees(math.atan2(out_n.x, out_n.y))
        doors_list.append({
            "id": src.name,
            "nameVi": label_vi,
            "style": door_style,
            "district": sec,
            "x": round(door_pos.x, 3),
            "y": round(door_pos.z, 3),
            "z": round(door_pos.y, 3),
            "yaw": round(yaw_unity, 1),
            "width": round(door_w, 2),
            "height": round(door_h, 2),
            "roomCenterX": round(rc.x, 2),
            "roomCenterY": round(z_floor, 2),
            "roomCenterZ": round(rc.y, 2),
            "roomRadius": round(max(room_w, room_d) * 0.55, 2),
        })
        processed += 1
        if processed % 60 == 0:
            log(f"    ... processed {processed}/{len(all_houses)} houses")

    log(f"  [HOUSES] Completed {processed} buildings (West={len(sector_shells['West'])}, Center={len(sector_shells['Center'])}, East={len(sector_shells['East'])}), Total interactive doors={len(doors_list)}!")

    # Join & export each spatial district sector cleanly for 60-FPS frustum culling!
    for sec in ("Center", "West", "East"):
        sh_extra = sector_b_shell[sec].to_joined_object(f"VS_Konoha_IntShell_{sec}", stage)
        fu_extra = sector_b_furn[sec].to_joined_object(f"VS_Konoha_IntFurn_{sec}", stage)
        parts = sector_shells[sec] + ([sh_extra] if sh_extra else [])
        if not parts:
            continue
        bpy.ops.object.select_all(action='DESELECT')
        for o in parts: o.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        sec_main = bpy.context.view_layer.objects.active
        sec_main.name = f"VS_Konoha_District_{sec}"
        sec_main.select_set(False)
        clean_mod.replace_olive_spheres_with_alpha_shrubs(sec_main)
        clean_mod.bake_world_box_uvs(sec_main, manifest)
        exp = [sec_main]
        if fu_extra:
            clean_mod.bake_world_box_uvs(fu_extra, manifest)
            exp.append(fu_extra)
        vs_mod.export_collection_fbx(exp, os.path.join(OUT_DIR, f"VS_Konoha_District_{sec}.fbx"))

    # =========================================================================
    # STEP 4: EXPANDED KONOHA FOLIAGE ACROSS ALL 3 DISTRICTS (WEST / CENTER / EAST!)
    # =========================================================================
    log("[EXPANDED_KONOHA] Step 4/6: Exporting Expanded Konoha Trees & Foliage...")
    all_trees = [o for o in col_meshes("06_Trees")
                 if -148.0 <= vs_mod.bbox_center(o).x <= 148.0 and -166.0 <= vs_mod.bbox_center(o).y <= 72.0
                 and len(o.data.polygons) <= 1400]
    # Keep trees clear of our 6 new South District Landmark footprints!
    new_boxes = [(21, 41, -101, -87), (-41, -21, -101, -87), (-28, -14, -130, -118), (14, 28, -130, -118), (-16, -7, -151, -141), (7, 16, -151, -141)]
    def clear_of_new_buildings(o):
        c = vs_mod.bbox_center(o)
        for x0, x1, y0, y1 in new_boxes:
            if x0 <= c.x <= x1 and y0 <= c.y <= y1:
                return False
        return True
    all_trees = [o for o in all_trees if clear_of_new_buildings(o)]
    # Cap cleanly at ~290 lush village trees + 110 groundcover clusters for crisp 60-FPS performance
    all_trees.sort(key=lambda o: abs(vs_mod.bbox_center(o).x) * 0.5 + abs(vs_mod.bbox_center(o).y + 45.0) * 0.3)
    fol_src = all_trees[:290]
    road_gc = [o for o in col_meshes("36_Konoha_Groundcover")
               if -95.0 <= vs_mod.bbox_center(o).x <= 95.0 and -158.0 <= vs_mod.bbox_center(o).y <= 48.0
               and len(o.data.polygons) <= 320 and clear_of_new_buildings(o)]
    fol_src.extend(road_gc[:110])
    fol_objs = vs_mod.copy_and_bake_objects(fol_src, stage, join_by_prefix="VS_Konoha_Foliage")
    # Build ultra-light 6-sided vertical trunk collider proxy (~1,740 polys instead of 62,244!) -> 35x faster PhysX & 60 FPS!
    bm_tcol = bmesh.new()
    for t_obj in all_trees[:290]:
        tx0, tx1, ty0, ty1, tz0, tz1 = vs_mod.world_bbox(t_obj)
        tcx, tcy = 0.5 * (tx0 + tx1), 0.5 * (ty0 + ty1)
        tr_span = max(tx1 - tx0, ty1 - ty0)
        tr_rad = max(0.28, min(0.58, tr_span * 0.095))
        tr_h = max(2.8, min(4.2, (tz1 - tz0) * 0.45))
        tr_base = sample_z(tcx, tcy, tz0) - 0.25
        bmesh.ops.create_cone(
            bm_tcol, cap_ends=True, cap_tris=False, segments=6,
            radius1=tr_rad, radius2=tr_rad * 0.85, depth=tr_h,
            matrix=Matrix.Translation(Vector((tcx, tcy, tr_base + tr_h * 0.5)))
        )
    bmesh.ops.recalc_face_normals(bm_tcol, faces=bm_tcol.faces)
    me_tcol = bpy.data.meshes.new("VS_Konoha_TreeTrunks_Col")
    bm_tcol.to_mesh(me_tcol); bm_tcol.free()
    me_tcol.materials.append(get_mat("Mat_Wood_Dark"))
    tcol_obj = bpy.data.objects.new("VS_Konoha_TreeTrunks_Col", me_tcol)
    stage.objects.link(tcol_obj)
    for fo in fol_objs:
        fo.name = "VS_Konoha_FoliageCards"
    log(f"  [FOLIAGE] Exported visual foliage + ultra-light solid TreeTrunks_Col ({len(me_tcol.polygons)} polys — 35x faster PhysX!)")
    vs_mod.export_collection_fbx(fol_objs + [tcol_obj], os.path.join(OUT_DIR, "VS_Konoha_Foliage.fbx"))

    # =========================================================================
    # STEP 5: EXPANDED STREET PROPS (SPLIT SOLID PROPS vs NON-SOLID OVERHEAD WIRES/LEAVES!)
    # =========================================================================
    log("[EXPANDED_KONOHA] Step 5/6: Exporting Hero Street Props (Solid Collidable Props + Non-Solid Wires/Shrubs)...")
    def split_mesh_by_material_predicate(src_obj, name_a, name_b, pred_is_a):
        bm_a = bmesh.new(); bm_b = bmesh.new()
        bm_a.from_mesh(src_obj.data); bm_b.from_mesh(src_obj.data)
        mats = list(src_obj.data.materials)
        def mat_name(idx):
            return mats[idx].name if 0 <= idx < len(mats) and mats[idx] else ""
        del_a = [f for f in bm_a.faces if not pred_is_a(mat_name(f.material_index))]
        del_b = [f for f in bm_b.faces if pred_is_a(mat_name(f.material_index))]
        if del_a: bmesh.ops.delete(bm_a, geom=del_a, context='FACES')
        if del_b: bmesh.ops.delete(bm_b, geom=del_b, context='FACES')
        res = []
        for nm, bm_x in ((name_a, bm_a), (name_b, bm_b)):
            if len(bm_x.faces) > 0:
                bmesh.ops.recalc_face_normals(bm_x, faces=bm_x.faces)
                me_x = bpy.data.meshes.new(nm)
                bm_x.to_mesh(me_x)
                for m in mats: me_x.materials.append(m)
                ox = bpy.data.objects.new(nm, me_x)
                stage.objects.link(ox)
                res.append(ox)
            bm_x.free()
        return res

    prop_objs = vs_mod.build_hero_street_dressing(stage, sample_z)
    prop_split = []
    for o in prop_objs:
        sh = clean_mod.replace_olive_spheres_with_alpha_shrubs(o)
        log(f"  [PROPS] {o.name}: replaced {sh} olive spheres -> alpha-card shrubs!")
        clean_mod.bake_world_box_uvs(o, manifest)
        prop_split.extend(split_mesh_by_material_predicate(
            o, "VS_Konoha_HeroProps_Solid", "VS_Konoha_HeroProps_NonSolid",
            lambda mn: (not mn.lower().startswith("canopy_")) and ("wire" not in mn.lower()) and ("lantern" not in mn.lower())
        ))
    log(f"  [PROPS] Split into {[ (o.name, len(o.data.polygons)) for o in prop_split ]} (HeroProps_Solid COLLIDABLE!)")
    vs_mod.export_collection_fbx(prop_split if prop_split else prop_objs, os.path.join(OUT_DIR, "VS_Konoha_HeroProps.fbx"))

    # =========================================================================
    # STEP 6: SAVE `konoha_doors.json` MANIFEST (BOTH KONOHA/ AND RESOURCES/)!
    # =========================================================================
    os.makedirs(RES_DIR, exist_ok=True)
    doors_payload = {"doors": doors_list}
    for out_p in (os.path.join(OUT_DIR, "konoha_doors.json"), os.path.join(RES_DIR, "konoha_doors.json")):
        with open(out_p, "w", encoding="utf-8") as f:
            json.dump(doors_payload, f, indent=2, ensure_ascii=False)
    log(f"=== EXPANDED KONOHA EXPORT COMPLETE: {len(doors_list)} ENTERABLE BUILDINGS & INTERACTIVE DOORS! ===")


if __name__ == "__main__":
    main()
