"""
Render 8-Phase Biomechanical Gait Frames (Walk, Jog, Run) from Naruto_Hero_V2.blend!
Blender renders individual frames (no PIL dependency inside Blender); system python stitches sheets.
"""
import math
import os
import bpy
from mathutils import Vector, Euler

PROJ_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
BLEND_PATH = os.path.join(PROJ_ROOT, "Assets", "Game", "VerticalSlice", "NarutoV2", "Authoring~", "Naruto_Hero_V2.blend")
OUT_DIR = os.path.join(PROJ_ROOT, "Docs", "Locomotion_Verify", "frames")
os.makedirs(OUT_DIR, exist_ok=True)

CLIPS = [
    ("Walk", [1, 5, 9, 13, 17, 21, 25, 29]),
    ("Jog",  [1, 4, 7, 10, 13, 16, 19, 22]),
    ("Run",  [1, 3, 5, 7, 10, 12, 14, 16]),
]


def main():
    bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)
    sc = bpy.context.scene
    col = sc.collection
    arm = bpy.data.objects["Armature"]

    for o in bpy.data.objects:
        if "_LOD1" in o.name or "_LOD2" in o.name:
            o.hide_render = True
            o.hide_viewport = True

    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"):
        try:
            sc.render.engine = eng
            break
        except Exception:
            continue
    sc.render.resolution_x = 420
    sc.render.resolution_y = 540
    sc.world = bpy.data.worlds.new("GaitWorld")
    sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.14, 0.18, 0.25, 1.0)
        bg.inputs[1].default_value = 0.9

    bpy.ops.mesh.primitive_plane_add(size=4.0, location=(0, 0, 0))
    gnd = bpy.context.active_object
    gmat = bpy.data.materials.new("GroundRef")
    gmat.use_nodes = True
    bsdf = next(n for n in gmat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (0.34, 0.36, 0.42, 1.0)
    gnd.data.materials.append(gmat)

    ld = bpy.data.lights.new("Sun", type='SUN'); ld.energy = 3.2
    lo = bpy.data.objects.new("Sun", ld); lo.rotation_euler = Euler((math.radians(48), 0, math.radians(-30)))
    col.objects.link(lo)

    cam_d = bpy.data.cameras.new("GaitCam"); cam_d.lens = 58.0
    cam_o = bpy.data.objects.new("GaitCam", cam_d)
    col.objects.link(cam_o)
    sc.camera = cam_o
    cam_o.location = Vector((2.35, -1.15, 0.96))
    cam_o.rotation_euler = (Vector((0.0, 0.0, 0.86)) - cam_o.location).to_track_quat('-Z', 'Y').to_euler()

    if arm.animation_data:
        for tr in arm.animation_data.nla_tracks:
            tr.mute = True

    for clip_name, frames in CLIPS:
        act = bpy.data.actions.get(clip_name)
        if act is None:
            continue
        arm.animation_data.action = act
        for idx, fr in enumerate(frames):
            sc.frame_set(fr)
            bpy.context.view_layer.update()
            sc.render.filepath = os.path.join(OUT_DIR, f"{clip_name}_{idx:02d}_f{fr:02d}.png")
            bpy.ops.render.render(write_still=True)
        print(f"[GAIT_FRAMES] Rendered 8 frames for {clip_name}")


if __name__ == "__main__":
    main()
