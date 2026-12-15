# Reuse the original low-poly body proportions and construction primitives.
from pathlib import Path
base=Path(__file__).with_name("build_zombie.py").read_text()
exec(base[:base.index("skin=mat")]+base[base.index("parts=[]"):base.index("shape('Ragged")])
out=Path(out)/"Survivors"
out.mkdir(exist_ok=True)
def color(name,h):
 return mat(name+"_"+h,tuple((v/255)**2.2 for v in bytes.fromhex(h)))
leather=color("Leather","503931")
dark=color("Dark","251F22")
gold=color("Brass","DFAB59")
cream=color("Canvas","EEE1BD")
denim=color("Denim","384859")
def human(index,name,tone,hue,trim,hairColor):
 pose=index%3
 groups={}
 def mark(tag):groups[tag]=len(parts)
 parts.clear()
 skin=color(name+"Skin",tone)
 coat=color(name+"Coat",hue)
 scarf=color(name+"Trim",trim)
 hair=color(name+"Hair",hairColor)
 def ball(n,p,r,m):
  bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2,radius=1,location=p)
  o=bpy.context.object;o.name=n;o.scale=r;o.data.materials.append(m);parts.append(o);return o
 def box(n,p,r,m):return shape(n,p,r,m,"Spine","box")
 def tube(n,a,b,r,e,m):
  v=Vector(b)-Vector(a)
  bpy.ops.mesh.primitive_cone_add(vertices=10,radius1=r,radius2=e,depth=v.length,location=(Vector(a)+Vector(b))/2)
  o=bpy.context.object;o.name=n;o.rotation_euler=v.to_track_quat('Z','Y').to_euler();o.data.materials.append(m);parts.append(o)
 def band(n,x,y,z,r,h,m,depth=1):
  tube(n,(x,y,z-h/2),(x,y,z+h/2),r,r,m);parts[-1].scale.y=depth
 shape("Hips",(0,0,.95),(.24,.16,.17),denim,"Hips")
 for side,s in [('L',-1),('R',1)]:
  hip=(s*.14,0,.94);knee=(s*.15,-.03,.52);ankle=(s*.16,.015,.12)
  tube("Jeans",hip,knee,.122,.094,denim)
  ball("Knee",knee,(.096,.106,.105),denim)
  tube("Jeans",knee,ankle,.095,.072,denim)
  band("Boot",ankle[0],.015,.17,.096,.21,leather)
  ball("Toe",(s*.16,-.065,.089),(.107,.186,.086),leather)
  box("Sole",(s*.16,-.059,.025),(.195,.336,.05),dark)
  box("Cargo pocket",(s*.237,-.025,.74),(.052,.146,.16),denim)
 mark("Torso")
 tube("Jacket",(0,0,.94),(0,0,1.49),.236,.292,coat);parts[-1].scale.y=.65
 ball("Shoulders",(0,0,1.48),(.308,.19,.14),coat)
 band("Belt",0,0,1,.251,.075,leather,.68)
 box("Buckle",(0,-.171,1),(.11,.028,.061),gold)
 limb("Zip",(0,-.153,1.03),(0,-.187,1.495),.009,cream,"Spine")
 for s in [-1,1]:
  box("Breast pocket",(s*.134,-.15,1.36),(.121,.047,.131),coat)
  box("Flap",(s*.134,-.179,1.40),(.126,.018,.04),scarf)
  ball("Button",(s*.134,-.193,1.4),(.012,.009,.012),gold)
 for s in [-1,1]:
  mark("Arm"+str(s))
  shoulder=(s*.27,0,1.49)
  elbow=(s*.335,-.115,1.195)
  wrist=(s*.31,-.216,.938)
  if (pose==0 and s==1) or (pose==2 and s==-1):
   elbow=(s*.42,-.20,1.39);wrist=(s*.36,-.44,1.63)
  elif pose==1:
   wrist=(s*.05,-.285,1.31 if s==1 else 1.2)
  ball("Shoulder",shoulder,(.12,.125,.123),coat)
  tube("Upper sleeve",shoulder,elbow,.12,.089,coat)
  ball("Fold",elbow,(.092,.095,.097),coat)
  tube("Sleeve",elbow,wrist,.094,.068,coat)
  v=(Vector(wrist)-Vector(elbow)).normalized()
  tube("Cuff",Vector(wrist)-v*.055,Vector(wrist)+v*.006,.076,.073,scarf)
  palm=Vector(wrist)+v*.058
  ball("Hand",palm,(.064,.047,.078),skin)
  for k in range(4):
   a=palm+Vector(((k-1.5)*.026,0,0))+v*.03
   limb("Finger",a,a+v*(.088-.009*abs(1.5-k)),.018,skin,"Hand")
  ball("Thumb",palm+Vector((-s*.052,-.014,0)),(.029,.032,.055),skin)
 mark("Collar")
 band("Neck",0,-.045,1.6,.087,.2,skin)
 band("Scarf",0,-.03,1.575,.172,.098,scarf,.93)
 band("Collar",0,-.04,1.62,.148,.058,scarf)
 mark("Head")
 ball("Face",(0,-.095,1.79),(.154,.144,.19),skin)
 ball("Jaw",(0,-.135,1.709),(.116,.095,.089),skin)
 shape("Nose",(0,-.237,1.777),(.031,.039,.047),skin,"Head")
 box("Mouth",(0,-.23,1.709),(.066,.012,.009),leather)
 for s in [-1,1]:
  ball("Ear",(s*.15,-.087,1.784),(.029,.034,.049),skin)
  ball("Eye",(s*.059,-.224,1.809),(.029,.012,.014),cream)
  ball("Pupil",(s*.057,-.235,1.81),(.012,.008,.014),dark)
  limb("Brow",(s*.029,-.231,1.847),(s*.092,-.215,1.836),.012,hair,"Head")
  ball("Sideburn",(s*.132,-.125,1.853),(.026,.063,.064),hair)
 ball("Hair",(0,-.071,1.898),(.169,.166,.122),hair)
 if index==3:
  ball("Ponytail",(0,.08,1.78),(.09,.10,.22),hair)
 elif index==4:
  band("Headband",0,-.075,1.899,.17,.045,scarf)
 elif pose==0:
  ball("Beanie",(0,-.08,1.944),(.179,.175,.139),scarf)
  band("Knit brim",0,-.08,1.907,.183,.07,scarf)
  ball("Beard",(0,-.145,1.672),(.11,.092,.062),hair)
 elif pose==1:
  ball("Bun",(0,.088,1.936),(.103,.107,.11),hair)
  for s in [-1,1]:ball("Locks",(s*.137,-.04,1.748),(.05,.116,.176),hair)
 else:
  ball("Cap",(0,-.086,1.937),(.18,.168,.102),coat)
  ball("Visor",(0,-.221,1.9),(.175,.137,.019),coat)
  box("Cap badge",(0,-.248,1.948),(.071,.022,.05),gold)
 groups["End"]=len(parts)
 def combine(tag,items,pivot,parent=None):
  bpy.ops.object.select_all(action='DESELECT')
  for part in items:part.select_set(True)
  bpy.context.view_layer.objects.active=items[0]
  bpy.ops.object.join()
  part=bpy.context.object
  part.name=name+"_"+tag
  part.data.name=part.name
  bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
  part.data.transform(Matrix.Translation(-Vector(pivot)))
  part.location=pivot
  if parent:
   part.parent=parent
   part.location=Vector(pivot)-parent.location
  return part
 def span(a,b):return parts[groups[a]:groups[b]]
 body=combine("Body",span("Torso","Arm-1")+span("Collar","Head"),(0,0,1.01))
 combine("Head",span("Head","End"),(0,-.04,1.61),body)
 combine("Left",span("Arm-1","Arm1"),(-.27,0,1.49),body)
 combine("Right",span("Arm1","Collar"),(.27,0,1.49),body)
 basepart=combine("Base",parts[:groups["Torso"]],(0,0,0))
 body.parent=basepart
 basepart.location.x=(index-3)*1.36
from mathutils import Matrix
human(0,"Mechanic","D59972","315B75","CB6433","513729")
human(1,"Medic","E6B18C","AC4538","E8CF98","3B2929")
human(2,"Foreman","A56949","CE893B","39534C","392A24")
human(3,"Guide","CE906E","4F735D","EEC66D","2E1F18")
human(4,"Driver","8F573B","564563","C99769","211E21")
human(5,"Scout","E6B28D","49777F","B44B31","794B30")
human(6,"Keeper","BF7956","8F4832","424F65","A49787")
bpy.ops.object.select_all(action='SELECT')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root,"ArtSource/MainStage/ShelterGroup.blend"))
bpy.ops.export_scene.fbx(filepath=str(out/"ShelterGroup.fbx"),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_anim=False)

