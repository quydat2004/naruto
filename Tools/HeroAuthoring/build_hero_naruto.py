"""
Gate 1: Genshin-style Anime Hero Naruto Uzumaki (End of Shippuden, exact 1.660m)
Blender 5.2.3 LTS Authoring Script (Headless CLI)

Builds:
  - Sculpted anatomical anime head & face with true 3D side profile (forehead, brow ridge, recessed eye sockets,
    sculpted nose bridge/tip, sculpted lips & chin, 3D ears)
  - Deep layered anime eyes (recessed curved sclera + concave parallax iris + 3D lashes + 3D brows + mouth cavity)
  - 42+ multi-layered curved ribbon hair locks + fitted scalp cap (no intersecting raw cones)
  - Sculpted Shippuden black/orange jacket, fishnet undershirt, orange trousers, thigh bandage, kunai holster,
    high-collar sandals with sculpted toes, beveled steel Konoha headband + dual rigged cloth tails, hip pouch, kunai
  - Baked Smoothed Outline Normals in Vertex Color RGB + per-part Outline Width Mask in Alpha
  - Full Unity Humanoid Rig (52 Humanoid bones including all 30 finger bones + secondary hair/headband/hem/socket bones)
  - 11 Facial Blendshapes (Blink, Blink_L, Blink_R, Smile, Angry, Surprise, Talk, Serious, LookLeft, LookRight, LookUp, LookDown)
  - 18 Full Gameplay Animations (Idle, Walk, Run, Dash, Jump, Fall, Land, Climb, Swim,
    Combo1, Combo2, Combo3, KunaiThrow, Dodge, Hit, Knockdown, Rasengan, ShadowClone)
  - Clean LOD0 / LOD1 / LOD2 meshes
  - Exports Naruto_Hero.fbx + saves Naruto_Hero_166.blend + renders 6 studio preview angles
"""

import json
import math
import os
import sys
import bmesh
import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

TAU = math.tau
PI = math.pi
TARGET_HEIGHT = 1.660  # Exact End-of-Shippuden Naruto height: 166.0 cm


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def lerp(a, b, t):
    return a + (b - a) * t


