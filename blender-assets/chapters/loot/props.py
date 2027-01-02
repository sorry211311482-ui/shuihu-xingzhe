import bpy as b,bmesh,random,os
from mathutils import Vector as V
from math import *
b.ops.wm.read_factory_settings(use_empty=True)
s=b.context.scene
R=random.Random(42).uniform
mats={}
def mat(col):
 if col not in mats:
  m=b.data.materials.new(col);m.diffuse_color=tuple((x/255)**2.2 for x in bytes.fromhex(col))+(1,);m.use_nodes=True;m.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value=m.diffuse_color;mats[col]=m
 return mats[col]
wood='603F31'; red='D44322'; ivory='FFE5AC'; ink='242934'; gold='EF923A'
def shape(n,p,d,c,k=0,q=None):
 a=bmesh.new()
 if k==0:bmesh.ops.create_cube(a,size=1)
 elif k==1:bmesh.ops.create_icosphere(a,subdivisions=2,radius=.5)
 else:bmesh.ops.create_cone(a,cap_ends=True,segments=10,radius1=.5,radius2=.04 if k==2 else .5,depth=1)
 me=b.data.meshes.new(n);a.to_mesh(me);a.free();o=b.data.objects.new(n,me);g.objects.link(o);o.location=p;o.scale=d;me.materials.append(mat(c))
 if q:o.rotation_euler=q.to_euler()
 return o
def line(n,p,t,w,c,k=3):
 v=V(t)-V(p);return shape(n,(V(t)+V(p))/2,(w,w,v.length),c,k,v.to_track_quat('Z','Y'))
def group(n):
 global g
 g=b.data.collections.new(n);s.collection.children.link(g)
def export(n):
 for o in list(b.context.selected_objects):o.select_set(False)
 for o in g.objects:o.select_set(True)
 b.context.view_layer.update()
 assert b.ops.export_scene.fbx(filepath=os.path.abspath(n+'.fbx'),use_selection=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,bake_anim=False,add_leaf_bones=False)=={'FINISHED'}
brass='CB9148';leather='733B28';dark='36232A';steel='849CA9';edge='E2ECEE';cord='A32C1C'
def mesh(n,vs,fs,cs,ids):
 m=b.data.meshes.new(n);m.from_pydata(vs,[],fs)
 for c in cs:m.materials.append(mat(c))
 for f,i in zip(m.polygons,ids):f.material_index=i
 o=b.data.objects.new(n,m);g.objects.link(o)
def ring(z,r,h,c,inner=.003,lift=0):
 v=[];f=[];N=32
 for i in range(N):
  a=2*pi*i/N
  for w,k in [(r,-1),(r,1),(r-inner,1),(r-inner,-1)]:v.append((w*cos(a),w*sin(a),z+h*k/2+lift*cos(a)**4*(k+1)/2))
 for i in range(N):
  for j in range(4):
   t=(j+1)%4;p=i*4;q=(i+1)%N*4;f.append((p+j,q+j,q+t,p+t))
 mesh('Band',v,f,[c],[0]*len(f))
def finish(n,p,angle):
 for m in mats.values():
  bs=m.node_tree.nodes['Principled BSDF'].inputs
  if m.name in [brass,edge,steel]:
   bs['Metallic'].default_value=.74;bs['Roughness'].default_value=.3
 for o in g.objects:o.select_set(True)
 b.context.view_layer.objects.active=next(iter(g.objects))
 b.ops.object.join();o=b.context.object;o.name=n
 b.ops.object.transform_apply(location=True,rotation=True,scale=True)
 b.ops.object.origin_set(type='ORIGIN_CURSOR')
 export(n)
 b.ops.export_scene.gltf(filepath=os.path.abspath(n+'.glb'),use_selection=True)
 o.location=p;o.rotation_euler=angle;o.select_set(False)
group('Dao')
shape('Grip',(0,0,0),(.033,.03,.166),dark,3)
for i in range(15):
 ring(-.07+i*.01,.0175,.008,cord if i%4 else dark)
