"""blender -b --factory-startup --disable-autoexec -P Tools/HeroAuthoring/bake_hand_seals.py

Build two editable takes per source avatar and a 60 Hz upper-body pose bank.
Blender coordinates are +X left, -Y forward, +Z up. Distances in metres.
"""
from pathlib import Path
from math import radians, sin, cos, sqrt
import struct
import sys
import bpy
from mathutils import Matrix, Quaternion, Vector

GAME = Path(__file__).resolve().parents[2] / 'Assets/Game'
V2 = GAME / 'VerticalSlice/NarutoV2/Authoring~/Naruto_Hero_V2.blend'
HEROES = ('Naruto', 'Sasuke', 'Sakura', 'Kakashi', 'NarutoV2')
SIDES = ('Left', 'Right')
DIGITS = ('Thumb', 'Index', 'Middle', 'Ring', 'Little')
JOINTS = ('Proximal', 'Intermediate', 'Distal')
FINGERS = [d + j for d in DIGITS for j in JOINTS]
ARM = ['UpperArm', 'LowerArm', 'Hand']
FPS = 60

# Frames, target, strength. Leave the original thrust, slam and footwork intact.
TAKES = {
    'Naruto': (
        [(0,'ready',0), (6,'pair',1), (9,'pair',1), (13,'cup',1), (17,'spiral',1), (22,'spiral',0)],
        [(0,'ready',0), (5,'split',.92), (8,'cross',1), (15,'cross',1), (19,'split',.65), (23,'ready',0)]),
    'Sasuke': (
        [(0,'ready',0), (5,'cross',1), (8,'cross',1), (10,'split',1), (13,'pair',1), (16,'pair',1), (21,'left',0)],
        [(0,'ready',0), (5,'split',1), (8,'spire',1), (15,'spire',1), (19,'fan',.75), (24,'fan',0)]),
    'Sakura': (
        [(0,'gather',0), (4,'brace',1), (5,'brace',1), (9,'swing',0)],
        [(0,'ready',0), (6,'prayer',1), (10,'prayer',1), (14,'lotus',1), (18,'fan',.8), (23,'fan',0)]),
    'Kakashi': (
        [(0,'ready',0), (5,'pair',1), (8,'pair',1), (10,'split',1), (13,'cross',1), (16,'cross',1), (21,'right',0)],
        [(0,'ready',0), (5,'pair',1), (8,'pair',1), (13,'eye',1), (16,'eye',1), (22,'eye',0)])
}


def frame(direction, back):
    y = Vector(direction).normalized()
    x = y.cross(Vector(back)).normalized()
    return Matrix((x, y, x.cross(y))).transposed().to_quaternion()


def target(name, s, reach):
    # Local hand Y follows the fingers, Z is the back of the hand.
    open_hand = (.10,.08,.10,.14)
    pair = (0,0,.90,.97)
    fist = (.86,.95,1,1)
    def pose(x, y, z, aim, back, curls):
        return Vector((x,y,z)), frame(aim, back), Vector(curls)
    if name in ('cross','split'):
        gap = .049 if name == 'split' else 0
        return pose(s*(reach*.707+gap-.012), -.295-s*(.010+gap*.27), .009-reach*.707-gap,
                    (-s,0,1), (0,-1,0), pair)
    if name in ('pair','prayer','lotus'):
        spread = name == 'lotus'
        angle = radians(-28 if spread else 27 if name == 'pair' else 12)
        x = .023 if spread else .009+(reach+.041)*sin(angle)
        return pose(s*x,-.288,-.028 if spread else -.075, (-s*sin(angle),0,cos(angle)),
                    (s,0,0), (0,0,.34,.45) if name == 'pair' else open_hand if spread else (0,0,0,0))
    if name == 'spire':
        if s == 1:
            return pose(.026,-.267,-.048,(-.12,0,1),(0,-1,0),(0,.94,.97,1))
        return pose(-.087,-.328,-.048,(1,0,.24),(0,-1,0),pair)
    if name == 'eye' and s == 1:
        return pose(.063,-.206,.024,(-.15,0,1),(0,-1,0),pair)
    if name in ('gather','brace','swing'):
        gap = {'gather':.118, 'brace':0, 'swing':.121}[name]
        if s == 1:
            return pose(.051+gap,-.29,-.085-gap,(-.15,0,1),(1,0,0),(.20,.24,.34,.4))
        return pose(-.063-gap,-.284,-.025+(-gap if name=='gather' else gap),(1,0,0),(0,-1,0),fist)
    if name in ('cup','spiral'):
        travel = .092 if name == 'spiral' else 0
        return pose(s*.11-travel,-.30-travel*.38,-.117+s*(.035+travel*.5),
                    (-s*.68,-1,-s*.2),(s,0,s*.85),(.25,.32,.4,.51))
    if name in ('right','left'):
        lead = (s == 1) == (name == 'left')
        return pose(s*(.267 if lead else .066),-.213,-.304 if lead else -.176,
                    (-s,-1,-.41),(s,0,1),(.21,.26,.30,.34))
    if name == 'fan':
        return pose(s*.235,-.352,.022,(s*.7,-.5,1),(s,.7,0),open_hand)
    return pose(s*.211,-.223,-.213,(-s,-.52,.78),(s,-1,0),(.33,.4,.47,.55))


