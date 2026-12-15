"""Build the Foundry kit with Blender 5.2. Run with --background --factory-startup --python-exit-code 1 --python this_file."""
import bpy, math, random, struct, zlib, json
import numpy as np
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets/Art/MainStage"
SOURCE = Path(__file__).resolve().parent
for folder in ("Textures", "Models"):
    (ART / folder).mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system = "METRIC"
rng = random.Random(732)
palette = {
    "Enamel": ((79,111,100), .48, .44), "Iron": ((75,82,83), .72, .48),
    "Oxide": ((135,76,45), .35, .69), "Mortar": ((149,145,126), .02, .85),
    "Brick": ((153,92,66), .02, .84), "Timber": ((127,96,64), .03, .76),
    "Rubber": ((49,49,45), .01, .77), "Glass": ((90,143,143), .53, .23),
    "Ochre": ((196,152,65), .35, .52), "Ivory": ((184,181,154), .1, .57),
    "Slab": ((108,112,103), .02, .72)
}
def png(path, data):
    pixels=np.uint8(np.clip(data,0,255))
    h,w,c=pixels.shape
    def chunk(tag,buf):
        return struct.pack(">I",len(buf))+tag+buf+struct.pack(">I",zlib.crc32(tag+buf)&0xffffffff)
    raw=b"".join(b"\0"+row.tobytes() for row in pixels)
    path.write_bytes(b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",w,h,8,2 if c==3 else 6,0,0,0))+chunk(b"IDAT",zlib.compress(raw,7))+chunk(b"IEND",b""))
def noise(cells,seed,n=512):
    a=np.random.default_rng(seed).random((cells,cells))
    yy,xx=np.mgrid[:n,:n]*cells/n
    ix=xx.astype(int); iy=yy.astype(int)
    fx=xx-ix; fy=yy-iy; fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy)
    return ((1-fy)*((1-fx)*a[iy,ix]+fx*a[iy,(ix+1)%cells])+fy*((1-fx)*a[(iy+1)%cells,ix]+fx*a[(iy+1)%cells,(ix+1)%cells]))
