"""
SHINOBI CONTINENT 5-VILLAGE + CONNECTED HIGHWAYS EXPORTER (Blender 5.2.3 LTS)
=============================================================================
Expands the Konoha world into a seamless 6-Village Open Shinobi Continent:
  1. Konohagakure (Center — untouched existing 245-building Konoha Vertical Slice!)
  2. Sunagakure   (Southwest, Land of Wind): Terracotta Canyon Cleft, Oasis, Kazekage Dome + 18 enterable adobe houses
  3. Kirigakure   (Southeast, Land of Water): Coastal Harbor Archipelago, Bridges, Mizukage Pagoda + 18 enterable stilt houses
  4. Kumogakure   (Northeast, Land of Lightning): Alpine Peak Plateau, Cloud Sea, Raikage Citadel + 17 enterable cliff lodges
  5. Iwagakure    (Northwest, Land of Earth): Red-Stone Monolith Crags, Skybridges, Tsuchikage Fortress + 17 enterable stone houses
  6. Amegakure    (West, Land of Rain): Dark Rain Lake, Steel Skywalks, Pain's Citadel Spire + 17 enterable steel towers

Coordinate System (Konoha_VerticalSlice_World rotY = 180°):
  Blender (Bx, By, Bz)  ===  Unity (X = Bx, Y = Bz, Z = By)!

Exports clean, spatially-partitioned, UV-baked FBXs + `shinobi_world_doors.json` + `world_materials.json`
for instant distance streaming & 50-60 FPS on Intel UHD!
"""

import os
import sys
import json
import math
import random
import bpy
import bmesh
from mathutils import Vector, Matrix

PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
WORLD_DIR    = os.path.join(PROJECT_ROOT, "Assets", "Game", "VerticalSlice", "World")
RES_DIR      = os.path.join(PROJECT_ROOT, "Assets", "Game", "Resources")
os.makedirs(WORLD_DIR, exist_ok=True)
os.makedirs(RES_DIR, exist_ok=True)


def log(msg: str):
    print(msg, flush=True)


# =========================================================================
# REGIONAL MATERIAL CATALOG (Matched 1-to-1 in VerticalSliceSceneBuilder.cs)
# =========================================================================
WORLD_MATERIALS = {
    # Shared / Highways / Terrain
    "Mat_Road_Stone":         ([0.96, 0.94, 0.90], "road"),
    "Mat_Ground_Grass":       ([0.74, 0.86, 0.62], "grass"),
    "Mat_Ground_Earth":       ([0.82, 0.72, 0.56], "grass"),
    "Mat_Stone_Wall":         ([0.92, 0.90, 0.86], "stone"),
    "Mat_Stone_Coping":       ([0.96, 0.94, 0.90], "stone"),
    "Mat_Foundation":         ([0.82, 0.80, 0.76], "stone"),
    "Mat_Wood_Dark":          ([0.44, 0.34, 0.26], "wood"),
    "Mat_Wood_Mid":           ([0.78, 0.68, 0.58], "wood"),
    "Mat_Wood_Plank":         ([0.94, 0.88, 0.78], "wood"),
    "Mat_Interior_WoodFloor": ([0.96, 0.84, 0.66], "wood"),
    "Mat_Interior_Plaster":   ([0.98, 0.95, 0.88], "plaster"),
    "Mat_Tatami_Green":       ([0.82, 0.85, 0.58], "cloth"),
    "Mat_Carpet_Crimson":     ([0.84, 0.16, 0.16], "cloth"),
    "Mat_Scroll_Gold":        ([0.95, 0.87, 0.64], "cloth"),
    "Mat_Steel_Weapon":       ([0.82, 0.88, 0.94], "metal"),
    "Mat_Lantern_Cream":      ([1.00, 0.90, 0.62], "emissive"),
    "Mat_Lantern_Orange":     ([1.00, 0.48, 0.18], "emissive"),
    "Mat_Window_Shoji":       ([1.00, 0.94, 0.78], "emissive"),
    "Mat_Cloth_White":        ([0.98, 0.97, 0.94], "cloth"),
    "Mat_Cloth_Red":          ([0.88, 0.16, 0.14], "cloth"),
    "Mat_Cloth_Navy":         ([0.18, 0.28, 0.54], "cloth"),
    "Mat_Emblem_Red":         ([0.88, 0.16, 0.14], "plaster"),
    "Mat_Emblem_Kanji":       ([0.98, 0.96, 0.88], "plaster"),

    # Sunagakure (Land of Wind)
    "Mat_Suna_Sand":          ([0.98, 0.84, 0.54], "sand"),
    "Mat_Suna_Cliff":         ([0.84, 0.52, 0.30], "cliff"),
    "Mat_Suna_Adobe":         ([0.94, 0.78, 0.56], "plaster"),
    "Mat_Suna_Adobe_Warm":    ([0.88, 0.64, 0.42], "plaster"),
    "Mat_Suna_Dome":          ([0.92, 0.70, 0.46], "plaster"),
    "Mat_Suna_Rug_Gold":      ([0.86, 0.54, 0.18], "cloth"),
    "Mat_Suna_Oasis_Water":   ([0.16, 0.76, 0.84], "water"),
    "Mat_Palm_Frond":         ([0.36, 0.68, 0.28], "foliage"),

    # Kirigakure (Land of Water)
    "Mat_Kiri_Sea":           ([0.12, 0.56, 0.70], "water"),
    "Mat_Kiri_Stone":         ([0.62, 0.70, 0.74], "stone"),
    "Mat_Kiri_Wall":          ([0.84, 0.90, 0.92], "plaster"),
    "Mat_Kiri_Roof_Teal":     ([0.24, 0.52, 0.58], "roof"),
    "Mat_Kiri_Roof_Slate":    ([0.32, 0.44, 0.56], "roof"),
    "Mat_Kiri_Carpet_Blue":   ([0.16, 0.46, 0.72], "cloth"),
    "Mat_Kiri_Lantern_Cyan":  ([0.62, 0.96, 1.00], "emissive"),

    # Kumogakure (Land of Lightning)
    "Mat_Kumo_Rock":          ([0.52, 0.56, 0.64], "cliff"),
    "Mat_Kumo_Snow":          ([0.94, 0.96, 1.00], "plaster"),
    "Mat_Kumo_Wall":          ([0.96, 0.97, 0.99], "plaster"),
    "Mat_Kumo_Roof_Navy":     ([0.24, 0.34, 0.54], "roof"),
    "Mat_Kumo_Gold":          ([0.96, 0.80, 0.28], "metal"),
    "Mat_Kumo_Cloud":         ([0.96, 0.98, 1.00], "emissive"),
    "Mat_Kumo_Lightning":     ([0.74, 0.90, 1.00], "emissive"),

    # Iwagakure (Land of Earth)
    "Mat_Iwa_Crag":           ([0.66, 0.40, 0.28], "cliff"),
    "Mat_Iwa_Ground":         ([0.72, 0.54, 0.40], "stone"),
    "Mat_Iwa_Masonry":        ([0.76, 0.56, 0.44], "stone"),
    "Mat_Iwa_Roof_Rust":      ([0.58, 0.24, 0.18], "roof"),
    "Mat_Iwa_Forge_Glow":     ([1.00, 0.42, 0.10], "emissive"),

    # Amegakure (Land of Rain)
    "Mat_Ame_Water":          ([0.10, 0.18, 0.26], "water"),
    "Mat_Ame_Steel_Dark":     ([0.26, 0.30, 0.36], "metal"),
    "Mat_Ame_Steel_Mid":      ([0.42, 0.48, 0.56], "metal"),
    "Mat_Ame_Concrete":       ([0.36, 0.40, 0.46], "stone"),
    "Mat_Ame_Pipe_Rust":      ([0.52, 0.38, 0.30], "metal"),
    "Mat_Ame_Glow_Amber":     ([1.00, 0.68, 0.24], "emissive"),
    "Mat_Ame_Glow_Cyan":      ([0.32, 0.88, 1.00], "emissive"),
}


# =========================================================================
# FAST MULTI-MATERIAL BMESH BUILDER WITH WORLD-SCALE BOX UV BAKING
# =========================================================================
def get_or_create_mat(name: str):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name=name)
        m.use_nodes = True
        col = WORLD_MATERIALS.get(name, ([0.8, 0.8, 0.8], "plaster"))[0]
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (col[0], col[1], col[2], 1.0)
    return m


