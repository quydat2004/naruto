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
    # V8 Graceful Anime Haori/Kimono Tunic: flared natural lower hem covering upper thighs (NO pinched diaper gap!),
    # clean cinched obi waist sash, smooth sloped shoulders & proper collarbone scarf!
    loft(0,0,[(-.175,.198,.140),(-.095,.186,.132),(-.01,.168,.122),(.095,.144,.110),(.23,.168,.124),
              (.365,.184,.118),(.422,.146,.088),(.458,.076,.070)],cloth,28)
    # Natural tapered anime neck
    line((0,.415,0),(0,.555,.006),.062,skin,.052,n=14)
    # Crossover kimono collar lapel + gold trim accent
    for s in (-1,1):
        line((s*.070,.452,.050),(0,.302,.128),.018,trim,n=10)
        line((s*.072,.448,.066),(0,.306,.142),.0045,gold,n=8)
    # Layered obi waist sash + gold cord + subtle center knot
    loft(0,0,[(.032,.172,.128),(.118,.154,.118)],trim,26)
    loft(0,0,[(.056,.174,.130),(.072,.172,.130)],gold,26)
    oval((0,.065,.134),(.026,.019,.012),gold,12,8)
    # Properly seated neck-scarf wrap at COLLARBONE (y=0.405..0.460) — ZERO floating chin clip!
    if kind in ('Buyer','Blue'):
        loft(0,.008,[(.408,.094,.086),(.438,.102,.094),(.464,.086,.080)],trim,24)
        line((.032,.425,.088),(.052,.295,.134),.024,trim,.016,n=10)
    if kind in ('Chef','Tea','Vendor'):
        # Contoured curved draped apron hugging torso smoothly
        apron_rows = []
        for row_idx, (ay, aw, az, flare) in enumerate([
            (-.145, .154, .148, .012), (-.040, .148, .142, .009),
            (.080, .138, .135, .005), (.205, .132, .136, .003), (.310, .120, .132, .000),
        ]):
            pts = []
            for k in range(11):
                u = (k / 10.0) * 2.0 - 1.0
                curve_z = az * (1.0 - 0.14 * u * u) + flare * sin(k * 1.4 + row_idx * 0.5) * 0.35
                pts.append((u * aw, ay, curve_z))
            apron_rows.append(pts)
        for thick_off in (0.0, -0.011):
            shifted = [[(px, py, pz + thick_off) for px, py, pz in row] for row in apron_rows]
            rings(shifted, ivory, smooth=True)
        box((0,.174,.145),(.156,.084,.010),trim)
        box((0,.204,.152),(.152,.008,.006),gold)
        for s in (-1,1):
            line((s*.114,.312,.130),(s*.118,.432,.042),.014,ivory,n=10)
        for j in range(3):
            box((-.082+j*.082,-.122,.152),(.064,.009,.005),trim)
    else:
        # Subtle back obi ribbon & waist pouch
        for s in (-1,1):
            line((s*.112,.405,-.078),(s*.108,.145,-.134),.016,trim,n=10)
        oval((0,.255,-.122),(.140,.142,.038),trim,16,10)
        line((-.070,.235,-.160),(.070,.235,-.160),.009,gold,n=8)
        for j in range(3):
            oval((.036,.245-j*.056,.128),(.009,.009,.006),gold,10,6)
    finish(kind+'Body',(x,.83,0),smooth_subdiv=1)

    # V8 Sculpted Soft Anime Head (refined jawline, warm ears, expressive brows & distinct natural hairstyles!)
    loft(0,0,[(.004,.032,.046,.042),(.032,.072,.080,.024),(.085,.108,.104,.009),
              (.15,.122,.116),(.202,.118,.108),(.251,.090,.086),(.27,.044,.039)],skin,32)
    for s in (-1,1):
        oval((s*.116,.110,0),(.023,.037,.020),skin,14,10)
        oval((s*.122,.107,.015),(.011,.020,.007),blush,10,8)
        line((s*.018,.163,.117),(s*.074,.170,.092),.0065,hair,.0035,n=10)
        if kind in ('Tea','Rose'):
            oval((s*.123,.072,.013),(.01,.015,.01),gold,10,8)
        if kind=='Chef':
            line((s*.069,.107,.096),(s*.084,.10,.084),.0028,blush)
            line((s*.065,.099,.098),(s*.080,.09,.085),.0026,blush)
    oval((0,.095,.118),(.0125,.0165,.011),skin,12,8)
    line((-.025,.060,.113),(0,.055,.118),.0028,'8d463b')
    line((.025,.060,.113),(0,.055,.118),.0028,'8d463b')
    # Full smooth base hair crown + natural nape coverage
    oval((0,.190,-.026),(.134,.114,.118),hair,26,14)
    oval((0,.122,-.076),(.106,.078,.066),hair,20,10)
    # Soft cheek-framing side locks
    for s in (-1,1):
        line((s*.104,.212,.046),(s*.108,.098,.054),.034,hair,.008,n=10)
    if kind=='Chef':
        loft(0,-.005,[(.183,.138,.137),(.208,.142,.141),(.261,.127,.130),(.3,.080,.082),(.309,.045,.043)],ivory,28)
        loft(0,-.005,[(.191,.140,.139),(.201,.142,.142)],red,28)
        for s in (-1,1):
            line((0,.21,-.130),(s*.075,.115,-.166),.030,ivory,.012,n=10)
            line((s*.005,.078,.118),(s*.046,.065,.108),.007,hair,.003,n=10)
    else:
        # Soft directional anime bangs arching smoothly across forehead!
        for j in range(11):
            u=(j-5.0)/5.0
            sweep = 0.016 if kind in ('Blue','Buyer') else 0.008
            drop = .174 - .022*(1.0 - u*u) - .014*sin(j*2.3)**2
            line((u*.096,.234,.068-.040*u*u),(u*.116+sweep,drop,.126-.050*u*u),.032,hair,.004,n=10)
        if kind in ('Tea','Rose'):
            # Elegant layered high bun + ornamental hairpin + sakura blossom + long cheek locks!
            for s in (-1,1):
                line((s*.104,.168,.044),(s*.100,.042,.048),.026,hair,.007,n=10)
            oval((0,.268,-.094),(.086,.084,.086),hair,18,12)
            line((-.098,.256,-.098),(.132,.324,-.090),.005,gold,n=8)
            oval((.116,.318,-.088),(.019,.019,.02),trim,12,8)
            for j in range(5):
                a=tau*j/5
                oval((.100+.018*cos(a),.202+.018*sin(a),.088),(.014,.014,.008),ivory,10,6)
            oval((.100,.202,.099),(.009,.009,.008),gold,10,6)
        elif kind=='Vendor':
            # Konoha merchant headband (hachimaki) + short windswept top hair + trailing cloth ties!
            oval((0,.216,-.004),(.134,.082,.122),hair,24,12)
            for j in range(6):
                u=(j-2.5)/2.5
                line((u*.055,.248,.010),(u*.078+.024,.274-.012*abs(u),-.035),.034,hair,.005,n=10)
            loft(0,-.003,[(.180,.143,.138),(.196,.144,.142),(.218,.141,.141)],trim,26)
            for s in (-1,1):
                line((0,.204,-.138),(s*.042,.088,-.165),.017,trim,.020,n=10)
        else:
            # Blue & Buyer: Natural sleek Konoha townsman layered anime hair (ZERO symmetrical devil-horn spikes!)
            oval((0,.214,-.004),(.134,.084,.124),hair,26,12)
            for j in range(7):
                u=(j-3.0)/3.0
                sw = 0.026 if kind=='Blue' else -0.022
                line((u*.062,.242,.015),(u*.088+sw,.248-.018*abs(u),-.052),.036,hair,.006,n=10)
            # Tapered layered back-nape strands
            for j in range(5):
                u=(j-2.0)/2.0
                line((u*.062,.145,-.098),(u*.072,.058,-.112),.028,hair,.006,n=10)
    finish(kind+'Head',(x,1.327,0))
    # Upper sleeves point along local +Y from shoulder (slimmer natural drape!).
    loft(0,0,[(-.048,.034,.038),(0,.080,.076),(.09,.074,.072),(.232,.068,.068),(.246,.065,.066)],cloth,24)
    line((0,.207,0),(0,.232,0),.071,trim,n=24)
    line((0,.201,0),(0,.208,0),.072,gold,n=24)
    finish(kind+'Sleeve',(x-.205,.985,0))