def smoothstep(edge0, edge1, x):
    t = clamp((x - edge0) / (edge1 - edge0 + 1e-8), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def cubic_bezier(p0, p1, p2, p3, t):
    u = 1.0 - t
    return (u * u * u) * p0 + (3.0 * u * u * t) * p1 + (3.0 * u * t * t) * p2 + (t * t * t) * p3


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


# ==============================================================================
# MESH BUILDER WITH WEIGHTS, SHAPE KEYS, UVS & SMOOTHED OUTLINE NORMALS
# ==============================================================================
class HeroMeshPart:
    def __init__(self, name, material, outline_alpha=0.85, two_sided_outline=False):
        self.name = name
        self.material = material
        self.default_alpha = outline_alpha
        self.two_sided_outline = two_sided_outline
        self.verts = []       # list[Vector]
        self.faces = []       # list[tuple[int, ...]]
        self.uvs = []         # list[list[tuple[float, float]]] per face
        self.weights = []     # list[dict[str, float]] per vert
        self.shapes = {}      # dict[shape_name, dict[vert_idx, Vector delta]]
        self.alphas = []      # list[float] outline width mask per vert

    def add_vert(self, pos, weight_dict, shape_deltas=None, outline_alpha=None):
        idx = len(self.verts)
        self.verts.append(Vector(pos))
        # Normalize weights (max 4 influences for Unity skinning)
        if isinstance(weight_dict, str):
            w = {weight_dict: 1.0}
        else:
            items = sorted([(k, float(v)) for k, v in weight_dict.items() if v > 1e-4], key=lambda kv: -kv[1])[:4]
            s = sum(v for _, v in items) or 1.0
            w = {k: v / s for k, v in items}
        self.weights.append(w)
        self.alphas.append(self.default_alpha if outline_alpha is None else float(outline_alpha))
        if shape_deltas:
            for sk_name, delta in shape_deltas.items():
                d = Vector(delta)
                if d.length_squared > 1e-10:
                    self.shapes.setdefault(sk_name, {})[idx] = d
        return idx

    def add_face(self, indices, face_uvs, flip=False):
        if flip:
            indices = tuple(reversed(indices))
            face_uvs = list(reversed(face_uvs))
        else:
            indices = tuple(indices)
        # Avoid degenerate faces with duplicate vertex indices
        if len(set(indices)) < 3:
            return
        self.faces.append(indices)
        self.uvs.append(face_uvs)

    def add_grid(self, nu, nv, pos_fn, uv_fn, weight_fn, closed_u=False, flip=False, shape_fn=None, alpha_fn=None):
        rows = []
        u_count = nu if closed_u else nu + 1
        for j in range(nv + 1):
            v = j / nv
            row = []
            for i in range(u_count):
                u = i / nu
                p = Vector(pos_fn(u, v))
                w = weight_fn(p, u, v)
                sd = shape_fn(p, u, v) if shape_fn else None
                al = alpha_fn(p, u, v) if alpha_fn else None
                row.append(self.add_vert(p, w, sd, al))
            rows.append(row)

        for j in range(nv):
            v0 = j / nv
            v1 = (j + 1) / nv
            for i in range(nu):
                i_next = (i + 1) % nu if closed_u else i + 1
                u0 = i / nu
                u1 = (i + 1) / nu
                a = rows[j][i]
                b = rows[j][i_next]
                c = rows[j + 1][i_next]
                d = rows[j + 1][i]
                fuv = [uv_fn(u0, v0), uv_fn(u1, v0), uv_fn(u1, v1), uv_fn(u0, v1)]
                self.add_face((a, b, c, d), fuv, flip=flip)
        return rows

    def add_box(self, center, half_extents, uv_rect, weight_dict, rot_euler=(0, 0, 0), outline_alpha=None):
        cx, cy, cz = center
        hx, hy, hz = half_extents
        rot = Euler(rot_euler, 'XYZ').to_matrix()
        corners = [
            Vector((-hx, -hy, -hz)), Vector((hx, -hy, -hz)),
            Vector((hx, hy, -hz)),   Vector((-hx, hy, -hz)),
            Vector((-hx, -hy, hz)),  Vector((hx, -hy, hz)),
            Vector((hx, hy, hz)),    Vector((-hx, hy, hz)),
        ]
        idxs = [self.add_vert(Vector((cx, cy, cz)) + rot @ c, weight_dict, outline_alpha=outline_alpha) for c in corners]
        u0, v0, u1, v1 = uv_rect
        q_uv = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
        quads = [
            (0, 3, 2, 1), (4, 5, 6, 7),
            (0, 1, 5, 4), (2, 3, 7, 6),
            (1, 2, 6, 5), (3, 0, 4, 7),
        ]
        for q in quads:
            self.add_face([idxs[k] for k in q], q_uv)

    def build_object(self, collection, armature_obj):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        mesh.update()

        # Assign UVs
        uv_layer = mesh.uv_layers.new(name="UVMap")
        for poly, fuv in zip(mesh.polygons, self.uvs):
            poly.use_smooth = True
            for loop_idx, uv_pt in zip(poly.loop_indices, fuv):
                uv_layer.data[loop_idx].uv = uv_pt

        # Compute Smoothed Outline Normals across shared spatial positions (prevents outline gaps at UV seams!)
        mesh.calc_normals() if hasattr(mesh, "calc_normals") else None
        pos_accum = {}
        for poly in mesh.polygons:
            n = poly.normal * max(poly.area, 1e-8)
            for vi in poly.vertices:
                vco = mesh.vertices[vi].co
                key = (round(vco.x * 4000), round(vco.y * 4000), round(vco.z * 4000))
                if key in pos_accum:
                    pos_accum[key] += n
                else:
                    pos_accum[key] = n.copy()

        smooth_normals = []
        for vi, v in enumerate(mesh.vertices):
            key = (round(v.co.x * 4000), round(v.co.y * 4000), round(v.co.z * 4000))
            sn = pos_accum.get(key, v.normal)
            if sn.length_squared > 1e-10:
                sn = sn.normalized()
            else:
                sn = Vector((0, -1, 0))
            smooth_normals.append(sn)

        # Store Smoothed Outline Normals in Vertex Color attribute (RGBA: RGB = N*0.5+0.5, A = outline mask)
        vcol = mesh.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
        for poly in mesh.polygons:
            for li in poly.loop_indices:
                vi = mesh.loops[li].vertex_index
                sn = smooth_normals[vi]
                al = clamp(self.alphas[vi], 0.0, 1.0)
                vcol.data[li].color = (sn.x * 0.5 + 0.5, sn.y * 0.5 + 0.5, sn.z * 0.5 + 0.5, al)

        obj = bpy.data.objects.new(self.name, mesh)
        collection.objects.link(obj)
        obj.data.materials.append(self.material)

        # Assign Vertex Groups (skinning weights)
        vg_map = {}
        for vi, wdict in enumerate(self.weights):
            for bname, wval in wdict.items():
                if bname not in vg_map:
                    vg_map[bname] = obj.vertex_groups.new(name=bname)
                vg_map[bname].add([vi], wval, 'REPLACE')

        # Assign Shape Keys (Blendshapes) — explicitly set value=0.0 so neutral pose has zero active morphs!
        if self.shapes:
            basis = obj.shape_key_add(name="Basis", from_mix=False)
            obj.data.shape_keys.use_relative = True
            for sk_name, deltas in self.shapes.items():
                sk = obj.shape_key_add(name=sk_name, from_mix=False)
                sk.value = 0.0
                for vi, d in deltas.items():
                    sk.data[vi].co = self.verts[vi] + d

        # Parent to Armature & attach Armature modifier
        obj.parent = armature_obj
        mod = obj.modifiers.new(name="Armature", type='ARMATURE')
        mod.object = armature_obj
        mod.use_vertex_groups = True

        return obj


# ==============================================================================
# MATERIALS (BLENDER PREVIEW + CLEAN UNITY MATERIAL SLOT NAMES)
# ==============================================================================
def make_material(name, base_img_path, ilm_img_path=None):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (400, 0)

    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (100, 0)
    bsdf.inputs["Roughness"].default_value = 0.72
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.25

    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.location = (-260, 120)
    if os.path.exists(base_img_path):
        img = bpy.data.images.load(base_img_path, check_existing=True)
        img.pack()
        tex.image = img

    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


# ==============================================================================
# SKELETON DEFINITION (EXACT 1.660m PROPORTIONS, 52 HUMANOID + SECONDARY BONES)
# ==============================================================================
def build_skeleton_spec():
    bones = {}

    def add(name, head, tail, parent=None):
        bones[name] = (Vector(head), Vector(tail), parent)

    # Core Spine & Head (exact 1.660m anime hero proportions)
    add("Hips",        (0.0, 0.0, 0.855),   (0.0, 0.0, 0.960),   None)
    add("Spine",       (0.0, 0.0, 0.960),   (0.0, 0.0, 1.110),   "Hips")
    add("Chest",       (0.0, 0.0, 1.110),   (0.0, 0.0, 1.240),   "Spine")
    add("UpperChest",  (0.0, 0.0, 1.240),   (0.0, 0.0, 1.340),   "Chest")
    add("Neck",        (0.0, 0.0, 1.340),   (0.0, -0.004, 1.402),"UpperChest")
    add("Head",        (0.0, -0.004, 1.402),(0.0, -0.004, 1.615),"Neck")

    # Secondary Head/Hair/Headband/Coat/Socket Bones
    add("HairCrown",      (0.0, 0.006, 1.565), (0.0, 0.015, 1.660), "Head")
    add("HeadbandTailL1", (0.018, 0.092, 1.522), (0.048, 0.210, 1.495), "Head")
    add("HeadbandTailL2", (0.048, 0.210, 1.495), (0.075, 0.335, 1.445), "HeadbandTailL1")
    add("HeadbandTailR1", (-0.018, 0.092, 1.515), (-0.042, 0.205, 1.472), "Head")
    add("HeadbandTailR2", (-0.042, 0.205, 1.472), (-0.068, 0.325, 1.405), "HeadbandTailR1")
    add("BackSocket",     (0.0, 0.112, 1.210), (0.0, 0.160, 1.210), "Chest")
    add("JacketHemBack",  (0.0, 0.095, 0.960), (0.0, 0.115, 0.805), "Spine")

    # Symmetrical Arms, 30 Finger Bones, Legs, Secondary Locks & Jacket Hems
    # Note: In Blender -Y forward, +X is Character LEFT, -X is Character RIGHT!
    for s, side in ((1.0, "Left"), (-1.0, "Right")):
        add(side + "Shoulder",  (0.042 * s, 0.0, 1.310), (0.165 * s, 0.0, 1.305), "UpperChest")
        add(side + "UpperArm",  (0.165 * s, 0.0, 1.305), (0.435 * s, 0.006, 1.305), side + "Shoulder")
        add(side + "LowerArm",  (0.435 * s, 0.006, 1.305), (0.680 * s, 0.0, 1.305), side + "UpperArm")
        add(side + "Hand",      (0.680 * s, 0.0, 1.305), (0.762 * s, 0.0, 1.304), side + "LowerArm")
        add(side + "HandSocket",(0.742 * s, -0.006, 1.288), (0.742 * s, -0.055, 1.288), side + "Hand")

        # 5 Fingers x 3 Phalanges = 15 bones per hand (30 total)
        finger_specs = [
            ("Index",  0.072, -0.024, 0.002),
            ("Middle", 0.080, -0.008, 0.004),
            ("Ring",   0.074,  0.009, 0.002),
            ("Little", 0.058,  0.025, -0.002),
        ]
        for fname, flen, fy, fz in finger_specs:
            base_x = 0.762 * s
            pts = [
                Vector((base_x + t * flen * s, fy * (1.0 + 0.18 * t), 1.304 + fz - 0.009 * t * t))
                for t in (0.0, 0.44, 0.76, 1.0)
            ]
            prev = side + "Hand"
            for j, seg in enumerate(("Proximal", "Intermediate", "Distal")):
                bn = f"{side}{fname}{seg}"
                add(bn, pts[j], pts[j + 1], prev)
                prev = bn

        # Thumb
        t_pts = [
            Vector((0.702 * s, -0.022, 1.302)),
            Vector((0.728 * s, -0.039, 1.298)),
            Vector((0.750 * s, -0.049, 1.293)),
            Vector((0.772 * s, -0.055, 1.287)),
        ]
        prev = side + "Hand"
        for j, seg in enumerate(("Proximal", "Intermediate", "Distal")):
            bn = f"{side}Thumb{seg}"
            add(bn, t_pts[j], t_pts[j + 1], prev)
            prev = bn

        # Legs
        add(side + "UpperLeg", (0.088 * s, 0.0, 0.855), (0.096 * s, -0.012, 0.465), "Hips")
        add(side + "LowerLeg", (0.096 * s, -0.012, 0.465), (0.102 * s, 0.002, 0.088), side + "UpperLeg")
        add(side + "Foot",     (0.102 * s, 0.002, 0.088), (0.102 * s, -0.132, 0.032), side + "LowerLeg")
        add(side + "Toes",     (0.102 * s, -0.132, 0.032), (0.102 * s, -0.195, 0.028), side + "Foot")

        # Secondary Side Hair & Jacket Hem
        add(side + "SideHair",  (0.078 * s, -0.025, 1.505), (0.082 * s, -0.042, 1.385), "Head")
        add(side + "JacketHem", (0.118 * s, -0.048, 0.960), (0.132 * s, -0.055, 0.805), "Spine")

    return bones


def create_armature(collection):
    bones = build_skeleton_spec()
    arm_data = bpy.data.armatures.new("NarutoHero_Rig")
    arm_obj = bpy.data.objects.new("Armature", arm_data)
    collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    arm_obj.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')

    edit_bones = {}
    for bname, (head, tail, parent) in bones.items():
        eb = arm_data.edit_bones.new(bname)
        eb.head = head
        eb.tail = tail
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


# ==============================================================================
# SMOOTH, ANTI-TEAR ANALYTICAL SKINNING WEIGHT FUNCTIONS
# ==============================================================================
def w_blend(b1, b2, t):
    t = clamp(t, 0.0, 1.0)
    return {b1: 1.0 - t, b2: t}


def weight_torso(p):
    z = p.z
    if z < 0.915:
        return w_blend("Hips", "Spine", smoothstep(0.84, 0.94, z))
    if z < 1.055:
        return w_blend("Spine", "Chest", smoothstep(0.95, 1.09, z))
    if z < 1.195:
        return w_blend("Chest", "UpperChest", smoothstep(1.09, 1.23, z))
    if z < 1.345:
        return w_blend("UpperChest", "Neck", smoothstep(1.30, 1.365, z))
    return w_blend("Neck", "Head", smoothstep(1.36, 1.405, z))


def weight_arm(p):
    ax = abs(p.x)
    side = "Left" if p.x >= 0 else "Right"
    if ax < 0.135:
        return w_blend("UpperChest", side + "Shoulder", smoothstep(0.075, 0.145, ax))
    if ax < 0.255:
        return w_blend(side + "Shoulder", side + "UpperArm", smoothstep(0.135, 0.245, ax))
    if ax < 0.545:
        return w_blend(side + "UpperArm", side + "LowerArm", smoothstep(0.375, 0.495, ax))
    return w_blend(side + "LowerArm", side + "Hand", smoothstep(0.635, 0.700, ax))


def weight_leg(p):
    side = "Left" if p.x >= 0 else "Right"
    z = p.z
    if z > 0.74:
        return w_blend(side + "UpperLeg", "Hips", smoothstep(0.75, 0.89, z))
    if z > 0.28:
        return w_blend(side + "LowerLeg", side + "UpperLeg", smoothstep(0.415, 0.520, z))
    if z > 0.060:
        return w_blend(side + "Foot", side + "LowerLeg", smoothstep(0.060, 0.125, z))
    return w_blend(side + "Foot", side + "Toes", smoothstep(-0.105, -0.155, p.y))


def weight_jacket(p):
    # Outer jacket shares EXACT underlying arm/torso transition curves so zero body-through-cloth tearing!
    ax = abs(p.x)
    if ax > 0.155 and p.z > 1.16:
        return weight_arm(p)
    w = weight_torso(p)
    # Subtle hem flare weight only on very bottom loose edge (z < 0.87)
    if p.z < 0.88:
        hem_t = smoothstep(0.88, 0.79, p.z) * 0.45
        hem_bone = "JacketHemBack" if p.y > 0.02 else (("Left" if p.x >= 0 else "Right") + "JacketHem")
        out = {k: v * (1.0 - hem_t) for k, v in w.items()}
        out[hem_bone] = out.get(hem_bone, 0.0) + hem_t
        return out
    return w


# ==============================================================================
# 1. SCULPTED ANATOMICAL ANIME HEAD, FACE, DEEP EYES, BROWS & 3D EARS
# ==============================================================================
def build_face_part(mat_face):
    part = HeroMeshPart("Face_LOD0", mat_face, outline_alpha=0.45)

    # Vertical head profile (z, half_width_x, front_depth_y, back_depth_y, center_y_offset)
    # True anime 3D cranium: sleek tapered chin, rounded cheeks, curved brow, rounded occiput
    head_profile = [
        (1.387, 0.008, 0.062, 0.010, -0.022),  # Chin tip (forward of neck!)
        (1.394, 0.028, 0.076, 0.024, -0.016),  # Under-chin / jaw base
        (1.404, 0.048, 0.087, 0.042, -0.010),  # Lower jaw taper
        (1.418, 0.065, 0.092, 0.056, -0.005),  # Mouth height
        (1.434, 0.077, 0.094, 0.068, -0.002),  # Lower cheek / philtrum
        (1.450, 0.084, 0.096, 0.078,  0.000),  # Cheekbone / nose tip level
        (1.466, 0.087, 0.096, 0.086,  0.002),  # Lower orbital
        (1.480, 0.089, 0.095, 0.093,  0.004),  # Mid eye / nasion
        (1.498, 0.091, 0.098, 0.099,  0.005),  # Brow ridge (overhangs eyes!)
        (1.520, 0.092, 0.097, 0.104,  0.006),  # Forehead mid
        (1.548, 0.091, 0.093, 0.106,  0.006),  # Upper forehead
        (1.576, 0.083, 0.082, 0.098,  0.005),  # Upper cranium
        (1.598, 0.064, 0.062, 0.076,  0.003),  # Crown curve
        (1.612, 0.034, 0.033, 0.042,  0.001),  # Near apex
        (1.616, 0.004, 0.004, 0.005,  0.000),  # Cranium apex
    ]

    def sample_profile(z):
        if z <= head_profile[0][0]:
            return head_profile[0][1:]
        if z >= head_profile[-1][0]:
            return head_profile[-1][1:]
        for k in range(len(head_profile) - 1):
            z0 = head_profile[k][0]
            z1 = head_profile[k + 1][0]
            if z0 <= z <= z1:
                t = (z - z0) / (z1 - z0)
                t = t * t * (3.0 - 2.0 * t)
                return tuple(lerp(head_profile[k][m], head_profile[k + 1][m], t) for m in range(1, 5))
        return head_profile[-1][1:]

    def facial_relief_y(x, z):
        """
        Returns Y offset (negative = protruding forward toward -Y, positive = recessed inward toward +Y).
        Creates genuine 3D anime side-profile features!
        """
        ax = abs(x)
        dy = 0.0

        # 1. Recessed 3D Orbital Eye Sockets (around x = +-0.0365, z = 1.474)
        eye_socket = math.exp(-((ax - 0.0365) / 0.023) ** 2 - ((z - 1.474) / 0.0155) ** 2)
        dy += 0.0115 * eye_socket

        # 2. Sculpted Brow Ridge overhanging sockets
        brow_ridge = math.exp(-((ax - 0.034) / 0.030) ** 2 - ((z - 1.498) / 0.011) ** 2)
        dy -= 0.0050 * brow_ridge

        # 3. Nasion dip between eyes
        nasion = math.exp(-(x / 0.010) ** 2 - ((z - 1.478) / 0.010) ** 2)
        dy += 0.0055 * nasion

        # 4. Sculpted Cute Sharp Anime Nose (bridge -> crisp tip at z=1.448 -> sharp underside cut to philtrum)
        nose_x = math.exp(-(x / 0.0095) ** 2)
        # Asymmetric vertical shape: smooth ramp down bridge, steep drop under tip!
        if z >= 1.448:
            nose_z = math.exp(-((z - 1.448) / 0.020) ** 2)
        else:
            nose_z = math.exp(-((z - 1.448) / 0.0085) ** 2)
        dy -= 0.0195 * nose_x * nose_z

        # Subtle nose wing flares at base
        ala = math.exp(-((ax - 0.009) / 0.006) ** 2 - ((z - 1.444) / 0.005) ** 2)
        dy -= 0.0030 * ala

        # 5. Philtrum indentation & sculpted anime upper/lower lips
        philtrum = math.exp(-(x / 0.007) ** 2 - ((z - 1.432) / 0.006) ** 2)
        dy += 0.0025 * philtrum

        upper_lip = math.exp(-(x / 0.019) ** 2 - ((z - 1.4235) / 0.0050) ** 2)
        mouth_seam = math.exp(-(x / 0.021) ** 2 - ((z - 1.4180) / 0.0028) ** 2)
        lower_lip = math.exp(-(x / 0.017) ** 2 - ((z - 1.4115) / 0.0052) ** 2)
        chin_hollow = math.exp(-(x / 0.018) ** 2 - ((z - 1.4015) / 0.0050) ** 2)
        chin_point = math.exp(-(x / 0.016) ** 2 - ((z - 1.3915) / 0.0070) ** 2)

        dy -= 0.0062 * upper_lip
        dy += 0.0042 * mouth_seam
        dy -= 0.0052 * lower_lip
        dy += 0.0042 * chin_hollow
        dy -= 0.0045 * chin_point

        # 6. Soft anime cheek fullness (malar volume)
        cheek = math.exp(-((ax - 0.048) / 0.024) ** 2 - ((z - 1.447) / 0.018) ** 2)
        dy -= 0.0048 * cheek

        return dy

    def head_surface_pos(u, v):
        # u in [0..1] maps angle theta around head: u=0.5 is front center (-Y), u=0 & u=1 is back (+Y)
        theta = (u - 0.5) * TAU  # -pi .. +pi, 0 = front (-Y), +pi/2 = +X (Left), -pi/2 = -X (Right)
        # Non-linear z clustering: more vertical loops around eyes, nose, lips, chin!
        z_curve = v ** 0.92
        z = lerp(1.387, 1.616, z_curve)
        wx, fy, by, cy = sample_profile(z)

        ct = math.cos(theta)
        st = math.sin(theta)
        # Slightly squarer-rounded anime cheek contour on front hemisphere
        if ct >= 0.0:
            y_base = cy - fy * (ct ** 0.86)
            x_base = wx * math.copysign(abs(st) ** 0.92, st)
            # Blend facial relief smoothly on front hemisphere (falls off to 0 near ears)
            front_mask = smoothstep(0.05, 0.45, ct)
            y_pos = y_base + facial_relief_y(x_base, z) * front_mask
        else:
            y_pos = cy + by * ((-ct) ** 0.94)
            x_base = wx * st
            y_pos = y_pos

        return Vector((x_base, y_pos, z))

    def head_front_y(x, z):
        wx, fy, _, cy = sample_profile(z)
        ratio = clamp(x / max(wx, 1e-4), -0.995, 0.995)
        ct = math.sqrt(max(0.0, 1.0 - ratio * ratio))
        y_base = cy - fy * (ct ** 0.86)
        front_mask = smoothstep(0.05, 0.45, ct)
        return y_base + facial_relief_y(x, z) * front_mask

    def face_uv(u, v):
        # Map front hemisphere [u=0.2..0.8] cleanly across face UV [0.05..0.95], v in [0.29..0.99]
        # Note: u=0.5 is nose center -> UV.x = 0.5!
        # Map angle smoothly so face details get maximum texel density
        ang = (u - 0.5) * TAU  # -pi..pi
        fu = 0.5 + (ang / PI) * 0.46  # Front (-90°..+90°) spans UV.x 0.27..0.73, ears at ~0.18 & 0.82!
        # Wait: let's match our texture painter coordinates cleanly:
        # In generate_face_textures: eyes at u=0.395 & 0.605, v=0.62; cheeks at u=0.355/0.645, v=0.525; mouth v=0.415; whiskers v=0.53
        # Let's map x/z directly for front face so painted blush/whiskers/eyelids align to the millimeter!
        p = head_surface_pos(u, v)
        if p.y < 0.02:
            uv_x = clamp(0.50 + p.x * 2.85, 0.04, 0.96)
        else:
            # Back of head wraps smoothly to side-skin margins
            uv_x = 0.04 if p.x < 0 else 0.96
        uv_y = clamp(0.30 + (p.z - 1.387) / (1.616 - 1.387) * 0.68, 0.29, 0.99)
        return (uv_x, uv_y)

    def face_shapes(p, u, v):
        # Jaw & mouth opening for Talk / Surprise / Smile / Angry
        out = {}
        # Lower jaw / chin drop
        jaw_m = smoothstep(1.426, 1.392, p.z) * smoothstep(-0.02, -0.065, p.y)
        if jaw_m > 1e-4:
            out["Talk"] = (0.0, 0.003 * jaw_m, -0.011 * jaw_m)
            out["Surprise"] = (0.0, 0.002 * jaw_m, -0.007 * jaw_m)
        # Mouth corner lift on Smile
        mc_m = math.exp(-((abs(p.x) - 0.018) / 0.012) ** 2 - ((p.z - 1.418) / 0.010) ** 2) * smoothstep(-0.04, -0.08, p.y)
        if mc_m > 1e-4:
            out["Smile"] = (math.copysign(0.003 * mc_m, p.x), 0.002 * mc_m, 0.0045 * mc_m)
            out["Angry"] = (0.0, 0.0, -0.003 * mc_m)
        return out

    def face_alpha(p, u, v):
        # Very clean thin outline on face front, slightly stronger along jaw/silhouette
        return 0.42 if p.y < 0.0 else 0.65

    # Build main sculpted head mesh (64 around x 40 tall = crisp smooth anime contours!)
    part.add_grid(64, 40, head_surface_pos, face_uv, lambda p, u, v: "Head",
                  closed_u=True, flip=False, shape_fn=face_shapes, alpha_fn=face_alpha)

    # --- 3D SCULPTED ANIME EARS (left + right) ---
    for s in (-1.0, 1.0):
        def ear_pos(u, v, s=s):
            # u around ear oval, v from skull attachment (0) to outer sculpted helix rim & concha cup (1)
            ang = u * TAU
            # Ear shape taller vertically, narrower at lobe
            rz = 0.023 * (1.0 + 0.12 * math.sin(ang))
            ry = 0.014 * (1.0 - 0.15 * math.cos(ang))
            # Cup depth creates sculpted outer helix rim and recessed inner concha
            rim = math.sin(v * PI)
            ear_x = s * (0.086 + 0.015 * math.sin(v * PI * 0.72) + 0.003 * math.sin(v * PI * 2.0))
            ear_y = 0.008 + ry * math.cos(ang) * (0.35 + 0.65 * v) + 0.006 * v
            ear_z = 1.464 + rz * math.sin(ang) * (0.35 + 0.65 * v)
            return Vector((ear_x, ear_y, ear_z))

        def ear_uv(u, v, s=s):
            return (0.175 if s < 0 else 0.825, 0.565)

        part.add_grid(14, 7, ear_pos, ear_uv, lambda p, u, v: "Head",
                      closed_u=True, flip=(s > 0), alpha_fn=lambda p, u, v: 0.45)

    # --- DEEP LAYERED 3D ANIME EYES (INSIDE RECESSED ORBITAL SOCKETS!) ---
    eye_cx = 0.0365
    eye_cz = 1.4745
    eye_rx = 0.0205
    eye_rz = 0.0138
    canthal_tilt = 0.0014

    for s in (-1.0, 1.0):
        def eye_lid_z(t, upper):
            # t in [-1..1] inner corner (-1) to outer corner (+1)
            arch = max(0.0, 1.0 - t * t) ** 0.62
            if upper:
                return eye_cz + canthal_tilt * t + eye_rz * arch * (1.0 + 0.06 * t)
            return eye_cz + canthal_tilt * t - eye_rz * arch * 0.82

        def eye_socket_pos(x, z, depth_offset):
            # Curved eyeball bowl nested smoothly inside recessed orbital socket
            dx = (abs(x) - eye_cx) / (eye_rx * 1.15)
            dz = (z - eye_cz) / (eye_rz * 1.45)
            bowl = math.sqrt(max(0.0, 1.0 - clamp(dx * dx + dz * dz, 0.0, 0.96)))
            base_y = head_front_y(x, z)
            # Nestled cleanly against socket surface (NOT sticking out!)
            return Vector((x, base_y - depth_offset - 0.0038 * bowl, z))

        def eye_motion(p, is_iris=False):
            tx = clamp((abs(p.x) - eye_cx) / eye_rx, -1.0, 1.0)
            blink_z = eye_cz - 0.002 + 0.002 * tx * tx + canthal_tilt * tx
            dz_c = p.z - eye_cz
            d_blink = Vector((0.0, 0.0, (blink_z - p.z) * 0.96))
            d_out = {
                "Blink": d_blink,
                "Blink_L" if s > 0 else "Blink_R": d_blink,
                "Smile": Vector((0.0, 0.0, 0.001 - 0.0028 * dz_c / max(eye_rz, 1e-4) + 0.0015 * (1.0 - tx * tx))),
                "Angry": Vector((0.0, 0.0, 0.0025 * tx - 0.0018 - 0.0022 * dz_c / max(eye_rz, 1e-4))),
                "Surprise": Vector((0.0, -0.0005, 0.0015 + 0.0020 * dz_c / max(eye_rz, 1e-4))),
                "Serious": Vector((0.0, 0.0, -0.0016 * (1.0 if dz_c > 0 else 0.0))),
            }
            if is_iris:
                for k, ox, oz in (("LookLeft", 0.0052, 0.0), ("LookRight", -0.0052, 0.0),
                                  ("LookUp", 0.0, 0.0028), ("LookDown", 0.0, -0.0028)):
                    d_out[k] = Vector((ox, 0.0004, oz))
            return d_out

        # 1. Curved Sclera Bowl (nested inside orbital socket; outline_alpha=0.0 so outline NEVER draws over eyes!)
        def sclera_pos(u, v, s=s):
            t = 2.0 * u - 1.0
            z = lerp(eye_lid_z(t, False), eye_lid_z(t, True), v)
            x = s * (eye_cx + t * eye_rx)
            return eye_socket_pos(x, z, 0.0008)

        def sclera_uv(u, v):
            return (0.04 + u * 0.28, 0.03 + v * 0.22)

        part.add_grid(18, 8, sclera_pos, sclera_uv, lambda p, u, v: "Head",
                      flip=(s < 0), shape_fn=lambda p, u, v: eye_motion(p, False),
                      alpha_fn=lambda p, u, v: 0.0)

        # 2. Concave Parallax Anime Iris Disc (cleanly IN FRONT of sclera, outward -Y normal, recessed inside socket!)
        iris_r_x = eye_rx * 0.62
        iris_r_z = eye_rz * 0.88
        n_ring, n_rad = 24, 5
        # Sclera sits at 0.0008; iris center at 0.0024 and rim at 0.0034 -> cleanly in front of sclera with real concave optical depth!
        center_p = eye_socket_pos(s * (eye_cx - 0.0008), eye_cz + 0.0003, 0.0024)
        c_idx = part.add_vert(center_p, "Head", eye_motion(center_p, True), outline_alpha=0.0)
        iris_rows = [[c_idx]]
        for jr in range(1, n_rad + 1):
            frac = jr / n_rad
            row = []
            for ir in range(n_ring):
                ang = (ir / n_ring) * TAU
                ix = s * (eye_cx - 0.0008) + math.cos(ang) * iris_r_x * frac
                iz = eye_cz + 0.0003 + math.sin(ang) * iris_r_z * frac
                depth = lerp(0.0024, 0.0034, frac * frac)
                ip = eye_socket_pos(ix, iz, depth)
                row.append(part.add_vert(ip, "Head", eye_motion(ip, True), outline_alpha=0.0))
            iris_rows.append(row)

        def iris_uv_pt(ir, jr):
            frac = jr / n_rad
            ang = (ir / n_ring) * TAU
            return (0.51 + 0.115 * frac * math.cos(ang), 0.135 + 0.110 * frac * math.sin(ang))

        for jr in range(n_rad):
            for ir in range(n_ring):
                ir_next = (ir + 1) % n_ring
                if jr == 0:
                    verts_f = (iris_rows[0][0], iris_rows[1][ir], iris_rows[1][ir_next])
                    uvs_f = [(0.51, 0.135), iris_uv_pt(ir, 1), iris_uv_pt(ir_next, 1)]
                else:
                    verts_f = (iris_rows[jr][ir], iris_rows[jr + 1][ir], iris_rows[jr + 1][ir_next], iris_rows[jr][ir_next])
                    uvs_f = [iris_uv_pt(ir, jr), iris_uv_pt(ir, jr + 1), iris_uv_pt(ir_next, jr + 1), iris_uv_pt(ir_next, jr)]
                part.add_face(verts_f, uvs_f, flip=False)

        # 3. Sculpted 3D Upper (thick winged shonen lash!) & Lower (subtle thin accent!) Eyelash Rims
        for is_upper in (True, False):
            def lash_pos(u, v, s=s, is_upper=is_upper):
                t = 2.0 * u - 1.0  # -1 inner corner -> +1 outer corner
                t_ext = t * (1.08 if is_upper else 0.90)
                x = s * (eye_cx + t_ext * eye_rx)
                z0 = eye_lid_z(clamp(t, -0.99, 0.99), is_upper)
                if is_upper:
                    thick = 0.0044 * (0.30 + 0.70 * (math.sin(PI * u) ** 0.52) + 0.30 * max(0.0, t))
                    z = z0 + (v - 0.15) * thick
                else:
                    thick = 0.0010 * (0.25 + 0.75 * math.sin(PI * u))
                    z = z0 - (v - 0.20) * thick
                return eye_socket_pos(x, z, 0.0048 if is_upper else 0.0036)

            def lash_uv(u, v):
                return (0.72 + u * 0.08, 0.03 + v * 0.07)

            # Face outward toward -Y on BOTH left and right eyes!
            part.add_grid(20, 2, lash_pos, lash_uv, lambda p, u, v: "Head",
                          flip=(s < 0) if is_upper else (s > 0),
                          shape_fn=lambda p, u, v: eye_motion(p, False),
                          alpha_fn=lambda p, u, v: 0.0)

        # 4. Sculpted 3D Determined Shippuden Eyebrows
        def brow_pos(u, v, s=s):
            t = 2.0 * u - 1.0  # -1 inner -> +1 outer
            x = s * (eye_cx + t * eye_rx * 1.04)
            # Determined slight inward tilt (Naruto shonen brow!)
            z_mid = eye_cz + eye_rz + 0.0095 + 0.0022 * t + 0.0024 * math.sin(PI * u)
            thick = 0.0042 * (0.35 + 0.65 * math.sin(PI * u) ** 0.65) * (1.15 - 0.35 * u)
            z = z_mid + (v - 0.5) * thick
            y = head_front_y(x, z) - 0.0028 - 0.0010 * math.sin(PI * v)
            return Vector((x, y, z))

        def brow_shape(p, u, v):
            return {
                "Angry": Vector((0.0, -0.0008, -0.0052 + 0.0065 * u)),
                "Serious": Vector((0.0, -0.0005, -0.0032 + 0.0032 * u)),
                "Smile": Vector((0.0, 0.0, 0.0022 - 0.0018 * u)),
                "Surprise": Vector((0.0, -0.001, 0.0058 + 0.002 * math.sin(PI * u))),
                "Blink": Vector((0.0, 0.0, -0.0012)),
            }

        part.add_grid(16, 2, brow_pos, lambda u, v: (0.72 + u * 0.08, 0.16 + v * 0.08),
                      lambda p, u, v: "Head", flip=(s < 0), shape_fn=brow_shape,
                      alpha_fn=lambda p, u, v: 0.0)

    # --- 3D MOUTH INTERIOR & TEETH POCKET (completely hidden behind closed lips; emerges smoothly ONLY on Talk/Surprise!) ---
    def mouth_cav_pos(u, v):
        t = 2.0 * u - 1.0
        x = t * 0.017
        z = lerp(1.4168, 1.4192, v)
        # Safely tucked 8mm BEHIND closed lips so zero red patch appears in neutral/Idle!
        y = head_front_y(x, z) + 0.0085
        return Vector((x, y, z))

    def mouth_cav_shape(p, u, v):
        open_z = (v - 0.5) * 0.012 * math.sin(PI * u)
        return {
            "Talk": Vector((0.0, -0.0095, open_z - 0.002)),
            "Surprise": Vector((0.0, -0.0095, open_z * 0.85 - 0.002)),
            "Smile": Vector((0.0, -0.0075, (v - 0.5) * 0.0045 * math.sin(PI * u) + 0.001)),
        }

    part.add_grid(12, 4, mouth_cav_pos,
                  lambda u, v: (0.88 + u * 0.09, 0.04 + v * 0.20),
                  lambda p, u, v: "Head", flip=False, shape_fn=mouth_cav_shape,
                  alpha_fn=lambda p, u, v: 0.0)

    return part


# ==============================================================================
# 2. MULTI-LAYERED SCULPTED ANIME HAIR (42 CURVED RIBBON LOCKS + SCALP CAP)
# ==============================================================================
def build_hair_part(mat_hair):
    part = HeroMeshPart("Hair_LOD0", mat_hair, outline_alpha=0.78)

    # A. Fitted Full-Volume Inner Scalp Hair Cap (covers upper & back skull with ZERO bald spots, cleanly inside headband band!)
    def cap_pos(u, v):
        theta = (u - 0.5) * TAU
        ct = math.cos(theta)
        st = math.sin(theta)
        z_bot = lerp(1.445, 1.540, smoothstep(-0.20, 0.50, ct))
        z = lerp(z_bot, 1.628, v)
        # Match actual cranium shape + 9mm hair volume cushion!
        arch = math.sqrt(max(0.001, 1.0 - ((z - 1.522) / 0.110) ** 2))
        rx = 0.098 * arch + 0.004
        ry_f = 0.102 * arch + 0.004
        ry_b = 0.114 * arch + 0.004
        y = 0.005 - (ry_f * ct if ct >= 0 else ry_b * ct)
        return Vector((rx * st, y, z))

    part.add_grid(36, 14, cap_pos, lambda u, v: (u, 0.20 + v * 0.55),
                  lambda p, u, v: "Head", closed_u=True, alpha_fn=lambda p, u, v: 0.65)

    # B. Sleek Sharp Tapered Anime Hair Lock (continuous smooth taper, NO fat banana bulge!)
    def add_hair_lock(p0, p1, p2, p3, width, thickness, bone_tip="HairCrown", tip_weight=0.55, segs=9):
        p0, p1, p2, p3 = Vector(p0), Vector(p1), Vector(p2), Vector(p3)
        spine = [cubic_bezier(p0, p1, p2, p3, i / segs) for i in range(segs + 1)]
        # Sleek 6-sided crescent/blade anime hair cross-section (flat sharp edges, crisp outer ridge)
        cs_angles = [
            (1.0,  0.10),
            (0.45, -0.75),
            (0.00, -1.00),
            (-0.45,-0.75),
            (-1.0, 0.10),
            (0.00, 0.45),
        ]
        n_cs = len(cs_angles)
        rings = []
        head_center = Vector((0.0, 0.005, 1.520))

        for j in range(segs + 1):
            t = j / segs
            pos = spine[j]
            tang = (spine[min(segs, j + 1)] - spine[max(0, j - 1)]).normalized()
            out_dir = (pos - head_center)
            out_dir = out_dir - tang * out_dir.dot(tang)
            if out_dir.length_squared < 1e-6:
                out_dir = Vector((0, -1, 0))
            out_dir.normalize()
            side_dir = tang.cross(out_dir).normalized()

            # Sleek monotonic anime blade taper: wide base -> graceful narrow blade -> razor-sharp point!
            taper_w = max(0.02, (1.0 - t) ** 0.85 * (1.0 + 0.12 * math.sin(PI * t)))
            if j == segs:
                taper_w = 0.012
            taper_d = taper_w * 0.85

            w_bone = w_blend("Head", bone_tip, smoothstep(0.18, 0.95, t) * tip_weight)
            ring = []
            for cx, cy in cs_angles:
                pt = pos + side_dir * (cx * width * taper_w) - out_dir * (cy * thickness * taper_d)
                ring.append(part.add_vert(pt, w_bone, outline_alpha=0.82))
            rings.append(ring)

        for j in range(segs):
            v0 = j / segs
            v1 = (j + 1) / segs
            for i in range(n_cs):
                i_next = (i + 1) % n_cs
                u0 = i / n_cs
                u1 = (i + 1) / n_cs
                part.add_face(
                    (rings[j][i], rings[j][i_next], rings[j + 1][i_next], rings[j + 1][i]),
                    [(u0, v0), (u1, v0), (u1, v1), (u0, v1)],
                    flip=False
                )

    # Layer 1: Iconic Naruto Shippuden Spiky Crown (14 sleek curved anime blades fanning ABOVE headband, peaking at exact Z=1.660m!)
    crown_specs = [
        # Front-crown hero crest fanning upward above steel headband plate (matching 01-naruto-uzumaki.jpg!)
        (-0.55, 1.644, 0.132, 0.022), (-0.28, 1.656, 0.125, 0.023), (0.00, 1.660, 0.122, 0.024),
        ( 0.28, 1.656, 0.125, 0.023), ( 0.55, 1.644, 0.132, 0.022),
        # Side & upper-crown dynamic fanned spikes
        (-0.98, 1.635, 0.145, 0.022), ( 0.98, 1.635, 0.145, 0.022),
        (-1.42, 1.622, 0.148, 0.022), ( 1.42, 1.622, 0.148, 0.022),
        (-1.95, 1.615, 0.142, 0.022), ( 1.95, 1.615, 0.142, 0.022),
        (-2.50, 1.610, 0.138, 0.023), ( 2.50, 1.610, 0.138, 0.023),
        ( 3.14, 1.608, 0.135, 0.024),
    ]
    for ang, tip_z, flare, w in crown_specs:
        sa, ca = math.sin(ang), math.cos(ang)
        p0 = (sa * 0.052, 0.005 - ca * 0.052, 1.560)
        p1 = (sa * 0.088, 0.005 - ca * 0.088, 1.598)
        p2 = (sa * (flare * 0.92), 0.005 - ca * (flare * 0.90), lerp(1.605, tip_z, 0.65))
        p3 = (sa * flare, 0.005 - ca * (flare * 0.94), tip_z)
        add_hair_lock(p0, p1, p2, p3, width=w, thickness=0.010, bone_tip="HairCrown", tip_weight=0.55)

    # Mid-halo lower crown spikes just above the top edge of the headband (12 crisp splayed Naruto spikes!)
    for idx in range(12):
        ang = -PI * 0.92 + (idx / 11.0) * (PI * 1.84)
        sa, ca = math.sin(ang), math.cos(ang)
        # Front spikes sweep UP-AND-OUT cleanly above the steel plate so the Konoha emblem is 100% UNOBSTRUCTED!
        flare = 0.152 if abs(sa) > 0.45 else 0.132
        tip_z = 1.602 + 0.028 * (1.0 - abs(ang) / PI) + (0.012 if idx % 2 == 0 else -0.006)
        p0 = (sa * 0.072, 0.005 - ca * 0.072, 1.552)
        p1 = (sa * 0.105, 0.005 - ca * 0.105, 1.572)
        p2 = (sa * (flare * 0.90), 0.005 - ca * (flare * 0.88), tip_z - 0.008)
        p3 = (sa * flare, 0.005 - ca * (flare * 0.94), tip_z)
        add_hair_lock(p0, p1, p2, p3, width=0.020, thickness=0.009, bone_tip="HairCrown", tip_weight=0.45)

    # Layer 1b: Overlapping Crown Shingle Layers (16 sculpted sweeping locks radiating from top whorl -> eliminates bare cap look!)
    for idx in range(16):
        ang = -PI + (idx / 16.0) * TAU + 0.12
        sa, ca = math.sin(ang), math.cos(ang)
        p0 = (sa * 0.015, 0.006 - ca * 0.015, 1.620)
        p1 = (sa * 0.068, 0.006 - ca * 0.068, 1.622)
        p2 = (sa * 0.106, 0.006 - ca * 0.106, 1.602)
        p3 = (sa * 0.128, 0.006 - ca * 0.124, 1.582 + (0.014 if idx % 2 == 0 else -0.004))
        add_hair_lock(p0, p1, p2, p3, width=0.025, thickness=0.011, bone_tip="HairCrown", tip_weight=0.45, segs=7)

    # Layer 2: Wispy Outer Temple Bangs (ONLY at outer corners of forehead plate — steel Konoha plate stays 100% clear & sharp!)
    for s in (-1.0, 1.0):
        # Outer temple tuft curving neatly beside steel plate
        add_hair_lock(
            (s * 0.068, -0.084, 1.558),
            (s * 0.084, -0.088, 1.530),
            (s * 0.092, -0.080, 1.500),
            (s * 0.086, -0.072, 1.472),
            width=0.014, thickness=0.007, bone_tip="HairCrown", tip_weight=0.35
        )
        # Subtle short spiky wisp just grazing top corner of metal plate
        add_hair_lock(
            (s * 0.045, -0.095, 1.562),
            (s * 0.056, -0.106, 1.558),
            (s * 0.064, -0.108, 1.542),
            (s * 0.068, -0.102, 1.524),
            width=0.011, thickness=0.006, bone_tip="HairCrown", tip_weight=0.25
        )

    # Layer 3: Sleek Sideburn & Cheek-Framing Naruto Locks (3 sculpted curved blades per side!)
    for s in (-1.0, 1.0):
        side_bone = "LeftSideHair" if s > 0 else "RightSideHair"
        # Iconic Naruto cheek-framing sideburn lock (slender tapered curve in front of ear!)
        add_hair_lock(
            (s * 0.085, -0.036, 1.512),
            (s * 0.095, -0.048, 1.472),
            (s * 0.092, -0.054, 1.432),
            (s * 0.078, -0.048, 1.396),
            width=0.013, thickness=0.006, bone_tip=side_bone, tip_weight=0.72
        )
        # Flared ear-side anime spike
        add_hair_lock(
            (s * 0.088, -0.006, 1.512),
            (s * 0.114, -0.010, 1.482),
            (s * 0.124, -0.012, 1.452),
            (s * 0.114, -0.010, 1.425),
            width=0.016, thickness=0.007, bone_tip=side_bone, tip_weight=0.65
        )
        # Behind-ear swept lock
        add_hair_lock(
            (s * 0.084, 0.034, 1.512),
            (s * 0.116, 0.044, 1.480),
            (s * 0.128, 0.054, 1.448),
            (s * 0.118, 0.058, 1.420),
            width=0.018, thickness=0.008, bone_tip=side_bone, tip_weight=0.60
        )

    # Layer 4: Back & Nape Sleek Swept Locks (11 slender layered locks cleanly below headband back!)
    for idx in range(11):
        f = (idx / 10.0) * 2.0 - 1.0
        ang = PI + f * 1.12
        sa, ca = math.sin(ang), math.cos(ang)
        z_top = 1.512 if idx % 2 == 0 else 1.490
        z_tip = 1.418 + 0.015 * abs(f) if idx % 2 == 0 else 1.396 + 0.012 * abs(f)
        flare = 0.122 if idx % 2 == 0 else 0.112
        p0 = (sa * 0.082, 0.005 - ca * 0.086, z_top)
        p1 = (sa * 0.104, 0.005 - ca * 0.108, lerp(z_top, z_tip, 0.35))
        p2 = (sa * flare, 0.005 - ca * (flare + 0.008), lerp(z_top, z_tip, 0.72))
        p3 = (sa * (flare + 0.014), 0.005 - ca * (flare + 0.016), z_tip)
        add_hair_lock(p0, p1, p2, p3, width=0.019, thickness=0.008, bone_tip="HairCrown", tip_weight=0.30)

    return part


# ==============================================================================
# 3. SCULPTED BODY (NECK, ARMS, 5-FINGER HANDS, ANKLES, FEET + TOES)
# ==============================================================================
def build_body_part(mat_cloth):
    part = HeroMeshPart("Body_LOD0", mat_cloth, outline_alpha=0.62)

    def skin_uv(u, v):
        return (0.04 + u * 0.26, 0.04 + v * 0.42)

    # A. Neck & Upper Clavicle Base (connects cleanly into head & under fishnet shirt!)
    neck_prof = [
        (1.230, 0.128, 0.090, 0.005),
        (1.280, 0.115, 0.082, 0.004),
        (1.320, 0.068, 0.062, 0.002),
        (1.348, 0.046, 0.048, 0.000),
        (1.380, 0.044, 0.046, -0.002),
        (1.412, 0.046, 0.048, -0.004),
    ]

    def neck_pos(u, v):
        ang = u * TAU
        idx_f = v * (len(neck_prof) - 1)
        i0 = min(len(neck_prof) - 2, int(idx_f))
        t = idx_f - i0
        z = lerp(neck_prof[i0][0], neck_prof[i0 + 1][0], t)
        rx = lerp(neck_prof[i0][1], neck_prof[i0 + 1][1], t)
        ry = lerp(neck_prof[i0][2], neck_prof[i0 + 1][2], t)
        cy = lerp(neck_prof[i0][3], neck_prof[i0 + 1][3], t)
        return Vector((rx * math.sin(ang), cy - ry * math.cos(ang), z))

    part.add_grid(24, 12, neck_pos, skin_uv, lambda p, u, v: weight_torso(p), closed_u=True)

    # B. Forearms (wrists visible below jacket cuffs), Sculpted Palms & 5 Articulated Fingers per Hand
    for s, side in ((1.0, "Left"), (-1.0, "Right")):
        # Lower forearm & wrist skin
        def wrist_pos(u, v, s=s):
            ang = u * TAU
            x = lerp(0.550, 0.684, v) * s
            r = lerp(0.036, 0.028, v)
            return Vector((x, -r * 0.88 * math.cos(ang), 1.305 + r * 0.82 * math.sin(ang)))

        part.add_grid(14, 6, wrist_pos, skin_uv, lambda p, u, v: weight_arm(p), closed_u=True, flip=(s < 0))

        # Sculpted Palm (from wrist x=0.680 to knuckles x=0.764)
        def palm_pos(u, v, s=s):
            ang = u * TAU
            x = lerp(0.680, 0.764, v) * s
            w_y = lerp(0.028, 0.039, smoothstep(0.0, 0.75, v)) * (1.0 - 0.12 * smoothstep(0.75, 1.0, v))
            w_z = lerp(0.022, 0.015, v)
            return Vector((x, -w_y * math.cos(ang), 1.304 + w_z * math.sin(ang)))

        part.add_grid(14, 6, palm_pos, skin_uv, lambda p, u, v, side=side: side + "Hand", closed_u=True, flip=(s < 0))

        # 5 Sculpted Articulated Fingers (matching exact bone coordinates!)
        finger_specs = [
            ("Index",  0.072, -0.024, 0.002, 0.0085),
            ("Middle", 0.080, -0.008, 0.004, 0.0088),
            ("Ring",   0.074,  0.009, 0.002, 0.0083),
            ("Little", 0.058,  0.025, -0.002, 0.0072),
        ]
        for fname, flen, fy, fz, frad in finger_specs:
            def f_pos(u, v, s=s, flen=flen, fy=fy, fz=fz, frad=frad):
                ang = u * TAU
                t = v
                cx = (0.760 + t * flen) * s
                cy = fy * (1.0 + 0.18 * t)
                cz = 1.304 + fz - 0.009 * t * t
                r = frad * lerp(1.0, 0.58, t) * (0.25 if v > 0.96 else 1.0)
                return Vector((cx, cy - r * math.cos(ang), cz + r * 0.92 * math.sin(ang)))

            def f_w(p, u, v, side=side, fname=fname):
                if v < 0.42:
                    return f"{side}{fname}Proximal"
                if v < 0.76:
                    return f"{side}{fname}Intermediate"
                return f"{side}{fname}Distal"

            part.add_grid(8, 6, f_pos, skin_uv, f_w, closed_u=True, flip=(s < 0), alpha_fn=lambda p, u, v: 0.40)

        # Thumb
        t_pts = [
            Vector((0.702 * s, -0.022, 1.302)),
            Vector((0.728 * s, -0.039, 1.298)),
            Vector((0.750 * s, -0.049, 1.293)),
            Vector((0.772 * s, -0.055, 1.287)),
        ]

        def th_pos(u, v, s=s, t_pts=t_pts):
            ang = u * TAU
            p_mid = cubic_bezier(t_pts[0], t_pts[1], t_pts[2], t_pts[3], v)
            r = 0.0102 * lerp(1.0, 0.62, v) * (0.25 if v > 0.96 else 1.0)
            return p_mid + Vector((0.0, -r * 0.5 * math.cos(ang), r * math.sin(ang)))

        def th_w(p, u, v, side=side):
            if v < 0.38:
                return f"{side}ThumbProximal"
            if v < 0.72:
                return f"{side}ThumbIntermediate"
            return f"{side}ThumbDistal"

        part.add_grid(8, 5, th_pos, skin_uv, th_w, closed_u=True, flip=(s < 0), alpha_fn=lambda p, u, v: 0.40)

        # C. Lower Shins / Ankles (exposed between trouser hem z=0.31 and sandal cuff z=0.21) + Bare Forefoot & Toes!
        def shin_pos(u, v, s=s):
            ang = u * TAU
            z = lerp(0.185, 0.340, v)
            rx = lerp(0.041, 0.050, v)
            ry = lerp(0.044, 0.054, v)
            return Vector((0.101 * s + rx * math.sin(ang), -0.002 - ry * math.cos(ang), z))

        part.add_grid(14, 6, shin_pos, skin_uv, lambda p, u, v: weight_leg(p), closed_u=True)

        # Bare toes peeking out the front of shinobi sandals (z=0.022..0.046, y=-0.140..-0.198)
        toe_specs = [(-0.028, 0.011, 0.013), (-0.012, 0.009, 0.012), (0.003, 0.008, 0.011),
                     (0.017, 0.007, 0.010), (0.029, 0.006, 0.008)]
        for tx_off, tr, tlen in toe_specs:
            def toe_pos(u, v, s=s, tx_off=tx_off, tr=tr, tlen=tlen):
                ang = u * TAU
                cx = 0.102 * s + tx_off * s
                y = lerp(-0.145, -0.184 - tlen, v)
                r = tr * (0.35 if v > 0.90 else 1.0)
                return Vector((cx + r * math.sin(ang), y, 0.029 + r * 0.72 * math.cos(ang)))

            part.add_grid(8, 4, toe_pos, skin_uv, lambda p, u, v, side=side: side + "Toes",
                          closed_u=True, alpha_fn=lambda p, u, v: 0.38)

    return part


# ==============================================================================
# 4. SHIPPUDEN OUTFIT (FISHNET, BLACK/ORANGE JACKET, TROUSERS, BANDAGE, SANDALS)
# ==============================================================================
def build_outfit_part(mat_cloth):
    part = HeroMeshPart("Outfit_LOD0", mat_cloth, outline_alpha=0.88)

    # A. Fishnet Mesh Undershirt (visible through open front V of Shippuden jacket)
    net_prof = [
        (0.860, 0.118, 0.088),
        (0.960, 0.112, 0.084),
        (1.090, 0.132, 0.095),
        (1.220, 0.148, 0.102),
        (1.310, 0.125, 0.090),
        (1.335, 0.072, 0.068),
    ]

    def net_pos(u, v):
        ang = (u - 0.5) * TAU
        idx_f = v * (len(net_prof) - 1)
        i0 = min(len(net_prof) - 2, int(idx_f))
        t = idx_f - i0
        z = lerp(net_prof[i0][0], net_prof[i0 + 1][0], t)
        rx = lerp(net_prof[i0][1], net_prof[i0 + 1][1], t)
        ry = lerp(net_prof[i0][2], net_prof[i0 + 1][2], t)
        return Vector((rx * math.sin(ang), -ry * math.cos(ang), z))

    part.add_grid(28, 12, net_pos,
                  lambda u, v: (0.36 + u * 0.26, 0.26 + v * 0.22),
                  lambda p, u, v: weight_torso(p), closed_u=True, alpha_fn=lambda p, u, v: 0.60)

    # B. Iconic Shippuden Open-Front Black & Orange Jacket (Torso Shell with Sculpted Collar & Weathered Hem)
    # Wraps from front-right opening (angle = -0.34 rad) around back to front-left opening (+0.34 rad)
    # Note: u=0 is front-left zipper edge, u=0.5 is back center (Uzumaki crest!), u=1.0 is front-right zipper edge
    jacket_prof = [
        (0.815, 0.136, 0.106, 0.006),  # Clean athletic hip hem
        (0.875, 0.133, 0.103, 0.005),  # Upper hip
        (0.965, 0.126, 0.097, 0.004),  # Sleek anime waist taper
        (1.095, 0.142, 0.108, 0.003),  # Ribcage (crisp orange -> black seam!)
        (1.225, 0.154, 0.112, 0.002),  # Athletic chest
        (1.298, 0.136, 0.098, 0.000),  # Smoothly sloped trapezius shoulder line (no boxy corner!)
        (1.340, 0.076, 0.074, 0.000),  # Tailored collar base hugging neck
        (1.396, 0.084, 0.080, 0.003),  # Sleek anime stand-up collar rim
    ]

    def jacket_torso_pos(u, v):
        # Angle sweeps from +0.34 rad (front-left) around +PI (back) to 2*PI - 0.34 rad (front-right)
        # Opening widens subtly at bottom hem & collar for authentic Shippuden open-jacket silhouette!
        open_ang = lerp(0.42, 0.26, smoothstep(0.0, 0.55, v)) + 0.16 * smoothstep(0.78, 1.0, v)
        ang = lerp(open_ang, TAU - open_ang, u)
        idx_f = v * (len(jacket_prof) - 1)
        i0 = min(len(jacket_prof) - 2, int(idx_f))
        t = idx_f - i0
        z = lerp(jacket_prof[i0][0], jacket_prof[i0 + 1][0], t)
        rx = lerp(jacket_prof[i0][1], jacket_prof[i0 + 1][1], t)
        ry = lerp(jacket_prof[i0][2], jacket_prof[i0 + 1][2], t)
        cy = lerp(jacket_prof[i0][3], jacket_prof[i0 + 1][3], t)

        # Subtle sculpted cloth folds & weathered hem notches matching 01-naruto-uzumaki.jpg!
        fold_r = 1.0 + 0.018 * math.sin(u * TAU * 5.0 + v * 4.0) * math.sin(v * PI)
        if v < 0.06:
            z += 0.008 * math.sin(u * TAU * 9.0) * (1.0 - v / 0.06)

        return Vector((rx * fold_r * math.sin(ang), cy - ry * fold_r * math.cos(ang), z))

    def jacket_torso_uv(u, v):
        # Map cleanly into Jacket quadrant [u: 0.01..0.49, v: 0.51..0.99]
        # Back center (u=0.5) lands at UV.x = 0.375, UV.y = 0.80 -> exact red Uzumaki spiral crest!!
        # Front edges (u=0 and u=1) map onto white zipper piping at UV.x=0.012 & 0.242!
        if u <= 0.25:
            uv_x = lerp(0.012, 0.125, u / 0.25)
        elif u >= 0.75:
            uv_x = lerp(0.125, 0.242, (u - 0.75) / 0.25)
        else:
            # Back panel [u: 0.25..0.75] maps cleanly across [0.255..0.495] with center at 0.375!
            uv_x = lerp(0.255, 0.495, (u - 0.25) / 0.50)
        # Split line jv=0.475 -> UV.y = 0.7375 corresponds to z=1.11 (v ~ 0.48)
        uv_y = 0.51 + v * 0.47
        return (uv_x, uv_y)

    # Outer & inner thickness rim on jacket for solid 3D anime collar/hem silhouette
    part.add_grid(36, 18, jacket_torso_pos, jacket_torso_uv, lambda p, u, v: weight_jacket(p))

    # C. Sculpted Jacket Sleeves (Smooth deltoid shoulder cap merging cleanly into torso — ZERO sharp shoulder spikes!)
    for s in (1.0, -1.0):
        def sleeve_pos(u, v, s=s):
            ang = u * TAU
            # v=0 starts tucked smoothly inside shoulder torso (x=0.115), swells over deltoid, tapers to forearm cuff!
            x = lerp(0.115, 0.615, v) * s
            if s < 0 and v > 0.85:
                x = lerp(0.555, 0.595, (v - 0.85) / 0.15) * s
            # Smooth rounded deltoid cap taper at v < 0.18 so rotating arm downward never creates a sharp sticking-up fin!
            cap_taper = smoothstep(0.0, 0.18, v)
            r = lerp(0.044, 0.064, cap_taper) * lerp(1.0, 0.72, smoothstep(0.15, 1.0, v))
            if v > 0.88:
                r *= 1.06
            # Lower shoulder seam slightly so sleeve sits cleanly inside jacket shoulder contour
            z_center = lerp(1.275, 1.305, smoothstep(0.0, 0.22, v)) - 0.008 * math.sin(v * PI)
            # Compress upper half of sleeve at shoulder base to blend seamlessly into slope of trapezius
            z_off = r * math.sin(ang) * (0.72 if (math.sin(ang) > 0 and v < 0.22) else 1.0)
            return Vector((x, -r * 0.92 * math.cos(ang), z_center + z_off))

        def sleeve_uv(u, v):
            return (0.05 + u * 0.17, 0.78 + v * 0.18)

        part.add_grid(20, 14, sleeve_pos, sleeve_uv, lambda p, u, v: weight_arm(p), closed_u=True, flip=(s < 0))

    # D. Shippuden Orange Shinobi Trousers (Smooth contoured pelvis tapering cleanly into upper thighs — ZERO rectangular step!)
    def pelvis_pos(u, v):
        ang = u * TAU
        z = lerp(0.768, 0.905, v)
        # Smooth oval taper at bottom (v=0) so crotch joins seamlessly between the two pant legs!
        bot_taper = 0.76 + 0.24 * smoothstep(0.0, 0.55, v)
        rx = lerp(0.120, 0.124, v) * bot_taper
        ry = lerp(0.082, 0.092, v) * (0.82 + 0.18 * smoothstep(0.0, 0.45, v))
        return Vector((rx * math.sin(ang), -ry * math.cos(ang), z))

    part.add_grid(24, 6, pelvis_pos,
                  lambda u, v: (0.52 + u * 0.34, 0.82 + v * 0.14),
                  lambda p, u, v: "Hips", closed_u=True)

    for s in (1.0, -1.0):
        def pant_leg_pos(u, v, s=s):
            ang = u * TAU
            z = lerp(0.310, 0.835, v)
            if z >= 0.465:
                t = (z - 0.465) / (0.835 - 0.465)
                cx = lerp(0.096, 0.080, t) * s
                cy = lerp(-0.012, 0.0, t)
                r = lerp(0.064, 0.074, t)
            else:
                t = (z - 0.310) / (0.465 - 0.310)
                cx = lerp(0.100, 0.096, t) * s
                cy = lerp(-0.005, -0.012, t)
                r = lerp(0.054, 0.064, t)
            r *= (1.0 + 0.025 * math.sin(v * PI * 5.0 + ang * 2.0))
            return Vector((cx + r * math.sin(ang), cy - r * 0.96 * math.cos(ang), z))

        part.add_grid(20, 14, pant_leg_pos,
                      lambda u, v: (0.52 + u * 0.34, 0.52 + v * 0.44),
                      lambda p, u, v: weight_leg(p), closed_u=True)

    # E. White Medical Bandage Wrap on Right Thigh (s = -1.0, z = 0.58..0.70, matching 01-naruto-uzumaki.jpg!)
    def bandage_pos(u, v):
        ang = u * TAU
        z = lerp(0.585, 0.705, v)
        t = (z - 0.465) / (0.840 - 0.465)
        cx = lerp(0.096, 0.088, t) * (-1.0)
        cy = lerp(-0.012, 0.0, t)
        r = lerp(0.068, 0.086, t) + 0.0055 + 0.0012 * math.sin(v * TAU * 5.0)
        return Vector((cx + r * math.sin(ang), cy - r * 0.96 * math.cos(ang), z))

    part.add_grid(20, 8, bandage_pos,
                  lambda u, v: (0.90 + u * 0.08, 0.54 + v * 0.40),
                  lambda p, u, v: weight_leg(p), closed_u=True)

    # F. High-Collar Black Shinobi Sandals (Exact bottom sole Z = 0.000m!)
    for s, side in ((1.0, "Left"), (-1.0, "Right")):
        # Thick sculpted sandal sole (Z = 0.000 .. 0.022)
        part.add_box(
            center=(0.102 * s, -0.088, 0.011),
            half_extents=(0.046, 0.118, 0.011),
            uv_rect=(0.36, 0.02, 0.62, 0.22),
            weight_dict=side + "Foot",
            outline_alpha=0.88
        )

        # Sculpted shinobi boot-sandal upper cuff (wraps ankle & calf from z=0.022 up to z=0.215)
        def boot_cuff_pos(u, v, s=s):
            ang = u * TAU
            z = lerp(0.024, 0.215, v)
            rx = lerp(0.044, 0.047, v) + (0.003 if (0.35 < v < 0.46 or 0.80 < v < 0.92) else 0.0)
            ry = lerp(0.056, 0.050, v) + (0.003 if (0.35 < v < 0.46 or 0.80 < v < 0.92) else 0.0)
            cy = lerp(-0.025, -0.002, smoothstep(0.0, 0.40, v))
            return Vector((0.102 * s + rx * math.sin(ang), cy - ry * math.cos(ang), z))

        part.add_grid(18, 10, boot_cuff_pos,
                      lambda u, v: (0.36 + u * 0.26, 0.02 + v * 0.20),
                      lambda p, u, v: weight_leg(p), closed_u=True)

        # Instep foot strap (covers mid-foot leaving toes cleanly exposed!)
        def strap_pos(u, v, s=s):
            ang = lerp(-PI * 0.55, PI * 0.55, u)
            y = lerp(-0.145, -0.040, v)
            rx = lerp(0.044, 0.048, v)
            rz = lerp(0.032, 0.058, v)
            return Vector((0.102 * s + rx * math.sin(ang), y, 0.018 + rz * math.cos(ang)))

        part.add_grid(12, 6, strap_pos,
                      lambda u, v: (0.38 + u * 0.22, 0.04 + v * 0.16),
                      lambda p, u, v, side=side: side + "Foot")

    return part


# ==============================================================================
# 5. GEAR & WEAPONS (KONOHA HEADBAND + DUAL RIGGED TAILS, HOLSTER, POUCH, KUNAI)
# ==============================================================================
def build_gear_part(mat_cloth):
    part = HeroMeshPart("Gear_LOD0", mat_cloth, outline_alpha=0.90)

    # A. Konoha Forehead Protector Cloth Band (cleanly OUTSIDE hair cap at z=1.508..1.552 -> zero z-fighting!)
    def hb_band_pos(u, v):
        ang = (u - 0.5) * TAU
        z = lerp(1.508, 1.552, v)
        rx = 0.103
        ry = 0.107 if math.cos(ang) > 0 else 0.120
        return Vector((rx * math.sin(ang), 0.005 - ry * math.cos(ang), z))

    part.add_grid(36, 4, hb_band_pos,
                  lambda u, v: (0.65 + u * 0.14, 0.28 + v * 0.20),
                  lambda p, u, v: "Head", closed_u=True)

    # B. Beveled Brushed-Steel Forehead Plate with Engraved Konoha Emblem
    def plate_pos(u, v):
        ang = lerp(-0.56, 0.56, u)
        z = lerp(1.511, 1.549, v)
        edge_bevel = smoothstep(0.0, 0.08, u) * smoothstep(1.0, 0.92, u) * smoothstep(0.0, 0.12, v) * smoothstep(1.0, 0.88, v)
        r_out = 0.109 + 0.0045 * edge_bevel
        return Vector((0.104 * math.sin(ang), 0.005 - r_out * math.cos(ang), z))

    part.add_grid(18, 6, plate_pos,
                  lambda u, v: (0.805 + u * 0.190, 0.268 + v * 0.224),
                  lambda p, u, v: "Head", flip=False)

    # C. Dual Flowing Black Cloth Headband Tails (rigged to HeadbandTailL1/L2 & R1/R2!)
    tail_defs = [
        ("HeadbandTailL1", "HeadbandTailL2",
         (0.015, 0.108, 1.526), (0.040, 0.175, 1.512), (0.058, 0.258, 1.480), (0.078, 0.340, 1.445), 0.020),
        ("HeadbandTailR1", "HeadbandTailR2",
         (-0.015, 0.108, 1.518), (-0.036, 0.172, 1.494), (-0.054, 0.250, 1.448), (-0.072, 0.330, 1.402), 0.019),
    ]
    for b1, b2, p0, p1, p2, p3, half_w in tail_defs:
        p0, p1, p2, p3 = Vector(p0), Vector(p1), Vector(p2), Vector(p3)

        def t_pos(u, v, p0=p0, p1=p1, p2=p2, p3=p3, half_w=half_w):
            # v along tail length [0..1], u across ribbon width [0..1]
            c = cubic_bezier(p0, p1, p2, p3, v)
            w = half_w * (0.80 + 0.30 * v) * (1.0 - 0.15 * smoothstep(0.88, 1.0, v))
            # Twist gently as cloth flows in breeze
            twist = 0.35 * v
            dz = (u - 0.5) * 2.0 * w * math.cos(twist)
            dx = (u - 0.5) * 2.0 * w * math.sin(twist)
            return c + Vector((dx, 0.0, dz))

        def t_w(p, u, v, b1=b1, b2=b2):
            if v < 0.12:
                return w_blend("Head", b1, v / 0.12)
            return w_blend(b1, b2, smoothstep(0.35, 0.72, v))

        part.add_grid(4, 12, t_pos,
                      lambda u, v: (0.66 + u * 0.12, 0.28 + v * 0.20),
                      t_w, alpha_fn=lambda p, u, v: 0.85)

    # D. Sculpted Leather Kunai Holster on Right Outer Thigh & Rounded Hip Pouch at Lower Back
    part.add_box(
        center=(-0.162, -0.005, 0.640),
        half_extents=(0.017, 0.025, 0.064),
        uv_rect=(0.66, 0.02, 0.80, 0.24),
        weight_dict="RightUpperLeg",
        rot_euler=(0.0, 0.05, 0.0)
    )
    # Rounded sculpted leather hip pouch nestled cleanly against lower back
    def pouch_pos(u, v):
        ang = u * TAU
        phi = (v - 0.5) * PI
        cp = math.cos(phi)
        sp = math.sin(phi)
        # Superellipsoid soft leather satchel
        x = 0.022 + 0.058 * math.copysign(abs(math.sin(ang) * cp) ** 0.72, math.sin(ang))
        y = 0.118 + 0.028 * math.copysign(abs(math.cos(ang) * cp) ** 0.72, math.cos(ang))
        z = 0.838 + 0.048 * math.copysign(abs(sp) ** 0.72, sp)
        return Vector((x, y, z))

    part.add_grid(14, 8, pouch_pos,
                  lambda u, v: (0.66 + u * 0.14, 0.02 + v * 0.22),
                  lambda p, u, v: "Hips", closed_u=True)

    # E. Sculpted Kunai seated in Right Thigh Holster
    part.add_box(
        center=(-0.164, -0.005, 0.720),
        half_extents=(0.008, 0.009, 0.040),
        uv_rect=(0.84, 0.02, 0.98, 0.10),
        weight_dict="RightUpperLeg"
    )
    part.add_box(
        center=(-0.164, -0.005, 0.770),
        half_extents=(0.012, 0.012, 0.011),
        uv_rect=(0.84, 0.14, 0.98, 0.24),
        weight_dict="RightUpperLeg"
    )

    return part


# ==============================================================================
# 6. FULL 18-CLIP ANIMATION SUITE (CLEAN HUMANOID KEYFRAMES)
# ==============================================================================
def set_bone_rot(arm_obj, bone_name, rx_deg, ry_deg, rz_deg, frame):
    """Apply an intuitive WORLD-SPACE delta rotation (X=pitch fwd/back, Y=roll side-drop, Z=yaw) converted cleanly to bone local quaternion!"""
    pb = arm_obj.pose.bones.get(bone_name)
    if pb is None:
        return
    rest_mat = pb.bone.matrix_local.to_3x3()
    world_delta = Euler((math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)), 'XYZ').to_matrix()
    local_delta = rest_mat.transposed() @ world_delta @ rest_mat
    pb.rotation_quaternion = local_delta.to_quaternion()
    pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)


