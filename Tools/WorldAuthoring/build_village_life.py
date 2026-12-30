"""Run in Blender 5.2 background mode with factory settings. One vertex-coloured mesh per moving part."""
import bpy, bmesh
from math import sin, cos, pi
from mathutils import Vector as V
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT/'Assets/Game/Resources'
bpy.ops.wm.read_factory_settings(use_empty=True)
verts, faces, colors = [], [], []
tau = 2*pi
ink, coal, ivory, red, gold, wood = '211b2c','31334b','fff0d4','c33f39','f8b94b','a25835'
skin, blush = 'ffcd9d','d88364'


def rings(rows, color, smooth=True):
    n = len(rows[0])
    base = len(verts)
    for row in rows:
        for x,y,z in row:
            verts.append((-x,-z,y))
            colors.append(color)
    for j in range(len(rows)-1):
        for i in range(n):
            a,b = base+j*n+i, base+j*n+(i+1)%n
            faces.append(((a,b,b+n,a+n),smooth))
    for row in (base,len(verts)-n):
        faces.append((tuple(range(row,row+n)),False))


def loft(x,z,profile,color,n=18):
    rings([[(x+rx*cos(tau*i/n),y,z+rz*sin(tau*i/n)+(dz[0] if dz else 0)) for i in range(n)]
           for y,rx,rz,*dz in profile],color)


def oval(p,r,c,n=12,k=8):
    x,y,z = p
    a,b,d = r
    lat = [(i/k-.5)*3.12 for i in range(k+1)]
    loft(x,z,[(y+sin(t)*b,a*cos(t),d*cos(t)) for t in lat],c,n)


def line(a,b,r,c,end=None,n=9):
    a,b = V(a),V(b)
    v = (b-a).normalized()
    x = v.orthogonal().normalized()
    y = v.cross(x)
    rings([[p+(x*cos(tau*i/n)+y*sin(tau*i/n))*size for i in range(n)]
           for p,size in ((a,r),(b,r if end is None else end))],c)


def box(p,r,c):
    x,y,z=p
    a,b,d=[v*.5 for v in r]
    rings([[(x+a*u,y+b*h,z+d*v) for u,v in ((1,1),(1,-1),(-1,-1),(-1,1))]
           for h in (-1,1)],c,False)


def finish(name, pos=(0,0,0), smooth_subdiv=0):
    m=bpy.data.meshes.new(name)
    m.from_pydata(verts,[],[f for f,_ in faces])
    for poly,(_,smooth) in zip(m.polygons,faces):
        poly.use_smooth=smooth
    bm=bmesh.new()
    bm.from_mesh(m)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.normal_update()
    bm.to_mesh(m)
    bm.free()

    # Compute baked vertical gradient + hemisphere normal shading + crevice AO into vertex colors
    # so Unity VillagePalette AND Three.js PBR render rich lifelike depth instead of flat plastic blocks!
    xs = [v.co.x for v in m.vertices] or [0.0]
    zs = [v.co.z for v in m.vertices] or [0.0]
    zmin, zmax = min(zs), max(zs)
    zspan = max(1e-4, zmax - zmin)
    is_char = any(name.endswith(s) for s in ('Body','Head','Sleeve','Forearm','Grip','Thigh','Shin','Sandal'))

    attr=m.color_attributes.new(name='Color',type='FLOAT_COLOR',domain='POINT')
    palette={c:tuple((v/255)**2.2 for v in bytes.fromhex(c)) for c in set(colors)}
    for vi, (value, c) in enumerate(zip(attr.data, colors)):
        r, g, b = palette[c]
        if vi < len(m.vertices):
            v = m.vertices[vi]
            nz = v.normal.z  # +Z is UP in Blender!
            h01 = (v.co.z - zmin) / zspan
            # Soft sky-to-ground lighting bounce + subtle cloth-pleat & under-chin AO for Genshin-style depth!
            hemi = 0.84 + 0.18 * max(-1.0, min(1.0, nz))
            vgrad = (0.86 + 0.18 * h01) if is_char else (0.91 + 0.12 * h01)
            pleat = 1.0
            if name.endswith('Body') and c not in (skin, blush, gold):
                pleat = 0.96 + 0.045 * sin(v.co.x * 34.0 + v.co.y * 22.0)
            shade = max(0.66, min(1.14, hemi * vgrad * pleat))
            # Subtle warm anime skin blush on cheeks/ears & shadow warmth under chin/jaw
            if c == skin and is_char:
                shade = max(0.84, min(1.06, shade))
                if name.endswith('Head') and abs(v.co.x) > 0.042 and v.co.y < -0.052 and 0.062 < v.co.z < 0.128:
                    r = min(1.0, r * 1.04)
                    g *= 0.88
                    b *= 0.86
            r, g, b = min(1.0, r * shade), min(1.0, g * shade), min(1.0, b * shade)
        value.color = (r, g, b, 1.0)

    obj=bpy.data.objects.new(name,m)
    bpy.context.collection.objects.link(obj)
    if smooth_subdiv > 0:
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        mod = obj.modifiers.new("Subsurf", "SUBSURF")
        mod.levels = smooth_subdiv
        mod.render_levels = smooth_subdiv
        bpy.ops.object.modifier_apply(modifier=mod.name)
        obj.select_set(False)
        obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))
    x,y,z=pos
    obj.location=(-x,-z,y)
    verts.clear()
    faces.clear()
    colors.clear()