for idx,spec in enumerate([
    ('Chef','e3ddd0','a93430','473237'),('Blue','304f78','87b4ad','302535'),
    ('Rose','ab4254','efab6a','412137'),('Tea','38847c','9e3543','2d2836'),
    ('Vendor','74844b','443a63','533930'),('Buyer','a6653d','334766','202439')]):
    character(idx,*spec)

# V8 Expressive Genshin-style anime eyes: clean luminous sclera, sapphire-violet iris gradient, dark pupil, double catchlight & winged curved lash!
for s in (-1,1):
    oval((s*.048,-.003,.107),(.0285,.0185,.011),'fffaf2',16,10)
    oval((s*.046,-.004,.1155),(.0155,.0168,.0065),'2d2842',14,8)
    oval((s*.046,-.007,.1175),(.0120,.0115,.0055),'4d729e',12,8)
    oval((s*.046,-.003,.1195),(.0075,.0088,.004),ink,10,6)
    oval((s*.045-.0050,.0035,.1235),(.0046,.0046,.0022),'ffffff',10,6)
    oval((s*.046+.0046,-.0080,.1228),(.0028,.0028,.0018),'fff0d0',8,6)
    line((s*.020,.010,.117),(s*.049,.0175,.112),.0048,ink,n=10)
    line((s*.049,.0175,.112),(s*.081,.0135,.101),.0044,ink,.0026,n=10)
