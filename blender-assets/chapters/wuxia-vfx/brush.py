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
start()
for k,(r,w,a,beta,h) in enumerate([(1,.092,-1.42,1.4,.0),(1.075,.014,-1.2,1.09,.04),(.89,.012,-.96,1.55,-.04),(.81,.006,-1.52,.45,.05),(1.035,.012,-1.64,-.35,-.04)]):
 def arc(t,v):
  q=a+(beta-a)*t
  d=r+v*w*(.002+sin(pi*t)**.7)*(.86+.19*t+.052*sin(t*31+k))
  return (d*sin(q),h+.062*sin(q*1.6),d*cos(q))
 strip(arc,72)
save('Sweep')
for name,N in [('Flash',17),('Sparks',37),('Streak',1)]:
 start()
 for j in range(N):
  a=j*tau/N+R(-.14,.14);w=R(.013,.085);l=R(.31,1.1);s=R(.01,.11);d=R(-.31,.31)
  if name=='Sparks':s=R(.09,.85);l=s+R(.08,.43);w=R(.004,.017)
  if name=='Streak':s=-1;l=1;w=.047;a=d=0
  def ray(t,v):
   x=s+(l-s)*t;y=w*v*(.002+sin(pi*t)**.55)*(1 if name=='Streak' else 1.19-.9*t)
   return (x*cos(a)-y*sin(a),x*sin(a)+y*cos(a),x*d)
  strip(ray,8)
 save(name)
start()
strip(lambda t,v:(2*t-1,v,0),1)
save('Flare')
start()
for i in range(10):
 x=R(-.63,.63);y=R(-.18,.18);r=R(.29,.65);d=R(-.32,.32)
 strip(lambda t,v:(x+(2*t-1)*r,y+v*r*.88,d),1)
save('Dust')
start()
for j in range(9):
 a=j*tau/9;length=R(.28,.65)
 def ring(t,v):
  q=a+t*length;r=1+v*.034*(.01+sin(pi*t))
  return (r*cos(q),r*sin(q),0)
 strip(ring,15)
save('Halo')
b.ops.wm.save_as_mainfile(filepath=os.path.abspath('Brush.blend'))
b.ops.export_scene.fbx(filepath=os.path.abspath('unity-prototype/Assets/_Project/Resources/Wuxia/Brush.fbx'),apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,bake_anim=False,add_leaf_bones=False)
