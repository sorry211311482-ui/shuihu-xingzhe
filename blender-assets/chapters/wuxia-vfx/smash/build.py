import bpy as b,os,random
from math import *
from mathutils import Vector as V, Euler
b.ops.wm.read_factory_settings(use_empty=True)
b.context.preferences.filepaths.save_version=0
random.seed(137)
R=random.uniform;C=random.choice
s=b.context.scene
D='unity-prototype/Assets/_Project/Resources/Wuxia/'
wood='67452F';dark='412D25';light='A27648';iron='343639';gold='C5934D';red='A33722';ivory='EBD092'
data={};mats={}
def mesh(name,pts,faces,c):
 v,f,slots=data.setdefault(name,([],[],[]));k=len(v);v.extend(pts)
 f.extend([tuple(k+i for i in face) for face in faces]);slots.extend([c]*len(faces))
def box(p,d,c=wood,e=(0,0,0),n='Frame'):
 M=Euler(e).to_matrix()
 mesh(n,[V(p)+M@V((x*d[0]/2,y*d[1]/2,z*d[2]/2)) for z in [-1,1] for x,y in [(-1,-1),(1,-1),(1,1),(-1,1)]],[(3,2,1,0),(4,5,6,7)]+[(i,(i+1)%4,4+(i+1)%4,i+4) for i in range(4)],c)
def rod(p,q,r,c=wood,t=None,n='Frame',N=8):
 w=V(q)-V(p);M=w.to_track_quat('Z','Y')
 mesh(n,[V(P)+M@V((a*cos(i*tau/N),a*sin(i*tau/N),0)) for P,a in [(p,r),(q,r if t==None else t)] for i in range(N)],[tuple(reversed(range(N))),tuple(range(N,2*N))]+[(i,(i+1)%N,N+(i+1)%N,i+N) for i in range(N)],c)
def save(name):
 b.ops.object.select_all(action='DESELECT')
 for n,(v,f,slots) in data.items():
  me=b.data.meshes.new(n);me.from_pydata(v,[],f);me.update()
  o=b.data.objects.new(n,me);s.collection.objects.link(o);o.select_set(True)
  keys=list(dict.fromkeys(slots))
  for c in keys:
   if c not in mats:
    m=b.data.materials.new('GD_'+c);m.diffuse_color=tuple((x/255)**2.2 for x in bytes.fromhex(c))+(1,);m.use_nodes=True;m.node_tree.nodes['Principled BSDF'].inputs[0].default_value=m.diffuse_color;mats[c]=m
   me.materials.append(mats[c])
  uv=me.uv_layers.new()
  for face,c in zip(me.polygons,slots):
   face.material_index=keys.index(c)
   a=max(range(3),key=lambda i:abs(face.normal[i]))
   for j in face.loop_indices:
    p=me.vertices[me.loops[j].vertex_index].co
    uv.data[j].uv=(p[(a+1)%3]*.45,p[(a+2)%3]*.45)
  if True:
   p=sum(v,V())/len(v);o.location=p
   for x in me.vertices:x.co-=p
 b.context.view_layer.update()
 b.ops.export_scene.fbx(filepath=os.path.abspath(D+name+'.fbx'),use_selection=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,bake_anim=False,add_leaf_bones=False)
 data.clear()
import bmesh
for i in range(5):
 x=(i-2)*.142
 cuts=[R(.23,.49) for k in range(6)]
 for top in (0,1):
  pts=[]
  for k in range(6):
   for z in ([cuts[k],.71] if top else [0,cuts[k]]):
    pts.extend([V((x+side*.069,(k-2.5)*.14,z)) for side in (-1,1)])
  faces=[(0,1,3,2),(20,22,23,21)]
  for j in range(0,20,4):
   for u,w in [(0,2),(2,3),(3,1),(1,0)]:faces.append((j+u,j+w,j+w+4,j+u+4))
  mesh('Split%d%d'%(i,top),pts,faces,C([wood,light,'89542B']))
for i in [-1,1]:
 for j in [-1,1]:box((0,i*.364,.36+j*.28),(.76,.045,.089),dark,n='Beam%d%d'%(i,j))
 box((0,i*.375,.355),(.94,.048,.09),wood,(0,.72,0),'Beam'+str(i))
for i in range(4):box((R(-.28,.28),R(-.3,.3),.44),(.015,.019,R(.15,.35)), 'C28B50',n='Chip'+str(i))
save('CrateBits')
profile=[(0,.145),(.06,.173),(.28,.25),(.43,.22),(.48,.119),(.54,.121),(.55,.149),(.59,.149)]
off=[[R(-.15,.15) for i in range(8)] for j in profile]
for i in range(8):
 for band,(a,z) in enumerate([(0,2),(2,4),(4,7)]):
  pts=[];faces=[]
  for k in range(a,z+1):
   for h in range(4):
    theta=(i+h/3)*tau/8+off[k][i]*(1-h/3)+off[k][(i+1)%8]*h/3
    y,r=profile[k]
    if k in (2,4):y+=.029*sin(3*theta+k)
    for radius in (r,r-.019):pts.append(V((radius*cos(theta),radius*sin(theta),y)))
  for j in range(z-a):
   for h in range(3):
    p=8*j+h*2
    faces.extend([(p,p+2,p+10,p+8),(p+1,p+9,p+11,p+3)])
   for h in (0,6):
    p=8*j+h;faces.append((p,p+1,p+9,p+8))
  for j in (0,z-a):
   for h in range(3):
    p=8*j+h*2;faces.append((p,p+2,p+3,p+1))
  mesh('Shard%d%d'%(i,band),pts,faces[:6*(z-a)],['663726','542F23',dark][band])
  key='Shard%d%d'%(i,band)
  data[key]=(pts,faces,[('BD7B52' if j>=8*(z-a) or j%8>=6 else '915232' if j%2 else ['663726','542F23',dark][band]) for j in range(len(faces))])
save('JarBits')
for o in b.context.scene.objects:
 bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
 assert all(e.is_manifold for e in bm.edges) and bm.calc_volume()>0
 bm.to_mesh(o.data);bm.free()
for name in ['Crate','Jar']:
 for o in b.context.scene.objects:o.select_set(o.name.startswith('Shard')==(name=='Jar'))
 b.ops.export_scene.fbx(filepath=os.path.abspath(D+name+'Bits.fbx'),use_selection=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,bake_anim=False,add_leaf_bones=False)
for o in b.context.scene.objects:
 if o.name.startswith('Shard'):o.location.x+=1
b.ops.wm.save_as_mainfile(filepath=os.path.abspath('smash/Break.blend'))
for name,count in [('Crate',20),('Jar',24)]:
 b.ops.wm.read_factory_settings(use_empty=True)
 b.ops.import_scene.fbx(filepath=os.path.abspath(D+name+'Bits.fbx'))
 assert len(b.context.scene.objects)==count
 for o in b.context.scene.objects:
  bm=bmesh.new();bm.from_mesh(o.data);assert all(e.is_manifold for e in bm.edges) and bm.calc_volume(signed=True)>0;bm.free()
 print('PASS',name,count)
