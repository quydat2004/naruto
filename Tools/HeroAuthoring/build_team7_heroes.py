"""
Gate 2: Blender 5.2.3 Hero Authoring Script for Team 7 (Sasuke 168cm, Sakura 161cm, Kakashi 181cm)
Built on our proven Gate 1 Anime Sculpt + Recessed Deep Eyes + Smoothed Outline Normals +
65-Bone Unity Humanoid Rig (30 finger bones) + 18 Animation Clips pipeline.
"""

import json
import math
import os
import sys
import bpy
from mathutils import Euler, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_hero_naruto import (
    TAU, PI, clamp, lerp, smoothstep, cubic_bezier,
    clear_scene, HeroMeshPart, make_material, build_skeleton_spec,
    w_blend, weight_torso, weight_arm, weight_leg, weight_jacket,
    author_all_18_animations, create_lod_copy
)


def create_scaled_armature(collection, name_prefix, scale_factor, style="sasuke"):
    bones = build_skeleton_spec()
    # Wandering Sasuke wears no headband, so omit unused headband ribbon bones -> ZERO zero-weight bones!
    if style == "sasuke":
        for bn in ("HeadbandTailL1", "HeadbandTailL2", "HeadbandTailR1", "HeadbandTailR2"):
            bones.pop(bn, None)
    arm_data = bpy.data.armatures.new(f"{name_prefix}Hero_Rig")
    arm_obj = bpy.data.objects.new("Armature", arm_data)
    collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    arm_obj.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')

    edit_bones = {}
    for bname, (head, tail, parent) in bones.items():
        eb = arm_data.edit_bones.new(bname)
        eb.head = head * scale_factor
        eb.tail = tail * scale_factor
        vec = Vector((0, 0, 1)) if abs((tail - head).normalized().z) < 0.76 else Vector((0, -1, 0))
        eb.align_roll(vec)
        eb.use_deform = True
        edit_bones[bname] = eb

    for bname, (_, _, parent) in bones.items():
        if parent and parent in edit_bones:
            edit_bones[bname].parent = edit_bones[parent]

    bpy.ops.object.mode_set(mode='OBJECT')
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    return arm_obj


def scale_part_verts(part, s):
    part.verts = [v * s for v in part.verts]
    for sk_name, deltas in part.shapes.items():
        for vi in list(deltas.keys()):
            deltas[vi] = deltas[vi] * s


