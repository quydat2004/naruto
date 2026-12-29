"""
Export High-Definition Textured GLB Showcase Assets from Konoha Blender Source
==============================================================================
Exports 3 ultra-clean, UV-mapped, PBR-textured GLB showcase dioramas directly into
`Tools/ThreeLookDev/assets/` so the Three.js WebGL2 HD LookDev Studio renders the
EXACT same upgraded Blender architecture, props & 1024px anime PBR textures as Unity:
  1. `Konoha_Ichiraku_HD.glb`       (Ichiraku Ramen Shop + Upgraded Counter/Stools/Bowls/Lanterns + River Bridge Slice)
  2. `Konoha_StreetShowcase_HD.glb` (Sunlit Cobblestone Main Street + Timber Poles + Ribbed Lanterns + Market Stalls + Planters)
  3. `Konoha_HokageMonument_HD.glb` (Hokage Mansion + Clean 7-Hokage Sculpted Cliff I-VII, ZERO floating shards!)
"""

import json
import math
import os
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

ROOT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
BLEND_PATH = os.path.join(ROOT_DIR, "Assets", "Map", "Authoring~", "build", "konoha-relief.blend")
VS_KONOHA_DIR = os.path.join(ROOT_DIR, "Assets", "Game", "VerticalSlice", "Konoha")
TEX_DIR = os.path.join(ROOT_DIR, "Tools", "ThreeLookDev", "assets", "textures")
OUT_DIR = os.path.join(ROOT_DIR, "Tools", "ThreeLookDev", "assets")
os.makedirs(OUT_DIR, exist_ok=True)


def world_bbox(obj):
    pts = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    xs = [p.x for p in pts]; ys = [p.y for p in pts]; zs = [p.z for p in pts]
    return min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)


def col_meshes(col_name):
    c = bpy.data.collections.get(col_name)
    return [o for o in c.all_objects if o.type == 'MESH'] if c else []


def in_box(obj, x0, x1, y0, y1):
    bx0, bx1, by0, by1, _, _ = world_bbox(obj)
    return bx1 >= x0 and bx0 <= x1 and by1 >= y0 and by0 <= y1


# Map Konoha semantic categories to our upgraded 1024px hand-painted anime PBR textures!
CATEGORY_TEX = {
    "road":           ("VS_Cobblestone",     0.28, 0.72, 0.0, 0.85),
    "roof":           ("VS_RoofTile",        0.34, 0.45, 0.08, 0.90),
    "hokage_relief":  ("VS_HokageSandstone", 0.08, 0.78, 0.0, 0.42),
    "cliff":          ("VS_CliffRockMoss",   0.07, 0.82, 0.0, 0.95),
    "wood":           ("VS_CedarWood",       0.42, 0.62, 0.0, 0.78),
    "bark":           ("VS_TreeBark",        0.48, 0.84, 0.0, 0.88),
    "stone":          ("VS_StoneMasonry",    0.28, 0.68, 0.0, 0.90),
    "grass":          ("VS_MeadowGrass",     0.20, 0.88, 0.0, 0.55),
    "cloth":          ("VS_LinenNoren",      0.50, 0.82, 0.0, 0.35),
    "metal":          ("VS_StoneMasonry",    0.45, 0.32, 0.85, 0.40),
    "emissive":       ("VS_LinenNoren",      0.50, 0.50, 0.0, 0.20),
    "foliage":        ("VS_MeadowGrass",     0.55, 0.82, 0.0, 0.50),
    "plaster":        ("VS_PlasterWall",     0.26, 0.78, 0.0, 0.45),
}

