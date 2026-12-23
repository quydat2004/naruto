"""
Export High-Craft Konoha Vertical Slice Corridor from `Assets/Map/Authoring~/build/konoha-relief.blend`
=====================================================================================================
Extracts ONLY the locked Vertical Slice route:
  Konoha South Gate -> Cobblestone South Approach -> Canal & Arched Bridge ->
  Main Avenue & Ichiraku Ramen -> Hokage Mansion Plaza -> Sculpted 7-Hokage Monument Cliff!

Outputs under `Assets/Game/VerticalSlice/Konoha/`:
  1. `VS_Konoha_TerrainRoads.fbx`  (Terrain, cobblestone avenues, river embankments, stone footings)
  2. `VS_Konoha_Architecture.fbx`  (SouthGate, Konoha houses incl. Ichiraku + Noren + Lanterns,
                                    Hokage Mansion + Fire Emblem, Bridges, Docks, Boats, Surface Reveals)
  3. `VS_Konoha_HokageCliff.fbx`   (Cliff Main + Crags + Pavilions + Decimated 7-Hokage Carved Gallery I-VII!)
  4. `VS_Konoha_Foliage.fbx`       (UV-mapped alpha-card hero framing trees, roadside shrubs, cliff cleft flora)
  5. `VS_Konoha_Water.fbx`         (Canal river water plane for stylized animated URP water)
  6. `VS_Konoha_HeroProps.fbx`     (Hand-authored Blender street dressing along South Gate -> Ichiraku -> Plaza:
                                    stone curbs, storm grates, 18 pairs of timber poles + sagging cables + glowing
                                    lanterns, Ichiraku outdoor counter/stools/steaming pot, vendor stalls, crates,
                                    barrels, potted evergreens, and stone shinobi waypoint lantern!)
  7. `konoha_materials.json`       (Complete extracted material tint/texture/category manifest for Unity URP)
"""
import json
import math
import os
import bpy
import bmesh
from mathutils import Vector, Matrix

ROOT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
BLEND_PATH = os.path.join(ROOT_DIR, "Assets", "Map", "Authoring~", "build", "konoha-relief.blend")
OUT_DIR = os.path.join(ROOT_DIR, "Assets", "Game", "VerticalSlice", "Konoha")
os.makedirs(OUT_DIR, exist_ok=True)


def world_bbox(obj):
    pts = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    xs = [p.x for p in pts]
    ys = [p.y for p in pts]
    zs = [p.z for p in pts]
    return min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)


def bbox_center(obj):
    x0, x1, y0, y1, z0, z1 = world_bbox(obj)
    return Vector(((x0 + x1) * 0.5, (y0 + y1) * 0.5, (z0 + z1) * 0.5))


