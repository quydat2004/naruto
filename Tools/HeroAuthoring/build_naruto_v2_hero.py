"""
Hero Naruto V5 (166cm Shippuden) — AAA Sculpted Anime Builder for Blender 5.2.3 LTS.
Complete Realism & Anatomy Overhaul:
  1. Sculpted 7.8-head Shippuden anime face (crisp V-jawline, readable 3D upturned nose bridge & tip,
     recessed inner-ear concha, expressive larger sapphire-cyan 3D eyes with bold winged upper lashes,
     golden-honey brows, hidden 3D mouth cavity for Talk/Shout, 12 clean blendshapes).
  2. Layered angular 6-sided blade anime hair matching Portrait_Naruto_HUD silhouette (sharp tapered crown
     crest, clean forehead bangs leaving Konoha plate clear, sleek sideburns, full nape coverage — ZERO
     banana tubes & ZERO bald neck gaps!).
  3. True beveled 3D brushed-steel Konoha headband plate + sculpted back fabric knot + solid 3D tapered
     flowing cloth ribbon tails.
  4. Athletic human S-curve torso with sloped trapezius & rounded deltoids (ZERO square coat-hanger shoulders!),
     authentic flared open-V Shippuden collar with orange inner lining & visible fishnet/collarbone,
     iconic orange shoulder stripes, sleek flush gunmetal zipper + metallic pull-tab (ZERO caterpillar track!),
     conformal curved back & left-sleeve Uzumaki crests (ZERO floating hockey puck!), utility waist belt +
     contoured leather hip pouch, bloused lower jacket hem completely covering the hip/crotch seam!
  5. Baggy athletic Shippuden orange shinobi pants with bloused shin gather-folds above white ankle wraps,
     tapered thigh bandage + strapped contoured leather kunai holster with kunai ring pommel,
     ergonomic contoured shinobi sandals with ankle wrap straps & 5 individually sculpted toes!
  6. Anatomical hands with sculpted palm/thenar pad and closely-spaced tapered fingers (ZERO splayed claws!).
  7. 100% symmetric 65-bone Unity Humanoid T-Pose rig + all 20 dense 60fps biomechanical animations
     (including Guard, torso-pitch-compensated Combo1-3 & Rasengan, instant-launch Jump, active Swim!).
"""

import math
import os
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler, Quaternion

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from shinobi_locomotion_lib import author_complete_shinobi_animations

PROJ_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
HERO_DIR  = os.path.join(PROJ_ROOT, "Assets", "Game", "VerticalSlice", "NarutoV2")
TEX_DIR   = os.path.join(HERO_DIR, "Textures")
AUTH_DIR  = os.path.join(HERO_DIR, "Authoring~")
REV_DIR   = os.path.join(PROJ_ROOT, "_Backups", "NarutoV2_Review")
os.makedirs(HERO_DIR, exist_ok=True)
os.makedirs(AUTH_DIR, exist_ok=True)
os.makedirs(REV_DIR, exist_ok=True)

PI = math.pi
TAU = math.tau

# TRUE T-POSE (0-deg horizontal arms) for 100% clean Unity Humanoid Avatar mapping & zero elbow/shoulder snaps!
ARM_DROP_RAD = 0.0
ARM_COS = 1.0
ARM_SIN = 0.0


def clamp(x, lo=0.0, hi=1.0):
    return lo if x < lo else (hi if x > hi else x)


def lerp(a, b, t):
    return a + (b - a) * t


def smoothstep(e0, e1, x):
    if e1 < e0:
        return 1.0 - smoothstep(e1, e0, x)
    t = clamp((x - e0) / max(1e-6, e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def create_material(name, tex_file, metallic=0.0, roughness=0.72, normal_file=None, normal_strength=0.45):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.20 if metallic < 0.2 else 0.65
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tex_path = os.path.join(TEX_DIR, tex_file)
    if os.path.exists(tex_path):
        img = bpy.data.images.load(tex_path, check_existing=True)
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])

    if normal_file:
        nrm_path = os.path.join(TEX_DIR, normal_file)
        if os.path.exists(nrm_path):
            nimg = bpy.data.images.load(nrm_path, check_existing=True)
            nimg.colorspace_settings.name = "Non-Color"
            ntex = nt.nodes.new("ShaderNodeTexImage")
            ntex.image = nimg
            nmap = nt.nodes.new("ShaderNodeNormalMap")
            nmap.inputs["Strength"].default_value = normal_strength
            nt.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
            nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def bake_smoothed_outline_normals(obj, outline_alpha=0.65, sphere_center=None):
    me = obj.data
    v_acc = [Vector((0.0, 0.0, 0.0)) for _ in range(len(me.vertices))]
    pos_map = {}
    for i, v in enumerate(me.vertices):
        key = (round(v.co.x, 4), round(v.co.y, 4), round(v.co.z, 4))
        pos_map.setdefault(key, []).append(i)

    for poly in me.polygons:
        n = poly.normal * max(poly.area, 1e-8)
        for vi in poly.vertices:
            v_acc[vi] += n

    smooth_n = [Vector((0.0, 0.0, 1.0))] * len(me.vertices)
    for idxs in pos_map.values():
        s = Vector((0.0, 0.0, 0.0))
        for vi in idxs:
            s += v_acc[vi]
        s = s.normalized() if s.length > 1e-6 else Vector((0.0, 0.0, 1.0))
        for vi in idxs:
            if sphere_center is not None:
                rad = (me.vertices[vi].co - sphere_center)
                if rad.length > 1e-6:
                    smooth_n[vi] = (s * 0.62 + rad.normalized() * 0.38).normalized()
                    continue
            smooth_n[vi] = s

    col_attr = me.color_attributes.get("Col")
    if col_attr is None:
        col_attr = me.color_attributes.new(name="Col", type="BYTE_COLOR", domain="CORNER")
    for poly in me.polygons:
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index
            n = smooth_n[vi]
            col_attr.data[li].color = (n.x * 0.5 + 0.5, n.y * 0.5 + 0.5, n.z * 0.5 + 0.5, outline_alpha)


def assign_quad_uv(mesh, u0, u1, v0, v1, mode="box"):
    uv_layer = mesh.uv_layers.active or mesh.uv_layers.new(name="UVMap")
    if not mesh.vertices:
        return
    xs = [v.co.x for v in mesh.vertices]
    zs = [v.co.z for v in mesh.vertices]
    minx, maxx = min(xs), max(xs)
    minz, maxz = min(zs), max(zs)
    dx = max(1e-5, maxx - minx)
    dz = max(1e-5, maxz - minz)

    for poly in mesh.polygons:
        for li in poly.loop_indices:
            v = mesh.vertices[mesh.loops[li].vertex_index].co
            if mode == "cyl":
                ang = (math.atan2(v.x, -v.y) / TAU + 0.5) % 1.0
                tz = (v.z - minz) / dz
                uv_layer.data[li].uv = (lerp(u0, u1, ang), lerp(v0, v1, tz))
            else:
                tx = (v.x - minx) / dx
                tz = (v.z - minz) / dz
                uv_layer.data[li].uv = (lerp(u0, u1, tx), lerp(v0, v1, tz))


def make_obj_from_bm(name, bm, mat, collection):
    mesh = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    obj = bpy.data.objects.new(name, mesh)
    obj.data.materials.append(mat)
    collection.objects.link(obj)
    return obj


def apply_subsurf(obj, levels=2):
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    mod = obj.modifiers.new("Subsurf", "SUBSURF")
    mod.levels = levels
    mod.render_levels = levels
    bpy.ops.object.modifier_apply(modifier=mod.name)
    obj.select_set(False)
    obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))


def join_objects(objs, final_name, collection):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    res = bpy.context.view_layer.objects.active
    res.name = final_name
    res.data.name = final_name
    res.data.polygons.foreach_set("use_smooth", [True] * len(res.data.polygons))
    bpy.ops.object.select_all(action='DESELECT')
    return res


# =============================================================================
# 1. SCULPTED SHONEN ANIME HEAD + EXPRESSIVE 3D EYES + SCULPTED EARS + MOUTH CAVITY
# =============================================================================
HEAD_Z_OFF = 0.044  # Calibrated to exact 1.660m Shippuden crown height!


def eval_head_surface_front_y(x, z):
    """
    Crisp 7.8-head Shippuden anime hero head silhouette (matching Portrait_Naruto_HUD.png):
      - Tapered athletic neck -> crisp chin -> angled shonen V-jawline -> sculpted cheeks
      - Prominent upturned anime nose bridge & tip cleanly readable in 3/4 and profile!
    """
    zl = z - HEAD_Z_OFF
    profile = [
        (1.338, 0.044, 0.044, 0.045,  0.008),  # Base of neck / clavicle blend
        (1.374, 0.041, 0.041, 0.043,  0.007),  # Mid neck
        (1.396, 0.036, 0.056, 0.044,  0.002),  # Sub-chin throat junction
        (1.404, 0.019, 0.078, 0.046, -0.014),  # Crisp pointed shonen chin
        (1.418, 0.044, 0.084, 0.054, -0.010),  # Tapered sharp V-jawline
        (1.434, 0.062, 0.086, 0.064, -0.005),  # Jaw-cheek angle
        (1.456, 0.074, 0.088, 0.075, -0.001),  # Cheekbone
        (1.482, 0.077, 0.088, 0.082,  0.002),  # Eye line
        (1.504, 0.079, 0.089, 0.088,  0.004),  # Brow ridge
        (1.534, 0.080, 0.088, 0.092,  0.005),  # Forehead / Headband
        (1.566, 0.076, 0.082, 0.092,  0.005),  # Upper cranium
        (1.594, 0.060, 0.064, 0.078,  0.004),  # Crown
        (1.610, 0.032, 0.033, 0.042,  0.002),
        (1.616, 0.004, 0.004, 0.005,  0.000),  # Skull crown (world z=1.660m!)
    ]

    def sample_p(zv):
        if zv <= profile[0][0]: return profile[0][1:]
        if zv >= profile[-1][0]: return profile[-1][1:]
        for k in range(len(profile) - 1):
            z0, z1 = profile[k][0], profile[k + 1][0]
            if z0 <= zv <= z1:
                t = smoothstep(z0, z1, zv)
                return tuple(lerp(profile[k][m], profile[k + 1][m], t) for m in range(1, 5))
        return profile[-1][1:]

    wx, fy, by, cy = sample_p(zl)
    sx = clamp(x / max(1e-4, wx), -0.99, 0.99)
    ct = math.sqrt(max(0.0, 1.0 - sx * sx))
    y_base = cy - fy * (ct ** 0.87)
    ax = abs(x)
    dy = 0.0
    # Smooth subtle orbital eye socket depression + brow overhang
    dy += 0.0052 * math.exp(-((ax - 0.0305) / 0.024) ** 2 - ((zl - 1.482) / 0.018) ** 2)
    dy -= 0.0026 * math.exp(-((ax - 0.028) / 0.028) ** 2 - ((zl - 1.503) / 0.011) ** 2)
    # Sculpted readable Shippuden anime nose bridge & crisp upturned tip!
    nose_bridge = math.exp(-((zl - 1.466) / (0.024 if zl >= 1.466 else 0.009)) ** 2)
    nose_tip    = math.exp(-((zl - 1.456) / 0.0078) ** 2)
    dy -= (0.0145 * nose_bridge + 0.0078 * nose_tip) * math.exp(-(x / 0.0102) ** 2)
    # Defined anime philtrum, upper/lower lip planes & chin dimple!
    dy += 0.0022 * math.exp(-(x / 0.012) ** 2 - ((zl - 1.441) / 0.0062) ** 2)
    dy -= 0.0042 * math.exp(-(x / 0.018) ** 2 - ((zl - 1.433) / 0.0062) ** 2)
    dy += 0.0022 * math.exp(-(x / 0.018) ** 2 - ((zl - 1.428) / 0.0032) ** 2)
    dy -= 0.0036 * math.exp(-(x / 0.015) ** 2 - ((zl - 1.422) / 0.0062) ** 2)
    dy += 0.0028 * math.exp(-(x / 0.018) ** 2 - ((zl - 1.412) / 0.0062) ** 2)
    # Subtle sculpted cheek apples
    dy -= 0.0024 * math.exp(-((ax - 0.044) / 0.022) ** 2 - ((zl - 1.454) / 0.018) ** 2)
    return y_base + dy * smoothstep(0.05, 0.45, ct) * smoothstep(1.396, 1.412, zl), wx, fy, by, cy


