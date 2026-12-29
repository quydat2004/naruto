"""Bake the supplied V2 skeleton to a motion-only FBX. Leave the source model intact."""
import math
from pathlib import Path
import sys
import bpy

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from shinobi_locomotion_lib import _make_pose_helper, _keyframe_all_bones, _reset_pose, eval_key_track

HERO = HERE.parents[1] / 'Assets/Game/VerticalSlice/NarutoV2'
SOURCE = HERO / 'Authoring~' / 'Naruto_Hero_V2.blend'


def wave(f, rise, peak, end):
    return eval_key_track([(rise, 0), (peak, 1), (end, 0)], f)


def strike(p, f, side, hit, end, throw=False):
    # Load the rear shoulder first. Hips lead the fist and settle before the wrist.
    sign = 1 if side == 'L' else -1
    other = 'R' if side == 'L' else 'L'
    guard = eval_key_track([(0,.52), (3,1), (hit+4,1), (end,.20 if throw else .73)], f)
    wind = wave(f, 0, hit*.42, hit-.6)
    hips = wave(f, hit*.27, hit-1.6, end-2)
    reach = eval_key_track([(0,0), (hit*.39,0), (hit,1), (hit+1,.98), (end-2,0)], f)
    recoil = wave(f, hit+1, end-4, end)
    twist = sign * (13*hips - 15*wind)
    chest = sign * ((15 if side == 'R' else 10)*reach - 12*wind)
    p['hips'](up=-.018-.036*guard-.018*hips, pitch_fwd=3+4*hips, yaw_left_fwd=twist)
    p['spine'](3+3*reach, 2+3*reach, pitch_n=-3-2*reach, pitch_h=-3-3*reach,
               yaw_left_fwd=chest, head_yaw_left_fwd=-.87*(twist+chest), roll_left_down=sign*2*wind)
    # The arm rotates in the shoulder's local space, so subtract the torso's turn.
    p['arm'](side, drop=76-14*guard-53*reach-(30 if throw else 0)*wind,
             swing_fwd=22*guard-34*wind+33*reach-8*recoil, elbow_bend=20+75*guard-84*reach,
             shoulder_fwd=5*reach-5*wind, shrug_up=4*reach, arm_twist=-12*guard,
             lift_up=9*guard+8*reach+(18 if throw else 0)*wind,
             wrist_flex=-5*wind+7*recoil, hand_curl=24+60*guard-(52*reach if throw else 0))
    p['arm'](other, drop=78-18*guard, swing_fwd=31*guard-14*reach, elbow_bend=22+81*guard,
             shoulder_fwd=5*guard, arm_twist=12*guard, lift_up=9*guard, hand_curl=23+56*guard)
    p['leg'](side, hip_fwd=10+11*guard+9*hips, knee_bend=17+18*guard+7*wind,
             foot_dorsi=7+7*guard, hip_out=5, hip_yaw_out=7)
    p['leg'](other, hip_fwd=-3-6*hips+8*wind, knee_bend=12+9*guard+11*wind,
             foot_dorsi=9-4*hips, toe_up=13*hips, hip_out=6, hip_yaw_out=10)
    p['secondary'](f/end, speed01=.58*reach, yaw_sway=-twist*.45)


def kick(p, f):
    # Lift and pull the knee back along a separate path before planting the foot.
    load = wave(f, 0, 5, 11)
    knee = eval_key_track([(0,0),(4,.12),(10,1),(16,.96),(21,.78),(30,0)],f)
    snap = eval_key_track([(0,0),(9,0),(14,1),(16,.96),(22,0)],f)
    turn = wave(f, 2, 13, 29)
    brace = eval_key_track([(0,.45),(5,1),(23,.9),(32,.08)],f)
    p['hips'](up=-.023-.05*load+.014*turn, right=-.058*turn, pitch_fwd=4+4*load-11*turn,
              yaw_left_fwd=12*load-28*turn, roll_left_down=-9*turn)
    p['spine'](2-6*snap,2-5*turn,pitch_h=-3+6*snap, yaw_left_fwd=11*turn,
               roll_left_down=13*turn, head_yaw_left_fwd=16*turn-10*load)
    p['leg']('R', hip_fwd=3+65*knee+13*snap, knee_bend=14+86*knee-88*snap,
             foot_dorsi=4-22*knee, hip_out=5+18*turn, hip_yaw_out=6*turn)
    p['leg']('L', hip_fwd=9+19*load-7*turn, knee_bend=16+29*load-7*turn,
             foot_dorsi=6+8*load, hip_out=4-3*turn, hip_yaw_out=6+14*turn)
    p['arm']('L',drop=76-18*brace, swing_fwd=35*brace, elbow_bend=20+76*brace, lift_up=10*brace, hand_curl=25+53*brace)
    p['arm']('R',drop=76-28*brace, swing_fwd=16*brace-47*snap, elbow_bend=20+59*brace-31*snap, hand_curl=25+54*brace)
    p['secondary'](f/32,speed01=.82*turn,yaw_sway=13*snap)