def build_custom_face(mat_face, style):
    """Distinct sculpted anime face & eye geometry for Sasuke, Sakura, or Kakashi."""
    part = HeroMeshPart("Face_LOD0", mat_face, outline_alpha=0.45)
    is_fem = (style == "sakura")
    jaw_mul = 0.90 if is_fem else (0.94 if style == "sasuke" else 0.98)

    head_profile = [
        (1.387, 0.008 * jaw_mul, 0.062, 0.010, -0.022),
        (1.394, 0.027 * jaw_mul, 0.075, 0.024, -0.016),
        (1.404, 0.046 * jaw_mul, 0.086, 0.042, -0.010),
        (1.418, 0.062 * jaw_mul, 0.091, 0.056, -0.005),
        (1.434, 0.075 * jaw_mul, 0.094, 0.068, -0.002),
        (1.450, 0.083,           0.096, 0.078,  0.000),
        (1.466, 0.086,           0.096, 0.086,  0.002),
        (1.480, 0.088,           0.095, 0.093,  0.004),
        (1.498, 0.090,           0.098, 0.099,  0.005),
        (1.520, 0.091,           0.097, 0.104,  0.006),
        (1.548, 0.090,           0.093, 0.106,  0.006),
        (1.576, 0.082,           0.082, 0.098,  0.005),
        (1.598, 0.063,           0.062, 0.076,  0.003),
        (1.612, 0.034,           0.033, 0.042,  0.001),
        (1.616, 0.004,           0.004, 0.005,  0.000),
    ]

    def sample_p(z):
        if z <= head_profile[0][0]: return head_profile[0][1:]
        if z >= head_profile[-1][0]: return head_profile[-1][1:]
        for k in range(len(head_profile) - 1):
            z0, z1 = head_profile[k][0], head_profile[k + 1][0]
            if z0 <= z <= z1:
                t = (z - z0) / (z1 - z0)
                t = t * t * (3.0 - 2.0 * t)
                return tuple(lerp(head_profile[k][m], head_profile[k + 1][m], t) for m in range(1, 5))
        return head_profile[-1][1:]

    def relief(x, z):
        ax = abs(x)
        dy = 0.0
        dy += 0.0115 * math.exp(-((ax - 0.0365) / 0.023) ** 2 - ((z - 1.474) / 0.0155) ** 2)
        dy -= 0.0048 * math.exp(-((ax - 0.034) / 0.030) ** 2 - ((z - 1.498) / 0.011) ** 2)
        dy += 0.0055 * math.exp(-(x / 0.010) ** 2 - ((z - 1.478) / 0.010) ** 2)
        nose_z = math.exp(-((z - 1.448) / (0.020 if z >= 1.448 else 0.0085)) ** 2)
        nose_h = 0.0175 if is_fem else 0.0205
        dy -= nose_h * math.exp(-(x / 0.009) ** 2) * nose_z
        dy -= 0.0058 * math.exp(-(x / 0.018) ** 2 - ((z - 1.4235) / 0.005) ** 2)
        dy += 0.0040 * math.exp(-(x / 0.020) ** 2 - ((z - 1.4180) / 0.0028) ** 2)
        dy -= 0.0048 * math.exp(-(x / 0.016) ** 2 - ((z - 1.4115) / 0.005) ** 2)
        dy += 0.0040 * math.exp(-(x / 0.017) ** 2 - ((z - 1.4015) / 0.005) ** 2)
        dy -= 0.0042 * math.exp(-(x / 0.015) ** 2 - ((z - 1.3915) / 0.007) ** 2)
        dy -= (0.0055 if is_fem else 0.0042) * math.exp(-((ax - 0.047) / 0.024) ** 2 - ((z - 1.447) / 0.018) ** 2)
        return dy

    def head_pos(u, v):
        theta = (u - 0.5) * TAU
        z = lerp(1.387, 1.616, v ** 0.92)
        wx, fy, by, cy = sample_p(z)
        ct, st = math.cos(theta), math.sin(theta)
        if ct >= 0.0:
            y_b = cy - fy * (ct ** 0.86)
            x_b = wx * math.copysign(abs(st) ** 0.92, st)
            y_p = y_b + relief(x_b, z) * smoothstep(0.05, 0.45, ct)
        else:
            x_b = wx * st
            y_p = cy + by * ((-ct) ** 0.94)
        return Vector((x_b, y_p, z))

    def front_y(x, z):
        wx, fy, _, cy = sample_p(z)
        ratio = clamp(x / max(wx, 1e-4), -0.995, 0.995)
        ct = math.sqrt(max(0.0, 1.0 - ratio * ratio))
        return cy - fy * (ct ** 0.86) + relief(x, z) * smoothstep(0.05, 0.45, ct)

    def face_uv(u, v):
        p = head_pos(u, v)
        uv_x = clamp(0.50 + p.x * 2.85, 0.04, 0.96) if p.y < 0.02 else (0.04 if p.x < 0 else 0.96)
        uv_y = clamp(0.30 + (p.z - 1.387) / (1.616 - 1.387) * 0.68, 0.29, 0.99)
        return (uv_x, uv_y)

    def face_sh(p, u, v):
        out = {}
        jm = smoothstep(1.426, 1.392, p.z) * smoothstep(-0.02, -0.065, p.y)
        if jm > 1e-4:
            out["Talk"] = (0, 0.003 * jm, -0.010 * jm)
            out["Surprise"] = (0, 0.002 * jm, -0.006 * jm)
        return out

    part.add_grid(56, 36, head_pos, face_uv, lambda p, u, v: "Head", closed_u=True, shape_fn=face_sh,
                  alpha_fn=lambda p, u, v: 0.42 if p.y < 0 else 0.65)

    # 3D Sculpted Ears
    for s in (-1.0, 1.0):
        def ear_pos(u, v, s=s):
            ang = u * TAU
            return Vector((
                s * (0.085 + 0.014 * math.sin(v * PI * 0.72)),
                0.008 + 0.013 * math.cos(ang) * (0.35 + 0.65 * v) + 0.005 * v,
                1.464 + 0.022 * math.sin(ang) * (0.35 + 0.65 * v)
            ))
        part.add_grid(12, 6, ear_pos, lambda u, v, s=s: (0.175 if s < 0 else 0.825, 0.565),
                      lambda p, u, v: "Head", closed_u=True, flip=(s > 0), alpha_fn=lambda p, u, v: 0.42)

    # Distinct Deep Layered Anime Eyes (Sakura large luminous emerald; Sasuke sharp cool almond; Kakashi sleek half-lidded!)
    eye_cx = 0.0365
    eye_cz = 1.4745
    eye_rx = 0.0215 if is_fem else 0.0200
    eye_rz = 0.0156 if is_fem else (0.0114 if style == "sasuke" else 0.0108)
    tilt = 0.0018 if style != "sakura" else 0.0008

    for s in (-1.0, 1.0):
        def lid_z(t, upper):
            arch = max(0.0, 1.0 - t * t) ** (0.58 if is_fem else 0.68)
            return eye_cz + tilt * t + (eye_rz * arch if upper else -eye_rz * arch * 0.80)

        def sock_pos(x, z, d):
            dx = (abs(x) - eye_cx) / (eye_rx * 1.15)
            dz = (z - eye_cz) / (eye_rz * 1.45)
            bowl = math.sqrt(max(0.0, 1.0 - clamp(dx * dx + dz * dz, 0.0, 0.96)))
            return Vector((x, front_y(x, z) - d - 0.0036 * bowl, z))

        def eye_sh(p, is_iris=False):
            tx = clamp((abs(p.x) - eye_cx) / eye_rx, -1.0, 1.0)
            bz = eye_cz - 0.002 + 0.002 * tx * tx + tilt * tx
            db = Vector((0, 0, (bz - p.z) * 0.96))
            d = {"Blink": db, "Smile": Vector((0, 0, 0.001)), "Angry": Vector((0, 0, 0.002 * tx - 0.0015)),
                 "Surprise": Vector((0, 0, 0.0015)), "Serious": Vector((0, 0, -0.001))}
            if is_iris:
                for k, ox, oz in (("LookLeft", 0.005, 0), ("LookRight", -0.005, 0), ("LookUp", 0, 0.0025), ("LookDown", 0, -0.0025)):
                    d[k] = Vector((ox, 0.0004, oz))
            return d

        # Sclera
        part.add_grid(16, 8, lambda u, v, s=s: sock_pos(s * (eye_cx + (2 * u - 1) * eye_rx), lerp(lid_z(2 * u - 1, False), lid_z(2 * u - 1, True), v), 0.0008),
                      lambda u, v: (0.04 + u * 0.28, 0.03 + v * 0.22),
                      lambda p, u, v: "Head", flip=(s < 0), shape_fn=lambda p, u, v: eye_sh(p, False),
                      alpha_fn=lambda p, u, v: 0.0)

        # Concave Parallax Iris (outward -Y facing!)
        irx, irz = eye_rx * (0.64 if is_fem else 0.56), eye_rz * 0.88
        nr, nrad = 20, 4
        cp = sock_pos(s * (eye_cx - 0.0006), eye_cz + 0.0003, 0.0024)
        cidx = part.add_vert(cp, "Head", eye_sh(cp, True), outline_alpha=0.0)
        rows = [[cidx]]
        for jr in range(1, nrad + 1):
            frac = jr / nrad
            row = []
            for ir in range(nr):
                ang = (ir / nr) * TAU
                ip = sock_pos(s * (eye_cx - 0.0006) + math.cos(ang) * irx * frac, eye_cz + 0.0003 + math.sin(ang) * irz * frac, lerp(0.0024, 0.0034, frac * frac))
                row.append(part.add_vert(ip, "Head", eye_sh(ip, True), outline_alpha=0.0))
            rows.append(row)
        for jr in range(nrad):
            for ir in range(nr):
                inext = (ir + 1) % nr
                uv_pt = lambda i, j: (0.51 + 0.115 * (j / nrad) * math.cos((i / nr) * TAU), 0.135 + 0.110 * (j / nrad) * math.sin((i / nr) * TAU))
                if jr == 0:
                    part.add_face((rows[0][0], rows[1][ir], rows[1][inext]), [(0.51, 0.135), uv_pt(ir, 1), uv_pt(inext, 1)])
                else:
                    part.add_face((rows[jr][ir], rows[jr + 1][ir], rows[jr + 1][inext], rows[jr][inext]),
                                  [uv_pt(ir, jr), uv_pt(ir, jr + 1), uv_pt(inext, jr + 1), uv_pt(inext, jr)])

        # Upper & Lower Eyelashes
        for up in (True, False):
            def lpos(u, v, s=s, up=up):
                t = 2 * u - 1
                x = s * (eye_cx + t * (1.10 if (up and is_fem) else 1.06) * eye_rx)
                z0 = lid_z(clamp(t, -0.99, 0.99), up)
                th = (0.0046 if is_fem else 0.0038) * (0.30 + 0.70 * math.sin(PI * u) ** 0.52 + 0.30 * max(0, t)) if up else 0.0010
                z = z0 + ((v - 0.15) * th if up else -(v - 0.20) * th)
                return sock_pos(x, z, 0.0048 if up else 0.0036)
            part.add_grid(18, 2, lpos, lambda u, v: (0.72 + u * 0.08, 0.03 + v * 0.07),
                          lambda p, u, v: "Head", flip=(s < 0) if up else (s > 0),
                          shape_fn=lambda p, u, v: eye_sh(p, False), alpha_fn=lambda p, u, v: 0.0)

        # Brows
        def bpos(u, v, s=s):
            t = 2 * u - 1
            x = s * (eye_cx + t * eye_rx * 1.05)
            zm = eye_cz + eye_rz + 0.0095 + (0.0026 if style == "sasuke" else 0.0015) * t + 0.002 * math.sin(PI * u)
            th = (0.0030 if is_fem else 0.0040) * (0.35 + 0.65 * math.sin(PI * u) ** 0.65)
            z = zm + (v - 0.5) * th
            return Vector((x, front_y(x, z) - 0.0028, z))
        part.add_grid(14, 2, bpos, lambda u, v: (0.72 + u * 0.08, 0.16 + v * 0.08),
                      lambda p, u, v: "Head", flip=(s < 0), alpha_fn=lambda p, u, v: 0.0)

    return part