def character(i,kind,cloth,trim,hair):
    x=(i-2.5)*.82
    # V9 Sleek Anime Haori/Kimono Tunic (harmonized with Naruto V2 proportions!):
    # Slimmer athletic waist/hips, clean sloped shoulders, tailored crossover kimono collar & layered obi sash!
    loft(0,0,[(-.165,.170,.122),(-.085,.162,.116),(-.008,.148,.108),(.098,.130,.098),(.235,.156,.112),
              (.372,.172,.106),(.426,.138,.082),(.460,.072,.066)],cloth,26)
    # Natural slender anime neck
    line((0,.420,0),(0,.558,.006),.056,skin,.048,n=14)
    # Crisp crossover kimono collar lapel + inner undershirt edge + gold trim accent
    for s in (-1,1):
        line((s*.064,.454,.048),(0,.306,.118),.017,trim,n=10)
        line((s*.054,.456,.056),(0,.322,.114),.009,ivory,n=8)
        line((s*.066,.450,.063),(0,.310,.130),.0042,gold,n=8)
    # Layered obi waist sash + gold obi-jime cord + ornate center obidome clasp
    loft(0,0,[(.036,.156,.114),(.120,.140,.106)],trim,24)
    loft(0,0,[(.060,.158,.116),(.076,.156,.116)],gold,24)
    oval((0,.068,.121),(.024,.017,.011),gold,12,8)
    # Properly seated neck-scarf wrap at COLLARBONE (y=0.412..0.464) — ZERO floating chin clip!
    if kind in ('Buyer','Blue'):
        loft(0,.008,[(.412,.088,.080),(.440,.095,.088),(.464,.080,.074)],trim,22)
        line((.030,.428,.082),(.048,.298,.124),.022,trim,.015,n=10)
    if kind in ('Chef','Tea','Vendor'):
        # Contoured curved draped apron hugging torso smoothly
        apron_rows = []
        for row_idx, (ay, aw, az, flare) in enumerate([
            (-.140, .142, .132, .010), (-.038, .136, .128, .008),
            (.080, .128, .122, .005), (.205, .122, .124, .003), (.310, .112, .120, .000),
        ]):
            pts = []
            for k in range(11):
                u = (k / 10.0) * 2.0 - 1.0
                curve_z = az * (1.0 - 0.14 * u * u) + flare * sin(k * 1.4 + row_idx * 0.5) * 0.35
                pts.append((u * aw, ay, curve_z))
            apron_rows.append(pts)
        for thick_off in (0.0, -0.010):
            shifted = [[(px, py, pz + thick_off) for px, py, pz in row] for row in apron_rows]
            rings(shifted, ivory, smooth=True)
        box((0,.174,.132),(.144,.080,.010),trim)
        box((0,.204,.138),(.140,.008,.006),gold)
        for s in (-1,1):
            line((s*.106,.312,.118),(s*.110,.434,.040),.013,ivory,n=10)
        for j in range(3):
            box((-.076+j*.076,-.118,.136),(.058,.009,.005),trim)
    else:
        # Clean back obi bow & shinobi hip pouch detail
        for s in (-1,1):
            line((s*.104,.406,-.072),(s*.100,.145,-.120),.015,trim,n=10)
        oval((0,.245,-.110),(.126,.128,.034),trim,16,10)
        line((-.064,.225,-.146),(.064,.225,-.146),.008,gold,n=8)
        for j in range(3):
            oval((.034,.245-j*.056,.116),(.008,.008,.005),gold,10,6)
    finish(kind+'Body',(x,.83,0),smooth_subdiv=1)

    # V9 Refined Anime Head (sleeker 1:6.4 head-to-body ratio, crisp chin taper, softer cheek curve!)
    loft(0,0,[(.006,.024,.038,.040),(.034,.062,.072,.024),(.085,.096,.096,.009),
              (.148,.110,.108),(.198,.108,.102),(.245,.084,.080),(.262,.040,.036)],skin,30)
    for s in (-1,1):
        oval((s*.105,.110,0),(.020,.033,.018),skin,14,10)
        oval((s*.110,.108,.013),(.009,.017,.006),blush,10,8)
        line((s*.017,.162,.109),(s*.068,.169,.086),.0060,hair,.0032,n=10)
        if kind in ('Tea','Rose'):
            oval((s*.111,.074,.012),(.009,.014,.009),gold,10,8)
        if kind=='Chef':
            line((s*.063,.107,.089),(s*.077,.100,.078),.0026,blush)
            line((s*.059,.099,.091),(s*.073,.090,.079),.0024,blush)
    oval((0,.097,.111),(.0110,.0155,.010),skin,12,8)
    line((-.022,.061,.106),(0,.056,.111),.0026,'8d463b')
    line((.022,.061,.106),(0,.056,.111),.0026,'8d463b')
    # Full smooth base hair crown + sculpted layered nape coverage
    oval((0,.186,-.024),(.124,.106,.112),hair,24,12)
    oval((0,.120,-.070),(.098,.074,.062),hair,18,10)
    # Soft cheek-framing side locks
    for s in (-1,1):
        line((s*.095,.208,.044),(s*.099,.096,.050),.030,hair,.007,n=10)
    if kind=='Chef':
        loft(0,-.005,[(.180,.128,.128),(.204,.132,.132),(.256,.118,.122),(.294,.075,.077),(.303,.042,.040)],ivory,26)
        loft(0,-.005,[(.188,.130,.130),(.198,.132,.133)],red,26)
        for s in (-1,1):
            line((0,.206,-.122),(s*.070,.114,-.156),.028,ivory,.011,n=10)
            line((s*.005,.078,.111),(s*.042,.066,.102),.0065,hair,.003,n=10)
    else:
        # Soft directional anime bangs arching smoothly across forehead!
        for j in range(11):
            u=(j-5.0)/5.0
            sweep = 0.015 if kind in ('Blue','Buyer') else 0.008
            drop = .170 - .022*(1.0 - u*u) - .013*sin(j*2.3)**2
            line((u*.088,.228,.064-.036*u*u),(u*.106+sweep,drop,.118-.046*u*u),.029,hair,.0035,n=10)
        if kind in ('Tea','Rose'):
            # Elegant layered high bun + ornamental hairpin + sakura blossom + long cheek locks!
            for s in (-1,1):
                line((s*.096,.165,.042),(s*.092,.040,.046),.024,hair,.006,n=10)
            oval((0,.260,-.088),(.080,.078,.080),hair,18,12)
            line((-.092,.248,-.092),(.124,.314,-.084),.0048,gold,n=8)
            oval((.109,.308,-.082),(.018,.018,.019),trim,12,8)
            for j in range(5):
                a=tau*j/5
                oval((.092+.017*cos(a),.198+.017*sin(a),.082),(.013,.013,.007),ivory,10,6)
            oval((.092,.198,.092),(.008,.008,.007),gold,10,6)
        elif kind=='Vendor':
            # Konoha merchant headband (hachimaki) + short windswept top hair + trailing cloth ties!
            oval((0,.210,-.004),(.124,.078,.116),hair,22,12)
            for j in range(6):
                u=(j-2.5)/2.5
                line((u*.050,.242,.010),(u*.072+.022,.266-.011*abs(u),-.032),.031,hair,.0045,n=10)
            loft(0,-.003,[(.176,.132,.128),(.192,.133,.132),(.212,.130,.131)],trim,24)
            for s in (-1,1):
                line((0,.199,-.128),(s*.039,.086,-.155),.016,trim,.018,n=10)
        else:
            # Blue & Buyer: Sleek Konoha townsman layered anime hair
            oval((0,.208,-.004),(.124,.078,.116),hair,24,12)
            for j in range(7):
                u=(j-3.0)/3.0
                sw = 0.024 if kind=='Blue' else -0.020
                line((u*.057,.236,.014),(u*.080+sw,.242-.016*abs(u),-.048),.033,hair,.0055,n=10)
            # Tapered layered back-nape strands
            for j in range(5):
                u=(j-2.0)/2.0
                line((u*.056,.142,-.092),(u*.066,.056,-.104),.026,hair,.0055,n=10)
    finish(kind+'Head',(x,1.327,0))
    # Upper sleeves point along local +Y from shoulder (slimmer tailored anime drape!).
    loft(0,0,[(-.044,.032,.036),(0,.074,.070),(.09,.068,.066),(.232,.062,.062),(.246,.059,.060)],cloth,22)
    line((0,.207,0),(0,.232,0),.065,trim,n=22)
    line((0,.201,0),(0,.208,0),.066,gold,n=22)
    finish(kind+'Sleeve',(x-.205,.985,0))