class MeshBuilder:
    def __init__(self):
        self.bm = bmesh.new()
        self.mat_map = {}
        self.mat_list = []

    def _mi(self, mname: str) -> int:
        idx = self.mat_map.get(mname)
        if idx is None:
            idx = len(self.mat_list)
            self.mat_map[mname] = idx
            self.mat_list.append(mname)
        return idx

    def _assign_mat(self, geom_verts, mname: str):
        mi = self._mi(mname)
        vset = set(geom_verts)
        for v in geom_verts:
            for f in v.link_faces:
                if all(fv in vset for fv in f.verts):
                    f.material_index = mi

    def box(self, mname: str, center, size, rot_z: float = 0.0):
        mat = Matrix.Translation(Vector(center)) @ Matrix.Rotation(rot_z, 4, 'Z') @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
        res = bmesh.ops.create_cube(self.bm, size=1.0, matrix=mat)
        self._assign_mat(res["verts"], mname)

    def local_box(self, mname: str, origin: Vector, fwd: Vector, right: Vector,
                  lx: float, ly: float, lz: float, sx: float, sy: float, sz: float):
        up = Vector((0.0, 0.0, 1.0))
        pos = origin + right * lx + fwd * ly + up * lz
        rot = Matrix((
            (right.x * sx, fwd.x * sy, 0.0, pos.x),
            (right.y * sx, fwd.y * sy, 0.0, pos.y),
            (right.z * sx, fwd.z * sy, sz,  pos.z),
            (0.0, 0.0, 0.0, 1.0),
        ))
        res = bmesh.ops.create_cube(self.bm, size=1.0, matrix=rot)
        self._assign_mat(res["verts"], mname)

    def cyl(self, mname: str, base_center, r_bot: float, r_top: float, height: float, segs: int = 12):
        c = Vector(base_center) + Vector((0.0, 0.0, height * 0.5))
        res = bmesh.ops.create_cone(
            self.bm, cap_ends=True, cap_tris=False, segments=segs,
            radius1=r_bot, radius2=r_top, depth=height,
            matrix=Matrix.Translation(c)
        )
        self._assign_mat(res["verts"], mname)

    def local_cyl(self, mname: str, origin: Vector, fwd: Vector, right: Vector,
                  lx: float, ly: float, lz: float, r_bot: float, r_top: float, height: float, segs: int = 10):
        pos = origin + right * lx + fwd * ly + Vector((0.0, 0.0, lz + height * 0.5))
        res = bmesh.ops.create_cone(
            self.bm, cap_ends=True, cap_tris=False, segments=segs,
            radius1=r_bot, radius2=r_top, depth=height,
            matrix=Matrix.Translation(pos)
        )
        self._assign_mat(res["verts"], mname)

    def dome(self, mname: str, base_center, radius: float, height: float, segs: int = 16, rings: int = 6):
        """Half-ellipsoid adobe / pagoda dome."""
        mi = self._mi(mname)
        bc = Vector(base_center)
        ring_verts = []
        for r_i in range(rings):
            phi = (r_i / float(rings)) * (math.pi * 0.5)
            rad = radius * math.cos(phi)
            z = bc.z + height * math.sin(phi)
            row = []
            for s_i in range(segs):
                a = (s_i / float(segs)) * (2.0 * math.pi)
                row.append(self.bm.verts.new((bc.x + rad * math.cos(a), bc.y + rad * math.sin(a), z)))
            ring_verts.append(row)
        apex = self.bm.verts.new((bc.x, bc.y, bc.z + height))
        for r_i in range(rings - 1):
            for s_i in range(segs):
                ns = (s_i + 1) % segs
                f = self.bm.faces.new((ring_verts[r_i][s_i], ring_verts[r_i][ns], ring_verts[r_i + 1][ns], ring_verts[r_i + 1][s_i]))
                f.material_index = mi
        top_row = ring_verts[-1]
        for s_i in range(segs):
            ns = (s_i + 1) % segs
            f = self.bm.faces.new((top_row[s_i], top_row[ns], apex))
            f.material_index = mi

    def pitched_roof(self, mname: str, origin: Vector, fwd: Vector, right: Vector,
                     half_w: float, half_d: float, z_eave: float, ridge_h: float, overhang: float = 0.75):
        mi = self._mi(mname)
        hw = half_w + overhang
        hd = half_d + overhang
        def p(lx, ly, lz):
            return self.bm.verts.new(origin + right * lx + fwd * ly + Vector((0.0, 0.0, lz)))
        v00 = p(-hw, -hd, z_eave)
        v10 = p( hw, -hd, z_eave)
        v11 = p( hw,  hd, z_eave)
        v01 = p(-hw,  hd, z_eave)
        vr0 = p(-hw, 0.0, z_eave + ridge_h)
        vr1 = p( hw, 0.0, z_eave + ridge_h)
        for quad in ((v00, v10, vr1, vr0), (v11, v01, vr0, vr1), (v01, v00, vr0), (v10, v11, vr1), (v00, v01, v11, v10)):
            f = self.bm.faces.new(quad)
            f.material_index = mi

    def ramp_road(self, mname: str, p0: Vector, p1: Vector, width: float, thickness: float = 0.50,
                  rail_mat: str = None, curb_mat: str = None, pillar_mat: str = None, pillar_step: float = 18.0,
                  trim_start=0.0, trim_end=0.0):
        """Creates a perfectly smooth sloped walkable road/bridge segment from p0 -> p1!"""
        d = p1 - p0
        horiz = Vector((d.x, d.y, 0.0))
        length = horiz.length
        if length < 0.1:
            return
        fwd_h = horiz.normalized()
        right = Vector((fwd_h.y, -fwd_h.x, 0.0)).normalized()
        hw = width * 0.5
        mi = self._mi(mname)

        def add_quad_slab(m_idx, a0, a1, hw_s, z_off, thick):
            # 8 corners of sloped prism from a0 to a1
            t0l = self.bm.verts.new(a0 - right * hw_s + Vector((0, 0, z_off)))
            t0r = self.bm.verts.new(a0 + right * hw_s + Vector((0, 0, z_off)))
            t1r = self.bm.verts.new(a1 + right * hw_s + Vector((0, 0, z_off)))
            t1l = self.bm.verts.new(a1 - right * hw_s + Vector((0, 0, z_off)))
            b0l = self.bm.verts.new(a0 - right * hw_s + Vector((0, 0, z_off - thick)))
            b0r = self.bm.verts.new(a0 + right * hw_s + Vector((0, 0, z_off - thick)))
            b1r = self.bm.verts.new(a1 + right * hw_s + Vector((0, 0, z_off - thick)))
            b1l = self.bm.verts.new(a1 - right * hw_s + Vector((0, 0, z_off - thick)))
            for q in (
                (t0l, t0r, t1r, t1l),  # Top walkable surface!
                (b0r, b0l, b1l, b1r),  # Bottom
                (b0l, t0l, t1l, b1l),  # Left
                (t0r, b0r, b1r, t1r),  # Right
                (b0l, b0r, t0r, t0l),  # Start cap
                (t1l, t1r, b1r, b1l),  # End cap
            ):
                f = self.bm.faces.new(q)
                f.material_index = m_idx

        # Slightly overlap start & end by 0.6m so consecutive highway segments have ZERO hairline gaps!
        ext_p0 = p0 - d.normalized() * 0.65
        ext_p1 = p1 + d.normalized() * 0.65
        add_quad_slab(mi, ext_p0, ext_p1, hw, 0.0, thickness)

        # Keep the full deck at intersections, stopping both rails and posts short of the turn.
        edge0 = p0.lerp(p1, trim_start / length)
        edge1 = p1.lerp(p0, trim_end / length)
        if curb_mat:
            c_mi = self._mi(curb_mat)
            for sgn in (-1.0, 1.0):
                off = right * (sgn * (hw + 0.35))
                add_quad_slab(c_mi, edge0 + off, edge1 + off, 0.38, 0.32, thickness + 0.32)

        if rail_mat:
            r_mi = self._mi(rail_mat)
            for sgn in (-1.0, 1.0):
                off = right * (sgn * (hw + 0.12))
                add_quad_slab(r_mi, edge0 + off, edge1 + off, 0.14, 1.05, 0.16)
                n_posts = max(2, int((edge1 - edge0).length / 7.5))
                for k in range(n_posts + 1):
                    pt = edge0.lerp(edge1, k / float(n_posts)) + off
                    self.box(rail_mat, (pt.x, pt.y, pt.z + 0.55), (0.22, 0.22, 1.15))

        if pillar_mat:
            n_pil = max(1, int(length / pillar_step))
            for k in range(1, n_pil):
                pt = p0.lerp(p1, k / float(n_pil))
                h_pil = max(3.0, pt.z + 5.5)
                for sgn in (-1.0, 1.0):
                    pp = pt + right * (sgn * (hw - 0.6))
                    self.box(pillar_mat, (pp.x, pp.y, pt.z - h_pil * 0.5 - 0.2), (1.1, 1.1, h_pil))

    def to_object(self, name: str, collection) -> bpy.types.Object:
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()

        # Assign materials
        for mname in self.mat_list:
            me.materials.append(get_or_create_mat(mname))

        # Bake crisp World-Scale Box UVs so 2-tap UV cel shader renders razor-sharp!
        uv_layer = me.uv_layers.new(name="UVMap")
        scale_by_cat = {
            "road": 0.30, "roof": 0.36, "cliff": 0.045, "wood": 0.42,
            "stone": 0.30, "grass": 0.20, "sand": 0.22, "cloth": 0.55, "metal": 0.45,
            "emissive": 0.55, "plaster": 0.26, "foliage": 0.50, "water": 0.10,
        }
        mat_scales = []
        for mname in self.mat_list:
            cat = WORLD_MATERIALS.get(mname, ([0.8, 0.8, 0.8], "plaster"))[1]
            mat_scales.append(scale_by_cat.get(cat, 0.26))

        verts = me.vertices
        for poly in me.polygons:
            n = poly.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            sc = mat_scales[poly.material_index] if poly.material_index < len(mat_scales) else 0.26
            for li in poly.loop_indices:
                co = verts[me.loops[li].vertex_index].co
                if az >= ax and az >= ay:
                    u, v = co.x * sc, co.y * sc
                elif ax >= ay:
                    u, v = co.y * sc, co.z * sc
                else:
                    u, v = co.x * sc, co.z * sc
                uv_layer.data[li].uv = (u, v)

        obj = bpy.data.objects.new(name, me)
        collection.objects.link(obj)
        return obj


def export_fbx(objs, filepath: str):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        object_types={'MESH'},
        mesh_smooth_type='FACE',
        use_mesh_modifiers=True,
        bake_space_transform=True,
        path_mode='AUTO',
    )
    polys = sum(len(o.data.polygons) for o in objs)
    mb = os.path.getsize(filepath) / (1024.0 * 1024.0)
    log(f"  [EXPORT] {os.path.basename(filepath):28s} -> {len(objs)} objs, {polys:7d} polys ({mb:.2f} MB)")


