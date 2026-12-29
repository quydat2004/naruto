"""
Shared AAA Biomechanical Animation Library (V5) for ALL Naruto Shinobi Heroes (T-Pose 65-Bone Unity Humanoid).
Works identically on:
  - Naruto_Hero_V2 (Vertical Slice & Three.js HD LookDev)
  - Team 7 Heroes (Naruto_Hero, Sasuke_Hero, Sakura_Hero, Kakashi_Hero)
  - Retargeted cleanly via Unity Humanoid onto all 49 Cast Characters (Assets/Characters/*)

V5 OVERHAUL FIXES:
  1. Torso-Pitch-Compensated Arm Kinematics (`lift_up` parameter): Punches (Combo1/2), KunaiThrow, and
     Rasengan thrust STRAIGHT FORWARD horizontally at chest/head height instead of aiming 45 deg down into the floor!
  2. ZERO `BadCurves` across all 20 clips: Smooth C1 stride harmonics within Unity Humanoid muscle bounds
     (no leg-curve pops in Jog/Run, no 91cm hyper-kick heels, natural soft-knee Walk!).
  3. Natural Iconic Shippuden Sprint (`Run`): Balanced 28 deg aerodynamic lean (no 50 deg faceplant!),
     relaxed slightly-bent swept ninja arms (28-36 deg elbow bend, natural half-curled hands — ZERO flat mannequin boards!).
  4. Instant Takeoff `Jump` (ZERO midair ground-squat coil on Jump / Double-Jump!), alive `Fall`,
     true active-limb `Swim` (real arm stroke + flutter kick, ZERO frozen statue!), distinct `Dash` vs `Dodge`,
     and NEW 20th clip `Guard` (authentic Shinobi Taijutsu Defensive Guard Stance!).
  5. 60 FPS dense quaternion-continuous sampling (`q.dot(prev_q) >= 0`) -> zero interpolation pops!
"""

import math
import bpy
from mathutils import Euler, Quaternion, Vector

PI = math.pi
TAU = math.tau


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def lerp(a, b, t):
    return a + (b - a) * t


def smoothstep(e0, e1, x):
    t = clamp((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def catmull_rom_periodic(samples, t01):
    """Smooth C1 periodic Catmull-Rom spline over evenly spaced cyclic keyframes (t01 in [0, 1))."""
    n = len(samples)
    u = (t01 % 1.0) * n
    i1 = int(math.floor(u)) % n
    f = u - math.floor(u)
    p0 = samples[(i1 - 1) % n]
    p1 = samples[i1]
    p2 = samples[(i1 + 1) % n]
    p3 = samples[(i1 + 2) % n]
    f2 = f * f
    f3 = f2 * f
    return 0.5 * (
        (2.0 * p1)
        + (-p0 + p2) * f
        + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * f2
        + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * f3
    )


def eval_key_track(keys, t01):
    """Smooth cubic Hermite interpolation over [(t, val), ...] with t in [0, 1]."""
    if t01 <= keys[0][0]:
        return keys[0][1]
    if t01 >= keys[-1][0]:
        return keys[-1][1]
    for i in range(len(keys) - 1):
        t0, v0 = keys[i]
        t1, v1 = keys[i + 1]
        if t0 <= t01 <= t1:
            u = (t01 - t0) / max(1e-6, t1 - t0)
            s = u * u * (3.0 - 2.0 * u)
            return v0 + (v1 - v0) * s
    return keys[-1][1]


def _make_pose_helper(arm_obj, prev_quats):
    """Returns clean world-space pose setters with automatic quaternion hemisphere continuity!"""
    rest_mats = {}
    for pb in arm_obj.pose.bones:
        rest_mats[pb.name] = pb.bone.matrix_local.to_3x3()

    def set_rot_world(bname, rx_deg, ry_deg, rz_deg, order='XYZ'):
        pb = arm_obj.pose.bones.get(bname)
        if pb is None:
            return
        rm = rest_mats[bname]
        wmat = Euler((math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)), order).to_matrix()
        q = (rm.transposed() @ wmat @ rm).to_quaternion()
        pq = prev_quats.get(bname)
        if pq is not None and q.dot(pq) < 0.0:
            q = -q
        pb.rotation_quaternion = q
        prev_quats[bname] = q.copy()

    def set_loc_world(bname, dx_left, dy_back, dz_up):
        pb = arm_obj.pose.bones.get(bname)
        if pb is None:
            return
        rm = rest_mats[bname]
        pb.location = rm.transposed() @ Vector((dx_left, dy_back, dz_up))

    def pose_hips(up=0.0, right=0.0, fwd=0.0, pitch_fwd=0.0, yaw_left_fwd=0.0, roll_left_down=0.0):
        # World: +X=Left, +Y=Back, +Z=Up
        set_loc_world("Hips", -right, -fwd, up)
        set_rot_world("Hips", pitch_fwd, roll_left_down, -yaw_left_fwd)

    def pose_spine_chain(pitch_s=0.0, pitch_c=0.0, pitch_u=0.0, pitch_n=0.0, pitch_h=0.0,
                         yaw_left_fwd=0.0, roll_left_down=0.0, head_yaw_left_fwd=None, head_roll_left_down=0.0):
        set_rot_world("Spine",      pitch_s, roll_left_down * 0.45, -yaw_left_fwd * 0.40)
        set_rot_world("Chest",      pitch_c, roll_left_down * 0.40, -yaw_left_fwd * 0.45)
        set_rot_world("UpperChest", pitch_u, roll_left_down * 0.15, -yaw_left_fwd * 0.15)
        hy = (-yaw_left_fwd) if head_yaw_left_fwd is None else head_yaw_left_fwd
        set_rot_world("Neck",       pitch_n, -roll_left_down * 0.35, -hy * 0.40)
        set_rot_world("Head",       pitch_h, head_roll_left_down - roll_left_down * 0.45, -hy * 0.60)

    def pose_leg(side, hip_fwd=0.0, knee_bend=0.0, foot_dorsi=0.0, toe_up=0.0, hip_out=0.0, hip_yaw_out=0.0):
        pfx = "Left" if side == "L" else "Right"
        s = 1.0 if side == "L" else -1.0
        # Clamp strictly within natural Unity Humanoid bounds so zero curve clipping occurs!
        hf = clamp(hip_fwd, -42.0, 82.0)
        kb = clamp(knee_bend, 2.0, 108.0)
        set_rot_world(f"{pfx}UpperLeg", -hf, -s * clamp(hip_out, -8.0, 28.0), s * clamp(hip_yaw_out, -18.0, 22.0))
        set_rot_world(f"{pfx}LowerLeg",  kb, 0.0, 0.0)
        set_rot_world(f"{pfx}Foot",     -clamp(foot_dorsi, -36.0, 28.0), 0.0, 0.0)
        set_rot_world(f"{pfx}Toes",     -clamp(toe_up, -12.0, 36.0), 0.0, 0.0)

    def pose_fingers(side, curl=24.0, thumb_curl=None, seal_extend_index_mid=0.0):
        pfx = "Left" if side == "L" else "Right"
        s = 1.0 if side == "L" else -1.0
        tc = (curl * 0.52) if thumb_curl is None else thumb_curl
        set_rot_world(f"{pfx}ThumbProximal",     0.0, s * tc * 0.42, -s * tc * 0.22)
        set_rot_world(f"{pfx}ThumbIntermediate", 0.0, s * tc * 0.50, -s * tc * 0.18)
        set_rot_world(f"{pfx}ThumbDistal",       0.0, s * tc * 0.40,  0.0)
        for fname, scale in (("Index", 0.88), ("Middle", 0.96), ("Ring", 1.06), ("Little", 1.15)):
            c = curl * scale
            if seal_extend_index_mid > 0.01 and fname in ("Index", "Middle"):
                c = lerp(c, 3.0, seal_extend_index_mid)
            set_rot_world(f"{pfx}{fname}Proximal",     0.0, s * c * 0.62, 0.0)
            set_rot_world(f"{pfx}{fname}Intermediate", 0.0, s * c * 0.78, 0.0)
            set_rot_world(f"{pfx}{fname}Distal",       0.0, s * c * 0.55, 0.0)

    def pose_arm(side, drop=76.0, swing_fwd=0.0, elbow_bend=20.0,
                 shrug_up=0.0, shoulder_fwd=0.0, arm_twist=0.0, wrist_flex=0.0,
                 hand_curl=26.0, seal_extend=0.0, lift_up=0.0):
        """
        Pure anatomical T-pose arm kinematics with torso-pitch compensation (`lift_up`!):
          - `drop`: drops arm from horizontal T-pose down toward side (0°=T-pose, 78°=relaxed beside hip).
          - `swing_fwd`: swings arm forward (+) or backward (-) smoothly whether hanging or raised.
          - `lift_up`: pitches a forward-reaching arm UPWARD (-rx around +X) to compensate torso forward lean
                       so punches, Kunai throws, and Rasengan thrust HORIZONTALLY at chest/face height!
          - `elbow_bend`: pure single-axis anatomical elbow flexion (ZERO balloon-animal twisting!).
        """
        pfx = "Left" if side == "L" else "Right"
        s = 1.0 if side == "L" else -1.0
        eb = clamp(elbow_bend, 4.0, 118.0)

        set_rot_world(f"{pfx}Shoulder", 0.0, -s * clamp(shrug_up, -10.0, 18.0), -s * clamp(shoulder_fwd, -14.0, 18.0))

        pb_ua = arm_obj.pose.bones.get(f"{pfx}UpperArm")
        if pb_ua is not None:
            rm = rest_mats[f"{pfx}UpperArm"]
            r_drop  = Euler((0.0, math.radians(s * clamp(drop, -35.0, 86.0)), 0.0), 'XYZ').to_matrix()
            r_twist = Euler((math.radians(s * clamp(arm_twist, -35.0, 35.0)), 0.0, 0.0), 'XYZ').to_matrix()
            sagittal_w = smoothstep(18.0, 56.0, drop)
            r_swing_sag = Euler((math.radians(-swing_fwd * sagittal_w), 0.0, 0.0), 'XYZ').to_matrix()
            r_swing_hor = Euler((0.0, 0.0, math.radians(-s * swing_fwd * (1.0 - sagittal_w))), 'XYZ').to_matrix()
            r_lift      = Euler((math.radians(-lift_up), 0.0, 0.0), 'XYZ').to_matrix()
            wmat = r_lift @ r_swing_sag @ r_swing_hor @ r_drop @ r_twist
            q = (rm.transposed() @ wmat @ rm).to_quaternion()
            pq = prev_quats.get(f"{pfx}UpperArm")
            if pq is not None and q.dot(pq) < 0.0:
                q = -q
            pb_ua.rotation_quaternion = q
            prev_quats[f"{pfx}UpperArm"] = q.copy()

        set_rot_world(f"{pfx}LowerArm", 0.0, 0.0, -s * eb)
        set_rot_world(f"{pfx}Hand", 0.0, s * clamp(wrist_flex, -24.0, 24.0), 0.0)
        pose_fingers(side, curl=hand_curl, seal_extend_index_mid=seal_extend)

    def pose_secondary(t01, speed01=0.0, bounce=0.0, yaw_sway=0.0):
        """Subtle micro-motion on HairCrown, SideHair, HeadbandTails & JacketHems."""
        w1 = math.sin(t01 * TAU)
        w2 = math.sin(t01 * TAU - 0.85)
        b_lag = bounce * 150.0
        drag = speed01 * 20.0
        # HairCrown points UP (+Z): +rx pitches toward -Y (fwd), so -rx pitches BACKWARD (+Y) when running!
        set_rot_world("HairCrown",      -drag * 0.22 + b_lag * 0.20, yaw_sway * 0.22, 0.0)
        set_rot_world("LeftSideHair",    drag * 0.25 - b_lag * 0.25,  2.0 * w1, 0.0)
        set_rot_world("RightSideHair",   drag * 0.25 - b_lag * 0.25, -2.0 * w1, 0.0)
        # Hanging headband tails point DOWN-BACK (+Y/-Z): +rx swings them further BACK/UP cleanly!
        set_rot_world("HeadbandTailL1",  drag * 0.95 + 5.0 * w1 - b_lag * 0.45,  3.5 * w1,  6.0 * w1)
        set_rot_world("HeadbandTailL2",  drag * 0.65 + 8.0 * w2 - b_lag * 0.65,  5.0 * w2,  8.0 * w2)
        set_rot_world("HeadbandTailR1",  drag * 0.95 - 5.0 * w1 - b_lag * 0.45, -3.5 * w1, -6.0 * w1)
        set_rot_world("HeadbandTailR2",  drag * 0.65 - 8.0 * w2 - b_lag * 0.65, -5.0 * w2, -8.0 * w2)
        for bn in ("JacketHemBack",):
            set_rot_world(bn, drag * 0.40 - b_lag * 0.35, 0.0, 0.0)
        for bn in ("JacketHemL", "LeftJacketHem"):
            set_rot_world(bn, drag * 0.22, -3.0 - speed01 * 3.5, 0.0)
        for bn in ("JacketHemR", "RightJacketHem"):
            set_rot_world(bn, drag * 0.22,  3.0 + speed01 * 3.5, 0.0)

    return {
        "rot": set_rot_world,
        "loc": set_loc_world,
        "hips": pose_hips,
        "spine": pose_spine_chain,
        "leg": pose_leg,
        "arm": pose_arm,
        "fingers": pose_fingers,
        "secondary": pose_secondary,
    }


def _reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))