for z in [-.085,.08]:ring(z,.02,.016,brass,.016)
shape('Pommel',(0,0,-.099),(.043,.036,.019),brass,3)
shape('Guard',(0,0,.094),(.085,.059,.009),brass,3)
shape('Collar',(0,0,.109),(.044,.019,.023),brass)
v=[];f=[];ids=[]
for i,(z,x,w) in enumerate([(.117,0,.042),(.28,0,.044),(.43,-.007,.054),(.49,-.014,.055),(.53,-.023,.042),(.57,-.041,.014),(.584,-.051,.001)]):
 for a,y in [(-.5,-.004),(.21,-.003),(.5,0),(.21,.003),(-.5,.004)]:v.append((x+w*a,y*min(1,w/.02),z))
 if i:
  for j in range(5):
   a=5*(i-1);k=(j+1)%5;f.append((a+j,a+k,a+5+k,a+5+j));ids.append(int(j in (1,2)))
mesh('Edge',v,f+[(4,3,2,1,0),(30,31,32,33,34)],[steel,edge],ids+[0,1])
finish('ShortDao',(0,.085,.032),(pi/2,0,1.38))
group('Cuff')
ring(0,.051,.181,leather,.006)
for z in [-.083,0,.083]:
 ring(z,.054,.018,dark)
 for a in [-.008,.008]:ring(z+a,.055,.002,brass)
 for i in range(10):
  t=i*pi/5;shape('Stud',(.054*cos(t),.054*sin(t),z),(.008,)*3,brass,1)
for i in range(12):
 t=i*pi/6
 for z in [-.041,.041]:
  shape('Plate',(.051*cos(t),.051*sin(t),z),(.006,.020,.058),dark if i%2 else leather).rotation_euler.z=t
finish('Bracer',(.288,-.115,.057),(1.57,0,1.1))
group('Silver')
ring(.015,.033,.021,steel,.008,.025)
shape('Silver',(0,0,.02),(.061,.061,.046),edge,1)
shape('Foot',(0,0,.005),(.06,.06,.01),steel,3)
for o in g.objects:o.location.x*=1.65;o.scale.x*=1.65
finish('Silver',(.052,-.07,.002),(0,0,.3))
group('Display')
shape('Slate',(.15,0,-.012),(3,3,.02),'24313C')
s.render.engine='CYCLES';s.cycles.samples=12;s.world=b.data.worlds.new('Sky');s.world.use_nodes=True;s.world.node_tree.nodes['Background'].inputs[0].default_value=(.52,.61,.75,1)
for p,e,c in [((-.3,-.4,.65),10,(1,.79,.58)),((.54,.4,.35),8,(.63,.8,1))]:
 b.ops.object.light_add(type='AREA',location=p);a=b.context.object;a.data.energy=e;a.data.size=.48;a.data.color=c;a.rotation_euler=(V((.2,0,0))-V(p)).to_track_quat('-Z','Y').to_euler()
b.ops.object.camera_add(location=(.21,-.56,.95));a=s.camera=b.context.object;a.rotation_euler=(V((.22,.029,0))-a.location).to_track_quat('-Z','Y').to_euler();a.data.type='ORTHO';a.data.ortho_scale=.81
s.render.resolution_x=1100;s.render.resolution_y=600;s.render.filepath=os.path.abspath('Loot.png')
b.ops.wm.save_as_mainfile(filepath=os.path.abspath('Loot.blend'))
b.ops.render.render(write_still=True)
for n in ['ShortDao','Bracer','Silver']:
 for ext in ['fbx','glb']:
  b.ops.wm.read_factory_settings(use_empty=True)
  (b.ops.import_scene.fbx if ext=='fbx' else b.ops.import_scene.gltf)(filepath=os.path.abspath(n+'.'+ext))
  o,=b.context.scene.objects
  print(n,ext,list(o.dimensions));assert o.location.length<.001 and abs(max(o.dimensions)-dict(ShortDao=.693,Bracer=.184,Silver=.109)[n])<.005