# =========================================================================
# UNIVERSAL ENTERABLE REGIONAL BUILDING BUILDER (CUT-OUT DOORWAY + INTERIOR!)
# =========================================================================
def build_enterable_house(
    B_shell: MeshBuilder, B_furn: MeshBuilder, doors_list: list,
    bld_id: str, name_vi: str, district: str,
    center_xy, z_floor: float, out_n: Vector,
    W: float, D: float, H: float, door_w: float, door_h: float,
    wall_mat: str, roof_mat: str, floor_mat: str, trim_mat: str,
    lantern_mat: str, theme: str, style: str,
    roof_style: str = "pitched", accent_mat: str = "Mat_Carpet_Crimson",
    furn_variant: int = 0
):
    """
    Constructs a complete watertight exterior + REAL physical open doorway + furnished
    regional interior room + exterior porch, awning, lantern & registers its interactive door!
    """
    cx, cy = center_xy
    out_n = out_n.normalized()
    door_r = Vector((out_n.y, -out_n.x, 0.0)).normalized()
    in_fwd = -out_n
    hw = W * 0.5
    hd = D * 0.5
    dhw = door_w * 0.5
    t = 0.28

    door_pos = Vector((cx, cy, z_floor)) + out_n * hd

    # 1. Foundation Plinth + Interior Floor Slab + Entry Stone Step
    B_shell.local_box("Mat_Foundation", door_pos, in_fwd, door_r, 0.0, hd, -0.85, W + 0.5, D + 0.5, 1.66)
    B_shell.local_box(floor_mat,        door_pos, in_fwd, door_r, 0.0, hd, -0.04, W - 0.12, D - 0.12, 0.14)
    B_shell.local_box("Mat_Stone_Coping", door_pos, out_n, door_r, 0.0, 0.48, -0.14, door_w + 0.8, 0.96, 0.28)

    # 2. Hollow 4 Walls with REAL open physical doorway (`-dhw..+dhw, 0..door_h`)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, 0.0, D - t * 0.5, H * 0.5, W, t, H)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, -hw + t * 0.5, hd, H * 0.5, t, D, H)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r,  hw - t * 0.5, hd, H * 0.5, t, D, H)
    wing_w = max(0.35, hw - dhw)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, -(dhw + wing_w * 0.5), t * 0.5, H * 0.5, wing_w, t, H)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r,  (dhw + wing_w * 0.5), t * 0.5, H * 0.5, wing_w, t, H)
    if H > door_h + 0.1:
        B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, 0.0, t * 0.5, door_h + (H - door_h) * 0.5, door_w + 0.12, t, H - door_h)

    # 3. Doorway Jambs, Header, Awning & Glowing Entry Lantern
    B_shell.local_box(trim_mat, door_pos, out_n, door_r, -dhw - 0.10, 0.02, door_h * 0.5, 0.20, 0.36, door_h + 0.16)
    B_shell.local_box(trim_mat, door_pos, out_n, door_r,  dhw + 0.10, 0.02, door_h * 0.5, 0.20, 0.36, door_h + 0.16)
    B_shell.local_box(trim_mat, door_pos, out_n, door_r,  0.0,        0.02, door_h + 0.12, door_w + 0.48, 0.40, 0.24)
    B_shell.local_box(roof_mat, door_pos, out_n, door_r,  0.0,        0.58, door_h + 0.38, door_w + 1.15, 1.20, 0.16)
    B_shell.local_cyl(lantern_mat, door_pos, out_n, door_r, dhw + 0.36, 0.52, door_h - 0.35, 0.15, 0.15, 0.34, segs=8)

    # 4. Corner Pillars, Windows & Roof Style (Adobe Dome / Pitched / Flat Stepped Industrial / Pagoda)
    for sx in (-hw + 0.14, hw - 0.14):
        for sy in (0.14, D - 0.14):
            B_shell.local_box(trim_mat, door_pos, in_fwd, door_r, sx, sy, H * 0.5, 0.26, 0.26, H + 0.1)

    win_mat = "Mat_Ame_Glow_Amber" if theme == "ame" else ("Mat_Kiri_Lantern_Cyan" if theme == "kiri" else "Mat_Window_Shoji")
    if wing_w > 1.5:
        for sx in (-(dhw + wing_w * 0.5), (dhw + wing_w * 0.5)):
            B_shell.local_box(win_mat, door_pos, in_fwd, door_r, sx, -0.02, 1.80, min(1.8, wing_w * 0.58), 0.10, 1.25)
    # Glowing interior back window + interior ceiling lantern
    B_shell.local_box(win_mat, door_pos, in_fwd, door_r, 0.0, D - 0.30, 1.85, min(2.4, W * 0.42), 0.08, 1.30)
    ceil_h = min(4.2, H - 0.22)
    B_shell.local_box(trim_mat, door_pos, in_fwd, door_r, 0.0, hd, ceil_h + 0.08, W - 0.1, D - 0.1, 0.16)
    B_shell.local_cyl(lantern_mat, door_pos, in_fwd, door_r, 0.0, hd, ceil_h - 0.58, 0.22, 0.22, 0.38, segs=8)

    if roof_style == "dome":
        # Sunagakure iconic desert spherical adobe dome + mud-brick parapet!
        B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, 0.0, hd, H + 0.22, W + 0.2, D + 0.2, 0.44)
        B_shell.dome(roof_mat, (cx, cy, z_floor + H + 0.15), min(hw, hd) * 0.92, min(hw, hd) * 0.72, segs=14, rings=5)
    elif roof_style == "industrial":
        # Amegakure flat reinforced steel roof + towering industrial pipes + smokestack!
        B_shell.local_box(roof_mat, door_pos, in_fwd, door_r, 0.0, hd, H + 0.25, W + 0.5, D + 0.5, 0.48)
        B_shell.local_box(trim_mat, door_pos, in_fwd, door_r, 0.0, hd, H + 1.50, W * 0.68, D * 0.68, 2.2)
        for px in (-hw * 0.6, hw * 0.6):
            B_shell.local_cyl("Mat_Ame_Pipe_Rust", door_pos, in_fwd, door_r, px, D + 0.24, 0.0, 0.22, 0.22, H + 2.8, segs=8)
        B_shell.local_box("Mat_Ame_Glow_Cyan", door_pos, in_fwd, door_r, 0.0, -0.06, H - 0.45, W * 0.75, 0.08, 0.26)
    elif roof_style == "flat_stone":
        # Iwagakure terraced heavy stone roof + crenellated battlements!
        B_shell.local_box(roof_mat, door_pos, in_fwd, door_r, 0.0, hd, H + 0.32, W + 0.75, D + 0.75, 0.62)
        B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, 0.0, hd, H + 1.15, W * 0.70, D * 0.70, 1.20)
        B_shell.local_box(roof_mat, door_pos, in_fwd, door_r, 0.0, hd, H + 1.85, W * 0.78, D * 0.78, 0.36)
    else:
        # Pitched Japanese tiled roof (Kirigakure teal / Kumogakure navy!)
        B_shell.pitched_roof(roof_mat, Vector((cx, cy, z_floor)), in_fwd, door_r, hw, hd, H - 0.12, 2.1, overhang=0.80)
        B_shell.local_box("Mat_Stone_Coping", door_pos, in_fwd, door_r, 0.0, hd, H + 2.02, W + 1.7, 0.30, 0.26)

    # 5. REGIONAL AUTHENTIC INTERIOR FURNISHING!
    cy_l = D * 0.56
    # Woven regional rug / carpet centerpiece
    B_shell.local_box(accent_mat, door_pos, in_fwd, door_r, 0.0, cy_l, 0.04, min(W - 2.0, 3.8), min(D - 2.4, 3.2), 0.03)

    if furn_variant % 3 == 0:
        # Regional Living Hall / Tea Table + Cushions + Scroll Shelf + Wall Banner
        B_furn.local_box(trim_mat, door_pos, in_fwd, door_r, 0.0, cy_l, 0.40, 1.65, 1.05, 0.08)
        for lx in (-0.68, 0.68):
            for ly in (-0.38, 0.38):
                B_furn.local_box(trim_mat, door_pos, in_fwd, door_r, lx, cy_l + ly, 0.20, 0.08, 0.08, 0.40)
        B_furn.local_cyl("Mat_Steel_Weapon", door_pos, in_fwd, door_r, 0.12, cy_l, 0.45, 0.12, 0.09, 0.16, segs=8)
        for cx_c, cy_c in ((-0.50, cy_l - 0.78), (0.50, cy_l - 0.78), (-0.50, cy_l + 0.78), (0.50, cy_l + 0.78)):
            B_furn.local_box(accent_mat, door_pos, in_fwd, door_r, cx_c, cy_c, 0.08, 0.50, 0.50, 0.10)
        B_furn.local_box("Mat_Wood_Mid", door_pos, in_fwd, door_r, -hw + 0.56, cy_l, 1.08, 0.58, min(2.4, D * 0.42), 2.10)
        B_furn.local_box("Mat_Scroll_Gold", door_pos, in_fwd, door_r, hw - 0.34, cy_l, 1.85, 0.06, 0.82, 1.25)

    elif furn_variant % 3 == 1:
        # Regional Shop / Armory / Workshop Counter + Displayed Weapons/Scrolls + Storage Crates
        cnt_y = D * 0.62
        cnt_w = min(W - 1.8, 4.2)
        B_furn.local_box("Mat_Wood_Mid", door_pos, in_fwd, door_r, 0.0, cnt_y, 0.50, cnt_w, 0.80, 0.96)
        B_furn.local_box(accent_mat,     door_pos, in_fwd, door_r, 0.0, cnt_y, 1.00, cnt_w - 0.3, 0.58, 0.04)
        B_furn.local_box(trim_mat,       door_pos, in_fwd, door_r, 0.0, D - 0.44, 1.30, cnt_w + 0.4, 0.24, 2.45)
        for wx in (-1.1, 0.0, 1.1):
            B_furn.local_box("Mat_Steel_Weapon", door_pos, in_fwd, door_r, wx, D - 0.62, 1.65, 0.76, 0.06, 0.08)
            B_furn.local_box("Mat_Scroll_Gold",  door_pos, in_fwd, door_r, wx, D - 0.62, 2.15, 0.44, 0.10, 0.18)
        for sx in (-hw + 0.75, hw - 0.75):
            B_furn.local_cyl("Mat_Scroll_Gold", door_pos, in_fwd, door_r, sx, cy_l - 0.6, 0.04, 0.30, 0.30, 0.68, segs=8)

    else:
        # Shinobi Quarters / Inn: Bed + Desk + Tactical Map + Glow Hearth/Console
        B_furn.local_box("Mat_Wood_Mid", door_pos, in_fwd, door_r, -hw + 1.10, D - 1.45, 0.28, 1.45, 2.15, 0.36)
        B_furn.local_box(accent_mat,     door_pos, in_fwd, door_r, -hw + 1.10, D - 1.55, 0.52, 1.38, 1.60, 0.16)
        B_furn.local_box("Mat_Cloth_White", door_pos, in_fwd, door_r, -hw + 1.10, D - 0.58, 0.55, 0.76, 0.34, 0.14)
        B_furn.local_box(trim_mat, door_pos, in_fwd, door_r, hw - 0.78, cy_l, 0.76, 0.85, 1.65, 0.08)
        B_furn.local_box("Mat_Scroll_Gold", door_pos, in_fwd, door_r, hw - 0.75, cy_l, 0.84, 0.52, 0.92, 0.05)
        if theme == "iwa":
            # Glowing Blacksmith Hearth inside Earth houses!
            B_furn.local_box("Mat_Iwa_Masonry",    door_pos, in_fwd, door_r, 0.0, D - 0.65, 0.50, 1.45, 0.85, 0.96)
            B_furn.local_box("Mat_Iwa_Forge_Glow", door_pos, in_fwd, door_r, 0.0, D - 0.95, 0.65, 0.85, 0.22, 0.45)
        elif theme == "ame":
            # Glowing Rain Surveillance Terminal!
            B_furn.local_box("Mat_Ame_Steel_Dark", door_pos, in_fwd, door_r, 0.0, D - 0.65, 0.65, 1.85, 0.72, 1.25)
            B_furn.local_box("Mat_Ame_Glow_Cyan",  door_pos, in_fwd, door_r, 0.0, D - 1.04, 0.92, 1.35, 0.06, 0.48)

    # Register interactive door in Unity coordinates (Blender (Bx, By, Bz) -> Unity (Bx, Bz, By)!)
    yaw_unity = math.degrees(math.atan2(out_n.x, out_n.y))
    doors_list.append({
        "id": bld_id,
        "nameVi": name_vi,
        "style": style,
        "district": district,
        "x": round(door_pos.x, 3),
        "y": round(z_floor, 3),
        "z": round(door_pos.y, 3),
        "yaw": round(yaw_unity, 1),
        "width": round(door_w, 2),
        "height": round(door_h, 2),
        "roomCenterX": round(cx, 2),
        "roomCenterY": round(z_floor, 2),
        "roomCenterZ": round(cy, 2),
        "roomRadius": round(max(W, D) * 0.55, 2),
    })


