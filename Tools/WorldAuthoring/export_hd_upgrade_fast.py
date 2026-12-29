"""
Fast Single-Load Blender 5.2.3 HD Upgrade Exporter (~45-60s total!)
==================================================================
Opens `konoha-relief.blend` ONCE and exports ONLY the modified/new assets:
  1. `Assets/Game/VerticalSlice/Konoha/VS_Konoha_HeroProps.fbx`
       (Upgraded Ichiraku 4-legged stools, 3 ramen bowls, broth cauldron, unobstructed noren,
        ribbed chochin lanterns, framed cedar planters, market stalls, slatted grates)
  2. `Assets/Game/VerticalSlice/Konoha/VS_Konoha_HokageCliff.fbx`
       (Hard-clipped Konoha-only cliff -> ZERO floating sky shards + 82K sculpted 7 Hokage Faces I-VII!)
  3. `Tools/ThreeLookDev/assets/Konoha_Ichiraku_HD.glb`
  4. `Tools/ThreeLookDev/assets/Konoha_StreetShowcase_HD.glb`
  5. `Tools/ThreeLookDev/assets/Konoha_HokageMonument_HD.glb`
"""

import json
import os
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import export_konoha_vertical_slice as vs_mod
import export_threejs_lookdev_glbs as glb_mod

ROOT_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
BLEND_PATH = os.path.join(ROOT_DIR, "Assets", "Map", "Authoring~", "build", "konoha-relief.blend")
OUT_KONOHA = os.path.join(ROOT_DIR, "Assets", "Game", "VerticalSlice", "Konoha")


def col_meshes(col_name):
    c = bpy.data.collections.get(col_name)
    return [o for o in c.all_objects if o.type == 'MESH'] if c else []


def world_bbox(obj):
    pts = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    xs = [p.x for p in pts]; ys = [p.y for p in pts]; zs = [p.z for p in pts]
    return min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)


def in_box(obj, x0, x1, y0, y1):
    bx0, bx1, by0, by1, _, _ = world_bbox(obj)
    return bx1 >= x0 and bx0 <= x1 and by1 >= y0 and by0 <= y1