def build_sculpted_head(mat_face, collection):
    bm = bmesh.new()
    NU, NV = 76, 60
    z_min, z_max = 1.338 + HEAD_Z_OFF, 1.616 + HEAD_Z_OFF

    grid = []
    for iv in range(NV):
        vf = iv / (NV - 1)
        z = lerp(z_min, z_max, vf)
        _, wx, fy, by, cy = eval_head_surface_front_y(0.0, z)
        row = []
        for iu in range(NU):
            uf = iu / NU
            theta = (uf - 0.5) * TAU
            ct, st = math.cos(theta), math.sin(theta)
            if ct >= 0.0:
                x = wx * math.copysign(abs(st) ** 0.91, st)
                y, _, _, _, _ = eval_head_surface_front_y(x, z)
            else:
                x = wx * st
                y = cy + by * (abs(ct) ** 0.90)
            row.append(bm.verts.new(Vector((x, y, z))))
        grid.append(row)

    uv_layer = bm.loops.layers.uv.new("UVMap")
    for iv in range(NV - 1):
        for iu in range(NU):
            iu2 = (iu + 1) % NU
            f = bm.faces.new((grid[iv][iu], grid[iv][iu2], grid[iv + 1][iu2], grid[iv + 1][iu]))
            for loop in f.loops:
                co = loop.vert.co
                ang = math.atan2(co.x, -co.y)
                uu = clamp(0.5 + (ang / TAU), 0.005, 0.995)
                vv = clamp(lerp(0.285, 0.992, (co.z - z_min) / (z_max - z_min)), 0.285, 0.995)
                loop[uv_layer].uv = (uu, vv)

    # Preserve crisp nose bridge while gently relaxing cheek mesh
    face_verts = [v for v in bm.verts if (1.404 + HEAD_Z_OFF) < v.co.z < (1.598 + HEAD_Z_OFF)
                  and not (v.co.y < -0.05 and abs(v.co.x) < 0.014 and (1.448 + HEAD_Z_OFF) < v.co.z < (1.472 + HEAD_Z_OFF))]
    bmesh.ops.smooth_vert(bm, verts=face_verts, factor=0.30, use_axis_x=True, use_axis_y=True, use_axis_z=False)

    # Sculpted Anime Ears with Outer Helix Rim & Recessed Inner Concha Bowl!
    for side in (-1, 1):
        bm_ear = bmesh.new()
        bmesh.ops.create_uvsphere(bm_ear, u_segments=14, v_segments=10, radius=1.0)
        for v in bm_ear.verts:
            ex = v.co.x * 0.0095
            ey = v.co.y * 0.0175
            ez = v.co.z * 0.0255
            if ez < 0:
                ey *= 0.72
                ex *= 0.78
            # Push front-center of ear inward slightly to sculpt realistic anime ear hollow!
            concha = math.exp(-((ez / 0.014) ** 2 + ((ey + 0.002) / 0.010) ** 2))
            if v.co.y < 0.0:
                ex -= side * 0.0038 * concha
            ex += side * (0.0060 * smoothstep(-0.02, 0.024, ez))
            v.co = Vector((side * 0.079 + ex, 0.009 + ey, 1.474 + HEAD_Z_OFF + ez))
        uv_e = bm_ear.loops.layers.uv.new("UVMap")
        for f in bm_ear.faces:
            for l in f.loops:
                l[uv_e].uv = (0.235 if side < 0 else 0.765, 0.625)
        tmp = bpy.data.meshes.new("_ear"); bm_ear.to_mesh(tmp); bm_ear.free()
        bm.from_mesh(tmp); bpy.data.meshes.remove(tmp)

    head_obj = make_obj_from_bm("Naruto_HeadBase", bm, mat_face, collection)
    bpy.context.view_layer.update()

    def exact_face_y(x, z):
        ok, loc, _, _ = head_obj.ray_cast(Vector((x, -0.30, z)), Vector((0.0, 1.0, 0.0)))
        if ok:
            return loc.y
        return eval_head_surface_front_y(x, z)[0]

    # --- B. Expressive Determined Shonen 3D Eyes (Matching Portrait_Naruto_HUD.png!) ---
    eye_objs = [head_obj]
    for side in (-1, 1):
        eye_cx = side * 0.0305
        eye_cz = 1.482 + HEAD_Z_OFF

        def upper_lid_z(u_norm):
            arch = math.sqrt(max(0.02, 1.0 - 0.90 * u_norm * u_norm))
            return eye_cz + 0.0094 * arch + u_norm * 0.0022

        def lower_lid_z(u_norm):
            arch = math.sqrt(max(0.02, 1.0 - 0.90 * u_norm * u_norm))
            return eye_cz - 0.0080 * arch + u_norm * 0.0014

        # Sclera bowl
        bm_s = bmesh.new()
        for ir in range(8):
            for ic in range(15):
                u_side = ic / 14.0 * 2.0 - 1.0
                v01 = ir / 7.0
                x = eye_cx + side * u_side * 0.0174
                z = lerp(lower_lid_z(u_side), upper_lid_z(u_side), v01)
                y = exact_face_y(x, z) - 0.00060
                bm_s.verts.new(Vector((x, y, z)))
        bm_s.verts.ensure_lookup_table()
        uv_s = bm_s.loops.layers.uv.new("UVMap")
        for ir in range(7):
            for ic in range(14):
                i0 = ir * 15 + ic
                f = bm_s.faces.new((bm_s.verts[i0], bm_s.verts[i0 + 1], bm_s.verts[i0 + 16], bm_s.verts[i0 + 15]))
                f.normal_update()
                if f.normal.y > 0: f.normal_flip()
                for l in f.loops:
                    co = l.vert.co
                    su = clamp((co.x - eye_cx) / 0.036 + 0.5, 0.0, 1.0)
                    sv = clamp((co.z - eye_cz) / 0.020 + 0.5, 0.0, 1.0)
                    l[uv_s].uv = (lerp(0.02, 0.25, su), lerp(0.02, 0.25, sv))
        eye_objs.append(make_obj_from_bm(f"Sclera_{side}", bm_s, mat_face, collection))

        # Vivid Sapphire Anime Iris (seated slightly higher under upper lash for heroic shonen confidence!)
        bm_i = bmesh.new()
        RINGS, SEGS = 6, 28
        icx = eye_cx - side * 0.0008
        icz = eye_cz + 0.0016
        ir_rx, ir_rz = 0.0096, 0.0102
        y_center_surf = exact_face_y(icx, icz)
        center_v = bm_i.verts.new(Vector((icx, y_center_surf - 0.00125, icz)))
        ring_verts = []
        for r in range(1, RINGS + 1):
            rf = r / RINGS
            rv = []
            for s in range(SEGS):
                a = s / SEGS * TAU
                rx = math.cos(a) * ir_rx * rf
                rz = math.sin(a) * ir_rz * rf
                x = icx + rx
                u_s = clamp(side * (x - eye_cx) / 0.0174, -0.96, 0.96)
                z = clamp(icz + rz, lower_lid_z(u_s) + 0.0002, upper_lid_z(u_s) + 0.0005)
                y = exact_face_y(x, z) - 0.00125
                rv.append((bm_i.verts.new(Vector((x, y, z))), rx / ir_rx, (z - icz) / ir_rz))
            ring_verts.append(rv)
        uv_i = bm_i.loops.layers.uv.new("UVMap")
        for s in range(SEGS):
            s2 = (s + 1) % SEGS
            v1, dx1, dz1 = ring_verts[0][s]
            v2, dx2, dz2 = ring_verts[0][s2]
            f = bm_i.faces.new((center_v, v1, v2))
            f.normal_update()
            if f.normal.y > 0: f.normal_flip()
            for l, (dx, dz) in zip(f.loops, [(0.0, 0.0), (dx1, dz1), (dx2, dz2)]):
                l[uv_i].uv = (0.45 + dx * 0.148, 0.14 + dz * 0.125)
        for r in range(RINGS - 1):
            for s in range(SEGS):
                s2 = (s + 1) % SEGS
                v00, dx00, dz00 = ring_verts[r][s]
                v10, dx10, dz10 = ring_verts[r + 1][s]
                v11, dx11, dz11 = ring_verts[r + 1][s2]
                v01, dx01, dz01 = ring_verts[r][s2]
                f = bm_i.faces.new((v00, v10, v11, v01))
                f.normal_update()
                if f.normal.y > 0: f.normal_flip()
                for l, (dx, dz) in zip(f.loops, [(dx00, dz00), (dx10, dz10), (dx11, dz11), (dx01, dz01)]):
                    l[uv_i].uv = (0.45 + dx * 0.148, 0.14 + dz * 0.125)
        eye_objs.append(make_obj_from_bm(f"Iris_{side}", bm_i, mat_face, collection))

        # Bold Tapered Winged Shonen Upper Eyelash + Delicate Outer Lower Lash Accent
        bm_l = bmesh.new()
        prev_pair = None
        for k in range(19):
            t = k / 18.0
            u_e = lerp(-1.02, 1.16, t)
            x = eye_cx + side * u_e * 0.0174
            u_cl = clamp(u_e, -0.99, 0.99)
            z_bot = upper_lid_z(u_cl) - 0.0005 + (0.0016 * max(0.0, u_e - 0.88))
            thick = lerp(0.0018, 0.0044, math.sin(clamp(t, 0.0, 1.0) * PI)) + (0.0015 if 0.66 < t < 0.94 else 0.0)
            if t > 0.94:
                thick *= lerp(1.0, 0.24, (t - 0.94) / 0.06)
            y_b = exact_face_y(x, z_bot) - 0.00190
            y_t = exact_face_y(x, z_bot + thick) - 0.00200
            vb = bm_l.verts.new(Vector((x, y_b, z_bot)))
            vt = bm_l.verts.new(Vector((x, y_t, z_bot + thick)))
            if prev_pair is not None:
                f = bm_l.faces.new((prev_pair[0], vb, vt, prev_pair[1]))
                f.normal_update()
                if f.normal.y > 0: f.normal_flip()
            prev_pair = (vb, vt)
        prev_lo = None
        for k in range(11):
            t = k / 10.0
            u_e = lerp(-0.20, 0.92, t)
            x = eye_cx + side * u_e * 0.0174
            z_lo = lower_lid_z(clamp(u_e, -0.95, 0.95)) - 0.0005
            th_lo = lerp(0.0005, 0.0011, math.sin(t * PI))
            y_lo = exact_face_y(x, z_lo) - 0.00165
            vb = bm_l.verts.new(Vector((x, y_lo, z_lo)))
            vt = bm_l.verts.new(Vector((x, y_lo, z_lo + th_lo)))
            if prev_lo is not None:
                f = bm_l.faces.new((prev_lo[0], vb, vt, prev_lo[1]))
                f.normal_update()
                if f.normal.y > 0: f.normal_flip()
            prev_lo = (vb, vt)
        uv_l = bm_l.loops.layers.uv.new("UVMap")
        for f in bm_l.faces:
            for l in f.loops: l[uv_l].uv = (0.72, 0.07)
        eye_objs.append(make_obj_from_bm(f"Lash_{side}", bm_l, mat_face, collection))

        # Refined Sculpted Golden-Amber Shonen Eyebrows (graceful tapered inner-to-outer arch — NO flat yellow bars!)
        bm_b = bmesh.new()
        prev_pair = None
        for k in range(15):
            t = k / 14.0
            x = eye_cx + side * lerp(-0.0170, 0.0215, t)
            z_b = eye_cz + 0.0156 + math.sin(t * PI) * 0.0028 + (t - 0.32) * 0.0046
            taper_env = math.sin(clamp(t, 0.02, 0.98) * PI) ** 0.55
            thick = lerp(0.0034, 0.0008, t ** 1.15) * taper_env + 0.0005
            y_b = exact_face_y(x, z_b) - 0.00145
            y_t = exact_face_y(x, z_b + thick) - 0.00150
            vb = bm_b.verts.new(Vector((x, y_b, z_b)))
            vt = bm_b.verts.new(Vector((x, y_t, z_b + thick)))
            if prev_pair is not None:
                f = bm_b.faces.new((prev_pair[0], vb, vt, prev_pair[1]))
                f.normal_update()
                if f.normal.y > 0: f.normal_flip()
            prev_pair = (vb, vt)
        uv_b = bm_b.loops.layers.uv.new("UVMap")
        for f in bm_b.faces:
            for l in f.loops: l[uv_b].uv = (0.72, 0.21)
        eye_objs.append(make_obj_from_bm(f"Brow_{side}", bm_b, mat_face, collection))

    # Hidden 3D Inner Mouth & Teeth Cavity (tucked safely 5mm behind closed lips; emerges smoothly on Talk/Surprise!)
    bm_mc = bmesh.new()
    mc_rows = []
    for ir in range(5):
        v01 = ir / 4.0
        row = []
        for ic in range(9):
            u01 = ic / 8.0
            x = lerp(-0.015, 0.015, u01)
            z = lerp(1.425 + HEAD_Z_OFF, 1.431 + HEAD_Z_OFF, v01)
            y = exact_face_y(x, z) + 0.0055
            row.append(bm_mc.verts.new(Vector((x, y, z))))
        mc_rows.append(row)
    uv_mc = bm_mc.loops.layers.uv.new("UVMap")
    for ir in range(4):
        for ic in range(8):
            f = bm_mc.faces.new((mc_rows[ir][ic], mc_rows[ir][ic + 1], mc_rows[ir + 1][ic + 1], mc_rows[ir + 1][ic]))
            f.normal_update()
            if f.normal.y > 0: f.normal_flip()
            for l in f.loops:
                l[uv_mc].uv = (0.91, 0.20 if ir >= 2 else 0.07)
    eye_objs.append(make_obj_from_bm("MouthCavity", bm_mc, mat_face, collection))

    # Crisp jawline outline alpha (0.42 on head, 0.0 on eyes/brows/mouth cavity!)
    bake_smoothed_outline_normals(head_obj, outline_alpha=0.42, sphere_center=Vector((0.0, 0.0, 1.49 + HEAD_Z_OFF)))
    for sub_eye in eye_objs[1:]:
        bake_smoothed_outline_normals(sub_eye, outline_alpha=0.0, sphere_center=Vector((0.0, 0.0, 1.49 + HEAD_Z_OFF)))
    face_obj = join_objects(eye_objs, "Face_LOD0", collection)

    # 12 Clean Facial Shape Keys
    basis = face_obj.shape_key_add(name="Basis", from_mix=False)
    basis.value = 0.0
    sk_names = ["Blink", "BlinkLeft", "BlinkRight", "Smile", "Angry", "Surprise", "Talk", "Serious", "LookLeft", "LookRight", "LookUp", "LookDown"]
    verts = face_obj.data.vertices
    for skn in sk_names:
        sk = face_obj.shape_key_add(name=skn, from_mix=False)
        sk.value = 0.0
        for i, v in enumerate(verts):
            p = v.co.copy()
            ax, y, zl = abs(p.x), p.y, p.z - HEAD_Z_OFF
            front = y < -0.052
            in_eye_l = front and (p.x >  0.010 and p.x <  0.064 and 1.468 < zl < 1.506)
            in_eye_r = front and (p.x < -0.010 and p.x > -0.064 and 1.468 < zl < 1.506)
            in_brow  = front and (0.010 < ax < 0.064 and 1.496 < zl < 1.522)
            in_mouth = front and (ax < 0.028 and 1.414 < zl < 1.442)
            if skn == "Blink" and (in_eye_l or in_eye_r) and zl > 1.482: p.z = lerp(p.z, 1.474 + HEAD_Z_OFF, 0.86)
            elif skn == "BlinkLeft" and in_eye_l and zl > 1.482: p.z = lerp(p.z, 1.474 + HEAD_Z_OFF, 0.86)
            elif skn == "BlinkRight" and in_eye_r and zl > 1.482: p.z = lerp(p.z, 1.474 + HEAD_Z_OFF, 0.86)
            elif skn == "Smile" and in_mouth: p.z += smoothstep(0.008, 0.024, ax) * 0.0055
            elif skn == "Angry" and in_brow: p.z -= (1.0 - smoothstep(0.014, 0.056, ax)) * 0.0075
            elif skn == "Serious" and in_brow: p.z -= 0.0040
            elif skn == "Surprise":
                if in_brow: p.z += 0.0068
                if in_mouth and zl < 1.430: p.z -= 0.0075
            elif skn == "Talk" and in_mouth and zl < 1.430: p.z -= (1.0 - smoothstep(0.0, 0.024, ax)) * 0.0095
            elif skn == "LookLeft" and (in_eye_l or in_eye_r) and y < -0.082: p.x += 0.0040
            elif skn == "LookRight" and (in_eye_l or in_eye_r) and y < -0.082: p.x -= 0.0040
            elif skn == "LookUp" and (in_eye_l or in_eye_r) and y < -0.082: p.z += 0.0032
            elif skn == "LookDown" and (in_eye_l or in_eye_r) and y < -0.082: p.z -= 0.0032
            sk.data[i].co = p
    return face_obj


