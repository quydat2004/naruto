"""
Export 6 Ultra-Detailed Konoha Cast Icons from Assets/Characters/<Name>/Authoring~/<Name>.blend
for Three.js Konoha World Exploration & Studio LookDev!
==============================================================================================
Exports clean Principled-PBR GLBs (LOD0 + crisp 2K texture + native Idle/Walk/Run/Special/Attack clips):
  - Kakashi_HD.glb  (Hatake Kakashi — Jonin Flak Vest, Pockets, Mask, Tilted Headband)
  - Sakura_HD.glb   (Haruno Sakura — Crimson Qipao, Pink Skirt, Layered Pink Hair)
  - Sasuke_HD.glb   (Uchiha Sasuke — Gold-Lined Cloak, Purple Rope Obi, Kusanagi Katana)
  - Hinata_HD.glb   (Hyuga Hinata — Lavender Hooded Jacket, Byakugan Eyes, Neck Headband)
  - Iruka_HD.glb    (Umino Iruka — Jonin Vest, Ponytail, Nose Scar, Chalk & Textbook)
  - Jiraiya_HD.glb  (Sage Jiraiya — White Mane, Oil Headband, Red Haori, Toad Scroll, Geta)
"""

import os
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
PROJ_ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
CHARS_ROOT = os.path.join(PROJ_ROOT, "Assets", "Characters")
OUT_DIR = os.path.join(PROJ_ROOT, "Tools", "ThreeLookDev", "assets")
os.makedirs(OUT_DIR, exist_ok=True)

CAST = ["Kakashi", "Sakura", "Sasuke", "Hinata", "Iruka", "Jiraiya"]
KEEP_ACTIONS = {"Idle", "Walk", "Run", "Special", "Attack"}


def rewire_principled_material(name, tex_path):
    """Replaces Blender-internal custom Emission toon trees with clean Principled PBR for Three.js GLTF export."""
    img = bpy.data.images.load(tex_path, check_existing=True) if os.path.isfile(tex_path) else None
    mat = bpy.data.materials.new(name=f"{name}_PBR")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.72
    bsdf.inputs["Metallic"].default_value = 0.04
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.24
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    if img:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def export_character(name):
    blend_path = os.path.join(CHARS_ROOT, name, "Authoring~", f"{name}.blend")
    tex_path = os.path.join(CHARS_ROOT, name, "Textures", f"{name}_Color.png")
    if not os.path.isfile(blend_path):
        print(f"[CAST_GLB] Missing {blend_path}")
        return

    bpy.ops.wm.open_mainfile(filepath=blend_path, load_ui=False, use_scripts=False)
    arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
    if not arm:
        print(f"[CAST_GLB] No armature in {blend_path}")
        return

    pbr_mat = rewire_principled_material(name, tex_path)

    lod0 = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.endswith('_LOD0')]
    if not lod0:
        lod0 = [o for o in bpy.data.objects if o.type == 'MESH' and not o.name.endswith(('_LOD1', '_LOD2'))]

    # Unhide armature & LOD0 meshes so Blender selection & glTF skin/animation export NEVER skip hidden rigs!
    arm.hide_viewport = False
    arm.hide_set(False)
    for o in lod0:
        o.hide_viewport = False
        o.hide_set(False)
        o.data.materials.clear()
        o.data.materials.append(pbr_mat)
        # Ensure clean smooth normals for lifelike shading
        o.data.polygons.foreach_set("use_smooth", [True] * len(o.data.polygons))

    # Keep ONLY our 5 rich exploration actions (Idle, Walk, Run, Special, Attack) and push onto Blender 5.2 NLA tracks!
    if not arm.animation_data:
        arm.animation_data_create()
    for tr in list(arm.animation_data.nla_tracks):
        arm.animation_data.nla_tracks.remove(tr)

    for act in list(bpy.data.actions):
        if act.name not in KEEP_ACTIONS:
            bpy.data.actions.remove(act, do_unlink=True)

    arm.animation_data.action = None
    arm.animation_data.use_nla = True
    kept = 0
    for act_name in ("Idle", "Walk", "Run", "Special", "Attack"):
        act = bpy.data.actions.get(act_name)
        if not act:
            continue
        tr = arm.animation_data.nla_tracks.new()
        tr.name = act_name
        st = tr.strips.new(act_name, 1, act)
        if hasattr(st, "action_slot") and getattr(act, "slots", None):
            slot = next((s for s in act.slots if getattr(s, "target_id_type", "") == "OBJECT"), act.slots[0])
            st.action_slot = slot
        st.action_frame_start = act.frame_range[0]
        st.action_frame_end = act.frame_range[1]
        kept += 1

    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    for o in lod0:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm

    out_path = os.path.join(OUT_DIR, f"{name}_HD.glb")
    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format='GLB',
        use_selection=True,
        export_texcoords=True,
        export_normals=True,
        export_tangents=False,
        export_materials='EXPORT',
        export_image_format='AUTO',
        export_animations=True,
        export_nla_strips=True,
        export_skins=True,
        export_morph=True,
        export_yup=True,
    )
    print(f"[CAST_GLB] Exported {name}_HD.glb ({os.path.getsize(out_path)/1048576:.2f} MB, {len(lod0)} meshes, {kept} clips)")


def main():
    for name in CAST:
        export_character(name)
    print("=== ALL 6 ULTRA-DETAILED KONOHA CAST GLBS EXPORTED ===")


if __name__ == "__main__":
    main()
