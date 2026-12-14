using System.Collections.Generic;
using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialEffects
    {
        readonly Queue<MeshFilter> cutPieces=new();
        readonly List<BoxCollider> toppledColliders=new();
        MeshCollider streetCollider;
        Mesh originalStreet,cutStreet;
        Vector3[] streetVertices;
        int[] streetIndices;
        bool collisionDirty;

        bool SplitProp(MarketBatch batch,int item,Bounds box,Vector3 motion,Vector3 from,Vector3 blade,bool dropped)
        {
            if(batch.wood || !batch.fruit && box.size.y>.36f)RemovePropCollision(box);
            var part=batch.source.GetSubMesh(item);
            var matrix=batch.filter.transform.localToWorldMatrix;
            var material=batch.filter.GetComponent<MeshRenderer>().sharedMaterial;
            var axis=Vector3.Cross(Vector3.up,motion);
            if(axis.sqrMagnitude<.01f)axis=Vector3.right;
            var plane=(axis.normalized+Vector3.up*.65f).normalized;
            Vector3 Point(int index)=>matrix.MultiplyPoint3x4(batch.vertices[batch.indices[index]])-box.center;
            float offset=0;
            if(batch.fruit && !dropped)
            {
                // The moving edge defines a plane through the actual contact, even on an off-centre cut.
                plane=Vector3.Cross(blade,motion).normalized;
                if(plane==Vector3.zero)plane=Vector3.ProjectOnPlane(Vector3.up,blade).normalized;
                offset=Vector3.Dot(from-box.center,plane);
                float low=float.MaxValue,high=float.MinValue;
                bool crossed=false;
                var origin=from-box.center;
                for(int j=part.indexStart;j<part.indexStart+part.indexCount;j++)
                {
                    float distance=Vector3.Dot(Point(j),plane)-offset;
                    low=Mathf.Min(low,distance);high=Mathf.Max(high,distance);
                    if(crossed || (j-part.indexStart)%3!=0)continue;
                    // The box can be grazed without the finite blade touching the skin.
                    var a=Point(j);
                    var ab=Point(j+1)-a;var ac=Point(j+2)-a;
                    var p=Vector3.Cross(blade,ac);
                    float det=Vector3.Dot(ab,p);
                    if(Mathf.Abs(det)<1e-9f)continue;
                    var q=Vector3.Cross(origin-a,ab);
                    float u=Vector3.Dot(origin-a,p)/det,v=Vector3.Dot(blade,q)/det;
                    float depth=Vector3.Dot(ac,q)/det;
                    crossed=u>=0 && v>=0 && u+v<=1 && depth>=0 && depth<=1;
                }
                if(!crossed || low>-.004f || high<.004f)return false;
            }
            var polygon=new Vector3[4];
            // Inner shell shares the same cut plane. Join only the rim, leaving the vessel hollow.
            const float inner=.915f;
            var edges=new List<(Vector3 a,Vector3 b)>();
            var contour=new List<Vector3>();
            bool intact=batch.wood || dropped;
            for(int side=intact?1:-1;side<=1;side+=2)
            {
                var normal=plane*side;
                var vertices=new List<Vector3>();
                var colors=new List<Color32>();
                void Triangle(Vector3 a,Vector3 b,Vector3 c,Color32 color)
                {
                    if(Vector3.Cross(b-a,c-a).sqrMagnitude<1e-14f)return;
                    vertices.Add(a);vertices.Add(b);vertices.Add(c);
                    colors.Add(color);colors.Add(color);colors.Add(color);
                }
                void ClipFace(Vector3 a,Vector3 b,Vector3 c,Color32 tint)
                {
                    var prev=c;
                    float dp=Vector3.Dot(prev,normal)-side*offset;
                    int count=0,crossings=0;
                    Vector3 edge=default;
                    for(int k=0;k<3;k++)
                    {
                        var next=k==0?a:k==1?b:c;
                        float dn=Vector3.Dot(next,normal)-side*offset;
                        if((dp>=0)!=(dn>=0))
                        {
                            var cut=Vector3.Lerp(prev,next,dp/(dp-dn));
                            polygon[count++]=cut;
                            if(crossings++==0)edge=cut;
                            else if(batch.wood || batch.fruit)edges.Add((edge,cut));
                            else
                            {
                                var clay=new Color32(215,185,151,255);
                                Triangle(edge,cut,cut*inner,clay);
                                Triangle(edge,cut*inner,edge*inner,clay);
                            }
                        }
                        if(dn>=0)polygon[count++]=next;
                        prev=next;dp=dn;
                    }
                    for(int k=2;k<count;k++)
                    {
                        Triangle(polygon[0],polygon[k-1],polygon[k],tint);
                        if(!batch.wood && !batch.fruit)
                            Triangle(polygon[0]*inner,polygon[k]*inner,polygon[k-1]*inner,
                                Color.Lerp(tint,new Color(.21f,.13f,.09f),.66f));
                    }
                }
                var bottom=Vector3.down*box.extents.y;
                for(int j=part.indexStart;j<part.indexStart+part.indexCount;j+=3)
                {
                    var a=Point(j);var b=Point(j+1);var c=Point(j+2);
                    var tint=batch.tint[batch.indices[j]];
                    if(intact){Triangle(a,b,c,tint);continue;}
                    ClipFace(a,b,c,tint);
                    // The lathed jars have an open bottom ring in the source model.
                    if(batch.fruit)continue;
                    bool lowA=a.y<bottom.y+.0005f,lowB=b.y<bottom.y+.0005f,lowC=c.y<bottom.y+.0005f;
                    if(lowA && lowB && !lowC)ClipFace(b,a,bottom,tint);
                    if(lowB && lowC && !lowA)ClipFace(c,b,bottom,tint);
                    if(lowC && lowA && !lowB)ClipFace(a,c,bottom,tint);
                }
                while(edges.Count>0)
                {
                    var first=edges[^1];
                    edges.RemoveAt(edges.Count-1);
                    contour.Clear();contour.Add(first.a);contour.Add(first.b);
                    while(contour[^1]!=contour[0])
                    {
                        int match=-1;
                        for(int i=0;i<edges.Count;i++)
                            if(edges[i].a==contour[^1] || edges[i].b==contour[^1]){match=i;break;}
                        if(match<0)break;
                        var e=edges[match];
                        contour.Add(e.a==contour[^1]?e.b:e.a);
                        edges.RemoveAt(match);
                    }
                    if(contour.Count<4 || contour[^1]!=contour[0])continue;
                    var center=Vector3.zero;
                    for(int i=1;i<contour.Count;i++)center+=contour[i];
                    center/=contour.Count-1;
                    Color32 grain=Color.Lerp(batch.colors[item],new Color(.81f,.6f,.37f),.56f);
                    for(int i=1;i<contour.Count;i++)
                    {
                        var a=contour[i-1];var b=contour[i];
                        if(Vector3.Dot(Vector3.Cross(a-center,b-center),normal)>0)(a,b)=(b,a);
                        if(!batch.fruit){Triangle(center,a,b,grain);continue;}
                        Color skin=batch.colors[item];
                        Color32 rind=Color.Lerp(skin,new Color(1,.92f,.65f),.74f);
                        Color32 pulp=skin.g>skin.r?new Color(1,.32f,.26f):
                            skin.g<.23f?new Color(1,.89f,.69f):Color.Lerp(skin,new Color(1,.78f,.35f),.54f);
                        var innerA=Vector3.Lerp(center,a,.89f);
                        var innerB=Vector3.Lerp(center,b,.89f);
                        Triangle(a,b,innerB,rind);Triangle(a,innerB,innerA,rind);
                        Triangle(center,innerA,innerB,pulp);
                    }
                }
                if(vertices.Count<12)continue;
                var mesh=new Mesh{name=dropped?"Fallen tableware":batch.fruit?"Split fruit":batch.wood?"Toppled furniture":"Split pottery"};
                var triangles=new int[vertices.Count];
                for(int j=0;j<triangles.Length;j++)triangles[j]=j;
                mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();
                var piece=new GameObject(mesh.name){layer=2};
                piece.transform.SetParent(transform,false);
                piece.transform.position=box.center+normal*.014f;
                var filter=piece.AddComponent<MeshFilter>();
                filter.sharedMesh=mesh;
                piece.AddComponent<MeshRenderer>().sharedMaterial=material;
                var hull=piece.AddComponent<MeshCollider>();
                hull.convex=true;hull.sharedMesh=mesh;
                var body=piece.AddComponent<Rigidbody>();
                body.mass=Mathf.Clamp(box.size.x*box.size.y*box.size.z*(batch.wood?18:9),.12f,7);
                body.maxDepenetrationVelocity=2;
                body.linearVelocity=motion*1.35f+normal*1.15f+Vector3.up*1.2f;
                body.angularVelocity=Vector3.Cross(normal,Vector3.up+motion)*5;
                if(batch.wood)
                {
                    var push=Vector3.ProjectOnPlane(motion,Vector3.up).normalized;
                    if(push==Vector3.zero)push=Vector3.forward;
                    body.linearVelocity=push*2.8f;
                    body.maxAngularVelocity=10;
                    body.angularVelocity=Vector3.Cross(Vector3.up,push)*8.5f;
                }
                if(dropped)
                {
                    body.linearVelocity=Vector3.ProjectOnPlane(motion,Vector3.up)*.9f;
                    body.angularVelocity=Vector3.Cross(Vector3.up,motion)*4;
                }
                if(batch.reeds && side==1)DropPlant(batch,item,filter);
                while(cutPieces.Count>=32)RemovePiece();
                cutPieces.Enqueue(filter);
            }
            return true;
        }

        void RemovePiece()
        {
            var piece=cutPieces.Dequeue();
            if(!piece)return;
            Destroy(piece.sharedMesh);
            Destroy(piece.gameObject);
        }

        void RemovePropCollision(Bounds bounds)
        {
            // Some tea tables also have a standalone movement box outside the street grid.
            foreach(var box in Physics.OverlapBox(bounds.center,bounds.extents,Quaternion.identity,1,QueryTriggerInteraction.Ignore))
            {
                if(box is not BoxCollider furniture || furniture.name!="碰撞" || !bounds.Contains(furniture.bounds.center))continue;
                if(furniture.bounds.max.y>bounds.max.y+.1f || furniture.bounds.min.y<bounds.min.y-.12f)continue;
                furniture.enabled=false;
                toppledColliders.Add(furniture);
            }
            if(!streetCollider)
            {
                foreach(var c in game.World.Root.GetComponentsInChildren<MeshCollider>())
                    if(c.sharedMesh && c.sharedMesh.name=="MarketCollision"){streetCollider=c;break;}
                if(!streetCollider)return;
                originalStreet=streetCollider.sharedMesh;
                streetVertices=originalStreet.vertices;
                streetIndices=originalStreet.triangles;
            }
            // Only the prefix contains five-quad boxes. The remaining triangles are detailed scenery.
            bounds.Expand(new Vector3(.16f,.12f,.16f));
            for(int j=0;j+29<streetIndices.Length;j+=30)
            {
                if(streetIndices[j]<0)continue;
                int start=j/30*20;
                if(streetIndices[j]!=start || streetIndices[j+29]!=start+19)break;
                var cell=new Bounds(streetVertices[start],Vector3.zero);
                for(int k=1;k<20;k++)cell.Encapsulate(streetVertices[start+k]);
                if(!bounds.Contains(cell.center) || cell.max.y>bounds.max.y+.25f)continue;
                System.Array.Fill(streetIndices,-1,j,30);
                collisionDirty=true;
            }
        }

        void RebuildMarketCollision()
        {
            if(!cutStreet)cutStreet=Instantiate(originalStreet);
            cutStreet.triangles=System.Array.FindAll(streetIndices,i=>i>=0);
            streetCollider.sharedMesh=cutStreet;
            collisionDirty=false;
        }

        void ResetCutPieces()
        {
            while(cutPieces.Count>0)RemovePiece();
            foreach(var box in toppledColliders)if(box)box.enabled=true;
            toppledColliders.Clear();
            if(streetCollider)streetCollider.sharedMesh=originalStreet;
            if(cutStreet)Destroy(cutStreet);
            streetCollider=null;streetIndices=null;streetVertices=null;collisionDirty=false;
        }
    }
}
