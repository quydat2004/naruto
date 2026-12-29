"""
Fast Surgical Patch Export (~45s) for Konoha Vertical Slice:
  1. Re-exports `VS_Konoha_HokageCliff.fbx` strictly Konoha-only (removes stray Suna_Canyon_Shelves &
     Marsh reeds from 38_Regional_Surfaces -> ZERO floating sky triangles! Keeps 7-Hokage gallery crisp!)
  2. Re-exports `VS_Konoha_Foliage.fbx` with 24 lush alpha-card oak/pine framing trees flanking both sides
     of South Approach (`Y = -148 .. -66`) so the avenue feels like a vibrant Ghibli/Genshin village!
"""
import math
import os
import bpy
from mathutils import Vector, Matrix

ROOT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
BLEND_PATH = os.path.join(ROOT_DIR, "Assets", "Map", "Authoring~", "build", "konoha-relief.blend")
OUT_DIR = os.path.join(ROOT_DIR, "Assets", "Game", "VerticalSlice", "Konoha")


def world_bbox(obj):
    pts = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    xs = [p.x for p in pts]; ys = [p.y for p in pts]; zs = [p.z for p in pts]
    return min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)


def bbox_center(obj):
    x0, x1, y0, y1, z0, z1 = world_bbox(obj)
    return Vector(((x0 + x1) * 0.5, (y0 + y1) * 0.5, (z0 + z1) * 0.5))


def col_meshes(col_name):
    c = bpy.data.collections.get(col_name)
    return [o for o in c.all_objects if o.type == 'MESH'] if c else []


def in_box(obj, x0, x1, y0, y1):
    bx0, bx1, by0, by1, _, _ = world_bbox(obj)
    return bx1 >= x0 and bx0 <= x1 and by1 >= y0 and by0 <= y1


def copy_and_bake(objs, target_col, decimate_map=None, join_name=None):
    copies = []
    depsgraph = bpy.context.evaluated_depsgraph_get()
    for src in objs:
        if src.type != 'MESH' or not src.data or len(src.data.polygons) == 0:
            continue
        me = bpy.data.meshes.new_from_object(src.evaluated_get(depsgraph))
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

    if join_name and len(copies) > 1:
        bpy.ops.object.select_all(action='DESELECT')
        for o in copies:
            o.select_set(True)
        bpy.context.view_layer.objects.active = copies[0]
        bpy.ops.object.join()
        merged = bpy.context.view_layer.objects.active
        merged.name = join_name
        merged.select_set(False)
        return [merged]
    return copies


def export_fbx(objs, path):
    bpy.ops.object.select_all(action='DESELECT')
    polys = 0
    for o in objs:
        o.select_set(True)
        polys += len(o.data.polygons)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
        object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE',
        add_leaf_bones=False, bake_anim=False, path_mode='AUTO',
        axis_forward='-Z', axis_up='Y'
    )
    bpy.ops.object.select_all(action='DESELECT')
    print(f"[VS_PATCH] {os.path.basename(path):30s} -> {polys:7d} polys ({os.path.getsize(path)/(1024*1024):.2f} MB)")