# =========================================================================
# MONUMENTAL KAGE MANSION BUILDER (GRAND HALL + KAGE DESK/THRONE + CREST!)
# =========================================================================
def build_kage_mansion(
    B_shell: MeshBuilder, B_furn: MeshBuilder, doors_list: list,
    bld_id: str, name_vi: str, district: str,
    center_xy, z_floor: float, out_n: Vector,
    wall_mat: str, roof_mat: str, floor_mat: str, trim_mat: str,
    carpet_mat: str, emblem_mat: str, lantern_mat: str,
    silhouette: str  # "suna_dome", "kiri_pagoda", "kumo_citadel", "iwa_fortress", "ame_spire"
):
    cx, cy = center_xy
    out_n = out_n.normalized()
    door_r = Vector((out_n.y, -out_n.x, 0.0)).normalized()
    in_fwd = -out_n

    W, D, H = 22.0, 18.0, 9.5
    door_w, door_h = 4.2, 3.6
    hw, hd, dhw = W * 0.5, D * 0.5, door_w * 0.5
    t = 0.36
    door_pos = Vector((cx, cy, z_floor)) + out_n * hd

    # Monumental Raised Stone Plinth + Grand Approach Steps + Grand Floor + Carpet Runner!
    B_shell.local_box("Mat_Foundation", door_pos, in_fwd, door_r, 0.0, hd, -1.2, W + 3.0, D + 3.0, 2.32)
    B_shell.local_box(floor_mat,        door_pos, in_fwd, door_r, 0.0, hd, -0.04, W - 0.1, D - 0.1, 0.18)
    B_shell.local_box(carpet_mat,       door_pos, in_fwd, door_r, 0.0, hd,  0.07, 4.4, D - 1.8, 0.04)
    # Wide Front Entrance Steps leading smoothly down 0.5m onto Kage Plaza!
    for si in range(3):
        B_shell.local_box("Mat_Stone_Coping", door_pos, out_n, door_r, 0.0, 0.7 + si * 0.75, -0.10 - si * 0.16, door_w + 3.4 + si * 0.6, 0.85, 0.24)

    # Hollow Monumental Walls + 4.2m x 3.6m Grand Cut-Out Entrance!
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, 0.0, D - t * 0.5, H * 0.5, W, t, H)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, -hw + t * 0.5, hd, H * 0.5, t, D, H)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r,  hw - t * 0.5, hd, H * 0.5, t, D, H)
    wing_w = hw - dhw
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r, -(dhw + wing_w * 0.5), t * 0.5, H * 0.5, wing_w, t, H)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r,  (dhw + wing_w * 0.5), t * 0.5, H * 0.5, wing_w, t, H)
    B_shell.local_box(wall_mat, door_pos, in_fwd, door_r,  0.0, t * 0.5, door_h + (H - door_h) * 0.5, door_w + 0.16, t, H - door_h)

    # Grand Door Frame + Iconic Front Kage Crest Medallion above entrance!
    B_shell.local_box(trim_mat, door_pos, out_n, door_r, -dhw - 0.22, 0.06, door_h * 0.5, 0.44, 0.55, door_h + 0.30)
    B_shell.local_box(trim_mat, door_pos, out_n, door_r,  dhw + 0.22, 0.06, door_h * 0.5, 0.44, 0.55, door_h + 0.30)
    B_shell.local_box(trim_mat, door_pos, out_n, door_r,  0.0,        0.06, door_h + 0.22, door_w + 1.0, 0.65, 0.44)
    B_shell.local_box(roof_mat, door_pos, out_n, door_r,  0.0,        1.25, door_h + 0.65, door_w + 3.2, 2.50, 0.30)
    # Front Emblem Medallion facing the plaza!
    B_shell.local_box(emblem_mat,       door_pos, out_n, door_r, 0.0, 0.28, H - 1.9, 3.8, 0.24, 3.8)
    B_shell.local_box("Mat_Emblem_Kanji", door_pos, out_n, door_r, 0.0, 0.42, H - 1.9, 2.0, 0.10, 2.0)

    # Ceiling + Grand Colonnade Pillars + Hanging Lanterns + Raised Kage Throne Dais & Desk!
    B_shell.local_box(trim_mat, door_pos, in_fwd, door_r, 0.0, hd, H - 0.15, W + 0.2, D + 0.2, 0.30)
    for px in (-4.8, 4.8):
        for py in (4.5, 10.2, 15.0):
            B_shell.local_cyl(emblem_mat, door_pos, in_fwd, door_r, px, py, 0.0, 0.42, 0.38, H - 0.3, segs=12)
            B_shell.local_box("Mat_Stone_Coping", door_pos, in_fwd, door_r, px, py, 0.18, 1.05, 1.05, 0.36)
    for lx in (-3.2, 3.2):
        for ly in (5.0, 11.5):
            B_shell.local_cyl(lantern_mat, door_pos, in_fwd, door_r, lx, ly, H - 2.6, 0.42, 0.42, 0.72, segs=10)

    # Kage Dais, Official Kage Desk, Scroll Stacks, Throne Chair, Bookshelves & Glowing Shoji Windows!
    B_shell.local_box("Mat_Stone_Coping", door_pos, in_fwd, door_r, 0.0, D - 3.2, 0.22, 11.5, 5.2, 0.44)
    B_furn.local_box(trim_mat,           door_pos, in_fwd, door_r, 0.0, D - 3.6, 0.96, 4.6, 1.45, 1.04)  # Kage Desk
    B_furn.local_box(carpet_mat,         door_pos, in_fwd, door_r, 0.0, D - 3.6, 1.50, 3.9, 1.05, 0.04)
    B_furn.local_box("Mat_Scroll_Gold",  door_pos, in_fwd, door_r, -1.5, D - 3.6, 1.72, 0.72, 0.56, 0.40)
    B_furn.local_box("Mat_Scroll_Gold",  door_pos, in_fwd, door_r,  1.5, D - 3.6, 1.66, 0.62, 0.50, 0.28)
    B_furn.local_box(emblem_mat,         door_pos, in_fwd, door_r, 0.0, D - 2.0, 1.24, 1.30, 0.95, 1.65)  # Kage Chair
    B_furn.local_box(emblem_mat,         door_pos, in_fwd, door_r, 0.0, D - 0.46, 4.4, 3.4, 0.12, 3.4)   # Inner Wall Crest
    B_furn.local_box("Mat_Emblem_Kanji", door_pos, in_fwd, door_r, 0.0, D - 0.54, 4.4, 1.6, 0.08, 1.7)
    for bx in (-5.6, 5.6):
        B_furn.local_box(trim_mat,          door_pos, in_fwd, door_r, bx, D - 0.75, 2.0, 3.0, 0.60, 3.4)
        for sz in (1.1, 1.9, 2.7):
            B_furn.local_box("Mat_Scroll_Gold", door_pos, in_fwd, door_r, bx, D - 0.98, sz, 2.4, 0.28, 0.24)
    win_mat = "Mat_Ame_Glow_Cyan" if silhouette == "ame_spire" else ("Mat_Kiri_Lantern_Cyan" if silhouette == "kiri_pagoda" else "Mat_Window_Shoji")
    for sy in (5.0, 11.5):
        B_shell.local_box(win_mat, door_pos, in_fwd, door_r, -hw + 0.40, sy, 3.2, 0.10, 3.2, 2.8)
        B_shell.local_box(win_mat, door_pos, in_fwd, door_r,  hw - 0.40, sy, 3.2, 0.10, 3.2, 2.8)

    # ICONIC UPPER SILHOUETTE FOR EACH OF THE 5 GREAT KAGE MANSIONS!
    top_z = z_floor + H
    if silhouette == "suna_dome":
        # Monumental Kazekage Hemisphere Dome + 4 Sand-Wind Corner Turrets!
        B_shell.dome(roof_mat, (cx, cy, top_z - 0.2), 11.2, 10.5, segs=20, rings=7)
        B_shell.cyl(emblem_mat, (cx, cy, top_z + 10.0), 0.7, 0.15, 3.2, segs=10)
        for sx in (-9.5, 9.5):
            for sy in (-7.5, 7.5):
                B_shell.cyl(wall_mat, (cx + sx, cy + sy, z_floor), 2.4, 2.2, H + 3.2, segs=12)
                B_shell.dome(roof_mat, (cx + sx, cy + sy, top_z + 3.0), 2.3, 2.0, segs=12, rings=4)
    elif silhouette == "kiri_pagoda":
        # Multi-Tiered Cylindrical Mizukage Pagoda with Sweeping Teal Eaves!
        B_shell.cyl(roof_mat, (cx, cy, top_z - 0.2), 14.5, 9.5, 3.2, segs=16)
        B_shell.cyl(wall_mat, (cx, cy, top_z + 2.8), 8.2, 7.8, 5.2, segs=16)
        B_shell.cyl(roof_mat, (cx, cy, top_z + 7.6), 11.2, 6.2, 2.8, segs=16)
        B_shell.cyl(wall_mat, (cx, cy, top_z + 10.2), 5.2, 4.8, 4.0, segs=16)
        B_shell.cyl(roof_mat, (cx, cy, top_z + 14.0), 7.4, 0.5, 3.8, segs=16)
    elif silhouette == "kumo_citadel":
        # Kumogakure Mountain Citadel: Twin Alpine Spires + Central Lightning Pagoda!
        B_shell.pitched_roof(roof_mat, Vector((cx, cy, z_floor)), in_fwd, door_r, hw, hd, H - 0.1, 4.2, overhang=1.4)
        for sx in (-7.2, 7.2):
            B_shell.box(wall_mat, (cx + sx, cy, top_z + 5.5), (5.8, 5.8, 11.0))
            B_shell.cyl(roof_mat, (cx + sx, cy, top_z + 10.8), 4.6, 0.4, 4.5, segs=4)
        B_shell.box("Mat_Kumo_Gold", (cx, cy, top_z + 7.5), (4.6, 4.6, 12.0))
        B_shell.cyl("Mat_Kumo_Lightning", (cx, cy, top_z + 13.5), 0.45, 0.10, 4.8, segs=8)
    elif silhouette == "iwa_fortress":
        # Iwagakure Towering Stacked Monolith Pagoda Fortress!
        for ti, (tw, td, th) in enumerate(((18.0, 14.0, 4.5), (13.5, 10.5, 4.2), (9.2, 7.4, 4.0))):
            tz = top_z + ti * 4.4
            B_shell.box(wall_mat, (cx, cy, tz + th * 0.5), (tw, td, th))
            B_shell.box(roof_mat, (cx, cy, tz + th + 0.35), (tw + 2.4, td + 2.4, 0.75))
        B_shell.cyl(emblem_mat, (cx, cy, top_z + 13.8), 1.8, 0.3, 3.6, segs=8)
    elif silhouette == "ame_spire":
        # Pain's Iconic Towering 42m Industrial Steel Amegakure Spire + Colossal Coolant Pipes!
        B_shell.box("Mat_Ame_Steel_Dark", (cx, cy, top_z + 10.0), (14.5, 12.5, 20.0))
        B_shell.box("Mat_Ame_Steel_Mid",  (cx, cy, top_z + 24.0), (9.8, 8.8, 12.0))
        B_shell.cyl("Mat_Ame_Steel_Dark", (cx, cy, top_z + 30.0), 4.8, 1.4, 12.0, segs=10)
        # Dramatic Vertical Rib Pipes & Glowing Amber-Cyan Industrial Window Bands
        for px in (-8.2, 8.2):
            for py in (-5.5, 5.5):
                B_shell.cyl("Mat_Ame_Pipe_Rust", (cx + px, cy + py, z_floor), 0.78, 0.72, 34.0, segs=10)
        for wz in (top_z + 5.0, top_z + 11.0, top_z + 17.0, top_z + 24.0):
            B_shell.local_box("Mat_Ame_Glow_Amber", door_pos, out_n, door_r, 0.0, -hd + 6.4, wz - z_floor, 10.5, 0.25, 0.85)
            B_shell.local_box("Mat_Ame_Glow_Cyan",  door_pos, out_n, door_r, 0.0, -hd + 6.4, wz - z_floor + 2.0, 6.2, 0.25, 0.45)

    yaw_unity = math.degrees(math.atan2(out_n.x, out_n.y))
    doors_list.append({
        "id": bld_id,
        "nameVi": name_vi,
        "style": "SlidingDouble" if silhouette == "ame_spire" else "HingedDouble",
        "district": district,
        "x": round(door_pos.x, 3),
        "y": round(z_floor, 3),
        "z": round(door_pos.y, 3),
        "yaw": round(yaw_unity, 1),
        "width": round(door_w, 2),
        "height": round(door_h, 2),
        "roomCenterX": round(cx, 2),
        "roomCenterY": round(z_floor, 2),
        "roomCenterZ": round(cy, 2),
        "roomRadius": 13.5,
    })


# =========================================================================
# MONUMENTAL VILLAGE ENTRY GATE ARCH BUILDER
# =========================================================================
def build_village_gate(B: MeshBuilder, pos: Vector, out_n: Vector, pillar_mat: str, roof_mat: str, emblem_mat: str, width: float = 13.0, height: float = 11.5):
    out_n = out_n.normalized()
    right = Vector((out_n.y, -out_n.x, 0.0)).normalized()
    hw = width * 0.5
    for sgn in (-1.0, 1.0):
        B.local_box(pillar_mat, pos, out_n, right, sgn * hw, 0.0, height * 0.5, 2.6, 2.8, height)
        B.local_box("Mat_Stone_Coping", pos, out_n, right, sgn * hw, 0.0, 0.7, 3.2, 3.4, 1.4)
    B.local_box(roof_mat,   pos, out_n, right, 0.0, 0.0, height + 0.8, width + 5.8, 4.2, 1.8)
    B.local_box(emblem_mat, pos, out_n, right, 0.0, 1.55, height + 0.8, 2.8, 0.30, 2.8)
    B.local_box("Mat_Emblem_Kanji", pos, out_n, right, 0.0, 1.72, height + 0.8, 1.5, 0.12, 1.5)


