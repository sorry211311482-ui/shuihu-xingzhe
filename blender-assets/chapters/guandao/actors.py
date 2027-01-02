import bpy as b,os
from mathutils import Vector as V
from math import *
b.ops.wm.read_factory_settings(use_empty=True)
b.ops.import_scene.fbx(filepath=os.path.abspath('unity-prototype/Assets/_Project/Models/Yanggu/WuSong.fbx'))
s=b.context.scene
arm=next(o for o in s.objects if o.type=='ARMATURE')
body=next(o for o in s.objects if 'Body' in o.name)
import bmesh
b.context.preferences.filepaths.save_version=0
def tint(n,c):
 m=b.data.materials.new(n);m.diffuse_color=tuple((k/255)**2.2 for k in bytes.fromhex(c))+(1,);m.use_nodes=True
 bs=m.node_tree.nodes['Principled BSDF'];bs.inputs[0].default_value=m.diffuse_color;bs.inputs['Roughness'].default_value=.84
 return m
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
for o in list(s.objects):
 if o.name.startswith(('Coiled','Knot core','Flax','Aged','Hemp sling','Stopper','Hemp collar','Band tails')):
  b.data.objects.remove(o,do_unlink=True)
for o in s.objects:
 if o.type=='MESH':
  for m in o.data.materials:
   if 'Linen' in m.name:m.diffuse_color=(.19,.115,.054,1)
body.name='Outlaw'
straw=tint('RiceStraw','B4864E');black=tint('Pitch','372C23');red=tint('BloodRust','973628');brass=tint('Stud','CD9853');hide=tint('OxHide','59342A')
band('Hat',[(1.72,.1,.11,.10,0),(1.643,.325,.325,.1,.019),(1.658,.33,.33,.10,.019),(1.825,.074,.074,.10,.005),(1.833,.001,.001,.10,0)],straw)
for k in range(9):
 r=.327-.03*k;z=1.658+.0196*k
 band('HatRing',[(z-.004,r+.006,r+.006,.1,.057*r),(z+.005,r-.003,r-.003,.1,.057*r)],black if k in (0,7) else straw)
band('Mask',[(1.45,.097,.111,.078,0),(1.512,.102,.128,.088,-.015),(1.568,.098,.135,.091,.006),(1.61,.09,.135,.096,0)],black)
band('MaskFold',[(1.545,.099,.134,.09,.017),(1.556,.101,.135,.09,.017),(1.565,.098,.133,.09,.017)],hide)
band('Mantle',[(1.341,.278,.207,.107,0),(1.408,.295,.19,.108,.013),(1.484,.192,.16,.11,.012),(1.516,.119,.13,.106,0)],red,'Spine2')
for k in range(3):
 r=.29-k*.03;z=1.39+k*.034
 band('MantleFold',[(z,r,.20-.013*k,.108,.015),(z+.023,r-.004,.196-.013*k,.108,.015)],hide if k==0 else red,'Spine2')
for k in range(3):
 vs=[];fs=[]
 for j in range(3):
  for i in range(19):
   a=-2.55+i*.28
   r=.145-.009*j
   vs.append((.226+.042*k+r*cos(a),.112+.157*sin(a),1.343-.05*k+j*.035+.026*cos(a+pi)))
   l=len(vs)-1
   if i and j:fs.append((l-20,l-19,l,l-1))
 make('MantlePlate',vs,fs,hide if k!=1 else black,'LeftArm')
 make('MantleTrim',vs[:38],fs[:18],brass,'LeftArm').location.z=-.007
def tube(n,pts,radii,m):
 vs=[];fs=[];N=8
 for i,p in enumerate(pts):
  t=(V(pts[min(i+1,len(pts)-1)])-V(pts[max(0,i-1)])).normalized();u=t.cross(V((0,1,0))).normalized();v=t.cross(u)
  for j in range(N):
   a=j*2*pi/N;vs.append(V(p)+radii[i]*(cos(a)*u+sin(a)*v))
   k=i*N+j;l=i*N+(j+1)%N
   if i:fs.append((k-N,l-N,l,k))
 make(n,vs,fs,m)
def G(d,r):return exp(-(d/r)**2)
for v in body.data.vertices:
 x,y,z=body.matrix_world@v.co
 if z>1.465 and abs(x)<.127:
  x*=1+.245*G(z-1.552,.066)
  y-=.005*G(z-1.57,.06)*G(y,.047)
  v.co=body.matrix_world.inverted()@V((x,y,z))
for sign in [-1,1]:
 tube('Brow',[(sign*.009,-.013,1.654),(sign*.028,-.017,1.665),(sign*.054,-.008,1.667),(sign*.071,.015,1.66)],[.003,.006,.004,.001],black)
 for i in range(5):
  z=1.58-.002*i
  tube('MantleStache',[(sign*.003,-.019,z),(sign*.017,-.022,z-.001),(sign*.028,-.016,z-.004),(sign*.041,-.009,z-.013),(sign*.047,-.005,z-.023-.003*i)],[.001,.004,.004,.003,.0003],black)
 for i in range(16):
  a=i/15
  x=.003+i*.0048;y=-.017+.063*a**2;z=1.539+.065*a**3
  tube('MantleBeard',[(sign*x,y+.006,z),(sign*x,y-.003,z-.022),(sign*x*.91,y,z-.041),(sign*x*.75,y+.006,z-.085+.041*a+.004*sin(i*6))],[.001,.006,.006,.0004],black)
band('Headscarf',[(1.674,.098,.115,.089,.008),(1.681,.104,.12,.09,.009),(1.707,.104,.119,.094,.005),(1.724,.098,.115,.096,.006)],red)
band('Headwrap',[(1.716,.103,.119,.096,.007),(1.738,.095,.101,.099,0),(1.759,.091,.095,.099,.006),(1.783,.047,.067,.099,.006),(1.79,.001,.001,.099,0)],black)
for o in s.objects:
 if o.name.startswith('Mask'):
  for v in o.data.vertices:
   x,y,z=v.co
   a=atan2(y-.091,x)
   v.co.x*=.925+.034*sin(11*a+z*23)
   v.co.y+=.006*sin(4*a+z*44)+.003*sin(11*a)
   v.co.z+=.013*sin(3*a)*G(z-1.61,.018)-.074*G(a+pi/2,.62)*G(z-1.45,.026)

for bone in ['Head','Spine2','LeftArm']:assert arm.data.bones.get('mixamorig:'+bone)
# Combine skin batches, preserving the three switchable silhouettes.
for prefix in ['Hat','Mask','Mantle','Garment']:
 b.ops.object.select_all(action='DESELECT')
 obs=[o for o in s.objects if o.type=='MESH' and o!=body and (o.name.startswith(prefix) if prefix!='Garment' else not o.name.startswith(('Hat','Mask','Mantle')))]
 for o in obs:o.select_set(True)
 b.context.view_layer.objects.active=obs[0]
 if len(obs)>1:b.ops.object.join()
 obs[0].name=prefix
b.ops.wm.save_as_mainfile(filepath=os.path.abspath('Road/Raider.blend'))
b.ops.export_scene.fbx(filepath=os.path.abspath('unity-prototype/Assets/_Project/Models/Guandao/Raider.fbx'),object_types={'MESH','ARMATURE'},apply_scale_options='FBX_SCALE_UNITS',add_leaf_bones=False,bake_anim=False,use_mesh_modifiers=False,path_mode='STRIP')
