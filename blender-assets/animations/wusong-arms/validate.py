import json,csv,math
a=json.load(open('unity-prototype/Assets/_Project/Resources/Arms.json'))
assert len(a['clips'])==8
for c in a['clips']:
 assert 0<c['hit']<=c['end']<c['cancel']<len(c['frames'])
 for f in c['frames']:
  assert len(f['r'])==len(a['bones'])*4
  assert all(math.isfinite(x) for x in f['r']+f['p'])
  assert max(abs(sum(x*x for x in f['r'][j:j+4])-1) for j in range(0,len(f['r']),4))<.001
 print(c['name'],len(c['frames']))