def solve(shoulder, wrist, hand, s, upper, lower):
    ray = wrist - shoulder
    d = ray.length
    assert abs(upper-lower) < d < upper+lower, d
    y = ray.normalized()
    a = (upper*upper - lower*lower + d*d)/(2*d)
    pole = Vector((s*.36,.05,-.30))
    elbow = shoulder + y*a + (pole - y*pole.dot(y)).normalized()*sqrt(upper*upper-a*a)
    u, v = (elbow-shoulder).normalized(), (wrist-elbow).normalized()
    normal = v.cross(u)*s
    # Share pronation with the forearm, keeping the elbow in its bend plane.
    aligned = (hand @ Vector((0,1,0))).rotation_difference(v) @ hand
    return frame(u,normal), frame(v,normal).slerp(aligned,.68), hand


def fingers(s, curls):
    grip = max(curls)
    yield Quaternion((1,0,0),radians(-16-29*grip)) @ Quaternion((0,0,1),radians(-s*(36-21*grip)))
    yield Quaternion((0,0,1),radians(s*23*grip))
    yield Quaternion((1,0,0),radians(-20*grip))
    for k, curl in enumerate(curls):
        for j, bend in enumerate((67,86,54)):
            angle = -bend*curl
            if j == 0:
                yield Quaternion((0,0,1),radians(s*(k-1.5)*1.8*(1-curl))) @ Quaternion((1,0,0),radians(angle))
            else:
                yield Quaternion((1,0,0),radians(angle))


def sample(keys, f):
    for (a, p, wa), (b, q, wb) in zip(keys,keys[1:]):
        if f <= b:
            t = (f-a)/(b-a)
            t = t*t*(3-2*t)
            return p,q,t,wa+(wb-wa)*t


def key(bone, local, f):
    rest = bone.parent.bone.matrix_local.inverted() @ bone.bone.matrix_local
    rotation = rest.to_quaternion().inverted() @ local
    rotation.make_compatible(bone.rotation_quaternion)
    bone.rotation_mode = 'QUATERNION'
    bone.rotation_quaternion = rotation
    bone.keyframe_insert('rotation_quaternion',frame=f)


def pack_rotation(q):
    # FBX local X reflection. Arm rotations also need Blender Z-up to Unity Y-up.
    return struct.pack('<4h', *(round(c*32767) for c in (q.x,-q.y,-q.z,q.w)))