finish('Eyes',(0,1.45,0))
oval((0,0,0),(.021,.0115,.0045),'9c443c',12,8)
finish('Mouth',(.23,1.45,0))
loft(0,0,[(-.047,.028,.028),(-.02,.055,.055),(.048,.056,.055),(.19,.039,.036),(.262,.031,.029)],skin,24)
line((0,.185,0),(0,.235,0),.041,coal,.038,n=22)
line((0,.214,0),(0,.22,0),.042,gold,n=22)
finish('Forearm',(.25,.95,0))
oval((0,0,0),(.041,.043,.055),skin,14,10)
for j in range(4):
    line((-.029+j*.019,.012,.025),(-.031+j*.019,-.012,.066),.011,skin,.008,n=8)
line((-.026,.019,.005),(-.042,.012,.045),.017,skin,.012,n=8)
finish('Grip',(.45,1,0))
loft(0,0,[(-.062,.059,.062),(0,.09,.09),(.2,.093,.095),(.349,.071,.072),(.408,.063,.063)],coal,24)
finish('Thigh',(.25,.2,0))
loft(0,0,[(-.055,.037,.036),(0,.069,.068),(.12,.074,.074),(.265,.05,.051),(.38,.043,.046)],coal,24)
for j in range(4):
    line((0,.238+j*.029,0),(0,.265+j*.029,0),.056-j*.002,ivory,n=22)
finish('Shin',(.45,.22,0))
oval((0,-.022,.053),(.068,.056,.138),coal,16,10)
oval((0,-.061,.054),(.071,.021,.141),ink,16,8)
line((-.055,.005,.12),(.055,.005,.12),.012,wood,n=10)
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