def main():
    print(f"[HD_FAST] Opening {BLEND_PATH} ONCE ...")
    bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)

    # Refresh manifest JSON cleanly
    manifest = vs_mod.extract_material_manifest()
    manifest_path = os.path.join(OUT_KONOHA, "konoha_materials.json")
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)

    stage = bpy.data.collections.new("_HD_FastStage")
    bpy.context.scene.collection.children.link(stage)

    # === 1. HERO STREET PROPS + UPGRADED ICHIRAKU RAMEN ===
    ground_objs = col_meshes("01_Terrain") + [o for o in col_meshes("05_River_Bridge") if "Bridge" in o.name]
    sample_z = vs_mod.build_ground_sampler(ground_objs)
    prop_objs = vs_mod.build_hero_street_dressing(stage, sample_z)
    vs_mod.export_collection_fbx(prop_objs, os.path.join(OUT_KONOHA, "VS_Konoha_HeroProps.fbx"))

    # === 2. CLEAN HARD-CLIPPED 82K 7-HOKAGE MONUMENT CLIFF (ZERO FLOATING SKY TRIANGLES!) ===
    cliff_src = []
    for o in col_meshes("02_Cliff_Hokage"):
        if in_box(o, -155, 108, 38, 170):
            cliff_src.append(o)
    for o in col_meshes("38_Regional_Surfaces"):
        if "Northern_Schist_Cap" in o.name:
            cliff_src.append(o)
    for o in col_meshes("35_Surface_Detail"):
        if "Schist" in o.name and in_box(o, -155, 108, 42, 130):
            cliff_src.append(o)
    for o in col_meshes("39_Cliff_Relief"):
        if "shrub" in o.name.lower() or "grass" in o.name.lower():
            continue
        cliff_src.append(o)

    def dec_cliff(name, polys):
        if "carved gallery" in name.lower():
            return min(1.0, 82000.0 / max(1, polys))
        if "inscription" in name.lower() and polys > 900:
            return 900.0 / polys
        if "western stairs" in name.lower() and polys > 2600:
            return 2600.0 / polys
        if polys > 12000:
            return 10000.0 / polys
        return None

    cliff_objs = vs_mod.copy_and_bake_objects(cliff_src, stage, decimate_map=dec_cliff, join_by_prefix="VS_Konoha_HokageCliff")
    for co in cliff_objs:
        bm = bmesh.new()
        bm.from_mesh(co.data)
        to_del = [f for f in bm.faces if (f.calc_center_median().x > 96.0 or
                                          f.calc_center_median().x < -136.0 or
                                          f.calc_center_median().y > 160.0 or
                                          f.calc_center_median().y < 38.0 or
                                          f.calc_center_median().z < -8.0)]
        if to_del:
            bmesh.ops.delete(bm, geom=to_del, context='FACES')
            loose = [v for v in bm.verts if not v.link_faces]
            if loose:
                bmesh.ops.delete(bm, geom=loose, context='VERTS')
            bm.to_mesh(co.data)
            co.data.update()
            print(f"[HD_FAST] Hard-clipped {len(to_del)} stray distant polygons from {co.name}!")
        bm.free()

    vs_mod.export_collection_fbx(cliff_objs, os.path.join(OUT_KONOHA, "VS_Konoha_HokageCliff.fbx"))

    # === 3. THREE.JS HD TEXTURED GLB SHOWCASE DIORAMAS (REUSING LIVE BLEND & PROPS IN MEMORY!) ===
    pbr_cache = glb_mod.build_pbr_material_cache(manifest)

    # A. Ichiraku Ramen HD Diorama
    ichiraku_src = [o for o in col_meshes("03_Houses") + col_meshes("35_Surface_Detail") + col_meshes("01_Terrain") + col_meshes("05_River_Bridge")
                    if in_box(o, -4, 24, -46, -22) or "Ichiraku" in o.name]
    ichiraku_src += prop_objs
    glb_mod.prepare_and_export_glb(
        ichiraku_src,
        "Konoha_Ichiraku_HD.glb",
        center_offset=(11.0, -34.0, 0.4),
        pbr_cache=pbr_cache,
        clip_box=(-2.0, 23.0, -45.0, -23.0, -4.0, 18.0),
    )

    # B. Konoha Main Street + Lanterns + Stalls Showcase
    street_src = [o for o in col_meshes("03_Houses") + col_meshes("04_Hokage_Building") + col_meshes("01_Terrain") + col_meshes("35_Surface_Detail")
                  if in_box(o, -28, 28, -42, 24)]
    street_src += prop_objs
    glb_mod.prepare_and_export_glb(
        street_src,
        "Konoha_StreetShowcase_HD.glb",
        center_offset=(0.0, -16.0, 0.8),
        pbr_cache=pbr_cache,
        clip_box=(-24.0, 24.0, -40.0, 22.0, -4.0, 28.0),
    )

    # C. Hokage Mansion + Clean 7-Hokage Sculpted Monument Cliff HD (reuses already-decimated & hard-clipped cliff_objs!)
    hokage_src = col_meshes("04_Hokage_Building") + cliff_objs + [o for o in col_meshes("01_Terrain") if in_box(o, -60, 60, -10, 60)]
    glb_mod.prepare_and_export_glb(
        hokage_src,
        "Konoha_HokageMonument_HD.glb",
        center_offset=(0.0, 42.0, 1.5),
        pbr_cache=pbr_cache,
        clip_box=(-95.0, 95.0, -8.0, 155.0, -4.0, 95.0),
    )

    print("=== FAST SINGLE-LOAD BLENDER HD UPGRADE EXPORTS COMPLETE ===")


if __name__ == "__main__":
    main()
