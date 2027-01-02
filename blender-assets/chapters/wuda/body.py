import bpy as b,os
from mathutils import Vector as V
from math import *
b.ops.wm.read_factory_settings(use_empty=True)
b.ops.import_scene.fbx(filepath=os.path.abspath('unity-prototype/Assets/_Project/Models/Yanggu/WuSong.fbx'))
s=b.context.scene
arm=next(o for o in s.objects if o.type=='ARMATURE')
body=next(o for o in s.objects if 'Body' in o.name)
print('BONES',len(arm.data.bones),[x.name for x in arm.data.bones if 'ead' in x.name],body.name,len(body.data.vertices),body.matrix_world)
pts=[body.matrix_world@v.co for v in body.data.vertices]
for i in range(150,179):
 a=[p for p in pts if i<=100*p.z<i+1 and abs(p.x)<.1]
 if a:print(i,*[round(min(p.y for p in a if lo<=abs(p.x)<hi),4) if any(lo<=abs(p.x)<hi for p in a) else '-' for lo,hi in [(0,.01),(.01,.025),(.025,.045),(.045,.06),(.06,.10)]])
print([o.name for o in s.objects if o.type=='MESH'][:42])
# Dedicated character, from the project's MPFB bind skeleton.
import bmesh
b.context.preferences.filepaths.save_version=0
def tint(n,c):
 m=b.data.materials.new(n);m.diffuse_color=tuple((k/255)**2.2 for k in bytes.fromhex(c))+(1,);m.use_nodes=True
 bs=m.node_tree.nodes['Principled BSDF'];bs.inputs[0].default_value=m.diffuse_color;bs.inputs['Roughness'].default_value=.84
 return m
indigo=tint('Indigo','384958');border=tint('Hem','667680');flax=tint('Hemp','BF9863');old=tint('Patch','997047');beard=tint('Whisker','332522');gray=tint('Grey','735D4B')
def G(x,w):return exp(-(x/w)**2)
for o in list(s.objects):
 if o.type!='MESH':continue
 if o.name.startswith(('Coiled','Knot core','Band','Flax','Aged','Hemp','Sash end','Sash knot','Stopper','Swept hair','Temple lock')):
  b.data.objects.remove(o,do_unlink=True);continue
 M=o.matrix_world;I=M.inverted()
 for v in o.data.vertices:
  x,y,z=M@v.co
  if z>1.46 and abs(x)<.165:
   x*=1+.225*G(z-1.568,.064)+.052*G(z-1.66,.095)
   y-=.009*G(z-1.576,.042)*G(abs(x)-.051,.031)*G(y,.054)
   if z<1.61 and y<.026:
    z+=.003*G(z-1.558,.011)*G(abs(x)-.025,.012)
    x*=1+.11*G(z-1.59,.018)*G(x,.019)
   z-=.010*G(z-1.523,.049)
  if .78<z<1.38 and abs(x)<.27:
   f=G(z-1.089,.18)*G(x,.26)
   x*=1+.144*f;y=.108+(y-.108)*(1+.23*f)
  v.co=I@V((x,y,z))
 o.data.update()
body.name='WuDaFace'
body.shape_key_add(name='Basis')
talk=body.shape_key_add(name='Speak')
for v in talk.data:
 x,y,z=body.matrix_world@v.co
 if 1.46<z<1.56 and abs(x)<.07 and y<.058:
  v.co.z-=.009*G(x,.034)*G(z-1.545,.026)*min(1,max(0,(1.556-z)*280))
def make(n,points,faces,m,bone='Head',uv=None):
 me=b.data.meshes.new(n);me.from_pydata(points,[],faces);me.materials.append(m);me.update()
 o=b.data.objects.new(n,me);s.collection.objects.link(o)
 for p in me.polygons:p.use_smooth=True
 if uv:
  layer=me.uv_layers.new()
  for l in me.loops:layer.data[l.index].uv=uv[l.vertex_index]
 group=o.vertex_groups.new(name='mixamorig:'+bone);group.add(list(range(len(points))),1,'REPLACE')
 o.modifiers.new('Skin','ARMATURE').object=arm
 return o
def band(n,profiles,m,bone='Head',rn=64):
 vs=[];fs=[];uv=[]
 for i,(z,w,d,dy,tilt) in enumerate(profiles):
  for j in range(rn):
   a=j*2*pi/rn
   vs.append((w*cos(a),dy+d*sin(a),z+tilt*cos(a)+.002*sin(a*3+i*.6)))
   uv.append((j/rn,i/(len(profiles)-1)))
   u=i*rn+j;v=i*rn+(j+1)%rn
   if i:fs.append((u-rn,v-rn,v,u))
 make(n,vs,fs,m,bone,uv)