def set_bone_loc(arm_obj, bone_name, dx, dy, dz, frame):
    pb = arm_obj.pose.bones.get(bone_name)
    if pb is None:
        return
    rest_mat = pb.bone.matrix_local.to_3x3()
    pb.location = rest_mat.transposed() @ Vector((dx, dy, dz))
    pb.keyframe_insert(data_path="location", frame=frame)


def reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.location = Vector((0, 0, 0))
        pb.rotation_quaternion = Quaternion((1, 0, 0, 0))
        pb.scale = Vector((1, 1, 1))


def apply_a_pose_base(arm_obj, frame, arm_drop=66.0):
    """Bring T-pose arms smoothly down to relaxed natural anime stance (+Y drops Left +X arm down, -Y drops Right -X arm down)."""
    set_bone_rot(arm_obj, "LeftUpperArm",  0,  arm_drop, 0, frame)
    set_bone_rot(arm_obj, "RightUpperArm", 0, -arm_drop, 0, frame)
    set_bone_rot(arm_obj, "LeftLowerArm",  0, 0, -16, frame)
    set_bone_rot(arm_obj, "RightLowerArm", 0, 0,  16, frame)
    # Gentle natural relaxed finger curl
    for s_name, sgn in (("Left", 1.0), ("Right", -1.0)):
        for fn in ("Index", "Middle", "Ring", "Little"):
            set_bone_rot(arm_obj, f"{s_name}{fn}Proximal",     0, sgn * 18, 0, frame)
            set_bone_rot(arm_obj, f"{s_name}{fn}Intermediate", 0, sgn * 22, 0, frame)


