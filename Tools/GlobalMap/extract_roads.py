from pathlib import Path
import json, numpy as np
from PIL import Image
from scipy import ndimage as ndi
from scipy.spatial import cKDTree
from skimage.morphology import skeletonize

root=Path(__file__).resolve().parents[2]
im=Image.open(root/'Assets/Art/UI/Resources/Hanseatic/Map/cities.png').resize((2048,1625))
a=np.array(im); r,g,b,alpha=[a[:,:,i].astype(int) for i in range(4)]
green=(g>140)&(r<110)&(b<110)&(alpha>128)
labels,n=ndi.label(green)
cities=[ndi.center_of_mass(green,labels,i) for i in range(1,n+1) if (labels==i).sum()>5]
mask=(((r>140)&(g<110)&(b<110))|green)&(alpha>128)
mask=ndi.binary_closing(mask,iterations=2)
sk=skeletonize(mask)
pixels=set(map(tuple,np.argwhere(sk)))
def neighbors(p):
 y,x=p
 return [(y+dy,x+dx) for dy in (-1,0,1) for dx in (-1,0,1) if (dy or dx) and (y+dy,x+dx) in pixels]
adj={p:neighbors(p) for p in pixels}
critical={p for p in pixels if len(adj[p])!=2}
tree=cKDTree(list(pixels)); ps=list(pixels)
citypixels=[ps[tree.query(c)[1]] for c in cities]
critical.update(citypixels)
# Merge the small clusters produced by raster junctions, never merge nearby cities.
groups=[]; lookup={}
for p in sorted(critical):
 if p in lookup: continue
 idx=len(groups); stack=[p]; group=[]; lookup[p]=idx
 while stack:
  q=stack.pop(); group.append(q)
  for v in adj[q]:
   if v in critical and v not in lookup: lookup[v]=idx; stack.append(v)
 groups.append(group)
nodes=[{'x':float(np.mean([p[1] for p in gr]))/2048,'y':1-float(np.mean([p[0] for p in gr]))/1625,'city':''} for gr in groups]
# Names read from the source annotation, ordered by green marker top-to-bottom.
names=['Соловецкий','Михайловский','Холмогоры','Орлец','Каргополь','Устюг','Ладога','Орешек','Белозеро','Кириллов','Яма','Вологда','Новгород','Псков','Руса','Порхов','Кострома','Ярославль','Демань','Углич','Холм','Ростов','Торжок','Тверь','Переяславль','Суздаль','Торопец','Великие Луки','Нижний Новгород','Клин','Гороховец','Ржев','Казань','Владимир','Волок','Полоцк','Муром','Москва','Можайск','Вязьма','Коломна','Смоленск','Серпухов','Орша','Калуга','Рязань','Тула','Брянск','Карачев','Елец','Новгород Северский','Чернигов','Киев']
assert len(names)==len(cities),(len(names),len(cities))
for c,p,name in zip(cities,citypixels,names):
 nodes[lookup[p]].update(city=name,x=float(c[1])/2048,y=1-float(c[0])/1625)
edges=[]; visited=set()
for p,i in lookup.items():
 for q in adj[p]:
  key=tuple(sorted((p,q)))
  if key in visited or lookup.get(q)==i: continue
  path=[p,q]; visited.add(key); prev,cur=p,q
  while cur not in lookup:
   opts=[v for v in adj[cur] if v!=prev]
   if not opts: break
   nxt=opts[0]; visited.add(tuple(sorted((cur,nxt)))); path.append(nxt); prev,cur=cur,nxt
  if cur not in lookup or lookup[cur]==i: continue
  j=lookup[cur]
  if len(path)<4: continue
  points=[{'x':nodes[i]['x'],'y':nodes[i]['y']}]+[{'x':x/2048,'y':1-y/1625} for y,x in path[2:-2:3]]+[{'x':nodes[j]['x'],'y':nodes[j]['y']}]
  edges.append({'a':i,'b':j,'points':points})
out=root/'Assets/Art/UI/Resources/Hanseatic/Map/RoadGraph.json'
for node in nodes:
 if node['city']=='Волок': node['city']='Владимир'
 elif node['city']=='Владимир': node['city']='Волок'
# Heal only tiny annotation gaps between disconnected road components.
while True:
 adjacency={i:[] for i in range(len(nodes))}
 for e in edges: adjacency[e['a']].append(e['b']); adjacency[e['b']].append(e['a'])
 components=[]; seen=set()
 for i in adjacency:
  if i in seen or not adjacency[i]: continue
  todo=[i]; seen.add(i); group=[]
  while todo:
   k=todo.pop(); group.append(k)
   for v in adjacency[k]:
    if v not in seen: seen.add(v); todo.append(v)
  components.append(group)
 if len(components)<2: break
 best=(float('inf'),0,0)
 for ci,c in enumerate(components):
  for d in components[ci+1:]:
   for i in c:
    for j in d:
     dist=((nodes[i]['x']-nodes[j]['x'])**2+(nodes[i]['y']-nodes[j]['y'])**2)**.5
     if dist<best[0]: best=dist,i,j
 dist,i,j=best
 print('gap',dist,i,j)
 if dist>.015: break
 edges.append({'a':i,'b':j,'points':[{'x':nodes[k]['x'],'y':nodes[k]['y']} for k in (i,j)]})
out.write_text(json.dumps({'nodes':nodes,'edges':edges},ensure_ascii=False),encoding='utf-8')
print('nodes',len(nodes),'edges',len(edges),'cities',len(cities))
for node in nodes:
 if node['city']: print(node['city'],round(node['x'],3),round(node['y'],3))