def build_custom_hair(mat_hair, style):
    """Completely distinct sculpted multi-layered anime hairstyles for Sasuke, Sakura, and Kakashi."""
    part = HeroMeshPart("Hair_LOD0", mat_hair, outline_alpha=0.78)

    # Full-volume scalp cap
    def cap_pos(u, v):
        theta = (u - 0.5) * TAU
        ct, st = math.cos(theta), math.sin(theta)
        z_bot = lerp(1.440, 1.542 if style != "sasuke" else 1.535, smoothstep(-0.20, 0.50, ct))
        z = lerp(z_bot, 1.628, v)
        arch = math.sqrt(max(0.001, 1.0 - ((z - 1.522) / 0.112) ** 2))
        rx, ry_f, ry_b = 0.098 * arch + 0.004, 0.102 * arch + 0.004, 0.114 * arch + 0.004
        return Vector((rx * st, 0.005 - (ry_f * ct if ct >= 0 else ry_b * ct), z))

    part.add_grid(32, 12, cap_pos, lambda u, v: (u, 0.20 + v * 0.55), lambda p, u, v: "Head", closed_u=True, alpha_fn=lambda p, u, v: 0.65)

    def add_lock(p0, p1, p2, p3, width, thickness, bone_tip="HairCrown", tip_w=0.50, segs=8):
        p0, p1, p2, p3 = Vector(p0), Vector(p1), Vector(p2), Vector(p3)
        spine = [cubic_bezier(p0, p1, p2, p3, i / segs) for i in range(segs + 1)]
        cs = [(1.0, 0.10), (0.45, -0.75), (0.0, -1.0), (-0.45, -0.75), (-1.0, 0.10), (0.0, 0.45)]
        hc = Vector((0, 0.005, 1.520))
        rings = []
        for j in range(segs + 1):
            t = j / segs
            pos = spine[j]
            tang = (spine[min(segs, j + 1)] - spine[max(0, j - 1)]).normalized()
            out = (pos - hc)
            out -= tang * out.dot(tang)
            out = out.normalized() if out.length_squared > 1e-6 else Vector((0, -1, 0))
            side = tang.cross(out).normalized()
            tw = max(0.015, (1.0 - t) ** 0.85 * (1.0 + 0.12 * math.sin(PI * t)))
            wb = w_blend("Head", bone_tip, smoothstep(0.18, 0.95, t) * tip_w)
            rings.append([part.add_vert(pos + side * (cx * width * tw) - out * (cy * thickness * tw * 0.85), wb, outline_alpha=0.82) for cx, cy in cs])
        for j in range(segs):
            for i in range(len(cs)):
                inext = (i + 1) % len(cs)
                part.add_face((rings[j][i], rings[j][inext], rings[j + 1][inext], rings[j + 1][i]),
                              [(i / len(cs), j / segs), ((i + 1) / len(cs), j / segs), ((i + 1) / len(cs), (j + 1) / segs), (i / len(cs), (j + 1) / segs)])

    if style == "sasuke":
        # Iconic dramatic Uchiha duckbutt swept rear spikes fanning back-and-up!
        duckbutt = [
            (0.00, 1.668, 0.215, 0.032), (-0.30, 1.655, 0.205, 0.028), (0.30, 1.655, 0.205, 0.028),
            (-0.62, 1.622, 0.200, 0.026), (0.62, 1.622, 0.200, 0.026),
            (-0.95, 1.575, 0.190, 0.026), (0.95, 1.575, 0.190, 0.026),
            (0.00, 1.565, 0.205, 0.030), (-0.42, 1.525, 0.185, 0.026), (0.42, 1.525, 0.185, 0.026),
        ]
        for ang, tz, back_r, w in duckbutt:
            sa, ca = math.sin(ang), math.cos(ang)
            add_lock((sa * 0.04, 0.03, 1.565), (sa * 0.09, 0.08 + ca * 0.04, lerp(1.565, tz, 0.4)),
                     (sa * 0.14, 0.14 + ca * 0.05, lerp(1.565, tz, 0.78)), (sa * 0.16, back_r * ca + 0.06, tz),
                     width=w, thickness=0.013, bone_tip="HairCrown", tip_w=0.45)
        # Signature Sasuke LONG twin dramatic cheek-framing front bangs reaching below chin!
        for s in (-1.0, 1.0):
            sb = "LeftSideHair" if s > 0 else "RightSideHair"
            add_lock((s * 0.052, -0.072, 1.575), (s * 0.082, -0.092, 1.495), (s * 0.086, -0.088, 1.415), (s * 0.068, -0.076, 1.335), 0.024, 0.010, sb, 0.75)
            add_lock((s * 0.078, -0.038, 1.555), (s * 0.104, -0.046, 1.475), (s * 0.102, -0.042, 1.402), (s * 0.086, -0.034, 1.348), 0.022, 0.010, sb, 0.72)
        # Center-parted spiky forehead bangs dipping neatly over right brow
        for x0, x3, z3 in ((-0.032, -0.044, 1.492), (-0.008, -0.016, 1.486), (0.018, 0.024, 1.494), (0.040, 0.052, 1.500)):
            add_lock((x0, -0.070, 1.588), (lerp(x0, x3, 0.4), -0.105, 1.552), (lerp(x0, x3, 0.8), -0.108, 1.515), (x3, -0.102, z3), 0.018, 0.008, "HairCrown", 0.25)

    elif style == "sakura":
        # Iconic layered cherry-blossom pink shoulder-length anime bob + parted bangs!
        for idx in range(18):
            ang = -PI * 0.88 + (idx / 17.0) * (PI * 1.76)
            sa, ca = math.sin(ang), math.cos(ang)
            if abs(ang) < 0.58:
                continue  # Front face opening handled by bangs
            tip_z = 1.355 + 0.025 * (1.0 - abs(sa))
            flare = 0.132 + 0.020 * abs(sa)
            sb = "LeftSideHair" if sa > 0.25 else ("RightSideHair" if sa < -0.25 else "HairCrown")
            add_lock((sa * 0.045, 0.006 - ca * 0.045, 1.612), (sa * 0.098, 0.006 - ca * 0.102, 1.535),
                     (sa * flare, 0.006 - ca * (flare + 0.008), 1.445), (sa * (flare + 0.015), 0.006 - ca * (flare + 0.012), tip_z),
                     width=0.027, thickness=0.011, bone_tip=sb, tip_w=0.65)
        # Soft parted pink anime bangs framing forehead & Byakugo diamond seal cleanly!
        for s in (-1.0, 1.0):
            sb = "LeftSideHair" if s > 0 else "RightSideHair"
            add_lock((s * 0.020, -0.074, 1.592), (s * 0.062, -0.102, 1.535), (s * 0.094, -0.092, 1.460), (s * 0.084, -0.076, 1.368), 0.026, 0.010, sb, 0.72)
            add_lock((s * 0.012, -0.080, 1.594), (s * 0.036, -0.108, 1.552), (s * 0.056, -0.106, 1.512), (s * 0.064, -0.098, 1.482), 0.018, 0.008, "HairCrown", 0.30)

    else:  # kakashi
        # Iconic tall gravity-defying silver-white hair sweeping UP and boldly to Character LEFT (+X)!
        kakashi_spikes = [
            # Tall left-leaning hero plume (peaks at 1.695 before overall scale!)
            (-0.04, -0.04, 1.57,  0.145, -0.04, 1.698, 0.036),
            (-0.02, -0.02, 1.58,  0.110,  0.00, 1.712, 0.038),
            ( 0.02,  0.00, 1.58,  0.185,  0.02, 1.682, 0.035),
            ( 0.04,  0.02, 1.57,  0.210,  0.05, 1.645, 0.034),
            (-0.06, -0.01, 1.56,  0.040, -0.02, 1.705, 0.034),
            (-0.07,  0.03, 1.56, -0.025,  0.04, 1.685, 0.032),
            ( 0.00,  0.05, 1.56,  0.155,  0.11, 1.665, 0.034),
            (-0.04,  0.06, 1.55,  0.065,  0.14, 1.645, 0.032),
            ( 0.06, -0.03, 1.56,  0.195, -0.05, 1.615, 0.030),
            ( 0.07,  0.04, 1.54,  0.185,  0.08, 1.580, 0.028),
            (-0.08,  0.02, 1.54, -0.115,  0.03, 1.625, 0.028),
        ]
        for x0, y0, z0, x3, y3, z3, w in kakashi_spikes:
            p0 = Vector((x0, y0, z0))
            p3 = Vector((x3, y3, z3))
            p1 = p0.lerp(p3, 0.35) + Vector((0.02, 0.0, 0.03))
            p2 = p0.lerp(p3, 0.72) + Vector((0.02, 0.0, 0.02))
            add_lock(p0, p1, p2, p3, width=w, thickness=0.015, bone_tip="HairCrown", tip_w=0.55)
        # Back nape silver tufts (outer tufts weighted to LeftSideHair / RightSideHair for crisp wind sway!)
        for idx in range(9):
            f = (idx / 8.0) * 2.0 - 1.0
            ang = PI + f * 1.05
            sa, ca = math.sin(ang), math.cos(ang)
            sb = "LeftSideHair" if sa > 0.25 else ("RightSideHair" if sa < -0.25 else "HairCrown")
            add_lock((sa * 0.082, 0.005 - ca * 0.086, 1.515), (sa * 0.105, 0.005 - ca * 0.110, 1.472),
                     (sa * 0.118, 0.005 - ca * 0.125, 1.438), (sa * 0.122, 0.005 - ca * 0.132, 1.405),
                     width=0.022, thickness=0.009, bone_tip=sb, tip_w=0.38)

    return part