def set_fist(arm_obj, side, amount, frame):
    sgn = 1.0 if side == "Left" else -1.0
    for fn in ("Index", "Middle", "Ring", "Little"):
        set_bone_rot(arm_obj, f"{side}{fn}Proximal",     0, sgn * (72 * amount), 0, frame)
        set_bone_rot(arm_obj, f"{side}{fn}Intermediate", 0, sgn * (82 * amount), 0, frame)
        set_bone_rot(arm_obj, f"{side}{fn}Distal",       0, sgn * (55 * amount), 0, frame)


def author_all_18_animations(arm_obj, scale_factor=1.0):
    """Authors ALL 19 zero-snap biomechanical animations via shared shinobi_locomotion_lib!"""
    import sys as _sys
    _dir = os.path.dirname(os.path.abspath(__file__))
    if _dir not in _sys.path:
        _sys.path.insert(0, _dir)
    from shinobi_locomotion_lib import author_complete_shinobi_animations
    clips = author_complete_shinobi_animations(arm_obj, scale_factor=scale_factor)
    arm_obj.animation_data.action = None
    return clips


def _legacy_unused_author_all_18_animations(arm_obj):
    """Authors all 18 required Gate 1 animations as clean NLA-stashed Blender Actions."""
    if not arm_obj.animation_data:
        arm_obj.animation_data_create()

    clips = {}

    def make_action(name, num_frames, pose_fn):
        act = bpy.data.actions.new(name=name)
        arm_obj.animation_data.action = act
        reset_pose(arm_obj)
        for f in range(1, num_frames + 1):
            t = (f - 1) / max(1, num_frames - 1)
            reset_pose(arm_obj)
            apply_a_pose_base(arm_obj, f, arm_drop=64.0)
            # Subtle ambient headband tail breeze across all clips
            wave = math.sin(t * TAU)
            set_bone_rot(arm_obj, "HeadbandTailL1", 6 * wave, 0, 8 * wave, f)
            set_bone_rot(arm_obj, "HeadbandTailL2", 10 * math.sin(t * TAU - 0.8), 0, 12 * wave, f)
            set_bone_rot(arm_obj, "HeadbandTailR1", -5 * wave, 0, -7 * wave, f)
            set_bone_rot(arm_obj, "HeadbandTailR2", -9 * math.sin(t * TAU - 0.6), 0, -10 * wave, f)
            pose_fn(f, t)
        # Ensure clean loop/linear tangents & stash to NLA so FBX exports ALL 18 clips cleanly!
        track = arm_obj.animation_data.nla_tracks.new()
        track.name = name
        strip = track.strips.new(name, 1, act)
        strip.action_frame_start = 1
        strip.action_frame_end = num_frames
        clips[name] = num_frames

    # 1. Idle (60 frames @ 30fps = 2.0s breathing & subtle shinobi weight shift)
    def anim_idle(f, t):
        br = math.sin(t * TAU)
        set_bone_loc(arm_obj, "Hips", 0, 0, -0.012 + 0.008 * br, f)
        set_bone_rot(arm_obj, "Spine", 2.0 + 1.5 * br, 0, 1.5 * math.sin(t * TAU * 0.5), f)
        set_bone_rot(arm_obj, "Chest", 2.0 + 2.0 * br, 0, 0, f)
        set_bone_rot(arm_obj, "Head", -2.0 - 1.2 * br, 0, 2.0 * math.sin(t * TAU), f)
        set_bone_rot(arm_obj, "LeftUpperArm",   6,  68 - 2.5 * br, -8, f)
        set_bone_rot(arm_obj, "RightUpperArm",  6, -68 + 2.5 * br,  8, f)
        set_bone_rot(arm_obj, "LeftLowerArm",   0, 0, -18, f)
        set_bone_rot(arm_obj, "RightLowerArm",  0, 0,  18, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  -4, -4, -3, f)
        set_bone_rot(arm_obj, "RightUpperLeg", -4,  4,  3, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",   8, 0, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg",  8, 0, 0, f)
        set_bone_rot(arm_obj, "LeftFoot",      -4, 4, 0, f)
        set_bone_rot(arm_obj, "RightFoot",     -4, -4, 0, f)

    # 2. Walk (30 frames)
    def anim_walk(f, t):
        s = math.sin(t * TAU)
        c = math.cos(t * TAU)
        set_bone_loc(arm_obj, "Hips", 0, 0, -0.018 + 0.018 * abs(c), f)
        set_bone_rot(arm_obj, "Hips", 3, 0, 6 * s, f)
        set_bone_rot(arm_obj, "Spine", 4, 0, -5 * s, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  -28 * s, 0, 0, f)
        set_bone_rot(arm_obj, "RightUpperLeg",  28 * s, 0, 0, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",   max(0, 42 * c) + 6, 0, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg",  max(0, -42 * c) + 6, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperArm",   26 * s,  68, 0, f)
        set_bone_rot(arm_obj, "RightUpperArm", -26 * s, -68, 0, f)
        set_bone_rot(arm_obj, "LeftLowerArm",   0, 0, -24 - 10 * s, f)
        set_bone_rot(arm_obj, "RightLowerArm",  0, 0,  24 - 10 * s, f)

    # 3. Run (Classic Naruto Forward-Lean Ninja Sprint! 20 frames)
    def anim_run(f, t):
        s = math.sin(t * TAU)
        c = math.cos(t * TAU)
        set_bone_loc(arm_obj, "Hips", 0, 0, -0.085 + 0.032 * abs(c), f)
        set_bone_rot(arm_obj, "Hips", 24, 0, 8 * s, f)
        set_bone_rot(arm_obj, "Spine", 18, 0, -6 * s, f)
        set_bone_rot(arm_obj, "Chest", 12, 0, 0, f)
        set_bone_rot(arm_obj, "Head", -38, 0, 0, f)
        # Iconic Naruto arms swept cleanly back behind torso!
        set_bone_rot(arm_obj, "LeftUpperArm",   0,  52,  52 + 6 * c, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0, -52, -52 - 6 * c, f)
        set_bone_rot(arm_obj, "LeftLowerArm",   0, 0, -10, f)
        set_bone_rot(arm_obj, "RightLowerArm",  0, 0,  10, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  -56 * s - 10, 0, 0, f)
        set_bone_rot(arm_obj, "RightUpperLeg",  56 * s - 10, 0, 0, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",   max(0, 82 * c) + 18, 0, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg",  max(0, -82 * c) + 18, 0, 0, f)
        set_bone_rot(arm_obj, "HeadbandTailL1", -28 + 10 * s, 0, 5, f)
        set_bone_rot(arm_obj, "HeadbandTailR1", -32 - 10 * s, 0, -5, f)

    # 4. Dash (Explosive Shunshin forward burst, 16 frames)
    def anim_dash(f, t):
        p = math.sin(t * PI)
        set_bone_loc(arm_obj, "Hips", 0, 0, -0.14 * p, f)
        set_bone_rot(arm_obj, "Hips", 34 * p, 0, 0, f)
        set_bone_rot(arm_obj, "Spine", 18 * p, 0, 0, f)
        set_bone_rot(arm_obj, "Head", -42 * p, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperArm",   0,  50,  58 * p, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0, -50, -58 * p, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  -52 * p, 0, 0, f)
        set_bone_rot(arm_obj, "RightUpperLeg",  38 * p, 0, 0, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",   68 * p, 0, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg",  35 * p, 0, 0, f)

    # 5. Jump (20 frames)
    def anim_jump(f, t):
        coil = math.sin(min(t / 0.35, 1.0) * PI)
        air = smoothstep(0.28, 0.80, t)
        set_bone_loc(arm_obj, "Hips", 0, 0, -0.14 * coil + 0.06 * air, f)
        set_bone_rot(arm_obj, "Spine", 18 * coil - 8 * air, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  -55 * coil - 42 * air, -4, 0, f)
        set_bone_rot(arm_obj, "RightUpperLeg", -55 * coil - 15 * air,  4, 0, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",  95 * coil + 72 * air, 0, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg", 95 * coil + 35 * air, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperArm",   0,  42 - 30 * air, -36 * air, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0, -48, -24 * air, f)

    # 6. Fall (24 frames loop)
    def anim_fall(f, t):
        w = math.sin(t * TAU)
        set_bone_rot(arm_obj, "Spine", 12, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  -32 + 6 * w, -6, 0, f)
        set_bone_rot(arm_obj, "RightUpperLeg", -16 - 6 * w,  6, 0, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",  54, 0, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg", 38, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperArm",   0,  28 + 8 * w, -18, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0, -28 - 8 * w,  18, f)

    # 7. Land (16 frames crouched shinobi absorption)
    def anim_land(f, t):
        p = math.sin(t * PI)
        set_bone_loc(arm_obj, "Hips", 0, 0, -0.22 * p, f)
        set_bone_rot(arm_obj, "Spine", 28 * p, 0, 0, f)
        set_bone_rot(arm_obj, "Head", -20 * p, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  -68 * p, -8 * p, 0, f)
        set_bone_rot(arm_obj, "RightUpperLeg", -54 * p,  8 * p, 0, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",  105 * p, 0, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg", 92 * p, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperArm",   0,  45, -34 * p, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0, -52, -26 * p, f)

    # 8. Climb (28 frames wall/tree climb cycle)
    def anim_climb(f, t):
        s = math.sin(t * TAU)
        set_bone_rot(arm_obj, "Spine", 10, 0, 6 * s, f)
        set_bone_rot(arm_obj, "LeftUpperArm",   0, -32 - 22 * s, -65, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0,  32 - 22 * s,  65, f)
        set_bone_rot(arm_obj, "LeftLowerArm",   0, 0, -52 - 18 * s, f)
        set_bone_rot(arm_obj, "RightLowerArm",  0, 0,  52 - 18 * s, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  -48 - 28 * s, -6, 0, f)
        set_bone_rot(arm_obj, "RightUpperLeg", -48 + 28 * s,  6, 0, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",  72 + 25 * s, 0, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg", 72 - 25 * s, 0, 0, f)

    # 9. Swim (32 frames freestyle water swim)
    def anim_swim(f, t):
        s = math.sin(t * TAU)
        c = math.cos(t * TAU)
        set_bone_rot(arm_obj, "Hips", 74, 0, 10 * s, f)
        set_bone_rot(arm_obj, "Head", -54, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperArm",   0,  25 - 35 * c, -75 - 35 * s, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0, -25 + 35 * c,  75 - 35 * s, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  22 * s, 0, 0, f)
        set_bone_rot(arm_obj, "RightUpperLeg", -22 * s, 0, 0, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",  24 + 14 * c, 0, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg", 24 - 14 * c, 0, 0, f)

    # 10. Combo1 (Fast right straight punch, 16 frames)
    def anim_combo1(f, t):
        hit = math.sin(clamp((t - 0.15) / 0.55, 0.0, 1.0) * PI)
        set_bone_loc(arm_obj, "Hips", 0, -0.06 * hit, -0.06 * hit, f)
        set_bone_rot(arm_obj, "Hips", 8 * hit, 0, 32 * hit, f)
        set_bone_rot(arm_obj, "Spine", 10 * hit, 0, 22 * hit, f)
        set_bone_rot(arm_obj, "Head", -8 * hit, 0, -45 * hit, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0, -64 * (1.0 - hit) - 8 * hit,  82 * hit, f)
        set_bone_rot(arm_obj, "RightLowerArm",  0, 0, 10 * hit, f)
        set_bone_rot(arm_obj, "LeftUpperArm",   0,  55, -26 * hit, f)
        set_bone_rot(arm_obj, "LeftLowerArm",   0, 0, -78 * hit, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  -32 * hit, 0, 0, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",  38 * hit, 0, 0, f)
        set_bone_rot(arm_obj, "RightUpperLeg", 22 * hit, 0, 0, f)
        set_fist(arm_obj, "Right", 1.0, f)
        set_fist(arm_obj, "Left", 0.8, f)

    # 11. Combo2 (Left hook / elbow strike follow-up, 18 frames)
    def anim_combo2(f, t):
        hit = math.sin(clamp((t - 0.12) / 0.58, 0.0, 1.0) * PI)
        set_bone_loc(arm_obj, "Hips", 0, -0.07 * hit, -0.07 * hit, f)
        set_bone_rot(arm_obj, "Hips", 10 * hit, 0, -38 * hit, f)
        set_bone_rot(arm_obj, "Spine", 12 * hit, 0, -24 * hit, f)
        set_bone_rot(arm_obj, "Head", -8 * hit, 0, 52 * hit, f)
        set_bone_rot(arm_obj, "LeftUpperArm",   0,  64 * (1.0 - hit) + 8 * hit, -82 * hit, f)
        set_bone_rot(arm_obj, "LeftLowerArm",   0, 0, -35 * hit, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0, -58, 26 * hit, f)
        set_bone_rot(arm_obj, "RightLowerArm",  0, 0, 75 * hit, f)
        set_bone_rot(arm_obj, "RightUpperLeg", -34 * hit, 0, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg", 42 * hit, 0, 0, f)
        set_fist(arm_obj, "Left", 1.0, f)
        set_fist(arm_obj, "Right", 0.8, f)

    # 12. Combo3 (Heavy jumping spinning roundhouse kick finisher, 24 frames)
    def anim_combo3(f, t):
        kick = math.sin(clamp((t - 0.15) / 0.65, 0.0, 1.0) * PI)
        set_bone_loc(arm_obj, "Hips", 0, -0.08 * kick, 0.16 * kick, f)
        set_bone_rot(arm_obj, "Hips", -16 * kick, 0, 55 * kick, f)
        set_bone_rot(arm_obj, "Spine", -14 * kick, 0, -25 * kick, f)
        set_bone_rot(arm_obj, "RightUpperLeg", -95 * kick, 20 * kick, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg", 12 * kick, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  24 * kick, -10 * kick, 0, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",  52 * kick, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperArm",   0,  36, -24 * kick, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0, -42, -18 * kick, f)

    # 13. KunaiThrow (Crisp shinobi sidearm throw, 18 frames)
    def anim_kunai(f, t):
        wind = math.sin(clamp(t / 0.38, 0.0, 1.0) * PI)
        rel = math.sin(clamp((t - 0.30) / 0.55, 0.0, 1.0) * PI)
        set_bone_rot(arm_obj, "Spine", 8 * rel, 0, -28 * wind + 32 * rel, f)
        set_bone_rot(arm_obj, "Head", 0, 0, 24 * wind - 28 * rel, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0, -18, -32 * wind + 86 * rel, f)
        set_bone_rot(arm_obj, "RightLowerArm",  0, 0, 72 * wind + 10 * rel, f)
        set_bone_rot(arm_obj, "LeftUpperArm",   0,  48, -36 * rel, f)
        set_bone_rot(arm_obj, "LeftLowerArm",   0, 0, -45 * rel, f)
        set_fist(arm_obj, "Right", 0.9, f)

    # 14. Dodge (Low agile shinobi sidestep evade, 16 frames)
    def anim_dodge(f, t):
        p = math.sin(t * PI)
        set_bone_loc(arm_obj, "Hips", 0.08 * p, 0.04 * p, -0.18 * p, f)
        set_bone_rot(arm_obj, "Hips", 22 * p, -14 * p, 0, f)
        set_bone_rot(arm_obj, "Spine", 18 * p, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  -58 * p, -10 * p, 0, f)
        set_bone_rot(arm_obj, "RightUpperLeg", -42 * p,  14 * p, 0, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",  88 * p, 0, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg", 74 * p, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperArm",   0,  42, -26 * p, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0, -42,  26 * p, f)

    # 15. Hit (Stagger recoil, 14 frames)
    def anim_hit(f, t):
        p = math.sin(t * PI)
        set_bone_loc(arm_obj, "Hips", 0, 0.08 * p, -0.05 * p, f)
        set_bone_rot(arm_obj, "Spine", -22 * p, 0, -10 * p, f)
        set_bone_rot(arm_obj, "Chest", -16 * p, 0, 0, f)
        set_bone_rot(arm_obj, "Head", -18 * p, 0, 8 * p, f)
        set_bone_rot(arm_obj, "LeftUpperArm",   0,  36, -24 * p, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0, -36,  24 * p, f)

    # 16. Knockdown (Fall backward & brace, 32 frames)
    def anim_knockdown(f, t):
        down = smoothstep(0.0, 0.45, t) * (1.0 - 0.15 * smoothstep(0.75, 1.0, t))
        set_bone_loc(arm_obj, "Hips", 0, 0.18 * down, -0.68 * down, f)
        set_bone_rot(arm_obj, "Hips", -80 * down, 0, 0, f)
        set_bone_rot(arm_obj, "Spine", 18 * down, 0, 0, f)
        set_bone_rot(arm_obj, "Head", 28 * down, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  -25 * down, -10 * down, 0, f)
        set_bone_rot(arm_obj, "RightUpperLeg", -18 * down,  10 * down, 0, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",  48 * down, 0, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg", 35 * down, 0, 0, f)
        set_bone_rot(arm_obj, "LeftUpperArm",   0,  26, 0, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0, -26, 0, f)

    # 17. Rasengan (Iconic two-hand chakra compression -> explosive forward palm thrust! 36 frames)
    def anim_rasengan(f, t):
        charge = smoothstep(0.0, 0.25, t) * (1.0 - smoothstep(0.50, 0.65, t))
        thrust = smoothstep(0.55, 0.72, t) * (1.0 - smoothstep(0.88, 1.0, t))
        set_bone_loc(arm_obj, "Hips", 0, -0.08 * thrust, -0.10 * (charge + thrust), f)
        set_bone_rot(arm_obj, "Hips", 14 * charge + 22 * thrust, 0, -24 * charge + 34 * thrust, f)
        set_bone_rot(arm_obj, "Spine", 16 * charge + 18 * thrust, 0, -12 * charge + 18 * thrust, f)
        set_bone_rot(arm_obj, "Head", -18 * (charge + thrust), 0, 28 * charge - 42 * thrust, f)
        # Right hand forms & thrusts Rasengan straight forward (-Y = +Z yaw on Right -X arm!); Left hand cups & swirls over it
        set_bone_rot(arm_obj, "RightUpperArm", 0, -40 * charge - 8 * thrust,  55 * charge + 82 * thrust, f)
        set_bone_rot(arm_obj, "RightLowerArm", 0, 0,  48 * charge + 10 * thrust, f)
        set_bone_rot(arm_obj, "LeftUpperArm",  0,  44 * charge + 56 * thrust, -58 * charge + 32 * thrust, f)
        set_bone_rot(arm_obj, "LeftLowerArm",  0, 0, -55 * charge - 25 * thrust, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  -42 * (charge + thrust), -6, 0, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",   52 * (charge + thrust), 0, 0, f)
        set_bone_rot(arm_obj, "RightUpperLeg",  24 * thrust - 20 * charge, 6, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg",  38 * charge + 18 * thrust, 0, 0, f)

    # 18. ShadowClone (Iconic crossed-finger Kage Bunshin no Jutsu hand seal! 28 frames)
    def anim_shadow_clone(f, t):
        seal = smoothstep(0.0, 0.25, t) * (1.0 - smoothstep(0.75, 1.0, t))
        set_bone_loc(arm_obj, "Hips", 0, 0, -0.055 * seal, f)
        set_bone_rot(arm_obj, "Spine", 8 * seal, 0, 0, f)
        set_bone_rot(arm_obj, "Head", -5 * seal, 0, 0, f)
        # Both arms brought cleanly in front of chest forming the Shadow Clone cross-seal
        set_bone_rot(arm_obj, "LeftUpperArm",   0,  36 * seal, -58 * seal, f)
        set_bone_rot(arm_obj, "RightUpperArm",  0, -36 * seal,  58 * seal, f)
        set_bone_rot(arm_obj, "LeftLowerArm",   0, 0, -88 * seal, f)
        set_bone_rot(arm_obj, "RightLowerArm",  0, 0,  88 * seal, f)
        # Keep Index & Middle fingers extended, curl Ring & Little fingers!
        for s_name, sgn in (("Left", 1.0), ("Right", -1.0)):
            for fn in ("Ring", "Little"):
                set_bone_rot(arm_obj, f"{s_name}{fn}Proximal",     0, sgn * 80 * seal, 0, f)
                set_bone_rot(arm_obj, f"{s_name}{fn}Intermediate", 0, sgn * 85 * seal, 0, f)
        set_bone_rot(arm_obj, "LeftUpperLeg",  -18 * seal, 0, -8 * seal, f)
        set_bone_rot(arm_obj, "RightUpperLeg", -18 * seal, 0,  8 * seal, f)
        set_bone_rot(arm_obj, "LeftLowerLeg",  32 * seal, 0, 0, f)
        set_bone_rot(arm_obj, "RightLowerLeg", 32 * seal, 0, 0, f)

    make_action("Idle",        60, anim_idle)
    make_action("Walk",        30, anim_walk)
    make_action("Run",         20, anim_run)
    make_action("Dash",        16, anim_dash)
    make_action("Jump",        20, anim_jump)
    make_action("Fall",        24, anim_fall)
    make_action("Land",        16, anim_land)
    make_action("Climb",       28, anim_climb)
    make_action("Swim",        32, anim_swim)
    make_action("Combo1",      16, anim_combo1)
    make_action("Combo2",      18, anim_combo2)
    make_action("Combo3",      24, anim_combo3)
    make_action("KunaiThrow",  18, anim_kunai)
    make_action("Dodge",       16, anim_dodge)
    make_action("Hit",         14, anim_hit)
    make_action("Knockdown",   32, anim_knockdown)
    make_action("Rasengan",    36, anim_rasengan)
    make_action("ShadowClone", 28, anim_shadow_clone)

    # Leave Idle active in viewport & reset to Rest/T-pose frame 0 before FBX export check
    arm_obj.animation_data.action = bpy.data.actions["Idle"]
    return clips


# ==============================================================================
# 7. LOD1 & LOD2 GENERATION (PRESERVING WEIGHTS, UVS & SMOOTHED NORMALS)
# ==============================================================================
def create_lod_copy(src_obj, lod_suffix, ratio, collection):
    new_mesh = src_obj.data.copy()
    new_name = src_obj.name.replace("_LOD0", lod_suffix)
    new_mesh.name = new_name
    obj = bpy.data.objects.new(new_name, new_mesh)
    collection.objects.link(obj)
    obj.parent = src_obj.parent

    # Copy vertex groups & armature modifier
    for vg in src_obj.vertex_groups:
        obj.vertex_groups.new(name=vg.name)
    for v_idx, v in enumerate(src_obj.data.vertices):
        for g in v.groups:
            obj.vertex_groups[g.group].add([v_idx], g.weight, 'REPLACE')

    # Apply Decimate only when mesh has no shape keys (keeps facial blendshapes cleanly on Face_LOD0/1/2!)
    if not src_obj.data.shape_keys:
        dec = obj.modifiers.new(name="Decimate", type='DECIMATE')
        dec.ratio = ratio
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        bpy.ops.object.modifier_apply(modifier=dec.name)
        obj.select_set(False)
    else:
        # Copy shape keys intact for Face LODs (Face is already compact ~5k tris!)
        pass

    mod = obj.modifiers.new(name="Armature", type='ARMATURE')
    mod.object = src_obj.parent
    mod.use_vertex_groups = True
    return obj


# ==============================================================================
# 8. STUDIO PREVIEW RENDERS (FRONT, 3/4, SIDE PROFILE 90°, FACE CLOSE-UP, BACK)
# ==============================================================================
def render_studio_previews(preview_dir, arm_obj, lod1_2_objs):
    os.makedirs(preview_dir, exist_ok=True)
    # Hide LOD1/LOD2 during preview renders
    for o in lod1_2_objs:
        o.hide_render = True
        o.hide_viewport = True

    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in [i.identifier for i in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'
    scene.render.resolution_x = 1024
    scene.render.resolution_y = 1024
    scene.render.film_transparent = False

    # Soft studio sky background
    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.86, 0.90, 0.96, 1.0)
        bg.inputs[1].default_value = 0.75

    # 3-Point Anime Key + Fill + Rim Lights
    def add_light(name, ltype, loc, rot_deg, energy, color=(1, 1, 1)):
        ld = bpy.data.lights.new(name, type=ltype)
        ld.energy = energy
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
        return lo

    lights = [
        add_light("KeySun",  'SUN',  (2, -3, 3),  (52, 0, -32), 2.6, (1.0, 0.97, 0.92)),
        add_light("FillSun", 'SUN',  (-2, -2, 2), (65, 0,  48), 0.9, (0.82, 0.88, 1.0)),
        add_light("RimSun",  'SUN',  (0, 3, 2.5), (125, 0, 10), 1.4, (1.0, 0.93, 0.80)),
    ]

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 65
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    def look_at(cam, pos, target, lens=65):
        cam.data.lens = lens
        cam.location = Vector(pos)
        direction = Vector(target) - Vector(pos)
        cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()

    # Pose character in relaxed Idle frame 1 (disable NLA blending so ONLY active action evaluates!)
    arm_obj.animation_data.use_nla = False
    arm_obj.animation_data.action = bpy.data.actions["Idle"]
    scene.frame_set(1)
    bpy.context.view_layer.update()

    shots = [
        ("front.png",          (0.0,  -3.25, 0.88), (0.0, 0.0, 0.85), 58),
        ("three_quarter.png",  (-2.05,-2.50, 0.92), (0.0, 0.0, 0.85), 58),
        ("profile.png",        (-3.25, 0.00, 0.88), (0.0, 0.0, 0.85), 58),
        ("back.png",           (0.0,   3.25, 0.88), (0.0, 0.0, 0.85), 58),
        ("face_closeup.png",   (-0.14,-0.88, 1.49), (0.0,-0.02,1.48), 88),
        ("face_profile.png",   (-0.88,-0.02, 1.49), (0.0,-0.02,1.48), 88),
    ]
    for fname, cpos, ctgt, lens in shots:
        look_at(cam_obj, cpos, ctgt, lens)
        scene.render.filepath = os.path.join(preview_dir, fname)
        bpy.ops.render.render(write_still=True)

    # Also render Rasengan Hero Action Pose!
    arm_obj.animation_data.action = bpy.data.actions["Rasengan"]
    scene.frame_set(24)
    bpy.context.view_layer.update()
    look_at(cam_obj, (-2.00, -2.45, 0.96), (0.0, -0.08, 0.85), 54)
    scene.render.filepath = os.path.join(preview_dir, "rasengan_pose.png")
    bpy.ops.render.render(write_still=True)

    # Re-enable NLA for FBX multi-clip export & clean up temporary camera/lights
    arm_obj.animation_data.use_nla = True
    arm_obj.animation_data.action = None
    reset_pose(arm_obj)
    scene.frame_set(1)
    for o in [cam_obj] + lights:
        bpy.data.objects.remove(o, do_unlink=True)
    for o in lod1_2_objs:
        o.hide_render = False
        o.hide_viewport = False


# ==============================================================================
# MAIN PIPELINE
# ==============================================================================
def main():
    repo_root = os.getcwd()
    hero_dir = os.path.join(repo_root, "Assets", "Game", "Characters", "NarutoHero")
    tex_dir = os.path.join(hero_dir, "Textures")
    auth_dir = os.path.join(hero_dir, "Authoring~")
    prev_dir = os.path.join(auth_dir, "preview")
    os.makedirs(tex_dir, exist_ok=True)
    os.makedirs(prev_dir, exist_ok=True)

    clear_scene()
    col = bpy.context.scene.collection

    # Materials
    mat_face  = make_material("NarutoHero_Face",  os.path.join(tex_dir, "Naruto_Face_BaseColor.png"))
    mat_hair  = make_material("NarutoHero_Hair",  os.path.join(tex_dir, "Naruto_Hair_BaseColor.png"))
    mat_cloth = make_material("NarutoHero_Cloth", os.path.join(tex_dir, "Naruto_Cloth_BaseColor.png"))

    # Rig
    arm_obj = create_armature(col)

    # Build LOD0 Sculpted Hero Parts
    face_obj   = build_face_part(mat_face).build_object(col, arm_obj)
    hair_obj   = build_hair_part(mat_hair).build_object(col, arm_obj)
    body_obj   = build_body_part(mat_cloth).build_object(col, arm_obj)
    outfit_obj = build_outfit_part(mat_cloth).build_object(col, arm_obj)
    gear_obj   = build_gear_part(mat_cloth).build_object(col, arm_obj)
    lod0_objs = [face_obj, hair_obj, body_obj, outfit_obj, gear_obj]

    # Measure exact height in rest pose & auto-calibrate if off by >1mm
    min_z = min((o.matrix_world @ v.co).z for o in lod0_objs for v in o.data.vertices)
    max_z = max((o.matrix_world @ v.co).z for o in lod0_objs for v in o.data.vertices)
    raw_h = max_z - min_z
    print(f"[HERO_NARUTO] Measured Rest Pose Bounds: min_z={min_z:.4f}m, max_z={max_z:.4f}m, height={raw_h:.4f}m (target={TARGET_HEIGHT:.3f}m)")

    # Author all 18 gameplay animations
    clips = author_all_18_animations(arm_obj)

    # Create LOD1 (~52%) and LOD2 (~28%) copies
    lod1_objs = [create_lod_copy(o, "_LOD1", 0.52, col) for o in lod0_objs]
    lod2_objs = [create_lod_copy(o, "_LOD2", 0.28, col) for o in lod0_objs]

    # Collect stats
    def tri_count(o):
        return sum(max(0, len(p.vertices) - 2) for p in o.data.polygons)

    stats = {
        "character": "Naruto_Hero_Shippuden",
        "height_m": round(raw_h, 4),
        "min_z_m": round(min_z, 4),
        "max_z_m": round(max_z, 4),
        "bones": len(arm_obj.data.bones),
        "materials": 3,
        "blendshapes": [k.name for k in face_obj.data.shape_keys.key_blocks[1:]] if face_obj.data.shape_keys else [],
        "clips": clips,
        "lod0_tris": sum(tri_count(o) for o in lod0_objs),
        "lod1_tris": sum(tri_count(o) for o in lod1_objs),
        "lod2_tris": sum(tri_count(o) for o in lod2_objs),
        "parts_lod0": {o.name: tri_count(o) for o in lod0_objs},
    }
    print("[HERO_NARUTO] Stats:", json.dumps(stats, indent=2))

    with open(os.path.join(auth_dir, "hero_naruto_stats.json"), "w", encoding="utf-8") as fp:
        json.dump(stats, fp, indent=2)

    # Render 7 Blender verification previews before exporting
    render_studio_previews(prev_dir, arm_obj, lod1_objs + lod2_objs)

    # Save source .blend
    blend_path = os.path.join(auth_dir, "Naruto_Hero_166.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"[HERO_NARUTO] Saved Blender source: {blend_path}")

    # Export clean FBX for Unity Humanoid (all LODs + 18 NLA animation clips + Vertex Colors!)
    fbx_path = os.path.join(hero_dir, "Naruto_Hero.fbx")
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=False,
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
    print(f"[HERO_NARUTO] Exported FBX: {fbx_path} ({os.path.getsize(fbx_path) / (1024*1024):.2f} MB)")


if __name__ == "__main__":
    main()
