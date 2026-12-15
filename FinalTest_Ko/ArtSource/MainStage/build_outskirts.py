"""Build the non-playable industrial district in metre units with Blender."""
import bpy
import math
import random
from pathlib import Path
from mathutils import Vector, Matrix

home = Path(__file__).resolve().parents[2]
rng = random.Random(8194)
bpy.ops.wm.read_factory_settings(use_empty=True)
palette = {"Brick": (.35,.15,.09), "Slab": (.24,.26,.23), "Iron": (.12,.15,.15),
           "Oxide": (.31,.16,.09), "Mortar": (.39,.37,.31), "Enamel": (.16,.26,.23),
           "Rubber": (.09,.10,.09), "Timber": (.25,.20,.13)}
materials = {}
for name, color in palette.items():
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color,1)
    materials[name] = mat
vertices, faces, slots = [], [], []
origin = Vector((0,0,0))
angle = 0

def frame(x,y,a=0):
    global origin,angle
    origin,angle = Vector((x,y,0)),a

def solid(points, polygons, mat):
    base=len(vertices)
    rot=Matrix.Rotation(angle,3,'Z')
    vertices.extend(origin+rot@Vector(p) for p in points)
    faces.extend(tuple(base+i for i in poly) for poly in polygons)
    slots.extend([mat]*len(polygons))

