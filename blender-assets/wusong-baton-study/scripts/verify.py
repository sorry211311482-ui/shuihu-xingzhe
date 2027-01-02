import struct,json,sys
from pathlib import Path
p=Path(sys.argv[1]);b=p.read_bytes();j=json.loads(b[20:20+struct.unpack_from('<I',b,12)[0]])
assert len(b)<=8000000 and len(j['skins'][0]['joints'])==64
assert {'Breathe','Idle','Walk'}=={a['name'] for a in j.get('animations',[])}
assert {'Socket_HipGourd','Socket_RightGrip'}<={a.get('name') for a in j['nodes']}
for a in j['animations']:
 assert any(c['target']['path']=='weights' for c in a['channels'])
 print(a['name'],len(a['channels']))
print(len(b),len(j['images']))