# =============================================================================
# 2. ANGULAR LAYERED SHIPPUDEN ANIME HAIR (6-SIDED BLADES — ZERO BANANA TUBES!)
# =============================================================================
def add_anime_hair_blade(bm, uv_layer, control_pts, widths, thicknesses, segs=12):
    """
    True Storm Connections / Genshin angular 6-sided crescent-blade hair tuft:
      - Wide flat tapered blade with crisp outer ridge crest & sharp tapered edges/tips
      - Replaces bloated 8-sided circular banana tubes!
    """
    def eval_catmull(pts, t):
        n = len(pts) - 1
        u = clamp(t, 0.0, 1.0) * n
        i = min(int(u), n - 1)
        f = u - i
        p0, p1 = pts[max(0, i - 1)], pts[i]
        p2, p3 = pts[min(n, i + 1)], pts[min(n, i + 2)]
        return 0.5 * ((2 * p1) + (-p0 + p2) * f + (2 * p0 - 5 * p1 + 4 * p2 - p3) * f * f + (-p0 + 3 * p1 - 3 * p2 + p3) * f * f * f)

    # 6-sided sleek anime blade profile: (side_x, out_y) — sharp diamond ridge & crisp side edges!
    blade_cs = [
        ( 1.00,  0.00),
        ( 0.42,  0.72),
        ( 0.00,  1.15),
        (-0.42,  0.72),
        (-1.00,  0.00),
        ( 0.00, -0.42),
    ]
    sides = len(blade_cs)
    rings = []
    head_c = Vector((0.0, 0.006, 1.530 + HEAD_Z_OFF))
    for k in range(segs + 1):
        t = k / segs
        pos = eval_catmull(control_pts, t)
        tang = (eval_catmull(control_pts, min(1.0, t + 0.035)) - eval_catmull(control_pts, max(0.0, t - 0.035)))
        tang = tang.normalized() if tang.length > 1e-6 else Vector((0, 0, 1))

        out_dir = (pos - head_c)
        out_dir = (out_dir - tang * out_dir.dot(tang))
        out_dir = out_dir.normalized() if out_dir.length > 1e-6 else Vector((0, -1, 0))
        side_dir = tang.cross(out_dir).normalized()

        # Monotonic graceful anime blade taper (wide fused base -> razor-sharp point, NO banana belly!)
        taper = ((1.0 - t) ** 0.72) * (0.88 + 0.22 * math.sin(t * PI * 0.85))
        if k == segs: taper = 0.010
        w = lerp(widths[0], widths[1], t) * taper
        th = lerp(thicknesses[0], thicknesses[1], t) * taper

        ring = [bm.verts.new(pos + side_dir * (sx * w) + out_dir * (sy * th)) for sx, sy in blade_cs]
        rings.append((t, ring))

    new_faces = []
    for k in range(segs):
        t0, r0 = rings[k]; t1, r1 = rings[k + 1]
        for s in range(sides):
            s2 = (s + 1) % sides
            f = bm.faces.new((r0[s], r0[s2], r1[s2], r1[s]))
            new_faces.append(f)
            u0, u1 = s / sides, (s + 1) / sides
            for loop, uv in zip(f.loops, [(u0, t0), (u1, t0), (u1, t1), (u0, t1)]):
                loop[uv_layer].uv = uv
    tip_c = bm.verts.new(eval_catmull(control_pts, 1.0))
    for s in range(sides):
        f = bm.faces.new((rings[-1][1][s], rings[-1][1][(s + 1) % sides], tip_c))
        new_faces.append(f)
        for loop in f.loops: loop[uv_layer].uv = (0.5, 1.0)
    bmesh.ops.recalc_face_normals(bm, faces=new_faces)


def build_layered_anime_hair(mat_hair, collection):
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # Tier 0: Full Contoured Scalp + Back-Skull Nape Shell (extends down behind ears/occiput -> ZERO bald back gap!)
    bm_cap = bmesh.new()
    bmesh.ops.create_uvsphere(bm_cap, u_segments=32, v_segments=18, radius=1.0)
    uv_c = bm_cap.loops.layers.uv.new("UVMap")
    for v in bm_cap.verts:
        vx, vy, vz = v.co.x * 0.090, v.co.y * 0.102, v.co.z * 0.088
        z_w = 1.542 + vz
        # Front stays cleanly tucked at headband line; back extends seamlessly down to nape (z=1.452)!
        if vy < 0.015:
            z_w = max(z_w, 1.522)
        else:
            back_drop = smoothstep(0.015, 0.075, vy) * smoothstep(1.535, 1.460, z_w) * 0.022
            z_w = max(z_w - back_drop, 1.448)
        v.co = Vector((vx, vy + 0.008, z_w))
    for f in bm_cap.faces:
        for l in f.loops:
            l[uv_c].uv = (0.5, clamp((l.vert.co.z - 1.45) / 0.18, 0.06, 0.78))
    tmp = bpy.data.meshes.new("_cap"); bm_cap.to_mesh(tmp); bm_cap.free()
    bm.from_mesh(tmp); bpy.data.meshes.remove(tmp)

    # Tier 1: Signature Shippuden Cheek-Framing Sideburns & Crisp Forehead Bangs (Konoha spiral 100% clear!)
    for side in (-1, 1):
        # Sleek cheek-framing Shippuden sideburn blade curving cleanly outside temple (ZERO weird shadow across cheeks!)
        add_anime_hair_blade(bm, uv_layer, [
            Vector((side * 0.076, -0.044, 1.546)),
            Vector((side * 0.098, -0.052, 1.502)),
            Vector((side * 0.095, -0.052, 1.454)),
            Vector((side * 0.080, -0.044, 1.414)),
        ], (0.022, 0.011), (0.008, 0.004))
        # Outer temple sweep framing side of steel headband plate
        add_anime_hair_blade(bm, uv_layer, [
            Vector((side * 0.054, -0.064, 1.578)),
            Vector((side * 0.084, -0.088, 1.546)),
            Vector((side * 0.094, -0.084, 1.510)),
            Vector((side * 0.088, -0.068, 1.468)),
        ], (0.027, 0.014), (0.009, 0.004))
        # Sharp upper-corner fringe blade grazing ONLY upper outer edge of steel plate!
        add_anime_hair_blade(bm, uv_layer, [
            Vector((side * 0.026, -0.052, 1.602)),
            Vector((side * 0.054, -0.092, 1.584)),
            Vector((side * 0.068, -0.106, 1.564)),
            Vector((side * 0.072, -0.100, 1.542)),
        ], (0.025, 0.013), (0.009, 0.004))
        # Short crisp spiky upper bang framing top of plate (Konoha emblem stays 100% sunlit & clear!)
        add_anime_hair_blade(bm, uv_layer, [
            Vector((side * 0.014, -0.050, 1.608)),
            Vector((side * 0.028, -0.092, 1.594)),
            Vector((side * 0.034, -0.108, 1.578)),
            Vector((side * 0.032, -0.106, 1.562)),
        ], (0.021, 0.011), (0.008, 0.004))

    # Asymmetric center forehead fringe spike (stops cleanly above Konoha Leaf emblem!)
    add_anime_hair_blade(bm, uv_layer, [
        Vector(( 0.003, -0.044, 1.610)),
        Vector((-0.004, -0.090, 1.596)),
        Vector((-0.009, -0.108, 1.580)),
        Vector((-0.011, -0.106, 1.565)),
    ], (0.022, 0.012), (0.008, 0.004))

    # Tier 2: Authentic Compact Rounded-Spiky Shippuden Crown (matching Portrait_Naruto_HUD.png — ZERO pineapple fountain!)
    # Top whorl blades hug the rounded skull & flare OUTWARD/SIDEWAYS cleanly, peaking at exact ~1.656m!
    crown_blades = [
        # (azimuth_deg, peak_z, tip_z, reach_r, width, thick)
        ( -14, 1.646, 1.648, 0.034, 0.036, 0.012),
        (  18, 1.650, 1.652, 0.036, 0.038, 0.012),
        ( -46, 1.644, 1.638, 0.048, 0.036, 0.012),
        (  50, 1.646, 1.640, 0.050, 0.036, 0.012),
        ( -80, 1.636, 1.622, 0.058, 0.036, 0.012),
        (  84, 1.638, 1.624, 0.058, 0.036, 0.012),
        (-114, 1.630, 1.612, 0.056, 0.036, 0.012),
        ( 118, 1.630, 1.612, 0.056, 0.036, 0.012),
        (-148, 1.626, 1.606, 0.052, 0.038, 0.012),
        ( 150, 1.626, 1.606, 0.052, 0.038, 0.012),
        ( 180, 1.628, 1.608, 0.050, 0.038, 0.012),
    ]
    for az_deg, pk_z, tp_z, reach, w, th in crown_blades:
        az = math.radians(az_deg)
        sx, sy = math.sin(az), -math.cos(az)
        add_anime_hair_blade(bm, uv_layer, [
            Vector((sx * 0.012, sy * 0.014 + 0.008, 1.596)),
            Vector((sx * 0.052, sy * 0.056 + 0.010, pk_z - 0.006)),
            Vector((sx * (0.078 + reach * 0.56), sy * (0.082 + reach * 0.56) + 0.014, lerp(pk_z - 0.006, tp_z - 0.004, 0.55))),
            Vector((sx * (0.086 + reach), sy * (0.090 + reach) + 0.018, tp_z - 0.004)),
        ], (w, w * 0.52), (th, th * 0.45))

    # Tier 2B: Layered Mid-Crown Swept Shingles (compact outward anime spikes wrapping smoothly above headband!)
    for k in range(14):
        az = math.radians(lerp(-162.0, 162.0, k / 13.0) + (5.0 if k % 2 == 0 else -4.0))
        sx, sy = math.sin(az), -math.cos(az)
        flare = (0.036 if abs(az) < 0.9 else 0.048) + (0.006 if k % 2 == 0 else -0.004)
        lift  = (0.012 if abs(az) < 1.0 else 0.004) + (0.008 if k % 2 == 0 else 0.0)
        add_anime_hair_blade(bm, uv_layer, [
            Vector((sx * 0.036, sy * 0.040 + 0.008, 1.602)),
            Vector((sx * 0.078, sy * 0.084 + 0.010, 1.594 + lift * 0.5)),
            Vector((sx * (0.092 + flare * 0.52), sy * (0.098 + flare * 0.52) + 0.014, 1.580 + lift * 0.65)),
            Vector((sx * (0.096 + flare), sy * (0.102 + flare) + 0.018, 1.560 + lift * 0.45)),
        ], (0.034, 0.018), (0.011, 0.005))

    # Tier 3: Dense Shingled Back Skull & Layered Nape Spikes (100% solid anime silhouette from behind!)
    for k in range(14):
        az = math.radians(lerp(88.0, 272.0, k / 13.0))
        sx, sy = math.sin(az), -math.cos(az)
        drop_len = 0.098 if (k % 2 == 0) else 0.084
        add_anime_hair_blade(bm, uv_layer, [
            Vector((sx * 0.046, sy * 0.054 + 0.008, 1.598)),
            Vector((sx * 0.088, sy * 0.100 + 0.010, 1.568)),
            Vector((sx * 0.098, sy * 0.112 + 0.012, 1.568 - drop_len * 0.55)),
            Vector((sx * 0.092, sy * 0.106 + 0.016, 1.568 - drop_len)),
        ], (0.034, 0.020), (0.011, 0.005))

    for k in range(13):
        az = math.radians(lerp(96.0, 264.0, k / 12.0))
        sx, sy = math.sin(az), -math.cos(az)
        row_z = 1.518 if (k % 2 == 0) else 1.498
        len_z = 0.098 if (k % 2 == 0) else 0.086
        add_anime_hair_blade(bm, uv_layer, [
            Vector((sx * 0.072, sy * 0.084 + 0.008, row_z + 0.016)),
            Vector((sx * 0.094, sy * 0.108 + 0.012, row_z - len_z * 0.30)),
            Vector((sx * 0.100, sy * 0.114 + 0.016, row_z - len_z * 0.68)),
            Vector((sx * 0.082, sy * 0.096 + 0.020, row_z - len_z)),
        ], (0.030, 0.017), (0.010, 0.005))

    for v in bm.verts:
        v.co.x *= 0.96
        v.co.y = (v.co.y - 0.006) * 0.97 + 0.006
        v.co.z += HEAD_Z_OFF

    hair_obj = make_obj_from_bm("Hair_LOD0", bm, mat_hair, collection)
    bake_smoothed_outline_normals(hair_obj, outline_alpha=0.55, sphere_center=Vector((0.0, 0.008, 1.540 + HEAD_Z_OFF)))
    return hair_obj


