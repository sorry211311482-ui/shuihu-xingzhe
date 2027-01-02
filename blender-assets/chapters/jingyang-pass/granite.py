from PIL import Image
import numpy as np
from scipy.ndimage import zoom
from pathlib import Path
dst=Path('unity-prototype/Assets/_Project/Models/Yanggu')
N=1024
rng=np.random.default_rng(23)
def noise(i):
 a=rng.normal(size=(i,i)).astype('f');a=np.pad(a,((0,1),(0,1)),mode='wrap')
 return zoom(a,(N+1)/(i+1),mode='grid-wrap',grid_mode=False)[:N,:N]
a,b,c,d,e,f,g,h=[noise(i) for i in [4,9,20,48,104,216,512,1024]]
veins=np.clip(1-abs(b+.2*c+.04*d+.01*g)*22,0,1)
grain=.4*c+.4*d+.46*e+.48*f+.51*g+.63*h
base=6*a+6*b+10*grain+11*veins
def save(name,x):
 Image.fromarray(np.uint8(np.clip(x,0,255))).save(dst/(name+'.png'))
for name,tint,amp in [('Gneiss',[138,136,128],1),('Silt',[121,99,74],1.35)]:
 col=base*amp
 if name=='Silt':col+=15*grain
 save(name,np.stack([t+col+q*(b+c) for t,q in zip(tint,[4,1,-3])],2))
heights=.7*b+.45*c+.24*d+.13*e+.079*f+.045*g+.027*h+.025*veins
v,u=np.gradient(heights)
normal=np.stack([-u,-v,np.full_like(u,.18)],2)
save('GneissNormal',127.5+127.5*normal/np.linalg.norm(normal,axis=2,keepdims=True))