for idx,spec in enumerate([
    ('Chef','e3ddd0','a93430','473237'),('Blue','304f78','87b4ad','302535'),
    ('Rose','ab4254','efab6a','412137'),('Tea','38847c','9e3543','2d2836'),
    ('Vendor','74844b','443a63','533930'),('Buyer','a6653d','334766','202439')]):
    character(idx,*spec)

# V9 Expressive Anime Eyes (fitted to refined V9 head curve, vivid iris + double catchlight + winged lash!)
for s in (-1,1):
    oval((s*.043,-.002,.099),(.0255,.0172,.010),'fffaf2',16,10)
    oval((s*.041,-.003,.1070),(.0145,.0156,.0060),'282c4a',14,8)
    oval((s*.041,-.006,.1090),(.0114,.0108,.0052),'5384b8',12,8)
    oval((s*.041,-.002,.1108),(.0068,.0080,.0038),ink,10,6)
    oval((s*.040-.0046,.0038,.1145),(.0045,.0045,.0022),'ffffff',10,6)
    oval((s*.041+.0042,-.0072,.1138),(.0027,.0027,.0018),'fff2d4',8,6)
    line((s*.017,.010,.109),(s*.044,.0170,.104),.0044,ink,n=10)
    line((s*.044,.0170,.104),(s*.073,.0130,.094),.0040,ink,.0024,n=10)
