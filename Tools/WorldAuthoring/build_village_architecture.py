"""Blender batch authoring for the six-village scene. Reads the shipped shells, never edits them."""
from pathlib import Path
from collections import defaultdict, Counter
from math import sin, cos, radians, pi, floor
from mathutils import Vector as V
from mathutils.bvhtree import BVHTree
import json
import bpy

ROOT = Path(__file__).resolve().parents[2]
VS = ROOT / 'Assets/Game/VerticalSlice'
OUT = VS / 'Architecture'
SOURCE = ROOT / 'Assets/Map/Authoring~/build/VillageArchitecture.blend'
UP = V((0, 0, 1))
stats = Counter()
platforms = []
cells = {}
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
kit = bpy.data.collections.new('Street architecture')
scene.collection.children.link(kit)
mat = bpy.data.materials.new('VillagePalette')
mat.use_nodes = True
tex = mat.node_tree.nodes.new('ShaderNodeTexImage')
tex.image = bpy.data.images.load(str(OUT/'VillagePalette.png'))
mat.node_tree.links.new(tex.outputs[0],mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'])


class Batch:
    def __init__(self):
        self.v, self.f, self.uv = [], [], []

    def face(self, tile, pts, uv=None):
        start = len(self.v)
        self.v.extend(pts)
        self.f.append(tuple(range(start,start+len(pts))))
        if uv is None:
            uv = [(0,0),(1,0),(1,1),(0,1)]
        for u,v in uv:
            self.uv.extend(((tile%8+.04+.92*u)/8, 1-(tile//8+.96-.92*v)/8))

    def emit(self, name):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.v, [], self.f)
        mesh.materials.append(mat)
        mesh.uv_layers.new().data.foreach_set('uv',self.uv)
        mesh.update()
        obj = bpy.data.objects.new(name,mesh)
        kit.objects.link(obj)
        stats[name.split('_')[0]+'Triangles'] += sum(len(f)-2 for f in self.f)
        return obj


# Local axes are screen right, into the wall, up. Positive projection faces the street.
class Frame:
    def __init__(self, origin, normal, region):
        self.p, self.n, self.region = origin, normal, region
        self.r = UP.cross(normal)
        self.set_tier('Street')

    def set_tier(self, tier):
        # Dense ornaments only need small visibility cells. Broad surfaces stay visible longer.
        size = 24 if tier=='Fine' else 36
        key = f'{tier}_{self.region}_{floor(self.p.x/size)}_{floor(self.p.y/size)}'
        if key not in cells:
            cells[key] = Batch()
        self.b = cells[key]

    def pt(self,x,d,z):
        return self.p+self.r*x+self.n*d+UP*z

    def panel(self,t,x,d,z,w,h):
        a = self.pt(x-w/2,d,z-h/2)
        self.b.face(t,[a,a+self.r*w,a+self.r*w+UP*h,a+UP*h])

    def box(self,t,x,d,z,w,depth,h, slope=0):
        # Slope in height per metre towards street
        a = self.pt(x-w/2,d+depth/2,z-h/2+slope*depth/2)
        u,v,e = self.r*w,(-self.n-UP*slope)*depth,UP*h
        corners = [a,a+u,a+u+v,a+v,a+e,a+u+e,a+u+v+e,a+v+e]
        for ids in ((0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7),(3,2,1,0)):
            self.b.face(t,[corners[i] for i in ids])

    def spindle(self,x,d,z,rings,tiles,n=8):
        prev = None
        for k,(radius,h) in enumerate(rings):
            pts = [self.pt(x+radius*sin(2*pi*i/n),d+radius*cos(2*pi*i/n),z+h) for i in range(n)]
            if prev:
                for i in range(n):
                    j=(i+1)%n
                    self.b.face(tiles[k-1],[prev[i],prev[j],pts[j],pts[i]])
            prev=pts

    def canopy(self, w, h, roof, depth=1.37, bend=.18):
        # Upturned corners with independent tile, shadow and copper drip edges.
        cuts = [-.5,-.41,-.30,.30,.41,.5]
        def section(u):
            lift=bend*max(0,(abs(u)-.30)*5)**2
            return [self.pt(u*w,d,h+dz+lift) for d,dz in
                    ((depth,-.10),(depth,.04),(depth*.53,.12),(-.04,.36),(-.04,-.10))]
        for left,right in zip(cuts,cuts[1:]):
            a,b=section(left),section(right)
            for i,t in enumerate((1,roof,roof,0,0)):
                j=(i+1)%5
                v0,v1=[(0,1),(0,.48),(.48,1),(0,1),(0,1)][i]
                self.b.face(t,[a[i],b[i],b[j],a[j]],[(left+.5,v0),(right+.5,v0),(right+.5,v1),(left+.5,v1)])
            for s,edge in ((-1,a),(1,b)):
                if (s<0 and left==-.5) or (s>0 and right==.5):
                    for i,j,k in ((0,1,2),(0,2,4),(2,3,4)):
                        self.b.face(3,[edge[l] for l in ((i,j,k) if s<0 else (k,j,i))],[(0,0),(1,0),(1,1)])

    def flowers(self,x,d,z,width,accent):
        self.box(1,x,d,z,width,.34,.25)
        self.box(2,x,d,z+.12,width+.08,.39,.07)
        self.box(8,x,d,z+.19,width-.06,.28,.14)
        for j in range(7):
            px=x+width*(j-3)/7.6
            py=d+.08*sin(j*2)
            top=z+.29+.08*cos(j*4)
            for sign in (-1,1):
                p=self.pt(px,py,z+.15)
                q=self.pt(px+.16*sign,py+.13,top+.10)
                for side in (-1,1):
                    l=(q+p)*.5+self.r*.087*side+UP*.05
                    self.b.face(9+j%2,[p,l,q] if side>0 else [p,q,l],[(0,0),(1,.5),(0,1)])
            if j%2==0:
                self.box(accent,px,py+.10,top,.105,.11,.10)


def entry(frame,door,motif,roof,number,grand):
    f=frame
    hw=door['width']/2
    dh=door['height']
    big=hw>1.9
    depth=2.72 if big else 1.39
    h=dh+(.79 if big else .48)
    w=hw*2+(3.7 if big else 1.72)
    f.canopy(w,h,roof,depth,.32 if big else .16)
    for s in (-1,1):
        x=s*(hw+(.38 if big else .16))
        f.box(5 if grand else 1,x,.23,dh/2,.21,.26,dh)
        for z in (.25,dh-.15):
            f.box(3,x,.24,z,.24,.29,.075)
    f.set_tier('Fine')
    # Projecting noren panels above head clearance, independently pinned and hemmed
    if number%3!=1 or grand:
        count=5 if big or hw>1.15 else 3
        width=2*hw/count
        for k in range(count):
            length=min(h-2.24,width*1.22)+.03*cos(k*2)
            x=(k-(count-1)/2)*width
            f.panel(32+motif,x,depth-.12,h-.10-length/2,width-.025,length)
        f.box(3,0,depth-.12,h-.10,2*hw+.23,.048,.048)
    for s in (-1,1):
        x=s*(hw+(.90 if big else .44))
        f.box(1,x,.51,h-.21,.125,1.02,.125)
        f.box(2,x,.45,h-.46,.115,.63,.13,.78)
        if s<0 and number%2 and not grand:
            continue
        # Hanging silk lantern, brass cap, tassel
        d=depth-.36
        f.box(0,x,d,h-.25,.04,.04,.38)
        f.spindle(x,d,h-.74,[(.02,-.5),(.06,-.35),(.13,-.34),(.13,-.27),(.22,-.19),(.22,.18),(.13,.27),(.13,.34),(.02,.35)],
                  [5,3,0,40+motif,40+motif,40+motif,0,3],8 if grand else 6)
    stats['entries']+=1


def courtyard(f,w,ground):
    # The existing walkable slab is 4.6 m deep. Enclose its exposed edges on sloping ground.
    span=w+1.86
    f.box(14,0,2.23,-.78,span,4.61,1.44)
    def height(x,d):
        point=ground.ray_cast(f.pt(x,d,5),-UP,9)[0]
        return max(-.032,point.z-f.p.z+.038) if point else -.032

    def paving(x,d):
        return f.pt(x,d,height(x,d))

    count=round(span/2.12)
    for i in range(count):
        a=span*(i/count-.5)
        b=a+span/count
        # Follow the highest of the original road, terrain and front slab at each vertex.
        for k in range(4):
            x0=a+(b-a)*k/4
            x1=a+(b-a)*(k+1)/4
            for j in range(12):
                d=4.53*j/12
                end=4.53*(j+1)/12
                u,v=k/4,1-(j%6+1)/6
                f.b.face(59,[paving(x0,end),paving(x1,end),paving(x1,d),paving(x0,d)],
                         [(u,v),(u+.25,v),(u+.25,v+1/6),(u,v+1/6)])
            p,q=paving(x0,4.53),paving(x1,4.53)
            f.b.face(6,[p-UP*.14,q-UP*.14,q,p])
            f.b.face(14,[p-UP*.66,q-UP*.66,q-UP*.14,p-UP*.14])
    # Join opposite forecourts at the main road and follow local rises between
    # the original, widely spaced paving slabs. Stop at the existing avenue.
    length=abs(f.p.x)-4.53-3.3
    if length>0:
        rows=max(1,round(length/2.1))*6
        for j in range(rows):
            d=4.53+length*j/rows
            end=4.53+length*(j+1)/rows
            for k in range(10):
                x0=-2.13+.426*k
                x1=x0+.426
                u=(k%5)*.2
                v=1-(j%6+1)/6
                def stone(x,d):
                    pos=f.pt(x,d,6)
                    hit=ground.ray_cast(pos,-UP,12)[0]
                    if hit is None:
                        raise ValueError('Missing ground under approach')
                    return hit+UP*.045
                a,b,c,e=stone(x0,d),stone(x1,d),stone(x1,end),stone(x0,end)
                f.b.face(59,[e,c,b,a],[(u,v),(u+.2,v),(u+.2,v+1/6),(u,v+1/6)])
                if k in (0,9):
                    l,r=(e,a) if k==0 else (b,c)
                    f.b.face(6,[l,r,r-UP*.28,l-UP*.28])
                if j==0 or j==rows-1:
                    l,r=(a,b) if j==0 else (c,e)
                    f.b.face(12,[l,r,r-UP*.45,l-UP*.45])
        stats['approaches']+=1
    base=f
    for s in (-1,1):
        f=base
        x=s*(span/2-.69)
        lift=max(0,max(height(x,d) for d in (0,2.2,4.53)))
        f=Frame(f.p+UP*lift,f.n,f.region)
        f.box(13,x,2.26,.105-lift/2,1.08,4.47,.31+lift)
        f.box(6,x,2.26,.26,1.14,4.49,.13)
        f.box(8,x,2.28,.39,.89,4.10,.26)
        f.set_tier('Fine')
        for j in range(9):
            d=.52+j*.43
            f.spindle(x,d,.38,[(.43,0),(.48,.28),(.23,.51+.14*sin(j*4)),(.001,.61+.14*sin(j*4))],[8,9,10],6)
        f.box(0,x,4.16,.88,.32,.32,1.26)
        f.box(42,x,4.16,1.54,.40,.40,.57)
        for a in (-1,1):
            for b in (-1,1):
                f.box(1,x+.19*a,4.16+.19*b,1.54,.045,.045,.61)
        f.box(4,x,4.16,1.87,.61,.61,.11)
        f.spindle(x,4.16,1.90,[(.38,0),(.10,.21),(.01,.33)],[7,3],4)


def shopfront(f,door,mesh_walls,i,motif):
    # In the residential FBXs the plaster shell projects beyond the upper storey.
    # Recover the split front wall directly instead of assuming centred, equal-size lots.
    gap=door['width']/2
    for c,pts in mesh_walls:
        delta=c-f.p
        if abs(delta.dot(f.n)+.01)>.004 or abs(delta.dot(f.r))>4: continue
        if abs(min(q.z for q in pts)-f.p.z)>.004: continue
        bounds=[(q-f.p).dot(f.r) for q in pts]
        if abs(min(bounds)-gap+.04)>.01: continue
        hw=max(bounds)
        height=2*delta.z
        if not 2.7<height<3.5: continue
        wing=hw-gap
        for s in (-1,1):
            x=s*(hw+gap)/2
            f.panel(56+i%3,x,.014,height/2,wing,height)
            f.panel(48+motif,x,.048,.43,wing,.86)
            f.box(1,s*(hw-.08),.045,height/2,.17,.18,height+.04)
            f.box(2,x,.070,.87,wing,.135,.082)
            if wing>1.54:
                window(f,x+s*.08,1.75,wing-.73,1.28,16+(i%4),.083)
                if (i+s)%4==1 and wing>2:
                    f.set_tier('Fine')
                    f.flowers(x,.25,.93,wing-.78,11)
                    f.set_tier('Street')
        f.box(1,0,.06,height-.084,hw*2+.07,.23,.17)
        f.box(3,0,.11,height-.19,hw*2,.09,.051)
        stats['residentialFronts']+=1
        return
    raise ValueError('Unmatched residential doorway '+door['id'])


def balcony(f,w,z,accent):
    # Local coordinates of the Unity world root, which has a 180 degree yaw.
    for d,h,width,depth,thickness in ((.49,z,w,1.14,.19),(1.04,z+.45,w,.105,.80)):
        p=f.pt(0,d,h)
        sx,sz=(width,depth) if abs(f.n.y)>.5 else (depth,width)
        platforms.append(dict(x=round(-p.x,4),y=round(p.z,4),z=round(-p.y,4),
                              width=sx,height=thickness,depth=sz))
    f.box(1,0,.49,z,w,1.14,.19)
    f.box(2,0,1.04,z+.80,w+.12,.125,.14)
    f.box(5,0,1.04,z+.26,w,.082,.085)
    for s in (-1,1):
        f.box(2,s*(w/2-.05),.52,z+.80,.115,1.10,.135)
        f.box(1,s*(w/2-.05),.56,z-.36,.13,.86,.14,.64)
    f.set_tier('Fine')
    count=round(w/.29)
    for i in range(count+1):
        x=(w-.1)*(i/count-.5)
        end=i%5==0 or i==count
        f.box(1 if end else 2,x,1.04,z+.45,.10 if end else .052,.085,.91 if end else .64)
        if end:
            f.box(3,x,1.04,z+.94,.138,.14,.075)
    f.flowers(w*.22,1.24,z+.41,min(w*.40,1.8),accent)
    stats['balconies']+=1
    f.set_tier('Street')


def window(f,x,z,w,h,t,d=.13,trim=True):
    f.panel(t,x,d,z,w,h)
    if trim:
        f.set_tier('Fine')
        f.box(1,x,d,z-h/2,w+.19,.23,.094)
        f.box(0,x,d,z+h/2,w+.18,.19,.105)
        f.box(2,x,d+.03,z,.054,.056,h)
        f.set_tier('Street')
    stats['windows']+=1


def landmark(f,w,depth,h,motif,roof,door,i,ground=None):
    hw=w/2
    dh=door['height']
    region=f.region
    if region=='Konoha':
        courtyard(f,w,ground)
    hall=door['width']>4
    tall=h>6.8 and not hall
    wing=(hw-door['width']/2)
    mid=hw-wing/2
    glass={'Kiri':18,'Ame':21,'Suna':22,'Iwa':17,'Kumo':23}.get(region,16+i%2*3)
    wood=4 if region=='Ame' else 1
    paint={'Suna':60,'Kiri':61,'Iwa':62,'Ame':63,'Kumo':58}.get(region,56+i%3)
    # Reface four sides with plaster gradients, dado, half-timber and metal shoes
    center=f.p-f.n*depth/2
    for side,(normal,span,dist) in enumerate(((f.n,w,depth),(-f.r,depth,w),(f.r,depth,w),(-f.n,w,depth))):
        a=Frame(center+normal*dist/2,normal,region)
        for s in (-1,1):
            x=s*(mid if not side else span/4)
            sw=wing if not side else span/2
            a.panel(paint,x,.032,h/2,sw,h)
            a.panel(48+motif,x,.119,.49,sw,.98)
            a.box(wood,x,.104,.98,sw,.17,.105)
            a.box(wood,s*(span/2-.13),.08,h/2,.24,.22,h)
            if not side:
                ww=min(2.52,wing*.68) if region=='Konoha' else min(1.95,wing*.63)
                window(a,x,1.85,ww,1.57,glass,.153)
                a.set_tier('Fine')
                if region!='Ame':
                    a.flowers(x,.34,.86,ww*.88,11 if i%2 else 15)
                a.set_tier('Street')
                if wing>3.65:
                    top=3.85 if tall else h-.32
                    a.box(wood,x-s*ww*.58,.115,top*.5,.14,.22,top)
            else:
                window(a,x,2.14,min(sw*.62,2.5),1.63,glass)
            if tall and side:
                window(a,x,5.41,min(sw*.62,2.35),1.64,glass)
        a.box(wood,0,.11,h-.31,span,.22,.24)
        a.box(3,0,.185,h-.47,span,.085,.054)
        if tall or hall:
            a.box(wood,0,.11,3.85 if tall else 4.97,span,.27,.23)
        if not side:
            a.panel(paint,0,.031,(h+dh)/2,door['width'],h-dh)
            for s in (-1,1):
                a.box(wood,s*(door['width']/2+.06),.098,(dh+h)/2,.146,.18,h-dh)
        else:
            a.box(wood,0,.13,h/2,.16,.22,h)
    if tall:
        for x in (-.55*hw,0,.55*hw):
            window(f,x,5.65,2.12,1.63,glass,.16)
        balcony(f,w*.78,4.24,11)
        if region=='Konoha' and w>14:
            f.canopy(w*.82,3.86,roof,1.32,.23)
            for s in (-1,1):
                f.panel(32+motif,s*w*.158,.26,5.85,1.17,1.65)
                f.box(1,s*w*.158,.22,6.71,1.48,.21,.10)
    if hall:
        for s in (-1,1):
            for j in (4.9,8.5):
                window(f,s*j,6.85,2.45,2.75,glass)
                window(f,s*j,2.48,2.53,2.72,glass,.20)
        f.canopy(w+.6,5.02,roof,1.26,.29)
    if region in ('Konoha','Kiri','Kumo') and not hall:
        # Paired long eaves with swept tips, ridge finials, brackets, side gable trusses
        rise=(3 if w>14 else 2.4) if region=='Konoha' else 2.1
        ridge=h+rise-.10
        for s in (-1,1):
            a=Frame(center+s*f.n*depth/2,s*f.n,region)
            a.canopy(w+2.18,h+.047,roof,1.22,.33)
            for j in range(-int(hw),int(hw)+1):
                a.box(1,j,.52,h-.22,.13,1.11,.16)
            g=Frame(center+s*f.r*(hw+.90),s*f.r,region)
            g.box(1,0,.08,h,depth+1.95,.22,.24)
            for edge in (-1,1):
                g.box(1,edge*(depth/2+.71),.06,h+.08,.44,.27,.43)
            g.box(2,0,.09,h+rise/2,.18,.22,rise)
            for sign in (-1,1):
                # Trim follows the sloped bargeboard.
                L=depth/2+.89
                for z0,z1,t in ((-.14,.09,1),(.09,.15,3)):
                    pts=[g.pt(sign*x,.21,z+dz) for x,z,dz in
                         ((0,ridge,z0),(L,h-.13,z0),(L,h-.13,z1),(0,ridge,z1))]
                    g.b.face(t,pts if sign>0 else pts[::-1])
            g.panel(32+motif,0,.22,h+rise*.38,.97,.97)
            f.spindle(s*(hw+.84),-depth/2,ridge,[(.24,0),(.24,.40),(.13,.44),(.18,.60),(.02,.92)],[4,3,1,3])
        f.box(4,0,-depth/2,ridge+.26,w+2.18,.48,.23)
        f.box(3,0,-depth/2,ridge+.38,w+2.14,.36,.05)
    elif region=='Ame':
        for s in (-1,1):
            x=s*(hw-.68)
            f.spindle(x,.26,0,[(.17,0),(.17,h+.75),(.24,h+.75),(.24,h+.92),(.12,h+.94)],[13,3,4,4])
            for z in (1.2,3.45,h-.48):
                f.box(4,x,.18,z,.49,.59,.16)
        f.box(4,0,.24,h-.70,w-.96,.18,.40)
        f.panel(45,0,.34,h-.70,w-1.35,.12)
    elif region=='Iwa':
        for s in (-1,1):
            for j in range(5):
                f.box(12 if j%2 else 14,s*(hw-.29),.15,(j+.5)*h/5,.55,.48,h/5-.032)
        for j in range(-3,4):
            f.box(12,j*w/7,.1,h+.92,.66,.87,.70)
            f.box(2,j*w/7,.1,h+1.25,.79,.97,.14)
    elif region=='Suna':
        for j in range(-5,6):
            f.box(1,j*w/11,.24,h-.23,.17,.86,.18)
        for s in (-1,1):
            f.spindle(s*(hw-.26),.09,h,[(.29,0),(.29,.61),(.19,.69),(.12,1.16),(.01,1.5)],[12,3,15,3])
    if not hall and h>4.1:
        for s in (-1,1):
            x=s*(hw-.61)
            f.box(1,x,.32,h-.64,.87,.64,.094)
            f.panel(32+motif,x,.59,h-1.30,.76,1.27)
    stats['fullFacades']+=1

def import_shell(path):
    bpy.ops.import_scene.fbx(filepath=str(path),use_custom_normals=False)
    parts=list(bpy.context.selected_objects)
    main=max(parts,key=lambda o:len(o.data.polygons))
    for obj in parts:
        mesh=obj.data
        mesh.transform(obj.matrix_world)
        obj.matrix_world.identity()
        mesh.update()
        for material in mesh.materials:
            if not material: continue
            name=material.name.lower()
            color=next((v for k,v in (('wood',(.19,.069,.042)),('wall',(.87,.64,.39)),
                         ('window',(1,.62,.29)),('roof',(.08,.20,.21)),('stone',(.34,.29,.26)),
                         ('ground',(.26,.44,.13)),('foundation',(.25,.18,.17))) if k in name),None)
            if color:
                material.diffuse_color=(*color,1)
                if material.use_nodes:
                    node=material.node_tree.nodes.get('Principled BSDF')
                    if node: node.inputs['Base Color'].default_value=(*color,1)
    return main.data


def cladding(mesh,region,apartments=False,landmarks=False):
    walls=[]
    for p in mesh.polygons:
        if len(p.vertices)!=4 or p.area<.39: continue
        name=mesh.materials[p.material_index].name.lower()
        n=p.normal.copy()
        center=p.center.copy()
        if abs(n.z)<.01 and ((p.area>5 and region!='Konoha') or
                              (apartments and 'interior_plaster' in name and p.area>1.6)):
            walls.append((center,[mesh.vertices[j].co.copy() for j in p.vertices]))
        is_window='mat_window' in name and abs(n.z)<.01 and (apartments or (landmarks and center.y>-50))
        is_roof='roof' in name and .35<abs(n.z)<.993 and p.area>4
        if not (is_window or is_roof): continue
        pts=[mesh.vertices[j].co.copy() for j in p.vertices]
        if is_window:
            low=min(q.z for q in pts)
            high=max(q.z for q in pts)
            w=p.area/max(high-low,.01)
            if w<.42 or high-low<.62: continue
            f=Frame(center,n,region)
            tint=20 if 'dark' in name else (17 if 'warm' in name else 16)
            window(f,0,0,w+.022,high-low+.02,tint,.019,False)
            # A shadow line below the projecting sill, no added colliders
            if n.y<-.65 or abs(center.x)<24:
                f.set_tier('Fine')
                f.box(1,0,.057,-(high-low)/2,w+.1,.19,.068)
        if is_roof:
            if n.z<0: n=-n
            r=UP.cross(n).normalized()
            slope=n.cross(r)
            u=[q.dot(r) for q in pts]
            v=[q.dot(slope) for q in pts]
            if min(max(u)-min(u),max(v)-min(v))<.5: continue
            uv=[((x-min(u))/(max(u)-min(u)),(y-min(v))/(max(v)-min(v))) for x,y in zip(u,v)]
            tile=next((t for k,t in [('red',26),('green',24),('ochre',28),('blue',25),('brown',30),('navy',25),('teal',29)] if k in name),27)
            f=Frame(center,n,region)
            order=range(4) if p.normal.z>0 else reversed(range(4))
            order=list(order)
            f.b.face(tile,[pts[j]+n*.038 for j in order],[uv[j] for j in order])
            stats['roofPlanes']+=1
    return walls


def dimensions(door,frame,walls):
    # Resolve the actual built footprint, even when two floor plans share a radius.
    depth=2*((door['x']-door['roomCenterX'])*frame.n.x+(door['z']-door['roomCenterZ'])*frame.n.y)
    half=door['width']*.5
    for c,pts in walls:
        offset=c-frame.p
        if abs(offset.dot(frame.n))>.014 or offset.z<1.9: continue
        u=[(q-frame.p).dot(frame.r) for q in pts]
        if abs(min(u)-half)<.015 and abs(min(q.z for q in pts)-frame.p.z)<.012:
            return round(2*max(u),2),round(depth,2),round(2*offset.z,2)
    raise ValueError('No matching front wall for '+door['id'])


def assemble():
    terrain=import_shell(VS/'Konoha/VS_Konoha_TerrainRoads.fbx')
    ground=BVHTree.FromPolygons([v.co for v in terrain.vertices],[p.vertices[:] for p in terrain.polygons])
    residential={}
    for zone in ('Center','West','East','Landmarks'):
        part='District_'+zone if zone!='Landmarks' else zone
        mesh=import_shell(VS/'Konoha'/('VS_Konoha_'+part+'.fbx'))
        residential[zone]=cladding(mesh,'Konoha',zone!='Landmarks',zone=='Landmarks')
    walls={}
    for region in ('Suna','Kiri','Kumo','Iwa','Ame'):
        mesh=import_shell(VS/'World'/('VS_Village_'+region+'.fbx'))
        walls[region]=cladding(mesh,region)
    specials={
        'Konoha_Ninja_Academy':(18,12,8.2,0,26),
        'Konoha_Training_Dojo':(16,12,5.4,7,24),
        'Narutos_Apartment':(10.5,8.5,7.6,3,25),
        'Konoha_Weapon_Shop':(11,8.5,4.8,6,27),
        'Konoha_South_Gate_West':(7.2,7.2,5.6,0,24),
        'Konoha_South_Gate_East':(7.2,7.2,5.6,0,24)
    }
    read=lambda file:json.loads((VS/file).read_text(encoding='utf8'))['doors']
    doors=read('Konoha/konoha_doors.json')+read('World/shinobi_world_doors.json')
    for i,door in enumerate(doors):
        region=door['district'] if door['district'] in walls else 'Konoha'
        pos=V((door['x'],door['z'],door['y']))
        angle=radians(door['yaw'])
        f=Frame(pos,V((sin(angle),cos(angle),0)),region)
        motif,roof={'Suna':(3,28),'Kiri':(1,29),'Kumo':(2,25),'Iwa':(4,26),'Ame':(5,27)}.get(region,((i*5)%8,24+i%5))
        if door['id'] in specials:
            w,d,h,motif,roof=specials[door['id']]
            landmark(f,w,d,h,motif,roof,door,i,ground)
        elif region!='Konoha':
            landmark(f,*dimensions(door,f,walls[region]),motif,roof,door,i)
        elif door['district'] in residential:
            shopfront(f,door,residential[door['district']],i,motif)
        entry(f,door,motif,roof,i,door['width']>2 or door['id'] in specials)
        stats[region]+=1
    assert stats['entries']==len(doors) and stats['windows']>1000
    bpy.ops.object.select_all(action='DESELECT')
    objects=[b.emit(key) for key,b in sorted(cells.items())]
    for ob in objects: ob.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.export_scene.fbx(filepath=str(OUT/'VillageArchitecture.fbx'),use_selection=True,
        apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',object_types={'MESH'},
        mesh_smooth_type='FACE',bake_space_transform=True,bake_anim=False,path_mode='STRIP')
    stats['cells']=len(objects)
    (OUT/'Balconies.json').write_text(json.dumps({'boxes':platforms},indent=2)+'\n')
    # Keep the supplied building shells in Blender as editable context. Export only new work.
    tex.image.pack()
    cam=bpy.data.objects.new('Apartment street',bpy.data.cameras.new('Street'))
    scene.collection.objects.link(cam)
    cam.location=(-3,-132,4.5)
    cam.rotation_euler=(V((-20,-124,6.1))-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.lens=33
    scene.camera=cam
    scene.render.engine='BLENDER_WORKBENCH'
    scene.display.shading.color_type='TEXTURE'
    scene.display.shading.show_cavity=True
    scene.display.shading.cavity_type='WORLD'
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                area.spaces.active.shading.color_type='TEXTURE'
                area.spaces.active.overlay.show_overlays=False
                area.spaces.active.region_3d.view_perspective='CAMERA'
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE),compress=True)
    qa=ROOT/'Docs/ArchitectureQA'
    qa.mkdir(exist_ok=True)
    (qa/'geometry.json').write_text(json.dumps(stats,indent=2)+'\n')
    print(stats)


assemble()