materials={}
for i,(name,(rgb,metal,rough)) in enumerate(palette.items()):
    n=512; grain=noise(128,100+i); broad=noise(6,14+i); pits=noise(32,38+i)
    relief=.34*broad+.30*pits+.36*grain
    colour=np.array(rgb)[None,None,:]*(.63+.65*relief[:,:,None])
    if name in ("Enamel","Ochre","Iron","Oxide"):
        chip=np.clip((.52*broad+.30*pits+.18*grain-.57)*8,0,1)
        colour=colour*(1-chip[:,:,None])+np.array([132,73,40])*chip[:,:,None]
        relief-=.24*chip
    if name=="Timber":
        grainline=np.sin(np.arange(n)[None,:]*math.tau*22/n+3*pits)
        colour*=1+.13*grainline[:,:,None]
    if name=="Brick":
        yy,xx=np.mgrid[:n,:n]
        stagger=(xx+(yy//64%2)*64)%128
        mortar=(yy%64 < 3+pits*3)|(stagger < 3+pits*3)
        colour=np.where(mortar[:,:,None],np.array([131,125,110])*(.7+.3*grain[:,:,None]),colour)
        relief-=mortar*.34
    if name=="Slab":
        yy,xx=np.mgrid[:n,:n]
        # Local, branching fractures rather than straight lines painted across the entire tile.
        fracture=(np.abs(np.sin(math.tau*yy/n+1.8*pits+3*broad))<.029)&(broad>.48)
        colour*=1-.5*fracture[:,:,None];relief-=fracture*.22
    dx=(np.roll(relief,-1,1)-np.roll(relief,1,1))*.9
    dy=(np.roll(relief,-1,0)-np.roll(relief,1,0))*.9
    nz=1/np.sqrt(1+dx*dx+dy*dy)
    normal=np.stack((-dx*nz,-dy*nz,nz),axis=2)*127.5+127.5
    png(ART/"Textures"/(name+"_Color.png"),colour)
    png(ART/"Textures"/(name+"_Normal.png"),normal)
    mask=np.zeros((n,n,4));mask[:,:,0]=metal*(.65+.35*grain)*255;mask[:,:,3]=(1-rough)*(.55+.45*pits)*255
    png(ART/"Textures"/(name+"_Mask.png"),mask)
    mat=bpy.data.materials.new(name);mat.use_nodes=True;shader=mat.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Metallic"].default_value=metal;shader.inputs["Roughness"].default_value=rough
    image=bpy.data.images.load(str(ART/"Textures"/(name+"_Color.png")));image.pack()
    node=mat.node_tree.nodes.new("ShaderNodeTexImage");node.image=image;mat.node_tree.links.new(node.outputs["Color"],shader.inputs["Base Color"]);materials[name]=mat

parts=[]; stats={}
def part(label,vertices,faces,material,bevel=0):
    mesh=bpy.data.meshes.new(label);mesh.from_pydata(vertices,[],faces);mesh.update()
    obj=bpy.data.objects.new(label,mesh);collection.objects.link(obj);mesh.materials.append(materials[material]);parts.append(obj)
    uv=mesh.uv_layers.new(name="Surface metres")
    for poly in mesh.polygons:
        axis=max(range(3),key=lambda k:abs(poly.normal[k]))
        u,v=((1,2),(0,2),(0,1))[axis]
        for li in poly.loop_indices:
            co=mesh.vertices[mesh.loops[li].vertex_index].co;uv.data[li].uv=(co[u]*.85,co[v]*.85)
    if bevel:
        mod=obj.modifiers.new("Rounded cast or worn edges","BEVEL");mod.width=bevel;mod.segments=2
        mod=obj.modifiers.new("Face weighted normals","WEIGHTED_NORMAL")
    return obj
def prism(label,outline,y,depth,m,b=.012):
    # outline in x,z, counter-clockwise as seen from the front (-Y).
    count=len(outline);verts=[(x,yy,z) for yy in (y-depth/2,y+depth/2) for x,z in outline]
    return part(label,verts,[tuple(range(count)),tuple(reversed(range(count,2*count)))]+[(i,count+i,count+(i+1)%count,(i+1)%count) for i in range(count)],m,b)
def box(label,p,s,m,b=.012):
    x,y,z=p;w,d,h=s
    return prism(label,[(x-w/2,z-h/2),(x+w/2,z-h/2),(x+w/2,z+h/2),(x-w/2,z+h/2)],y,d,m,b)
def pipe(label,path,r,m,n=12):
    points=list(map(Vector,path));verts=[]
    for i,p in enumerate(points):
        tangent=(points[min(len(points)-1,i+1)]-points[max(0,i-1)]).normalized()
        guide=Vector((0,1,0)) if abs(tangent.y)<.94 else Vector((1,0,0))
        a=tangent.cross(guide).normalized();b=tangent.cross(a)
        verts.extend(p+r*(a*math.cos(j*math.tau/n)+b*math.sin(j*math.tau/n)) for j in range(n))
    faces=[tuple(reversed(range(n))),tuple(range(len(verts)-n,len(verts)))]
    for i in range(len(points)-1):
        faces.extend((i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j) for j in range(n))
    return part(label,verts,faces,m)
def cyl(label,p,q,r,m,n=16): return pipe(label,[p,q],r,m,n)
def ring(label,p,r,t,m,axis="y"):
    x,y,z=p
    pts=[(x+r*math.cos(a),y,z+r*math.sin(a)) if axis=="y" else (x+r*math.cos(a),y+r*math.sin(a),z) for a in np.linspace(0,math.tau,33)]
    return pipe(label,pts,t,m,8)
def lathe(label,x,y,profile,m,n=24):
    v=[(x+r*math.cos(j*math.tau/n),y+r*math.sin(j*math.tau/n),z) for z,r in profile for j in range(n)]
    f=[tuple(reversed(range(n))),tuple(range(len(v)-n,len(v)))]
    for i in range(len(profile)-1): f.extend((i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j) for j in range(n))
    return part(label,v,f,m)
def bolts(x,y,z,r,count):
    for j in range(count):
        a=j*math.tau/count;xx=x+r*math.cos(a);zz=z+r*math.sin(a)
        cyl("Hex flange bolt",(xx,y,zz),(xx,y-.035,zz),.034,"Iron",6)
def gauge(x,y,z,r):
    cyl("Gauge bezel",(x,y+.04,z),(x,y,z),r,"Iron")
    cyl("Enamel dial",(x,y,z),(x,y-.015,z),r*.83,"Ivory")
    cyl("Pointer",(x,y-.025,z),(x+r*.42,y-.025,z+r*.46),.008,"Rubber",6)
def begin(name):
    global collection,parts
    collection=bpy.data.collections.new(name);bpy.context.scene.collection.children.link(collection);parts=[]
def lettering(label, p, size, material):
    font=bpy.data.curves.new("Stencil lettering","FONT");font.body=label;font.size=size
    temp=bpy.data.objects.new("Stencil layout",font);collection.objects.link(temp)
    bpy.context.view_layer.update()
    evaluated=temp.evaluated_get(bpy.context.evaluated_depsgraph_get())
    glyph=evaluated.to_mesh()
    verts=[(p[0]+v.co.x,p[1]-v.co.z,p[2]+v.co.y) for v in glyph.vertices]
    faces=[tuple(poly.vertices) for poly in glyph.polygons]
    evaluated.to_mesh_clear();bpy.data.objects.remove(temp,do_unlink=True)
    part("Screen printed "+label,verts,faces,material)
def export(name):
    # Keep editable named parts in the source, export one evaluated mesh with shared material slots.
    bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get()
    vertices=[];faces=[];indices=[];uvs=[];slots=[]
    for obj in parts:
        ev=obj.evaluated_get(dg);mesh=ev.to_mesh();base=len(vertices)
        vertices.extend(tuple(v.co) for v in mesh.vertices)
        mat=obj.data.materials[0]
        if mat not in slots:slots.append(mat)
        for poly in mesh.polygons:
            faces.append(tuple(base+v for v in poly.vertices));indices.append(slots.index(mat))
            uvs.extend(tuple(mesh.uv_layers.active.data[j].uv) for j in poly.loop_indices)
        ev.to_mesh_clear()
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vertices,[],faces);mesh.update()
    for m in slots:mesh.materials.append(m)
    for p,idx in zip(mesh.polygons,indices):p.material_index=idx
    uv=mesh.uv_layers.new(name="Surface metres");uv.data.foreach_set("uv",np.array(uvs,dtype=np.float32).ravel())
    joined=bpy.data.objects.new(name,mesh);bpy.context.scene.collection.objects.link(joined)
    bpy.ops.object.select_all(action="DESELECT");joined.select_set(True);bpy.context.view_layer.objects.active=joined
    bpy.ops.export_scene.fbx(filepath=str(ART/"Models"/(name+".fbx")),use_selection=True,object_types={"MESH"},axis_forward="-Z",axis_up="Y",apply_unit_scale=True,bake_space_transform=True,add_leaf_bones=False,bake_anim=False,path_mode="STRIP",use_triangles=True)
    mesh.calc_loop_triangles();stats[name]={"parts":len(parts),"triangles":len(mesh.loop_triangles),"sizeMetres":[round(float(max(v[i] for v in vertices)-min(v[i] for v in vertices)),3) for i in range(3)]}
    bpy.data.objects.remove(joined,do_unlink=True)
    anchor=bpy.data.objects.new(name+" source",None);collection.objects.link(anchor)
    for obj in parts:obj.parent=anchor
    ix=len(stats)-1;anchor.location=((ix%4)*9,(ix//4)*9,0)

def factory_bay():
    # Deep soldier-brick arch with shaped voussoirs and a semicircular glazed head.
    for side in (-1,1):
        x=side*1.74
        box("Stepped plinth",(x,0,.22),(.68,.65,.44),"Mortar",.035)
        box("Brick pier",(x,.02,1.8),(.46,.45,2.8),"Brick")
        for z,w in ((.51,.59),(2.76,.58),(2.91,.68)):
            box("Pier moulding",(x,-.01,z),(w,.55,.13),"Mortar")
    for j in range(17):
        a=j*math.pi/17+.009;b=(j+1)*math.pi/17-.009
        pts=[(r*math.cos(t),2.9+r*math.sin(t)) for r,t in [(1.51,a),(1.96,a),(1.96,b),(1.51,b)]]
        prism("Radial arch brick",pts,-.025,.55,"Brick" if j%4 else "Mortar")
        # Fill the spandrel outside the arch so only the glazing admits daylight.
        aa=j*math.pi/17;bb=(j+1)*math.pi/17
        xa,xb=1.96*math.cos(aa),1.96*math.cos(bb)
        prism("Arch backing",[(xb,2.9+1.96*math.sin(bb)),(xa,2.9+1.96*math.sin(aa)),(xa,4.98),(xb,4.98)],.085,.27,"Mortar",.003)
    box("Splayed sill",(0,-.06,.94),(3.5,.61,.2),"Mortar",.035)
    box("Spandrel",(0,0,.46),(3.45,.38,.84),"Brick")
    for x in (-1.48,-.74,0,.74,1.48):
        top=2.89+math.sqrt(max(0,1.5**2-x*x));box("Steel glazing bar",(x,-.065,(1.04+top)/2),(.065,.13,top-1.04),"Iron")
    for z in (1.81,2.65,2.92):box("Transom",(0,-.065,z),(3,.13,.065),"Iron")
    pts=[(1.5*math.cos(t),-.065,2.9+1.5*math.sin(t)) for t in np.linspace(0,math.pi,21)]
    pipe("Bent steel arch frame",pts,.048,"Iron")
    for x,z in [(-1.46,1.06),(-.72,1.86),(.02,1.05),(.77,1.86)]:
        prism("Retained fractured pane",[(x,z),(x+.66,z),(x+.55,z+.23),(x+.24,z+.38),(x,z+.68)],.045,.022,"Glass",.002)
    for z in (1.3,2.3):
        cyl("Drainpipe standoff",(1.99,0,z),(1.99,-.27,z),.045,"Iron")
    pipe("Fascia downpipe",[(1.99,-.24,4.42),(1.99,-.24,.48),(2.04,-.28,.36),(2.15,-.39,.28)],.08,"Oxide")
def doorway():
    for x in (-2.18,2.18):
        box("Portal post",(x,0,1.7),(.22,.46,3.4),"Iron");box("Riveted base",(x,0,.18),(.39,.56,.36),"Mortar")
        for z in (.5,1.5,2.7):cyl("Anchor rivet",(x,-.23,z),(x,-.27,z),.047,"Oxide",8)
    box("Lintel",(0,0,3.55),(4.65,.55,.35),"Iron")
    for j in range(5):box("Rolled shutter slat",(0,-.03,3.2+j*.09),(4.1,.18,.10),"Enamel")
    for x in (-2.25,2.25):box("Warning band",(x,-.24,.85),(.16,.025,.24),"Ochre")
def broken_wall():
    profile=[(-1.85,0),(1.85,0),(1.85,.92),(1.52,1.22),(1.24,1.17),(.94,1.7),(.62,1.45),(.35,2.13),(-.05,2.03),(-.31,2.48),(-.58,2.24),(-.95,2.85),(-1.85,2.85)]
    prism("Fractured concrete shear wall",profile,0,.43,"Mortar",.035)
    for x,h in [(1.48,1.21),(.75,1.62),(.14,2.07),(-.43,2.35)]:
        pipe("Bent reinforcement",[(x,0,h-.15),(x,0,h+.24),(x+.13,-.05,h+.48),(x+.24,-.13,h+.52)],.023,"Oxide",8)
    for j in range(8):
        x=rng.uniform(-1.4,1.6);w=rng.uniform(.12,.37)
        prism("Spalled masonry",[(x,0),(x+w,0),(x+w*.82,.15),(x+w*.30,.25)],rng.uniform(-.62,-.25),.22,"Brick" if j%2 else "Mortar")
def pump():
    box("Machinery base",(0,0,.12),(2.8,1.25,.24),"Mortar",.05)
    for x in (-.85,.75):box("Mounting shoe",(x,0,.35),(.55,.9,.24),"Iron")
    cyl("Electric motor",(-1.19,0,.8),(-.14,0,.8),.41,"Enamel",24)
    for j in range(10):
        a=j*math.tau/10;y=.39*math.cos(a);z=.8+.39*math.sin(a)
        cyl("Cast cooling rib",(-1.13,y,z),(-.19,y,z),.055,"Enamel",8)
    cyl("Coupling guard",(-.14,0,.8),(.46,0,.8),.24,"Ochre")
    cyl("Pump volute",(.75,.25,.84),(.75,-.3,.84),.51,"Enamel",24)
    cyl("Inspection flange",(.75,-.29,.84),(.75,-.42,.84),.38,"Iron",24);bolts(.75,-.42,.84,.31,8)
    pipe("Discharge elbow",[(.87,0,1.19),(.87,0,1.58),(.91,0,1.72),(1.05,0,1.82),(1.45,0,1.82)],.135,"Oxide")
    cyl("Outlet flange",(1.4,0,1.82),(1.48,0,1.82),.22,"Iron");gauge(.75,-.45,.84,.14)
    pipe("Discharge connection to service header",[(1.48,0,1.82),(1.55,0,1.82),(1.63,0,1.77),(1.67,0,1.68),(1.67,0,.68),(1.72,0,.57),(1.80,0,.52),(1.85,0,.52)],.135,"Oxide")
def generator():
    box("Skid",(0,0,.12),(3.15,1.28,.24),"Iron",.035)
    box("Engine block",(-.44,0,.76),(1.4,.76,.83),"Enamel",.09)
    for j in range(4):
        x=-1+j*.34
        box("Individual cylinder head",(x,0,1.23),(.28,.84,.24),"Iron",.045)
        pipe("Injector return",[(x,-.43,.83),(x,-.48,1.26),(x,-.4,1.39),(x,-.15,1.4)],.029,"Oxide")
    box("Radiator casing",(1.02,0,1),(.8,1.14,1.53),"Enamel",.07)
    box("Recessed radiator",(1.02,-.59,1),(.65,.04,1.22),"Rubber")
    for j in range(10):box("Louvre blade",(1.02,-.62,.48+j*.11),(.67,.08,.048),"Iron",.008)
    cyl("Alternator",(-1.4,0,.74),(-1.04,0,.74),.42,"Iron",24)
    pipe("Exhaust bend",[(-.9,.25,1.29),(-.9,.25,1.65),(-.83,.25,1.78),(-.65,.25,1.83),(.12,.25,1.83)],.078,"Oxide")
    cyl("Silencer",(-.6,.25,1.83),(-.04,.25,1.83),.14,"Iron");gauge(.98,-.64,1.58,.11)
    box("Generator rating plate",(1.02,-.59,.3),(.60,.025,.15),"Iron")
    lettering("E - 04",(.81,-.61,.26),.115,"Ivory")
def tank():
    lathe("Riveted pressure vessel",0,0,[(.32,.45),(.42,.91),(.65,1.17),(.86,1.23),(3.38,1.23),(3.64,1.15),(3.85,.9),(4,.4),(4.04,.07)],"Enamel",32)
    for z in (.88,2.1,3.37):ring("Rolled seam",(0,0,z),1.23,.039,"Oxide","z")
    for x in (-.78,.78):
        for y in (-.65,.65):box("Welded foot",(x,y,.25),(.2,.22,.5),"Iron")
    for x in (-.23,.23):cyl("Ladder stile",(x,-1.34,.12),(x,-1.34,3.95),.032,"Iron")
    for j in range(12):cyl("Ladder rung",(-.23,-1.35,.28+j*.30),(.23,-1.35,.28+j*.30),.023,"Oxide")
    lathe("Manway neck",0,0,[(3.95,.31),(4.16,.31),(4.16,.4),(4.24,.4)],"Iron")
def pipe_station():
    pipe("Service main",[(-1.8,0,.52),(-1.25,0,.52),(-1.09,0,.58),(-1.01,0,.75),(-1.01,0,1.84),(-.94,0,2.02),(-.75,0,2.1),(1.8,0,2.1)],.14,"Oxide")
    for x in (-.6,.27,1.4):cyl("Duct flange",(x-.055,0,2.1),(x+.055,0,2.1),.23,"Iron")
    cyl("Valve stem",(.3,0,2.1),(.3,-.39,2.1),.055,"Iron")
    ring("Cast valve wheel",(.3,-.42,2.1),.28,.035,"Ochre")
    for j in range(4):
        a=j*math.pi/2;cyl("Wheel spoke",(.3,-.42,2.1),(.3+.27*math.cos(a),-.42,2.1+.27*math.sin(a)),.019,"Ochre")
    for x in (-1.45,1.45):box("Pipe saddle foot",(x,0,.08),(.43,.47,.16),"Mortar");box("Angle support",(x,0,.28 if x<0 else 1.04),(.11,.15,.52 if x<0 else 2.08),"Iron")
def desk():
    box("Bullnose desktop",(0,0,.81),(2,.94,.10),"Timber",.035)
    for x in (-.86,.86):
        for y in (-.36,.36):box("Pressed leg",(x,y,.4),(.07,.08,.8),"Iron")
    box("Pedestal",(.62,0,.47),(.5,.76,.59),"Enamel")
    for j in range(3):
        z=.27+.18*j;box("Drawer front",(.62,-.395,z),(.45,.045,.145),"Enamel")
        pipe("Drawer pull",[(.53,-.42,z),(.53,-.47,z),(.71,-.47,z),(.71,-.42,z)],.013,"Iron",8)
    prism("CRT tapered housing",[(-.69,.97),(-.03,.97),(.02,1.46),(-.69,1.49)],.10,.42,"Rubber",.045)
    box("Curved CRT screen",(-.34,-.124,1.23),(.54,.04,.37),"Glass",.035);box("Monitor swivel",(-.34,.1,.91),(.37,.27,.11),"Iron")
    box("Keyboard",(-.25,-.28,.89),(.66,.21,.045),"Rubber")
    for row in range(3):
        for j in range(12):box("Keycap",(-.53+j*.049,-.34+row*.06,.92),(.04,.043,.013),"Ivory",.003)
def chair():
    prism("Curved seat shell",[(-.31,.45),(.31,.45),(.29,.54),(-.27,.56)],0,.53,"Timber",.03)
    box("Bent plywood backrest",(0,.23,.86),(.6,.10,.43),"Timber",.055)
    for x in (-.24,.24):
        pipe("Tubular chair frame",[(x,-.26,0),(x,-.21,.45),(x,.22,.48),(x,.28,.92)],.024,"Iron")
        cyl("Rear foot",(x,.28,0),(x,.22,.48),.026,"Iron")
def cart():
    for x in (-.42,.42):
        pipe("Dolly frame",[(x,-.45,.1),(x,.25,.14),(x,.28,1.06),(x,.21,1.18),(x,.06,1.21)],.04,"Enamel")
        cyl("Solid rubber tyre",(x-.09,.23,.21),(x+.09,.23,.21),.21,"Rubber",20)
        cyl("Axle hub",(x-.105,.23,.21),(x+.105,.23,.21),.086,"Iron")
    box("Loading toe",(0,-.12,.11),(.94,.68,.06),"Iron")
    for z in (.4,.8,1.1):box("Cross tie",(0,.23,z),(.88,.06,.08),"Enamel")
def rack():
    for x in (-1.1,1.1):
        for y in (-.44,.44):
            box("Angle upright",(x,y,1.15),(.06,.09,2.3),"Iron")
            box("Upright flange",(x+.035,y,1.15),(.07,.035,2.3),"Oxide")
    for z in (.22,1.0,1.82):
        box("Shelf deck",(0,0,z),(2.25,.94,.075),"Timber")
        for y in (-.44,.44):box("Shelf rolled lip",(0,y,z-.07),(2.28,.04,.13),"Enamel")
    cyl("Rear diagonal",(-1.1,.43,.22),(1.1,.43,2.2),.026,"Iron")
    for x,z in [(-.47,.53),(.48,.47),(.4,1.33)]:
        box("Banded packing case",(x,0,z),(.75,.68,.52),"Timber",.022)
        for dx in (-.24,.24):box("Case band",(x+dx,0,z),(.045,.69,.53),"Oxide")
def duct():
    box("Fan case",(0,0,1.1),(1.75,.5,1.75),"Enamel",.09)
    cyl("Fan well",(0,-.245,1.1),(0,-.285,1.1),.76,"Rubber",32)
    for j in range(7):
        a=j*math.tau/7
        pts=[(r*math.cos(a+d),1.1+r*math.sin(a+d)) for r,d in [(.13,0),(.64,.1),(.71,.58),(.42,.55),(.12,.28)]]
        prism("Twisted fan blade",pts,-.32,.045,"Iron")
    for r in (.25,.47,.69,.78):ring("Fan safety grille",(0,-.39,1.1),r,.014,"Oxide")
    for x in (-.64,.64):cyl("Grille strut",(x,-.40,.64),(x,-.4,1.57),.018,"Iron")
    cyl("Fan hub",(0,-.31,1.1),(0,-.42,1.1),.13,"Ochre")
def canopy():
    for x in (-2.1,2.1):
        pipe("Canopy bracket",[(x,.12,0),(x,-1.1,.72),(x,.12,.72)],.055,"Oxide")
    for j in range(24):
        x=-2.35+j*.20
        prism("Folded corrugated sheet",[(x,.72),(x+.1,.79),(x+.2,.72),(x+.2,.75),(x+.1,.82),(x,.75)],-.5,1.52,"Iron",.002)
    pipe("Half round gutter",[(-2.44,-1.28,.68),(2.44,-1.28,.68)],.08,"Oxide")
def drum():
    lathe("Rolled rim oil drum",0,0,[(0,.29),(.035,.31),(.08,.285),(.27,.292),(.29,.31),(.32,.29),(.59,.285),(.62,.31),(.65,.29),(.84,.285),(.87,.31),(.90,.305)],"Oxide")
    cyl("Bung",(.14,0,.9),(.14,0,.93),.045,"Iron",8)
def lamp():
    lathe("Spun enamel reflector",0,0,[(0,.36),(.045,.37),(.12,.28),(.21,.12),(.29,.08)],"Enamel")
    lathe("Frosted bulb",0,0,[(-.09,.025),(-.065,.095),(.04,.11),(.11,.055)],"Ivory",16)
    pipe("Drop cable",[(0,0,.28),(0,0,.62),(.04,.02,1.05)],.016,"Rubber")
def rubble():
    for j in range(11):
        x=rng.uniform(-.82,.82);y=rng.uniform(-.54,.54);w=rng.uniform(.16,.49);h=rng.uniform(.09,.26)
        prism("Fractured aggregate",[(x-w/2,.01),(x+w/2,.01),(x+w*.45,h*.55),(x,h),(x-w*.4,h*.65)],y,rng.uniform(.14,.34),"Brick" if j%3 else "Mortar")
    pipe("Torn reinforcing rod",[(-.5,.2,.02),(.12,.25,.13),(.45,.1,.34),(.61,-.02,.36)],.018,"Oxide",8)

def leaf():
    box("One metre modular masonry leaf",(0,0,.5),(1,1,1),"Brick",.008)
def column():
    box("Bearing shoe",(0,0,.12),(.62,.59,.24),"Mortar")
    box("I section web",(0,0,2.55),(.09,.34,4.8),"Oxide")
    for y in (-.17,.17):box("Flange",(0,y,2.55),(.33,.06,4.8),"Iron")
    box("Cap plate",(0,0,4.99),(.65,.6,.12),"Iron")
    for x in (-.21,.21):
        for y in (-.21,.21):cyl("Anchor nut",(x,y,.24),(x,y,.29),.043,"Oxide",6)
def deck():
    for x in (-3.95,3.95):box("End channel",(x,0,-.10),(.10,4,.20),"Oxide")
    for y in (-1.96,1.96):box("Edge channel",(0,y,-.10),(8,.08,.20),"Iron")
    for j in range(49):box("Load bearing grating bar",(-3.84+j*.16,0,-.035),(.045,3.9,.07),"Iron",.002)
    for j in range(12):box("Grate tie rod",(0,-1.76+j*.32,-.053),(7.9,.025,.038),"Oxide",.002)
def locker():
    for x in (-.44,.44):box("Folded locker side",(x,0,1),(.055,.65,2),"Enamel")
    box("Locker back",(0,.30,1),(.9,.05,2),"Enamel")
    for z in (.08,.64,1.25,1.94):box("Rolled locker shelf",(0,0,z),(.88,.63,.06),"Iron")
    # Open leaf stands away from the carcass and exposes a bent hinge.
    box("Open sheet steel door",(-.46,-.62,1),(.055,.68,1.93),"Enamel")
    for j in range(5):box("Louvres",(-.5,-.63,1.52+j*.06),(.025,.38,.025),"Iron")
    for z in (.28,1.64):cyl("Hinge knuckle",(-.45,-.32,z),(-.45,-.32,z+.15),.045,"Oxide")
def sofa():
    for x in (-1.25,1.25):
        for y in (-.46,.46):box("Exposed foot",(x,y,.13),(.14,.14,.26),"Timber")
    box("Timber spring frame",(0,0,.32),(2.9,1.18,.26),"Timber",.05)
    for j in range(3):box("Collapsed seat cushion",(-.88+j*.88,0,.51+j*.025),(.85,1,.31),"Rubber",.09)
    prism("Uneven padded back",[(-1.42,.47),(1.42,.47),(1.36,1.29),(.79,1.23),(.53,1.06),(.27,1.17),(-1.38,1.28)],.48,.28,"Enamel",.065)
    for x in (-1.42,1.42):box("Worn armrest",(x,0,.7),(.24,1.2,.54),"Enamel",.075)
def stairs():
    for i in range(12):
        y=i*.35;z=.20+i*.20
        for j in range(6):box("Open grating tread",(0,y-.16+j*.063,z-.025),(1.99,.043,.05),"Iron",.004)
        box("Tread nosing",(0,y-.19,z-.037),(2.01,.045,.075),"Ochre",.006)
    for x in (-.94,.94):pipe("Continuous stair stringer",[(x,-.19,.065),(x,4.06,2.4)],.085,"Oxide")
def switchboard():
    box("Switchgear pedestal",(0,0,.72),(1.6,.72,1.4),"Enamel",.045)
    prism("Sloped instrument desk",[(-.82,1.39),(.82,1.39),(.82,1.82),(-.82,1.82)],0,.78,"Iron",.035)
    for x in (-.48,0,.48):gauge(x,-.415,1.62,.14)
    for j in range(7):
        x=-.64+j*.21;cyl("Bakelite toggle",(x,-.37,1.26),(x,-.47,1.32),.025,"Ochre" if j==2 else "Rubber",8)
    for x in (-.4,.4):
        box("Access cover",(x,-.378,.65),(.72,.035,.9),"Enamel")
        for i in range(5):box("Cooling louvre",(x,-.41,.42+.09*i),(.52,.045,.025),"Iron")
def bench():
    box("Laminated work surface",(0,0,1),(2.8,1.05,.12),"Timber",.022)
    for x in (-1.22,1.22):
        for y in (-.42,.42):box("Angle leg",(x,y,.5),(.09,.09,1),"Iron")
    box("Lower shelf",(0,0,.24),(2.5,.85,.07),"Iron")
    box("Drawer carcass",(.85,0,.72),(.72,.81,.42),"Enamel")
    for i in range(2):pipe("Drawer pull",[(.68,-.41,.64+i*.17),(.68,-.46,.64+i*.17),(1.02,-.46,.64+i*.17),(1.02,-.41,.64+i*.17)],.014,"Iron")
    box("Bench vise foot",(-.85,-.25,1.12),(.44,.38,.1),"Enamel")
    for x in (-1,-.72):box("Vise jaw",(x,-.25,1.25),(.11,.27,.2),"Iron")
    cyl("Vise screw",(-1.19,-.25,1.19),(-.65,-.25,1.19),.04,"Iron")
    cyl("Sliding handle",(-1.16,-.45,1.19),(-1.16,-.04,1.19),.019,"Oxide")
def pallet():
    for x in (-.49,0,.49):box("Chamfered pallet runner",(x,0,.085),(.13,1.12,.17),"Timber")
    for i in range(6):box("Splintered pallet slat",(-.61+i*.24,0,.2),(.18,1.14,.065),"Timber")
    for x,w,h in [(-.34,.62,.8),(.35,.63,.55)]:
        box("Crate body",(x,0,.24+h/2),(w,.82,h),"Timber",.024)
        for y in (-.42,.42):
            for z in (.31,.18+h):box("Cleated end board",(x,y,z),(w+.02,.055,.12),"Timber")
        for dx in (-.21,.21):box("Steel case strap",(x+dx,0,.24+h/2),(.04,.87,h+.015),"Oxide",.004)
def silo():
    lathe("Tapered tank body",0,0,[(0,1.83),(.18,2),(.4,1.98),(9.7,1.98),(10,1.91),(10.4,1.5),(10.66,.48)],"Enamel",32)
    for z in (.4,2.8,5.2,7.6,9.7):ring("Welded tank band",(0,0,z),1.985,.035,"Oxide","z")
    for x in (-.28,.28):cyl("Inspection ladder",(x,-2.13,.1),(x,-2.13,10.72),.035,"Iron")
    for i in range(32):cyl("Ladder rung",(-.28,-2.13,.35+i*.32),(.28,-2.13,.35+i*.32),.024,"Oxide",8)
    for z in (2.8,4.1,5.4,6.7,8,9.3,10.6):
        pipe("Safety hoop",[(.52*math.cos(a),-2.08-.62*math.sin(a),z) for a in np.linspace(0,math.pi,13)],.023,"Iron",8)
    for dx in (-.4,0,.4):cyl("Cage vertical",(dx,-2.08-.62*math.sqrt(1-(dx/.52)**2),2.8),(dx,-2.08-.62*math.sqrt(1-(dx/.52)**2),10.6),.019,"Iron",8)
    lathe("Rooftop relief vent",0,0,[(10.64,.31),(10.97,.31),(10.97,.52),(11.17,.2)],"Oxide")
    box("Enamel tank identifier",(-.94,-1.96,6.45),(1.04,.065,.74),"Iron")
    lettering("T-02",(-1.36,-2.001,6.31),.36,"Ivory")

def tenement():
    # Two habitable storeys, a surviving upper room and a stepped, broken party wall.
    for x,w in [(-3.5,1),(-.92,.32),(.92,.32),(3.5,1)]:
        box("Masonry pier",(x,0,3.08),(w,.56,6.16),"Brick")
    for x in (-1.99,1.99):
        box("Ground window apron",(math.copysign(2.04,x),0,.49),(1.92,.56,.98),"Brick")
        for z in (3.02,5.97):
            box("Floor spandrel",(math.copysign(2.04,x),0,z),(1.92,.56,.99),"Brick")
            box("Projecting sill",(x,-.10,z+.49),(2.12,.7,.12),"Mortar")
        for z in (1.03,3.54):
            for dx in (-.91,0,.91):box("Splintered sash",(x+dx,-.13,z+.67),(.067,.11,1.34),"Timber")
            box("Remaining sash rail",(x,-.13,z+.75),(1.88,.12,.055),"Timber")
        prism("Broken boarded casement",[(x-.91,1.19),(x+.84,1.54),(x+.78,1.71),(x-.91,1.38)],-.22,.065,"Timber")
    box("Door lintel",(0,0,2.74),(1.7,.66,.28),"Mortar")
    box("Upper party wall",(0,0,4.48),(1.55,.54,3.28),"Brick")
    for z in (2.98,5.94):box("Exposed floor slab",(0,3.72,z),(7.92,7.67,.19),"Mortar")
    for side in (-1,1):
        x=side*3.86
        for z in (0,3):
            for y,length in [(1.20,1.84),(4.03,1.5),(6.825,1.45)]:
                box("Side wall pier",(x,y,z+1.5),(.28,length,3),"Brick")
            for y,length in [(2.70,1.16),(5.44,1.32)]:
                box("Side wall below sash",(x,y,z+.52),(.28,length,1.04),"Brick")
                box("Side window lintel",(x,y,z+2.72),(.28,length,.56),"Mortar")
                box("Side window stile",(x,y,z+1.74),(.09,.07,1.4),"Timber")
                box("Side window rail",(x,y,z+1.82),(.115,length,.07),"Timber")
    prism("Broken upper gable",[(-4,6.16),(4,6.16),(4,6.65),(3.18,6.65),(3.18,6.89),(2.54,6.89),(2.54,7.15),(1.94,7.15),(1.94,7.34),(1.22,7.34),(1.22,7.81),(.62,7.81),(.62,8),(-.19,8),(-.19,8.4),(-.93,8.4),(-.93,8.6),(-2.1,8.6),(-2.1,9.32),(-4,9.32)],0,.55,"Brick",.025)
    for x,z,h in [(-3.5,1.6,1.5),(-.05,4.7,1.9),(3.5,3.1,1.65),(-2.6,7.3,1.2)]:
        prism("Delaminated lime render",[(x-.39,z-h/2),(x-.08,z-h/2+.15),(x+.18,z-h/2+.09),(x+.43,z+.17),(x+.31,z+.29),(x+.38,z+h/2),(x-.42,z+h/2)],-.295,.032,"Mortar")
    for j in range(4):
        x=-1.5+j*.78
        pipe("Bent exposed floor steel",[(x,.55,6.09),(x,-.29,6.09),(x+.07,-.65,5.95),(x+.13,-.79,5.72)],.024,"Oxide",8)
    pipe("Cracked rain leader",[(3.62,-.48,6.77),(3.62,-.48,3.09),(3.55,-.53,2.91),(3.46,-.58,2.8),(3.46,-.58,.42)],.088,"Oxide")
    box("Street name plate",(-3.48,-.32,2.91),(1.05,.05,.35),"Enamel")
    lettering("IRON  ST.",(-3.93,-.35,2.86),.155,"Ivory")
    box("Interior threshold and floor",(0,3.85,.04),(7.70,7.42,.08),"Mortar")
    for z in (0,3):
        # Offset rear openings from the street windows; rooms read in silhouette.
        for x,w in [(-3.25,1.50),(0,2.2),(3.25,1.50)]:
            box("Rear masonry pier",(x,7.7,z+1.5),(w,.30,3),"Brick")
        for x in (-1.8,1.8):
            box("Rear window apron",(x,7.7,z+.60),(1.4,.30,1.20),"Brick")
            box("Rear lintel",(x,7.7,z+2.67),(1.4,.32,.66),"Mortar")
            box("Rear sash",(x,7.7,z+1.77),(.07,.12,1.14),"Timber")
        box("Room partition",(-1.05,5.55,z+1.44),(.20,3.95,2.88),"Mortar")
        box("Landing partition",(1.02,4.16,z+1.44),(3.95,.20,2.88),"Brick")
        for y in (2.1,5.7):
            box("Exposed ceiling girder",(0,y,z+2.80),(7.6,.19,.17),"Timber")
    prism("Rear roof gable",[(-4,6),(4,6),(0,7.48)],7.7,.3,"Brick")
    for side in (-1,1):
        def roof_height(x): return 7.53-.37*abs(x)
        for i in range(4):
            x0,x1=sorted((side*i*1.04,side*(i+1)*1.04))
            for j in range(3):
                # One missing sheet exposes the rafters over the top-floor slab.
                if side==1 and i==2 and j==1:continue
                y=.32+j*2.52+1.26
                prism("Weathered standing seam roof",[(x0,roof_height(x0)),(x1,roof_height(x1)),
                      (x1,roof_height(x1)+.07),(x0,roof_height(x0)+.07)],y,2.515,"Oxide")
                box("Raised roof seam",(x0,y,roof_height(x0)+.09),(.045,2.515,.10),"Oxide")
        for y in (1.4,3.6,5.7,7.45):
            cyl("Roof rafter",(0,y,7.44),(side*3.91,y,6.00),.10,"Timber",6)
    box("Chimney stack",(-2.5,5.85,7.42),(.88,.85,1.98),"Brick")
    box("Chimney coping",(-2.5,5.85,8.45),(1.02,1.0,.14),"Mortar")
def sedan():
    # Loft cross-sections along the wheelbase to shape nose, shoulders and rear quarter panels.
    profiles=[(-2.25,.70,.52,.78),(-2.05,.88,.44,.96),(-.96,.94,.42,1.02),(.95,.94,.42,1.06),(1.92,.87,.46,.98),(2.13,.73,.52,.84)]
    verts=[];faces=[]
    for y,w,low,high in profiles:
        verts.extend([(-w*.89,y,low),(-w,y,low+.16),(-w,y,high-.12),(-w*.83,y,high),(w*.83,y,high),(w,y,high-.12),(w,y,low+.16),(w*.89,y,low)])
    for j in range(len(profiles)-1):
        for i in range(8):faces.append((j*8+i,j*8+(i+1)%8,(j+1)*8+(i+1)%8,(j+1)*8+i))
    faces.extend([tuple(reversed(range(8))),tuple(range(len(verts)-8,len(verts)))])
    part("Burned pressed steel body",verts,faces,"Oxide",.024)
    for x in (-.89,.89):
        for y in (-1.33,1.35):
            cyl("Deflated tyre",(x-.12,y,.37),(x+.12,y,.37),.365,"Rubber",20)
            side=1 if x>0 else -1;cyl("Stamped wheel rim",(x+side*.12,y,.37),(x+side*.14,y,.37),.21,"Iron",16)
        pipe("Bent roof pillar",[(x,-.94,1.01),(x*.76,-.39,1.69),(x*.76,.67,1.71),(x,1.24,1.04)],.053,"Iron",8)
        cyl("Door pillar",(x,0,1),(x*.76,.12,1.7),.035,"Iron")
        box("Door handle",(x*1.049,.35,.91),(.045,.17,.045),"Iron")
    box("Dented roof skin",(0,.15,1.71),(1.39,1.13,.083),"Iron",.039)
    for y in (-.38,.68):cyl("Upper window frame",(-.68,y,1.69),(.68,y,1.69),.036,"Iron")
    for x in (-.43,.43):box("Scorched seat",(x,.1,1.08),(.55,.5,.27),"Rubber",.06)
    box("Bent bumper",(0,-2.24,.49),(1.64,.13,.13),"Iron")
    for x in (-.56,.56):box("Cracked headlamp",(x,-2.18,.73),(.31,.09,.13),"Ivory",.03)
def riser():
    pipe_station()
    pipe("Riser to overhead main",[(1.80,0,2.1),(2.10,0,2.1),(2.25,0,2.15),(2.35,0,2.32),(2.35,0,5.0)],.14,"Oxide")
    for z in (2.53,4.81):cyl("Riser collar",(2.35,0,z-.05),(2.35,0,z+.05),.21,"Iron")

for name,build in [("FoundryArch",factory_bay),("ShutterPortal",doorway),("SpalledWall",broken_wall),("LoadingCanopy",canopy),("DieselSet",generator),("CentrifugalPump",pump),("PressureReceiver",tank),("ValveHeader",pipe_station),("ExtractorFan",duct),("DispatchRack",rack),("SackTruck",cart),("ClerkDesk",desk),("PlywoodChair",chair),("OilDrum",drum),("PendantLamp",lamp),("DemolitionPile",rubble),("GratedStair",stairs),("Switchboard",switchboard),("FittersBench",bench),("FreightPallet",pallet),("YardSilo",silo)]:
    begin(name);build();export(name)
for name,build in [("MasonryLeaf",leaf),("RivetedColumn",column),("GratingDeck",deck),("OpenCabinet",locker),("TornSettee",sofa),("RuinedTenement",tenement),("BurntSaloon",sedan),("TransferRiser",riser)]:
    begin(name);build();export(name)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/"FoundryKit.blend"))
(SOURCE/"mesh_inventory.json").write_text(json.dumps({"models":[dict(name=k,**v) for k,v in stats.items()]},indent=2))
print("FOUNDRY_KIT_EXPORTED",len(stats))