def extract_material_manifest():
    """Walk Blender node trees to extract genuine albedo tints, texture basenames, and semantic types."""
    manifest = {}
    for mat in bpy.data.materials:
        name = mat.name
        info = {
            "tint": [0.85, 0.85, 0.85],
            "textures": [],
            "category": "plaster",
            "emissive": False,
            "foliage": False,
            "water": False,
        }
        # Parse hex color embedded in OW_xxxxxx / Nature_*_xxxxxx material names!
        parts = name.split("_")
        last = parts[-1]
        if len(last) == 6 and all(c in "0123456789abcdefABCDEF" for c in last):
            r = int(last[0:2], 16) / 255.0
            g = int(last[2:4], 16) / 255.0
            b = int(last[4:6], 16) / 255.0
            info["tint"] = [round(r, 3), round(g, 3), round(b, 3)]

        # Also inspect Blender node tree for RGB / Mix tint and TEX_IMAGE references
        if mat.use_nodes and mat.node_tree:
            nt = mat.node_tree
            found_rgb = None
            for node in nt.nodes:
                if node.type == 'TEX_IMAGE' and node.image:
                    tex_name = os.path.basename(node.image.filepath or node.image.name)
                    if tex_name and tex_name not in info["textures"]:
                        info["textures"].append(tex_name)
                elif node.type == 'RGB':
                    c = node.outputs[0].default_value
                    found_rgb = [round(c[0], 3), round(c[1], 3), round(c[2], 3)]
                elif node.type == 'MIX' and node.data_type == 'RGBA':
                    # Check unlinked color sockets for non-gray tint
                    for inp in (node.inputs[6], node.inputs[7]):
                        if not inp.is_linked:
                            c = inp.default_value
                            if not (abs(c[0] - 0.5) < 0.02 and abs(c[1] - 0.5) < 0.02 and abs(c[2] - 0.5) < 0.02):
                                found_rgb = [round(c[0], 3), round(c[1], 3), round(c[2], 3)]
                elif node.type == 'BSDF_PRINCIPLED':
                    bc = node.inputs.get('Base Color')
                    if bc and not bc.is_linked:
                        c = bc.default_value
                        if not (abs(c[0] - 0.8) < 0.01 and abs(c[1] - 0.8) < 0.01 and abs(c[2] - 0.8) < 0.01):
                            found_rgb = [round(c[0], 3), round(c[1], 3), round(c[2], 3)]
                    em_str = node.inputs.get('Emission Strength')
                    if em_str and em_str.default_value > 0.15:
                        info["emissive"] = True
            if found_rgb and info["tint"] == [0.85, 0.85, 0.85]:
                info["tint"] = found_rgb

        low = name.lower()
        tex_joined = " ".join(info["textures"]).lower()
        if low.startswith("canopy_") or "foliage" in low:
            info["foliage"] = True
            info["category"] = "foliage"
        elif "water" in low or "ripple" in tex_joined:
            info["water"] = True
            info["category"] = "water"
        elif "lantern" in low or "window_warm" in low or "window_shoji" in low or "ffc35c" in low:
            info["emissive"] = True
            info["category"] = "emissive"
        elif "relief" in low or "cliff_face" in low:
            info["category"] = "hokage_relief"
        elif "cliff" in low or "mountain" in low or "cliff_base" in tex_joined:
            info["category"] = "cliff"
        elif "road" in low or "path_base" in tex_joined:
            info["category"] = "road"
        elif "roof" in low or "tile_base" in tex_joined:
            info["category"] = "roof"
        elif "wood" in low or "plank" in low or "bridge" in low or "planks_base" in tex_joined:
            info["category"] = "wood"
        elif "bark" in low or "bark_base" in tex_joined:
            info["category"] = "bark"
        elif "ground" in low or "land" in low or "meadow" in tex_joined or "grass" in low:
            info["category"] = "grass"
        elif "stone" in low or "foundation" in low or "stone_base" in tex_joined:
            info["category"] = "stone"
        elif "cloth" in low or "emblem" in low:
            info["category"] = "cloth"
        elif "metal" in low or "wire" in low or "bronze" in low:
            info["category"] = "metal"
        else:
            info["category"] = "plaster"

        manifest[name] = info
    return manifest


def get_or_create_mat(name, rgba):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name=name)
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = rgba
    return mat


def copy_and_bake_objects(objs, target_col, decimate_map=None, join_by_prefix=None):
    """Duplicate objects cleanly with applied world transforms, optional decimation, and optional consolidation."""
    copies = []
    depsgraph = bpy.context.evaluated_depsgraph_get()
    for src in objs:
        if src.type != 'MESH' or not src.data or len(src.data.polygons) == 0:
            continue
        eval_obj = src.evaluated_get(depsgraph)
        me = bpy.data.meshes.new_from_object(eval_obj)
        # Bake world matrix directly into vertices so joins & Unity export are 100% exact!
        me.transform(src.matrix_world)
        obj = bpy.data.objects.new(src.name, me)
        target_col.objects.link(obj)

        if decimate_map:
            ratio = decimate_map(src.name, len(me.polygons))
            if ratio is not None and ratio < 0.99:
                mod = obj.modifiers.new("Decimate", "DECIMATE")
                mod.decimate_type = 'COLLAPSE'
                mod.ratio = ratio
                bpy.context.view_layer.objects.active = obj
                obj.select_set(True)
                bpy.ops.object.modifier_apply(modifier="Decimate")
                obj.select_set(False)
        copies.append(obj)

    if join_by_prefix and len(copies) > 1:
        bpy.ops.object.select_all(action='DESELECT')
        for o in copies:
            o.select_set(True)
        bpy.context.view_layer.objects.active = copies[0]
        bpy.ops.object.join()
        merged = bpy.context.view_layer.objects.active
        merged.name = join_by_prefix
        merged.select_set(False)
        return [merged]
    return copies


def export_collection_fbx(objs, fbx_path):
    bpy.ops.object.select_all(action='DESELECT')
    total_polys = 0
    for o in objs:
        if o and o.name in bpy.data.objects:
            o.select_set(True)
            if o.type == 'MESH':
                total_polys += len(o.data.polygons)
    if objs:
        bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=True,
        object_types={'MESH'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='AUTO',
        axis_forward='-Z',
        axis_up='Y',
    )
    bpy.ops.object.select_all(action='DESELECT')
    size_mb = os.path.getsize(fbx_path) / (1024 * 1024)
    print(f"[VS_EXPORT] {os.path.basename(fbx_path):32s} -> {len(objs):3d} objs, {total_polys:7d} polys ({size_mb:.2f} MB)")