def build_custom_body_outfit_gear(mat_cloth, style):
    """Builds tailored body, iconic Shippuden costume & signature gear/weapon for Sasuke, Sakura, or Kakashi."""
    from build_hero_naruto import build_body_part
    body = build_body_part(mat_cloth)
    outfit = HeroMeshPart("Outfit_LOD0", mat_cloth, outline_alpha=0.88)
    gear = HeroMeshPart("Gear_LOD0", mat_cloth, outline_alpha=0.90)

    # Exposed bare arms / thighs for Sakura (sleeveless crimson qipao + short skirt!)
    if style == "sakura":
        for s in (1.0, -1.0):
            # Bare upper & mid arms (x=0.145..0.58)
            def arm_pos(u, v, s=s):
                ang = u * TAU
                x = lerp(0.145, 0.565, v) * s
                r = lerp(0.044, 0.034, v)
                return Vector((x, -r * 0.90 * math.cos(ang), 1.305 + r * 0.90 * math.sin(ang)))
            body.add_grid(14, 10, arm_pos, lambda u, v: (0.04 + u * 0.24, 0.04 + v * 0.40),
                          lambda p, u, v: weight_arm(p), closed_u=True, flip=(s < 0))
            # Purple elbow guards (x=0.37..0.48)
            def guard_pos(u, v, s=s):
                ang = u * TAU
                x = lerp(0.375, 0.485, v) * s
                r = 0.043
                return Vector((x, -r * 0.92 * math.cos(ang), 1.305 + r * 0.92 * math.sin(ang)))
            outfit.add_grid(14, 5, guard_pos, lambda u, v: (0.38 + u * 0.20, 0.04 + v * 0.16),
                            lambda p, u, v: weight_arm(p), closed_u=True, flip=(s < 0))
            # Exposed bare thighs (z=0.45..0.72) between shorts & knee-high purple boots!
            def thigh_pos(u, v, s=s):
                ang = u * TAU
                z = lerp(0.420, 0.725, v)
                r = lerp(0.050, 0.068, v)
                return Vector((0.095 * s + r * math.sin(ang), -0.008 - r * 0.94 * math.cos(ang), z))
            body.add_grid(16, 8, thigh_pos, lambda u, v: (0.04 + u * 0.24, 0.04 + v * 0.40),
                          lambda p, u, v: weight_leg(p), closed_u=True)

        # Sakura Crimson Qipao Tunic (z = 0.87..1.38) - generous shoulder clearance so skin never clips
        qipao_prof = [(0.875, 0.136, 0.104), (0.970, 0.124, 0.096), (1.120, 0.146, 0.112), (1.250, 0.150, 0.108), (1.325, 0.126, 0.092), (1.372, 0.086, 0.080)]
        def q_pos(u, v):
            ang = (u - 0.5) * TAU
            idx_f = v * (len(qipao_prof) - 1)
            i0 = min(len(qipao_prof) - 2, int(idx_f))
            t = idx_f - i0
            z = lerp(qipao_prof[i0][0], qipao_prof[i0 + 1][0], t)
            rx = lerp(qipao_prof[i0][1], qipao_prof[i0 + 1][1], t)
            ry = lerp(qipao_prof[i0][2], qipao_prof[i0 + 1][2], t)
            return Vector((rx * math.sin(ang), -ry * math.cos(ang), z))
        outfit.add_grid(28, 12, q_pos, lambda u, v: (0.02 + u * 0.46, 0.52 + v * 0.46), lambda p, u, v: weight_torso(p), closed_u=True)

        # Sakura Pale Pink Split Apron Skirt (z = 0.62..0.89)
        def skirt_pos(u, v):
            ang = (u - 0.5) * TAU
            z = lerp(0.615, 0.895, v)
            rx = lerp(0.180, 0.142, v)
            ry = lerp(0.142, 0.110, v)
            return Vector((rx * math.sin(ang), -ry * math.cos(ang), z))
        outfit.add_grid(28, 8, skirt_pos, lambda u, v: (0.52 + u * 0.24, 0.52 + v * 0.44), lambda p, u, v: weight_jacket(p), closed_u=True)

        # Sakura Dark Compression Shorts + Tall Purple Knee Boots (z=0.00..0.44)
        for s, side in ((1.0, "Left"), (-1.0, "Right")):
            def short_pos(u, v, s=s):
                ang = u * TAU
                z = lerp(0.575, 0.840, v)
                r = lerp(0.068, 0.078, v)
                return Vector((0.088 * s + r * math.sin(ang), -0.004 - r * 0.94 * math.cos(ang), z))
            outfit.add_grid(14, 6, short_pos, lambda u, v: (0.36 + u * 0.24, 0.26 + v * 0.20), lambda p, u, v: weight_leg(p), closed_u=True)
            outfit.add_box((0.102 * s, -0.088, 0.011), (0.048, 0.120, 0.012), (0.36, 0.02, 0.62, 0.22), side + "Foot")
            def boot_pos(u, v, s=s):
                ang = u * TAU
                z = lerp(0.022, 0.440, v)
                r = lerp(0.054, 0.064, v)
                return Vector((0.100 * s + r * math.sin(ang), lerp(-0.018, -0.008, smoothstep(0, 0.25, v)) - r * 0.96 * math.cos(ang), z))
            outfit.add_grid(16, 10, boot_pos, lambda u, v: (0.36 + u * 0.24, 0.02 + v * 0.20), lambda p, u, v: weight_leg(p), closed_u=True)

        # Sakura Red Headband wrapping crown + Steel Konoha Plate + Flowing Red Headband Ribbon Tails
        gear.add_grid(32, 4, lambda u, v: Vector((0.102 * math.sin((u - 0.5) * TAU), 0.006 - 0.110 * math.cos((u - 0.5) * TAU), lerp(1.545, 1.585, v))),
                      lambda u, v: (0.66 + u * 0.12, 0.28 + v * 0.20), lambda p, u, v: "Head", closed_u=True)
        gear.add_grid(14, 4, lambda u, v: Vector((0.104 * math.sin(lerp(-0.46, 0.46, u)), 0.006 - 0.112 * math.cos(lerp(-0.46, 0.46, u)), lerp(1.552, 1.582, v))),
                      lambda u, v: (0.805 + u * 0.190, 0.268 + v * 0.224), lambda p, u, v: "Head")
        for s_t, sfx in ((1.0, "L"), (-1.0, "R")):
            gear.add_grid(6, 8,
                lambda u, v, s_t=s_t: Vector((s_t * lerp(0.018, 0.068, v) + (u - 0.5) * 0.024, lerp(0.104, 0.260, v), lerp(1.550, 1.415, v))),
                lambda u, v: (0.66 + u * 0.12, 0.28 + v * 0.20),
                lambda p, u, v, sfx=sfx: w_blend(f"HeadbandTail{sfx}1", f"HeadbandTail{sfx}2", smoothstep(0.32, 0.72, v)))

    elif style == "sasuke":
        # Sasuke Pale Inner Shirt + Iconic Dark Flowing Cloak (z = 0.26..1.38!) + Thick Purple Rope Obi + Kusanagi Sword!
        def under_pos(u, v):
            ang = (u - 0.5) * TAU
            z = lerp(0.84, 1.33, v)
            rx, ry = lerp(0.122, 0.145, math.sin(v * PI * 0.7)), lerp(0.090, 0.102, math.sin(v * PI * 0.7))
            return Vector((rx * math.sin(ang), -ry * math.cos(ang), z))
        outfit.add_grid(24, 10, under_pos, lambda u, v: (0.36 + u * 0.24, 0.26 + v * 0.20), lambda p, u, v: weight_torso(p), closed_u=True)

        # Sleeves (navy-white inner arms)
        for s in (1.0, -1.0):
            def sl_pos(u, v, s=s):
                ang = u * TAU
                x = lerp(0.120, 0.610, v) * s
                r = lerp(0.044, 0.060, smoothstep(0.0, 0.18, v)) * lerp(1.0, 0.72, v)
                return Vector((x, -r * 0.92 * math.cos(ang), lerp(1.270, 1.304, smoothstep(0.0, 0.22, v)) + r * math.sin(ang)))
            outfit.add_grid(16, 10, sl_pos, lambda u, v: (0.04 + u * 0.18, 0.76 + v * 0.18), lambda p, u, v: weight_arm(p), closed_u=True, flip=(s < 0))

        # Dramatic Long Wandering Sasuke Cloak draping smoothly from shoulders (1.37m) down to shins (0.28m)!
        cloak_prof = [
            (0.280, 0.265, 0.195, 0.025),
            (0.550, 0.235, 0.172, 0.018),
            (0.840, 0.205, 0.152, 0.012),
            (1.120, 0.192, 0.140, 0.008),
            (1.300, 0.184, 0.128, 0.004),
            (1.365, 0.102, 0.098, 0.004),
        ]
        def cloak_pos(u, v):
            open_a = lerp(0.52, 0.28, smoothstep(0.0, 0.75, v))
            ang = lerp(open_a, TAU - open_a, u)
            idx_f = v * (len(cloak_prof) - 1)
            i0 = min(len(cloak_prof) - 2, int(idx_f))
            t = idx_f - i0
            z = lerp(cloak_prof[i0][0], cloak_prof[i0 + 1][0], t)
            rx = lerp(cloak_prof[i0][1], cloak_prof[i0 + 1][1], t)
            ry = lerp(cloak_prof[i0][2], cloak_prof[i0 + 1][2], t)
            cy = lerp(cloak_prof[i0][3], cloak_prof[i0 + 1][3], t)
            fold = 1.0 + 0.03 * math.sin(u * TAU * 6.0) * (1.0 - v)
            return Vector((rx * fold * math.sin(ang), cy - ry * fold * math.cos(ang), z))

        def cloak_w(p, u, v):
            if p.z > 0.92:
                return weight_torso(p)
            # Lower cloak smoothly follows hips + Back/Left/Right hem bones for rich directional cloak physics!
            hem_b = "JacketHemBack" if p.y > 0.04 else ("LeftJacketHem" if p.x >= 0.0 else "RightJacketHem")
            return w_blend("Hips", hem_b, smoothstep(0.92, 0.35, p.z) * 0.65)

        # Put cloak on Gear_LOD0 named Mantle? Keep on Outfit_LOD0 with clean shadow/cloth!
        gear.add_grid(32, 16, cloak_pos, lambda u, v: (0.02 + u * 0.46, 0.52 + v * 0.46), cloak_w)

        # Thick Purple Braided Rope Obi Belt around waist (z = 0.80..0.93)
        def obi_pos(u, v):
            ang = u * TAU
            z = lerp(0.805, 0.925, v)
            r_bump = 0.010 * math.sin(u * TAU * 8.0 + v * 6.0)
            return Vector(((0.142 + r_bump) * math.sin(ang), -(0.106 + r_bump) * math.cos(ang), z))
        outfit.add_grid(28, 6, obi_pos, lambda u, v: (0.90 + u * 0.08, 0.54 + v * 0.40), lambda p, u, v: "Hips", closed_u=True)

        # Navy Trousers & Shinobi Sandals (clean clearance over underlying body mesh)
        for s, side in ((1.0, "Left"), (-1.0, "Right")):
            def p_pos(u, v, s=s):
                ang = u * TAU
                z = lerp(0.220, 0.860, v)
                r = lerp(0.060, 0.082, v)
                return Vector((0.096 * s + r * math.sin(ang), -0.006 - r * 0.96 * math.cos(ang), z))
            outfit.add_grid(16, 12, p_pos, lambda u, v: (0.52 + u * 0.24, 0.52 + v * 0.44), lambda p, u, v: weight_leg(p), closed_u=True)
            outfit.add_box((0.102 * s, -0.088, 0.011), (0.048, 0.120, 0.012), (0.36, 0.02, 0.62, 0.22), side + "Foot")
            outfit.add_grid(14, 8, lambda u, v, s=s: Vector((0.100 * s + 0.056 * math.sin(u * TAU), -0.006 - 0.058 * math.cos(u * TAU), lerp(0.024, 0.250, v))),
                            lambda u, v: (0.36 + u * 0.24, 0.02 + v * 0.20), lambda p, u, v: weight_leg(p), closed_u=True)

        # Sasuke's Iconic Straight Kusanagi Katana mounted cleanly on right hand socket!
        gear.add_box((-0.742, -0.020, 1.288), (0.012, 0.014, 0.115), (0.84, 0.02, 0.98, 0.10), "RightHandSocket", rot_euler=(1.25, 0.0, 0.0))
        gear.add_box((-0.742, -0.440, 1.135), (0.006, 0.014, 0.365), (0.84, 0.14, 0.98, 0.24), "RightHandSocket", rot_euler=(1.25, 0.0, 0.0))

    else:  # kakashi
        # Kakashi Dark Navy Long-Sleeve Under-Suit + Iconic Olive-Green Konoha Jonin Flak Vest + 3D Face Mask + Tilted Headband!
        def suit_pos(u, v):
            ang = (u - 0.5) * TAU
            z = lerp(0.84, 1.38, v)
            rx, ry = lerp(0.125, 0.148, math.sin(v * PI * 0.7)), lerp(0.092, 0.104, math.sin(v * PI * 0.7))
            return Vector((rx * math.sin(ang), -ry * math.cos(ang), z))
        outfit.add_grid(24, 10, suit_pos, lambda u, v: (0.36 + u * 0.24, 0.26 + v * 0.20), lambda p, u, v: weight_torso(p), closed_u=True)

        # Olive Jonin Flak Vest (z = 0.89..1.38 with padded collar & crisp waist band!)
        vest_prof = [(0.895, 0.148, 0.112), (0.975, 0.138, 0.106), (1.130, 0.156, 0.118), (1.265, 0.162, 0.118), (1.320, 0.145, 0.104), (1.350, 0.088, 0.084), (1.395, 0.096, 0.090)]
        def v_pos(u, v):
            ang = (u - 0.5) * TAU
            idx_f = v * (len(vest_prof) - 1)
            i0 = min(len(vest_prof) - 2, int(idx_f))
            t = idx_f - i0
            z = lerp(vest_prof[i0][0], vest_prof[i0 + 1][0], t)
            rx = lerp(vest_prof[i0][1], vest_prof[i0 + 1][1], t)
            ry = lerp(vest_prof[i0][2], vest_prof[i0 + 1][2], t)
            return Vector((rx * math.sin(ang), -ry * math.cos(ang), z))
        outfit.add_grid(32, 14, v_pos, lambda u, v: (0.02 + u * 0.46, 0.52 + v * 0.46), lambda p, u, v: weight_jacket(p), closed_u=True)

        # Dark Navy Combat Sleeves & Fingerless Armored Gloves
        for s, side in ((1.0, "Left"), (-1.0, "Right")):
            def sl_pos(u, v, s=s):
                ang = u * TAU
                x = lerp(0.125, 0.680, v) * s
                r = lerp(0.044, 0.062, smoothstep(0.0, 0.18, v)) * lerp(1.0, 0.64, v)
                return Vector((x, -r * 0.92 * math.cos(ang), lerp(1.272, 1.304, smoothstep(0.0, 0.22, v)) + r * math.sin(ang)))
            outfit.add_grid(16, 12, sl_pos, lambda u, v: (0.36 + u * 0.24, 0.26 + v * 0.20), lambda p, u, v: weight_arm(p), closed_u=True, flip=(s < 0))
            # Steel knuckle backplate on each glove
            gear.add_box((0.720 * s, 0.002, 1.320), (0.024, 0.020, 0.006), (0.82, 0.28, 0.98, 0.46), side + "Hand")

        # Dark Jonin Trousers, Bandages & Sandals (clean clearance over shins/calves)
        for s, side in ((1.0, "Left"), (-1.0, "Right")):
            outfit.add_grid(16, 12, lambda u, v, s=s: Vector((0.096 * s + lerp(0.060, 0.082, v) * math.sin(u * TAU), -0.006 - lerp(0.058, 0.080, v) * math.cos(u * TAU), lerp(0.220, 0.865, v))),
                            lambda u, v: (0.52 + u * 0.24, 0.52 + v * 0.44), lambda p, u, v: weight_leg(p), closed_u=True)
            outfit.add_box((0.102 * s, -0.088, 0.011), (0.048, 0.120, 0.012), (0.36, 0.02, 0.62, 0.22), side + "Foot")
            outfit.add_grid(14, 8, lambda u, v, s=s: Vector((0.100 * s + 0.056 * math.sin(u * TAU), -0.006 - 0.058 * math.cos(u * TAU), lerp(0.024, 0.250, v))),
                            lambda u, v: (0.36 + u * 0.24, 0.02 + v * 0.20), lambda p, u, v: weight_leg(p), closed_u=True)

        # Kakashi Iconic 3D Dark-Navy Shinobi Face Mask covering chin/mouth/nose cleanly (z = 1.34..1.458)!
        def mask_pos(u, v):
            ang = (u - 0.5) * TAU
            z = lerp(1.345, 1.458, v)
            rx = lerp(0.064, 0.092, smoothstep(0.0, 0.70, v))
            ry = lerp(0.068, 0.106, smoothstep(0.0, 0.75, v))
            # Sculpted nose ridge protrusion on mask front
            nose_bump = 0.015 * math.exp(-((ang / 0.25) ** 2)) * smoothstep(0.55, 0.95, v) if math.cos(ang) > 0 else 0.0
            return Vector((rx * math.sin(ang), 0.002 - (ry + nose_bump) * math.cos(ang), z))
        gear.add_grid(32, 10, mask_pos, lambda u, v: (0.66 + u * 0.12, 0.28 + v * 0.20), lambda p, u, v: "Head", closed_u=True)

        # Kakashi Iconic DIAGONALLY TILTED Konoha Headband covering Left Eye (+X)!
        def khb_pos(u, v):
            ang = (u - 0.5) * TAU
            ct, st = math.cos(ang), math.sin(ang)
            # Tilt downward on Left (+X) side to cover left Sharingan eye!
            tilt_z = -0.024 * st if ct > -0.2 else 0.0
            z = lerp(1.500, 1.546, v) + tilt_z
            return Vector((0.103 * st, 0.005 - (0.109 if ct > 0 else 0.118) * ct, z))
        gear.add_grid(36, 4, khb_pos, lambda u, v: (0.66 + u * 0.12, 0.28 + v * 0.20), lambda p, u, v: "Head", closed_u=True)
        gear.add_grid(16, 5, lambda u, v: Vector((0.104 * math.sin(lerp(-0.54, 0.54, u)), 0.005 - 0.114 * math.cos(lerp(-0.54, 0.54, u)), lerp(1.504, 1.542, v) - 0.024 * math.sin(lerp(-0.54, 0.54, u)))),
                      lambda u, v: (0.805 + u * 0.190, 0.268 + v * 0.224), lambda p, u, v: "Head")
        # Kakashi back headband knot tails (weighted cleanly to HeadbandTailL1/2 & R1/2 -> lively wind sway & 0 zero-weight bones!)
        for s_t, sfx in ((1.0, "L"), (-1.0, "R")):
            gear.add_grid(6, 8,
                lambda u, v, s_t=s_t: Vector((s_t * lerp(0.018, 0.068, v) + (u - 0.5) * 0.024, lerp(0.116, 0.285, v), lerp(1.522, 1.390, v))),
                lambda u, v: (0.66 + u * 0.12, 0.28 + v * 0.20),
                lambda p, u, v, sfx=sfx: w_blend(f"HeadbandTail{sfx}1", f"HeadbandTail{sfx}2", smoothstep(0.32, 0.72, v)))

    return body, outfit, gear


