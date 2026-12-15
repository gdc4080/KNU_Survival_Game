"""Author mottled low-poly zombie surface maps and keep Blender materials editable."""
import bpy, os, math
from mathutils import noise, Vector
root=os.path.abspath(os.path.join(os.path.dirname(__file__),'../..'))
bpy.ops.wm.open_mainfile(filepath=os.path.join(root,'ArtSource/MainStage/Zombie.blend'))
out=os.path.join(root,'Assets/MainStage/Characters')
palette={
 'Ashen skin':((.19,.29,.10),(.48,.61,.29)),
 'Faded olive':((.085,.12,.055),(.29,.35,.16)),
 'Charcoal trousers':((.065,.085,.06),(.19,.23,.15)),
 'Worn boots':((.045,.035,.025),(.16,.13,.085)),
 'Torn lining':((.18,.16,.07),(.41,.39,.20)),
 'Eye sockets':((.025,.035,.015),(.07,.09,.035)),
 'Clouded eyes':((.62,.67,.33),(.82,.85,.57))}
for name,(lo,hi) in palette.items():
 size=256;pixels=[]
 for y in range(size):
  for x in range(size):
   u=x/size;v=y/size
   p=Vector((math.cos(u*math.tau),math.sin(u*math.tau),v*3))
   broad=noise.noise_vector(p*3.2)[0]*.5+.5
   fine=noise.noise_vector(p*29)[1]*.5+.5
   t=max(0,min(1,.18+broad*.72+(fine-.5)*.22))
   if name=='Ashen skin':
    # Sparse dark pores and irregular unhealthy patches, without painted lighting.
    t*=.70 if fine<.24 else 1
   elif name in ('Faded olive','Charcoal trousers'):
    t*=.87 if (x%4==0 or y%4==0) else 1
   pixels.extend([lo[i]+(hi[i]-lo[i])*t for i in range(3)]+[1])
 image=bpy.data.images.new(name+' surface',width=size,height=size)
 image.pixels=pixels;image.filepath_raw=os.path.join(out,name.replace(' ','_')+'_Albedo.png');image.file_format='PNG';image.save()
 mat=bpy.data.materials.get(name);mat.use_nodes=True
 bsdf=mat.node_tree.nodes.get('Principled BSDF');bsdf.inputs['Roughness'].default_value=.9
 tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=image
 mat.node_tree.links.new(tex.outputs['Color'],bsdf.inputs['Base Color'])
 mat.diffuse_color=(*hi,1)
for obj in bpy.data.objects:
 if obj.type=='MESH':print('UV_LAYERS',obj.name,len(obj.data.uv_layers))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root,'ArtSource/MainStage/Zombie.blend'))
print('ZOMBIE_TEXTURES_SAVED')