def build_ground_sampler(ground_objs):
    """Exact Blender raycast height sampler along Konoha roads & terrain."""
    depsgraph = bpy.context.evaluated_depsgraph_get()
    def sample_z(x, y, fallback=0.5):
        best_z = None
        orig = Vector((x, y, 40.0))
        direction = Vector((0.0, 0.0, -1.0))
        for obj in ground_objs:
            if obj.type != 'MESH':
                continue
            inv = obj.matrix_world.inverted()
            lo = inv @ orig
            ld = (inv.to_3x3() @ direction).normalized()
            ok, loc, nrm, idx = obj.ray_cast(lo, ld, distance=120.0)
            if ok:
                wz = (obj.matrix_world @ loc).z
                if best_z is None or wz > best_z:
                    best_z = wz
        return best_z if best_z is not None else fallback
    return sample_z


def build_hero_street_dressing(target_col, sample_z):
    """
    Hand-authored Blender Street Dressing along Konoha South Gate -> Main Avenue -> Ichiraku -> Plaza!
    Guarantees rich anime street density: stone curbs, storm grates, timber utility poles with sagging
    overhead cables & glowing amber paper lanterns, vendor stalls with cloth awnings, stacked wooden crates,
    sake barrels, Ichiraku Ramen outdoor counter/stools/steaming cauldron, potted evergreens, & stone waypoint!
    """
    mat_stone = get_or_create_mat("Mat_Stone_Coping", (0.64, 0.60, 0.54, 1.0))
    mat_dark_wood = get_or_create_mat("Mat_Wood_Dark", (0.28, 0.18, 0.12, 1.0))
    mat_mid_wood = get_or_create_mat("Mat_Wood_Plank", (0.56, 0.39, 0.24, 1.0))
    mat_red_cloth = get_or_create_mat("Mat_Cloth_Red", (0.76, 0.16, 0.14, 1.0))
    mat_navy_cloth = get_or_create_mat("Mat_Cloth_Navy", (0.14, 0.24, 0.44, 1.0))
    mat_cream_cloth = get_or_create_mat("Mat_Cloth_White", (0.92, 0.88, 0.80, 1.0))
    mat_lantern_warm = get_or_create_mat("Mat_Lantern_Cream", (1.0, 0.84, 0.48, 1.0))
    mat_lantern_red = get_or_create_mat("Mat_Lantern_Orange", (1.0, 0.42, 0.16, 1.0))
    mat_wire = get_or_create_mat("Mat_Wire_Dark", (0.12, 0.12, 0.14, 1.0))
    mat_metal = get_or_create_mat("Mat_Metal_Grey", (0.34, 0.36, 0.40, 1.0))
    mat_roof = get_or_create_mat("Mat_roof_green_2", (0.24, 0.44, 0.34, 1.0))
    mat_foliage = get_or_create_mat("Mat_Foliage_Olive", (0.26, 0.54, 0.22, 1.0))

    bm_by_mat = {}
    def get_bm(mat):
        if mat.name not in bm_by_mat:
            bm_by_mat[mat.name] = (mat, bmesh.new())
        return bm_by_mat[mat.name][1]

    def add_box(mat, center, size, rot_z=0.0):
        bm = get_bm(mat)
        ret = bmesh.ops.create_cube(bm, size=1.0)
        m = Matrix.Translation(center) @ Matrix.Rotation(rot_z, 4, 'Z') @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
        bmesh.ops.transform(bm, matrix=m, verts=ret["verts"])

    def add_cyl(mat, base_pos, r1, r2, height, segs=10, rot_euler=(0, 0, 0)):
        bm = get_bm(mat)
        ret = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r1, radius2=r2, depth=height)
        m = Matrix.Translation(Vector(base_pos) + Vector((0, 0, height * 0.5))) @ Matrix.Rotation(rot_euler[2], 4, 'Z') @ Matrix.Rotation(rot_euler[1], 4, 'Y') @ Matrix.Rotation(rot_euler[0], 4, 'X')
        bmesh.ops.transform(bm, matrix=m, verts=ret["verts"])

    def add_sphere(mat, center, sx, sy, sz, u_segs=10, v_segs=7):
        bm = get_bm(mat)
        ret = bmesh.ops.create_uvsphere(bm, u_segments=u_segs, v_segments=v_segs, radius=1.0)
        m = Matrix.Translation(center) @ Matrix.Diagonal((sx, sy, sz, 1.0))
        bmesh.ops.transform(bm, matrix=m, verts=ret["verts"])

    def add_catenary(mat, p0, p1, sag=0.45, radius=0.024, steps=10):
        bm = get_bm(mat)
        prev_ring = None
        for k in range(steps + 1):
            t = k / steps
            pt = p0.lerp(p1, t)
            pt.z -= math.sin(t * math.pi) * sag
            tang = (p1 - p0).normalized()
            side = tang.cross(Vector((0, 0, 1)))
            if side.length < 1e-4:
                side = Vector((1, 0, 0))
            side.normalize()
            up = side.cross(tang).normalized()
            ring = [bm.verts.new(pt + (side * math.cos(a) + up * math.sin(a)) * radius) for a in (0, 1.57, 3.14, 4.71)]
            if prev_ring is not None:
                for i in range(4):
                    i2 = (i + 1) % 4
                    bm.faces.new((prev_ring[i], prev_ring[i2], ring[i2], ring[i]))
            prev_ring = ring

    # 1. RAISED STONE CURBS & STORM DRAINAGE GRATES along South Approach & Main Avenue!
    for y_start, y_end, half_w in [(-148.0, -60.0, 4.25), (-35.0, 12.0, 5.25)]:
        y = y_start
        idx = 0
        while y < y_end:
            seg_len = min(4.0, y_end - y)
            ym = y + seg_len * 0.5
            for side in (-1, 1):
                cx = side * half_w
                gz = sample_z(cx, ym, 0.8)
                add_box(mat_stone, Vector((cx, ym, gz + 0.08)), (0.36, seg_len - 0.04, 0.24))
                # Storm drainage grate every 12m nestled inside curb!
                if idx % 3 == 1:
                    gx = side * (half_w - 0.42)
                    add_box(mat_metal, Vector((gx, ym, gz + 0.02)), (0.42, 0.65, 0.05))
            y += seg_len
            idx += 1

    # 2. TIMBER UTILITY POLES, SAGGING CABLES, HANGING LANTERNS & POTTED SHRUBS lining the entire route!
    pole_ys_south = [-144, -130, -116, -102, -88, -74, -62]
    pole_ys_north = [-32, -20, -8, 4, 13]
    for pole_list, half_x in [(pole_ys_south, 4.95), (pole_ys_north, 5.95)]:
        for side in (-1, 1):
            prev_top = None
            for py in pole_list:
                px = side * half_x
                gz = sample_z(px, py, 0.8)
                pole_h = 6.2
                # Tapered cedar pole + stone footing collar
                add_cyl(mat_stone, (px, py, gz - 0.15), 0.26, 0.22, 0.55, segs=8)
                add_cyl(mat_dark_wood, (px, py, gz + 0.35), 0.15, 0.11, pole_h, segs=8)
                # Traditional wooden cross-arm + insulator pins
                arm_z = gz + pole_h - 0.35
                add_box(mat_dark_wood, Vector((px, py, arm_z)), (1.15, 0.12, 0.14))
                add_box(mat_metal, Vector((px - 0.44, py, arm_z + 0.12)), (0.08, 0.08, 0.14))
                add_box(mat_metal, Vector((px + 0.44, py, arm_z + 0.12)), (0.08, 0.08, 0.14))

                # Cantilevered wooden lantern bracket facing the street + warm glowing chochin lantern!
                in_dir = -side
                lan_x = px + in_dir * 0.72
                lan_z = gz + 3.85
                add_box(mat_dark_wood, Vector((px + in_dir * 0.40, py, lan_z + 0.45)), (0.95, 0.09, 0.09))
                add_box(mat_dark_wood, Vector((lan_x, py, lan_z + 0.34)), (0.34, 0.34, 0.06))  # Lantern mini-roof
                add_sphere(mat_lantern_warm, Vector((lan_x, py, lan_z)), 0.20, 0.20, 0.28, u_segs=10, v_segs=7)
                add_cyl(mat_dark_wood, (lan_x, py, lan_z - 0.32), 0.10, 0.10, 0.06, segs=8)

                # Sagging dual overhead cables linking consecutive poles along the street!
                top_pt = Vector((px, py, arm_z + 0.14))
                if prev_top is not None:
                    add_catenary(mat_wire, prev_top + Vector((-0.38, 0, 0)), top_pt + Vector((-0.38, 0, 0)), sag=0.58)
                    add_catenary(mat_wire, prev_top + Vector(( 0.38, 0, 0)), top_pt + Vector(( 0.38, 0, 0)), sag=0.66)
                prev_top = top_pt

                # Potted ornamental Konoha bush at base of alternating poles
                pot_y = py + 1.4
                pgz = sample_z(px, pot_y, gz)
                add_cyl(mat_mid_wood, (px, pot_y, pgz - 0.05), 0.34, 0.42, 0.56, segs=8)
                add_sphere(mat_foliage, Vector((px, pot_y, pgz + 0.78)), 0.52, 0.48, 0.46, u_segs=9, v_segs=6)
                add_sphere(mat_foliage, Vector((px + 0.18, pot_y + 0.12, pgz + 1.05)), 0.32, 0.30, 0.28, u_segs=8, v_segs=5)

        # Festive Konoha overhead banner cables crossing the avenue at key landmarks!
        for py in pole_list[::2]:
            gzL = sample_z(-half_x, py, 0.8)
            gzR = sample_z( half_x, py, 0.8)
            pL = Vector((-half_x, py, gzL + 5.15))
            pR = Vector(( half_x, py, gzR + 5.15))
            add_catenary(mat_wire, pL, pR, sag=0.45, radius=0.020)
            # 3 glowing festival paper lanterns suspended across the street!
            for u in (0.28, 0.50, 0.72):
                lp = pL.lerp(pR, u)
                lp.z -= math.sin(u * math.pi) * 0.45 + 0.28
                add_sphere(mat_lantern_red if u == 0.50 else mat_lantern_warm, lp, 0.19, 0.19, 0.25, u_segs=9, v_segs=6)

    # 3. MARKET VENDOR STALLS, CRATES, BARRELS & SIGNBOARDS along South Approach (transforms empty lawn!)
    stall_specs = [
        (-7.4, -138.0,  math.pi * 0.5, mat_red_cloth),
        ( 7.4, -124.0, -math.pi * 0.5, mat_navy_cloth),
        (-7.4, -108.0,  math.pi * 0.5, mat_cream_cloth),
        ( 7.4,  -94.0, -math.pi * 0.5, mat_red_cloth),
        (-7.4,  -80.0,  math.pi * 0.5, mat_navy_cloth),
        ( 7.4,  -68.0, -math.pi * 0.5, mat_cream_cloth),
        (-8.6,  -25.0,  math.pi * 0.5, mat_navy_cloth),
        (-8.6,  -12.0,  math.pi * 0.5, mat_red_cloth),
        ( 8.6,  -14.0, -math.pi * 0.5, mat_cream_cloth),
    ]
    for sx, sy, rot_z, cloth_mat in stall_specs:
        gz = sample_z(sx, sy, 0.8)
        # Wooden stall counter + 4 corner posts + pitched awning roof + front noren cloth!
        add_box(mat_mid_wood, Vector((sx, sy, gz + 0.50)), (2.4, 3.6, 1.00), rot_z=0)
        for dx in (-1.05, 1.05):
            for dy in (-1.65, 1.65):
                add_box(mat_dark_wood, Vector((sx + dx, sy + dy, gz + 1.55)), (0.14, 0.14, 3.10))
        add_box(mat_roof, Vector((sx, sy, gz + 3.18)), (2.95, 4.15, 0.20))
        # Hanging cloth awning facing street
        face_x = sx + (-1.35 if sx > 0 else 1.35)
        add_box(cloth_mat, Vector((face_x, sy, gz + 2.65)), (0.08, 3.50, 0.65))
        # Glowing lantern under stall roof
        add_sphere(mat_lantern_warm, Vector((face_x, sy - 1.2, gz + 2.35)), 0.18, 0.18, 0.24)
        add_sphere(mat_lantern_red,  Vector((face_x, sy + 1.2, gz + 2.35)), 0.18, 0.18, 0.24)
        # Stacked supply crates & sake barrels beside stall
        for ox, oy, sz in [(0.0, 2.35, 0.72), (0.35, 2.85, 0.55)]:
            bgz = sample_z(sx + ox, sy + oy, gz)
            add_box(mat_mid_wood, Vector((sx + ox, sy + oy, bgz + sz * 0.5)), (sz, sz, sz), rot_z=0.25)
        bgz2 = sample_z(sx, sy - 2.35, gz)
        add_cyl(mat_dark_wood, (sx - 0.2, sy - 2.35, bgz2), 0.34, 0.30, 0.82, segs=10)
        add_cyl(mat_mid_wood,  (sx + 0.4, sy - 2.45, bgz2), 0.32, 0.28, 0.78, segs=10)

    # 4. HERO ICHIRAKU RAMEN OUTDOOR DRESSING (X=7.0..15.5, Y=-35.0..-33.0 facing south waterfront!)
    ir_y = -34.8
    ir_gz = sample_z(11.0, ir_y, 0.4)
    # Outdoor cedar ramen counter & 5 wooden round stools!
    add_box(mat_mid_wood, Vector((11.0, ir_y + 0.85, ir_gz + 0.48)), (6.6, 0.78, 0.96))
    add_box(mat_dark_wood, Vector((11.0, ir_y + 0.85, ir_gz + 0.98)), (6.8, 0.92, 0.10))
    for k in range(5):
        st_x = 8.4 + k * 1.30
        st_gz = sample_z(st_x, ir_y, ir_gz)
        add_cyl(mat_dark_wood, (st_x, ir_y - 0.10, st_gz), 0.22, 0.20, 0.56, segs=10)
        add_cyl(mat_mid_wood,  (st_x, ir_y - 0.10, st_gz + 0.56), 0.25, 0.25, 0.08, segs=12)
    # Steaming ramen cauldron + warm red hanging lanterns flanking Ichiraku!
    add_cyl(mat_metal, (10.8, ir_y + 0.85, ir_gz + 1.03), 0.34, 0.38, 0.40, segs=12)
    for lx in (7.4, 9.6, 12.4, 14.6):
        add_sphere(mat_lantern_red, Vector((lx, ir_y + 0.35, ir_gz + 2.65)), 0.24, 0.24, 0.34)
    # Stacked sake casks & bamboo screen beside Ichiraku
    add_cyl(mat_cream_cloth, (16.4, ir_y + 0.2, ir_gz), 0.36, 0.36, 0.74, segs=10)
    add_cyl(mat_cream_cloth, (16.4, ir_y + 0.2, ir_gz + 0.74), 0.34, 0.34, 0.70, segs=10)

    # 5. TASTEFUL CARVED STONE SHINOBI FAST-TRAVEL LANTERN (Planted neatly on Plaza Edge, NOT blocking road!)
    wp_x, wp_y = -9.6, 6.5
    wp_gz = sample_z(wp_x, wp_y, 1.1)
    add_cyl(mat_stone, (wp_x, wp_y, wp_gz - 0.10), 0.75, 0.65, 0.35, segs=6)
    add_cyl(mat_stone, (wp_x, wp_y, wp_gz + 0.25), 0.34, 0.26, 1.45, segs=6)
    add_sphere(mat_lantern_warm, Vector((wp_x, wp_y, wp_gz + 1.98)), 0.32, 0.32, 0.34, u_segs=8, v_segs=6)
    add_cyl(mat_stone, (wp_x, wp_y, wp_gz + 2.26), 0.72, 0.10, 0.42, segs=6)

    # 6. DIRECTIONAL WOODEN SIGNPOST AT SOUTH GATE PLAZA ("Làng Lá • Ichiraku • Dinh Hokage")
    sg_x, sg_y = 4.65, -145.5
    sg_gz = sample_z(sg_x, sg_y, 1.2)
    add_cyl(mat_dark_wood, (sg_x, sg_y, sg_gz - 0.1), 0.11, 0.10, 2.55, segs=8)
    add_box(mat_mid_wood, Vector((sg_x - 0.45, sg_y, sg_gz + 2.15)), (1.15, 0.10, 0.34))
    add_box(mat_mid_wood, Vector((sg_x + 0.35, sg_y, sg_gz + 1.72)), (0.95, 0.10, 0.30), rot_z=0.35)

    # Convert every material BMesh into a single joined mesh object inside target_col
    prop_objs = []
    for mname, (mat, bm) in bm_by_mat.items():
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        me = bpy.data.meshes.new(f"HeroProp_{mname}")
        bm.to_mesh(me)
        bm.free()
        obj = bpy.data.objects.new(f"HeroProp_{mname}", me)
        obj.data.materials.append(mat)
        target_col.objects.link(obj)
        prop_objs.append(obj)

    if len(prop_objs) > 1:
        bpy.ops.object.select_all(action='DESELECT')
        for o in prop_objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = prop_objs[0]
        bpy.ops.object.join()
        merged = bpy.context.view_layer.objects.active
        merged.name = "VS_Konoha_HeroStreetProps"
        merged.select_set(False)
        return [merged]
    return prop_objs


