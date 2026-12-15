import bpy
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[2]
def make(kind):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 def mat(n,c):
  m=bpy.data.materials.new(n);m.diffuse_color=(*c,1);return m
 glove=mat('Glove',(.29,.23,.16)); sleeve=mat('Sleeve',(.16,.21,.18)); pad=mat('Pads',(.095,.105,.09))
 def coord(p):return Vector((p[0],-p[2],p[1]))
 def block(n,p,s,m):
  bpy.ops.mesh.primitive_cube_add(size=1,location=coord(p));o=bpy.context.object;o.name=n;o.dimensions=(s[0],s[2],s[1]);bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
  b=o.modifiers.new('Faceted edges','BEVEL');b.width=min(s)*.24;b.segments=1;o.data.materials.append(m)
 def link(n,a,b,r,m):
  a,b=coord(a),coord(b);bpy.ops.mesh.primitive_cone_add(vertices=8,radius1=r*1.12,radius2=r,depth=(b-a).length,location=(a+b)/2);o=bpy.context.object;o.name=n;o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();o.data.materials.append(m)
 def fingertip(n,p,r):
  bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2,radius=r,location=coord(p))
  obj=bpy.context.object;obj.name=n;obj.data.materials.append(glove)
 def cradle(n,z):
  floor=-.047 if kind=='Shotgun' else -.021
  block(n+' palm',(-.006,floor-.013,z),(.072,.033,.081),glove)
  if kind=='Rifle':
   # Loft the palm heel and thumb mound into one surface. Keep the palm origin
   # unchanged because the reload animation uses it as the wrist pivot.
   palm=bpy.context.object
   rings=[];faces=[]
   for dz,left,right,under,top in [
    (-.043,-.029,.015,-.026,-.009),(-.031,-.046,.024,-.030,-.004),
    (-.018,-.048,.029,-.029,-.002),(.001,-.041,.031,-.028,-.003),
    (.025,-.034,.030,-.026,-.004),(.040,-.024,.024,-.021,-.007)]:
    for xx,yy in [(left+.008,under),(right-.006,under),(right,under+.006),
                  (right,top-.004),(right-.006,top),(left+.010,top),
                  (left,top-.004),(left,under+.008)]:
     rings.append(coord((xx,floor+yy,z+dz))-palm.location)
   for ring in range(5):
    for j in range(8):
     k=8*ring;faces.append((k+j,k+(j+1)%8,k+8+(j+1)%8,k+8+j))
   faces.extend([tuple(reversed(range(8))),tuple(range(40,48))])
   mesh=palm.data;mesh.clear_geometry();mesh.from_pydata(rings,[],faces);mesh.update()
   import bmesh
   bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
   palm.modifiers.clear()
  block(n+' knuckle pad',(-.005,floor-.030,z),(.054,.010,.065),pad)
  for i,rise in enumerate((.045,.050,.045,.035)):
   zz=z+.030-i*.019
   a=(.014,floor-.014,zz);b=(.035,floor-.007,zz);c=(.044,floor+.015,zz+.002)
   d=(.040,floor+rise,zz+.005)
   link(n+' finger base',a,b,.0095,glove);link(n+' finger under',b,c,.009,glove)
   link(n+' fingertip',c,d,.008,glove);fingertip(n+' finger end',d,.008)
  a=(-.027,floor-.010,z-.015);b=(-.044,floor+.017,z+.007);c=(-.040,floor+.023,z+.040)
  if kind=='Rifle':
   a=(-.043,floor-.015,z-.026);b=(-.054,floor+.009,z-.018);c=(-.0484,floor+.019,z+.006)
  link(n+' thumb base',a,b,.013,glove);link(n+' thumb',b,c,.011,glove);fingertip(n+' thumb end',c,.011)
  if kind=='Rifle':
   # Round the hinge without introducing a separate animated transform.
   base=bpy.data.objects[n+' thumb base']
   fingertip('Thumb joint cap',b,.012)
   base.select_set(True);bpy.context.view_layer.objects.active=base;bpy.ops.object.join()
  wrist=(-.032,floor-.046,z-.066)
  link(n+' wrist',(-.014,floor-.018,z-.030),wrist,.029,glove)
  link(n+' jacket forearm',wrist,(-.17,-.23,z-.23),.045,sleeve)
  link(n+' cuff',wrist,(-.048,floor-.069,z-.098),.038,pad)
 def hand(n,x,y,z,left=False):
  if kind!='Pistol' and left:
   cradle(n,z);return
  side=-1 if left else 1
  pistol=kind=='Pistol'
  palm_depth=.081 if pistol else .065
  palm_z=z-.009 if pistol else z
  block(n+' palm',(x+side*.032,y,palm_z),(.037,.080,palm_depth),glove)
  if pistol and left:
   # The mirrored import makes this the stationary, screen-right hand.
   # Shape the heel and thumb web behind the raked backstrap, sharing the palm mesh.
   palm=bpy.context.object
   block('Palm heel',(x+side*.015,y-.009,z-.048),(.046,.068,.029),glove)
   heel=bpy.context.object
   heel.rotation_euler.x=.24
   link('Thumb web',(x+side*.034,y+.025,z-.027),(x-side*.012,y+.024,z-.043),.018,glove)
   web=bpy.context.object
   bpy.ops.object.select_all(action='DESELECT')
   for piece in (heel,web):
    bpy.context.view_layer.objects.active=piece
    for mod in list(piece.modifiers):bpy.ops.object.modifier_apply(modifier=mod.name)
   for piece in (palm,heel,web):piece.select_set(True)
   bpy.context.view_layer.objects.active=palm
   bpy.ops.object.join()
  block(n+' knuckle pad',(x+side*.053,y+.005,z),(.012,.059,.045),pad)
  if pistol:
   # In this FBX the authored negative-X hand is the stationary screen-right hand.
   support=not left
   for i in range(4 if support else 3):
    yy=(-.047 if support else -.050)-i*(.016 if support else .020)
    front=.020+(yy+.050)*.24+(.012 if support else 0)
    a=(side*.034,yy,z+.014);b=(side*.022,yy,front)
    c=(-side*.012,yy-.002,front+.002);d=(-side*(.031 if support else .026),yy-.004,front-.011)
    tip=(d[0],yy-.005,front-(.034 if support else .042)+.002*i)
    link(n+' finger proximal',a,b,.009,glove)
    link(n+' finger curled',b,c,.009,glove)
    link(n+' fingertip',c,d,.008,glove)
    link(n+' finger return',d,tip,.008,glove);fingertip(n+' finger end',tip,.008)
   if not support:
    a=(-.035,-.029,.001);b=(-.029,-.023,.030);c=(-.014,-.023,.045);d=(-.002,-.026,.038)
    link(n+' index base',a,b,.009,glove)
    link(n+' index bend',b,c,.008,glove)
    link(n+' trigger index',c,d,.007,glove)
  else:
   for i in range(3):
    yy=y+.015-i*.020
    link(n+' finger proximal',(x+side*.035,yy,z+.025),(x+side*.018,yy,z+.041),.010,glove)
    link(n+' finger curled',(x+side*.018,yy,z+.041),(x-side*.020,yy,z+.035),.009,glove)
   link(n+' trigger index',(x+side*.033,y+.037,z+.005),(x+side*.027,y+.037,z+.062),.009,glove)
  thumb_root=(x+side*.035,y+.037,z-.018)
  if pistol and not left:
   link(n+' thumb',thumb_root,(x-side*.012,y+.028,z-.025),.013,glove)
  else:
   # The pistol's mirrored grip places its stationary hand on authored negative X.
   # Curve around the heel first, then return forward over the support glove.
   joint=(x-side*.017,y+(.040 if pistol else .029),z-.046)
   tip=(x-side*(.040 if pistol else .029),y+(.054 if pistol else .019),
        z-(.017 if pistol else .015))
   link(n+' thumb',thumb_root,joint,.013,glove)
   link(n+' thumb distal',joint,tip,.0105,glove)
   fingertip(n+' thumb end',tip,.010)
  wrist=(x+side*.035,y-.065,z-.055)
  link(n+' wrist',(x+side*.03,y-.030,z-.018),wrist,.029,glove)
  reach=.23 if kind!='Pistol' and left else .31
  link(n+' jacket forearm',wrist,(x+side*.16,y-.20,z-reach),.045,sleeve)
  link(n+' cuff',wrist,(wrist[0]+side*.012,wrist[1]-.025,wrist[2]-.035),.038,pad)
 if kind=='Pistol':
  hand('Right',0,-.058,-.007)
  hand('Left support',-.004,-.057,-.009,True)
 else:
  hand('Right',0,-.080,-.075)
  # Support hand cups the fore-end, away from magazine and muzzle.
  hand('Left support',-.009,-.018,.215,True) if kind=='Shotgun' else hand('Left support',-.013,-.030,.186,True)
 import sys
 sys.path.insert(0,str(Path(__file__).parent))
 from glove_surface import sculpt_glove
 for prefix in ('Right','Left support'):
  sculpt_glove(prefix, kind, coord, glove)
 bpy.context.preferences.filepaths.save_version=0
 bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).with_name(kind+'Hands.blend')))
 bpy.ops.export_scene.fbx(filepath=str(root/('Assets/MainStage/'+('Resources/' if kind=='Shotgun' else 'Weapons/')+kind+'Hands.fbx')),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,bake_anim=False,use_triangles=True)
if __name__=='__main__':
 import sys
 kinds=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ['Pistol','Rifle']
 for kind in kinds:make(kind)