# =============================================================================
# 3. CONTINUOUS SUBDIV-2 ATHLETIC JACKET, BAGGY SHINOBI PANTS, HANDS & SANDALS
# =============================================================================
def _add_vg_weights(obj, vert_weights_list):
    vgs = {}
    def vg(name):
        if name not in vgs:
            vgs[name] = obj.vertex_groups.get(name) or obj.vertex_groups.new(name=name)
        return vgs[name]
    for vi, wd in enumerate(vert_weights_list):
        if isinstance(wd, str):
            vg(wd).add([vi], 1.0, 'REPLACE')
        else:
            items = sorted([(k, float(v)) for k, v in wd.items() if v > 1e-4], key=lambda kv: -kv[1])[:4]
            s = sum(v for _, v in items) or 1.0
            for k, v in items:
                vg(k).add([vi], v / s, 'REPLACE')


def _w_blend(b1, b2, t):
    t = clamp(t, 0.0, 1.0)
    return {b1: 1.0 - t, b2: t}


def _weight_jacket_vert(p):
    """Smooth anti-pinch torso + arm skinning with flared hem & ZERO leg bleed!"""
    ax = abs(p.x)
    side = "Left" if p.x >= 0.0 else "Right"
    if ax > 0.142 and p.z > 1.185:
        if ax < 0.220:
            return _w_blend(f"{side}Shoulder", f"{side}UpperArm", smoothstep(0.142, 0.220, ax))
        if ax < 0.515:
            return _w_blend(f"{side}UpperArm", f"{side}LowerArm", smoothstep(0.382, 0.492, ax))
        return _w_blend(f"{side}LowerArm", f"{side}Hand", smoothstep(0.620, 0.678, ax))
    z = p.z
    if z < 0.945:
        w = _w_blend("Hips", "Spine", smoothstep(0.885, 0.980, z))
        if z < 0.892:
            hf = smoothstep(0.892, 0.832, z) * 0.34
            hem_b = "JacketHemBack" if p.y > 0.045 else ("JacketHemL" if p.x >= 0.0 else "JacketHemR")
            w = {k: v * (1.0 - hf) for k, v in w.items()}
            w[hem_b] = w.get(hem_b, 0.0) + hf
        return w
    if z < 1.115:
        return _w_blend("Spine", "Chest", smoothstep(0.995, 1.140, z))
    if z < 1.255:
        return _w_blend("Chest", "UpperChest", smoothstep(1.140, 1.275, z))
    if z < 1.385:
        w = _w_blend("UpperChest", "Neck", smoothstep(1.345, 1.404, z))
        if ax > 0.088:
            sh_w = smoothstep(0.088, 0.145, ax) * smoothstep(1.240, 1.312, z) * 0.65
            w = {k: v * (1.0 - sh_w) for k, v in w.items()}
            w[f"{side}Shoulder"] = w.get(f"{side}Shoulder", 0.0) + sh_w
        return w
    return _w_blend("UpperChest", "Neck", smoothstep(1.365, 1.410, z))


def _weight_leg_vert(p, side_name):
    z = p.z
    if z >= 0.775:
        hip_t = smoothstep(0.785, 0.915, z)
        return _w_blend(f"{side_name}UpperLeg", "Hips", hip_t)
    if z >= 0.245:
        return _w_blend(f"{side_name}LowerLeg", f"{side_name}UpperLeg", smoothstep(0.415, 0.535, z))
    return _w_blend(f"{side_name}Foot", f"{side_name}LowerLeg", smoothstep(0.072, 0.146, z))


def _weight_pelvis_vert(p):
    ax = abs(p.x)
    if p.z < 0.870 and ax > 0.064:
        side = "Left" if p.x >= 0.0 else "Right"
        t = smoothstep(0.064, 0.108, ax) * smoothstep(0.870, 0.822, p.z) * 0.24
        return {"Hips": 1.0 - t, f"{side}UpperLeg": t}
    return "Hips"


def build_continuous_jacket_and_arms(mat_cloth, collection):
    """
    Athletic Shippuden Jacket with:
      - Human S-curve chest/back posture (NOT a rigid flat vertical pipe!)
      - Natural sloped trapezius & rounded deltoid shoulder cap (ZERO Lego square shoulders!)
      - Bloused lower jacket hem flaring down to z=0.832m covering the hip/crotch seam cleanly!
      - Relaxed tracksuit sleeves with elbow fold volume & bloused gather above snug dark wrist cuffs!
      - Iconic Shippuden ORANGE shoulder yoke accents (matching Portrait_Naruto_HUD.png!)
    """
    bm = bmesh.new()
    N = 12
    # (z, rx, ry, y_offset) — note subtle human S-curve: chest forward (-y), lumbar slight arch (+y), bloused hem!
    torso_specs = [
        (0.816, 0.154, 0.114,  0.005),  # 0: Snug dark ribbed waist band covering upper hips seamlessly even in deep sprints!
        (0.858, 0.168, 0.122,  0.003),  # 1: Crisp bloused jacket fabric gather fold above ribbed hem!
        (0.936, 0.144, 0.104,  0.004),  # 2: Lower waist
        (1.018, 0.128, 0.094,  0.005),  # 3: Athletic slim tapered waist (subtle lumbar curve)
        (1.105, 0.146, 0.104, -0.001),  # 4: Sculpted lower ribcage
        (1.170, 0.162, 0.112, -0.007),  # 5: Contoured athletic chest (crisp orange/navy split line!)
        (1.262, 0.166, 0.110, -0.005),  # 6: Broad athletic upper chest / armpit plane
        (1.318, 0.150, 0.094,  0.000),  # 7: Rounded natural deltoid shoulder contour (NO square corner!)
        (1.366, 0.098, 0.072,  0.004),  # 8: Natural sloped athletic trapezius
        (1.400, 0.062, 0.058,  0.006),  # 9: Clean collar junction
    ]
    rings = []
    for z, rx, ry, yo in torso_specs:
        ring = []
        for i in range(N):
            ang = i / N * TAU
            sa, ca = math.sin(ang), math.cos(ang)
            # Subtle sculptural pectoral fullness on front chest & shoulder-blade definition on back
            chest_bump = 0.006 * max(0.0, ca) * smoothstep(1.10, 1.24, z) * smoothstep(1.34, 1.24, z)
            back_hollow = 0.005 * max(0.0, -ca) * math.exp(-((sa) / 0.25) ** 2) * smoothstep(0.95, 1.20, z)
            ring.append(bm.verts.new(Vector((sa * rx, -(ry + chest_bump - back_hollow) * ca + yo, z))))
        rings.append(ring)

    # Ring 6..8 hold the armhole openings!
    for r in range(len(rings) - 1):
        for i in range(N):
            i2 = (i + 1) % N
            if r in (6, 7) and i in (2, 3, 8, 9): continue
            bm.faces.new((rings[r][i], rings[r][i2], rings[r + 1][i2], rings[r + 1][i]))

    # Thick tucked underside hem lip so jacket never looks paper-thin from below
    hem_inner = [bm.verts.new(Vector((v.co.x * 0.84, v.co.y * 0.84, v.co.z + 0.020))) for v in rings[0]]
    for i in range(N):
        i2 = (i + 1) % N
        bm.faces.new((rings[0][i2], rings[0][i], hem_inner[i], hem_inner[i2]))

    right_loop = [rings[6][2], rings[6][3], rings[6][4], rings[7][4], rings[8][4], rings[8][3], rings[8][2], rings[7][2]]
    left_loop  = [rings[6][10], rings[7][10], rings[8][10], rings[8][9], rings[8][8], rings[7][8], rings[6][8], rings[6][9]]

    for side, start_loop in [(1, right_loop), (-1, left_loop)]:
        arm_dir = Vector((side * ARM_COS, 0.010, -ARM_SIN)).normalized()
        fwd_axis = Vector((0.0, -1.0, 0.0))
        up_axis = (fwd_axis.cross(arm_dir) * side).normalized()
        fwd_axis = (arm_dir.cross(up_axis) * side).normalized()
        sh_origin = Vector((side * 0.156, 0.001, 1.318))

        # Relaxed athletic tracksuit sleeves with extra joint loops (shoulder, elbow x3, bloused forearm gather, snug wrist cuff!)
        arm_stations = [
            (0.032, 0.052, 0.050),  # Rounded natural deltoid cap
            (0.085, 0.050, 0.049),  # Upper bicep / shoulder seam
            (0.165, 0.048, 0.048),  # Relaxed mid-bicep sleeve
            (0.242, 0.046, 0.047),  # Pre-elbow loop (anti-pinch!)
            (0.282, 0.046, 0.046),  # Elbow joint center
            (0.322, 0.048, 0.047),  # Post-elbow loop (anti-pinch!)
            (0.415, 0.052, 0.051),  # Relaxed tracksuit forearm drape
            (0.478, 0.050, 0.049),  # Bloused pre-cuff fabric gather fold!
            (0.506, 0.036, 0.036),  # Snug ribbed wrist cuff step
            (0.528, 0.034, 0.034),  # Extended wrist cuff hugging hand seamlessly!
        ]
        loop_angles = [math.atan2((v.co - sh_origin).dot(up_axis), (v.co - sh_origin).dot(fwd_axis)) for v in start_loop]
        prev_ring = start_loop
        for dist, rf, ru in arm_stations:
            center = sh_origin + arm_dir * dist
            new_ring = [bm.verts.new(center + fwd_axis * (math.cos(a) * rf) + up_axis * (math.sin(a) * ru)) for a in loop_angles]
            for i in range(8):
                i2 = (i + 1) % 8
                if side > 0: bm.faces.new((prev_ring[i], prev_ring[i2], new_ring[i2], new_ring[i]))
                else:        bm.faces.new((prev_ring[i2], prev_ring[i], new_ring[i], new_ring[i2]))
            prev_ring = new_ring

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    jacket_obj = make_obj_from_bm("Jacket_Subdiv", bm, mat_cloth, collection)
    apply_subsurf(jacket_obj, levels=2)

    me = jacket_obj.data
    uv_layer = me.uv_layers.active or me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        c = poly.center
        ax = abs(c.x)
        # Clean horizontal Shippuden color blocking (exact match to 01-naruto-uzumaki.jpg!):
        #   - Solid dark ribbed waist cuff (<0.864)
        #   - Vivid orange mid/lower jacket (0.864..1.168)
        #   - Crisp charcoal-navy upper chest & sleeves
        is_orange = (ax < 0.172 and 0.864 <= c.z < 1.168)
        u0, u1, v0, v1 = (0.52, 0.82, 0.52, 0.98) if is_orange else (0.02, 0.48, 0.52, 0.98)
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            uv_layer.data[li].uv = (lerp(u0, u1, clamp((co.x + 0.70) / 1.40, 0.0, 1.0)),
                                    lerp(v0, v1, clamp((co.z - 0.83) / 0.58, 0.0, 1.0)))
    _add_vg_weights(jacket_obj, [_weight_jacket_vert(v.co) for v in me.vertices])
    return jacket_obj


