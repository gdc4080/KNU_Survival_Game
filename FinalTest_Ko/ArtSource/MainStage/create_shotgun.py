import bpy, math
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
def material(n,c):
 m=bpy.data.materials.new(n);m.diffuse_color=(*c,1);return m
steel=material('Steel',(.13,.16,.18));grip=material('Furniture',(.12,.15,.12));dark=material('Recess',(.025,.03,.035));trim=material('Sight',(.4,.42,.37))
def v(p):return Vector((p[0],-p[2],p[1]))
def box(n,p,s,m):
 bpy.ops.mesh.primitive_cube_add(size=1,location=v(p));o=bpy.context.object;o.name=n;o.dimensions=(s[0],s[2],s[1]);bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);b=o.modifiers.new('Chamfer','BEVEL');b.width=min(.004,min(s)*.2);b.segments=2;o.modifiers.new('Normals','WEIGHTED_NORMAL');o.data.materials.append(m)
def tube(n,a,b,r,m):
 a,b=v(a),v(b);bpy.ops.mesh.primitive_cylinder_add(vertices=20,radius=r,depth=(b-a).length,location=(a+b)/2);o=bpy.context.object;o.name=n;o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();o.data.materials.append(m)
box('Receiver',(0,.012,.005),(.059,.080,.225),steel)
box('Stock neck',(0,-.008,-.163),(.043,.050,.115),grip)
box('Stock',(0,-.030,-.276),(.055,.089,.160),grip)
box('Recoil pad',(0,-.035,-.359),(.060,.108,.014),dark)
box('Pistol grip',(0,-.078,-.075),(.044,.112,.060),grip)
box('Guard base',(0,-.080,.007),(.015,.010,.076),steel)
box('Guard front',(0,-.058,.043),(.015,.050,.010),steel)
box('Trigger',(0,-.055,-.006),(.008,.035,.009),trim)
tube('Barrel',(0,.028,.10),(0,.028,.585),.018,steel)
tube('Magazine tube',(0,-.014,.08),(0,-.014,.52),.017,steel)
tube('Magazine cap',(0,-.014,.514),(0,-.014,.534),.020,dark)
tube('Bore',(0,.028,.585),(0,.028,.586),.013,dark)
box('Pump',(0,-.015,.235),(.074,.063,.190),grip)
for i in range(11):box('Pump groove',(0,-.015,.15+i*.016),(.076,.066,.005),dark)
for x in [-.031,.031]:box('Action bar',(x,-.018,.13),(.005,.012,.19),steel)
box('Ejection port',(.030,.018,.023),(.003,.030,.085),dark)
box('Bolt',(.032,.014,.014),(.003,.017,.058),trim)
for i in range(9):box('Top rail',(0,.058,-.06+i*.018),(.029,.010,.009),steel)
for x in [-.013,.013]:box('Rear aperture',(x,.076,-.068),(.008,.026,.014),dark)
box('Front sight',(0,.067,.545),(.006,.035,.016),trim)
box('Barrel clamp',(0,.009,.46),(.047,.074,.018),steel)
# Extend the low-poly silhouettes within the existing meshes so Unity keeps
# the same renderer names and material overrides in both views.
def blend_trim(name, rings, center=0):
 import bmesh
 obj=bpy.data.objects[name]
 bm=bmesh.new()
 bm.from_mesh(obj.data)
 prev=None
 for z,width,depth,offset in rings:
  x,y=width/2,depth/2
  ring=[bm.verts.new((u+center,w+offset,z)) for u,w in ((-x,-y),(x,-y),(x,y),(-x,y))]
  if prev is None:
   bm.faces.new(ring[::-1])
  else:
   for i in range(4):
    j=(i+1)%4
    bm.faces.new((prev[i],prev[j],ring[j],ring[i]))
  prev=ring
 bm.faces.new(prev)
 bm.to_mesh(obj.data)
 bm.free()
 obj.data.update()

blend_trim('Top rail', [(-.009,.026,.163,-.071),(-.003,.024,.161,-.071)])
blend_trim('Rear aperture', [(-.022,.040,.025,0),(-.017,.040,.025,0),(-.010,.035,.019,0)],center=.013)
blend_trim('Front sight', [(-.026,.019,.038,.004),(-.020,.019,.034,.004),(-.012,.008,.018,0)])

bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).with_name('S8Shotgun.blend')))
bpy.ops.export_scene.fbx(filepath=str(root/'Assets/MainStage/Weapons/S8Shotgun.fbx'),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,bake_anim=False,use_triangles=True)
