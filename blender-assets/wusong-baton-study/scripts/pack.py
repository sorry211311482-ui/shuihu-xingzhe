from pathlib import Path
import struct,json,math
D=Path(__file__).resolve().parents[1]
def load(name):
    b=(D/'qa'/name).read_bytes(); l=struct.unpack_from('<I',b,12)[0]
    return json.loads(b[20:20+l]),b[28+l:]
j,b=load('raw.glb')
base,data=load('base.glb')
print([(a['name'],len(a['channels']) ) for a in j['animations']],len(j['skins'][0]['joints']))
print([m['name'] for m in j['materials']])
print([m['name'] for m in j['meshes'] if m['primitives'][0].get('targets')])
buf=bytearray(); views=[]
def append(v,source):
    start=v.get('byteOffset',0)
    chunk=source[start:start+v['byteLength']]
    views.append(dict(v,byteOffset=len(buf)))
    buf.extend(chunk);buf.extend(bytes(-len(buf)%4))
    return len(views)-1
skip={i['bufferView'] for i in j['images']}
mapping={i:append(v,b) for i,v in enumerate(j['bufferViews']) if i not in skip}
for a in j['accessors']:
    if 'bufferView' in a:a['bufferView']=mapping[a['bufferView']]
    for k in ('indices','values'):
        if 'sparse' in a:
            v=a['sparse'][k];v['bufferView']=mapping[v['bufferView']]
for k in ['textures','images','samplers']:
    if k in base:j[k]=base[k]
for i in j['images']:i['bufferView']=append(base['bufferViews'][i['bufferView']],data)
ms={m['name']:m for m in base['materials']}
j['materials']=[ms.get(m['name'],m) for m in j['materials']]
def acc(vals):
    raw=struct.pack('<%df'%len(vals),*vals)
    idx=append(dict(byteLength=len(raw),buffer=0),raw)
    j['accessors'].append(dict(bufferView=idx,count=len(vals),componentType=5126,type='SCALAR',min=[min(vals)],max=[max(vals)]))
    return len(j['accessors'])-1
for a in j['animations']:
    N={'Walk':32,'Idle':180,'Breathe':120}[a['name']]
    start=min(j['accessors'][s['input']]['min'][0] for s in a['samplers'])
    end=max(j['accessors'][s['input']]['max'][0] for s in a['samplers'])
    print(a['name'],start,end)
    assert abs(end-start-N/30)<.001
    t=acc([start+i/30 for i in range(N+1)])
    values=[i*math.tau/N for i in range(N+1)]
    w=acc([.42*math.sin(x-.8)+.19*math.sin(2*x-.5) if N==32 else .14*math.sin(2*x-.8) for x in values])
    a['samplers'].append(dict(input=t,output=w,interpolation='LINEAR'))
    for i,n in enumerate(j['nodes']):
        if 'mesh' in n and j['meshes'][n['mesh']]['primitives'][0].get('targets'):
            a['channels'].append(dict(sampler=len(a['samplers'])-1,target=dict(node=i,path='weights')))
seen=set()
for a in j['animations']:
    for sampler in a['samplers']:
        idx=sampler['input']
        if idx in seen:continue
        seen.add(idx)
        ac=j['accessors'][idx];v=views[ac['bufferView']]
        off=v['byteOffset']+ac.get('byteOffset',0)
        for i in range(ac['count']):
            t=struct.unpack_from('<f',buf,off+i*4)[0]
            struct.pack_into('<f',buf,off+i*4,round(t*30-1)/30)
        for k in ('min','max'):ac[k]=[round(ac[k][0]*30-1)/30]
j['bufferViews']=views;j['buffers'][0]['byteLength']=len(buf)
js=json.dumps(j,separators=(',',':')).encode();js+=b' '*(-len(js)%4)
(D/'WuSong.glb').write_bytes(struct.pack('<4sIII4s',b'glTF',2,28+len(js)+len(buf),len(js),b'JSON')+js+struct.pack('<I4s',len(buf),b'BIN\0')+buf)
