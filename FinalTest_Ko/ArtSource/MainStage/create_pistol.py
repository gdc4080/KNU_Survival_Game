"""Aster P9: bevelled graphite slide, bronze barrel, textured polymer frame."""
import bpy, math
from pathlib import Path
from mathutils import Vector, Matrix
root=Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
def mat(n,c):
 m=bpy.data.materials.new(n);m.diffuse_color=(*c,1);return m
steel=mat('Graphite',(.11,.14,.17)); polymer=mat('Polymer',(.055,.065,.065)); bronze=mat('Bronze',(.4,.27,.12)); dark=mat('Recess',(.016,.02,.023)); edge=mat('Edge',(.25,.29,.31)); dot=mat('SightDot',(.65,.87,.68))
def v(p):return Vector((p[0],-p[2],p[1]))
bpy.ops.object.empty_add();slide=bpy.context.object;slide.name='SlideAssembly'
parent=None
def box(n,p,s,m,bevel=.002):
 bpy.ops.mesh.primitive_cube_add(size=1,location=v(p));o=bpy.context.object;o.name=n;o.dimensions=(s[0],s[2],s[1]);bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 if bevel:
  b=o.modifiers.new('Machined chamfer','BEVEL');b.width=min(bevel,min(s)*.35);b.segments=3
  o.modifiers.new('Weighted normals','WEIGHTED_NORMAL')
 o.data.materials.append(m);o.parent=parent;return o
def tube(n,a,b,r,m):
 a,b=v(a),v(b);bpy.ops.mesh.primitive_cylinder_add(vertices=24,radius=r,depth=(b-a).length,location=(a+b)/2);o=bpy.context.object;o.name=n;o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();o.data.materials.append(m);o.parent=parent;return o
def shell(name, outline, material, bevel, centre=0):
 # Extrude a side silhouette with varying widths for the palm swell and shoulder.
 mesh=bpy.data.meshes.new(name)
 count=len(outline)
 verts=[v((centre+side*width,height,depth)) for side in (-1,1) for depth,height,width in outline]
 faces=[tuple(reversed(range(count))),tuple(range(count,2*count))]
 faces.extend((i,(i+1)%count,(i+1)%count+count,i+count) for i in range(count))
 mesh.from_pydata(verts,[],faces);mesh.update()
 import bmesh
 bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
 o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o);o.parent=parent
 o.data.materials.append(material)
 edge_round=o.modifiers.new('Rounded silhouette','BEVEL');edge_round.width=bevel;edge_round.segments=3
 o.modifiers.new('Face normals','WEIGHTED_NORMAL')
 return o
g=box('Ergonomic grip',(0,-.055,-.017),(.040,.108,.049),polymer,.007)
box('Flared magazine shoe',(0,-.109,-.017),(.042,.009,.050),polymer,.0015)
mag=box('Pistol magazine body',(0,-.061,-.017),(.029,.094,.036),steel,.0015)

# Open trigger guard with angled leading edge.
box('Guard base',(0,-.044,.0345),(.012,.010,.091),polymer,.003)
box('Guard nose',(0,-.027,.078),(.014,.039,.012),polymer,.002)
tube('Curved trigger',(0,-.007,.045),(0,-.027,.035),.004,bronze)
tube('Trigger tip',(0,-.027,.035),(0,-.033,.042),.004,bronze)
box('Accessory rail',(0,-.016,.134),(.034,.006,.084),polymer)
box('Rail slot',(0,-.0195,.140),(.035,.002,.006),dark,.0005)
for side in [-1,1]:
 box('Grip inset',(side*.0205,-.061,-.018),(.002,.068,.036),dark,.001)
 for row in range(8):
  for col in range(4):box('Grip stipple',(side*.022,-.088+row*.007,-.033+col*.009),(.0018,.003,.004),polymer,.0005)
 box('Slide release',(side*.024,-.001,-.003),(.006,.009,.025),steel)
 tube('Frame pin',(side*.022,-.007,.017),(side*.025,-.007,.017),.003,edge)
# Stationary barrel visible through the slide opening.
tube('Bronze barrel',(0,.035,.07),(0,.035,.184),.0095,steel)
tube('Bore',(0,.035,.184),(0,.035,.185),.0064,dark)
parent=slide
# Side rails and bridges form a genuine open ejection port.
for side in [-1,1]:
 shell('Slide side',[(-.0355,.022,.0055),(-.030,.015,.006),(.174,.015,.006),
                     (.1835,.020,.006),(.1835,.050,.006),(.178,.055,.006),
                     (-.029,.055,.006),(-.0355,.049,.0055)],steel,.0018,side*.016)