# =========================================================================
# 1. CONNECTED CONTINENTAL SHINOBI HIGHWAYS (`VS_World_Highways.fbx`)
# =========================================================================
def build_continental_highways(stage):
    log("[WORLD] Building Seamless Continental Highways connecting ALL 6 Villages...")
    B = MeshBuilder()

    # A. Konoha South Gate (0, -158, 1.80) -> South Crossroads (0, -225, 1.80)
    B.ramp_road("Mat_Road_Stone", Vector((0, -154, 1.82)), Vector((0, -195, 1.81)), width=12.0, curb_mat="Mat_Stone_Wall", trim_end=7)
    B.ramp_road("Mat_Road_Stone", Vector((0, -195, 1.81)), Vector((0, -225, 1.80)), width=12.0, curb_mat="Mat_Stone_Wall", trim_start=7, trim_end=6)
    # Borderland Grass Apron around South Crossroads
    B.box("Mat_Ground_Grass", (0, -195, 1.35), (120, 95, 0.8))

    # B. Southwest Desert Highway: Crossroads (0,-225,1.8) -> (-115,-295,2.2) -> Suna Canyon Gate (-225,-365,2.5)
    B.ramp_road("Mat_Road_Stone", Vector((0, -225, 1.80)), Vector((-115, -295, 2.15)), width=10.5, curb_mat="Mat_Suna_Cliff", trim_start=7)
    B.ramp_road("Mat_Road_Stone", Vector((-115, -295, 2.15)), Vector((-228, -365, 2.50)), width=10.5, curb_mat="Mat_Suna_Cliff")
    # Desert transition terrain flanks along Southwest road
    B.box("Mat_Suna_Sand", (-150, -320, 1.75), (210, 140, 0.9))

    # C. Southeast Coastal Road & Ocean Causeway: Crossroads (0,-225,1.8) -> (+115,-295,1.6) -> Kiri Harbor Gate (+225,-365,1.4)
    B.ramp_road("Mat_Road_Stone", Vector((0, -225, 1.80)), Vector((115, -295, 1.60)), width=10.5, curb_mat="Mat_Kiri_Stone", trim_start=7)
    B.ramp_road("Mat_Kiri_Stone", Vector((115, -295, 1.60)), Vector((228, -365, 1.40)), width=10.5, rail_mat="Mat_Wood_Dark", pillar_mat="Mat_Kiri_Stone")
    B.box("Mat_Ground_Grass", (85, -278, 1.15), (120, 95, 0.8))

    # D. West Rain Viaduct: Konoha West (-132,-32,1.1) -> Junction (-215,-32,1.5) -> Amegakure Gate (-295,-32,2.0)
    # The terrain rises to 7m at the rim, then ends abruptly. Carry the road over
    # the crest and leave a level landing where it meets the north/south traffic.
    def rim_road(profile):
        for i, ((x0, z0), (x1, z1)) in enumerate(zip(profile, profile[1:])):
            B.ramp_road("Mat_Road_Stone", Vector((x0, -32, z0)), Vector((x1, -32, z1)),
                        width=10.5, curb_mat="Mat_Stone_Wall", trim_end=6 if i == len(profile) - 2 else 0)

    rim_road([(-132, 2.78), (-150, 5.70), (-164, 7.32), (-186, 7.32), (-207, 1.50), (-215, 1.50)])
    B.ramp_road("Mat_Ame_Concrete", Vector((-215, -32, 1.50)), Vector((-298, -32, 2.00)), width=10.5, rail_mat="Mat_Ame_Steel_Dark", pillar_mat="Mat_Ame_Steel_Mid", trim_start=6)
    # Industrial Cyan Lamps along Ame Viaduct
    for lx in range(-225, -295, -18):
        for sy in (-5.6, 5.6):
            B.cyl("Mat_Ame_Steel_Dark", (lx, -32 + sy, 1.7), 0.14, 0.12, 4.2, segs=6)
            B.cyl("Mat_Ame_Glow_Cyan",  (lx, -32 + sy, 5.9), 0.24, 0.24, 0.45, segs=8)

    # E. Northwest Stone Canyon Highway (climbs smoothly Y = 1.5 -> 8.0m!): Junction (-215,-32,1.5) -> (-225,130,4.8) -> Iwa Gate (-252,290,8.0)
    # Stay outside the plateau wall at |X|=237.5 until the road reaches the gate elevation.
    iwa = dict(width=10.5, curb_mat="Mat_Iwa_Crag", pillar_mat="Mat_Iwa_Masonry", pillar_step=24.0)
    B.ramp_road("Mat_Iwa_Ground", Vector((-215, -32, 1.50)), Vector((-225, 130, 4.80)), trim_start=6, **iwa)
    B.ramp_road("Mat_Iwa_Ground", Vector((-225, 130, 4.80)), Vector((-218, 290, 8.00)), trim_end=6, **iwa)
    B.ramp_road("Mat_Iwa_Ground", Vector((-218, 290, 8.00)), Vector((-252, 290, 8.00)), trim_start=6, **iwa)
    B.box("Mat_Iwa_Ground", (-218, 290, 7.69), (12, 12, 0.60))
    # Scenic Red-Stone Canyon Crags flanking the Iwa climb
    for cy_r in (40, 110, 185, 250):
        B.cyl("Mat_Iwa_Crag", (-258, cy_r, -2.0), 18.0, 12.0, 26.0, segs=8)
        B.cyl("Mat_Iwa_Crag", (-192, cy_r + 22, -2.0), 15.0, 9.5, 22.0, segs=8)

    # F. Northeast Alpine Mountain Pass (climbs smoothly Y = 1.1 -> 14.0m!): Konoha East (126,-32,1.1) -> (218,-32,2.4) -> (225,130,8.2) -> Kumo Gate (252,290,14.0)
    rim_road([(120, 0.94), (140, 2.90), (160, 5.05), (170, 6.10), (185, 6.70), (210, 2.40), (218, 2.40)])
    kumo = dict(width=10.5, rail_mat="Mat_Kumo_Gold", pillar_mat="Mat_Kumo_Rock", pillar_step=24.0)
    B.ramp_road("Mat_Kumo_Rock", Vector((218, -32, 2.40)), Vector((225, 130, 8.20)), trim_start=6, **kumo)
    B.ramp_road("Mat_Kumo_Rock", Vector((225, 130, 8.20)), Vector((218, 290, 14.00)), trim_end=6, **kumo)
    B.ramp_road("Mat_Kumo_Rock", Vector((218, 290, 14.00)), Vector((252, 290, 14.00)), trim_start=6, **kumo)
    B.box("Mat_Kumo_Rock", (218, 290, 13.69), (12, 12, 0.60))
    for x, z in ((-215, 1.5), (218, 2.4)):
        B.box("Mat_Road_Stone", (x, -32, z - 0.31), (12, 12, 0.60))
    # Scenic Alpine Mountain Crags flanking the Kumo climb
    for cy_r in (45, 120, 195, 255):
        B.cyl("Mat_Kumo_Rock", (264, cy_r, -2.0), 20.0, 8.0, 34.0, segs=8)
        B.cyl("Mat_Kumo_Snow", (264, cy_r, 27.0), 10.5, 3.0, 9.0, segs=8)

    # Connect the south gate to both northern passes without crossing Konoha's houses.
    # Reuse existing slots so Unity's material overrides survive a highways-only export.
    B_scenery = MeshBuilder()
    for x, elevation in ((-215, 1.50), (218, 2.40)):
        side = 1 if x > 0 else -1
        start = Vector((0, -195, 1.81))
        bend = Vector((side * 165, -182, 1.85))
        junction = Vector((x, -32, elevation))
        B.box("Mat_Road_Stone", (bend.x, bend.y, bend.z - 0.31), (12, 12, 0.60))
        for a, b in ((start, bend), (bend, junction)):
            B.ramp_road("Mat_Road_Stone", a, b, width=10.5, rail_mat="Mat_Wood_Dark",
                        pillar_mat="Mat_Stone_Wall", trim_start=7, trim_end=7)
            direction = (b - a).normalized()
            for k in range(1, 8):
                lateral = Vector((direction.y, -direction.x, 0)) * (5.05 if k % 2 else -5.05)
                p = a.lerp(b, k / 8) + lateral
                B_scenery.cyl("Mat_Wood_Dark", p, 0.14, 0.10, 2.8, segs=6)
                B_scenery.cyl("Mat_Wood_Plank", p + Vector((0, 0, 3.45)), 0.43, 0.10, 0.25, segs=8)
                B_scenery.cyl("Mat_Lantern_Cream", p + Vector((0, 0, 2.8)), 0.30, 0.30, 0.65, segs=8)

    # G. Waypoint signposts at crossroads.
    for sx, sy, sz in ((0, -225, 1.8), (-215, -32, 1.5), (218, -32, 2.4)):
        sx, sy = (6.5, sy) if sx == 0 else (sx + 4.8, sy + 4.8)
        B_scenery.cyl("Mat_Wood_Dark",     (sx, sy, sz), 0.24, 0.22, 4.2, segs=8)
        B_scenery.box("Mat_Wood_Plank",    (sx, sy, sz + 3.4), (2.8, 0.22, 0.72))
        B_scenery.cyl("Mat_Lantern_Cream", (sx, sy, sz + 4.1), 0.28, 0.28, 0.45, segs=8)

    hw_objs = [B.to_object("VS_World_Highways", stage), B_scenery.to_object("VS_World_Highways_Props", stage)]
    export_fbx(hw_objs, os.path.join(WORLD_DIR, "VS_World_Highways.fbx"))