finish('Eyes',(0,1.45,0))
oval((0,0,0),(.019,.0105,.0042),'9c443c',12,8)
finish('Mouth',(.23,1.45,0))
loft(0,0,[(-.044,.025,.025),(-.018,.049,.049),(.048,.050,.049),(.19,.036,.033),(.262,.029,.027)],skin,20)
line((0,.185,0),(0,.235,0),.038,coal,.035,n=20)
line((0,.214,0),(0,.22,0),.039,gold,n=20)
finish('Forearm',(.25,.95,0))
oval((0,0,0),(.038,.040,.051),skin,14,10)
for j in range(4):
    line((-.027+j*.018,.011,.023),(-.029+j*.018,-.011,.062),.010,skin,.007,n=8)
line((-.024,.018,.005),(-.039,.011,.042),.016,skin,.011,n=8)
finish('Grip',(.45,1,0))
loft(0,0,[(-.058,.052,.055),(0,.078,.078),(.2,.081,.083),(.349,.064,.065),(.408,.057,.058)],coal,20)
finish('Thigh',(.25,.2,0))
loft(0,0,[(-.052,.034,.034),(0,.062,.062),(.12,.066,.066),(.265,.046,.047),(.38,.040,.043)],coal,20)
for j in range(4):
    line((0,.238+j*.029,0),(0,.265+j*.029,0),.052-j*.002,ivory,n=20)
finish('Shin',(.45,.22,0))
oval((0,-.022,.053),(.061,.050,.128),coal,14,10)
oval((0,-.058,.054),(.064,.019,.131),ink,14,8)
line((-.050,.005,.114),(.050,.005,.114),.011,wood,n=10)
finish('Sandal',(.45,.084,0))

# Tableware in real scale. Origin at the bowl foot or the tip of the utensil.
loft(0,0,[(0,.064,.064),(.019,.065,.065),(.028,.083,.083),(.113,.152,.152),(.122,.153,.153),(.117,.142,.142),(.096,.136,.136)],ivory,32)
for h,r in ((.035,.091),(.094,.14),(.109,.152)):
    for j in range(32):
        def rim(k):
            return (r*cos(k*tau/32),h,r*sin(k*tau/32))
        line(rim(j),rim(j+1),.0035,red,n=6)
line((0,.098,0),(0,.106,0),.137,'c87027',n=32)
for j in range(9):
    a=tau*j/9
    oval((.085*cos(a),.108,.085*sin(a)),(.025,.004,.017),'efbf58',9,5)
oval((-.058,.113,.035),(.043,.014,.034),ivory)
oval((-.058,.126,.035),(.023,.007,.021),'ff951d')
for j in range(3):
    oval((.04+.026*j,.118,-.032+j*.013),(.028,.009,.038),'b5593f')
for j in range(13):
    a=j*2.39
    box((.034*cos(a),.118,.06*sin(a)),(.013,.009,.009),'67a240')