def bake(rig, keys, start, small):
    bones = rig.pose.bones
    centre = (bones['LeftUpperArm'].head + bones['RightUpperArm'].head)*.5
    for f in range(keys[-1][0]+1):
        p,q,t,w = sample(keys,f)
        rig['seal_weight'] = float(w)
        rig.keyframe_insert('["seal_weight"]',frame=start+f)
        for side,s in zip(SIDES,(1,-1)):
            u,v,h = [bones[side+n] for n in ARM]
            a,ar,ac = target(p,s,.105 if small else .123)
            b,br,bc = target(q,s,.105 if small else .123)
            wrist = a.lerp(b,t)
            rotations = solve(u.head-centre,wrist,ar.slerp(br,t),s,u.length,v.length)
            parent = u.parent.matrix.to_quaternion()
            for bone,r in zip((u,v,h),rotations):
                key(bone,parent.inverted() @ r,start+f)
                parent = r
            for n,r in zip(FINGERS,fingers(s,ac.lerp(bc,t))):
                key(bones[side+n],r,start+f)
    return export(rig,keys,start)


def export(rig,keys,start):
    bones = rig.pose.bones
    data = bytearray(struct.pack('<B',keys[-1][0]+1))
    for f in range(keys[-1][0]+1):
        bpy.context.scene.frame_set(start+f)
        centre = (bones['LeftUpperArm'].head + bones['RightUpperArm'].head)*.5
        data += struct.pack('<f',rig['seal_weight'])
        for side in SIDES:
            offset = bones[side+'Hand'].head-centre
            data += struct.pack('<3f',-offset.x,offset.z,-offset.y)
            for n in ARM+FINGERS:
                bone = bones[side+n]
                if n in ARM:
                    rotation = Quaternion((1,0,0),radians(-90)) @ bone.matrix.to_quaternion()
                else:
                    rotation = (bone.parent.matrix.inverted() @ bone.matrix).to_quaternion()
                data += pack_rotation(rotation)
    return data


def author(name):
    source = V2 if name == 'NarutoV2' else next((GAME/'Characters'/(name+'Hero')/'Authoring~').glob('*_Hero_*.blend'))
    edited = '--from-blend' in sys.argv
    output = source.with_name('HandSeals.blend')
    bpy.ops.wm.open_mainfile(filepath=str(output if edited else source),load_ui=False,use_scripts=False)
    scene = bpy.context.scene
    scene.render.fps, scene.render.fps_base = FPS,1
    rig, = [o for o in scene.objects if o.type == 'ARMATURE']
    takes = TAKES[name.replace('V2','')]
    if edited:
        return export(rig,takes[0],1) + export(rig,takes[1],31)
    rig.animation_data_clear()
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    action = bpy.data.actions.new(name+' • Hand Seals')
    rig.animation_data_create().action = action
    scene.timeline_markers.clear()
    data = bytearray()
    for slot,keys in zip('EQ',takes):
        start = 1 if slot=='E' else 31
        for f,target_name,_ in keys:
            scene.timeline_markers.new(slot+' / '+target_name,frame=start+f)
        data += bake(rig,keys,start,name=='NarutoV2')
    scene.frame_start,scene.frame_end = 1,start+keys[-1][0]
    scene.frame_set(43)
    rig.hide_set(True)
    for material in bpy.data.materials:
        if material.node_tree:
            for node in material.node_tree.nodes:
                if node.type == 'TEX_IMAGE' and node.image and 'BaseColor' in node.image.name:
                    material.node_tree.nodes.active = node
    for o in scene.objects:
        if o.type=='MESH' and ('LOD1' in o.name or 'LOD2' in o.name):
            o.hide_set(True)
            o.hide_render=True
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            space=area.spaces.active
            space.overlay.show_overlays=False
            space.shading.type='SOLID'
            space.shading.color_type='TEXTURE'
            space.region_3d.view_rotation=Quaternion((1,0,0),radians(90))
            space.region_3d.view_location=(0,-.14,1.31)
            space.region_3d.view_distance=1.02
            space.region_3d.view_perspective='ORTHO'
    bpy.ops.wm.save_as_mainfile(filepath=str(output),compress=True)
    return data


if __name__ == '__main__':
    bank = b'HSL1' + b''.join(author(name) for name in HEROES)
    (GAME/'Resources/HandSeals.bytes').write_bytes(bank)