def main():
    bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)
    vs_col = bpy.data.collections.new("_VS_PatchStage")
    bpy.context.scene.collection.children.link(vs_col)

    # 1. CLEAN KONOHA-ONLY 7-HOKAGE CLIFF (NO Suna_Canyon_Shelves, NO Marsh reeds!)
    cliff_src = []
    for o in col_meshes("02_Cliff_Hokage"):
        if in_box(o, -185, 130, 40, 185):
            cliff_src.append(o)
    for o in col_meshes("38_Regional_Surfaces"):
        if "Northern_Schist_Cap" in o.name:
            cliff_src.append(o)
    for o in col_meshes("35_Surface_Detail"):
        if "Schist" in o.name and in_box(o, -175, 115, 45, 130):
            cliff_src.append(o)
    for o in col_meshes("39_Cliff_Relief"):
        if "shrub" in o.name.lower() or "grass" in o.name.lower():
            continue
        cliff_src.append(o)

    def dec_cliff(name, polys):
        if "carved gallery" in name.lower():
            return min(1.0, 82000.0 / max(1, polys))  # Razor-crisp 82K-poly 7 Hokage Faces I-VII!
        if "inscription" in name.lower() and polys > 900:
            return 900.0 / polys
        if "western stairs" in name.lower() and polys > 2600:
            return 2600.0 / polys
        if polys > 12000:
            return 10000.0 / polys
        return None

    cliff_objs = copy_and_bake(cliff_src, vs_col, decimate_map=dec_cliff, join_name="VS_Konoha_HokageCliff")
    # HARD-CLIP stray distant polygons outside Konoha cliff envelope (eliminates ALL floating sky triangles in after_05!)
    import bmesh
    for co in cliff_objs:
        bm = bmesh.new()
        bm.from_mesh(co.data)
        to_del = []
        for f in bm.faces:
            c = f.calc_center_median()
            # Keep strictly inside Konoha Monument corridor: X in [-138..98], Y in [38..162], Z >= -8
            if c.x > 98.0 or c.x < -138.0 or c.y > 162.0 or c.y < 38.0 or c.z < -8.0:
                to_del.append(f)
        if to_del:
            bmesh.ops.delete(bm, geom=to_del, context='FACES')
            # Also clean loose vertices/edges left behind
            loose_v = [v for v in bm.verts if not v.link_faces]
            if loose_v:
                bmesh.ops.delete(bm, geom=loose_v, context='VERTS')
            bm.to_mesh(co.data)
            co.data.update()
            print(f"[VS_PATCH] Hard-clipped {len(to_del)} stray distant polygons from {co.name} -> ZERO floating sky shards!")
        bm.free()

    export_fbx(cliff_objs, os.path.join(OUT_DIR, "VS_Konoha_HokageCliff.fbx"))

    # 2. LUSH KONOHA ALPHA-CARD FOLIAGE + 24 NEW FRAMING OAK/PINE TREES ALONG SOUTH APPROACH!
    fol_src = []
    seen = set()
    def add_f(o):
        if o.name not in seen:
            seen.add(o.name)
            fol_src.append(o)

    route_trees = [o for o in col_meshes("06_Trees") if in_box(o, -82, 82, -164, 65) and len(o.data.polygons) <= 1400]
    route_trees.sort(key=lambda o: abs(bbox_center(o).x) + (0 if -155 <= bbox_center(o).y <= 45 else 25))
    for o in route_trees[:145]:
        add_f(o)
    for o in [x for x in col_meshes("28_Vegetation") if in_box(x, -95, 95, 75, 128)][:42]:
        add_f(o)
    for o in col_meshes("39_Cliff_Relief"):
        if "shrub" in o.name.lower() or "grass" in o.name.lower():
            add_f(o)
    road_gc = [o for o in col_meshes("36_Konoha_Groundcover") if in_box(o, -32, 32, -160, 40) and len(o.data.polygons) <= 320]
    road_gc.sort(key=lambda o: abs(bbox_center(o).x))
    for o in road_gc[:120]:
        add_f(o)

    # Find 2 hero alpha-card oak & pine templates from 28_Vegetation to clone cleanly along South Approach lawns!
    oak_tmpl = next((o for o in col_meshes("28_Vegetation") if "oak" in o.name.lower() and len(o.data.polygons) <= 220), None)
    pine_tmpl = next((o for o in col_meshes("28_Vegetation") if "pine" in o.name.lower() and len(o.data.polygons) <= 120), None)
    terrain = bpy.data.objects.get("Terrain_Main")

    def sample_terrain_z(x, y):
        if terrain is None:
            return 0.6
        inv = terrain.matrix_world.inverted()
        ok, loc, _, _ = terrain.ray_cast(inv @ Vector((x, y, 40.0)), (inv.to_3x3() @ Vector((0, 0, -1))).normalized(), distance=100.0)
        return (terrain.matrix_world @ loc).z if ok else 0.6

    baked_fol = copy_and_bake(fol_src, vs_col, join_name=None)

    # Plant 26 lush framing oak & pine alpha-card trees lining both sides of South Approach (-148 .. -66)!
    if oak_tmpl and pine_tmpl:
        depsgraph = bpy.context.evaluated_depsgraph_get()
        placements = [
            (-12.5, -142, 1.08, 0.4, True),  ( 12.8, -140, 1.12, 1.8, False),
            (-17.5, -134, 1.24, 2.3, False), ( 18.2, -132, 1.18, 0.9, True),
            (-11.8, -124, 1.02, 1.2, True),  ( 12.2, -120, 1.14, 3.1, True),
            (-19.0, -116, 1.28, 4.0, False), ( 19.5, -112, 1.25, 2.2, False),
            (-12.4, -104, 1.10, 0.7, True),  ( 13.0, -102, 1.06, 2.9, True),
            (-18.2,  -94, 1.22, 3.7, False), ( 18.6,  -92, 1.20, 1.5, False),
            (-12.0,  -86, 1.08, 2.1, True),  ( 12.5,  -84, 1.12, 4.4, True),
            (-17.8,  -78, 1.24, 0.3, False), ( 18.0,  -76, 1.18, 2.6, False),
            (-12.8,  -68, 1.04, 1.9, True),  ( 13.2,  -66, 1.10, 3.5, True),
            (-24.0, -128, 1.32, 0.6, False), ( 24.5, -126, 1.30, 2.0, False),
            (-24.5, -106, 1.26, 1.4, True),  ( 25.0, -100, 1.28, 3.8, True),
            (-23.5,  -84, 1.30, 2.8, False), ( 24.0,  -80, 1.25, 0.9, False),
            (-26.0,  -68, 1.20, 4.1, True),  ( 26.5,  -68, 1.22, 1.1, True),
        ]
        for idx, (tx, ty, sc, rot_z, is_oak) in enumerate(placements):
            src = oak_tmpl if is_oak else pine_tmpl
            x0, x1, y0, y1, z0, z1 = world_bbox(src)
            src_base = Vector(((x0 + x1) * 0.5, (y0 + y1) * 0.5, z0))
            gz = sample_terrain_z(tx, ty)
            me = bpy.data.meshes.new_from_object(src.evaluated_get(depsgraph))
            me.transform(src.matrix_world)
            # Re-center base to origin -> rotate/scale -> place flush on Konoha terrain!
            me.transform(Matrix.Translation(-src_base))
            me.transform(Matrix.Translation(Vector((tx, ty, gz - 0.18))) @ Matrix.Rotation(rot_z, 4, 'Z') @ Matrix.Scale(sc, 4))
            o = bpy.data.objects.new(f"SouthAvenue_Tree_{idx:02d}", me)
            vs_col.objects.link(o)
            baked_fol.append(o)

    bpy.ops.object.select_all(action='DESELECT')
    for o in baked_fol:
        o.select_set(True)
    bpy.context.view_layer.objects.active = baked_fol[0]
    bpy.ops.object.join()
    merged_fol = bpy.context.view_layer.objects.active
    merged_fol.name = "VS_Konoha_Foliage"
    export_fbx([merged_fol], os.path.join(OUT_DIR, "VS_Konoha_Foliage.fbx"))
    print("=== SURGICAL CLIFF & FOLIAGE PATCH COMPLETE ===")


if __name__ == "__main__":
    main()
