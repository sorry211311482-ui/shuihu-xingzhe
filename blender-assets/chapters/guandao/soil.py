from PIL import Image
import numpy as np
from scipy.ndimage import zoom
rng=np.random.default_rng(302)
def noise(n):
 a=rng.normal(size=(n*2,n)).astype('f')
 return zoom(a,(1024/n,1024/n),mode='grid-wrap',grid_mode=True)
a,b,c,d,e,f,g=[noise(k) for k in [5,14,36,90,240,480,1024]]
x=np.arange(1024)/1024*16-8
r=abs(x+.23*a+.17*b+.09*c+.02*d)
t=np.clip((r-2.2)*.4+.13*e,0,1)
rut=np.exp(-((abs(x+.069*a+.021*b+.009*d)-.87)/.078)**2)
v=7*a+6*b+6*c+6*d+7*e+8*f+10*g-22*rut+np.maximum(0,g-1.25)*22
color=np.stack([v+m+t*k for m,k in [(164,-68),(131,-32),(92,-33)]],2)
Image.fromarray(color.clip(0,255).astype('uint8')).save('unity-prototype/Assets/_Project/Models/Guandao/Ruts.jpg',quality=96)
