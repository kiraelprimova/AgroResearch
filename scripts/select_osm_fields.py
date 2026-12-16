"""Extract simple OSM farmland ways from a downloaded map API response."""
import json, math, xml.etree.ElementTree as ET
from pathlib import Path
root = ET.parse('scripts/farmland-map.osm').getroot()
nodes = {n.get('id'): [float(n.get('lon')), float(n.get('lat'))] for n in root.findall('node')}
def cross(a,b,c): return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
def on(a,b,p): return abs(cross(a,b,p)) < 1e-12 and min(a[0],b[0]) <= p[0] <= max(a[0],b[0]) and min(a[1],b[1]) <= p[1] <= max(a[1],b[1])
def simple(p):
    n = len(p)-1
    if p[0] != p[-1] or len(set(map(tuple,p[:-1]))) < 3: return False
    for i in range(n):
        if p[i] == p[i+1]: return False
        for j in range(i+1,n):
            if j == i+1 or (i == 0 and j == n-1): continue
            a,b,c,d=p[i],p[i+1],p[j],p[j+1]
            x,y,z,w=cross(a,b,c),cross(a,b,d),cross(c,d,a),cross(c,d,b)
            if (x*y < 0 and z*w < 0) or on(a,b,c) or on(a,b,d) or on(c,d,a) or on(c,d,b): return False
    return True
def area(p):
    total=sum((b[0]-a[0])*math.pi/180*(2+math.sin(a[1]*math.pi/180)+math.sin(b[1]*math.pi/180)) for a,b in zip(p,p[1:]))
    return abs(total)*6371008.8**2/2/10000
features=[]
for w in root.findall('way'):
    tags={t.get('k'):t.get('v') for t in w.findall('tag')}
    if tags.get('landuse') != 'farmland': continue
    refs=[n.get('ref') for n in w.findall('nd')]
    if not all(r in nodes for r in refs): continue
    p=[nodes[r] for r in refs]
    if not 5 <= len(p) <= 100 or not simple(p) or not 8 <= area(p) <= 250: continue
    features.append({'type':'Feature','properties':{'osm_way_id':int(w.get('id'))},'geometry':{'type':'Polygon','coordinates':[p]}})
features.sort(key=lambda f:f['properties']['osm_way_id'])
if len(features)<12: raise SystemExit(f'Подходящих контуров: {len(features)}')
features=features[:12]
out={'type':'FeatureCollection','attribution':'© OpenStreetMap contributors, ODbL 1.0; https://www.openstreetmap.org/copyright','features':features}
Path('backend/wwwroot/data').mkdir(exist_ok=True)
Path('backend/wwwroot/data/farmland.geojson').write_text(json.dumps(out,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print('Выбрано:', len(features), 'Площадь, га:', ', '.join(f'{area(f["geometry"]["coordinates"][0]):.1f}' for f in features))