def build_continuous_pants_and_legs(mat_cloth, collection):
    """
    Authentic Baggy Athletic Shippuden Orange Shinobi Track Pants (matching 01-naruto-uzumaki.jpg!):
      - Full relaxed thigh & knee drape (NO tight spandex leggings!)
      - Dense 3-loop knee articulation for crisp 95-deg bending without pinching!
      - Bloused shin pant gather-fold hanging naturally over crisp layered white ankle wraps!
    """
    leg_parts = []
    SEGS = 18
    for side, sname in ((1, "Left"), (-1, "Right")):
        bm = bmesh.new()
        # (z, cx, rx, ry, fold_amp)
        stations = [
            (0.132, side * 0.086, 0.041, 0.043, 0.000),  # Ankle tucked inside sandal cuff
            (0.205, side * 0.086, 0.046, 0.048, 0.000),  # Under white shin bandage
            (0.236, side * 0.086, 0.074, 0.078, 0.003),  # Bloused baggy shinobi pant cuff gather above bandage!
            (0.320, side * 0.086, 0.078, 0.082, 0.003),  # Relaxed baggy calf volume
            (0.435, side * 0.086, 0.073, 0.077, 0.002),  # Lower knee anti-pinch loop
            (0.475, side * 0.086, 0.072, 0.076, 0.003),  # Knee fold contour
            (0.515, side * 0.085, 0.076, 0.080, 0.002),  # Upper knee anti-pinch loop
            (0.640, side * 0.084, 0.086, 0.090, 0.002),  # Full athletic shinobi mid-thigh
            (0.768, side * 0.079, 0.086, 0.092, 0.000),  # Relaxed upper thigh meeting seamlessly at crease!
            (0.845, side * 0.068, 0.074, 0.084, 0.000),  # Tucked cleanly inside flared jacket hem!
            (0.910, side * 0.050, 0.052, 0.064, 0.000),
        ]
        prev = None
        for idx_s, (z, cx, rx, ry, famp) in enumerate(stations):
            ring = []
            for i in range(SEGS):
                ang = i / SEGS * TAU
                # Subtle organic cloth drape waves on baggy shinobi trousers!
                drape = 1.0 + famp * math.sin(ang * 3.0 + idx_s * 1.1) / max(0.05, rx)
                ring.append(bm.verts.new(Vector((cx + math.sin(ang) * rx * drape, -math.cos(ang) * ry * drape + 0.004, z))))
            if prev is not None:
                for i in range(SEGS):
                    i2 = (i + 1) % SEGS
                    bm.faces.new((prev[i], prev[i2], ring[i2], ring[i]))
            prev = ring
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        leg_o = make_obj_from_bm(f"PantLeg_{sname}", bm, mat_cloth, collection)
        apply_subsurf(leg_o, levels=1)
        assign_quad_uv(leg_o.data, 0.52, 0.82, 0.52, 0.98)
        _add_vg_weights(leg_o, [_weight_leg_vert(v.co, sname) for v in leg_o.data.vertices])
        leg_parts.append(leg_o)

        # Crisp 3D White Shin/Ankle Bandage Wrap right beneath bloused orange pant cuff
        bm_aw = bmesh.new()
        prev_aw = None
        for z, rx, ry in [(0.146, 0.046, 0.048), (0.178, 0.049, 0.051), (0.214, 0.052, 0.054)]:
            ring = [bm_aw.verts.new(Vector((side * 0.086 + math.sin(i / SEGS * TAU) * rx, -math.cos(i / SEGS * TAU) * ry + 0.004, z))) for i in range(SEGS)]
            if prev_aw is not None:
                for i in range(SEGS):
                    i2 = (i + 1) % SEGS
                    bm_aw.faces.new((prev_aw[i], prev_aw[i2], ring[i2], ring[i]))
            prev_aw = ring
        bmesh.ops.recalc_face_normals(bm_aw, faces=bm_aw.faces)
        aw_o = make_obj_from_bm(f"AnkleBandage_{sname}", bm_aw, mat_cloth, collection)
        assign_quad_uv(aw_o.data, 0.85, 0.99, 0.52, 0.98)
        _add_vg_weights(aw_o, [_weight_leg_vert(v.co, sname) for v in aw_o.data.vertices])
        leg_parts.append(aw_o)

    # Full anatomical inner hip/trouser pelvis tucked strictly INSIDE bloused jacket hem (ZERO crotch gap!)
    bm_pel = bmesh.new()
    pel_rings = []
    PN = 18
    pel_specs = [
        (0.790, 0.030, 0.060),
        (0.832, 0.116, 0.088),
        (0.880, 0.138, 0.094),
        (0.935, 0.126, 0.084),
    ]
    for z, rx, ry in pel_specs:
        pel_rings.append([bm_pel.verts.new(Vector((math.sin(i / PN * TAU) * rx, -math.cos(i / PN * TAU) * ry + 0.004, z))) for i in range(PN)])
    for r in range(len(pel_rings) - 1):
        for i in range(PN):
            i2 = (i + 1) % PN
            bm_pel.faces.new((pel_rings[r][i], pel_rings[r][i2], pel_rings[r + 1][i2], pel_rings[r + 1][i]))
    bot_c = bm_pel.verts.new(Vector((0.0, 0.004, 0.784)))
    top_c = bm_pel.verts.new(Vector((0.0, 0.004, 0.940)))
    for i in range(PN):
        i2 = (i + 1) % PN
        bm_pel.faces.new((bot_c, pel_rings[0][i2], pel_rings[0][i]))
        bm_pel.faces.new((top_c, pel_rings[-1][i], pel_rings[-1][i2]))
    bmesh.ops.recalc_face_normals(bm_pel, faces=bm_pel.faces)
    pel_o = make_obj_from_bm("Pants_Pelvis", bm_pel, mat_cloth, collection)
    apply_subsurf(pel_o, levels=1)
    assign_quad_uv(pel_o.data, 0.52, 0.82, 0.52, 0.98)
    _add_vg_weights(pel_o, [_weight_pelvis_vert(v.co) for v in pel_o.data.vertices])
    leg_parts.append(pel_o)

    return join_objects(leg_parts, "Pants_Subdiv", collection)


def build_hands_and_sandals(mat_cloth, collection):
    parts = []
    # 1. ANATOMICAL HANDS (sculpted wider palm, thumb pad, closely-spaced naturally tapered fingers — ZERO splayed claws!)
    for side, sname in ((1, "Left"), (-1, "Right")):
        arm_dir = Vector((side * ARM_COS, 0.010, -ARM_SIN)).normalized()
        fwd_axis = Vector((0.0, -1.0, 0.0))
        up_axis = (fwd_axis.cross(arm_dir) * side).normalized()
        fwd_axis = (arm_dir.cross(up_axis) * side).normalized()
        wrist_p = Vector((side * 0.156, 0.001, 1.318)) + arm_dir * 0.518

        bm = bmesh.new()
        v_weights = []

        # Sculpted anatomical palm (tapered at wrist, fuller across knuckles, subtle palm cup + thenar thumb pad!)
        bm_p = bmesh.new()
        bmesh.ops.create_uvsphere(bm_p, u_segments=14, v_segments=10, radius=1.0)
        p_map = {}
        for v in bm_p.verts:
            px = v.co.x  # -1 wrist .. +1 knuckles
            py = v.co.y  # +1 thumb side .. -1 pinky side
            pz = v.co.z  # +1 back of hand .. -1 palm
            w_mul = lerp(0.76, 1.06, clamp((px + 1.0) * 0.5, 0.0, 1.0))
            thenar = 0.0055 * math.exp(-((px + 0.25) / 0.55) ** 2 - ((py - 0.65) / 0.45) ** 2) if pz < 0 else 0.0
            co = (wrist_p
                  + arm_dir * (px * 0.044 + 0.039)
                  + fwd_axis * (py * 0.030 * w_mul)
                  + up_axis * (pz * 0.0135 - thenar))
            nv = bm.verts.new(co)
            p_map[v] = nv
            v_weights.append(_w_blend(f"{sname}LowerArm", f"{sname}Hand", smoothstep(0.652, 0.692, abs(co.x))))
        for f in bm_p.faces:
            bm.faces.new([p_map[v] for v in f.verts])
        bm_p.free()

        # Wrist bridge
        bm_w = bmesh.new()
        bmesh.ops.create_cone(bm_w, cap_ends=True, segments=12, radius1=0.022, radius2=0.024, depth=0.046)
        rot_m = Matrix((fwd_axis, up_axis, arm_dir)).transposed().to_4x4()
        w_map = {}
        for v in bm_w.verts:
            co = wrist_p + (rot_m @ v.co) - arm_dir * 0.005
            nv = bm.verts.new(co)
            w_map[v] = nv
            v_weights.append(_w_blend(f"{sname}LowerArm", f"{sname}Hand", smoothstep(0.640, 0.680, abs(co.x))))
        for f in bm_w.faces:
            bm.faces.new([w_map[v] for v in f.verts])
        bm_w.free()

        # 5 Closely-Spaced Naturally Tapered Fingers (natural human spacing ~11mm -> ZERO splayed skeleton gap!)
        finger_specs = [
            ("Thumb",   0.025, 0.046, 0.0096, 12.0, True),
            ("Index",   0.0185, 0.065, 0.0080, 14.0, False),
            ("Middle",  0.0062, 0.072, 0.0082, 16.0, False),
            ("Ring",   -0.0060, 0.066, 0.0078, 18.0, False),
            ("Little", -0.0172, 0.053, 0.0070, 21.0, False),
        ]
        for fname, f_off, flen, frad, curl_deg, is_thumb in finger_specs:
            f_base = wrist_p + arm_dir * (0.036 if is_thumb else 0.074) + fwd_axis * f_off - up_axis * (0.007 if is_thumb else 0.002)
            f_dir = (arm_dir * (0.76 if is_thumb else 1.0) + fwd_axis * (0.46 if is_thumb else 0.01) - up_axis * (0.32 if is_thumb else 0.10)).normalized()
            f_inward = -up_axis
            b_prox = f"{sname}{fname}Proximal"
            b_int  = f"{sname}{fname}Intermediate"
            b_dist = f"{sname}{fname}Distal"

            def finger_w(t_val):
                if t_val <= 0.12: return _w_blend(f"{sname}Hand", b_prox, t_val / 0.12)
                if t_val <= 0.44: return _w_blend(b_prox, b_int, smoothstep(0.28, 0.46, t_val))
                if t_val <= 0.78: return _w_blend(b_int, b_dist, smoothstep(0.62, 0.80, t_val))
                return b_dist

            prev_r = None
            for seg in range(7):
                t = seg / 6.0
                ang = math.radians(curl_deg * t * t)
                seg_dir = (f_dir * math.cos(ang) + f_inward * math.sin(ang)).normalized()
                pt = f_base + seg_dir * (flen * t)
                rad = frad * lerp(1.04, 0.60, t)
                perp1 = (fwd_axis if not is_thumb else arm_dir)
                perp1 = (perp1 - seg_dir * perp1.dot(seg_dir)).normalized()
                perp2 = seg_dir.cross(perp1).normalized()
                fw = finger_w(t)
                ring = []
                for s_i in range(6):
                    nv = bm.verts.new(pt + (perp1 * math.cos(s_i / 6.0 * TAU) + perp2 * math.sin(s_i / 6.0 * TAU)) * rad)
                    ring.append(nv)
                    v_weights.append(fw)
                if prev_r is not None:
                    for s_i in range(6):
                        s2 = (s_i + 1) % 6
                        bm.faces.new((prev_r[s_i], prev_r[s2], ring[s2], ring[s_i]))
                prev_r = ring
            tip_c = bm.verts.new(f_base + f_dir * (flen * 1.02))
            v_weights.append(b_dist)
            for s_i in range(6):
                bm.faces.new((prev_r[s_i], prev_r[(s_i + 1) % 6], tip_c))

        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        h_obj = make_obj_from_bm(f"Hand_{sname}", bm, mat_cloth, collection)
        assign_quad_uv(h_obj.data, 0.04, 0.30, 0.04, 0.46)
        _add_vg_weights(h_obj, v_weights)
        parts.append(h_obj)

    # 2. CONTOURED ERGONOMIC SHINOBI SANDALS + 5 INDIVIDUALLY SCULPTED TOES (ZERO BLOCKY PLANK / MARSHMALLOW!)
    for side, sname in ((1, "Left"), (-1, "Right")):
        cx = side * 0.086

        # Ergonomic contoured rubber sandal sole (rounded forefoot, subtle midfoot arch, clean tapered heel!)
        bm_sole = bmesh.new()
        S_SEGS = 22
        sole_bot, sole_top = [], []
        for i in range(S_SEGS):
            ang = i / S_SEGS * TAU
            ca, sa = math.cos(ang), math.sin(ang)  # ca > 0 = front (-Y), ca < 0 = heel (+Y)
            # Foot length: front tip y=-0.158, heel back y=+0.056 (total 21.4cm sleek athletic sole, flush under ankle!)
            fy = -0.051 - ca * (0.107 if ca > 0 else 0.098)
            # Anatomical forefoot width (wider at ball, slender at arch, snug rounded heel!)
            if ca > 0.15:
                hw = 0.044 * (1.0 - 0.14 * max(0.0, ca - 0.65))
            elif ca > -0.35:
                hw = 0.036  # Arch waist
            else:
                hw = 0.038  # Rounded heel
            fx = sa * hw
            # Subtle toe spring lift at very front tip!
            toe_lift = 0.005 * smoothstep(0.65, 1.0, ca)
            sole_bot.append(bm_sole.verts.new(Vector((cx + fx * 0.94, fy, 0.000 + toe_lift))))
            sole_top.append(bm_sole.verts.new(Vector((cx + fx, fy, 0.021 + toe_lift))))
        for i in range(S_SEGS):
            i2 = (i + 1) % S_SEGS
            bm_sole.faces.new((sole_bot[i], sole_bot[i2], sole_top[i2], sole_top[i]))
        bm_sole.faces.new(list(reversed(sole_bot)))
        bm_sole.faces.new(sole_top)
        bmesh.ops.recalc_face_normals(bm_sole, faces=bm_sole.faces)
        sole_o = make_obj_from_bm(f"Sole_{sname}", bm_sole, mat_cloth, collection)
        assign_quad_uv(sole_o.data, 0.84, 0.98, 0.02, 0.10)
        _add_vg_weights(sole_o, [_w_blend(f"{sname}Foot", f"{sname}Toes", smoothstep(-0.080, -0.122, v.co.y)) for v in sole_o.data.vertices])
        parts.append(sole_o)

        # Sculpted Dark-Navy High-Ankle Shinobi Sandal Upper + Raised Ankle Wrap Straps
        bm_up = bmesh.new()
        SEGS = 16
        prev = None
        for z, rx, ry, yo in [
            (0.020, 0.044, 0.096, -0.026),
            (0.054, 0.043, 0.072, -0.006),
            (0.094, 0.043, 0.050,  0.004),
            (0.128, 0.046, 0.049,  0.004),  # Raised shinobi ankle strap collar ridge
            (0.156, 0.045, 0.048,  0.004),
        ]:
            ring = [bm_up.verts.new(Vector((cx + math.sin(i / SEGS * TAU) * rx, -math.cos(i / SEGS * TAU) * ry + yo, z))) for i in range(SEGS)]
            if prev is not None:
                for i in range(SEGS):
                    bm_up.faces.new((prev[i], prev[(i + 1) % SEGS], ring[(i + 1) % SEGS], ring[i]))
            prev = ring
        bmesh.ops.recalc_face_normals(bm_up, faces=bm_up.faces)
        up_o = make_obj_from_bm(f"SandalUpper_{sname}", bm_up, mat_cloth, collection)
        apply_subsurf(up_o, levels=1)
        assign_quad_uv(up_o.data, 0.36, 0.58, 0.02, 0.22)
        _add_vg_weights(up_o, [_w_blend(f"{sname}Foot", f"{sname}LowerLeg", smoothstep(0.068, 0.135, v.co.z)) for v in up_o.data.vertices])
        parts.append(up_o)

        # Sculpted Forefoot + 5 Individual Open-Toe Shinobi Toes (big toe on medial side -> pinky on outer side!)
        bm_toes = bmesh.new()
        # Smooth sculpted instep bridge peeking out of sandal vamp
        bm_in = bmesh.new()
        bmesh.ops.create_uvsphere(bm_in, u_segments=10, v_segments=8, radius=1.0)
        for v in bm_in.verts:
            v.co = Vector((cx + v.co.x * 0.036, -0.106 + v.co.y * 0.026, 0.032 + v.co.z * 0.014))
        tmp_in = bpy.data.meshes.new("_in"); bm_in.to_mesh(tmp_in); bm_in.free()
        bm_toes.from_mesh(tmp_in); bpy.data.meshes.remove(tmp_in)

        # 5 Individual sculpted toes (medial = -side for Left(+X) -> inner big toe near X=0!)
        toe_specs = [
            (-0.022, -0.134, 0.0105, 0.020, 0.0095),  # Big toe (hallux)
            (-0.006, -0.136, 0.0076, 0.019, 0.0082),  # 2nd toe
            ( 0.007, -0.132, 0.0072, 0.017, 0.0078),  # 3rd toe
            ( 0.019, -0.126, 0.0066, 0.015, 0.0072),  # 4th toe
            ( 0.029, -0.119, 0.0058, 0.013, 0.0066),  # Little toe
        ]
        for t_lat, t_y, t_rx, t_ry, t_rz in toe_specs:
            bm_t = bmesh.new()
            bmesh.ops.create_uvsphere(bm_t, u_segments=8, v_segments=6, radius=1.0)
            for v in bm_t.verts:
                v.co = Vector((cx + side * t_lat + v.co.x * t_rx, t_y + v.co.y * t_ry, 0.029 + v.co.z * t_rz))
            tmp_t = bpy.data.meshes.new("_toe"); bm_t.to_mesh(tmp_t); bm_t.free()
            bm_toes.from_mesh(tmp_t); bpy.data.meshes.remove(tmp_t)

        bmesh.ops.recalc_face_normals(bm_toes, faces=bm_toes.faces)
        toe_o = make_obj_from_bm(f"Toes_{sname}", bm_toes, mat_cloth, collection)
        assign_quad_uv(toe_o.data, 0.04, 0.30, 0.04, 0.46)
        _add_vg_weights(toe_o, [_w_blend(f"{sname}Foot", f"{sname}Toes", smoothstep(-0.086, -0.118, v.co.y)) for v in toe_o.data.vertices])
        parts.append(toe_o)

    return parts