EXACT_TINTS = {
    "mat_road_stone":   (0.95, 0.90, 0.82),
    "mat_ground_grass": (0.88, 0.96, 0.82),
    "mat_hokage_red":   (0.86, 0.22, 0.17),
    "mat_hokage_roof":  (0.76, 0.82, 0.86),
    "mat_emblem_red":   (0.88, 0.16, 0.14),
    "mat_emblem_rim":   (0.98, 0.94, 0.82),
    "mat_emblem_kanji": (0.98, 0.94, 0.84),
    "mat_bridge_red":   (0.84, 0.22, 0.16),
    "mat_wood_dark":    (0.42, 0.28, 0.19),
    "mat_wood_mid":     (0.72, 0.54, 0.36),
    "mat_wood_plank":   (0.88, 0.76, 0.60),
    "mat_wall_cream":   (0.98, 0.95, 0.89),
    "mat_wall_warm":    (0.95, 0.86, 0.72),
    "mat_wall_tan":     (0.88, 0.76, 0.62),
    "mat_wall_red":     (0.82, 0.28, 0.22),
    "mat_cloth_white":  (0.99, 0.98, 0.95),
    "mat_cloth_red":    (0.88, 0.16, 0.14),
    "mat_cloth_navy":   (0.18, 0.28, 0.52),
    "mat_stone_coping": (0.92, 0.90, 0.86),
    "mat_stone_wall":   (0.88, 0.86, 0.82),
    "mat_foundation":   (0.82, 0.80, 0.76),
    "mat_roof_green_1": (0.58, 0.82, 0.68),
    "mat_roof_green_2": (0.48, 0.74, 0.60),
    "mat_roof_blue_1":  (0.56, 0.74, 0.88),
    "mat_roof_red_1":   (0.90, 0.46, 0.36),
    "mat_lantern_cream":(1.00, 0.90, 0.58),
    "mat_lantern_orange":(1.00, 0.44, 0.16),
    "mat_window_warm":  (1.00, 0.88, 0.55),
    "mat_window_dark":  (0.20, 0.26, 0.36),
    "mat_wire_dark":    (0.14, 0.15, 0.18),
    "mat_metal_grey":   (0.58, 0.62, 0.68),
    "mat_foliage_olive":(0.52, 0.82, 0.42),
}


def load_image_cached(path, is_data=False):
    key = os.path.basename(path)
    img = bpy.data.images.get(key)
    if img is None and os.path.exists(path):
        img = bpy.data.images.load(path)
        if is_data:
            img.colorspace_settings.name = "Non-Color"
    return img


def build_pbr_material_cache(manifest):
    cache = {}
    for mname, info in manifest.items():
        cat = info.get("category", "plaster")
        low = mname.lower()
        tex_prefix, tile_scale, rough, metal, nrm_str = CATEGORY_TEX.get(cat, CATEGORY_TEX["plaster"])
        tint = EXACT_TINTS.get(low)
        if tint is None:
            t = info.get("tint", [0.85, 0.85, 0.85])
            tint = (min(1.0, t[0] * 1.15 + 0.05), min(1.0, t[1] * 1.15 + 0.05), min(1.0, t[2] * 1.15 + 0.05))
        if cat == "hokage_relief":
            tint = (1.0, 0.94, 0.82)
        elif cat == "cliff":
            tint = (0.96, 0.92, 0.86)

        mat = bpy.data.materials.new(name=f"PBR_{mname}")
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.inputs["Roughness"].default_value = rough
        bsdf.inputs["Metallic"].default_value = metal
        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

        albedo_img = load_image_cached(os.path.join(TEX_DIR, f"{tex_prefix}_Albedo.png"), is_data=False)
        normal_img = load_image_cached(os.path.join(TEX_DIR, f"{tex_prefix}_Normal.png"), is_data=True)

        if albedo_img:
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = albedo_img
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = 'RGBA'
            mix.blend_type = 'MULTIPLY'
            mix.inputs[0].default_value = 1.0
            mix.inputs[7].default_value = (tint[0], tint[1], tint[2], 1.0)
            nt.links.new(tex.outputs["Color"], mix.inputs[6])
            nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
        else:
            bsdf.inputs["Base Color"].default_value = (tint[0], tint[1], tint[2], 1.0)

        if normal_img:
            ntex = nt.nodes.new("ShaderNodeTexImage")
            ntex.image = normal_img
            nmap = nt.nodes.new("ShaderNodeNormalMap")
            nmap.inputs["Strength"].default_value = nrm_str
            nt.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
            nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

        if (info.get("emissive") or cat == "emissive") and cat != "foliage" and "noren" not in low:
            em_col = (1.0, 0.44, 0.14, 1.0) if "orange" in low else (1.0, 0.84, 0.46, 1.0)
            bsdf.inputs["Emission Color"].default_value = em_col
            bsdf.inputs["Emission Strength"].default_value = 1.45 if "lantern" in low else 0.42

        cache[mname] = (mat, tile_scale)
    return cache