box((-.061,.148,-.079),(.075,.088,.009),'26483d')
finish('Ramen',(0,0,.75))
for s in (-1,1):
    line((0,0,s*.006),(0,.255,s*.015),.003,wood,.006)
    line((0,.21,s*.013),(0,.23,s*.014),.0065,gold)
finish('Chopsticks',(.2,0,.75))
for j in range(4):
    for k in range(8):
        def noodle(t):
            return (.01*j-.014+.005*sin(t+j),t/8,.006*cos(t+j))
        line(noodle(k),noodle(k+1),.0033,'ffda79',n=6)
finish('Noodles',(.3,0,.75))
loft(0,0,[(0,.202,.202),(.031,.23,.23),(.234,.246,.246),(.251,.254,.254)],coal,28)
line((0,.239,0),(0,.258,0),.258,ink,n=28)
line((0,.258,0),(0,.26,0),.235,'a84f23',n=28)
for s in (-1,1):
    box((s*.26,.19,0),(.082,.032,.12),gold)
finish('Stockpot',(.65,0,.75))
oval((0,0,0),(.074,.039,.068),coal)
line((0,0,0),(0,.385,0),.01,wood,.02)
line((0,.32,0),(0,.34,0),.021,gold)
finish('Ladle',(1,0,.75))
line((0,0,0),(0,1,0),.009,'f4b84d',.005)
finish('Broth',(1.16,0,.75))
box((0,0,0),(.195,.027,.134),'e7dac9')
box((.056,.015,0),(.014,.006,.13),red)
finish('Towel',(1.3,.015,.75))
for j in range(5):
    a=tau*j/5
    oval((.025*cos(a),.004,.025*sin(a)),(.038,.051,.037),'de4331')
line((0,.04,0),(.009,.078,0),.004,wood)
oval((.025,.064,0),(.022,.005,.011),'8eb840')
finish('Apple',(1.55,.06,.75))
oval((0,0,0),(.068,.06,.068),'f69723')
oval((.018,.055,0),(.031,.009,.015),'71a23f')
finish('Citrus',(1.74,.06,.75))
loft(0,0,[(-.061,.024,.024),(-.049,.052,.052),(-.02,.063,.063),(.015,.055,.055),
          (.05,.033,.033),(.073,.028,.028),(.078,.015,.015)],'abbd54',12)
line((0,.074,0),(-.012,.106,0),.004,wood)
finish('Pear',(1.91,.06,.75))
for i,c in enumerate((wood,'693923','d79852','315478','edcf90')):
    box((0,0,0),(1,1,1),c)
    finish('Timber'+str(i),(-2+i*.22,0,1.65))

# Export local geometry at the origin so Unity AND Three.js can pose all living residents cleanly!
bpy.context.scene.render.fps=60
mat_vcol = bpy.data.materials.new("VillageLife_VertexPBR")
mat_vcol.use_nodes = True
nt = mat_vcol.node_tree
bsdf = nt.nodes.get("Principled BSDF")
if bsdf:
    bsdf.inputs["Roughness"].default_value = 0.72
    bsdf.inputs["Metallic"].default_value = 0.04
    vcn = nt.nodes.new("ShaderNodeVertexColor")
    vcn.layer_name = "Color"
    nt.links.new(vcn.outputs["Color"], bsdf.inputs["Base Color"])

for obj in bpy.context.scene.objects:
    if obj.type == 'MESH':
        obj.data.materials.clear()
        obj.data.materials.append(mat_vcol)

for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        area.spaces.active.shading.color_type='VERTEX'
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Tools/WorldAuthoring/VillageLife.blend'),compress=True)
for obj in bpy.context.scene.objects:
    obj.location=(0,0,0)
bpy.ops.export_scene.fbx(filepath=str(OUT/'VillageLife.fbx'),object_types={'MESH'},axis_forward='-Z',axis_up='Y',
    bake_space_transform=True,apply_scale_options='FBX_SCALE_ALL',colors_type='LINEAR',bake_anim=False)

# Also export lifelike Vertex-PBR Konoha Residents & Ramen/Market Props GLB for Three.js!
three_out = ROOT/'Tools/ThreeLookDev/assets/Konoha_NPCs_HD.glb'
three_out.parent.mkdir(parents=True, exist_ok=True)
bpy.ops.export_scene.gltf(
    filepath=str(three_out),
    export_format='GLB',
    export_normals=True,
    export_materials='EXPORT',
    export_attributes=True,
    export_yup=True,
)
print(f"[VILLAGE_LIFE] Exported Unity FBX + Three.js GLB ({three_out.stat().st_size/1024:.1f} KB)")
