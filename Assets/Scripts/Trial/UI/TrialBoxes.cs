using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace TomorinTrial
{
    [DefaultExecutionOrder(1100)]
    public sealed class TrialBoxes:MonoBehaviour
    {
        internal TrialGame game;
        internal bool[] categories;
        readonly Wire geometry=new();
        readonly Vector3[] corners=new Vector3[8];
        readonly List<Collider> scenery=new();
        readonly HashSet<Collider> furniture=new();
        readonly Dictionary<Mesh,Mesh> outlines=new();
        readonly Plane[] planes=new Plane[6];
        static readonly int[] edges={0,1,1,3,3,2,2,0,4,5,5,7,7,6,6,4,0,4,1,5,2,6,3,7};
        static readonly Color32 hero=new(81,255,135,255),boss=new(255,72,191,255),enemy=new(187,139,255,255);
        static readonly Color32 playerMove=new(30,246,255,255),bossMove=new(255,58,27,255),enemyMove=new(255,146,100,255);
        static readonly Color32[] buildings={new(74,175,255,192),new(129,153,245,192),new(82,211,213,192)};
        static readonly Color32[] props={new(255,193,50,232),new(255,137,43,232),new(233,240,78,232)};
        int frame=-1;
        float refresh;
        Mesh lines;
        Material material;

        sealed class Wire
        {
            readonly List<Vector3> vertices=new();
            readonly List<Vector4> other=new();
            readonly List<Color32> colors=new();
            readonly List<int> indices=new();
            internal void Clear(){vertices.Clear();other.Clear();colors.Clear();indices.Clear();}
            internal void Line(Vector3 a,Vector3 b,Color32 tint)
            {
                if(a==b)return;
                int i=vertices.Count;
                vertices.Add(a);vertices.Add(a);vertices.Add(b);vertices.Add(b);
                other.Add(new Vector4(b.x,b.y,b.z,-1));other.Add(new Vector4(b.x,b.y,b.z,1));
                other.Add(new Vector4(a.x,a.y,a.z,1));other.Add(new Vector4(a.x,a.y,a.z,-1));
                for(int j=0;j<4;j++)colors.Add(tint);
                indices.Add(i);indices.Add(i+1);indices.Add(i+2);
                indices.Add(i+2);indices.Add(i+1);indices.Add(i+3);
            }
            internal bool Write(Mesh mesh)
            {
                if(vertices.Count==0)return false;
                mesh.Clear();mesh.SetVertices(vertices);mesh.SetUVs(0,other);mesh.SetColors(colors);
                mesh.SetIndices(indices,MeshTopology.Triangles,0);
                return true;
            }
        }
        void Awake()
        {
            lines=new Mesh{indexFormat=IndexFormat.UInt32};lines.MarkDynamic();
            material=new Material(Resources.Load<Shader>("Trial/ColliderLines"));
        }
        void OnDestroy()
        {
            foreach(var mesh in outlines.Values)Destroy(mesh);
            Destroy(lines);Destroy(material);
        }
        void OnDisable(){frame=-1;refresh=0;}
        void BeginFrame()
        {
            if(frame==Time.frameCount)return;
            frame=Time.frameCount;geometry.Clear();
        }
        internal Color32 StrikeColor(TrialFighter source)
        {
            BeginFrame();
            return source is TrialPlayer?playerMove:source is TrialEnemy foe && foe.IsBoss?bossMove:enemyMove;
        }
        internal void StrikeCapsule(Vector3 a,Vector3 b,float radius,Color32 tint)
        {
            tint=tint.Equals(playerMove)?new Color32(183,255,251,255):
                tint.Equals(bossMove)?new Color32(255,101,116,255):new Color32(255,180,150,255);
            var axis=b-a;
            Capsule((a+b)*.5f,axis.sqrMagnitude<.000001f?Vector3.up:axis.normalized,axis.magnitude+2*radius,radius,tint);
        }
        internal void StrikeArc(Vector3 p,Vector3 forward,float radius,float angle,float height,Color32 tint)
        {
            var up=Vector3.up*height;
            int steps=Mathf.CeilToInt(angle/7.5f);
            var previous=p;
            for(int i=0;i<=steps;i++)
            {
                var point=p+Quaternion.AngleAxis(angle*(2f*i/steps-1),Vector3.up)*forward*radius;
                if(i==0 || i==steps || i==steps/2)geometry.Line(point,point+up,tint);
                if(i>0){geometry.Line(previous,point,tint);geometry.Line(previous+up,point+up,tint);}
                if(angle<180 && (i==0 || i==steps)){geometry.Line(p,point,tint);geometry.Line(p+up,point+up,tint);}
                previous=point;
            }
            if(angle<180)geometry.Line(p,p+up,tint);
        }
        internal void StrikeBox(Vector3 center,Vector3 size,Quaternion rotation,Color32 tint)
            =>DrawBox(Matrix4x4.TRS(center,rotation,Vector3.one),Vector3.zero,size,tint);

        void DrawBox(Matrix4x4 matrix,Vector3 center,Vector3 size,Color32 tint)
        {
            var half=size*.5f;
            for(int i=0;i<8;i++)
                corners[i]=matrix.MultiplyPoint3x4(center+new Vector3((i&1)==0?-half.x:half.x,(i&2)==0?-half.y:half.y,(i&4)==0?-half.z:half.z));
            for(int i=0;i<edges.Length;i+=2)geometry.Line(corners[edges[i]],corners[edges[i+1]],tint);
        }
        internal void Prop(Bounds b,int index)=>StrikeBox(b.center,b.size,Quaternion.identity,props[index%props.Length]);
        void Capsule(Vector3 center,Vector3 axis,float height,float radius,Color32 tint)
        {
            var x=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.forward:Vector3.up).normalized;
            var z=Vector3.Cross(axis,x);
            var offset=axis*Mathf.Max(0,height*.5f-radius);
            void Line(Vector3 a,Vector3 b)=>geometry.Line(a,b,tint);
            for(int i=0;i<24;i++)
            {
                float a=i*Mathf.PI/12,b=(i+1)*Mathf.PI/12;
                var u=x*Mathf.Cos(a)+z*Mathf.Sin(a);
                var v=x*Mathf.Cos(b)+z*Mathf.Sin(b);
                if(i%6==0)Line(center+offset+u*radius,center-offset+u*radius);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var p=center+sign*offset;
                    if(sign==1 || offset!=Vector3.zero)Line(p+u*radius,p+v*radius);
                    if(i>=12)continue;
                    var up=axis*sign;
                    Line(p+(x*Mathf.Cos(a)+up*Mathf.Sin(a))*radius,p+(x*Mathf.Cos(b)+up*Mathf.Sin(b))*radius);
                    Line(p+(z*Mathf.Cos(a)+up*Mathf.Sin(a))*radius,p+(z*Mathf.Cos(b)+up*Mathf.Sin(b))*radius);
                }
            }
        }
        void DrawMesh(MeshCollider c,RenderParams render)
        {
            var source=c.sharedMesh;
            if(!source || !source.isReadable)return;
            if(!outlines.TryGetValue(source,out var wire))
            {
                // ResetScenery replaces the street mesh when the trial restarts.
                Mesh stale=null;
                foreach(var pair in outlines)if(!pair.Key){stale=pair.Key;Destroy(pair.Value);break;}
                if(stale is not null)outlines.Remove(stale);
                var triangles=source.triangles;
                var points=source.vertices;
                var normals=new Dictionary<(Vector3,Vector3),Vector3>();
                void Edge(Vector3 a,Vector3 b,Vector3 normal)
                {
                    if(a.x>b.x || a.x==b.x && (a.y>b.y || a.y==b.y && a.z>b.z))(a,b)=(b,a);
                    if(!normals.TryGetValue((a,b),out var first))normals.Add((a,b),normal);
                    else if(Mathf.Abs(Vector3.Dot(normal,first))>.999f)normals[(a,b)]=Vector3.zero;
                }
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var a=points[triangles[i]];var b=points[triangles[i+1]];var d=points[triangles[i+2]];
                    var normal=Vector3.Cross(b-a,d-a).normalized;
                    Edge(a,b,normal);Edge(b,d,normal);Edge(d,a,normal);
                }
                var outline=new Wire();
                foreach(var pair in normals)if(pair.Value!=Vector3.zero)
                {
                    var (a,b)=pair.Key;
                    outline.Line(a,b,buildings[Mathf.Abs(Mathf.RoundToInt((a.x+b.x+a.z+b.z)*.1f)%3)]);
                }
                wire=new Mesh{indexFormat=IndexFormat.UInt32};
                outline.Write(wire);
                wire.UploadMeshData(true);outlines.Add(source,wire);
            }
            Graphics.RenderMesh(render,wire,0,c.transform.localToWorldMatrix);
        }
        void LateUpdate()
        {
            if(game.FishEntering)return;
            BeginFrame();
            var camera=game.CameraRig.View;
            var render=new RenderParams(material){camera=camera,shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false};
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            if(!categories[2])geometry.Clear();
            if(categories[3])game.Effects.DrawProps(this,planes);
            if(Time.unscaledTime>=refresh)
            {
                refresh=Time.unscaledTime+.25f;
                game.GetComponentsInChildren<Collider>(true,scenery);
                furniture.Clear();
                foreach(var c in scenery)
                    if(c is BoxCollider && c.enabled && c.gameObject.activeInHierarchy && c.name=="碰撞" && game.Effects.IsFurniture(c.bounds))
                        furniture.Add(c);
            }
            foreach(var c in scenery)
            {
                if(!c || !c.gameObject.activeInHierarchy || !c.enabled || c.isTrigger || c.excludeLayers.value==-1)continue;
                var bounds=c.bounds;
                if(!GeometryUtility.TestPlanesAABB(planes,bounds))continue;
                if(c is CharacterController motor)
                {
                    if(categories[1])
                    {
                        var actor=motor.GetComponent<TrialFighter>();
                        var color=actor is TrialPlayer?hero:actor is TrialEnemy foe && foe.IsBoss?boss:enemy;
                        Capsule(bounds.center,Vector3.up,bounds.size.y,bounds.extents.x,color);
                    }
                    continue;
                }
                bool item=c is BoxCollider && (c.name=="街巷物件碰撞" || furniture.Contains(c) || c.attachedRigidbody);
                if(!categories[item?3:0])continue;
                var palette=item?props:buildings;
                var tint=palette[Mathf.Abs(c.GetHashCode()%palette.Length)];
                if(c is BoxCollider box)DrawBox(box.transform.localToWorldMatrix,box.center,box.size,tint);
                else if(c is MeshCollider mesh)DrawMesh(mesh,render);
                else if(c is CapsuleCollider capsule)
                {
                    var axis=capsule.direction==0?Vector3.right:capsule.direction==1?Vector3.up:Vector3.forward;
                    var scale=c.transform.lossyScale;
                    int k=capsule.direction;
                    float r=capsule.radius*Mathf.Max(Mathf.Abs(scale[(k+1)%3]),Mathf.Abs(scale[(k+2)%3]));
                    Capsule(bounds.center,c.transform.TransformDirection(axis),capsule.height*Mathf.Abs(scale[k]),r,tint);
                }
                else if(c is SphereCollider)
                {
                    Capsule(bounds.center,Vector3.up,0,bounds.extents.x,tint);
                }
            }
            if(!geometry.Write(lines))return;
            Graphics.RenderMesh(render,lines,0,Matrix4x4.identity);
        }
    }

    public sealed partial class TrialEffects
    {
        internal bool IsFurniture(Bounds box)
        {
            foreach(var batch in market)
            {
                if(!batch.wood || !batch.area.Contains(box.center))continue;
                foreach(var item in batch.items)
                    if(item.Contains(box.center) && box.max.y<=item.max.y+.1f && box.min.y>=item.min.y-.12f)return true;
            }
            return false;
        }
        internal void DrawProps(TrialBoxes boxes,Plane[] planes)
        {
            foreach(var batch in market)
            {
                if(!batch.filter || !batch.filter.gameObject.activeInHierarchy || !GeometryUtility.TestPlanesAABB(planes,batch.area))continue;
                for(int i=0;i<batch.items.Length;i++)
                {
                    var b=batch.items[i];
                    if(b.size==Vector3.zero || batch.cells?[i]!=null || !GeometryUtility.TestPlanesAABB(planes,b))continue;
                    boxes.Prop(b,i);
                }
            }
        }
    }

}