box('Slide rear roof',(0,.052,.003),(.037,.014,.077),steel,.003)
box('Slide front roof',(0,.052,.137),(.037,.014,.093),steel,.003)
box('Breech block',(0,.038,.065),(.022,.019,.038),steel,.002)
box('Muzzle face lower',(0,.020,.181),(.033,.010,.005),steel,.001)
box('Muzzle face upper',(0,.051,.181),(.033,.010,.005),steel,.001)
box('Rear plate',(0,.032,-.037),(.031,.031,.004),dark,.002)
for side in [-1,1]:
 for z in [-.023,-.015,-.007,.001,.125,.134,.143,.152,.161]:
  box('Angled serration',(side*.0223,.036,z),(.002,.027,.003),dark,.0006)
for x in [-.013,.013]:
 box('Rear sight',(x,.066,-.018),(.009,.015,.014),dark)
 box('Rear sight dot',(x,.068,-.026),(.003,.003,.001),dot,.0004)
box('Front sight',(0,.065,.167),(.006,.014,.011),dark)
box('Front sight dot',(0,.068,.1605),(.003,.004,.001),dot,.0004)
# Small serial plate on the top, legible at close range.
bpy.ops.object.text_add(location=v((0,.060,.110)));o=bpy.context.object;o.name='P9 engraving';o.data.body='P9';o.data.size=.009;o.data.align_x='CENTER';o.rotation_euler=(0,0,math.pi);o.data.extrude=.00008;o.data.materials.append(edge);o.parent=slide
bpy.ops.object.convert(target='MESH')
# Pose the complete viewmodel grip around its centre, including its surface details.
pivot=v((0,-.055,-.017))
tilt=Matrix.Rotation(math.radians(14),3,'X')
# Blender +Y is the rear. Register the upper back corner to the slide backplate.
rear=bpy.data.objects['Rear plate']
rear_plane=rear.location.y+max(vertex.co.y for vertex in rear.data.vertices)
upper_back=max((vertex.co for vertex in g.data.vertices if vertex.co.z>0),key=lambda point:point.y)
grip_shift=Vector((0,rear_plane-(pivot+tilt @ upper_back).y,0))
# Widen the side silhouette towards the fingers, keeping the backstrap registered.
grip_depth_scale=1.20
backstrap_y=pivot.y+.0245
for obj in bpy.data.objects:
 if obj.name.startswith(('Ergonomic grip','Flared magazine shoe','Pistol magazine body','Grip inset','Grip stipple')):
  if obj.name.startswith(('Flared magazine shoe','Grip inset','Grip stipple')):
   obj.location.y=backstrap_y+(obj.location.y-backstrap_y)*grip_depth_scale
   obj.scale.y*=grip_depth_scale
  obj.location=pivot+tilt @ (obj.location-pivot)+grip_shift
  obj.rotation_euler.rotate(tilt)
 elif obj.name.startswith('Beavertail'):
  obj.location.y=rear_plane-max(vertex.co.y for vertex in obj.data.vertices)
bpy.context.view_layer.update()
rear_error=abs((g.matrix_world @ upper_back).y-rear_plane)
assert rear_error < .0001, rear_error
print(f'Upper grip to slide rear offset: {rear_error*1000:.3f} mm')
# Continue the same outside surface down the grip, eliminating the intersecting boxes.
def grip_corner(front,top):
 local_y=.0245-(.049*grip_depth_scale if front else 0)
 point=g.matrix_world @ Vector((0,local_y,(1 if top else -1)*.054))
 return (-point.y,point.z,.020)
heel=grip_corner(False,False)
toe=grip_corner(True,False)
front=grip_corner(True,True)
back=grip_corner(False,True)
parent=None
shell('Sculpted frame',[
 heel,toe,(front[0]-.007,-.037,.020),(front[0]-.004,-.025,.0205),
 (front[0]+.001,-.018,.021),(front[0]+.012,-.013,.021),
 (.081,-.013,.021),(.166,-.013,.020),(.179,-.007,.019),
 (.179,.012,.020),(.174,.017,.021),(-rear_plane+.004,.017,.021),
 (-rear_plane,.012,.0205),(-rear_plane,.004,.020),back,
 (back[0]-.002,-.028,.0195)
],polymer,.0025)
bpy.data.objects.remove(g,do_unlink=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).with_name('AsterP9.blend')))
bpy.ops.export_scene.fbx(filepath=str(root/'Assets/MainStage/Weapons/AsterP9.fbx'),object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,bake_anim=False,use_triangles=True)
