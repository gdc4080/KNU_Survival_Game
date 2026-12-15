import bpy,json,os
from mathutils import Vector
root=os.path.abspath(os.path.join(os.path.dirname(__file__),'../..'))
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
rows=[]
for b in rig.data.bones:
 d=rig.matrix_world.to_3x3() @ (b.tail_local-b.head_local)
 rows.append(dict(name=b.name,parent=b.parent.name if b.parent else '',length=d.length))
path=os.path.join(root,'Assets/MainStage/Resources/ZombieSkeleton.json')
os.makedirs(os.path.dirname(path),exist_ok=True)
with open(path,'w') as f: json.dump(dict(bones=rows),f,indent=2)
