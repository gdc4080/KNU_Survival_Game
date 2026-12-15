import bpy, math, os
from mathutils import Vector
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
root=os.path.abspath(os.path.join(os.path.dirname(__file__), '../..'))
out=os.path.join(root,'Assets/MainStage/Characters')
os.makedirs(out,exist_ok=True)
def mat(name,color):
 m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);m.use_nodes=True
 m.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(*color,1)
 return m
skin=mat('Ashen skin',(.35,.40,.29)); coat=mat('Faded olive',(.20,.24,.16)); pants=mat('Charcoal trousers',(.12,.14,.14)); boots=mat('Worn boots',(.075,.065,.055)); dark=mat('Eye sockets',(.055,.045,.04)); eye=mat('Clouded eyes',(.65,.67,.48)); torn=mat('Torn lining',(.33,.29,.20))
parts=[]
def shape(name,loc,scale,material,bone,kind='ico'):
 if kind=='box':
  bpy.ops.mesh.primitive_cube_add(size=1,location=loc)
 else:bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=1,location=loc)
 o=bpy.context.object;o.name=name;o.scale=scale
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 o.data.materials.append(material);g=o.vertex_groups.new(name=bone);g.add(list(range(len(o.data.vertices))),1,'REPLACE');parts.append(o);return o
def limb(name,a,b,r,material,bone):
 d=Vector(b)-Vector(a);o=shape(name,(Vector(a)+Vector(b))/2,(r,r,d.length*.65),material,bone);o.rotation_euler=d.to_track_quat('Z','Y').to_euler();return o
shape('Ragged jacket',(0,0,1.27),(.31,.18,.35),coat,'Spine')
shape('Hunched shoulders',(0,.045,1.48),(.32,.20,.19),coat,'Spine')
shape('Hips',(0,0,.95),(.24,.16,.17),pants,'Hips')
shape('Neck',(0,-.055,1.60),(.095,.10,.13),skin,'Head')
shape('Angular skull',(0,-.095,1.79),(.155,.135,.205),skin,'Head')
shape('Jaw',(0,-.15,1.68),(.115,.09,.085),skin,'Head')
shape('Nose',(0,-.237,1.79),(.038,.045,.065),skin,'Head')
shape('Mouth',(0,-.231,1.70),(.07,.012,.018),dark,'Head','box')
for side,x in [('L',-.075),('R',.075)]:
 shape('Socket '+side,(x,-.208,1.83),(.052,.027,.041),dark,'Head')
 shape('Eye '+side,(x,-.232,1.827),(.023,.012,.018),eye,'Head')
 shape('Brow '+side,(x,-.211,1.865),(.061,.033,.027),skin,'Head')
 shape('Ear '+side,(x*2.05,-.07,1.79),(.03,.04,.065),skin,'Head')
bones=[('Hips',(0,0,.90),(0,0,1.04),None),('Spine',(0,0,1.04),(0,0,1.54),'Hips'),('Head',(0,0,1.54),(0,-.08,1.93),'Spine')]
for side,s in [('L',-1),('R',1)]:
 hip=(s*.14,0,.94);knee=(s*.15,-.03,.52);ankle=(s*.16,.015,.12)
 shoulder=(s*.27,0,1.49);elbow=(s*.38,-.12,1.18);wrist=(s*.40,-.31,.99)
 bones.extend([(side+'Thigh',hip,knee,'Hips'),(side+'Shin',knee,ankle,side+'Thigh'),(side+'Arm',shoulder,elbow,'Spine'),(side+'Forearm',elbow,wrist,side+'Arm')])
 limb(side+' trouser thigh',hip,knee,.145,pants,side+'Thigh');limb(side+' trouser calf',knee,ankle,.105,pants,side+'Shin')
 shape(side+' boot',(s*.16,-.07,.09),(.12,.21,.095),boots,side+'Shin')
 limb(side+' sleeve',shoulder,elbow,.13,coat,side+'Arm')
 limb(side+' exposed forearm',elbow,wrist,.078,skin,side+'Forearm')
 shape(side+' cuff',elbow,(.105,.105,.09),torn,side+'Forearm')
 shape(side+' hand',(s*.40,-.35,.95),(.075,.09,.105),skin,side+'Forearm')
 for i in range(4):
  shape(side+' finger '+str(i),(s*.40+(i-1.5)*.031,-.383,.885),(.017,.035,.066),skin,side+'Forearm')
 shape(side+' torn hem',(s*.18,-.10,1.025),(.12,.08,.14),coat,'Spine')
shape('Chest exposed patch',(.12,-.172,1.32),(.075,.025,.11),torn,'Spine')
for z in [1.15,1.29,1.43]:shape('Jacket button',(0,-.18,z),(.015,.014,.015),boots,'Spine')
bpy.ops.object.select_all(action='DESELECT')
for o in parts:o.select_set(True)
bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();mesh=bpy.context.object;mesh.name='ZombieMesh'
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
bpy.ops.object.armature_add();rig=bpy.context.object;rig.name='ZombieRig'
bpy.ops.object.mode_set(mode='EDIT');rig.data.edit_bones.remove(rig.data.edit_bones[0])
for name,head,tail,parent in bones:
 b=rig.data.edit_bones.new(name);b.head=head;b.tail=tail
 if parent:b.parent=rig.data.edit_bones[parent]
bpy.ops.object.mode_set(mode='OBJECT');mesh.parent=rig;mod=mesh.modifiers.new('Zombie skeleton','ARMATURE');mod.object=rig
scene=bpy.context.scene;scene.render.fps=24;scene.frame_start=1;scene.frame_end=33
for f in range(1,34,2):
 phase=(f-1)/32*math.tau
 for p in rig.pose.bones:p.rotation_mode='XYZ';p.rotation_euler=(0,0,0);p.location=(0,0,0)
 rig.pose.bones['Hips'].location.y=.025*math.cos(phase*2)
 rig.pose.bones['Spine'].rotation_euler.x=.10
 rig.pose.bones['Spine'].rotation_euler.z=.045*math.sin(phase)
 rig.pose.bones['Head'].rotation_euler.z=-.07+.035*math.sin(phase)
 for side,offset in [('L',0),('R',math.pi)]:
  p=phase+offset;rig.pose.bones[side+'Thigh'].rotation_euler.x=.40*math.sin(p)
  rig.pose.bones[side+'Shin'].rotation_euler.x=-.10-.48*max(0,-math.sin(p))
  rig.pose.bones[side+'Arm'].rotation_euler.x=-.13*math.sin(p)-.14
  rig.pose.bones[side+'Forearm'].rotation_euler.x=-.1+.07*math.sin(p+.6)
 for b in rig.pose.bones:
  b.keyframe_insert(data_path='rotation_euler',frame=f);b.keyframe_insert(data_path='location',frame=f)
rig.animation_data.action.name='ZombieWalk'
scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root,'ArtSource/MainStage/Zombie.blend'))
bpy.ops.export_scene.fbx(filepath=os.path.join(out,'Zombie.fbx'),object_types={'MESH','ARMATURE'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=True,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=False,bake_anim_simplify_factor=0)
print('ZOMBIE_EXPORTED')