def build_hero(repo_root, prefix, style, target_height_m):
    hero_dir = os.path.join(repo_root, "Assets", "Game", "Characters", f"{prefix}Hero")
    tex_dir = os.path.join(hero_dir, "Textures")
    auth_dir = os.path.join(hero_dir, "Authoring~")
    os.makedirs(auth_dir, exist_ok=True)

    clear_scene()
    col = bpy.context.scene.collection
    mat_face  = make_material(f"{prefix}Hero_Face",  os.path.join(tex_dir, f"{prefix}_Face_BaseColor.png"))
    mat_hair  = make_material(f"{prefix}Hero_Hair",  os.path.join(tex_dir, f"{prefix}_Hair_BaseColor.png"))
    mat_cloth = make_material(f"{prefix}Hero_Cloth", os.path.join(tex_dir, f"{prefix}_Cloth_BaseColor.png"))

    # Build unscaled parts first to measure exact natural crown height, then calibrate cleanly to exact target_height_m!
    face_p = build_custom_face(mat_face, style)
    hair_p = build_custom_hair(mat_hair, style)
    body_p, outfit_p, gear_p = build_custom_body_outfit_gear(mat_cloth, style)
    all_parts = [face_p, hair_p, body_p, outfit_p, gear_p]

    min_z = min(v.z for p in all_parts for v in p.verts)
    max_z = max(v.z for p in all_parts for v in p.verts)
    scale_factor = target_height_m / max(0.5, (max_z - min_z))

    # Scale armature & all vertices identically so exact height == target_height_m (168 / 161 / 181 cm)!
    arm_obj = create_scaled_armature(col, prefix, scale_factor, style=style)
    for p in all_parts:
        scale_part_verts(p, scale_factor)

    lod0_objs = [p.build_object(col, arm_obj) for p in all_parts]
    clips = author_all_18_animations(arm_obj, scale_factor=scale_factor)
    lod1_objs = [create_lod_copy(o, "_LOD1", 0.52, col) for o in lod0_objs]
    lod2_objs = [create_lod_copy(o, "_LOD2", 0.28, col) for o in lod0_objs]

    def tris(o): return sum(max(0, len(poly.vertices) - 2) for poly in o.data.polygons)
    actual_min = min((o.matrix_world @ v.co).z for o in lod0_objs for v in o.data.vertices)
    actual_max = max((o.matrix_world @ v.co).z for o in lod0_objs for v in o.data.vertices)
    stats = {
        "character": f"{prefix}_Hero_Shippuden",
        "height_m": round(actual_max - actual_min, 4),
        "target_height_m": target_height_m,
        "bones": len(arm_obj.data.bones),
        "materials": 3,
        "clips": len(clips),
        "lod0_tris": sum(tris(o) for o in lod0_objs),
        "lod1_tris": sum(tris(o) for o in lod1_objs),
        "lod2_tris": sum(tris(o) for o in lod2_objs),
    }
    print(f"[TEAM7_HERO] {prefix}:", json.dumps(stats))
    with open(os.path.join(auth_dir, f"{prefix.lower()}_hero_stats.json"), "w", encoding="utf-8") as fp:
        json.dump(stats, fp, indent=2)

    blend_path = os.path.join(auth_dir, f"{prefix}_Hero_{int(round(target_height_m * 100))}.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    fbx_path = os.path.join(hero_dir, f"{prefix}_Hero.fbx")
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        object_types={'ARMATURE', 'MESH'},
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
        path_mode='AUTO',
        axis_forward='-Z',
        axis_up='Y'
    )
    print(f"[TEAM7_HERO] Exported {fbx_path} ({os.path.getsize(fbx_path)/(1024*1024):.2f} MB)")


def main():
    repo_root = os.getcwd()
    # Exact Shippuden heights specified: Sasuke 168cm, Sakura 161cm, Kakashi 181cm
    build_hero(repo_root, "Sasuke",  "sasuke",  1.680)
    build_hero(repo_root, "Sakura",  "sakura",  1.610)
    build_hero(repo_root, "Kakashi", "kakashi", 1.810)
    print("[TEAM7_HERO] All 3 Team 7 companion heroes authored & exported successfully!")


if __name__ == "__main__":
    main()