def apply_box_project_uv(mesh, scale=0.28):
    """Clean world-space triplanar-equivalent box projection UVs so Three.js PBR/Normal maps look razor crisp!"""
    uv_layer = mesh.uv_layers.active or mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        n = poly.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for li in poly.loop_indices:
            co = mesh.vertices[mesh.loops[li].vertex_index].co
            if az >= ax and az >= ay:
                uv_layer.data[li].uv = (co.x * scale, co.y * scale)
            elif ax >= ay:
                uv_layer.data[li].uv = (co.y * scale, co.z * scale)
            else:
                uv_layer.data[li].uv = (co.x * scale, co.z * scale)


def prepare_and_export_glb(src_objs, out_name, center_offset, pbr_cache, clip_box=None, decimate_fn=None):
    stage = bpy.data.collections.new(f"_GLB_{out_name}")
    bpy.context.scene.collection.children.link(stage)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    created = []

    for src in src_objs:
        if src.type != 'MESH' or not src.data or len(src.data.polygons) == 0:
            continue
        me = bpy.data.meshes.new_from_object(src.evaluated_get(depsgraph))
        me.transform(src.matrix_world)

        if clip_box is not None:
            x0, x1, y0, y1, z0, z1 = clip_box
            bm = bmesh.new()
            bm.from_mesh(me)
            to_del = [f for f in bm.faces if not (x0 <= f.calc_center_median().x <= x1 and
                                                   y0 <= f.calc_center_median().y <= y1 and
                                                   z0 <= f.calc_center_median().z <= z1)]
            if to_del:
                bmesh.ops.delete(bm, geom=to_del, context='FACES')
                loose = [v for v in bm.verts if not v.link_faces]
                if loose:
                    bmesh.ops.delete(bm, geom=loose, context='VERTS')
            if len(bm.faces) == 0:
                bm.free()
                bpy.data.meshes.remove(me)
                continue
            bm.to_mesh(me)
            bm.free()

        me.transform(Matrix.Translation(-Vector(center_offset)))

        obj = bpy.data.objects.new(src.name, me)
        stage.objects.link(obj)

        if decimate_fn:
            ratio = decimate_fn(src.name, len(me.polygons))
            if ratio is not None and ratio < 0.99:
                mod = obj.modifiers.new("Dec", "DECIMATE")
                mod.ratio = ratio
                bpy.context.view_layer.objects.active = obj
                obj.select_set(True)
                bpy.ops.object.modifier_apply(modifier="Dec")
                obj.select_set(False)

        # Remap materials to upgraded PBR materials & apply clean world-scale UVs!
        avg_scale = 0.28
        for i, m in enumerate(obj.data.materials):
            if m is None:
                continue
            base_name = m.name.split(".")[0]
            hit = pbr_cache.get(m.name) or pbr_cache.get(base_name)
            if hit:
                obj.data.materials[i] = hit[0]
                avg_scale = hit[1]
        apply_box_project_uv(obj.data, scale=avg_scale)
        created.append(obj)

    if not created:
        print(f"[GLB_WARN] No meshes for {out_name}")
        return

    bpy.ops.object.select_all(action='DESELECT')
    for o in created:
        o.select_set(True)
    bpy.context.view_layer.objects.active = created[0]

    out_path = os.path.join(OUT_DIR, out_name)
    bpy.ops.export_scene.gltf(
        filepath=out_path,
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
    print(f"[THREE_GLB] Exported {out_name} ({len(created)} meshes, {os.path.getsize(out_path)/1048576:.2f} MB)")

    for o in created:
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.collections.remove(stage)


def main():
    bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)
    manifest = json.load(open(os.path.join(VS_KONOHA_DIR, "konoha_materials.json"), "r", encoding="utf-8"))
    pbr_cache = build_pbr_material_cache(manifest)

    # Also import our newly upgraded Hero Street Props FBX so Ichiraku & Street Showcase include the upgraded
    # 4-legged stools, ramen bowls, broth cauldron, ribbed chochin lanterns & framed cedar planters!
    hero_props_fbx = os.path.join(VS_KONOHA_DIR, "VS_Konoha_HeroProps.fbx")
    imported_props = []
    if os.path.exists(hero_props_fbx):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=hero_props_fbx)
        imported_props = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
        # Revert FBX axis_forward='-Z', axis_up='Y' back to Blender world coordinates if needed
        # (Actually Blender FBX import auto-restores Blender Z-up coordinates cleanly!)
        print(f"[THREE_GLB] Imported {len(imported_props)} HeroProps meshes into staging.")

    if "--playable-only" not in sys.argv:
        # 1. ICHIRAKU RAMEN HD DIORAMA (Centered around Ichiraku X=11, Y=-34, Z=0.4)
        ichiraku_src = [o for o in col_meshes("03_Houses") + col_meshes("35_Surface_Detail") + col_meshes("01_Terrain") + col_meshes("05_River_Bridge")
                        if in_box(o, -4, 24, -46, -22) or "Ichiraku" in o.name]
        ichiraku_src += imported_props
        prepare_and_export_glb(
            ichiraku_src,
            "Konoha_Ichiraku_HD.glb",
            center_offset=(11.0, -34.0, 0.4),
            pbr_cache=pbr_cache,
            clip_box=(-2.0, 23.0, -45.0, -23.0, -4.0, 18.0),
        )

        # 2. HOKAGE MANSION + 7-HOKAGE SCULPTED MONUMENT CLIFF HD (Centered at Plaza X=0, Y=42, Z=1.5)
        hokage_src = col_meshes("04_Hokage_Building") + [o for o in col_meshes("02_Cliff_Hokage") if in_box(o, -110, 96, 38, 155)]
        hokage_src += [o for o in col_meshes("39_Cliff_Relief") if "shrub" not in o.name.lower() and "grass" not in o.name.lower()]
        hokage_src += [o for o in col_meshes("01_Terrain") if in_box(o, -60, 60, -10, 60)]
        prepare_and_export_glb(
            hokage_src,
            "Konoha_HokageMonument_HD.glb",
            center_offset=(0.0, 42.0, 1.5),
            pbr_cache=pbr_cache,
            clip_box=(-95.0, 95.0, -8.0, 155.0, -4.0, 95.0),
            decimate_fn=lambda n, p: min(1.0, 48000.0 / max(1, p)) if "carved gallery" in n.lower() else (0.55 if p > 8000 else None),
        )

        # 3. KONOHA MAIN STREET + LANTERNS + STALLS SHOWCASE (Centered at X=0, Y=-18, Z=0.8)
        street_src = [o for o in col_meshes("03_Houses") + col_meshes("04_Hokage_Building") + col_meshes("01_Terrain") + col_meshes("35_Surface_Detail")
                      if in_box(o, -28, 28, -42, 24)]
        street_src += imported_props
        prepare_and_export_glb(
            street_src,
            "Konoha_StreetShowcase_HD.glb",
            center_offset=(0.0, -16.0, 0.8),
            pbr_cache=pbr_cache,
            clip_box=(-24.0, 24.0, -40.0, 22.0, -4.0, 28.0),
        )

    # 4. UNIFIED PLAYABLE KONOHA EXPLORATION WORLD GLB + EXACT BVH WALKABLE HEIGHTMAP JSON!
    export_playable_konoha_world(pbr_cache, imported_props)

    print("=== ALL THREE.JS HD GLB SHOWCASE + PLAYABLE WORLD EXPORTED ===")


