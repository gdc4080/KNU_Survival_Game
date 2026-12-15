"""Derive the foundry crawler from the textured zombie; preserve the original UVs and rig names."""
import math
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

source = Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(source / "Zombie.blend"))
rig = next(obj for obj in bpy.context.scene.objects if obj.type == 'ARMATURE')
mesh = next(obj for obj in bpy.context.scene.objects if obj.type == 'MESH')
rig.animation_data_clear()
for bone in rig.pose.bones:
    bone.matrix_basis = Matrix.Identity(4)

# Forward is -Y. A broad rib cage hangs between the long, weight-bearing forearms.
segments = {}
def segment(name, a, b):
    segments[name] = (Vector(a), Vector(b))

segment('Hips', (0,.39,.71),(0,.20,.80))
segment('Spine',(0,.20,.80),(0,-.52,1.02))
segment('Head',(0,-.52,1.02),(0,-.72,1.44))
for side, s in [('L',-1),('R',1)]:
    segment(side+'Thigh',(s*.24,.39,.75),(s*.56,.30,.40))
    segment(side+'Shin',(s*.56,.30,.40),(s*.40,.93,.17))
    segment(side+'Arm',(s*.41,-.44,.98),(s*.75,-.28,.56))
    segment(side+'Forearm',(s*.75,-.28,.56),(s*.62,-.86,.23))

for name,(a,b) in segments.items():
    bone = rig.data.bones[name]
    origin = bone.head_local.copy()
    axis = bone.tail_local - origin
    rotate = axis.rotation_difference(b-a)
    group = mesh.vertex_groups[name].index
    for v in mesh.data.vertices:
        if not any(g.group == group and g.weight > .5 for g in v.groups):
            continue
        point = rig.matrix_world.inverted() @ mesh.matrix_world @ v.co
        offset = point-origin
        along = offset.project(axis)
        girth = 1.45 if name in ('Head','Spine','Hips') else 1.24
        point = a + rotate @ (along*((b-a).length/axis.length) + (offset-along)*girth)
        v.co = mesh.matrix_world.inverted() @ rig.matrix_world @ point

bpy.context.view_layer.objects.active=rig
bpy.ops.object.mode_set(mode='EDIT')
for name,(a,b) in segments.items():
    bone=rig.data.edit_bones[name]
    bone.head=a
    bone.tail=b
bpy.ops.object.mode_set(mode='OBJECT')

def aim(name, point):
    bone=rig.pose.bones[name]
    m=bone.matrix.copy()
    delta=(bone.tail-bone.head).rotation_difference(point-bone.head)
    bone.matrix=Matrix.Translation(bone.head) @ delta.to_matrix().to_4x4() @ Matrix.Translation(-bone.head) @ m
    bpy.context.view_layer.update()

def plant(upper,lower,target,pole):
    shoulder=rig.pose.bones[upper].head.copy()
    delta=target-shoulder
    n=delta.normalized()
    a,b=[(segments[k][1]-segments[k][0]).length for k in (upper,lower)]
    d=min(a+b-.001,max(abs(a-b)+.001,delta.length))
    h=(a*a-b*b+d*d)/(2*d)
    bend=(pole-n*pole.dot(n)).normalized()
    aim(upper,shoulder+n*h+bend*math.sqrt(max(0,a*a-h*h)))
    aim(lower,shoulder+n*d)

scene=bpy.context.scene
scene.frame_start=1
scene.frame_end=25
for frame in range(1,26):
    t=(frame-1)/24
    for bone in rig.pose.bones:
        bone.matrix_basis=Matrix.Identity(4)
        bone.rotation_mode='QUATERNION'
    hips=rig.pose.bones['Hips']
    offset=Vector((.11*math.sin(t*math.tau),-.06*math.sin(2*t*math.tau),.095*math.sin(t*math.tau)**2))
    hips.location=hips.bone.matrix_local.to_3x3().inverted() @ offset
    bpy.context.view_layer.update()
    aim('Spine',segments['Spine'][1]+Vector((-.09*math.sin(t*math.tau),0,.06*math.cos(t*math.tau*2))))
    aim('Head',segments['Head'][1]+Vector((.055*math.sin(t*math.tau),-.06,0)))
    for side,s in [('L',-1),('R',1)]:
        for arm in (True,False):
            u=(t+(0 if side=='L' else .5)+(0 if arm else .5))%1
            support=.58
            if u<support:
                advance=-.27+.54*u/support
                lift=0
            else:
                f=(u-support)/(1-support)
                advance=.27*math.cos(math.pi*f)
                lift=.27*math.sin(math.pi*f)
            upper=side+('Arm' if arm else 'Thigh')
            lower=side+('Forearm' if arm else 'Shin')
            target=segments[lower][1]+Vector((s*.12*lift,advance,lift))
            plant(upper,lower,target,Vector((s,.8 if arm else -1,.25)))
    for bone in rig.pose.bones:
        bone.keyframe_insert(data_path='rotation_quaternion',frame=frame)
        bone.keyframe_insert(data_path='location',frame=frame)
rig.animation_data.action.name='CrawlerBound'
scene.frame_set(1)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(source/'Crawler.blend'))
bpy.ops.export_scene.fbx(filepath=str(source.parents[1]/'Assets/MainStage/Characters/Crawler.fbx'),
    object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,
    bake_anim_use_nla_strips=False,bake_anim_use_all_actions=False,bake_anim_simplify_factor=0)