band('Wrapped cotton',[(1.641,.086,.096,.095,.006),(1.668,.099,.113,.093,.004),(1.688,.105,.118,.092,-.003),(1.718,.103,.111,.099,.003),(1.75,.092,.092,.105,.008),(1.77,.064,.073,.106,.006),(1.781,.034,.043,.11,0),(1.784,.0004,.0004,.11,0)],indigo)
for j in range(4):
 z=1.669+.011*j
 band('Fold',[(z,.103,.116,.094,.006-j*.004),(z+.004,.106,.119,.094,.006-j*.004),(z+.014,.102,.116,.094,.006-j*.004)],indigo if j!=1 else border)
def tube(n,pts,radii,m):
 vs=[];fs=[];N=8
 for i,p in enumerate(pts):
  t=(V(pts[min(i+1,len(pts)-1)])-V(pts[max(0,i-1)])).normalized();u=t.cross(V((0,1,0))).normalized();v=t.cross(u)
  for j in range(N):
   a=j*2*pi/N;vs.append(V(p)+radii[i]*(cos(a)*u+sin(a)*v))
   k=i*N+j;l=i*N+(j+1)%N
   if i:fs.append((k-N,l-N,l,k))
 make(n,vs,fs,m)
for side in [-1,1]:
 tube('Sideburn',[(side*.082,.057,1.704),(side*.082,.05,1.647),(side*.086,.044,1.604),(side*.083,.046,1.579)],[.011,.014,.009,.001],beard)
 for i in range(6):
  z=1.579-.0016*i
  tube('Moustache',[(side*.002,-.017,z),(side*.012,-.020,z-.001),(side*.025,-.017,z-.005),(side*.036,-.012,z-.011),(side*.042,-.006,z-.017-.001*i)],[.001,.0026,.003,.002,.00021],beard if i!=4 else gray)
 for i in range(7):
  x=.003*i
  tube('Goatee',[(side*x,-.009,1.525),(side*x,-.014,1.515),(side*x*.73,-.009,1.488+i*.0018)],[.001,.003,.00025],beard if i!=5 else gray)
 tube('Brow',[(side*.011,-.015,1.663),(side*.031,-.016,1.666),(side*.049,-.01,1.664),(side*.065,.003,1.656)],[.002,.004,.003,.0003],beard)
 tube('Tie',[(.003,.198,1.69),(side*.028,.226,1.673),(side*.061,.214,1.61),(side*.069,.205,1.55+side*.027)],[.021,.025,.02,.009],indigo)
# curved apron and needlework
def fabric(n,u0,u1,v0,v1,c,off):
 pts=[];fs=[];uv=[];W=36
 for j in range(21):
  v=v0+(v1-v0)*j/20
  for i in range(W+1):
   u=u0+(u1-u0)*i/W
   a=u*1.12
   pts.append(((.263-.039*v)*sin(a),.102-(.26-.047*v)*cos(a)+(.005+.005*(1-v))*sin(19*u+v*2)-off,.591+.503*v+.012*sin(7*u)*(1-v)))
   uv.append(((u+1)/2,v))
   k=len(pts)-1
   if i and j:fs.append((k-W-2,k-W-1,k,k-1))
 make(n,pts,fs,c,'Hips',uv)
fabric('Baker apron',-1,1,0,1,flax,0)
fabric('Woven edge',-1,1,.046,.063,old,.001)
fabric('Mended patch',.48,.84,.18,.36,old,.002)
band('Waistband',[(1.002,.222,.216,.109,.011),(1.012,.228,.219,.108,.013),(1.088,.217,.211,.11,.008),(1.11,.21,.188,.11,.005)],old,'Hips')
for o in s.objects:
 if o.type=='MESH' and o!=body:
  for slot in o.material_slots:
   if slot.material and slot.material.name.endswith('Linen'):print('CLOTH',o.name)
print('BUDGET',sum(len(o.data.vertices) for o in s.objects if o.type=='MESH'),sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in s.objects if o.type=='MESH'))
b.ops.wm.save_as_mainfile(filepath=os.path.abspath('WuDa/WuDa.blend'))
b.ops.export_scene.fbx(filepath=os.path.abspath('unity-prototype/Assets/_Project/Models/Yanggu/WuDa.fbx'),object_types={'MESH','ARMATURE'},apply_scale_options='FBX_SCALE_UNITS',add_leaf_bones=False,bake_anim=False,use_mesh_modifiers=False,path_mode='STRIP')