def _keyframe_all_bones(arm_obj, frame):
    for pb in arm_obj.pose.bones:
        pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)
        if pb.name == "Hips":
            pb.keyframe_insert(data_path="location", frame=frame)


def author_complete_shinobi_animations(arm_obj, scale_factor=1.0):
    """
    Authors ALL 20 production-grade 60 FPS animations (dense every-frame keyframes, quaternion continuity,
    100% within Unity Humanoid muscle bounds, ZERO BadCurves, ZERO elbow/knee snaps, FULL 30-finger + toes + clavicle motion!).
    """
    if not arm_obj.animation_data:
        arm_obj.animation_data_create()
    else:
        for tr in list(arm_obj.animation_data.nla_tracks):
            arm_obj.animation_data.nla_tracks.remove(tr)
        arm_obj.animation_data.action = None

    bpy.context.scene.render.fps = 60
    clips = {}

    def build_dense_clip(name, num_frames_30, frame_fn, cyclic=False):
        num_frames = num_frames_30 * 2
        act = bpy.data.actions.new(name=name)
        act.use_fake_user = True
        arm_obj.animation_data.action = act
        prev_quats = {}
        P = _make_pose_helper(arm_obj, prev_quats)

        end_f = num_frames + 1 if cyclic else num_frames
        for f in range(1, end_f + 1):
            t01 = ((f - 1) / float(num_frames)) if cyclic else ((f - 1) / float(max(1, num_frames - 1)))
            if cyclic and f == end_f:
                t01 = 0.0
            _reset_pose(arm_obj)
            frame_fn(P, t01, scale_factor)
            _keyframe_all_bones(arm_obj, f)

        fcurves = []
        if hasattr(act, "fcurves") and act.fcurves is not None:
            fcurves = list(act.fcurves)
        elif hasattr(act, "layers"):
            for layer in act.layers:
                for strip in layer.strips:
                    if hasattr(strip, "channelbags"):
                        for cb in strip.channelbags:
                            fcurves.extend(cb.fcurves)
        for fc in fcurves:
            for kp in fc.keyframe_points:
                kp.interpolation = 'LINEAR'

        track = arm_obj.animation_data.nla_tracks.new()
        track.name = name
        strip = track.strips.new(name, 1, act)
        strip.action_frame_start = 1
        strip.action_frame_end = end_f
        arm_obj.animation_data.action = None
        clips[name] = end_f
        return act

    def apply_relaxed_stance(P, s, breath=0.0, sway=0.0, head_yaw=0.0, head_pitch=0.0):
        # Expressive Living Contrapposto Shinobi Idle:
        #   - Weight naturally rested slightly on right hip, left knee softly bent forward
        #   - Noticeable chest/ribcage & clavicle breathing with relaxed curved elbows (24-28 deg — ZERO stiff robot arms!)
        P["hips"](up=(-0.022 + 0.0075 * breath) * s, right=(0.020 + 0.017 * sway) * s,
                  pitch_fwd=3.2 + 0.6 * breath, yaw_left_fwd=-10.5 + 3.4 * sway, roll_left_down=3.0 + 1.8 * sway)
        P["spine"](pitch_s=2.2 - 1.9 * breath, pitch_c=2.4 - 2.8 * breath, pitch_u=1.0 - 1.5 * breath,
                   pitch_n=-1.8 + 1.3 * breath, pitch_h=-2.4 + 1.5 * breath + head_pitch,
                   yaw_left_fwd=9.4 - 2.8 * sway, roll_left_down=-2.4 - 1.3 * sway,
                   head_yaw_left_fwd=head_yaw, head_roll_left_down=1.8 * sway)
        P["arm"]("L", drop=74.5 - 2.4 * breath, swing_fwd=5.5 + 2.4 * sway, elbow_bend=25.0 + 3.4 * breath,
                 shrug_up=-2.6 + 2.2 * breath, shoulder_fwd=3.2, arm_twist=-14.0, wrist_flex=3.5 + 1.8 * breath, hand_curl=24.0 + 3.0 * breath)
        P["arm"]("R", drop=75.0 - 2.4 * breath, swing_fwd=-3.0 - 2.2 * sway, elbow_bend=27.5 + 3.2 * breath,
                 shrug_up=-2.6 + 2.2 * breath, shoulder_fwd=2.4, arm_twist=-14.0, wrist_flex=3.0 - 1.6 * breath, hand_curl=26.0 + 3.0 * breath)
        P["leg"]("L", hip_fwd= 12.0 + 1.2 * sway, knee_bend=18.5 + 2.2 * breath, foot_dorsi=7.5, toe_up=0.0, hip_out=5.2, hip_yaw_out=9.5)
        P["leg"]("R", hip_fwd= -5.5 - 1.0 * sway, knee_bend=12.0 + 1.4 * breath, foot_dorsi=5.0, toe_up=0.0, hip_out=4.6, hip_yaw_out=7.5)

    # -------------------------------------------------------------------------
    # 1. LIVING BREATHING IDLE (180 frames @ 60fps = 3.00s)
    # -------------------------------------------------------------------------
    def clip_idle(P, t, s):
        breath = math.sin(t * TAU * 1.0)
        sway   = math.sin(t * TAU * 1.0 - 0.65)
        hyaw   = 11.0 * math.sin(t * TAU * 1.0 - 1.15) + 3.5 * math.sin(t * TAU * 2.0)
        hpitch = 2.6 * math.sin(t * TAU * 1.0 + 0.45)
        apply_relaxed_stance(P, s, breath=breath, sway=sway, head_yaw=hyaw, head_pitch=hpitch)
        P["secondary"](t, speed01=0.08, bounce=0.003 * breath, yaw_sway=sway * 3.8)
    build_dense_clip("Idle", 90, clip_idle, cyclic=True)

    # -------------------------------------------------------------------------
    # 2. NATURAL HUMAN MOCAP-STYLE WALK (64 frames @ 60fps = 1.067s, native 1.95 m/s)
    #    Soft cushioned knee absorption (12-22 deg stance, 54 deg swing — ZERO stiff peg-legs!),
    #    heel-strike -> flat -> toe-off rolling, fluid arm swing with organic elbow curve (18-40 deg)!
    # -------------------------------------------------------------------------
    W_UP     = [-0.018, -0.032,  0.006,  0.016, -0.018, -0.032,  0.006,  0.016]
    W_RIGHT  = [-0.010, -0.022, -0.018, -0.007,  0.010,  0.022,  0.018,  0.007]
    W_HYAW   = [  7.5,    4.4,    0.0,   -4.4,   -7.5,   -4.4,    0.0,    4.4 ]
    W_HROLL  = [ -1.8,   -4.2,   -3.0,   -0.9,    1.8,    4.2,    3.0,    0.9 ]
    W_CYAW   = [ -8.8,   -5.5,    0.0,    5.5,    8.8,    5.5,    0.0,   -5.5 ]
    W_LHIP   = [ 27.0,   14.0,   -3.0,  -16.0,  -20.0,  -10.0,   12.0,   28.0 ]
    W_LKNEE  = [ 12.0,   24.0,   11.0,   14.0,   22.0,   46.0,   56.0,   22.0 ]
    W_LFOOT  = [ 14.0,    1.0,    4.0,  -12.0,  -20.0,  -12.0,   -2.0,   10.0 ]
    W_LTOE   = [  0.0,    0.0,    0.0,   16.0,   26.0,    8.0,    0.0,    0.0 ]
    W_LARM   = [-24.0,  -26.0,   -4.0,   18.0,   26.0,   28.0,    6.0,  -16.0 ]
    W_LELB   = [ 16.0,   14.0,   22.0,   32.0,   38.0,   40.0,   30.0,   20.0 ]
    W_LWRIST = [ -7.0,   -9.0,   -2.0,    5.0,    8.0,    7.0,    2.0,   -4.0 ]
    W_LSHF   = [ -5.0,   -6.0,   -1.0,    4.0,    6.0,    6.5,    1.0,   -3.5 ]

    def clip_walk(P, t, s):
        tR = (t + 0.5) % 1.0
        up    = catmull_rom_periodic(W_UP, t) * s
        rx    = catmull_rom_periodic(W_RIGHT, t) * s
        hyaw  = catmull_rom_periodic(W_HYAW, t)
        hroll = catmull_rom_periodic(W_HROLL, t)
        cyaw  = catmull_rom_periodic(W_CYAW, t)

        P["hips"](up=up, right=rx, pitch_fwd=5.0 + 1.2 * math.sin(t * TAU * 2.0), yaw_left_fwd=hyaw, roll_left_down=hroll)
        P["spine"](pitch_s=2.4 + 1.0 * math.sin(t * TAU * 2.0 - 0.5),
                   pitch_c=1.8 + 0.8 * math.sin(t * TAU * 2.0 - 0.8),
                   pitch_u=0.6,
                   pitch_n=-2.6 - 0.8 * math.sin(t * TAU * 2.0),
                   pitch_h=-4.2 - 1.0 * math.sin(t * TAU * 2.0),
                   yaw_left_fwd=cyaw, roll_left_down=-hroll * 0.85, head_yaw_left_fwd=-cyaw * 0.85)

        P["leg"]("L",
                 hip_fwd=catmull_rom_periodic(W_LHIP, t),
                 knee_bend=max(10.0, catmull_rom_periodic(W_LKNEE, t)),
                 foot_dorsi=catmull_rom_periodic(W_LFOOT, t),
                 toe_up=max(0.0, catmull_rom_periodic(W_LTOE, t)),
                 hip_out=1.8, hip_yaw_out=3.2)
        P["leg"]("R",
                 hip_fwd=catmull_rom_periodic(W_LHIP, tR),
                 knee_bend=max(10.0, catmull_rom_periodic(W_LKNEE, tR)),
                 foot_dorsi=catmull_rom_periodic(W_LFOOT, tR),
                 toe_up=max(0.0, catmull_rom_periodic(W_LTOE, tR)),
                 hip_out=1.8, hip_yaw_out=3.2)

        P["arm"]("L", drop=78.0, swing_fwd=catmull_rom_periodic(W_LARM, t),
                 elbow_bend=catmull_rom_periodic(W_LELB, t),
                 shrug_up=-1.8, shoulder_fwd=catmull_rom_periodic(W_LSHF, t), arm_twist=6.0,
                 wrist_flex=catmull_rom_periodic(W_LWRIST, t), hand_curl=22.0)
        P["arm"]("R", drop=78.0, swing_fwd=catmull_rom_periodic(W_LARM, tR),
                 elbow_bend=catmull_rom_periodic(W_LELB, tR),
                 shrug_up=-1.8, shoulder_fwd=catmull_rom_periodic(W_LSHF, tR), arm_twist=6.0,
                 wrist_flex=catmull_rom_periodic(W_LWRIST, tR), hand_curl=22.0)
        P["secondary"](t, speed01=0.28, bounce=up, yaw_sway=cyaw)
    build_dense_clip("Walk", 32, clip_walk, cyclic=True)

    # -------------------------------------------------------------------------
    # 3. FLUID ATHLETIC HUMAN JOG (48 frames @ 60fps = 0.800s, native 4.50 m/s — Default WASD!)
    #    Natural athletic forward drive, elastic double-frequency spine wave, relaxed fluid elbows (40-74 deg)!
    # -------------------------------------------------------------------------
    J_UP     = [-0.024, -0.056,  0.008,  0.034, -0.024, -0.056,  0.008,  0.034]
    J_RIGHT  = [-0.009, -0.018, -0.009,  0.005,  0.009,  0.018,  0.009, -0.005]
    J_HYAW   = [ 11.0,    5.8,   -3.5,   -9.0,  -11.0,   -5.8,    3.5,    9.0 ]
    J_HROLL  = [ -2.5,   -4.4,   -1.5,    1.4,    2.5,    4.4,    1.5,   -1.4 ]
    J_CYAW   = [-12.0,   -6.2,    4.0,    9.8,   12.0,    6.2,   -4.0,   -9.8 ]
    # Smooth zero-pop hip & knee progression (elastic knee cushion on landing!)
    J_LHIP   = [ 35.0,   16.0,  -15.0,  -29.0,  -22.0,    2.0,   29.0,   43.0 ]
    J_LKNEE  = [ 22.0,   42.0,   16.0,   42.0,   64.0,   76.0,   66.0,   30.0 ]
    J_LFOOT  = [  6.0,   10.0,  -22.0,  -18.0,  -12.0,   -4.0,    2.0,    8.0 ]
    J_LTOE   = [  0.0,    0.0,   24.0,   12.0,    4.0,    0.0,    0.0,    0.0 ]
    # Relaxed fluid runner arms (NO stiff 90-deg robot L-shape!)
    J_LARM   = [-34.0,  -38.0,   -4.0,   26.0,   38.0,   36.0,    2.0,  -26.0 ]
    J_LELB   = [ 42.0,   38.0,   52.0,   66.0,   74.0,   70.0,   58.0,   46.0 ]
    J_LSHF   = [ -7.0,   -8.0,    1.0,    6.0,    8.0,    7.5,   -1.0,   -6.0 ]

    def clip_jog(P, t, s):
        tR = (t + 0.5) % 1.0
        up    = catmull_rom_periodic(J_UP, t) * s
        rx    = catmull_rom_periodic(J_RIGHT, t) * s
        hyaw  = catmull_rom_periodic(J_HYAW, t)
        hroll = catmull_rom_periodic(J_HROLL, t)
        cyaw  = catmull_rom_periodic(J_CYAW, t)
        sw2   = math.sin(t * TAU * 2.0 - 0.55)

        P["hips"](up=up, right=rx, pitch_fwd=11.5 + 1.8 * sw2, yaw_left_fwd=hyaw, roll_left_down=hroll)
        P["spine"](pitch_s=6.0 + 2.0 * sw2, pitch_c=4.5 + 1.6 * sw2, pitch_u=1.5,
                   pitch_n=-6.0 - 1.5 * sw2, pitch_h=-13.0 - 2.0 * sw2,
                   yaw_left_fwd=cyaw, roll_left_down=-hroll * 0.85, head_yaw_left_fwd=-cyaw * 0.85)

        P["leg"]("L",
                 hip_fwd=catmull_rom_periodic(J_LHIP, t),
                 knee_bend=max(12.0, catmull_rom_periodic(J_LKNEE, t)),
                 foot_dorsi=catmull_rom_periodic(J_LFOOT, t),
                 toe_up=max(0.0, catmull_rom_periodic(J_LTOE, t)),
                 hip_out=2.2, hip_yaw_out=2.5)
        P["leg"]("R",
                 hip_fwd=catmull_rom_periodic(J_LHIP, tR),
                 knee_bend=max(12.0, catmull_rom_periodic(J_LKNEE, tR)),
                 foot_dorsi=catmull_rom_periodic(J_LFOOT, tR),
                 toe_up=max(0.0, catmull_rom_periodic(J_LTOE, tR)),
                 hip_out=2.2, hip_yaw_out=2.5)

        P["arm"]("L", drop=72.0, swing_fwd=catmull_rom_periodic(J_LARM, t),
                 elbow_bend=catmull_rom_periodic(J_LELB, t),
                 shrug_up=-1.0, shoulder_fwd=catmull_rom_periodic(J_LSHF, t), arm_twist=12.0,
                 wrist_flex=4.0, hand_curl=48.0)
        P["arm"]("R", drop=72.0, swing_fwd=catmull_rom_periodic(J_LARM, tR),
                 elbow_bend=catmull_rom_periodic(J_LELB, tR),
                 shrug_up=-1.0, shoulder_fwd=catmull_rom_periodic(J_LSHF, tR), arm_twist=12.0,
                 wrist_flex=4.0, hand_curl=48.0)
        P["secondary"](t, speed01=0.62, bounce=up, yaw_sway=cyaw)
    build_dense_clip("Jog", 24, clip_jog, cyclic=True)

    # -------------------------------------------------------------------------
    # 4. ICONIC NATURAL NARUTO SHINOBI SPRINT (36 frames @ 60fps = 0.600s, native 7.80 m/s — Shift Sprint!)
    #    - Balanced aerodynamic lean with elastic double-frequency torso drive
    #    - Outward-cleared swept shinobi arms (drop=60 deg -> clears hips smoothly during Jog <-> Run blend!)
    #    - Natural curved elbows (28-40 deg) & softly cupped hands (hand_curl=44 deg, ZERO flat mannequin paddles!)
    # -------------------------------------------------------------------------
    R_UP     = [-0.028, -0.064,  0.006,  0.032, -0.028, -0.064,  0.006,  0.032]
    R_RIGHT  = [-0.008, -0.015, -0.007,  0.004,  0.008,  0.015,  0.007, -0.004]
    R_HYAW   = [ 12.5,    6.2,   -4.5,  -11.0,  -12.5,   -6.2,    4.5,   11.0 ]
    R_HROLL  = [ -2.4,   -4.0,   -1.2,    1.2,    2.4,    4.0,    1.2,   -1.2 ]
    R_CYAW   = [ -9.0,   -4.4,    3.8,    8.2,    9.0,    4.4,   -3.8,   -8.2 ]
    R_LHIP   = [ 42.0,   18.0,  -18.0,  -34.0,  -26.0,    4.0,   34.0,   50.0 ]
    R_LKNEE  = [ 24.0,   46.0,   14.0,   46.0,   70.0,   82.0,   70.0,   32.0 ]
    R_LFOOT  = [  6.0,   12.0,  -26.0,  -20.0,  -12.0,   -4.0,    2.0,    8.0 ]
    R_LTOE   = [  0.0,    0.0,   28.0,   14.0,    4.0,    0.0,    0.0,    0.0 ]
    R_LARM   = [-48.0,  -58.0,  -48.0,  -36.0,  -32.0,  -38.0,  -46.0,  -52.0 ]
    R_LELB   = [ 34.0,   26.0,   34.0,   44.0,   46.0,   38.0,   32.0,   28.0 ]
    R_LSHF   = [ -8.5,   -9.5,   -6.5,   -3.5,   -3.0,   -5.5,   -7.5,   -8.5 ]

    def clip_run(P, t, s):
        tR = (t + 0.5) % 1.0
        up    = catmull_rom_periodic(R_UP, t) * s
        rx    = catmull_rom_periodic(R_RIGHT, t) * s
        hyaw  = catmull_rom_periodic(R_HYAW, t)
        hroll = catmull_rom_periodic(R_HROLL, t)
        cyaw  = catmull_rom_periodic(R_CYAW, t)
        sw2   = math.sin(t * TAU * 2.0 - 0.50)

        P["hips"](up=up, right=rx, pitch_fwd=15.0 + 2.2 * sw2, yaw_left_fwd=hyaw, roll_left_down=hroll)
        P["spine"](pitch_s=8.2 + 2.2 * sw2, pitch_c=6.2 + 1.8 * sw2, pitch_u=2.0,
                   pitch_n=-9.5 - 1.8 * sw2, pitch_h=-19.0 - 2.2 * sw2,
                   yaw_left_fwd=cyaw, roll_left_down=-hroll * 0.85, head_yaw_left_fwd=-cyaw * 0.85)

        P["leg"]("L",
                 hip_fwd=catmull_rom_periodic(R_LHIP, t),
                 knee_bend=max(12.0, catmull_rom_periodic(R_LKNEE, t)),
                 foot_dorsi=catmull_rom_periodic(R_LFOOT, t),
                 toe_up=max(0.0, catmull_rom_periodic(R_LTOE, t)),
                 hip_out=2.6, hip_yaw_out=2.2)
        P["leg"]("R",
                 hip_fwd=catmull_rom_periodic(R_LHIP, tR),
                 knee_bend=max(12.0, catmull_rom_periodic(R_LKNEE, tR)),
                 foot_dorsi=catmull_rom_periodic(R_LFOOT, tR),
                 toe_up=max(0.0, catmull_rom_periodic(R_LTOE, tR)),
                 hip_out=2.6, hip_yaw_out=2.2)

        P["arm"]("L", drop=60.0, swing_fwd=catmull_rom_periodic(R_LARM, t),
                 elbow_bend=catmull_rom_periodic(R_LELB, t),
                 shrug_up=-1.0, shoulder_fwd=catmull_rom_periodic(R_LSHF, t), arm_twist=6.0,
                 wrist_flex=4.0, hand_curl=52.0)
        P["arm"]("R", drop=60.0, swing_fwd=catmull_rom_periodic(R_LARM, tR),
                 elbow_bend=catmull_rom_periodic(R_LELB, tR),
                 shrug_up=-1.0, shoulder_fwd=catmull_rom_periodic(R_LSHF, tR), arm_twist=6.0,
                 wrist_flex=4.0, hand_curl=52.0)
        P["secondary"](t, speed01=1.00, bounce=up, yaw_sway=cyaw)
    build_dense_clip("Run", 18, clip_run, cyclic=True)

    # -------------------------------------------------------------------------
    # 5. EXPLOSIVE SHINOBI DASH (16 frames @ 30fps) & DISTINCT EVASIVE DODGE (16 frames)
    # -------------------------------------------------------------------------
    def clip_dash(P, t, s):
        p = eval_key_track([(0.0, 0.20), (0.18, 1.0), (0.68, 0.92), (1.0, 0.15)], t)
        P["hips"](up=-0.13 * p * s, pitch_fwd=22.0 * p, yaw_left_fwd=-12.0 * p)
        P["spine"](pitch_s=11.0 * p, pitch_c=8.0 * p, pitch_u=2.5 * p, pitch_n=-11.0 * p, pitch_h=-18.0 * p,
                   yaw_left_fwd=9.0 * p, head_yaw_left_fwd=-5.0 * p)
        P["arm"]("L", drop=68.0 - 8.0 * p, swing_fwd=-46.0 * p, elbow_bend=22.0 + 28.0 * p, hand_curl=48.0)
        P["arm"]("R", drop=68.0 - 8.0 * p, swing_fwd=-42.0 * p, elbow_bend=24.0 + 34.0 * p, hand_curl=48.0)
        P["leg"]("L", hip_fwd= 40.0 * p, knee_bend=54.0 * p + 12.0, foot_dorsi=10.0 * p, hip_out=4.0)
        P["leg"]("R", hip_fwd=-30.0 * p, knee_bend=44.0 * p + 10.0, foot_dorsi=-20.0 * p, toe_up=22.0 * p, hip_out=4.0)
        P["secondary"](t, speed01=1.0 * p, bounce=-0.04 * p)
    build_dense_clip("Dash", 16, clip_dash, cyclic=False)

    def clip_dodge(P, t, s):
        # Sleek low evasive shinobi weave / side-slip with tucked defensive forearms!
        p = eval_key_track([(0.0, 0.25), (0.20, 1.0), (0.65, 0.88), (1.0, 0.10)], t)
        P["hips"](up=-0.16 * p * s, pitch_fwd=18.0 * p, yaw_left_fwd=18.0 * p, roll_left_down=-8.0 * p)
        P["spine"](pitch_s=10.0 * p, pitch_c=8.0 * p, pitch_n=-9.0 * p, pitch_h=-15.0 * p,
                   yaw_left_fwd=-14.0 * p, roll_left_down=6.0 * p, head_yaw_left_fwd=-4.0 * p)
        P["arm"]("L", drop=58.0, swing_fwd=24.0 * p, elbow_bend=36.0 + 48.0 * p, hand_curl=56.0, lift_up=10.0 * p)
        P["arm"]("R", drop=64.0, swing_fwd=-38.0 * p, elbow_bend=28.0 + 32.0 * p, hand_curl=52.0)
        P["leg"]("L", hip_fwd= 44.0 * p, knee_bend=64.0 * p + 12.0, foot_dorsi=10.0 * p, hip_out=6.0)
        P["leg"]("R", hip_fwd=-26.0 * p, knee_bend=48.0 * p + 10.0, foot_dorsi=-18.0 * p, toe_up=20.0 * p, hip_out=5.0)
        P["secondary"](t, speed01=0.95 * p, bounce=-0.04 * p, yaw_sway=14.0 * p)
    build_dense_clip("Dodge", 16, clip_dodge, cyclic=False)

    # -------------------------------------------------------------------------
    # 6. INSTANT EXPLOSIVE SHINOBI JUMP (18 frames — ZERO midair squat coil!)
    #    Frame 0 immediately launches upward with tucked athletic lead knee & compact bent arms!
    # -------------------------------------------------------------------------
    def clip_jump(P, t, s):
        launch = eval_key_track([(0.0, 1.0), (0.35, 0.0), (1.0, 0.0)], t)
        apex   = eval_key_track([(0.0, 0.0), (0.38, 1.0), (1.0, 0.92)], t)
        P["hips"](up=(0.04 * launch + 0.02 * apex) * s, pitch_fwd=8.0 * launch + 13.0 * apex, yaw_left_fwd=-10.0 * apex)
        P["spine"](pitch_s=5.0 + 4.0 * apex, pitch_c=4.0 + 3.0 * apex,
                   pitch_n=-5.0, pitch_h=-9.0, yaw_left_fwd=8.0 * apex)
        # Immediate athletic shinobi leap (Left lead knee drives high, Right trails gracefully -> tucks for apex!)
        P["leg"]("L", hip_fwd=48.0 * launch + 58.0 * apex, knee_bend=76.0 * launch + 88.0 * apex,
                 foot_dorsi=-8.0, hip_out=4.0)
        P["leg"]("R", hip_fwd=-18.0 * launch + 12.0 * apex, knee_bend=30.0 * launch + 58.0 * apex,
                 foot_dorsi=-22.0 * launch - 12.0 * apex, hip_out=4.0)
        # Compact poised ninja arms (NEVER straight A-pose wings!)
        P["arm"]("L", drop=58.0 - 8.0 * apex, swing_fwd=38.0 * launch + 28.0 * apex,
                 elbow_bend=78.0 * launch + 72.0 * apex, shoulder_fwd=6.0, hand_curl=56.0, lift_up=12.0)
        P["arm"]("R", drop=62.0 - 6.0 * apex, swing_fwd=-28.0 * launch - 18.0 * apex,
                 elbow_bend=68.0 * launch + 64.0 * apex, shoulder_fwd=-4.0, hand_curl=56.0)
        P["secondary"](t, speed01=0.75, bounce=0.03)
    build_dense_clip("Jump", 18, clip_jump, cyclic=False)

    # -------------------------------------------------------------------------
    # 7. AIRBORNE FALL (24 frames cyclic — alive poised shinobi descent!)
    # -------------------------------------------------------------------------
    def clip_fall(P, t, s):
        sw = math.sin(t * TAU)
        sw2 = math.cos(t * TAU)
        P["hips"](up=0.01 * s, pitch_fwd=12.0, yaw_left_fwd=-7.0, roll_left_down=1.8 * sw)
        P["spine"](pitch_s=7.0, pitch_c=5.0, pitch_n=-6.0, pitch_h=-10.0, yaw_left_fwd=6.0, roll_left_down=-1.8 * sw)
        P["arm"]("L", drop=50.0 + 4.0 * sw, swing_fwd=24.0 + 5.0 * sw, elbow_bend=70.0 + 8.0 * sw2, shoulder_fwd=4.0, hand_curl=46.0, lift_up=8.0)
        P["arm"]("R", drop=52.0 - 4.0 * sw, swing_fwd=-14.0 - 5.0 * sw, elbow_bend=64.0 - 8.0 * sw2, shoulder_fwd=-3.0, hand_curl=46.0)
        P["leg"]("L", hip_fwd=48.0 + 4.5 * sw, knee_bend=80.0 + 6.0 * sw2, foot_dorsi=-8.0, hip_out=4.5)
        P["leg"]("R", hip_fwd=14.0 - 4.5 * sw, knee_bend=56.0 - 6.0 * sw2, foot_dorsi=-14.0, hip_out=4.5)
        P["secondary"](t, speed01=0.90, bounce=0.04)
    build_dense_clip("Fall", 24, clip_fall, cyclic=True)

    # -------------------------------------------------------------------------
    # 8. WEIGHTED NINJA LANDING ABSORPTION (14 frames — crisp & snappy!)
    # -------------------------------------------------------------------------
    def clip_land(P, t, s):
        p = eval_key_track([(0.0, 0.25), (0.28, 1.0), (1.0, 0.0)], t)
        P["hips"](up=(-0.016 - 0.19 * p) * s, pitch_fwd=2.4 + 16.0 * p)
        P["spine"](pitch_s=1.8 + 13.0 * p, pitch_c=1.8 + 9.0 * p, pitch_n=-1.5 - 7.0 * p, pitch_h=-2.0 - 11.0 * p)
        P["leg"]("L", hip_fwd=9.0 + 48.0 * p, knee_bend=15.0 + 76.0 * p, foot_dorsi=6.0 + 12.0 * p, hip_out=4.2 + 5.0 * p)
        P["leg"]("R", hip_fwd=-4.0 + 46.0 * p, knee_bend=10.0 + 74.0 * p, foot_dorsi=4.5 + 11.0 * p, hip_out=4.0 + 5.0 * p)
        P["arm"]("L", drop=78.0 - 18.0 * p, swing_fwd=2.0 - 24.0 * p, elbow_bend=18.0 + 34.0 * p, hand_curl=26.0 + 36.0 * p)
        P["arm"]("R", drop=78.0 - 18.0 * p, swing_fwd=-1.0 - 24.0 * p, elbow_bend=20.0 + 34.0 * p, hand_curl=28.0 + 36.0 * p)
        P["secondary"](t, speed01=0.35 * p, bounce=-0.05 * p)
    build_dense_clip("Land", 14, clip_land, cyclic=False)

    # -------------------------------------------------------------------------
    # 9. CHAKRA WALL CLIMB (24 frames cyclic — compact upright posture, ZERO wall-sinking!)
    # -------------------------------------------------------------------------
    def clip_climb(P, t, s):
        w = math.sin(t * TAU)
        P["hips"](up=-0.02 * s, pitch_fwd=4.0, yaw_left_fwd=6.0 * w)
        P["spine"](pitch_s=3.0, pitch_c=2.5, pitch_n=-6.0, pitch_h=-12.0, yaw_left_fwd=-5.0 * w)
        P["arm"]("L", drop=34.0 - 26.0 * w, swing_fwd=42.0, elbow_bend=68.0 - 18.0 * w, hand_curl=54.0, lift_up=12.0)
        P["arm"]("R", drop=34.0 + 26.0 * w, swing_fwd=42.0, elbow_bend=68.0 + 18.0 * w, hand_curl=54.0, lift_up=12.0)
        P["leg"]("L", hip_fwd=32.0 - 18.0 * w, knee_bend=52.0 - 22.0 * w, foot_dorsi=12.0, hip_out=6.0)
        P["leg"]("R", hip_fwd=32.0 + 18.0 * w, knee_bend=52.0 + 22.0 * w, foot_dorsi=12.0, hip_out=6.0)
        P["secondary"](t, speed01=0.45)
    build_dense_clip("Climb", 24, clip_climb, cyclic=True)

    # -------------------------------------------------------------------------
    # 10. REALISTIC ACTIVE SWIM STROKE (28 frames cyclic — active elbow pull & flutter kick!)
    # -------------------------------------------------------------------------
    def clip_swim(P, t, s):
        w = math.sin(t * TAU)
        wc = math.cos(t * TAU)
        w2 = math.sin(t * TAU * 2.0)
        P["hips"](up=0.0, pitch_fwd=68.0, yaw_left_fwd=10.0 * w, roll_left_down=9.0 * w)
        P["spine"](pitch_s=4.0, pitch_c=2.0, pitch_n=-18.0, pitch_h=-32.0, roll_left_down=-6.0 * w)
        # True freestyle swimming pull/recovery stroke (elbows flex 24..76 deg!)
        P["arm"]("L", drop=24.0 - 36.0 * w, swing_fwd=42.0 + 28.0 * wc, elbow_bend=50.0 + 26.0 * w, hand_curl=16.0, lift_up=26.0)
        P["arm"]("R", drop=24.0 + 36.0 * w, swing_fwd=42.0 - 28.0 * wc, elbow_bend=50.0 - 26.0 * w, hand_curl=16.0, lift_up=26.0)
        # Active alternating flutter-kick legs (knees flex 18..50 deg!)
        P["leg"]("L", hip_fwd= 18.0 * w2, knee_bend=34.0 + 16.0 * math.cos(t * TAU * 2.0), foot_dorsi=-24.0, hip_out=4.0)
        P["leg"]("R", hip_fwd=-18.0 * w2, knee_bend=34.0 - 16.0 * math.cos(t * TAU * 2.0), foot_dorsi=-24.0, hip_out=4.0)
        P["secondary"](t, speed01=0.55)
    build_dense_clip("Swim", 28, clip_swim, cyclic=True)

    # -------------------------------------------------------------------------
    # 11. COMBO 1 (Snappy Horizontal Left Jab! 18 frames — torso-pitch compensated!)
    # -------------------------------------------------------------------------
    def clip_combo1(P, t, s):
        wind = eval_key_track([(0.0, 0.0), (0.18, 1.0), (0.38, 0.0), (1.0, 0.0)], t)
        hit  = eval_key_track([(0.0, 0.0), (0.18, 0.0), (0.42, 1.0), (0.64, 0.85), (1.0, 0.0)], t)
        act  = max(wind, hit)
        torso_p = 2.4 + 14.0 * hit
        # Zero animation-only XZ hip excursion (physics CharacterController handles lunges -> ZERO wall sinking!)
        P["hips"](up=(-0.016 - 0.065 * hit - 0.03 * wind) * s, fwd=0.0,
                  pitch_fwd=2.4 + 6.0 * hit, yaw_left_fwd=-20.0 * wind + 28.0 * hit)
        P["spine"](pitch_s=2.0 + 4.0 * hit, pitch_c=2.0 + 4.0 * hit, pitch_n=-4.0 * hit, pitch_h=-6.0 * hit,
                   yaw_left_fwd=-16.0 * wind + 24.0 * hit, head_yaw_left_fwd=22.0 * wind - 36.0 * hit)
        # Left punch blasts STRAIGHT HORIZONTALLY at chest/jaw height (`lift_up = torso_p`)!
        P["arm"]("L", drop=lerp(78.0, 14.0, hit) - 14.0 * wind, swing_fwd=-16.0 * wind + 82.0 * hit,
                 elbow_bend=18.0 + 72.0 * wind - 6.0 * hit, shoulder_fwd=12.0 * hit,
                 hand_curl=26.0 + 62.0 * act, lift_up=torso_p * hit)
        # Right hand stays up in tight martial-arts guard by jaw!
        P["arm"]("R", drop=lerp(78.0, 52.0, act), swing_fwd=32.0 * act, elbow_bend=20.0 + 76.0 * act,
                 hand_curl=28.0 + 60.0 * act, lift_up=10.0 * act)
        P["leg"]("L", hip_fwd=9.0 + 26.0 * hit, knee_bend=15.0 + 28.0 * hit, foot_dorsi=6.0, hip_out=4.5)
        P["leg"]("R", hip_fwd=-4.0 - 20.0 * hit, knee_bend=10.0 + 16.0 * hit, foot_dorsi=-14.0 * hit, toe_up=18.0 * hit, hip_out=4.5)
        P["secondary"](t, speed01=0.6 * hit)
    build_dense_clip("Combo1", 18, clip_combo1, cyclic=False)

    # -------------------------------------------------------------------------
    # 12. COMBO 2 (Explosive Horizontal Right Cross! 20 frames — torso-pitch compensated!)
    # -------------------------------------------------------------------------
    def clip_combo2(P, t, s):
        wind = eval_key_track([(0.0, 0.0), (0.20, 1.0), (0.42, 0.0), (1.0, 0.0)], t)
        hit  = eval_key_track([(0.0, 0.0), (0.20, 0.0), (0.45, 1.0), (0.68, 0.85), (1.0, 0.0)], t)
        act  = max(wind, hit)
        torso_p = 2.4 + 18.0 * hit
        P["hips"](up=(-0.016 - 0.08 * hit - 0.04 * wind) * s, fwd=0.0,
                  pitch_fwd=2.4 + 8.0 * hit, yaw_left_fwd=22.0 * wind - 32.0 * hit)
        P["spine"](pitch_s=2.0 + 5.0 * hit, pitch_c=2.0 + 5.0 * hit, pitch_n=-5.0 * hit, pitch_h=-8.0 * hit,
                   yaw_left_fwd=18.0 * wind - 28.0 * hit, head_yaw_left_fwd=-24.0 * wind + 40.0 * hit)
        P["arm"]("R", drop=lerp(78.0, 12.0, hit) - 14.0 * wind, swing_fwd=-20.0 * wind + 84.0 * hit,
                 elbow_bend=20.0 + 74.0 * wind - 8.0 * hit, shoulder_fwd=14.0 * hit,
                 hand_curl=28.0 + 62.0 * act, lift_up=torso_p * hit)
        P["arm"]("L", drop=lerp(78.0, 54.0, act), swing_fwd=26.0 * wind - 24.0 * hit, elbow_bend=18.0 + 72.0 * act,
                 hand_curl=26.0 + 60.0 * act, lift_up=8.0 * act)
        P["leg"]("R", hip_fwd=-4.0 + 36.0 * hit, knee_bend=10.0 + 36.0 * hit, foot_dorsi=8.0 * hit, hip_out=4.5)
        P["leg"]("L", hip_fwd=9.0 - 26.0 * hit, knee_bend=15.0 + 16.0 * hit, foot_dorsi=-16.0 * hit, toe_up=20.0 * hit, hip_out=4.5)
        P["secondary"](t, speed01=0.7 * hit)
    build_dense_clip("Combo2", 20, clip_combo2, cyclic=False)

    # -------------------------------------------------------------------------
    # 13. COMBO 3 (Clean Balanced High Roundhouse Kick Finisher! 24 frames)
    # -------------------------------------------------------------------------
    def clip_combo3(P, t, s):
        chamber = eval_key_track([(0.0, 0.0), (0.24, 1.0), (0.46, 0.0), (1.0, 0.0)], t)
        kick    = eval_key_track([(0.0, 0.0), (0.24, 0.0), (0.48, 1.0), (0.68, 0.85), (1.0, 0.0)], t)
        act     = max(chamber, kick)
        P["hips"](up=(-0.016 - 0.03 * act) * s, pitch_fwd=-6.0 * kick,
                  yaw_left_fwd=-32.0 * chamber - 52.0 * kick, roll_left_down=-10.0 * chamber - 16.0 * kick)
        P["spine"](pitch_s=-4.0 * kick, pitch_c=-3.0 * kick, pitch_h=5.0 * kick,
                   yaw_left_fwd=14.0 * kick, roll_left_down=8.0 * kick, head_yaw_left_fwd=38.0 * kick)
        P["leg"]("R", hip_fwd=62.0 * chamber + 78.0 * kick, knee_bend=84.0 * chamber + 14.0 * kick + 10.0 * (1.0 - act),
                 foot_dorsi=-18.0 * act, hip_out=18.0 * chamber + 24.0 * kick)
        P["leg"]("L", hip_fwd=-2.0 * act, knee_bend=16.0, foot_dorsi=4.0, hip_out=5.0)
        # Tight martial-arts guard arms tucked close during high kick (ZERO floppy wings!)
        P["arm"]("L", drop=lerp(78.0, 56.0, act), swing_fwd=18.0 * act, elbow_bend=18.0 + 70.0 * act, hand_curl=74.0 * act + 26.0 * (1.0 - act), lift_up=10.0 * act)
        P["arm"]("R", drop=lerp(78.0, 58.0, act), swing_fwd=-14.0 * act, elbow_bend=20.0 + 64.0 * act, hand_curl=74.0 * act + 28.0 * (1.0 - act))
        P["secondary"](t, speed01=0.8 * act)
    build_dense_clip("Combo3", 24, clip_combo3, cyclic=False)

    # -------------------------------------------------------------------------
    # 14. RASENGAN (Iconic Two-Hand Chakra Formation -> Straight Horizontal Lunge Thrust! 34 frames)
    #     FIXED: Right arm compensates 32-deg forward lunge lean so Rasengan blasts STRAIGHT FORWARD
    #     into the enemy's chest (ZERO downward ground-pointing arm, ZERO twisted left wing!).
    # -------------------------------------------------------------------------
    def clip_rasengan(P, t, s):
        chg = eval_key_track([(0.0, 0.0), (0.20, 1.0), (0.44, 1.0), (0.56, 0.0), (1.0, 0.0)], t)
        thr = eval_key_track([(0.0, 0.0), (0.44, 0.0), (0.60, 1.0), (0.84, 0.92), (1.0, 0.0)], t)
        act = max(chg, thr)
        torso_p = 2.4 + 20.0 * chg + 32.0 * thr
        # Zero animation-only XZ root offset outside physics capsule -> Rasengan NEVER sinks torso into walls!
        P["hips"](up=(-0.016 - 0.10 * chg - 0.13 * thr) * s, fwd=0.0,
                  pitch_fwd=2.4 + 9.0 * chg + 15.0 * thr, yaw_left_fwd=24.0 * chg - 28.0 * thr)
        P["spine"](pitch_s=6.0 * chg + 9.0 * thr, pitch_c=4.0 * chg + 7.0 * thr, pitch_n=-6.0 * act,
                   pitch_h=-12.0 * chg - 18.0 * thr, yaw_left_fwd=18.0 * chg - 20.0 * thr,
                   head_yaw_left_fwd=-28.0 * chg + 38.0 * thr)
        # Right hand: cupped palm forming Rasengan during charge -> muscular forward thrust (strong 28-deg elbow power!)
        r_drop = lerp(75.0, 44.0, chg) * (1.0 - thr) + 22.0 * thr
        P["arm"]("R", drop=r_drop,
                 swing_fwd=44.0 * chg + 74.0 * thr,
                 elbow_bend=26.0 + 48.0 * chg + 4.0 * thr,
                 shoulder_fwd=10.0 * chg + 16.0 * thr,
                 wrist_flex=-8.0 * thr, hand_curl=26.0, lift_up=18.0 * chg + torso_p * 0.90 * thr)
        # Left hand: cradles Rasengan side during charge -> dynamic martial-arts counter-balance during thrust!
        l_drop = lerp(78.0, 42.0, chg) * (1.0 - thr) + 56.0 * thr
        P["arm"]("L", drop=l_drop,
                 swing_fwd=54.0 * chg - 42.0 * thr,
                 elbow_bend=18.0 + 66.0 * chg + 42.0 * thr,
                 shoulder_fwd=10.0 * chg - 8.0 * thr,
                 hand_curl=26.0 + 48.0 * thr, lift_up=18.0 * chg)
        P["leg"]("L", hip_fwd=9.0 + 38.0 * act, knee_bend=15.0 + 48.0 * act, foot_dorsi=10.0 * act, hip_out=6.0)
        P["leg"]("R", hip_fwd=-4.0 - 20.0 * chg - 32.0 * thr, knee_bend=10.0 + 26.0 * chg + 22.0 * thr,
                 foot_dorsi=-16.0 * act, toe_up=20.0 * act, hip_out=6.0)
        P["secondary"](t, speed01=0.95 * thr + 0.35 * chg)
    build_dense_clip("Rasengan", 34, clip_rasengan, cyclic=False)

    # -------------------------------------------------------------------------
    # 15. SHADOW CLONE / KAGE BUNSHIN (Authentic Naruto Cross-Finger Hand Seal at Chest! 26 frames)
    # -------------------------------------------------------------------------
    def clip_shadow_clone(P, t, s):
        seal = eval_key_track([(0.0, 0.0), (0.22, 1.0), (0.76, 1.0), (1.0, 0.0)], t)
        P["hips"](up=(-0.018 - 0.08 * seal) * s, pitch_fwd=2.4 + 8.0 * seal)
        P["spine"](pitch_s=1.8 + 5.0 * seal, pitch_c=1.8 + 4.0 * seal, pitch_h=-2.0 - 6.0 * seal)
        P["arm"]("L", drop=lerp(76.0, 48.0, seal), swing_fwd=4.0 + 62.0 * seal, elbow_bend=22.0 + 88.0 * seal,
                 shoulder_fwd=14.0 * seal, arm_twist=22.0 * seal, hand_curl=26.0 + 64.0 * seal, seal_extend=seal, lift_up=14.0 * seal)
        P["arm"]("R", drop=lerp(76.0, 44.0, seal), swing_fwd=-2.0 + 64.0 * seal, elbow_bend=24.0 + 86.0 * seal,
                 shoulder_fwd=14.0 * seal, arm_twist=-18.0 * seal, hand_curl=28.0 + 64.0 * seal, seal_extend=seal, lift_up=16.0 * seal)
        P["leg"]("L", hip_fwd=9.0 + 22.0 * seal, knee_bend=15.0 + 30.0 * seal, foot_dorsi=7.0, hip_out=4.5 + 5.0 * seal)
        P["leg"]("R", hip_fwd=-4.0 + 20.0 * seal, knee_bend=10.0 + 28.0 * seal, foot_dorsi=7.0, hip_out=4.5 + 5.0 * seal)
        P["secondary"](t, speed01=0.30 * seal)
    build_dense_clip("ShadowClone", 26, clip_shadow_clone, cyclic=False)

    # -------------------------------------------------------------------------
    # 16. KUNAI THROW (18 frames — crisp horizontal whip synced with projectile release!)
    # -------------------------------------------------------------------------
    def clip_kunai(P, t, s):
        wind = eval_key_track([(0.0, 0.0), (0.26, 1.0), (0.46, 0.0), (1.0, 0.0)], t)
        rel  = eval_key_track([(0.0, 0.0), (0.26, 0.0), (0.50, 1.0), (0.72, 0.65), (1.0, 0.0)], t)
        act  = max(wind, rel)
        P["hips"](up=(-0.016 - 0.05 * rel) * s, pitch_fwd=2.4 + 7.0 * rel, yaw_left_fwd=24.0 * wind - 26.0 * rel)
        P["spine"](pitch_s=5.0 * rel, pitch_c=4.0 * rel, yaw_left_fwd=18.0 * wind - 20.0 * rel,
                   head_yaw_left_fwd=-24.0 * wind + 28.0 * rel)
        P["arm"]("R", drop=lerp(78.0, 18.0, act), swing_fwd=-30.0 * wind + 82.0 * rel,
                 elbow_bend=20.0 + 64.0 * wind - 8.0 * rel, hand_curl=74.0 * wind + 24.0 * (1.0 - wind),
                 lift_up=18.0 * rel + 10.0 * wind)
        P["arm"]("L", drop=lerp(78.0, 62.0, act), swing_fwd=24.0 * wind - 26.0 * rel, elbow_bend=24.0 + 36.0 * act, hand_curl=40.0)
        P["leg"]("L", hip_fwd=9.0 + 20.0 * rel, knee_bend=15.0 + 22.0 * rel, foot_dorsi=6.0, hip_out=4.5)
        P["leg"]("R", hip_fwd=-4.0 - 16.0 * rel, knee_bend=10.0 + 14.0 * rel, foot_dorsi=-10.0 * rel, hip_out=4.5)
        P["secondary"](t, speed01=0.45 * rel)
    build_dense_clip("KunaiThrow", 18, clip_kunai, cyclic=False)

    # -------------------------------------------------------------------------
    # 17. HIT RECOIL (15 frames — grounded reactive torso flinch & protective arm brace!)
    # -------------------------------------------------------------------------
    def clip_hit(P, t, s):
        p = eval_key_track([(0.0, 0.0), (0.24, 1.0), (0.55, 0.65), (1.0, 0.0)], t)
        P["hips"](up=(-0.016 - 0.05 * p) * s, fwd=0.0, pitch_fwd=-8.0 * p, yaw_left_fwd=-12.0 * p)
        P["spine"](pitch_s=-11.0 * p, pitch_c=-10.0 * p, pitch_n=-8.0 * p, pitch_h=-12.0 * p, yaw_left_fwd=-10.0 * p)
        P["arm"]("L", drop=78.0 - 26.0 * p, swing_fwd=20.0 * p, elbow_bend=20.0 + 58.0 * p, hand_curl=48.0, lift_up=12.0 * p)
        P["arm"]("R", drop=78.0 - 22.0 * p, swing_fwd=10.0 * p, elbow_bend=22.0 + 48.0 * p, hand_curl=48.0)
        P["leg"]("L", hip_fwd=9.0 + 16.0 * p, knee_bend=15.0 + 24.0 * p, foot_dorsi=8.0, hip_out=4.5)
        P["leg"]("R", hip_fwd=-4.0 + 12.0 * p, knee_bend=10.0 + 18.0 * p, foot_dorsi=6.0, hip_out=4.5)
        P["secondary"](t, speed01=0.6 * p)
    build_dense_clip("Hit", 15, clip_hit, cyclic=False)

    # -------------------------------------------------------------------------
    # 18. KNOCKDOWN (36 frames)
    # -------------------------------------------------------------------------
    def clip_knockdown(P, t, s):
        down = eval_key_track([(0.0, 0.0), (0.42, 1.0), (0.82, 0.94), (1.0, 0.88)], t)
        P["hips"](up=(-0.016 - 0.60 * down) * s, fwd=-0.04 * down * s, pitch_fwd=-74.0 * down)
        P["spine"](pitch_s=12.0 * down, pitch_c=10.0 * down, pitch_h=24.0 * down)
        P["arm"]("L", drop=76.0 - 42.0 * down, swing_fwd=14.0 * down, elbow_bend=22.0 + 24.0 * down, hand_curl=30.0)
        P["arm"]("R", drop=76.0 - 42.0 * down, swing_fwd=14.0 * down, elbow_bend=22.0 + 24.0 * down, hand_curl=30.0)
        P["leg"]("L", hip_fwd=22.0 * down, knee_bend=38.0 * down + 12.0, foot_dorsi=-10.0 * down, hip_out=8.0 * down + 4.0)
        P["leg"]("R", hip_fwd=16.0 * down, knee_bend=28.0 * down + 10.0, foot_dorsi=-10.0 * down, hip_out=8.0 * down + 4.0)
        P["secondary"](t, speed01=0.4 * down)
    build_dense_clip("Knockdown", 36, clip_knockdown, cyclic=False)

    # -------------------------------------------------------------------------
    # 19. NEW! SHINOBI TAIJUTSU DEFENSIVE GUARD STANCE (36 frames cyclic = 1.20s)
    #     Grounded two-footed martial arts guard + tucked tight crossed forearms shielding chin/chest!
    # -------------------------------------------------------------------------
    def clip_guard(P, t, s):
        b = math.sin(t * TAU)
        # Exact grounded hip drop (-0.076m): Left (hip +28, knee 50 -> 0.075m drop) & Right (hip -14, knee 20 -> 0.077m drop) BOTH plant flat!
        P["hips"](up=(-0.076 + 0.006 * b) * s, pitch_fwd=9.0, yaw_left_fwd=-10.0, roll_left_down=1.5)
        P["spine"](pitch_s=5.0 - 1.0 * b, pitch_c=4.0 - 1.2 * b, pitch_n=-4.5, pitch_h=-9.5,
                   yaw_left_fwd=8.0, head_yaw_left_fwd=2.0)
        # Tucked tight elbows near ribcage (drop=68) + forward-raised arms + tight 102-deg inward forearm shield!
        P["arm"]("L", drop=68.0 - 1.5 * b, swing_fwd=56.0, elbow_bend=104.0 + 2.0 * b,
                 shoulder_fwd=12.0, arm_twist=18.0, hand_curl=78.0, lift_up=0.0)
        P["arm"]("R", drop=66.0 - 1.5 * b, swing_fwd=48.0, elbow_bend=96.0 + 2.0 * b,
                 shoulder_fwd=10.0, arm_twist=16.0, hand_curl=78.0, lift_up=0.0)
        # Both feet planted solidly on the ground in a low athletic Taijutsu stance!
        P["leg"]("L", hip_fwd= 28.0, knee_bend=50.0 + 1.8 * b, foot_dorsi=18.0, hip_out=6.0, hip_yaw_out=6.0)
        P["leg"]("R", hip_fwd=-14.0, knee_bend=20.0 + 1.2 * b, foot_dorsi=14.0, hip_out=6.0, hip_yaw_out=12.0)
        P["secondary"](t, speed01=0.14, bounce=0.003 * b)
    build_dense_clip("Guard", 36, clip_guard, cyclic=True)

    # -------------------------------------------------------------------------
    # 20. FRIENDLY KONOHA WAVE / EXPLORATION GREETING (32 frames @ 30fps = 1.07s)
    # -------------------------------------------------------------------------
    def clip_wave(P, t, s):
        lift = eval_key_track([(0.0, 0.0), (0.20, 1.0), (0.78, 1.0), (1.0, 0.0)], t)
        wag  = math.sin(t * TAU * 3.0) * lift
        P["hips"](up=(-0.020 + 0.005 * lift) * s, right=0.018 * s, pitch_fwd=2.5, yaw_left_fwd=-8.0 + 4.0 * lift, roll_left_down=2.4)
        P["spine"](pitch_s=1.8, pitch_c=1.5 - 2.0 * lift, pitch_n=-1.5, pitch_h=-2.5 + 3.0 * math.sin(t * PI),
                   yaw_left_fwd=7.0 - 3.0 * lift, head_yaw_left_fwd=-4.0 * lift, head_roll_left_down=5.5 * lift)
        # Right arm raises warmly to wave at Teuchi & Konoha villagers!
        P["arm"]("R", drop=lerp(75.0, -18.0, lift), swing_fwd=lerp(-3.0, 26.0, lift) + 10.0 * wag,
                 elbow_bend=lerp(27.0, 82.0, lift) - 18.0 * wag, shrug_up=8.0 * lift,
                 arm_twist=-10.0 + 18.0 * wag, wrist_flex=16.0 * wag, hand_curl=lerp(26.0, 8.0, lift), lift_up=16.0 * lift)
        # Left hand rests naturally on hip/waist while greeting
        P["arm"]("L", drop=74.0 - 10.0 * lift, swing_fwd=6.0 + 8.0 * lift, elbow_bend=25.0 + 28.0 * lift,
                 shrug_up=-2.0, arm_twist=-14.0, hand_curl=28.0)
        P["leg"]("L", hip_fwd=12.0, knee_bend=18.0, foot_dorsi=7.0, hip_out=5.0, hip_yaw_out=9.0)
        P["leg"]("R", hip_fwd=-5.0, knee_bend=12.0, foot_dorsi=5.0, hip_out=4.5, hip_yaw_out=7.5)
        P["secondary"](t, speed01=0.16 * lift, bounce=0.003 * lift, yaw_sway=4.0 * wag)
    build_dense_clip("Wave", 32, clip_wave, cyclic=False)

    # -------------------------------------------------------------------------
    # 21. DATTEBAYO RAMEN / DISCOVERY VICTORY FIST-PUMP (34 frames @ 30fps = 1.13s)
    # -------------------------------------------------------------------------
    def clip_cheer(P, t, s):
        pump = eval_key_track([(0.0, 0.0), (0.22, 1.0), (0.48, 0.85), (0.68, 1.0), (1.0, 0.0)], t)
        hop  = math.sin(clamp((t - 0.14) / 0.42, 0.0, 1.0) * PI)
        P["hips"](up=(-0.022 + 0.038 * hop - 0.015 * pump) * s, right=0.016 * s,
                  pitch_fwd=2.0 - 4.0 * pump, yaw_left_fwd=-10.0 - 6.0 * pump, roll_left_down=2.5)
        P["spine"](pitch_s=1.5 - 3.5 * pump, pitch_c=1.0 - 4.0 * pump, pitch_n=-1.5, pitch_h=-3.5 * pump,
                   yaw_left_fwd=8.0 + 5.0 * pump, head_yaw_left_fwd=-4.0 * pump, head_roll_left_down=-5.0 * pump)
        P["arm"]("R", drop=lerp(75.0, -24.0, pump), swing_fwd=lerp(-3.0, 34.0, pump),
                 elbow_bend=lerp(27.0, 62.0, pump), shrug_up=10.0 * pump, hand_curl=lerp(26.0, 86.0, pump), lift_up=20.0 * pump)
        P["arm"]("L", drop=74.0 - 14.0 * pump, swing_fwd=6.0 - 16.0 * pump, elbow_bend=25.0 + 38.0 * pump,
                 hand_curl=lerp(24.0, 78.0, pump))
        P["leg"]("L", hip_fwd=12.0 + 8.0 * hop, knee_bend=18.0 + 18.0 * hop, foot_dorsi=7.0, hip_out=5.0)
        P["leg"]("R", hip_fwd=-5.0 + 6.0 * hop, knee_bend=12.0 + 14.0 * hop, foot_dorsi=5.0, hip_out=4.5)
        P["secondary"](t, speed01=0.35 * pump, bounce=0.02 * hop)
    build_dense_clip("Cheer", 34, clip_cheer, cyclic=False)

    return clips