cube_faces=[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
def box(pos,size,mat,rotation=None):
    points=[]
    for z in [-.5,.5]:
        for x,y in [(-.5,-.5),(.5,-.5),(.5,.5),(-.5,.5)]:
            v=Vector((x*size[0],y*size[1],z*size[2]))
            points.append(Vector(pos)+(rotation@v if rotation else v))
    solid(points,cube_faces,mat)

def rod(a,b,r,mat,n=10,r2=None):
    a,b=Vector(a),Vector(b)
    rot=(b-a).to_track_quat('Z','Y').to_matrix()
    pts=[p+rot@Vector((radius*math.cos(i*math.tau/n),radius*math.sin(i*math.tau/n),0))
         for p,radius in [(a,r),(b,r if r2 is None else r2)] for i in range(n)]
    solid(pts,[tuple(reversed(range(n))),tuple(range(n,n*2))]+
          [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],mat)

def ruin(x,y,a,bays,levels):
    frame(x,y,a)
    w=bays*3.3
    for depth in [-3.8,3.8]:
        for i in range(bays):
            floors=levels-rng.choice([0,0,0,1,1,2])
            xx=i*3.3-w/2
            for j in range(max(1,floors)):
                h=3*j
                box((xx+.39,depth,h+1.5),(.78,.48,3),"Brick")
                box((xx+2.04,depth,h+.48),(2.52,.48,.96),"Brick")
                box((xx+2.04,depth,h+2.82),(2.52,.52,.36),"Mortar")
                if rng.random()<.42: box((xx+2.0,depth,h+1.82),(.06,.10,1.72),"Iron")
            for k in range(rng.randrange(1,4)):
                box((xx+.39,depth,floors*3+.10+k*.19),(.72-.12*k,.45,.19),"Brick")
    for j in range(1,levels):
        for i in range(bays):
            xx=(i+.5)*3.3-w/2
            if rng.random()<.68: box((xx,0,j*3-.16),(3.27,7.15,.28),"Slab")
    for xx in [-w/2+.38,w/2-.38]:
        box((xx,0,2.9),(.65,7.16,5.8),"Brick")
    for i in range(14):
        xx=rng.uniform(-w/2,w/2)
        box((xx,rng.uniform(-6,6),.18),(rng.uniform(.45,1.9),.62,.4),"Brick" if i%2 else "Slab",
            Matrix.Rotation(rng.uniform(-.5,.5),3,'Y'))

# Each side has a service road, shoulder, parallel mains and a different roofline.
for side in range(4):
    a=side*math.pi/2
    def place(x,y):
        v=Matrix.Rotation(a,3,'Z')@Vector((x,y,0))
        return v.x,v.y
    frame(*place(0,0),a)
    # Trapezoidal sectors meet edge to edge around the playable footprint.
    solid([(-31.9,31.9,-.12),(31.9,31.9,-.12),(132,132,-.12),(-132,132,-.12)],[(0,1,2,3)],"Slab")
    box((0,41,-.05),(81,6.5,.09),"Rubber")
    for x in range(-38,40,8):
        box((x,41,.006),(2.8,.12,.018),"Mortar")
    for x in [-33,-18,0,18,33]:
        box((x,47,3),(.48,.55,6),"Iron")
        box((x,47,5.8),(1.65,1.5,.25),"Oxide")
    for y,r in [(46.7,.37),(47.6,.23)]:
        rod((-37,y,6.28),(37,y,6.28),r,"Enamel",14)
        for x in range(-34,37,6): rod((x,y,6.28),(x+.14,y,6.28),r+.07,"Oxide",14)
    for x in [-35,-13,18,39]:
        ruin(*place(x,rng.uniform(54,67)),a+rng.uniform(-.13,.13),rng.randint(3,5),rng.randint(3,5))
    for x in [-62,-30,4,35,66]:
        ruin(*place(x,rng.uniform(83,103)),a+rng.uniform(-.3,.3),rng.randint(4,7),rng.randint(4,7))
    frame(*place(0,0),a)
    for x in [-48,9,17]:
        y=rng.uniform(69,78); h=rng.uniform(9,15); r=rng.uniform(2.6,4.1)
        rod((x,y,0),(x,y,h),r,"Enamel",22)
        rod((x,y,h),(x,y,h+1),r,"Oxide",22,.45)
        for z in [1,h*.5,h-.3]: rod((x,y,z),(x,y,z+.16),r+.08,"Iron",22)
    for x in [-21,25]:
        y=rng.uniform(73,86); h=rng.uniform(20,31)
        rod((x,y,0),(x,y,h),2,"Brick",18,1.06)
        for z in [h*.65,h*.84,h-.5]:
            r=2-.94*z/h+.07
            rod((x,y,z),(x,y,z+.35),r,"Oxide",18)
    # Buckled conveyor truss with triangular bracing.
    for x in range(-30,0,3):
        z=8+(x+30)*.13
        for y in [70,72]:
            for dz in [0,1.65]: rod((x,y,z+dz),(x+3,y,z+.39+dz),.12,"Iron",6)
            rod((x,y,z),(x+3,y,z+2.04),.09,"Oxide",6)
        if x%9==0:
            for y in [70,72]: rod((x,y,0),(x,y,z),.18,"Iron",6)
    for i in range(40):
        x=rng.uniform(-35,35);y=rng.uniform(35.6,38)
        box((x,y,.16),(rng.uniform(.4,1.5),rng.uniform(.35,.8),rng.uniform(.28,.55)),
            rng.choice(["Brick","Slab","Timber"]),Matrix.Rotation(rng.uniform(-1,1),3,'Z'))

# Infill along the service streets. Keep the corners occupied as well as the
# bays between tenements, with clear lanes between the loading yards.
for side in range(4):
    a=side*math.pi/2
    for i,(x,y) in enumerate([(-48,51),(-25,54),(2,53),(28,52),(50,56),(-55,74),(51,77)]):
        cx,cy=place(x,y)
        frame(cx,cy,a+rng.uniform(-.19,.19))
        if (i+side)%3==0:
            # Corrugated rail freight boxes with inset doors and locking bars.
            for k in range(2+(i%2)):
                xx,yy,zz=(k%2)*2.7,0,(k//2)*2.46
                finish=rng.choice(["Enamel","Oxide","Iron"])
                box((xx,yy,zz+1.22),(2.48,6.1,2.44),finish)
                for j in range(14):
                    for sign in (-1,1):box((xx+sign*1.25,-2.9+j*.45,zz+1.22),(.08,.10,2.32),finish)
                for dx in (-.79,.79):rod((xx+dx,-3.09,zz+.12),(xx+dx,-3.09,zz+2.32),.045,"Iron",6)
        else:
            # Open-sided workshops with pitched sheet roofs, masonry plinths and broken bays.
            box((0,2.9,1.7),(8.6,.36,3.4),"Brick")
            for xx in [-4,0,4]:
                for yy in [-2.8,2.8]:
                    box((xx,yy,1.74),(.19,.19,3.48),"Iron")
                rod((xx,-2.8,3.45),(xx,0,4.49),.11,"Oxide",6)
                rod((xx,0,4.49),(xx,2.8,3.45),.11,"Oxide",6)
            for xx in [-3.36,-1.68,0,1.68,3.36]:
                for sign in [-1,1]:
                    if xx==3.36 and sign==-1:continue
                    box((xx,sign*1.52,4),(1.66,3.24,.13),"Oxide",
                        Matrix.Rotation(-sign*.35,3,'X'))
            for j in range(3):
                rod((-2+j*1.04,-.45,.51),(-2+j*1.04,2.2,.51),.48,"Enamel",12)
        for j in range(6):
            xx=rng.uniform(-5,5); yy=rng.uniform(-5,-3.4)
            box((xx,yy,.31),(rng.uniform(.5,2.1),.54,.62),"Mortar",
                Matrix.Rotation(rng.uniform(-.32,.32),3,'Y'))
    # Scrub and skeletal trees reclaim the verge.
    for j in range(28):
        xx,yy=place(rng.uniform(-48,48),rng.uniform(44,49))
        frame(xx,yy,a)
        h=rng.uniform(.8,3.8)
        rod((0,0,0),(.19,.08,h),.09,"Timber",5,.025)
        for k in range(4):
            rod((.12,.05,h*(.32+.13*k)),(rng.uniform(-.95,.95),rng.uniform(-.8,.8),h*(.68+.12*k)),.044,"Timber",5,.009)

# A continuous, irregular spoil ridge rises before the background floor ends.
# Shared ring vertices close the diagonal views without a flat vertical backdrop.
frame(0,0)
rings=[]
count=128
for i in range(count):
    t=math.tau*i/count
    dx,dy=math.cos(t),math.sin(t)
    m=max(abs(dx),abs(dy))
    crest=9+3.4*math.sin(5*t+.5)+2.2*math.cos(11*t)+rng.uniform(-1,1)
    rings.append([(dx*r/m,dy*r/m,h) for r,h in [
        (102+rng.uniform(-3,3),-.24),(110+rng.uniform(-2,2),crest*.38),
        (122+rng.uniform(-3,3),crest),(133+rng.uniform(-2,2),crest*.6),(143,-1)]])
for i in range(count):
    for k in range(4):
        row,nxt=rings[i],rings[(i+1)%count]
        solid([row[k],row[k+1],nxt[k+1],nxt[k]],[(0,1,2),(0,2,3)],
              "Slab" if k!=1 or i%11 else "Mortar")

mesh=bpy.data.meshes.new("Foundry outskirts")
mesh.from_pydata(vertices,[],faces); mesh.update()
obj=bpy.data.objects.new("Foundry outskirts",mesh)
bpy.context.collection.objects.link(obj)
names=list(materials)
for mat in materials.values(): mesh.materials.append(mat)
uv=mesh.uv_layers.new(name="Metre tiling")
for poly,slot in zip(mesh.polygons,slots):
    poly.material_index=names.index(slot)
    normal=poly.normal
    axis=max(range(3),key=lambda i:abs(normal[i]))
    a,b=[(1,2),(0,2),(0,1)][axis]
    for li in poly.loop_indices:
        v=vertices[mesh.loops[li].vertex_index]
        uv.data[li].uv=(v[a]/2.5,v[b]/2.5)
bpy.context.view_layer.objects.active=obj
obj.select_set(True)
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).with_name("FoundryOutskirts.blend")))
bpy.ops.export_scene.fbx(filepath=str(home/"Assets/Art/MainStage/Models/FoundryOutskirts.fbx"),use_selection=True,
                          axis_forward='-Z',axis_up='Y',bake_space_transform=True,add_leaf_bones=False)