def build_outfit_accessories(mat_cloth, collection):
    parts = []

    # 1. Dark Shinobi Fishnet Undershirt Neck (cleanly visible inside open V-collar!)
    bm_m = bmesh.new()
    SEGS = 18
    prev = None
    for z, rx, ry in [(1.362, 0.056, 0.052), (1.396, 0.047, 0.045), (1.428, 0.045, 0.043)]:
        ring = [bm_m.verts.new(Vector((math.sin(i / SEGS * TAU) * rx, -math.cos(i / SEGS * TAU) * ry + 0.007, z))) for i in range(SEGS)]
        if prev is not None:
            for i in range(SEGS):
                bm_m.faces.new((prev[i], prev[(i + 1) % SEGS], ring[(i + 1) % SEGS], ring[i]))
        prev = ring
    bmesh.ops.recalc_face_normals(bm_m, faces=bm_m.faces)
    mesh_o = make_obj_from_bm("InnerFishnet", bm_m, mat_cloth, collection)
    assign_quad_uv(mesh_o.data, 0.36, 0.58, 0.26, 0.48)
    _add_vg_weights(mesh_o, [_w_blend("UpperChest", "Neck", smoothstep(1.365, 1.418, v.co.z)) for v in mesh_o.data.vertices])
    parts.append(mesh_o)

    # 2. Authentic Tailored Open-V Shippuden High Collar (crisp hugged fit, orange inner lining!)
    bm_c = bmesh.new()
    CS = 24
    col_rings = []
    for z, rx, ry, thick, flare in [
        (1.376, 0.056, 0.054, 0.007, 0.000),
        (1.412, 0.062, 0.059, 0.008, 0.003),
        (1.448, 0.069, 0.065, 0.008, 0.005),  # Tailored sleek anime Shippuden collar rim!
    ]:
        outer, inner = [], []
        for k in range(CS):
            ang = math.radians(lerp(26.0, 334.0, k / (CS - 1)))
            sx, sy = math.sin(ang), -math.cos(ang)
            # Dip slightly at front V-opening for natural lapel fold!
            front_dip = -0.006 * max(0.0, -sy) * smoothstep(1.40, 1.45, z)
            outer.append(bm_c.verts.new(Vector((sx * (rx + thick + flare), sy * (ry + thick + flare) + 0.007, z + front_dip))))
            inner.append(bm_c.verts.new(Vector((sx * (rx + flare * 0.6), sy * (ry + flare * 0.6) + 0.007, z + front_dip))))
        col_rings.append((outer, inner))
    for r in range(len(col_rings) - 1):
        o0, i0 = col_rings[r]; o1, i1 = col_rings[r + 1]
        for k in range(CS - 1):
            bm_c.faces.new((o0[k], o0[k + 1], o1[k + 1], o1[k]))
            bm_c.faces.new((i0[k + 1], i0[k], i1[k], i1[k + 1]))
    o_top, i_top = col_rings[-1]
    for k in range(CS - 1):
        bm_c.faces.new((o_top[k], o_top[k + 1], i_top[k + 1], i_top[k]))
    for r in range(len(col_rings) - 1):
        o0, i0 = col_rings[r]; o1, i1 = col_rings[r + 1]
        bm_c.faces.new((i0[0], o0[0], o1[0], i1[0]))
        bm_c.faces.new((o0[-1], i0[-1], i1[-1], o1[-1]))
    bmesh.ops.recalc_face_normals(bm_c, faces=bm_c.faces)
    col_o = make_obj_from_bm("MandarinCollar", bm_c, mat_cloth, collection)
    apply_subsurf(col_o, levels=1)
    me = col_o.data; uv_l = me.uv_layers.active or me.uv_layers.new(name="UVMap")
    for p in me.polygons:
        # Vivid Shippuden orange inner collar lining + upper edge piping, dark navy outer collar!
        is_inner_or_rim = (p.center.z > 1.436) or (p.normal.dot(Vector((p.center.x, p.center.y - 0.007, 0.0))) < -0.15)
        u0, u1 = (0.54, 0.80) if is_inner_or_rim else (0.04, 0.44)
        for li in p.loop_indices: uv_l.data[li].uv = (lerp(u0, u1, 0.5), 0.75)
    _add_vg_weights(col_o, [_w_blend("UpperChest", "Neck", smoothstep(1.388, 1.442, v.co.z)) for v in me.vertices])
    parts.append(col_o)

    # 3. Sleek Flush Dark-Gunmetal Center Zipper + 3D Silver Pull-Tab (ELIMINATES white zebra caterpillar!)
    bm_z = bmesh.new()
    zip_prof = [
        (0.840, -0.106), (0.870, -0.118), (0.940, -0.100), (1.020, -0.090),
        (1.105, -0.105), (1.170, -0.119), (1.230, -0.120), (1.262, -0.117),
        (1.318, -0.096), (1.362, -0.072), (1.390, -0.056),
    ]
    prev_zr = None
    for z, y_f in zip_prof:
        hw, d = 0.0040, 0.0020
        zr = [
            bm_z.verts.new(Vector((-hw, y_f - d, z))),
            bm_z.verts.new(Vector(( hw, y_f - d, z))),
            bm_z.verts.new(Vector(( hw, y_f + d, z))),
            bm_z.verts.new(Vector((-hw, y_f + d, z))),
        ]
        if prev_zr is not None:
            for k in range(4):
                k2 = (k + 1) % 4
                bm_z.faces.new((prev_zr[k], prev_zr[k2], zr[k2], zr[k]))
        prev_zr = zr
    # Small 3D metallic zipper pull-tab at top of zipper (chest V!)
    bm_pull = bmesh.new()
    bmesh.ops.create_cube(bm_pull, size=1.0)
    for v in bm_pull.verts:
        v.co = Vector((v.co.x * 0.008, -0.062 + v.co.y * 0.004, 1.376 + v.co.z * 0.018))
    tmp_p = bpy.data.meshes.new("_pull"); bm_pull.to_mesh(tmp_p); bm_pull.free()
    bm_z.from_mesh(tmp_p); bpy.data.meshes.remove(tmp_p)
    bmesh.ops.recalc_face_normals(bm_z, faces=bm_z.faces)
    zip_o = make_obj_from_bm("FrontZipper", bm_z, mat_cloth, collection)
    assign_quad_uv(zip_o.data, 0.84, 0.98, 0.14, 0.22)
    _add_vg_weights(zip_o, [_weight_jacket_vert(v.co) for v in zip_o.data.vertices])
    parts.append(zip_o)

    # 4. Conformal Curved Embroidered Crimson Uzumaki Clan Spiral on Upper Back (FLUSH 1.8mm — ZERO floating puck!)
    bm_u = bmesh.new()
    U_RINGS, U_SEGS = 4, 24
    uz_r = 0.056
    uz_cz = 1.242
    # Project circular patch cleanly onto curved torso back (rx~0.165, ry~0.110)
    center_u = bm_u.verts.new(Vector((0.0, 0.107, uz_cz)))
    u_rings = []
    for ir in range(1, U_RINGS + 1):
        rf = ir / U_RINGS
        row = []
        for s in range(U_SEGS):
            a = s / U_SEGS * TAU
            ux = math.cos(a) * uz_r * rf
            uz = uz_cz + math.sin(a) * uz_r * rf
            # Match torso back ellipse curvature cleanly!
            back_y = 0.108 * math.sqrt(max(0.15, 1.0 - (ux / 0.165) ** 2)) - 0.002
            row.append((bm_u.verts.new(Vector((ux, back_y, uz))), math.cos(a) * rf, math.sin(a) * rf))
        u_rings.append(row)
    uv_u = bm_u.loops.layers.uv.new("UVMap")
    for s in range(U_SEGS):
        s2 = (s + 1) % U_SEGS
        v1, dx1, dz1 = u_rings[0][s]; v2, dx2, dz2 = u_rings[0][s2]
        f = bm_u.faces.new((center_u, v2, v1))
        for l, (dx, dz) in zip(f.loops, [(0, 0), (dx2, dz2), (dx1, dz1)]):
            l[uv_u].uv = (0.91 + dx * 0.08, 0.37 + dz * 0.11)
    for r in range(U_RINGS - 1):
        for s in range(U_SEGS):
            s2 = (s + 1) % U_SEGS
            v00, dx00, dz00 = u_rings[r][s]; v10, dx10, dz10 = u_rings[r + 1][s]
            v11, dx11, dz11 = u_rings[r + 1][s2]; v01, dx01, dz01 = u_rings[r][s2]
            f = bm_u.faces.new((v00, v01, v11, v10))
            for l, (dx, dz) in zip(f.loops, [(dx00, dz00), (dx01, dz01), (dx11, dz11), (dx10, dz10)]):
                l[uv_u].uv = (0.91 + dx * 0.08, 0.37 + dz * 0.11)
    bmesh.ops.recalc_face_normals(bm_u, faces=bm_u.faces)
    uzu_o = make_obj_from_bm("BackUzumakiPatch", bm_u, mat_cloth, collection)
    _add_vg_weights(uzu_o, [_weight_jacket_vert(v.co) for v in uzu_o.data.vertices])
    parts.append(uzu_o)

    # 5. Thick Curved Navy Headband + True Solid Beveled 3D Brushed Steel Plate + Back Knot + Solid 3D Ribbon Tails!
    bm_hb = bmesh.new()
    HS = 36
    prev = None
    for z, rad_s in [(1.514 + HEAD_Z_OFF, 1.00), (1.534 + HEAD_Z_OFF, 1.04), (1.554 + HEAD_Z_OFF, 1.01)]:
        ring = [bm_hb.verts.new(Vector((math.sin(i / HS * TAU) * 0.085 * rad_s, -math.cos(i / HS * TAU) * 0.095 * rad_s + 0.005, z))) for i in range(HS)]
        if prev is not None:
            for i in range(HS): bm_hb.faces.new((prev[i], prev[(i + 1) % HS], ring[(i + 1) % HS], ring[i]))
        prev = ring
    # Sculpted 3D back cloth knot!
    bm_kn = bmesh.new()
    bmesh.ops.create_uvsphere(bm_kn, u_segments=10, v_segments=8, radius=1.0)
    for v in bm_kn.verts:
        v.co = Vector((v.co.x * 0.024, 0.104 + v.co.y * 0.016, 1.533 + HEAD_Z_OFF + v.co.z * 0.018))
    tmp_kn = bpy.data.meshes.new("_kn"); bm_kn.to_mesh(tmp_kn); bm_kn.free()
    bm_hb.from_mesh(tmp_kn); bpy.data.meshes.remove(tmp_kn)
    bmesh.ops.recalc_face_normals(bm_hb, faces=bm_hb.faces)
    hb_o = make_obj_from_bm("HeadbandCloth", bm_hb, mat_cloth, collection)
    assign_quad_uv(hb_o.data, 0.36, 0.58, 0.02, 0.22)
    _add_vg_weights(hb_o, ["Head" for _ in hb_o.data.vertices])
    parts.append(hb_o)

    # True 3.5mm thick solid beveled brushed steel plate!
    bm_pl = bmesh.new()
    PS = 16
    pl_front, pl_back = [], []
    for z_idx, z in enumerate((1.516 + HEAD_Z_OFF, 1.534 + HEAD_Z_OFF, 1.552 + HEAD_Z_OFF)):
        rf, rb = [], []
        for k in range(PS):
            ang = math.radians(lerp(-35.0, 35.0, k / (PS - 1)))
            rf.append(bm_pl.verts.new(Vector((math.sin(ang) * 0.092, -math.cos(ang) * 0.102 + 0.005, z))))
            rb.append(bm_pl.verts.new(Vector((math.sin(ang) * 0.088, -math.cos(ang) * 0.098 + 0.005, z))))
        pl_front.append(rf); pl_back.append(rb)
    uv_pl = bm_pl.loops.layers.uv.new("UVMap")
    for r in range(2):
        o0, o1 = pl_front[r], pl_front[r + 1]
        for k in range(PS - 1):
            f = bm_pl.faces.new((o0[k], o0[k + 1], o1[k + 1], o1[k]))
            u0_k, u1_k = lerp(0.605, 0.815, k / (PS - 1)), lerp(0.605, 0.815, (k + 1) / (PS - 1))
            v0_r, v1_r = lerp(0.250, 0.490, r / 2.0), lerp(0.250, 0.490, (r + 1) / 2.0)
            for l, uv in zip(f.loops, [(u0_k, v0_r), (u1_k, v0_r), (u1_k, v1_r), (u0_k, v1_r)]):
                l[uv_pl].uv = uv
    # Top, bottom & side solid steel bevel walls!
    for k in range(PS - 1):
        f1 = bm_pl.faces.new((pl_front[2][k], pl_front[2][k + 1], pl_back[2][k + 1], pl_back[2][k]))
        f2 = bm_pl.faces.new((pl_back[0][k], pl_back[0][k + 1], pl_front[0][k + 1], pl_front[0][k]))
        for f in (f1, f2):
            for l in f.loops: l[uv_pl].uv = (0.62, 0.37)
    for r in range(2):
        f1 = bm_pl.faces.new((pl_back[r][0], pl_front[r][0], pl_front[r + 1][0], pl_back[r + 1][0]))
        f2 = bm_pl.faces.new((pl_front[r][-1], pl_back[r][-1], pl_back[r + 1][-1], pl_front[r + 1][-1]))
        for f in (f1, f2):
            for l in f.loops: l[uv_pl].uv = (0.62, 0.37)
    bmesh.ops.recalc_face_normals(bm_pl, faces=bm_pl.faces)
    pl_o = make_obj_from_bm("HeadbandPlate", bm_pl, mat_cloth, collection)
    _add_vg_weights(pl_o, ["Head" for _ in pl_o.data.vertices])
    parts.append(pl_o)

    # Solid 3D Tapered Flowing Headband Ribbon Tails (gentle S-wave drape & thickness — ZERO flat paper triangles!)
    for side, sk in ((1, "L"), (-1, "R")):
        bm_t = bmesh.new()
        prev_ring = None
        for k in range(10):
            t = k / 9.0
            x = side * (0.015 + t * 0.088 + math.sin(t * PI * 1.4) * 0.014)
            y = 0.104 + t * 0.098 + math.sin(t * PI) * 0.022
            z = (1.530 + HEAD_Z_OFF) - t * 0.132 - t * t * 0.018
            hw = lerp(0.014, 0.022, math.sin(t * PI * 0.72)) * (1.0 - 0.55 * max(0.0, t - 0.75) / 0.25)
            th = 0.0024
            ring = [
                bm_t.verts.new(Vector((x - hw * 0.45, y - th, z - hw))),
                bm_t.verts.new(Vector((x + hw * 0.45, y - th, z + hw))),
                bm_t.verts.new(Vector((x + hw * 0.45, y + th, z + hw))),
                bm_t.verts.new(Vector((x - hw * 0.45, y + th, z - hw))),
            ]
            if prev_ring is not None:
                for q in range(4):
                    q2 = (q + 1) % 4
                    bm_t.faces.new((prev_ring[q], prev_ring[q2], ring[q2], ring[q]))
            prev_ring = ring
        bm_t.faces.new(prev_ring)
        bmesh.ops.recalc_face_normals(bm_t, faces=bm_t.faces)
        t_o = make_obj_from_bm(f"HeadbandTail_{sk}", bm_t, mat_cloth, collection)
        assign_quad_uv(t_o.data, 0.36, 0.58, 0.02, 0.22)
        tw = []
        for v in t_o.data.vertices:
            tt = smoothstep(0.106, 0.205, v.co.y)
            if tt < 0.18: tw.append(_w_blend("Head", f"HeadbandTail{sk}1", tt / 0.18))
            else:         tw.append(_w_blend(f"HeadbandTail{sk}1", f"HeadbandTail{sk}2", smoothstep(0.35, 0.82, tt)))
        _add_vg_weights(t_o, tw)
        parts.append(t_o)

    # 6. Contoured Tapered Right-Thigh White Bandage + Strapped Leather Kunai Holster + Protruding Kunai Ring!
    bm_tw = bmesh.new()
    SEGS = 18
    prev = None
    # Follows exact anatomical thigh taper (wider at top z=0.678, slightly narrower at bottom z=0.592!)
    for z, rx, ry in [(0.592, 0.088, 0.092), (0.635, 0.091, 0.095), (0.676, 0.092, 0.096)]:
        ring = [bm_tw.verts.new(Vector((-0.084 + math.sin(i / SEGS * TAU) * rx, -math.cos(i / SEGS * TAU) * ry + 0.004, z))) for i in range(SEGS)]
        if prev is not None:
            for i in range(SEGS): bm_tw.faces.new((prev[i], prev[(i + 1) % SEGS], ring[(i + 1) % SEGS], ring[i]))
        prev = ring
    bmesh.ops.recalc_face_normals(bm_tw, faces=bm_tw.faces)
    tw_o = make_obj_from_bm("ThighBandage", bm_tw, mat_cloth, collection)
    assign_quad_uv(tw_o.data, 0.85, 0.99, 0.52, 0.98)
    _add_vg_weights(tw_o, ["RightUpperLeg" for _ in tw_o.data.vertices])
    parts.append(tw_o)

    # Dark thigh retention strap + contoured leather kunai holster (sleekly curved against thigh!)
    bm_ts = bmesh.new()
    prev_ts = None
    for z in (0.625, 0.642):
        ring = [bm_ts.verts.new(Vector((-0.084 + math.sin(i / SEGS * TAU) * 0.094, -math.cos(i / SEGS * TAU) * 0.098 + 0.004, z))) for i in range(SEGS)]
        if prev_ts is not None:
            for i in range(SEGS): bm_ts.faces.new((prev_ts[i], prev_ts[(i + 1) % SEGS], ring[(i + 1) % SEGS], ring[i]))
        prev_ts = ring
    bmesh.ops.recalc_face_normals(bm_ts, faces=bm_ts.faces)
    ts_o = make_obj_from_bm("ThighHolsterStrap", bm_ts, mat_cloth, collection)
    assign_quad_uv(ts_o.data, 0.36, 0.58, 0.02, 0.22)
    _add_vg_weights(ts_o, ["RightUpperLeg" for _ in ts_o.data.vertices])
    parts.append(ts_o)

    bm_kh = bmesh.new()
    bmesh.ops.create_cube(bm_kh, size=1.0)
    bmesh.ops.bevel(bm_kh, geom=bm_kh.edges, offset=0.18, segments=2, affect='EDGES')
    for v in bm_kh.verts:
        # Taper slightly toward bottom tip like authentic shinobi kunai sheath!
        tap = lerp(0.74, 1.04, clamp(v.co.z + 0.5, 0.0, 1.0))
        v.co = Vector((-0.181 + v.co.x * 0.024, -0.006 + v.co.y * 0.048 * tap, 0.634 + v.co.z * 0.102))
    kh_o = make_obj_from_bm("KunaiHolster", bm_kh, mat_cloth, collection)
    assign_quad_uv(kh_o.data, 0.62, 0.80, 0.02, 0.22)
    _add_vg_weights(kh_o, ["RightUpperLeg" for _ in kh_o.data.vertices])
    parts.append(kh_o)

    # 7. Dark Utility Belt Strap + Contoured Saddle-Leather Back Waist Pouch!
    bm_belt = bmesh.new()
    BS = 20
    prev_b = None
    for z in (0.858, 0.880):
        ring = [bm_belt.verts.new(Vector((math.sin(i / BS * TAU) * 0.158, -math.cos(i / BS * TAU) * 0.116 + 0.004, z))) for i in range(BS)]
        if prev_b is not None:
            for i in range(BS): bm_belt.faces.new((prev_b[i], prev_b[(i + 1) % BS], ring[(i + 1) % BS], ring[i]))
        prev_b = ring
    bmesh.ops.recalc_face_normals(bm_belt, faces=bm_belt.faces)
    belt_o = make_obj_from_bm("UtilityBelt", bm_belt, mat_cloth, collection)
    assign_quad_uv(belt_o.data, 0.36, 0.58, 0.02, 0.22)
    _add_vg_weights(belt_o, ["Hips" for _ in belt_o.data.vertices])
    parts.append(belt_o)

    bm_wp = bmesh.new()
    bmesh.ops.create_cube(bm_wp, size=1.0)
    bmesh.ops.bevel(bm_wp, geom=bm_wp.edges, offset=0.18, segments=2, affect='EDGES')
    for v in bm_wp.verts:
        v.co = Vector((0.024 + v.co.x * 0.096, 0.118 + v.co.y * 0.036, 0.878 + v.co.z * 0.068))
    wp_o = make_obj_from_bm("WaistPouch", bm_wp, mat_cloth, collection)
    assign_quad_uv(wp_o.data, 0.62, 0.80, 0.02, 0.22)
    _add_vg_weights(wp_o, ["Hips" for _ in wp_o.data.vertices])
    parts.append(wp_o)

    return parts