def evade(p, f, forward):
    drive = eval_key_track([(0,.12),(4,1),(8,.89),(15,0)],f)
    coil = wave(f,0,3,8)
    brake = wave(f,7,12,15)
    bank = 0 if forward else 11*drive
    p['hips'](up=-.02-.112*drive-.026*brake, pitch_fwd=3+17*drive,
              yaw_left_fwd=-12*drive, roll_left_down=-bank)
    p['spine'](2+11*drive, 2+6*drive, pitch_n=-2-10*drive, pitch_h=-2-14*drive,
               yaw_left_fwd=9*drive,roll_left_down=.44*bank)
    p['arm']('L',drop=74-15*drive,swing_fwd=(-34 if forward else 29)*drive+19*brake,
             elbow_bend=26+(24 if forward else 63)*drive, hand_curl=30+42*drive, lift_up=8*drive)
    p['arm']('R',drop=74-11*drive,swing_fwd=-50*drive,elbow_bend=26+20*coil+24*brake,hand_curl=30+42*drive)
    p['leg']('L',hip_fwd=9+31*drive+15*brake,knee_bend=16+47*drive+13*coil,
             foot_dorsi=6+11*drive, hip_out=5+bank*.35)
    p['leg']('R',hip_fwd=-4-24*drive+16*coil,knee_bend=16+32*drive+9*brake,
             foot_dorsi=3-19*drive,toe_up=20*drive, hip_out=5+bank*.38)
    p['secondary'](f/15,speed01=drive,bounce=-.035*drive)


def leap(p, f, falling):
    if falling:
        # Gentle counterbalance. Lower the toes for contact without a frozen midair crouch.
        sway = math.sin(f*math.tau/48)
        tuck, trail, spread = .44+.045*sway, .27-.04*sway, .86+.08*sway
    else:
        tuck = eval_key_track([(0,.18),(9,.99),(17,1),(30,.51)],f)
        trail = eval_key_track([(0,0),(6,.09),(16,.81),(30,.33)],f)
        spread = eval_key_track([(0,.09),(13,.28),(25,.9),(30,.89)],f)
    p['hips'](up=.015, pitch_fwd=6+5*tuck,yaw_left_fwd=-8*tuck)
    p['spine'](4+2*tuck,3,pitch_n=-5,pitch_h=-6,yaw_left_fwd=7*tuck)
    p['leg']('L',hip_fwd=15+46*tuck,knee_bend=22+65*tuck,foot_dorsi=-7,hip_out=6)
    p['leg']('R',hip_fwd=-12+39*trail,knee_bend=16+56*trail,foot_dorsi=-18+6*trail,hip_out=5)
    p['arm']('L',drop=64-27*spread,swing_fwd=-32+24*spread,elbow_bend=38+19*tuck,hand_curl=45)
    p['arm']('R',drop=63-23*spread,swing_fwd=43-22*spread,elbow_bend=44+31*tuck,hand_curl=48)
    p['secondary'](f/(48 if falling else 30),speed01=.68,bounce=.02*tuck)


def land(p, f):
    absorb = eval_key_track([(0,.12),(5,1),(9,.84),(18,.13),(24,0)],f)
    follow = wave(f,0,8,22)
    p['hips'](up=-.017-.137*absorb,pitch_fwd=3+11*absorb)
    p['spine'](2+8*follow,2+7*follow,pitch_n=-2-7*follow,pitch_h=-2-10*follow)
    for side,lead in [('L',1),('R',-1)]:
        p['leg'](side,hip_fwd=7+5*lead+43*absorb,knee_bend=14+55*absorb,
                 foot_dorsi=6+10*absorb,hip_out=5+4*absorb)
        p['arm'](side,drop=78-28*follow,swing_fwd=lead*6-27*follow,
                 elbow_bend=19+21*absorb,hand_curl=23+24*follow)
    p['secondary'](f/24,speed01=.3*follow,bounce=-.05*absorb)


