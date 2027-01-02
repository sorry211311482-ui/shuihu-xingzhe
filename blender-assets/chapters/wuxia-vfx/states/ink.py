import bpy as b, random,os
from math import *
b.ops.wm.read_factory_settings(use_empty=True)
b.context.preferences.filepaths.save_version=0
rng=random.Random(811);R=rng.uniform
def start():
 global pts,uv,faces
 pts=[];uv=[];faces=[]
def strip(fn,N):
 for j in range(N+1):
  t=j/N
  for v in [0,1]:
   x,y,z=fn(t,v*2-1)
   pts.append((-x,-z,y));uv.append((t,v))
  i=len(pts)-2
  if j:faces.append((i-2,i,i+1,i-1))
def save(name):
 me=b.data.meshes.new(name);me.from_pydata(pts,[],faces);me.update()
 layer=me.uv_layers.new(name="BrushUV")
 for l in me.loops:layer.data[l.index].uv=uv[l.vertex_index]
 o=b.data.objects.new(name,me);b.context.scene.collection.objects.link(o)
 print(name,len(pts),len(faces))
def curl(r,y,a,l,w,rise=0):
 def f(t,v):
  q=a+l*t;d=r+w*v*(.002+sin(pi*t)**.65)
  return (d*cos(q),y+rise*t,d*sin(q))
 strip(f,24)
start()
for j in range(16):
 a=j*tau/16;y=R(.09,.57);h=R(.6,1.39);w=R(.064,.2);r=R(.35,.54)
 def flame(t,v):
  q=a+t*.94+.13*sin(10*t+a)+v*w*(.003+sin(pi*t)**.72)*(1.2-.7*t)
  d=r+.14*t+.055*sin(t*8+a)
  return d*cos(q),y+t*h,d*sin(q)
 strip(flame,26)
save('Fire')
start()
for i in range(3):
 a=i*tau/3;curl(.34,0,a,1.38,.033,.045)
 strip(lambda t,v:((.34+.065*(2*t-1))*cos(a+1.67+v*.14*(.001+sin(pi*t))),.02+.05*t,(.34+.065*(2*t-1))*sin(a+1.67+v*.14*sin(pi*t))),8)
save('Break')
start()
for i in range(2):
 curl(.56,.042,i*pi,2.96,.058)
 curl(.65,.04,i*pi+.38,1.96,.012)
save('Pulse')
start()
for i in range(6):curl(.388,.082,i*tau/6,.73,.035,.052)
save('Breath')
start()
for i in range(3):curl(.129,i*.044,i*2.09,4.5,.024,.13)
save('Answer')
path=os.path.abspath('unity-prototype/Assets/_Project/Resources/Wuxia/StateInk.fbx')
b.ops.wm.save_as_mainfile(filepath=os.path.abspath('StateInk.blend'))
b.ops.export_scene.fbx(filepath=path,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,bake_anim=False,add_leaf_bones=False)
b.ops.wm.read_factory_settings(use_empty=True)
b.ops.import_scene.fbx(filepath=path)
assert len(b.context.scene.objects)==5
for o in b.context.scene.objects:
 assert o.data.uv_layers and all(p.area>1e-10 for p in o.data.polygons)
 print('PASS',o.name,len(o.data.polygons))
