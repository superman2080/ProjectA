import bpy,sys,math
from mathutils import Vector,Matrix
from collections import defaultdict
S=sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=S+'/face/kira.glb')
sc=bpy.context.scene
o=next(x for x in sc.objects if x.type=='MESH' and x.name.startswith('Head')); me=o.data
XC,HW=.00115,.0150
def ss(a,b,x):
    t=max(0,min(1,(x-a)/(b-a))); return t*t*(3-2*t)
# weld by position so UV-seam duplicates move together
key=lambda c:tuple(round(q*2e5) for q in c)
nrm=defaultdict(Vector); par={}
def find(a):
    while par[a]!=a: par[a]=par[par[a]]; a=par[a]
    return a
# same position but opposing normals = two touching lips, not a UV seam -> keep apart
nk=defaultdict(list); K=[]
for v in me.vertices:
    b=key(v.co)
    for j,n in enumerate(nk[b]):
        if n.dot(v.normal)>.0: break
    else: j=len(nk[b]); nk[b].append(v.normal.copy())
    K.append(b+(j,))
for k in K: par.setdefault(k,k)
for p in me.polygons:
    ks=[K[i] for i in p.vertices]
    for k in ks: nrm[k]+=p.normal*p.area; par[find(k)]=find(ks[0])
comp=defaultdict(list)
for i,k in enumerate(K): comp[find(k)].append(i)
role={}
for r,ids in comp.items():
    P=[me.vertices[i].co for i in ids]; lo=[min(p[a] for p in P) for a in range(3)]; hi=[max(p[a] for p in P) for a in range(3)]
    if hi[1]<-.04 and hi[2]<1.485 and lo[2]>1.458 and abs(lo[0]+hi[0])<.01:
        role[r]='teethU' if lo[2]>1.468 else 'tongue'
        print('ROLE',role[r],len(ids))
import heapq
inz=defaultdict(float); ina=defaultdict(float)
for f in me.polygons:
    for i in f.vertices: inz[i]+=f.normal.z*f.area; ina[i]+=f.area
def lipz(p): return 1.4681-.0015*min(1,abs((p.x-XC)/HW))**3-.0024*ss(-.0930,-.0875,p.y)
kz=defaultdict(float); ka=defaultdict(float)
for i,k in enumerate(K): kz[k]+=inz[i]; ka[k]+=ina[i]
adj=defaultdict(set); pos={}
for i,k in enumerate(K): pos[k]=me.vertices[i].co.copy()
for e in me.edges:
    x,y=K[e.vertices[0]],K[e.vertices[1]]
    if x!=y: adj[x].add(y); adj[y].add(x)
label={}; hq=[]; dist={}
for k,p in pos.items():
    if p.y>-.0862 or not 1.445<p.z<1.485 or find(k) in role: continue
    seam=1.4681-.0028*min(1,abs((p.x-XC)/HW))**2
    l='U' if p.z>seam+.0025 else 'L' if p.z<seam-.0035 else None
    if -.0940<p.y and abs(p.x-XC)<HW and abs(p.z-lipz(p))<.0014:
        q=kz[k]/max(ka[k],1e-12); l='L' if q>.45 else 'U' if q<-.45 else l
    if l: dist[k]=0; label[k]=l; heapq.heappush(hq,(0,k))
while hq:
    d,k=heapq.heappop(hq)
    if d>dist[k]: continue
    for n in adj[k]:
        if pos[n].y>-.080: continue
        nd=d+(pos[n]-pos[k]).length
        if nd<dist.get(n,1): dist[n]=nd; label[n]=label[k]; heapq.heappush(hq,(nd,n))
def side_upper(p,i):
    q=inz[i]/max(ina[i],1e-12)
    if -.0945<p.y<-.0862 and abs(p.x-XC)<HW*1.02 and abs(p.z-lipz(p))<.0016 and abs(q)>(.2 if p.y>-.0930 else .6): return q<0
    return label.get(K[i],'U' if p.z>1.4675 else 'L')=='U'
def jaw(i):
    p=me.vertices[i].co; r=role.get(find(K[i]))
    if r=='teethU': return 0
    if r=='tongue': return .85
    u=abs((p.x-XC)/.0127); prof=(1-min(1,u)**2)**.9
    w0=1-ss(1.452,1.478,p.z)
    if p.y>-.0855 and 1.457<p.z<1.482 and abs(p.x)<.026 and p.y<-.03: # cavity + lower teeth
        return 1-ss(1.4680,1.4720,p.z)
    if p.z>1.482: return 0
    w=w0*(1-prof) if side_upper(p,i) else w0+(1-w0)*prof
    return w*(1-ss(-.078,-.050,p.y))