def guard(p, f):
    # Staggered feet, chin tucked. Offset shoulder and hip motion by half a beat.
    t = f/72
    breath = math.sin(t*math.tau)
    transfer = math.sin(t*math.tau + .72)
    p['hips'](up=-.070+.006*breath, right=.015*transfer, pitch_fwd=7,
              yaw_left_fwd=12+1.8*transfer, roll_left_down=1.6*transfer)
    p['spine'](5-.9*breath, 3-1.1*breath, pitch_n=-4, pitch_h=-6,
               yaw_left_fwd=6-transfer, head_yaw_left_fwd=-16, roll_left_down=-2*transfer)
    p['arm']('L',drop=64, swing_fwd=40+2*breath, elbow_bend=94, shoulder_fwd=7,
             arm_twist=14, lift_up=13, hand_curl=79, shrug_up=3)
    p['arm']('R',drop=68, swing_fwd=31-1.5*breath, elbow_bend=106, shoulder_fwd=4,
             arm_twist=18, lift_up=11, hand_curl=82, shrug_up=2)
    p['leg']('L',hip_fwd=34, knee_bend=44+2*breath, foot_dorsi=16, hip_out=7, hip_yaw_out=6)
    p['leg']('R',hip_fwd=2, knee_bend=28+1.4*breath, foot_dorsi=19, hip_out=7, hip_yaw_out=13)
    p['secondary'](t,speed01=.09,bounce=.004*breath,yaw_sway=transfer)


def recoil(p, f):
    # Sternum, head and hands react in sequence. Keep the centre of mass over the rear leg.
    shock = wave(f,0,4,14)
    whip = wave(f,1,6,16)
    absorb = wave(f,3,12,25)
    reset = wave(f,12,19,26)
    yaw = 13*shock-5*reset
    p['hips'](up=-.017-.055*absorb, pitch_fwd=3-6*shock+6*absorb, yaw_left_fwd=-6*shock)
    p['spine'](2-9*shock+5*absorb,2-8*shock+4*absorb,pitch_n=-3-5*whip,
               pitch_h=-2-9*whip+5*absorb,yaw_left_fwd=yaw,
               roll_left_down=6*whip,head_yaw_left_fwd=10*whip-6*reset)
    for side, lead in [('L',1),('R',-1)]:
        p['arm'](side,drop=77-23*whip-12*absorb, swing_fwd=6-19*shock+21*absorb+lead*6*whip,
                 elbow_bend=21+30*whip+42*absorb, hand_curl=26+35*absorb, wrist_flex=-9*whip)
        p['leg'](side,hip_fwd=5+6*lead+16*absorb,knee_bend=16+21*absorb,
                 foot_dorsi=7+9*absorb,hip_out=5+2*absorb)
    p['secondary'](f/26,speed01=.42*whip,bounce=-.04*absorb,yaw_sway=-yaw)


def bake():
    bpy.ops.wm.open_mainfile(filepath=str(SOURCE), load_ui=False, use_scripts=False)
    rig, = [o for o in bpy.context.scene.objects if o.type == 'ARMATURE']
    assert all(rig.pose.bones.get(n) for n in ('Hips','LeftHand','RightFoot'))
    scene = bpy.context.scene
    scene.render.fps, scene.render.fps_base = 60, 1
    rig.animation_data_clear()
    data = rig.animation_data_create()
    clips = [
        ('Combo1',20,lambda p,f: strike(p,f,'L',9,20)),
        ('Combo2',22,lambda p,f: strike(p,f,'R',10,22)),
        ('Combo3',32,kick),
        ('KunaiThrow',25,lambda p,f: strike(p,f,'R',10,25,True)),
        ('Dash',15,lambda p,f: evade(p,f,True)),
        ('Dodge',15,lambda p,f: evade(p,f,False)),
        ('Jump',30,lambda p,f: leap(p,f,False)),
        ('Fall',48,lambda p,f: leap(p,f,True)),
        ('Land',24,land), ('Guard',72,guard), ('Hit',26,recoil)]
    for name, length, pose in clips:
        # Keep the original clips available in the source file. Only export this take set.
        take = bpy.data.actions.new('Motion_' + name)
        take.use_fake_user = True
        data.action = take
        helper = _make_pose_helper(rig,{})
        for f in range(length+1):
            _reset_pose(rig)
            pose(helper, f)
            _keyframe_all_bones(rig, f+1)
        data.action = None
        track = data.nla_tracks.new()
        track.name = name
        track.strips.new(name, 1, take).name = name
        print('Baked', name, length, 'intervals')
    _reset_pose(rig)
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=str(HERO/'ActionPass.fbx'),use_selection=True,
        object_types={'ARMATURE'},apply_scale_options='FBX_SCALE_ALL',add_leaf_bones=False,
        bake_anim=True,bake_anim_use_nla_strips=True,bake_anim_use_all_actions=False,
        bake_anim_simplify_factor=0,axis_forward='-Z',axis_up='Y')
    for track in data.nla_tracks:
        track.mute = track.name != 'Combo1'
    scene.frame_start, scene.frame_end = 1, 21
    scene.frame_set(10)
    bpy.ops.wm.save_as_mainfile(filepath=str(HERO/'Authoring~'/'ActionPass.blend'),compress=True)


if __name__ == '__main__':
    bake()