def main():
    print(f"[VS_KONOHA] Opening {BLEND_PATH} ...")
    bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)

    # 1. Extract complete material manifest BEFORE exporting
    manifest = extract_material_manifest()
    manifest_path = os.path.join(OUT_DIR, "konoha_materials.json")
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
    print(f"[VS_KONOHA] Saved material manifest ({len(manifest)} materials) -> {manifest_path}")

    # Create temporary staging collection
    vs_col = bpy.data.collections.new("_VS_ExportStage")
    bpy.context.scene.collection.children.link(vs_col)

    def col_meshes(col_name):
        c = bpy.data.collections.get(col_name)
        if not c:
            return []
        return [o for o in c.all_objects if o.type == 'MESH']

    def in_box(obj, x0, x1, y0, y1):
        bx0, bx1, by0, by1, _, _ = world_bbox(obj)
        return bx1 >= x0 and bx0 <= x1 and by1 >= y0 and by0 <= y1

    # --- GROUP 1: TERRAIN & COBBLESTONE ROADS ---
    terrain_src = []
    for o in col_meshes("01_Terrain"):
        terrain_src.append(o)
    for o in col_meshes("05_River_Bridge"):
        if "Embankment" in o.name:
            terrain_src.append(o)
    for o in col_meshes("11_Konoha_Cross"):
        terrain_src.append(o)
    # Include Bank stone and footings (decimated cleanly so canal banks have rich sculpted stones!)
    for o in col_meshes("35_Surface_Detail"):
        if "Bank stone" in o.name:
            terrain_src.append(o)

    sample_z = build_ground_sampler([o for o in col_meshes("01_Terrain")] + [o for o in col_meshes("05_River_Bridge") if "Bridge" in o.name])

    terrain_objs = copy_and_bake_objects(
        terrain_src, vs_col,
        decimate_map=lambda n, p: 0.30 if ("Bank stone" in n and p > 12000) else None,
        join_by_prefix="VS_Konoha_TerrainRoads"
    )
    export_collection_fbx(terrain_objs, os.path.join(OUT_DIR, "VS_Konoha_TerrainRoads.fbx"))

    # --- GROUP 2: ARCHITECTURE (SouthGate + Houses + Ichiraku + Hokage Mansion + Bridges + Street Reveals) ---
    arch_src = []
    arch_seen = set()
    def add_arch(o):
        if o.name not in arch_seen:
            arch_seen.add(o.name)
            arch_src.append(o)

    for o in col_meshes("27_SouthGate"):
        add_arch(o)
    for o in col_meshes("04_Hokage_Building"):
        add_arch(o)
    for o in col_meshes("05_River_Bridge"):
        if o.name != "River_Water" and "Embankment" not in o.name:
            add_arch(o)
    # Include Konoha houses framing the Vertical Slice corridor (wide enough for panorama shots!)
    for o in col_meshes("03_Houses"):
        if in_box(o, -108, 108, -168, 56) or "Ichiraku" in o.name:
            add_arch(o)
    # Include hero architectural reveals (wood trim, window frames, hanging lanterns) along central avenue!
    for o in col_meshes("35_Surface_Detail"):
        if "Bank stone" in o.name or "Schist" in o.name:
            continue
        if in_box(o, -38, 38, -158, 42) or "Ichiraku" in o.name or "Bridge" in o.name or "Hokage" in o.name:
            add_arch(o)

    # Split architecture cleanly into South (Gate->Bridge) and North (Bridge->Hokage) for Unity frustum culling!
    south_arch_src = [o for o in arch_src if bbox_center(o).y < -42.0]
    north_arch_src = [o for o in arch_src if bbox_center(o).y >= -42.0]
    def dec_arch(n, p):
        if n.startswith("Reveal_") and p > 600:
            return 480.0 / p
        if p > 4500 and "Hokage" not in n and "Ichiraku" not in n and "Bridge" not in n and "SouthGate" not in n:
            return 2800.0 / p
        return None
    south_objs = copy_and_bake_objects(south_arch_src, vs_col, decimate_map=dec_arch, join_by_prefix="VS_Konoha_ArchSouth")
    north_objs = copy_and_bake_objects(north_arch_src, vs_col, decimate_map=dec_arch, join_by_prefix="VS_Konoha_ArchNorth")
    export_collection_fbx(south_objs + north_objs, os.path.join(OUT_DIR, "VS_Konoha_Architecture.fbx"))

    # --- GROUP 3: SCULPTED 7-HOKAGE MONUMENT CLIFF (FACES I-VII RAZOR CLEAR!) ---
    cliff_src = []
    for o in col_meshes("02_Cliff_Hokage"):
        cliff_src.append(o)
    for o in col_meshes("38_Regional_Surfaces"):
        if "Northern_Schist_Cap" in o.name:
            cliff_src.append(o)
    for o in col_meshes("35_Surface_Detail"):
        if "Schist" in o.name:
            cliff_src.append(o)
    for o in col_meshes("39_Cliff_Relief"):
        # Skip tiny foliage here (exported in Group 4 with foliage alpha cards!)
        if "shrub" in o.name.lower() or "grass" in o.name.lower():
            continue
        cliff_src.append(o)

    def dec_cliff(name, polys):
        if "carved gallery" in name.lower():
            # Preserve ~50K polys across the 7 sculpted Hokage faces so every nose/brow/hairline reads razor-clear!
            return min(1.0, 50000.0 / max(1, polys))
        if "inscription" in name.lower() and polys > 900:
            return 800.0 / polys
        if "western stairs" in name.lower() and polys > 2600:
            return 2400.0 / polys
        if polys > 10000:
            return 8500.0 / polys
        return None

    cliff_objs = copy_and_bake_objects(cliff_src, vs_col, decimate_map=dec_cliff, join_by_prefix="VS_Konoha_HokageCliff")
    export_collection_fbx(cliff_objs, os.path.join(OUT_DIR, "VS_Konoha_HokageCliff.fbx"))

    # --- GROUP 4: MULTI-LAYERED ALPHA-CARD FOLIAGE (Hero Trees + Roadside Shrubs + Cliff Cleft Flora) ---
    fol_src = []
    fol_seen = set()
    def add_fol(o):
        if o.name not in fol_seen:
            fol_seen.add(o.name)
            fol_src.append(o)

    # Keep lush framing trees along the central route, riverbanks, South Gate, and Hokage Plaza (budgeted for Intel UHD!)
    route_trees = [o for o in col_meshes("06_Trees") if in_box(o, -82, 82, -164, 65) and len(o.data.polygons) <= 1400]
    route_trees.sort(key=lambda o: abs(bbox_center(o).x) + (0 if -155 <= bbox_center(o).y <= 45 else 25))
    for o in route_trees[:145]:
        add_fol(o)
    # Add sculpted rim pines along the cliff crest behind the 7 Hokage faces!
    crest_trees = [o for o in col_meshes("28_Vegetation") if in_box(o, -95, 95, 75, 128)]
    for o in crest_trees[:42]:
        add_fol(o)
    # Add Hokage cliff cleft shrubs & grass ledges!
    for o in col_meshes("39_Cliff_Relief"):
        if "shrub" in o.name.lower() or "grass" in o.name.lower():
            add_fol(o)
    # Add lush roadside groundcover shrubs/grass clusters flanking the South Approach & Main Avenue!
    road_gc = [o for o in col_meshes("36_Konoha_Groundcover") if in_box(o, -32, 32, -160, 40) and len(o.data.polygons) <= 320]
    road_gc.sort(key=lambda o: abs(bbox_center(o).x))
    for o in road_gc[:120]:
        add_fol(o)

    fol_objs = copy_and_bake_objects(fol_src, vs_col, join_by_prefix="VS_Konoha_Foliage")
    export_collection_fbx(fol_objs, os.path.join(OUT_DIR, "VS_Konoha_Foliage.fbx"))

    # --- GROUP 5: RIVER WATER ---
    water_src = [o for o in col_meshes("05_River_Bridge") if o.name == "River_Water"]
    water_objs = copy_and_bake_objects(water_src, vs_col, join_by_prefix="VS_Konoha_RiverWater")
    export_collection_fbx(water_objs, os.path.join(OUT_DIR, "VS_Konoha_Water.fbx"))

    # --- GROUP 6: CUSTOM HERO STREET DRESSING (Curbs, Poles, Cables, Lanterns, Stalls, Ichiraku Counter) ---
    prop_objs = build_hero_street_dressing(vs_col, sample_z)
    export_collection_fbx(prop_objs, os.path.join(OUT_DIR, "VS_Konoha_HeroProps.fbx"))

    print("=== KONOHA VERTICAL SLICE EXPORT COMPLETE ===")


if __name__ == "__main__":
    main()
