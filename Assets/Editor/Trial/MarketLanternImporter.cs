using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace TomorinTrial
{
    sealed class MarketLanternImporter : AssetPostprocessor
    {
        static void RemoveDuplicateFaces(Mesh mesh)
        {
            var points=mesh.vertices;
            var indices=mesh.triangles;
            var seen=new HashSet<(Vector3,Vector3,Vector3)>();
            int count=0;
            static int Compare(Vector3 a,Vector3 b)=>a.x!=b.x?a.x.CompareTo(b.x):a.y!=b.y?a.y.CompareTo(b.y):a.z.CompareTo(b.z);
            for(int i=0;i<indices.Length;i+=3)
            {
                var a=points[indices[i]];var b=points[indices[i+1]];var c=points[indices[i+2]];
                if(Compare(a,b)>0)(a,b)=(b,a);
                if(Compare(b,c)>0)(b,c)=(c,b);
                if(Compare(a,b)>0)(a,b)=(b,a);
                if(!seen.Add((a,b,c)))continue;
                for(int j=0;j<3;j++)indices[count++]=indices[i+j];
            }
            if(count!=indices.Length)mesh.SetTriangles(indices,0,count,0);
        }

        // Each connected piece of a material batch gets a constant anchor, including split face normals.
        static void SetOcclusionAnchors(Mesh mesh)
        {
            var points=mesh.vertices;
            var triangles=mesh.triangles;
            var parent=Enumerable.Range(0,points.Length).ToArray();
            int Root(int i)
            {
                while(parent[i]!=i)i=parent[i]=parent[parent[i]];
                return i;
            }
            var shared=new Dictionary<Vector3,int>();
            for(int i=0;i<points.Length;i++)
                if(!shared.TryAdd(points[i],i))parent[i]=shared[points[i]];
            for(int i=0;i<triangles.Length;i+=3)
            {
                int r=Root(triangles[i]);
                parent[Root(triangles[i+1])]=r;
                parent[Root(triangles[i+2])]=r;
            }
            var anchors=new Vector3[points.Length];
            foreach(var group in Enumerable.Range(0,points.Length).GroupBy(Root))
            {
                var b=new Bounds(points[group.First()],Vector3.zero);
                foreach(int i in group)b.Encapsulate(points[i]);
                var center=b.center;
                foreach(int i in group)anchors[i]=center;
            }
            mesh.SetUVs(2,anchors);
        }

        // The long roof batches span several streets. Give each camera independent
        // bounds to cull, keeping a whole tile on one side of each cell boundary.
        void PartitionRoof(MeshFilter part)
        {
            var mesh=part.sharedMesh;
            if(mesh.indexFormat!=UnityEngine.Rendering.IndexFormat.UInt32 || mesh.subMeshCount!=1)return;
            MeshLodUtility.GenerateMeshLods(mesh,2);
            var range=mesh.GetLod(0,mesh.lodCount-1);
            var anchors=new List<Vector3>();
            mesh.GetUVs(2,anchors);
            var cells=new Dictionary<Vector2Int,List<int>>();
            using(var data=Mesh.AcquireReadOnlyMeshData(mesh))
            {
                var indices=data[0].GetIndexData<int>();
                for(int i=(int)range.indexStart;i<range.indexStart+range.indexCount;i+=3)
                {
                    // RainMarket's XY plane is in metres at 100x scene scale.
                    var tile=anchors[indices[i]];
                    var key=Vector2Int.FloorToInt(new Vector2(tile.x,tile.y)*5);
                    if(!cells.TryGetValue(key,out var list))cells[key]=list=new List<int>();
                    list.Add(indices[i]);list.Add(indices[i+1]);list.Add(indices[i+2]);
                }
            }
            mesh.lodCount=1;
            var first=cells.OrderByDescending(cell=>cell.Value.Count).First();
            foreach(var cell in cells)
            {
                if(cell.Key==first.Key)continue;
                var section=Object.Instantiate(mesh);
                section.name=mesh.name+"_"+cell.Key.x+"_"+cell.Key.y;
                section.SetTriangles(cell.Value,0);
                MeshUtility.Optimize(section);
                context.AddObjectToAsset(section.name,section);
                var child=new GameObject(section.name);
                child.transform.SetParent(part.transform,false);
                child.AddComponent<MeshFilter>().sharedMesh=section;
                child.AddComponent<MeshRenderer>().sharedMaterial=part.GetComponent<MeshRenderer>().sharedMaterial;
            }
            mesh.SetTriangles(first.Value,0);
            MeshUtility.Optimize(mesh);
        }

        void OnPostprocessModel(GameObject model)
        {
            if(assetPath=="Assets/Art/Models/Resources/Trial/Models/FallingTide.fbx")
            {
                foreach(var leaf in model.GetComponentsInChildren<MeshFilter>())
                {
                    if(!leaf.name.StartsWith("Leaves"))continue;
                    var foliage=leaf.sharedMesh;
                    var points=foliage.vertices;
                    var cards=new Vector4[points.Length];
                    // Each leaf spray is a folded pair of quads, split along the middle UV seam.
                    for(int i=0;i+7<points.Length;i+=8)
                    {
                        var box=new Bounds(points[i],Vector3.zero);
                        for(int j=1;j<8;j++)box.Encapsulate(points[i+j]);
                        var c=box.center;
                        float radius=0;
                        for(int j=0;j<8;j++)radius=Mathf.Max(radius,(points[i+j]-c).magnitude);
                        for(int j=0;j<8;j++)cards[i+j]=new Vector4(c.x,c.y,c.z,radius);
                    }
                    foliage.SetUVs(2,cards);
                }
                return;
            }
            if(assetPath!="Assets/Art/Courts/SunkenVale/RainMarket.fbx")return;
            context.DependsOnSourceAsset("Assets/Editor/Trial/MarketLanternImporter.cs");
            int lantern=0;
            foreach(var part in model.GetComponentsInChildren<MeshFilter>())
            {
                // The soil and lane tops intersect at street crossings. Sink just the backing by 18 mm.
                if(part.name=="Paving_Soil")
                {
                    var soil=part.sharedMesh;
                    var points=soil.vertices;
                    for(int i=0;i<points.Length;i++)points[i].z-=.00018f;
                    soil.vertices=points;soil.RecalculateBounds();
                }
                if(part.name=="RiverBank_Stone")RemoveDuplicateFaces(part.sharedMesh);
                bool paper=part.name.EndsWith("_Glow");
                bool lane=part.name.StartsWith("Lane") && part.name.EndsWith("_Slate");
                if(part.name.EndsWith("_Plaster"))
                {
                    // Keep the end faces of the timber rails proud of the plaster at shop corners.
                    var wall=part.sharedMesh;
                    var points=wall.vertices;
                    var normals=wall.normals;
                    for(int i=0;i<points.Length;i++)
                        if(Mathf.Abs(normals[i].z)<.1f)points[i]-=normals[i]*.00008f;
                    wall.vertices=points;wall.RecalculateBounds();
                }
                if(!paper && !lane && !part.name.EndsWith("_Wood"))continue;
                var mesh=part.sharedMesh;
                if(mesh.subMeshCount!=1)continue;
                var vertices=mesh.vertices;
                var triangles=mesh.triangles;
                // The market batches many separate objects into each material mesh.
                var parent=Enumerable.Range(0,vertices.Length).ToArray();
                int Root(int i)
                {
                    while(parent[i]!=i)i=parent[i]=parent[parent[i]];
                    return i;
                }
                for(int i=0;i<triangles.Length;i+=3)
                {
                    int root=Root(triangles[i]);
                    parent[Root(triangles[i+1])]=root;
                    parent[Root(triangles[i+2])]=root;
                }
                if(lane)
                {
                    // Weld the split normals for grouping only. Raise whole stones at crossing lanes.
                    var shared=new Dictionary<Vector3,int>();
                    for(int i=0;i<vertices.Length;i++)
                        if(!shared.TryAdd(vertices[i],i))parent[Root(i)]=Root(shared[vertices[i]]);
                    var placed=new List<Bounds>();
                    foreach(var stone in Enumerable.Range(0,vertices.Length).GroupBy(Root))
                    {
                        var b=new Bounds(vertices[stone.First()],Vector3.zero);
                        foreach(int i in stone)b.Encapsulate(vertices[i]);
                        var top=b.max.z;
                        foreach(var other in placed)
                        {
                            var overlap=Vector3.Min(b.max,other.max)-Vector3.Max(b.min,other.min);
                            if(overlap.x<.0018f || overlap.y<.0018f || Mathf.Abs(top-other.max.z)>.00014f)continue;
                            top=Mathf.Min(b.max.z+.00016f,other.max.z+.00014f);
                        }
                        float lift=top-b.max.z;
                        if(lift>0)
                        {
                            foreach(int i in stone)vertices[i].z+=lift;
                            b.center+=Vector3.forward*lift;
                        }
                        placed.Add(b);
                    }
                    mesh.vertices=vertices;mesh.RecalculateBounds();
                    continue;
                }
                var uv=paper?new Vector3[vertices.Length]:null;
                var centers=paper?new Vector3[vertices.Length]:null;
                var remove=paper?null:new bool[vertices.Length];
                bool changed=false;
                foreach(var group in Enumerable.Range(0,vertices.Length).GroupBy(Root))
                {
                    if(group.Count()<80)continue;
                    var bounds=new Bounds(vertices[group.First()],Vector3.zero);
                    foreach(int i in group)bounds.Encapsulate(vertices[i]);
                    // The FBX is Z-up. Each paper shell has 15 rows of 18 vertices.
                    var size=bounds.size;
                    if(paper)
                    {
                        if(group.Count()!=270 || Mathf.Abs(size.z/size.x-1.38f)>.05f)continue;
                        // Leave the two collars seated on the original caps.
                        int style=(lantern++ + Mathf.RoundToInt(bounds.center.x*731)) & 3;
                        foreach(int i in group)
                        {
                            var p=vertices[i]-bounds.center;
                            float h=p.z/size.z+.5f;
                            float angle=Mathf.Atan2(p.y,p.x);
                            centers[i]=bounds.center;
                            uv[i]=new Vector3(h,style+1,Mathf.Abs(angle));
                            float radius=new Vector2(p.x,p.y).magnitude;
                            if(radius<1e-6f)continue;
                            float t=Mathf.Abs(2*h-1);
                            float profile=style switch
                            {
                                0=>2*radius/size.x,
                                1=>.74f,                         // slim cylinder
                                2=>1.15f-.65f*t,                 // diamond
                                _=>.92f/Mathf.Max(Mathf.Abs(Mathf.Sin(angle)),Mathf.Abs(Mathf.Cos(angle)))
                            };
                            float scale=Mathf.Lerp(1,profile*.5f*size.x/radius,Mathf.SmoothStep(0,1,(1-t)*4));
                            // Shallow folds between bamboo hoops, tapering into the collars.
                            scale*=1+.018f*Mathf.Cos(14*Mathf.PI*h)*(1-t*t);
                            vertices[i]=bounds.center+new Vector3(p.x*scale,p.y*scale,p.z);
                        }
                    }
                    else
                    {
                        // Only the thin circular hoops, keeping both end caps.
                        if(group.Count()!=114 || size.z>.00016f || Mathf.Abs(size.x-size.y)>.04f*size.x)continue;
                        foreach(int i in group)remove[i]=true;
                    }
                    changed=true;
                }
                if(!changed)continue;
                if(paper)
                {
                    // Split each circumferential edge once, projecting its midpoint back onto the shell.
                    var points=vertices.ToList();
                    var colors=mesh.colors32.ToList();
                    var ribs=uv.ToList();
                    var faces=new List<int>(triangles.Length*2);
                    var splits=new Dictionary<(int,int),int>();
                    for(int j=0;j<triangles.Length;j+=3)
                    {
                        int a=triangles[j],b=triangles[j+1],c=triangles[j+2];
                        if(uv[a].y==0){faces.Add(a);faces.Add(b);faces.Add(c);continue;}
                        if(Mathf.Abs(uv[a].x-uv[b].x)>.0001f)
                        {
                            if(Mathf.Abs(uv[b].x-uv[c].x)<.0001f)(a,b,c)=(b,c,a);
                            else (a,b,c)=(c,a,b);
                        }
                        var key=a<b?(a,b):(b,a);
                        if(!splits.TryGetValue(key,out int mid))
                        {
                            mid=points.Count;splits.Add(key,mid);
                            var p=(vertices[a]+vertices[b])*.5f-centers[a];
                            float angle=Mathf.Abs(Mathf.Atan2(p.y,p.x));
                            float scale=uv[a].y==4?1:1.01543f; // sec(10 degrees)
                            points.Add(centers[a]+new Vector3(p.x*scale,p.y*scale,p.z));
                            ribs.Add(new Vector3(uv[a].x,uv[a].y,angle));
                            colors.Add(colors[a]);
                        }
                        faces.Add(a);faces.Add(mid);faces.Add(c);
                        faces.Add(mid);faces.Add(b);faces.Add(c);
                    }
                    mesh.SetVertices(points);
                    mesh.SetColors(colors);
                    mesh.tangents=null;
                    mesh.SetUVs(0,ribs);
                    mesh.SetTriangles(faces,0);
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                }
                else mesh.triangles=triangles.Where(i=>!remove[i]).ToArray();
            }
            foreach(var part in model.GetComponentsInChildren<MeshFilter>())
            {
                if(part.name.StartsWith("Lane") || part.name.StartsWith("Paving"))continue;
                // Rainwash and Foliage derive their lighting without tangent data.
                part.sharedMesh.tangents=null;
                SetOcclusionAnchors(part.sharedMesh);
                // The four boats and their cargo share material batches with the timber pier.
                if(part.name.StartsWith("Quay") && part.name!="Quay_Stone")
                {
                    var mesh=part.sharedMesh;
                    var centers=new List<Vector3>();
                    mesh.GetUVs(2,centers);
                    mesh.triangles=mesh.triangles.Where(i=>Mathf.Abs(centers[i].y)>=1.736f).ToArray();
                }
                if(part.name=="Litter_Leaf")
                {
                    var bounds=part.sharedMesh.bounds;
                    bounds.Expand(.036f);
                    part.sharedMesh.bounds=bounds;
                }
                if(part.name.EndsWith("_Roof"))PartitionRoof(part);
            }
        }
    }
}