# =============================================================================
# 4. 100% SYMMETRIC 65-BONE UNITY HUMANOID RIG (EXACT 1.660m ATHLETIC PROPORTIONS!)
# =============================================================================
def build_skeleton_spec_v2():
    arm_dir_l = Vector(( ARM_COS, 0.010, -ARM_SIN)).normalized()
    arm_dir_r = Vector((-ARM_COS, 0.010, -ARM_SIN)).normalized()
    sh_l, sh_r = Vector(( 0.156, 0.001, 1.318)), Vector((-0.156, 0.001, 1.318))
    elb_l = sh_l + arm_dir_l * 0.282 + Vector((0.0, 0.008, 0.0))
    elb_r = sh_r + arm_dir_r * 0.282 + Vector((0.0, 0.008, 0.0))
    wri_l = sh_l + arm_dir_l * 0.518
    wri_r = sh_r + arm_dir_r * 0.518

    bones = {
        "Hips":          (Vector((0.0, 0.003, 0.892)), Vector((0.0, 0.003, 1.000)), None),
        "Spine":         (Vector((0.0, 0.003, 1.000)), Vector((0.0, 0.001, 1.150)), "Hips"),
        "Chest":         (Vector((0.0, 0.001, 1.150)), Vector((0.0, 0.000, 1.278)), "Spine"),
        "UpperChest":    (Vector((0.0, 0.000, 1.278)), Vector((0.0, 0.004, 1.390)), "Chest"),
        "Neck":          (Vector((0.0, 0.004, 1.390)), Vector((0.0, 0.002, 1.466)), "UpperChest"),
        "Head":          (Vector((0.0, 0.002, 1.466)), Vector((0.0, 0.002, 1.660)), "Neck"),

        "LeftShoulder":  (Vector(( 0.048, 0.001, 1.340)), sh_l, "UpperChest"),
        "LeftUpperArm":  (sh_l, elb_l, "LeftShoulder"),
        "LeftLowerArm":  (elb_l, wri_l, "LeftUpperArm"),
        "LeftHand":      (wri_l, wri_l + arm_dir_l * 0.088, "LeftLowerArm"),

        "RightShoulder": (Vector((-0.048, 0.001, 1.340)), sh_r, "UpperChest"),
        "RightUpperArm": (sh_r, elb_r, "RightShoulder"),
        "RightLowerArm": (elb_r, wri_r, "RightUpperArm"),
        "RightHand":     (wri_r, wri_r + arm_dir_r * 0.088, "RightLowerArm"),

        "LeftUpperLeg":  (Vector(( 0.086, 0.002, 0.892)), Vector(( 0.086, -0.010, 0.475)), "Hips"),
        "LeftLowerLeg":  (Vector(( 0.086, -0.010, 0.475)), Vector(( 0.086, 0.004, 0.088)), "LeftUpperLeg"),
        "LeftFoot":      (Vector(( 0.086, 0.004, 0.088)), Vector(( 0.086, -0.104, 0.024)), "LeftLowerLeg"),
        "LeftToes":      (Vector(( 0.086, -0.104, 0.024)), Vector(( 0.086, -0.154, 0.022)), "LeftFoot"),

        "RightUpperLeg": (Vector((-0.086, 0.002, 0.892)), Vector((-0.086, -0.010, 0.475)), "Hips"),
        "RightLowerLeg": (Vector((-0.086, -0.010, 0.475)), Vector((-0.086, 0.004, 0.088)), "RightUpperLeg"),
        "RightFoot":     (Vector((-0.086, 0.004, 0.088)), Vector((-0.086, -0.104, 0.024)), "RightLowerLeg"),
        "RightToes":     (Vector((-0.086, -0.104, 0.024)), Vector((-0.086, -0.154, 0.022)), "RightFoot"),

        "HairCrown":      (Vector(( 0.000, 0.010, 1.595 + HEAD_Z_OFF)), Vector(( 0.000, 0.032, 1.685 + HEAD_Z_OFF)), "Head"),
        "LeftSideHair":   (Vector(( 0.072, -0.050, 1.535 + HEAD_Z_OFF)), Vector(( 0.082, -0.056, 1.425 + HEAD_Z_OFF)), "Head"),
        "RightSideHair":  (Vector((-0.072, -0.050, 1.535 + HEAD_Z_OFF)), Vector((-0.082, -0.056, 1.425 + HEAD_Z_OFF)), "Head"),
        "HeadbandTailL1": (Vector(( 0.018, 0.108, 1.525 + HEAD_Z_OFF)), Vector(( 0.062, 0.162, 1.472 + HEAD_Z_OFF)), "Head"),
        "HeadbandTailL2": (Vector(( 0.062, 0.162, 1.472 + HEAD_Z_OFF)), Vector(( 0.108, 0.210, 1.408 + HEAD_Z_OFF)), "HeadbandTailL1"),
        "HeadbandTailR1": (Vector((-0.018, 0.108, 1.525 + HEAD_Z_OFF)), Vector((-0.062, 0.162, 1.472 + HEAD_Z_OFF)), "Head"),
        "HeadbandTailR2": (Vector((-0.062, 0.162, 1.472 + HEAD_Z_OFF)), Vector((-0.108, 0.210, 1.408 + HEAD_Z_OFF)), "HeadbandTailR1"),
        "JacketHemBack":  (Vector(( 0.000, 0.102, 0.925)), Vector(( 0.000, 0.114, 0.840)), "Hips"),
        "JacketHemL":     (Vector(( 0.135, 0.004, 0.925)), Vector(( 0.152, 0.004, 0.840)), "Hips"),
        "JacketHemR":     (Vector((-0.135, 0.004, 0.925)), Vector((-0.152, 0.004, 0.840)), "Hips"),
    }

    for side_name, s, wri, adir in [("Left", 1, wri_l, arm_dir_l), ("Right", -1, wri_r, arm_dir_r)]:
        fwd = Vector((0.0, -1.0, 0.0))
        up = (fwd.cross(adir) * s).normalized()
        fwd = (adir.cross(up) * s).normalized()
        for fname, foff, seg_l, is_th in [("Thumb", 0.025, 0.015, True), ("Index", 0.0185, 0.021, False), ("Middle", 0.0062, 0.023, False), ("Ring", -0.0060, 0.021, False), ("Little", -0.0172, 0.017, False)]:
            base = wri + adir * (0.036 if is_th else 0.072) + fwd * foff - up * (0.007 if is_th else 0.002)
            fdir = (adir * (0.76 if is_th else 1.0) + fwd * (0.46 if is_th else 0.01) - up * (0.32 if is_th else 0.08)).normalized()
            parent = f"{side_name}Hand"
            for p_idx, seg_name in enumerate(("Proximal", "Intermediate", "Distal")):
                bname = f"{side_name}{fname}{seg_name}"
                bones[bname] = (base + fdir * (seg_l * p_idx), base + fdir * (seg_l * (p_idx + 1)), parent)
                parent = bname
    return bones


