"""Build the F-30 viewmodel with Blender in metres. The muzzle points along +Y."""
import bpy, math
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[2]
out=root/'Assets/MainStage/Weapons/F30.fbx'
bpy.ops.wm.read_factory_settings(use_empty=True)
def mat(name, rgb):
    m=bpy.data.materials.new(name); m.diffuse_color=(*rgb,1); return m
metal=mat('Steel',(.17,.19,.21)); polymer=mat('Furniture',(.15,.19,.13)); dark=mat('Recess',(.035,.04,.045)); accent=mat('Sight',(.65,.57,.31))
def block(name,p,s,m,tilt=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=(p[0]*.85,p[1],p[2]))
    o=bpy.context.object;o.name=name;o.dimensions=(s[0]*.85,s[1],s[2])
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    mod=o.modifiers.new('Edge radius','BEVEL');mod.width=min(.005,min(s)*.18);mod.segments=2
    o.modifiers.new('Normals','WEIGHTED_NORMAL');o.rotation_euler.x=tilt;o.data.materials.append(m)
def tube(name,start,end,r,m):
    a,b=Vector(start),Vector(end);bpy.ops.mesh.primitive_cylinder_add(vertices=16,radius=r*.85,depth=(b-a).length,location=(b+a)/2)
    o=bpy.context.object;o.name=name;o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();o.data.materials.append(m)
block('Receiver',(0,0,.008),(.064,.27,.082),metal)
block('Stock',(0,-.198,.003),(.054,.19,.06),polymer)
block('Butt pad',(0,-.296,-.012),(.064,.018,.103),dark)
block('Pistol grip',(0,-.075,-.079),(.044,.059,.114),polymer,-.24)
block('Magazine well',(0,.067,-.041),(.061,.087,.042),metal)
block('Magazine upper',(0,.065,-.096),(.047,.068,.098),dark,.07)
block('Magazine lower',(0,.079,-.165),(.047,.068,.063),dark,.26)
for i in range(3):block('Magazine rib',(0,.074,-.113-i*.019),(.05,.071,.004),metal,.16)
for y,z,sy,sz in [(-.018,-.085,.079,.008),(.0165,-.058,.010,.061),(-.012,-.050,.009,.042)]:
    block('Trigger assembly',(0,y,z),(.012,sy,sz),metal)
block('Ventilated handguard',(0,.238,.018),(.072,.228,.078),polymer)
for x in (-.037,.037):
    for i in range(6):block('Vent slot',(x,.155+i*.032,.027),(.003,.019,.014),dark)
tube('Barrel',(0,.33,.017),(0,.48,.017),.014,metal)
tube('Muzzle device',(0,.46,.017),(0,.512,.017),.02,metal)
tube('Bore',(0,.512,.017),(0,.513,.017),.009,dark)
block('Rail base',(0,.106,.0535),(.029,.450,.015),metal)
# Keep the teeth between the sight mounts, with a raised spine above the handguard.
for i in range(19):
    block('Accessory rail',(0,-.069+i*.0203,.0635),(.031,.012,.009),metal)
block('Rear sight base',(0,-.095,.061),(.043,.025,.012),dark)
block('Front sight base',(0,.322,.061),(.026,.021,.012),dark)
for x in (-.014,.014):block('Rear aperture',(x,-.095,.077),(.008,.015,.028),dark)
block('Front sight',(0,.322,.075),(.006,.014,.034),accent)
block('Bolt carrier',(.033,.005,.018),(.007,.094,.023),dark)
block('Charging handle',(.044,-.073,.032),(.038,.014,.016),metal)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).with_name('F30.blend')))
bpy.ops.export_scene.fbx(filepath=str(out),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,add_leaf_bones=False,bake_anim=False,use_triangles=True)

