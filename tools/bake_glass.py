"""Bakes Windshield/src/BakedGlass.cs: the triangles of the game's glass meshes, which are not readable at runtime.
Run: python bake_glass.py "<Half Grip Demo folder>" Windshield/src/BakedGlass.cs   (needs UnityPy, numpy)."""
import UnityPy, sys, numpy as np
from UnityPy.helpers.MeshHelper import MeshHandler
d=sys.argv[1]; out=sys.argv[2]
env=UnityPy.load(d+"/HalfGrip_Data/sharedassets0.assets")
entries=[]
for o in env.objects:
    if o.type.name!="Mesh": continue
    m=o.read(check_read=False)
    if (m.m_Name,) not in [("Cube.004",),("Cube.001",)]: continue
    h=MeshHandler(m)
    try: h.process()
    except Exception: continue
    if h.m_Vertices is None: continue
    V=np.array(h.m_Vertices,dtype=float).reshape(-1,3)
    key=(m.m_Name,len(V))
    if key not in [("Cube.004",44),("Cube.001",24)]: continue
    c=m.m_LocalAABB.m_Center; e=m.m_LocalAABB.m_Extent
    # the glass is the Cube.001 whose bounds are the glasshouse; keep every candidate, matched at runtime by bounds
    UV=np.array(h.m_UV0,dtype=float).reshape(-1,2) if h.m_UV0 is not None and len(h.m_UV0) else np.zeros((len(V),2))
    T=[i for sub in h.get_triangles() for t in sub for i in t]
    entries.append((m.m_Name,len(V),(c.x,c.y,c.z),(e.x,e.y,e.z),V,UV,T))
f=lambda a: ", ".join(f"{x:.6g}f" for x in np.ravel(a))
lines=["// Generated from the game's files (Half Grip Demo 0.419) by tools/bake_glass.py. Do not edit by hand.",
"// The stock glass meshes are not readable at runtime, so their triangles are copied here. Each is matched by name, vertex",
"// count and bounds; a glass mesh the framework cannot match is read live if it is readable (a mod's own body, say).",
"namespace WindshieldFramework","{","\tinternal static class BakedGlass","\t{",
"\t\tinternal sealed class Entry","\t\t{","\t\t\tpublic string Name; public int VertexCount; public float[] Center; public float[] Extent;","\t\t\tpublic float[] Vertices; public float[] Uvs; public int[] Triangles;","\t\t}","",
"\t\tpublic static readonly Entry[] All =","\t\t{"]
for (n,cnt,c,e,V,UV,T) in entries:
    lines+= ["\t\t\tnew Entry","\t\t\t{",f"\t\t\t\tName = \"{n}\", VertexCount = {cnt},",f"\t\t\t\tCenter = new[] {{ {f(c)} }}, Extent = new[] {{ {f(e)} }},",
             f"\t\t\t\tVertices = new[] {{ {f(V)} }},",f"\t\t\t\tUvs = new[] {{ {f(UV)} }},",f"\t\t\t\tTriangles = new[] {{ {', '.join(map(str,T))} }}","\t\t\t},"]
lines+=["\t\t};","\t}","}",""]
open(out,"w").write("\n".join(lines))
print(len(entries),"entries:",[(n,cnt,tuple(round(x,4) for x in e)) for (n,cnt,c,e,*_) in entries])