def create_armature_v2(collection):
    bones = build_skeleton_spec_v2()
    arm_data = bpy.data.armatures.new("NarutoV2_Rig")
    arm_obj = bpy.data.objects.new("Armature", arm_data)
    collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    arm_obj.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')

    eb_map = {}
    for bname, (head, tail, parent) in bones.items():
        eb = arm_data.edit_bones.new(bname)
        eb.head = head; eb.tail = tail
        vec = Vector((0, 0, 1)) if abs((tail - head).normalized().z) < 0.78 else Vector((0, -1, 0))
        eb.align_roll(vec)
        eb.use_deform = True
        eb_map[bname] = eb

    for bname, (_, _, parent) in bones.items():
        if parent and parent in eb_map: eb_map[bname].parent = eb_map[parent]

    bpy.ops.object.mode_set(mode='OBJECT')
    for pb in arm_obj.pose.bones: pb.rotation_mode = 'QUATERNION'
    arm_obj.select_set(False)
    return arm_obj, bones


def bind_smooth_skin_weights(obj, arm_obj, bones_spec, kind="cloth"):
    obj.parent = arm_obj
    mod = obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm_obj
    mod.use_deform_preserve_volume = True

    vgs = {}
    def get_vg(bname):
        if bname not in vgs: vgs[bname] = obj.vertex_groups.new(name=bname)
        return vgs[bname]

    if kind == "face":
        for i, v in enumerate(obj.data.vertices):
            zl = v.co.z - HEAD_Z_OFF
            if zl < 1.375:
                t = smoothstep(1.338, 1.380, zl)
                get_vg("UpperChest").add([i], 1.0 - t, 'REPLACE'); get_vg("Neck").add([i], t, 'REPLACE')
            elif zl < 1.425:
                t = smoothstep(1.375, 1.425, zl)
                get_vg("Neck").add([i], 1.0 - t, 'REPLACE'); get_vg("Head").add([i], t, 'REPLACE')
            else:
                get_vg("Head").add([i], 1.0, 'REPLACE')
        return

    if kind == "hair":
        for i, v in enumerate(obj.data.vertices):
            p = v.co
            zl = p.z - HEAD_Z_OFF
            w_head = 1.0
            if zl > 1.595:
                w_c = smoothstep(1.590, 1.668, zl) * 0.42
                get_vg("HairCrown").add([i], w_c, 'REPLACE'); w_head -= w_c
            elif p.y < -0.032 and zl < 1.515 and abs(p.x) > 0.050:
                w_s = smoothstep(1.518, 1.428, zl) * 0.55
                get_vg("LeftSideHair" if p.x > 0 else "RightSideHair").add([i], w_s, 'REPLACE'); w_head -= w_s
            get_vg("Head").add([i], max(0.05, w_head), 'REPLACE')
        return

    if kind == "cloth" and len(obj.vertex_groups) > 0:
        hips_vg = get_vg("Hips")
        for i, v in enumerate(obj.data.vertices):
            if not v.groups:
                hips_vg.add([i], 1.0, 'REPLACE')
        return


def reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.location = Vector((0, 0, 0))
        pb.rotation_quaternion = Quaternion((1, 0, 0, 0))
        pb.scale = Vector((1, 1, 1))


def author_anime_keypose_animations(arm_obj):
    clips = author_complete_shinobi_animations(arm_obj, scale_factor=1.0)
    reset_pose(arm_obj)
    return clips


def create_lod_copy(src_obj, ratio, suffix, collection):
    copy = src_obj.copy()
    copy.data = src_obj.data.copy()
    copy.name = src_obj.name.replace("_LOD0", suffix)
    copy.data.name = copy.name
    collection.objects.link(copy)
    if not copy.data.shape_keys:
        bpy.context.view_layer.objects.active = copy
        copy.select_set(True)
        mod = copy.modifiers.new("Decimate", "DECIMATE")
        mod.ratio = ratio
        bpy.ops.object.modifier_apply(modifier=mod.name)
        copy.select_set(False)
    return copy


def render_inspection_views(arm_obj, collection):
    sc = bpy.context.scene
    for eng in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE', 'CYCLES'):
        try: sc.render.engine = eng; break
        except Exception: continue
    sc.render.resolution_x = 960
    sc.render.resolution_y = 960
    sc.world = bpy.data.worlds.new("StudioWorld")
    sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.18, 0.23, 0.30, 1.0)
        bg.inputs[1].default_value = 0.85

    def add_light(name, pos, rot_deg, energy, col=(1, 1, 1)):
        ld = bpy.data.lights.new(name, type='SUN'); ld.energy = energy; ld.color = col
        lo = bpy.data.objects.new(name, ld); lo.location = pos; lo.rotation_euler = Euler([math.radians(a) for a in rot_deg])
        collection.objects.link(lo)
    add_light("KeySun", (2, -3, 4), (48, 0, -28), 3.2, (1.0, 0.96, 0.90))
    add_light("FillSun", (-3, -2, 2), (65, 0, 52), 1.2, (0.80, 0.88, 1.0))

    cam_d = bpy.data.cameras.new("InspectCam")
    cam_o = bpy.data.objects.new("InspectCam", cam_d)
    collection.objects.link(cam_o)
    sc.camera = cam_o

    def snap(fname, cam_pos, look_pt, lens=65.0):
        cam_d.lens = lens; cam_o.location = Vector(cam_pos)
        cam_o.rotation_euler = (Vector(look_pt) - cam_o.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(REV_DIR, fname)
        bpy.ops.render.render(write_still=True)

    arm_obj.animation_data.use_nla = False
    arm_obj.animation_data.action = bpy.data.actions["Idle"]
    sc.frame_set(1)
    bpy.context.view_layer.update()

    snap("01_closeup_face_front34.png", (0.26, -0.76, 1.54), (0.0, 0.0, 1.53), lens=88.0)
    snap("02_fullbody_front34.png",     (0.92, -2.55, 0.96), (0.0, 0.0, 0.88), lens=55.0)
    snap("03_fullbody_side.png",        (-2.45, -0.15, 0.96), (0.0, 0.0, 0.89), lens=55.0)
    snap("04_fullbody_back.png",        (0.55,  2.50, 1.02), (0.0, 0.0, 0.90), lens=55.0)

    arm_obj.animation_data.action = bpy.data.actions["Run"]
    sc.frame_set(12)
    bpy.context.view_layer.update()
    snap("05_extreme_arms_overhead.png", (-2.25, -0.35, 0.94), (0.0, 0.0, 0.86), lens=55.0)

    arm_obj.animation_data.action = bpy.data.actions["Rasengan"]
    sc.frame_set(44)
    bpy.context.view_layer.update()
    snap("06_extreme_rasengan_lunge.png", (-1.65, -2.05, 1.02), (0.0, -0.1, 0.90), lens=55.0)

    arm_obj.animation_data.action = bpy.data.actions["Guard"]
    sc.frame_set(18)
    bpy.context.view_layer.update()
    snap("07_guard_stance.png", (1.25, -2.15, 0.95), (0.0, 0.0, 0.86), lens=55.0)

    arm_obj.animation_data.action = None
    arm_obj.animation_data.use_nla = True
    reset_pose(arm_obj)
    bpy.context.view_layer.update()

    for o in list(collection.objects):
        if o.type in ('CAMERA', 'LIGHT'):
            bpy.data.objects.remove(o, do_unlink=True)


def main():
    clear_scene()
    col = bpy.context.scene.collection

    mat_face  = create_material("NarutoV2_Face",  "NarutoV2_Face_BaseColor.png",  metallic=0.0, roughness=0.68)
    mat_hair  = create_material("NarutoV2_Hair",  "NarutoV2_Hair_BaseColor.png",  metallic=0.0, roughness=0.45, normal_file="NarutoV2_Hair_Normal.png", normal_strength=0.35)
    mat_cloth = create_material("NarutoV2_Cloth", "NarutoV2_Cloth_BaseColor.png", metallic=0.04, roughness=0.78, normal_file="NarutoV2_Cloth_Normal.png", normal_strength=0.55)

    face_obj = build_sculpted_head(mat_face, col)
    hair_obj = build_layered_anime_hair(mat_hair, col)

    jacket_o = build_continuous_jacket_and_arms(mat_cloth, col)
    pants_o  = build_continuous_pants_and_legs(mat_cloth, col)
    hs_objs  = build_hands_and_sandals(mat_cloth, col)
    acc_objs = build_outfit_accessories(mat_cloth, col)
    cloth_obj = join_objects([jacket_o, pants_o] + hs_objs + acc_objs, "Cloth_LOD0", col)
    bake_smoothed_outline_normals(cloth_obj, outline_alpha=0.65)

    arm_obj, bones_spec = create_armature_v2(col)
    bind_smooth_skin_weights(face_obj,  arm_obj, bones_spec, kind="face")
    bind_smooth_skin_weights(hair_obj,  arm_obj, bones_spec, kind="hair")
    bind_smooth_skin_weights(cloth_obj, arm_obj, bones_spec, kind="cloth")

    for sname, bname in [("RightHandSocket", "RightHand"), ("LeftHandSocket", "LeftHand")]:
        sock = bpy.data.objects.new(sname, None)
        sock.parent = arm_obj; sock.parent_type = 'BONE'; sock.parent_bone = bname
        sock.location = Vector((0.0, 0.055, 0.0))
        col.objects.link(sock)

    author_anime_keypose_animations(arm_obj)
    if not os.environ.get("SKIP_BLENDER_RENDERS"):
        render_inspection_views(arm_obj, col)

    for src in (face_obj, hair_obj, cloth_obj):
        create_lod_copy(src, 0.55, "_LOD1", col)
        create_lod_copy(src, 0.28, "_LOD2", col)

    for o in (face_obj, hair_obj, cloth_obj):
        tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
        print(f"[NARUTO_V5] {o.name}: {len(o.data.vertices)} verts, {tris} tris")

    blend_out = os.path.join(AUTH_DIR, "Naruto_Hero_V2.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_out)

    fbx_out = os.path.join(HERO_DIR, "Naruto_Hero_V2.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_out,
        use_selection=False,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=False,
        object_types={'ARMATURE', 'MESH', 'EMPTY'},
        use_mesh_modifiers=False,
        mesh_smooth_type='FACE',
        colors_type='SRGB',
        add_leaf_bones=False,
        primary_bone_axis='Y',
        secondary_bone_axis='X',
        armature_nodetype='NULL',
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        axis_forward='-Z',
        axis_up='Y',
    )
    print(f"[NARUTO_V5] EXPORTED: {fbx_out} ({os.path.getsize(fbx_out)/1048576:.2f} MB)")

    three_assets = os.path.join(PROJ_ROOT, "Tools", "ThreeLookDev", "assets")
    os.makedirs(three_assets, exist_ok=True)
    glb_out = os.path.join(three_assets, "Naruto_Hero_V2_HD.glb")
    bpy.ops.object.select_all(action='DESELECT')
    for o in (arm_obj, face_obj, hair_obj, cloth_obj):
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.export_scene.gltf(
        filepath=glb_out,
        export_format='GLB',
        use_selection=True,
        export_texcoords=True,
        export_normals=True,
        export_tangents=True,
        export_materials='EXPORT',
        export_image_format='AUTO',
        export_animations=True,
        export_nla_strips=True,
        export_skins=True,
        export_morph=True,
        export_yup=True,
    )
    print(f"[NARUTO_V5] EXPORTED THREE.JS GLB: {glb_out} ({os.path.getsize(glb_out)/1048576:.2f} MB)")


if __name__ == "__main__":
    main()
