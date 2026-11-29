"""Bakes Windshield/src/DoorCards.cs data: where each interior's door cards print their window lever, in car-body space.
Run: python bake_doors.py "<Half Grip Demo folder>"   (needs UnityPy, numpy). Prints the Door(...) lines to paste into DoorCards.cs."""
import UnityPy, sys, numpy as np
from UnityPy.helpers.MeshHelper import MeshHandler
d=sys.argv[1]
env=UnityPy.load(d+"/HalfGrip_Data/sharedassets0.assets", d+"/HalfGrip_Data/globalgamemanagers.assets")
f=[x for x in env.files.values() if getattr(x,"objects",None) and x.name.startswith("sharedassets0")][0]
def tr_of(go):
    for c in go.m_Component:
        r=c.component.deref()
        if r.type.name=="Transform": return r.read(check_read=False)
def mat(t):
    p=t.m_LocalPosition; q=t.m_LocalRotation; s=t.m_LocalScale
    x,y,z,w=q.x,q.y,q.z,q.w
    R=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
    M=np.eye(4); M[:3,:3]=R*np.array([s.x,s.y,s.z]); M[:3,3]=[p.x,p.y,p.z]; return M
U=[(167.7/1650, 1-675/1650,'boss'),(167.7/1650,1-623/1650,'tip')]
for pid,o in f.objects.items():
    if o.type.name!="GameObject": continue
    g=o.read(check_read=False)
    if g.m_Name!="Cube.009": continue
    t=tr_of(g); M=np.eye(4); chain=[]; tt=t
    while True:
        n=tt.m_GameObject.read().m_Name
        if n=="CarBodyPivot": break
        chain.append(n); M=mat(tt)@M
        if not tt.m_Father.path_id: break
        tt=tt.m_Father.read()
    if "CarBodyPivot"!=tt.m_GameObject.read().m_Name: continue
    mf=[c.component.deref().read(check_read=False) for c in g.m_Component if c.component.deref().type.name=="MeshFilter"][0]
    mesh=mf.m_Mesh.read(); h=MeshHandler(mesh); h.process()
    V=np.array(h.m_Vertices).reshape(-1,3); UV=np.array(h.m_UV0).reshape(-1,2)
    T=np.array(h.get_triangles()).reshape(-1,3) if hasattr(h,'get_triangles') else None
    if T is None:
        T=np.array([tri for sub in h.get_triangles() for tri in sub]).reshape(-1,3)
    W=(M@np.c_[V,np.ones(len(V))].T).T[:,:3]
    print(chain, "verts",len(V))
    out=[]
    for side in (-1,1):
        hits=[]
        for tri in T:
            a,b,c=UV[tri]
            m=np.array([[b[0]-a[0],c[0]-a[0]],[b[1]-a[1],c[1]-a[1]]])
            if abs(np.linalg.det(m))<1e-12: continue
            l=np.linalg.solve(m,[U[0][0]-a[0],U[0][1]-a[1]])
            if l.min()>=-1e-6 and l.sum()<=1+1e-6 and np.sign(W[tri[0]][0])==side: hits.append((tri,m,a))
        tri,m,a=hits[0]
        def P(px,py):
            l=np.linalg.solve(m,[px/1650-a[0],1-py/1650-a[1]])
            return W[tri[0]]+l[0]*(W[tri[1]]-W[tri[0]])+l[1]*(W[tri[2]]-W[tri[0]])
        n=np.cross(W[tri[1]]-W[tri[0]],W[tri[2]]-W[tri[0]]); n/=np.linalg.norm(n)
        if n[0]*side>0: n=-n   # inward
        corners=[(148,600),(188,600),(188,697),(148,697)]
        pts=[P(*c) for c in corners]; uvs=[((x-60)/1650,1-y/1650) for x,y in corners]
        f=lambda v:", ".join(f"{x:.4f}f" for x in v)
        print(f"// {chain[1]} side {side}")
        print(f"new Door({side}, new Vector3({f(P(167.7,675))}), new Vector3({f(P(167.7,623))}), new Vector3({f(n)}), new[] {{ {', '.join('new Vector3('+f(q)+')' for q in pts)} }}, new[] {{ {', '.join('new Vector2('+f(q)+')' for q in uvs)} }}),")
    for u,v,name in []:
      for vv in (v,1-v):
        for tri in T:
            a,b,c=UV[tri]
            m=np.array([[b[0]-a[0],c[0]-a[0]],[b[1]-a[1],c[1]-a[1]]])
            if abs(np.linalg.det(m))<1e-12: continue
            l=np.linalg.solve(m,[u-a[0],vv-a[1]])
            if l.min()>=-1e-6 and l.sum()<=1+1e-6:
                p=W[tri[0]]+l[0]*(W[tri[1]]-W[tri[0]])+l[1]*(W[tri[2]]-W[tri[0]])
                n=np.cross(W[tri[1]]-W[tri[0]],W[tri[2]]-W[tri[0]]); n/=np.linalg.norm(n)
                print(f"  {name} v={'flip' if vv!=v else 'raw'} car {p.round(3)} normal {n.round(2)}")

# --- bake: affine texture-px -> car-space on the door face, per interior and side
print("BAKE")