# =========================================================================
# 2. SUNAGAKURE — LÀNG CÁT (SOUTHWEST, LAND OF WIND)
# =========================================================================
def build_village_suna(stage, doors_list: list):
    log("[WORLD] Building SUNAGAKURE (Làng Cát — Phong Quốc)...")
    B_sh, B_fu = MeshBuilder(), MeshBuilder()
    CX, CY, Z0 = -310.0, -365.0, 2.50

    # Desert Basin Terrain + Cobblestone Plaza + Oasis Pool + Date Palms!
    B_sh.box("Mat_Suna_Sand", (CX, CY, Z0 - 0.60), (210.0, 195.0, 1.20))
    B_sh.box("Mat_Road_Stone", (CX, CY, Z0 - 0.04), (165.0, 12.0, 0.14))  # East-West Main Desert Ave
    B_sh.box("Mat_Road_Stone", (CX, CY + 12.0, Z0 - 0.04), (16.0, 82.0, 0.14))  # North Ave -> Kazekage Dome!

    # Dramatic Terracotta Canyon Walls Encircling Sunagakure + Wind Gate Cleft at East Entrance (-228, -365)!
    for a_deg in range(0, 360, 15):
        if -18 <= a_deg <= 18:  # Keep East Highway Cleft cleanly open!
            continue
        rad = math.radians(a_deg)
        wx = CX + math.cos(rad) * 96.0
        wy = CY + math.sin(rad) * 86.0
        B_sh.cyl("Mat_Suna_Cliff", (wx, wy, Z0 - 2.0), 19.0, 14.0, 32.0 + (a_deg % 3) * 5.0, segs=8)
    # Twin Monumental Canyon Cliff Pillars framing the Sand Wind Gate!
    B_sh.cyl("Mat_Suna_Cliff", (CX + 82.0, CY - 19.0, Z0 - 2.0), 13.5, 11.0, 34.0, segs=8)
    B_sh.cyl("Mat_Suna_Cliff", (CX + 82.0, CY + 19.0, Z0 - 2.0), 13.5, 11.0, 34.0, segs=8)
    build_village_gate(B_sh, Vector((CX + 78.0, CY, Z0)), Vector((1.0, 0.0, 0.0)), "Mat_Suna_Adobe_Warm", "Mat_Suna_Cliff", "Mat_Emblem_Red", width=14.0, height=11.0)

    # Shimmering Turquoise Oasis Pool + Date Palms in Suna Central Plaza!
    B_sh.cyl("Mat_Stone_Coping",     (CX - 26.0, CY - 22.0, Z0 - 0.1), 10.5, 10.5, 0.55, segs=16)
    B_sh.cyl("Mat_Suna_Oasis_Water", (CX - 26.0, CY - 22.0, Z0 + 0.10), 9.4, 9.4, 0.25, segs=16)
    for px, py in ((CX - 37, CY - 26), (CX - 15, CY - 28), (CX - 26, CY - 34), (CX + 28, CY - 22), (CX + 46, CY + 14)):
        B_sh.cyl("Mat_Wood_Dark", (px, py, Z0), 0.36, 0.24, 6.2, segs=7)
        for fi in range(6):
            fa = fi * (math.pi / 3.0)
            B_sh.box("Mat_Palm_Frond", (px + math.cos(fa) * 1.4, py + math.sin(fa) * 1.4, Z0 + 6.3), (2.4, 0.55, 0.22), rot_z=fa)

    # ICONIC DINH KAZEKAGE (`Suna_Kazekage_Mansion`) at North End of Suna Plaza!
    build_kage_mansion(
        B_sh, B_fu, doors_list,
        "Suna_Kazekage_Mansion", "Dinh Kazekage (風影邸 • Làng Cát)", "Suna",
        (CX, CY + 48.0), Z0 + 0.50, Vector((0.0, -1.0, 0.0)),
        wall_mat="Mat_Suna_Adobe", roof_mat="Mat_Suna_Dome", floor_mat="Mat_Interior_WoodFloor",
        trim_mat="Mat_Wood_Dark", carpet_mat="Mat_Carpet_Crimson", emblem_mat="Mat_Emblem_Red",
        lantern_mat="Mat_Lantern_Orange", silhouette="suna_dome"
    )

    # 18 Enterable Spherical Adobe Desert Houses, Puppet Workshop & Bazaar Stalls!
    suna_specs = [
        ("Suna_Puppet_Workshop", "Xưởng Rối Kankuro • Làng Cát",     (CX - 26, CY + 18), Vector(( 1, 0, 0)), 11.5, 9.0, 5.0, 1),
        ("Suna_Wind_Academy",    "Học Viện Làng Cát • Phong Quốc",   (CX + 26, CY + 18), Vector((-1, 0, 0)), 12.0, 9.0, 5.2, 0),
        ("Suna_Oasis_Inn",       "Lữ Quán Ốc Đảo • Làng Cát",        (CX - 48, CY - 22), Vector(( 1, 0, 0)), 10.5, 8.5, 4.8, 2),
        ("Suna_Sand_Armory",     "Kho Nhẫn Cụ Sa Mạc • Làng Cát",    (CX + 22, CY - 16), Vector(( 0, 1, 0)), 10.0, 8.5, 4.6, 1),
        ("Suna_Bazaar_West",     "Chợ Gia Vị Sa Mạc • Khu Tây",      (CX + 44, CY - 16), Vector(( 0, 1, 0)),  9.5, 8.0, 4.4, 1),
        ("Suna_Bazaar_East",     "Tiệm Trà Cát Vàng • Làng Cát",     (CX + 60, CY - 16), Vector(( 0, 1, 0)),  9.5, 8.0, 4.4, 0),
    ]
    for i, (bid, bvi, bxy, bn, bw, bd, bh, fv) in enumerate(suna_specs):
        build_enterable_house(
            B_sh, B_fu, doors_list, bid, bvi, "Suna", bxy, Z0 + 0.16, bn,
            bw, bd, bh, 2.0, 2.5, "Mat_Suna_Adobe", "Mat_Suna_Dome", "Mat_Interior_WoodFloor",
            "Mat_Wood_Dark", "Mat_Lantern_Orange", "suna", "SlidingDouble", "dome", "Mat_Suna_Rug_Gold", fv
        )

    # 12 Additional Adobe Desert Homes lining North/South/West streets!
    extra_suna = [
        ((CX + 44, CY + 16), Vector((0, -1, 0))), ((CX + 60, CY + 16), Vector((0, -1, 0))),
        ((CX - 46, CY + 16), Vector((0, -1, 0))), ((CX - 62, CY + 16), Vector((0, -1, 0))),
        ((CX - 62, CY - 16), Vector((0,  1, 0))), ((CX - 46, CY + 36), Vector((1,  0, 0))),
        ((CX + 46, CY + 36), Vector((-1, 0, 0))), ((CX - 26, CY + 36), Vector((1,  0, 0))),
        ((CX + 26, CY + 36), Vector((-1, 0, 0))), ((CX - 4,  CY - 22), Vector((0,  1, 0))),
        ((CX + 12, CY - 38), Vector((0,  1, 0))), ((CX + 32, CY - 38), Vector((0,  1, 0))),
    ]
    suna_labels = ["Nhà Vòm Cư Dân • Làng Cát", "Nhà Tường Đất • Phong Quốc", "Quán Nghỉ Thương Nhân • Làng Cát"]
    for idx, (xy, nrm) in enumerate(extra_suna):
        build_enterable_house(
            B_sh, B_fu, doors_list, f"Suna_House_{idx+1:02d}", suna_labels[idx % 3], "Suna",
            xy, Z0 + 0.16, nrm, 8.8, 7.6, 4.4, 1.6, 2.4,
            "Mat_Suna_Adobe" if idx % 2 == 0 else "Mat_Suna_Adobe_Warm", "Mat_Suna_Dome",
            "Mat_Interior_WoodFloor", "Mat_Wood_Dark", "Mat_Lantern_Orange",
            "suna", "SlidingSingle", "dome", "Mat_Suna_Rug_Gold", idx
        )

    objs = [B_sh.to_object("VS_Village_Suna_Shell", stage), B_fu.to_object("VS_Village_Suna_Furn", stage)]
    export_fbx(objs, os.path.join(WORLD_DIR, "VS_Village_Suna.fbx"))


# =========================================================================
# 3. KIRIGAKURE — LÀNG SƯƠNG MÙ (SOUTHEAST, LAND OF WATER)
# =========================================================================
def build_village_kiri(stage, doors_list: list):
    log("[WORLD] Building KIRIGAKURE (Làng Sương Mù — Thủy Quốc)...")
    B_sh, B_fu = MeshBuilder(), MeshBuilder()
    CX, CY, Z0 = 310.0, -365.0, 1.40

    # Emerald Coastal Sea Plane + Elevated Stone Harbor Islands & Canal Bridges!
    B_sh.box("Mat_Kiri_Sea",   (CX, CY, Z0 - 1.50), (260.0, 220.0, 0.30))
    B_sh.box("Mat_Kiri_Stone", (CX, CY, Z0 - 0.55), (168.0, 145.0, 1.10))
    # Canal Water Channel slicing across Southern Harbor + 3 Arched Bridges!
    B_sh.box("Mat_Kiri_Sea", (CX, CY - 24.0, Z0 + 0.04), (164.0, 14.0, 0.20))
    for bx in (CX - 42.0, CX, CX + 42.0):
        B_sh.ramp_road("Mat_Wood_Plank", Vector((bx, CY - 33.0, Z0)), Vector((bx, CY - 24.0, Z0 + 1.4)), width=6.5, rail_mat="Mat_Wood_Dark")
        B_sh.ramp_road("Mat_Wood_Plank", Vector((bx, CY - 24.0, Z0 + 1.4)), Vector((bx, CY - 15.0, Z0)), width=6.5, rail_mat="Mat_Wood_Dark")
    # Main Harbor Boulevard + Mist Gate at West Causeway Entrance (CX - 78, CY)!
    B_sh.box("Mat_Road_Stone", (CX, CY, Z0 + 0.02), (162.0, 12.0, 0.14))
    B_sh.box("Mat_Road_Stone", (CX, CY + 12.0, Z0 + 0.02), (14.0, 74.0, 0.14))
    build_village_gate(B_sh, Vector((CX - 78.0, CY, Z0)), Vector((-1.0, 0.0, 0.0)), "Mat_Kiri_Stone", "Mat_Kiri_Roof_Teal", "Mat_Kiri_Carpet_Blue", width=13.5, height=11.0)

    # Misty Coastal Sea Rocks & Moored Wooden Boats along Harbor Rim
    for sx, sy in ((CX - 94, CY - 38), (CX + 96, CY - 32), (CX + 92, CY + 48), (CX - 92, CY + 44)):
        B_sh.cyl("Mat_Kiri_Stone", (sx, sy, Z0 - 2.0), 14.0, 7.0, 22.0, segs=7)
    for bx in (CX - 22.0, CX + 22.0):
        B_sh.box("Mat_Wood_Dark", (bx, CY - 24.0, Z0 + 0.35), (6.5, 2.4, 0.85))
        B_sh.box("Mat_Kiri_Roof_Teal", (bx, CY - 24.0, Z0 + 1.25), (3.4, 2.0, 0.95))

    # ICONIC DINH MIZUKAGE (`Kiri_Mizukage_Mansion`) — Multi-Tiered Cylindrical Teal Pagoda!
    build_kage_mansion(
        B_sh, B_fu, doors_list,
        "Kiri_Mizukage_Mansion", "Dinh Mizukage (水影邸 • Làng Sương Mù)", "Kiri",
        (CX, CY + 46.0), Z0 + 0.50, Vector((0.0, -1.0, 0.0)),
        wall_mat="Mat_Kiri_Wall", roof_mat="Mat_Kiri_Roof_Teal", floor_mat="Mat_Interior_WoodFloor",
        trim_mat="Mat_Wood_Dark", carpet_mat="Mat_Kiri_Carpet_Blue", emblem_mat="Mat_Kiri_Carpet_Blue",
        lantern_mat="Mat_Kiri_Lantern_Cyan", silhouette="kiri_pagoda"
    )

    # 18 Enterable Misty Harbor Houses, Seven-Swordsmen Armory & Tea Pavilions!
    kiri_specs = [
        ("Kiri_SevenSwords_Armory", "Kho Thất Kiếm • Làng Sương Mù",  (CX - 26, CY + 16), Vector(( 1, 0, 0)), 11.5, 9.0, 5.2, 1),
        ("Kiri_Mist_Academy",       "Học Viện Sương Mù • Thủy Quốc",  (CX + 26, CY + 16), Vector((-1, 0, 0)), 12.0, 9.0, 5.2, 0),
        ("Kiri_Harbor_Inn",         "Lữ Quán Bến Sương • Làng Sương Mù",(CX - 48, CY - 44), Vector(( 0, 1, 0)), 10.5, 8.5, 4.8, 2),
        ("Kiri_Tea_Pavilion",       "Trà Quán Bờ Biển • Thủy Quốc",   (CX + 22, CY - 44), Vector(( 0, 1, 0)), 10.5, 8.5, 4.6, 0),
        ("Kiri_Boat_Guild",         "Xưởng Thuyền Hải Cảng • Làng Sương Mù",(CX - 22, CY - 44), Vector((0, 1, 0)), 10.0, 8.2, 4.6, 1),
        ("Kiri_Shinobi_Clinic",     "Y Quán Thủy Quốc • Làng Sương Mù",(CX + 48, CY - 44), Vector(( 0, 1, 0)), 10.0, 8.2, 4.6, 2),
    ]
    for bid, bvi, bxy, bn, bw, bd, bh, fv in kiri_specs:
        build_enterable_house(
            B_sh, B_fu, doors_list, bid, bvi, "Kiri", bxy, Z0 + 0.16, bn,
            bw, bd, bh, 2.0, 2.5, "Mat_Kiri_Wall", "Mat_Kiri_Roof_Teal", "Mat_Tatami_Green",
            "Mat_Wood_Dark", "Mat_Kiri_Lantern_Cyan", "kiri", "SlidingDouble", "pitched", "Mat_Kiri_Carpet_Blue", fv
        )

    extra_kiri = [
        ((CX - 56, CY + 14), Vector((0, -1, 0))), ((CX - 40, CY + 14), Vector((0, -1, 0))),
        ((CX + 40, CY + 14), Vector((0, -1, 0))), ((CX + 56, CY + 14), Vector((0, -1, 0))),
        ((CX - 56, CY + 34), Vector((1,  0, 0))), ((CX + 56, CY + 34), Vector((-1, 0, 0))),
        ((CX - 26, CY + 34), Vector((1,  0, 0))), ((CX + 26, CY + 34), Vector((-1, 0, 0))),
        ((CX - 56, CY - 10), Vector((0,  1, 0))), ((CX - 22, CY - 10), Vector((0,  1, 0))),
        ((CX + 22, CY - 10), Vector((0,  1, 0))), ((CX + 56, CY - 10), Vector((0,  1, 0))),
    ]
    kiri_labels = ["Nhà Sàn Sương Mù • Thủy Quốc", "Nhà Ngư Phủ • Làng Sương Mù", "Tiệm Hải Sản & Trà • Thủy Quốc"]
    for idx, (xy, nrm) in enumerate(extra_kiri):
        build_enterable_house(
            B_sh, B_fu, doors_list, f"Kiri_House_{idx+1:02d}", kiri_labels[idx % 3], "Kiri",
            xy, Z0 + 0.16, nrm, 8.8, 7.6, 4.4, 1.6, 2.4,
            "Mat_Kiri_Wall", "Mat_Kiri_Roof_Teal" if idx % 2 == 0 else "Mat_Kiri_Roof_Slate",
            "Mat_Tatami_Green" if idx % 2 == 0 else "Mat_Interior_WoodFloor",
            "Mat_Wood_Dark", "Mat_Kiri_Lantern_Cyan", "kiri", "SlidingSingle", "pitched", "Mat_Kiri_Carpet_Blue", idx
        )

    objs = [B_sh.to_object("VS_Village_Kiri_Shell", stage), B_fu.to_object("VS_Village_Kiri_Furn", stage)]
    export_fbx(objs, os.path.join(WORLD_DIR, "VS_Village_Kiri.fbx"))