def U(i): return side_upper(me.vertices[i].co,i)
bridge=[f.index for f in me.polygons if all(abs(me.vertices[i].co.x-XC)<HW*.93 and -.0955<me.vertices[i].co.y<-.0855 and 1.460<me.vertices[i].co.z<1.475 for i in f.vertices) and len({U(i) for i in f.vertices})==2]
print('SHAPE bridge',len(bridge))
for b in bridge[:25]: print('SHAPE br n%.2f'%me.polygons[b].normal.z,[(round(1e4*me.vertices[i].co.x),round(1e4*me.vertices[i].co.y),round(1e4*me.vertices[i].co.z),'U' if U(i) else 'L') for i in me.polygons[b].vertices])
if False:
    import bmesh
    bm=bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm,geom=[bm.faces[b] for b in bridge],context='FACES_ONLY'); bm.to_mesh(me); bm.free()
me.shape_keys or o.shape_key_add(name='Basis')
kb=me.shape_keys.key_blocks
def add(name,f):
    s=o.shape_key_add(name=name,from_mix=False)
    m=0
    for i,v in enumerate(me.vertices):
        d=f(i,v.co)
        if d is not None: s.data[i].co=v.co+d; m=max(m,d.length)
    print('SHAPE',name,'max %.4f'%m); return s
PIV=Vector((0,-.01,1.488))
def aa(i,p):
    w=jaw(i)
    up=0
    if p.y<-.0875 and 1.462<p.z<1.482 and find(K[i]) not in role:
        if side_upper(p,i):
            u=abs((p.x-XC)/HW); up=.0016*(1-min(1,u)**2)*(1-ss(1.469,1.480,p.z))
    if w<=0 and up==0: return None
    r=Matrix.Rotation(math.radians(7.0),3,'X')@(p-PIV)+PIV-p   # chin down/back
    # corners pull in slightly -> oval
    pull=-.10*(p.x-XC)*math.exp(-((p.z-1.466)/.010)**2)*(1-ss(.012,.030,abs(p.x-XC)))*(1 if p.y<-.0875 else 0)
    return r*w+Vector((pull,0,up))
def frown(i,p):
    if p.y>-.070 or not 1.445<p.z<1.485 or find(K[i]) in role: return None
    dx=0;dz=0
    for s in(-1,1):
        g=math.exp(-(((p.x-(XC+s*HW))/.0065)**2+((p.z-1.4655)/.0075)**2))
        dz-=.0026*g; dx+=s*.0006*g
    dz+=.0011*math.exp(-(((p.x-XC)/.007)**2+((p.z-1.467)/.008)**2))
    f=1-ss(-.084,-.074,p.y)
    return Vector((dx,0,dz))*f
A=add('EA_aa',aa); F=add('EA_mouth_angry',frown)
if '--dir' in sys.argv: pass
bpy.ops.wm.save_as_mainfile(filepath=S+'/face/kira_face.blend')
sc.render.engine='BLENDER_WORKBENCH'; sc.render.resolution_x=sc.render.resolution_y=640; sh=sc.display.shading; sh.light='FLAT'; sh.color_type='TEXTURE'
sc.view_settings.view_transform='Standard'
cd=bpy.data.cameras.new('c'); cam=bpy.data.objects.new('c',cd); sc.collection.objects.link(cam); sc.camera=cam; cd.type='ORTHO'; cd.clip_start=.001
states=[('neutral',{}),('aa',{'EA_aa':1}),('angry',{'EA_angry_eye':1,'EA_brow_angry':1,'EA_mouth_angry':1}),('angry_aa',{'EA_angry_eye':1,'EA_brow_angry':1,'EA_mouth_angry':.8,'EA_aa':.8})]
for n,ws in states:
    for k in kb: k.value=ws.get(k.name,0)
    for vn,ang,scale,z in(('front',0,.20,1.505),('q',35,.20,1.505),('close',0,.06,1.463)):
        a=math.radians(ang); c=Vector((0,-.05,z)); cam.location=c+Vector((math.sin(a)*2,-math.cos(a)*2,0)); cam.rotation_euler=(math.pi/2,0,a); cd.ortho_scale=scale
        sc.render.filepath=f'{S}/face/r_{n}_{vn}.png'; bpy.ops.render.render(write_still=True)