def build_bvh_from_objects(objs, depsgraph):
    bm = bmesh.new()
    for src in objs:
        if src.type != 'MESH' or not src.data or len(src.data.polygons) == 0:
            continue
        me = bpy.data.meshes.new_from_object(src.evaluated_get(depsgraph))
        me.transform(src.matrix_world)
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bvh = BVHTree.FromBMesh(bm)
    bm.free()
    return bvh


def export_playable_konoha_world(pbr_cache, imported_props):
    """
    Exports ONE seamless, draw-call-optimized walkable Konoha World GLB (South Gate -> Main Avenue ->
    Fruit Market -> Vermilion Canal Bridge -> Ichiraku Ramen -> Hokage Mansion Plaza -> 7-Hokage Cliff!)
    PLUS `konoha_world_nav.json` with exact BVH ground heights, building blockers, river water height,
    tree positions & landmark coordinates in Three.js (+Y up, -Z north) space!
    """
    depsgraph = bpy.context.evaluated_depsgraph_get()

    terrain_src = col_meshes("01_Terrain") + col_meshes("11_Konoha_Cross")
    embank_src = [o for o in col_meshes("05_River_Bridge") if "Embankment" in o.name]
    bridge_src = [o for o in col_meshes("05_River_Bridge") if "Bridge" in o.name]
    water_src  = [o for o in col_meshes("05_River_Bridge") if o.name == "River_Water"]
    gate_src   = col_meshes("27_SouthGate")
    hokage_bldg = col_meshes("04_Hokage_Building")
    houses_src = [o for o in col_meshes("03_Houses") if in_box(o, -64, 64, -158, 56) or "Ichiraku" in o.name]
    detail_src = [o for o in col_meshes("35_Surface_Detail")
                  if "Schist" not in o.name and (in_box(o, -32, 32, -155, 42) or "Ichiraku" in o.name or "Bridge" in o.name or "Hokage" in o.name)]
    cliff_src  = [o for o in col_meshes("02_Cliff_Hokage") if in_box(o, -110, 110, 38, 160)]
    cliff_src += [o for o in col_meshes("39_Cliff_Relief") if "shrub" not in o.name.lower() and "grass" not in o.name.lower()]

    if "--skip-nav" not in sys.argv:
        # --- A. Sample exact BVH Walkable Ground Heightmap + Building Obstacle Grid ---
        walk_bvh = build_bvh_from_objects(terrain_src + bridge_src + embank_src, depsgraph)
        blocker_bvh = build_bvh_from_objects(houses_src + hokage_bldg + gate_src, depsgraph)
        water_bvh = build_bvh_from_objects(water_src, depsgraph)

        def sample_floor_b(xb, yb):
            on_bridge = (abs(xb) < 5.5 and -60.0 <= yb <= -34.0)
            z_start = 12.0 if on_bridge else 14.0
            best_z = None
            for step in range(4):
                loc, nrm, _, _ = walk_bvh.ray_cast(Vector((xb, yb, z_start)), Vector((0.0, 0.0, -1.0)), 30.0)
                if loc is None:
                    break
                if nrm.z > 0.55 and -3.0 <= loc.z <= 8.5:
                    if best_z is None or (on_bridge and loc.z > best_z) or (not on_bridge and loc.z < best_z):
                        best_z = loc.z
                z_start = loc.z - 0.15
            return best_z if best_z is not None else 0.8

        wloc, _, _, _ = water_bvh.ray_cast(Vector((0.0, -47.0, 10.0)), Vector((0.0, 0.0, -1.0)), 25.0)
        water_y = round(float(wloc.z), 3) if wloc is not None else -1.85

        x_min, x_max, step = -46, 46, 1.0
        z_min, z_max = -16, 154
        nx = int((x_max - x_min) / step) + 1
        nz = int((z_max - z_min) / step) + 1
        heights = []
        blocked = []

        for iz in range(nz):
            zt = z_min + iz * step
            yb = -zt
            for ix in range(nx):
                xt = x_min + ix * step
                xb = xt
                gy = sample_floor_b(xb, yb)
                heights.append(round(float(gy), 2))

                is_blk = 0
                if -55.5 <= yb <= -38.5 and abs(xb) > 4.2:
                    is_blk = 1
                else:
                    bloc, _, _, _ = blocker_bvh.ray_cast(Vector((xb, yb, gy + 16.0)), Vector((0.0, 0.0, -1.0)), 16.5)
                    if bloc is not None and bloc.z > gy + 0.45:
                        in_gate_arch = (abs(xb) < 5.2 and -154.0 <= yb <= -135.0)
                        in_ichiraku_front = (6.2 <= xb <= 15.8 and -38.5 <= yb <= -34.2)
                        if not in_gate_arch and not in_ichiraku_front:
                            is_blk = 1
                blocked.append(is_blk)

        tree_spots = []
        for o in col_meshes("06_Trees"):
            bx0, bx1, by0, by1, bz0, bz1 = world_bbox(o)
            cx, cy = (bx0 + bx1) * 0.5, (by0 + by1) * 0.5
            if -54 <= cx <= 54 and -155 <= cy <= 50:
                if abs(cx) < 8.5 and -148 <= cy <= 18:
                    continue
                gy = sample_floor_b(cx, cy)
                h = max(4.0, min(12.5, bz1 - bz0))
                tree_spots.append([round(cx, 2), round(gy, 2), round(-cy, 2), round(h, 2)])
        dedup_trees = []
        for ts in tree_spots:
            if all((ts[0]-d[0])**2 + (ts[2]-d[2])**2 > 14.0 for d in dedup_trees):
                dedup_trees.append(ts)
            if len(dedup_trees) >= 85:
                break

        def lm_pos(xb, yb):
            return [round(xb, 2), round(sample_floor_b(xb, yb), 2), round(-yb, 2)]

        nav_data = {
            "xMin": x_min, "xMax": x_max, "zMin": z_min, "zMax": z_max,
            "step": step, "nx": nx, "nz": nz,
            "waterY": water_y,
            "spawn": lm_pos(0.0, -138.0),
            "landmarks": [
                {"id": "south_gate",      "name": "Cổng Nam Konoha",          "pos": lm_pos(0.0, -142.0),  "radius": 11.0, "desc": "Cánh cổng gỗ sừng sững biểu tượng chào đón nhẫn giả trở về Làng Lá."},
                {"id": "fruit_market",    "name": "Chợ Trái Cây Đại Lộ",      "pos": lm_pos(5.5, -118.0),  "radius": 9.0,  "desc": "Gian hàng táo, lê, cam tươi rộn ràng tiếng trao đổi của dân làng Konoha."},
                {"id": "lantern_avenue",  "name": "Đại Lộ Đèn Lồng Konoha",   "pos": lm_pos(0.0, -86.0),   "radius": 12.0, "desc": "Con phố lát đá vàng nắng nối liền từ Cổng Nam xuyên qua khu phố cổ."},
                {"id": "vermilion_bridge","name": "Cầu Đỏ Kênh Làng Lá",      "pos": lm_pos(0.0, -47.0),   "radius": 9.5,  "desc": "Cây cầu gỗ sơn son bắc qua dòng kênh xanh trong mát lành giữa làng."},
                {"id": "ichiraku",        "name": "Quán Mì Ramen Ichiraku",   "pos": lm_pos(11.0, -35.8),  "radius": 8.5,  "desc": "Quán mì quen thuộc của Naruto — bát Miso Chashu nóng hổi nghi ngút khói của chú Teuchi!"},
                {"id": "hokage_plaza",    "name": "Quảng Trường Dinh Hokage", "pos": lm_pos(0.0, 2.0),     "radius": 14.0, "desc": "Trung tâm Làng Lá trước tòa Dinh Hokage đỏ rực mang huy hiệu chữ Hỏa (火)."},
                {"id": "hokage_monument", "name": "Vách Đá 7 Đời Hokage",     "pos": lm_pos(0.0, 12.0),    "radius": 16.0, "desc": "Bảy tượng Hokage uy nghiêm khắc trên vách núi sa thạch dõi theo toàn thể dân làng."},
            ],
            "trees": dedup_trees,
            "heights": heights,
            "blocked": blocked,
        }
        nav_path = os.path.join(OUT_DIR, "konoha_world_nav.json")
        with open(nav_path, "w", encoding="utf-8") as f:
            json.dump(nav_data, f, separators=(",", ":"))
        print(f"[THREE_NAV] Exported {nav_path} ({nx}x{nz} grid, {len(dedup_trees)} trees, waterY={water_y})", flush=True)

    # --- B. Build Fast, Draw-Call-Optimized Unified GLB (Fast bbox skip + Decimate ONLY top dense meshes!) ---
    stage = bpy.data.collections.new("_GLB_PlayableWorld")
    bpy.context.scene.collection.children.link(stage)
    clip = (-68.0, 68.0, -158.0, 155.0, -4.5, 96.0)
    x0, x1, y0, y1, z0, z1 = clip

    def bake_group(objs, group_name, per_obj_cap=None, is_water=False):
        group_objs = []
        for src in objs:
            if src.type != 'MESH' or not src.data or len(src.data.polygons) == 0:
                continue
            bx0, bx1, by0, by1, bz0, bz1 = world_bbox(src)
            if bx1 < x0 or bx0 > x1 or by1 < y0 or by0 > y1 or bz1 < z0 or bz0 > z1:
                continue

            me = bpy.data.meshes.new_from_object(src.evaluated_get(depsgraph))
            me.transform(src.matrix_world)

            # Fast path: only run bmesh face clipping if the mesh actually straddles the clip boundary!
            fully_inside = (bx0 >= x0 and bx1 <= x1 and by0 >= y0 and by1 <= y1 and bz0 >= z0 and bz1 <= z1)
            if not fully_inside:
                bm = bmesh.new()
                bm.from_mesh(me)
                to_del = [f for f in bm.faces if not (x0 <= f.calc_center_median().x <= x1 and
                                                       y0 <= f.calc_center_median().y <= y1 and
                                                       z0 <= f.calc_center_median().z <= z1)]
                if to_del:
                    bmesh.ops.delete(bm, geom=to_del, context='FACES')
                    loose = [v for v in bm.verts if not v.link_faces]
                    if loose:
                        bmesh.ops.delete(bm, geom=loose, context='VERTS')
                if len(bm.faces) == 0:
                    bm.free()
                    bpy.data.meshes.remove(me)
                    continue
                bm.to_mesh(me)
                bm.free()

            obj = bpy.data.objects.new(src.name, me)
            stage.objects.link(obj)

            # Decimate ONLY rare ultra-dense individual meshes (> per_obj_cap) -> takes ~2s instead of 5 min!
            if per_obj_cap and len(me.polygons) > per_obj_cap:
                ratio = max(0.18, float(per_obj_cap) / float(len(me.polygons)))
                raw_p = len(me.polygons)
                mod = obj.modifiers.new("Dec", "DECIMATE")
                mod.ratio = ratio
                bpy.context.view_layer.objects.active = obj
                obj.select_set(True)
                bpy.ops.object.modifier_apply(modifier="Dec")
                obj.select_set(False)
                print(f"[DEC] {src.name}: {raw_p} -> {len(obj.data.polygons)} polys", flush=True)

            avg_scale = 0.28
            if is_water:
                wmat = bpy.data.materials.get("PBR_Konoha_Water") or bpy.data.materials.new("PBR_Konoha_Water")
                wmat.use_nodes = True
                obj.data.materials.clear()
                obj.data.materials.append(wmat)
            else:
                for i, m in enumerate(obj.data.materials):
                    if m is None:
                        continue
                    base_name = m.name.split(".")[0]
                    hit = pbr_cache.get(m.name) or pbr_cache.get(base_name)
                    if hit:
                        obj.data.materials[i] = hit[0]
                        avg_scale = hit[1]
            apply_box_project_uv(obj.data, scale=avg_scale)
            group_objs.append(obj)

        if not group_objs:
            return None
        if len(group_objs) > 1:
            bpy.ops.object.select_all(action='DESELECT')
            for o in group_objs:
                o.select_set(True)
            bpy.context.view_layer.objects.active = group_objs[0]
            bpy.ops.object.join()
            merged = bpy.context.view_layer.objects.active
            merged.name = group_name
            merged.data.name = group_name
            merged.select_set(False)
        else:
            merged = group_objs[0]
            merged.name = group_name

        print(f"[THREE_WORLD] {group_name}: {len(merged.data.polygons)} polys ({len(group_objs)} srcs)", flush=True)
        return merged

    hero_arch = [o for o in gate_src + bridge_src + imported_props + houses_src + detail_src
                 if "Ichiraku" in o.name or "SouthGate" in o.name or o in imported_props]
    hero_set = set(hero_arch)
    bg_arch = [o for o in (gate_src + bridge_src + hokage_bldg + houses_src + detail_src) if o not in hero_set]

    exported_groups = []
    g_terrain = bake_group(terrain_src + embank_src, "Konoha_TerrainRoads", per_obj_cap=12000)
    g_hero    = bake_group(hero_arch, "Konoha_HeroLandmarks", per_obj_cap=None)
    g_arch    = bake_group(bg_arch, "Konoha_Architecture", per_obj_cap=9000)
    g_cliff   = bake_group(cliff_src, "Konoha_HokageCliff", per_obj_cap=14000)
    g_water   = bake_group(water_src, "Konoha_CanalWater", is_water=True)

    for g in (g_terrain, g_hero, g_arch, g_cliff, g_water):
        if g is not None:
            exported_groups.append(g)

    bpy.ops.object.select_all(action='DESELECT')
    for o in exported_groups:
        o.select_set(True)
    bpy.context.view_layer.objects.active = exported_groups[0]

    out_path = os.path.join(OUT_DIR, "Konoha_World_Playable.glb")
    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format='GLB',
        use_selection=True,
        export_texcoords=True,
        export_normals=True,
        export_tangents=False,
        export_materials='EXPORT',
        export_image_format='JPEG',
        export_image_quality=88,
        export_yup=True,
    )
    print(f"[THREE_WORLD] Exported {out_path} ({len(exported_groups)} joined groups, {os.path.getsize(out_path)/1048576:.2f} MB)", flush=True)

    for o in exported_groups:
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.collections.remove(stage)


if __name__ == "__main__":
    main()