# =========================================================================
# 4. KUMOGAKURE — LÀNG MÂY (NORTHEAST, LAND OF LIGHTNING, ELEVATED 14m!)
# =========================================================================
def build_village_kumo(stage, doors_list: list):
    log("[WORLD] Building KUMOGAKURE (Làng Mây — Lôi Quốc)...")
    B_sh, B_fu = MeshBuilder(), MeshBuilder()
    CX, CY, Z0 = 330.0, 290.0, 14.00

    # Towering Alpine Mountain Plateau + Sea of Glowing White Clouds Encircling the Peak!
    B_sh.box("Mat_Kumo_Rock", (CX, CY, Z0 - 9.0), (185.0, 165.0, 18.0))
    B_sh.box("Mat_Road_Stone", (CX, CY, Z0 + 0.02), (160.0, 13.0, 0.16))
    B_sh.box("Mat_Road_Stone", (CX, CY + 12.0, Z0 + 0.02), (15.0, 76.0, 0.16))
    build_village_gate(B_sh, Vector((CX - 76.0, CY, Z0)), Vector((-1.0, 0.0, 0.0)), "Mat_Kumo_Wall", "Mat_Kumo_Roof_Navy", "Mat_Kumo_Gold", width=14.0, height=12.0)

    # Majestic Snow-Capped Sharp Alpine Peaks & Sea-of-Clouds Floating Ring Below the Rim!
    for a_deg in range(0, 360, 30):
        rad = math.radians(a_deg)
        # Luminous cloud banks floating dramatically below the plateau rim!
        B_sh.cyl("Mat_Kumo_Cloud", (CX + math.cos(rad) * 106.0, CY + math.sin(rad) * 96.0, Z0 - 5.5), 24.0, 20.0, 3.4, segs=10)
        if 145 <= a_deg <= 215:
            continue
        mx, my = CX + math.cos(rad) * 96.0, CY + math.sin(rad) * 86.0
        B_sh.cyl("Mat_Kumo_Rock", (mx, my, Z0 - 14.0), 19.0, 8.2, 34.0, segs=7)
        B_sh.cyl("Mat_Kumo_Snow", (mx, my, Z0 + 19.5),  8.6, 0.3, 15.0, segs=7)

    # ICONIC DINH RAIKAGE (`Kumo_Raikage_Mansion`) — Twin-Tower Mountain Citadel!
    build_kage_mansion(
        B_sh, B_fu, doors_list,
        "Kumo_Raikage_Mansion", "Dinh Raikage (雷影邸 • Làng Mây)", "Kumo",
        (CX, CY + 46.0), Z0 + 0.50, Vector((0.0, -1.0, 0.0)),
        wall_mat="Mat_Kumo_Wall", roof_mat="Mat_Kumo_Roof_Navy", floor_mat="Mat_Interior_WoodFloor",
        trim_mat="Mat_Wood_Dark", carpet_mat="Mat_Kumo_Roof_Navy", emblem_mat="Mat_Kumo_Gold",
        lantern_mat="Mat_Kumo_Lightning", silhouette="kumo_citadel"
    )

    # 17 Enterable Alpine Cloud Lodges, Lightning Arena & Training Halls!
    kumo_specs = [
        ("Kumo_Lightning_Arena", "Đấu Trường Lôi Quốc • Làng Mây",  (CX - 26, CY + 16), Vector(( 1, 0, 0)), 12.0, 9.2, 5.4, 1),
        ("Kumo_Cloud_Library",   "Thư Viện Đỉnh Mây • Lôi Quốc",    (CX + 26, CY + 16), Vector((-1, 0, 0)), 11.5, 9.0, 5.2, 0),
        ("Kumo_KillerBee_Dojo",  "Võ Đường Bát Vĩ • Làng Mây",      (CX - 26, CY - 18), Vector(( 0, 1, 0)), 11.0, 8.8, 5.0, 1),
        ("Kumo_Thunder_Armory",  "Xưởng Lôi Kiếm • Làng Mây",       (CX + 26, CY - 18), Vector(( 0, 1, 0)), 10.5, 8.5, 4.8, 1),
        ("Kumo_Summit_Inn",      "Lữ Quán Thượng Đỉnh • Lôi Quốc",  (CX,      CY - 20), Vector(( 0, 1, 0)), 11.0, 8.5, 5.0, 2),
    ]
    for bid, bvi, bxy, bn, bw, bd, bh, fv in kumo_specs:
        build_enterable_house(
            B_sh, B_fu, doors_list, bid, bvi, "Kumo", bxy, Z0 + 0.16, bn,
            bw, bd, bh, 2.0, 2.5, "Mat_Kumo_Wall", "Mat_Kumo_Roof_Navy", "Mat_Interior_WoodFloor",
            "Mat_Wood_Dark", "Mat_Kumo_Lightning", "kumo", "HingedDouble", "pitched", "Mat_Kumo_Gold", fv
        )

    extra_kumo = [
        ((CX - 54, CY + 16), Vector((0, -1, 0))), ((CX + 54, CY + 16), Vector((0, -1, 0))),
        ((CX - 54, CY - 18), Vector((0,  1, 0))), ((CX + 54, CY - 18), Vector((0,  1, 0))),
        ((CX - 48, CY + 36), Vector((1,  0, 0))), ((CX + 48, CY + 36), Vector((-1, 0, 0))),
        ((CX - 26, CY + 36), Vector((1,  0, 0))), ((CX + 26, CY + 36), Vector((-1, 0, 0))),
        ((CX - 42, CY - 38), Vector((0,  1, 0))), ((CX - 14, CY - 38), Vector((0,  1, 0))),
        ((CX + 14, CY - 38), Vector((0,  1, 0))), ((CX + 42, CY - 38), Vector((0,  1, 0))),
    ]
    kumo_labels = ["Nhà Vách Núi • Làng Mây", "Trạm Canh Lôi Quốc • Làng Mây", "Nhà Cư Dân Đỉnh Mây"]
    for idx, (xy, nrm) in enumerate(extra_kumo):
        build_enterable_house(
            B_sh, B_fu, doors_list, f"Kumo_House_{idx+1:02d}", kumo_labels[idx % 3], "Kumo",
            xy, Z0 + 0.16, nrm, 8.8, 7.6, 4.6, 1.6, 2.4,
            "Mat_Kumo_Wall", "Mat_Kumo_Roof_Navy", "Mat_Tatami_Green" if idx % 2 == 0 else "Mat_Interior_WoodFloor",
            "Mat_Wood_Dark", "Mat_Kumo_Lightning", "kumo", "SlidingDouble", "pitched", "Mat_Cloth_Navy", idx
        )

    objs = [B_sh.to_object("VS_Village_Kumo_Shell", stage), B_fu.to_object("VS_Village_Kumo_Furn", stage)]
    export_fbx(objs, os.path.join(WORLD_DIR, "VS_Village_Kumo.fbx"))


# =========================================================================
# 5. IWAGAKURE — LÀNG ĐÁ (NORTHWEST, LAND OF EARTH, ELEVATED 8m!)
# =========================================================================
def build_village_iwa(stage, doors_list: list):
    log("[WORLD] Building IWAGAKURE (Làng Đá — Thổ Quốc)...")
    B_sh, B_fu = MeshBuilder(), MeshBuilder()
    CX, CY, Z0 = -330.0, 290.0, 8.00

    # Solid Red-Brown Stone Mesa + Canyon Road + Stone Gate at East Approach (CX + 76, CY)!
    B_sh.box("Mat_Iwa_Ground", (CX, CY, Z0 - 5.5), (185.0, 165.0, 11.0))
    B_sh.box("Mat_Road_Stone", (CX, CY, Z0 + 0.02), (160.0, 13.0, 0.16))
    B_sh.box("Mat_Road_Stone", (CX, CY + 12.0, Z0 + 0.02), (15.0, 76.0, 0.16))
    build_village_gate(B_sh, Vector((CX + 76.0, CY, Z0)), Vector((1.0, 0.0, 0.0)), "Mat_Iwa_Crag", "Mat_Iwa_Roof_Rust", "Mat_Emblem_Red", width=14.0, height=11.5)

    # Colossal Red-Ochre Monolith Crags & Natural Rock Pillars Ringing Iwagakure!
    for a_deg in range(0, 360, 24):
        if -25 <= a_deg <= 25:
            continue
        rad = math.radians(a_deg)
        B_sh.cyl("Mat_Iwa_Crag", (CX + math.cos(rad) * 94.0, CY + math.sin(rad) * 84.0, Z0 - 8.0), 17.0, 13.0, 36.0 + (a_deg % 3) * 6.0, segs=7)

    # ICONIC DINH TSUCHIKAGE (`Iwa_Tsuchikage_Mansion`) — Stacked Red-Stone Fortress!
    build_kage_mansion(
        B_sh, B_fu, doors_list,
        "Iwa_Tsuchikage_Mansion", "Dinh Tsuchikage (土影邸 • Làng Đá)", "Iwa",
        (CX, CY + 46.0), Z0 + 0.50, Vector((0.0, -1.0, 0.0)),
        wall_mat="Mat_Iwa_Masonry", roof_mat="Mat_Iwa_Roof_Rust", floor_mat="Mat_Interior_WoodFloor",
        trim_mat="Mat_Wood_Dark", carpet_mat="Mat_Carpet_Crimson", emblem_mat="Mat_Emblem_Red",
        lantern_mat="Mat_Iwa_Forge_Glow", silhouette="iwa_fortress"
    )

    # 17 Enterable Chiseled Stone Houses, Blacksmith Forge & Earth Guardhouses!
    iwa_specs = [
        ("Iwa_Blacksmith_Forge", "Lò Rèn Thổ Quốc • Làng Đá",      (CX - 26, CY + 16), Vector(( 1, 0, 0)), 11.5, 9.0, 5.0, 2),
        ("Iwa_Earth_Academy",    "Học Viện Làng Đá • Thổ Quốc",     (CX + 26, CY + 16), Vector((-1, 0, 0)), 12.0, 9.0, 5.2, 0),
        ("Iwa_Explosion_Corps",  "Xưởng Bộc Độn • Làng Đá",         (CX - 26, CY - 18), Vector(( 0, 1, 0)), 10.5, 8.5, 4.8, 1),
        ("Iwa_Stone_Armory",     "Kho Vũ Khí Đá Tảng • Làng Đá",    (CX + 26, CY - 18), Vector(( 0, 1, 0)), 10.5, 8.5, 4.8, 1),
        ("Iwa_Canyon_Tavern",    "Quán Rượu Hẻm Đá • Thổ Quốc",     (CX,      CY - 20), Vector(( 0, 1, 0)), 11.0, 8.5, 4.8, 0),
    ]
    for bid, bvi, bxy, bn, bw, bd, bh, fv in iwa_specs:
        build_enterable_house(
            B_sh, B_fu, doors_list, bid, bvi, "Iwa", bxy, Z0 + 0.16, bn,
            bw, bd, bh, 2.0, 2.5, "Mat_Iwa_Masonry", "Mat_Iwa_Roof_Rust", "Mat_Interior_WoodFloor",
            "Mat_Wood_Dark", "Mat_Iwa_Forge_Glow", "iwa", "HingedDouble", "flat_stone", "Mat_Carpet_Crimson", fv
        )

    extra_iwa = [
        ((CX - 54, CY + 16), Vector((0, -1, 0))), ((CX + 54, CY + 16), Vector((0, -1, 0))),
        ((CX - 54, CY - 18), Vector((0,  1, 0))), ((CX + 54, CY - 18), Vector((0,  1, 0))),
        ((CX - 48, CY + 36), Vector((1,  0, 0))), ((CX + 48, CY + 36), Vector((-1, 0, 0))),
        ((CX - 26, CY + 36), Vector((1,  0, 0))), ((CX + 26, CY + 36), Vector((-1, 0, 0))),
        ((CX - 42, CY - 38), Vector((0,  1, 0))), ((CX - 14, CY - 38), Vector((0,  1, 0))),
        ((CX + 14, CY - 38), Vector((0,  1, 0))), ((CX + 42, CY - 38), Vector((0,  1, 0))),
    ]
    iwa_labels = ["Nhà Đá Khối • Làng Đá", "Pháo Đài Hẻm Núi • Thổ Quốc", "Nhà Thợ Rèn • Làng Đá"]
    for idx, (xy, nrm) in enumerate(extra_iwa):
        build_enterable_house(
            B_sh, B_fu, doors_list, f"Iwa_House_{idx+1:02d}", iwa_labels[idx % 3], "Iwa",
            xy, Z0 + 0.16, nrm, 8.8, 7.6, 4.6, 1.6, 2.4,
            "Mat_Iwa_Masonry", "Mat_Iwa_Roof_Rust", "Mat_Interior_WoodFloor",
            "Mat_Wood_Dark", "Mat_Iwa_Forge_Glow", "iwa", "HingedSingle", "flat_stone", "Mat_Carpet_Crimson", idx
        )

    objs = [B_sh.to_object("VS_Village_Iwa_Shell", stage), B_fu.to_object("VS_Village_Iwa_Furn", stage)]
    export_fbx(objs, os.path.join(WORLD_DIR, "VS_Village_Iwa.fbx"))


# =========================================================================
# 6. AMEGAKURE — LÀNG MƯA (WEST, LAND OF RAIN — PAIN'S STEEL METROPOLIS!)
# =========================================================================
def build_village_ame(stage, doors_list: list):
    log("[WORLD] Building AMEGAKURE (Làng Mưa — Vũ Quốc)...")
    B_sh, B_fu = MeshBuilder(), MeshBuilder()
    CX, CY, Z0 = -370.0, -32.0, 2.00

    # Moody Dark Rain Lake + Elevated Reinforced Concrete Decks & Industrial Gate at East Viaduct (CX + 72, CY)!
    B_sh.box("Mat_Ame_Water",    (CX, CY, Z0 - 1.90), (240.0, 210.0, 0.30))
    B_sh.box("Mat_Ame_Concrete", (CX, CY, Z0 - 0.65), (156.0, 140.0, 1.30))
    B_sh.box("Mat_Ame_Steel_Mid",(CX, CY, Z0 + 0.02), (152.0, 12.0, 0.14))
    B_sh.box("Mat_Ame_Steel_Mid",(CX, CY + 10.0, Z0 + 0.02), (14.0, 72.0, 0.14))
    build_village_gate(B_sh, Vector((CX + 72.0, CY, Z0)), Vector((1.0, 0.0, 0.0)), "Mat_Ame_Steel_Dark", "Mat_Ame_Steel_Mid", "Mat_Ame_Glow_Cyan", width=13.0, height=12.0)

    # Dramatic High Overhead Steel Sky-Pipes Flanking Back Skyline & Industrial Towers!
    B_sh.box("Mat_Ame_Pipe_Rust", (CX, CY + 28.0, Z0 + 18.5), (128.0, 0.85, 0.85))
    B_sh.box("Mat_Ame_Pipe_Rust", (CX, CY + 28.0, Z0 + 21.5), (128.0, 0.70, 0.70))
    for tx, ty, th in ((CX - 66, CY + 54, 28), (CX + 62, CY + 54, 26), (CX - 68, CY - 52, 24), (CX + 58, CY - 52, 22)):
        B_sh.box("Mat_Ame_Steel_Dark", (tx, ty, Z0 + th * 0.5), (11.0, 10.0, th))
        B_sh.cyl("Mat_Ame_Pipe_Rust",  (tx + 5.8, ty, Z0), 0.6, 0.6, th + 4.0, segs=8)
        B_sh.box("Mat_Ame_Glow_Amber", (tx, ty - 5.1, Z0 + th * 0.65), (7.5, 0.2, 0.8))

    # ICONIC THÁP AMEGAKURE — PAIN'S 42m STEEL CITADEL SPIRE!
    build_kage_mansion(
        B_sh, B_fu, doors_list,
        "Ame_Pain_Tower", "Tháp Amegakure • Dinh Pain (雨隠れの塔)", "Ame",
        (CX, CY + 44.0), Z0 + 0.50, Vector((0.0, -1.0, 0.0)),
        wall_mat="Mat_Ame_Steel_Dark", roof_mat="Mat_Ame_Steel_Mid", floor_mat="Mat_Ame_Concrete",
        trim_mat="Mat_Ame_Steel_Mid", carpet_mat="Mat_Carpet_Crimson", emblem_mat="Mat_Ame_Glow_Amber",
        lantern_mat="Mat_Ame_Glow_Cyan", silhouette="ame_spire"
    )

    # 17 Enterable Industrial Steel Towers, Rain Shinobi Barracks & Intel Facilities!
    ame_specs = [
        ("Ame_Intel_Tower",    "Tháp Tình Báo Vũ Quốc • Làng Mưa",  (CX - 26, CY + 16), Vector(( 1, 0, 0)), 11.0, 9.0, 9.5, 2),
        ("Ame_Rain_Barracks",  "Doanh Trại Nhẫn Giả Mưa • Làng Mưa",(CX + 26, CY + 16), Vector((-1, 0, 0)), 11.0, 9.0, 9.0, 1),
        ("Ame_Steel_Depot",    "Kho Khí Cụ Thép • Làng Mưa",        (CX - 26, CY - 18), Vector(( 0, 1, 0)), 10.5, 8.5, 7.5, 1),
        ("Ame_Canal_Teahouse", "Trà Quán Trong Mưa • Vũ Quốc",      (CX + 26, CY - 18), Vector(( 0, 1, 0)), 10.5, 8.5, 6.8, 0),
        ("Ame_Command_Post",   "Trạm Kiểm Soát Vũ Quốc • Làng Mưa", (CX,      CY - 20), Vector(( 0, 1, 0)), 11.0, 8.5, 8.2, 2),
    ]
    for bid, bvi, bxy, bn, bw, bd, bh, fv in ame_specs:
        build_enterable_house(
            B_sh, B_fu, doors_list, bid, bvi, "Ame", bxy, Z0 + 0.16, bn,
            bw, bd, bh, 2.0, 2.5, "Mat_Ame_Steel_Dark", "Mat_Ame_Steel_Mid", "Mat_Ame_Concrete",
            "Mat_Ame_Steel_Mid", "Mat_Ame_Glow_Cyan", "ame", "SlidingDouble", "industrial", "Mat_Carpet_Crimson", fv
        )

    extra_ame = [
        ((CX - 52, CY + 16), Vector((0, -1, 0))), ((CX + 52, CY + 16), Vector((0, -1, 0))),
        ((CX - 52, CY - 18), Vector((0,  1, 0))), ((CX + 52, CY - 18), Vector((0,  1, 0))),
        ((CX - 46, CY + 34), Vector((1,  0, 0))), ((CX + 46, CY + 34), Vector((-1, 0, 0))),
        ((CX - 26, CY + 34), Vector((1,  0, 0))), ((CX + 26, CY + 34), Vector((-1, 0, 0))),
        ((CX - 40, CY - 38), Vector((0,  1, 0))), ((CX - 14, CY - 38), Vector((0,  1, 0))),
        ((CX + 14, CY - 38), Vector((0,  1, 0))), ((CX + 40, CY - 38), Vector((0,  1, 0))),
    ]
    ame_labels = ["Tháp Thép Cư Dân • Làng Mưa", "Nhà Ống Công Nghiệp • Vũ Quốc", "Trạm Canh Mưa • Làng Mưa"]
    for idx, (xy, nrm) in enumerate(extra_ame):
        build_enterable_house(
            B_sh, B_fu, doors_list, f"Ame_House_{idx+1:02d}", ame_labels[idx % 3], "Ame",
            xy, Z0 + 0.16, nrm, 8.8, 7.6, 6.2 + (idx % 3) * 1.4, 1.7, 2.4,
            "Mat_Ame_Steel_Dark" if idx % 2 == 0 else "Mat_Ame_Concrete", "Mat_Ame_Steel_Mid",
            "Mat_Ame_Concrete", "Mat_Ame_Steel_Mid", "Mat_Ame_Glow_Amber",
            "ame", "SlidingSingle", "industrial", "Mat_Cloth_Navy", idx
        )

    objs = [B_sh.to_object("VS_Village_Ame_Shell", stage), B_fu.to_object("VS_Village_Ame_Furn", stage)]
    export_fbx(objs, os.path.join(WORLD_DIR, "VS_Village_Ame.fbx"))


def main():
    log("=== SHINOBI CONTINENT 5-VILLAGE + CONNECTED HIGHWAYS EXPORTER ===")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    stage = bpy.data.collections.new("_ShinobiContinentStage")
    bpy.context.scene.collection.children.link(stage)

    if "--highways-only" in sys.argv:
        build_continental_highways(stage)
        return

    # Save World Material Manifest
    manifest = {}
    for mn, (tint, cat) in WORLD_MATERIALS.items():
        manifest[mn] = {
            "tint": tint, "textures": [], "category": cat,
            "emissive": (cat == "emissive"), "foliage": (cat == "foliage"), "water": (cat == "water"),
        }
    with open(os.path.join(WORLD_DIR, "world_materials.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)

    doors_list = []
    build_continental_highways(stage)
    build_village_suna(stage, doors_list)
    build_village_kiri(stage, doors_list)
    build_village_kumo(stage, doors_list)
    build_village_iwa(stage, doors_list)
    build_village_ame(stage, doors_list)

    # Save new 5-village door manifest (loaded seamlessly alongside Konoha's 245 doors!)
    payload = {"doors": doors_list}
    for out_p in (os.path.join(WORLD_DIR, "shinobi_world_doors.json"), os.path.join(RES_DIR, "shinobi_world_doors.json")):
        with open(out_p, "w", encoding="utf-8") as f:
            json.dump(payload, f, indent=2, ensure_ascii=False)

    log(f"=== SHINOBI CONTINENT EXPORT COMPLETE: {len(doors_list)} NEW VILLAGE DOORS (+ 245 Konoha = {len(doors_list)+245} TOTAL!) ===")


if __name__ == "__main__":
    main()
