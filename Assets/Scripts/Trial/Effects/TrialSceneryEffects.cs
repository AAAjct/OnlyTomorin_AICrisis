using System.Collections.Generic;
using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialEffects
    {
        // MarketProps preserves the FBX vertices but splits each connected object
        // into a submesh. Only clone a damaged batch and render it as one surface.
        sealed class MarketBatch
        {
            public MeshFilter filter;
            public Mesh original,source,instance;
            public MeshFilter reeds;
            public Mesh originalReeds,remainingReeds;
            public Mesh[] plants;
            public Bounds area;
            public bool fruit,wood;
            public Vector3[] vertices;
            public Color32[] tint;
            public Bounds[] items;
            public int[] indices;
            public Color32[] colors;
        }

        readonly List<MarketBatch> market=new();
        ParticleSystem chips;
        Mesh chipMesh;
        readonly LineRenderer[] scars=new LineRenderer[16];
        int nextScar;
        readonly Vector4[] townCuts=new Vector4[8],cutAxes=new Vector4[8],cutNormals=new Vector4[8];
        int townCutCount;

        void PrepareMarket()
        {
            Mesh[] sources=null,timber=null,plants=null;
            foreach(var filter in game.World.Root.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.sharedMesh)continue;
                string id=filter.name;
                bool fruit=id.EndsWith("_Fruit");
                bool wood=id.EndsWith("_Wood");
                if(!wood && !fruit && !id.EndsWith("_Ceramic"))continue;
                var meshes=wood?(timber??=Resources.LoadAll<Mesh>("Trial/Models/MarketWood")):
                    (sources??=Resources.LoadAll<Mesh>("Trial/Models/MarketProps"));
                var source=System.Array.Find(meshes,x=>x.name==id || id=="Fair_Ceramic" && x.name=="MarketProps" ||
                    id=="Inn_Wood" && x.name=="MarketWood");
                if(!source || filter.sharedMesh.vertexCount!=source.vertexCount)continue;
                var colors=source.colors32;
                // Timber's final submesh holds the building and other fixed pieces.
                var bounds=new Bounds[source.subMeshCount-(wood?1:0)];
                var tints=new Color32[bounds.Length];
                var matrix=filter.transform.localToWorldMatrix;
                for(int i=0;i<bounds.Length;i++)
                {
                    var part=source.GetSubMesh(i);
                    var b=part.bounds;
                    var box=new Bounds(matrix.MultiplyPoint3x4(b.center),Vector3.zero);
                    for(int j=0;j<8;j++)box.Encapsulate(matrix.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,
                        new Vector3((j&1)==0?-1:1,(j&2)==0?-1:1,(j&4)==0?-1:1))));
                    bounds[i]=box;
                    tints[i]=colors[part.firstVertex];
                }
                var batch=new MarketBatch{filter=filter,original=filter.sharedMesh,fruit=fruit,wood=wood,
                    source=source,items=bounds,area=filter.GetComponent<Renderer>().bounds,colors=tints};
                market.Add(batch);
                if(!id.EndsWith("_Ceramic") || !(id.StartsWith("Yard") || id=="Vendors_Ceramic"))continue;
                plants??=Resources.LoadAll<Mesh>("Trial/Models/MarketPlants");
                string reed=id.Replace("_Ceramic","_Reed");
                batch.reeds=filter.transform.parent.Find(reed).GetComponent<MeshFilter>();
                batch.originalReeds=batch.reeds.sharedMesh;
                batch.plants=new Mesh[bounds.Length];
                for(int i=0;i<bounds.Length;i++)batch.plants[i]=System.Array.Find(plants,m=>m.name==reed+"_"+(i+1));
            }
        }

        internal void ResetScenery()
        {
            ReleaseMarket();
            PrepareMarket();
        }

        void ReleaseMarket()
        {
            foreach(var batch in market)
            {
                if(batch.remainingReeds)
                {
                    if(batch.reeds)batch.reeds.sharedMesh=batch.originalReeds;
                    Destroy(batch.remainingReeds);
                }
                if(!batch.instance)continue;
                if(batch.filter)batch.filter.sharedMesh=batch.original;
                Destroy(batch.instance);
            }
            market.Clear();
            ResetCutPieces();
            townCutCount=0;
            Shader.SetGlobalInteger("_TownCutCount",0);
            foreach(var line in scars)if(line)line.enabled=false;
            if(chips)chips.Clear();
        }

        internal bool BreakMarket(Vector3 from,Vector3 to,Vector3 travel,Bounds? support=null)
        {
            Vector3 delta=to-from;
            var ray=new Ray(from,delta);
            bool hit=false;
            foreach(var batch in market)
            {
                if(support.HasValue && batch.wood)continue;
                if(batch.area.SqrDistance(from)>2.56f || !batch.filter || !batch.filter.gameObject.activeInHierarchy)continue;
                bool dirty=false;
                for(int i=0;i<batch.items.Length;i++)
                {
                    var box=batch.items[i];
                    if(box.size==Vector3.zero || box.SqrDistance(from)>2.56f)continue;
                    var shape=box;
                    if(!batch.fruit)box.Expand(batch.wood?.22f:.10f);
                    float d=0;
                    if(support is Bounds top)
                    {
                        var bottom=shape.center-Vector3.up*shape.extents.y;
                        if(Mathf.Abs(bottom.y-top.max.y)>.07f || top.SqrDistance(bottom)>.005f)continue;
                    }
                    else if(!box.IntersectRay(ray,out d) || d>delta.magnitude)continue;
                    if(!batch.instance)
                    {
                        batch.instance=Instantiate(batch.source);
                        batch.indices=batch.source.triangles;
                        batch.instance.subMeshCount=1;
                    }
                    var part=batch.source.GetSubMesh(i);
                    batch.vertices??=batch.source.vertices;
                    batch.tint??=batch.source.colors32;
                    var motion=travel.sqrMagnitude>.00001f?travel.normalized:delta.normalized;
                    if(!SplitProp(batch,i,shape,motion,from,delta,support.HasValue))continue;
                    batch.items[i]=default;
                    System.Array.Clear(batch.indices,part.indexStart,part.indexCount);
                    Color tint=batch.colors[i];
                    var point=shape.ClosestPoint(ray.GetPoint(d));
                    if(!hit && !support.HasValue)Sound(batch.fruit?"hit":batch.wood?"woodCut":"potCrack",point,.94f+.04f*(i%4));
                    if(batch.wood)
                    {
                        WoodMist(point,delta.normalized);
                        BreakMarket(shape.center,shape.center+Vector3.up,travel,shape);
                    }
                    else if(!batch.fruit && !support.HasValue)EmitChips(point,delta.normalized,Color.Lerp(tint,new Color(.89f,.81f,.66f),.4f),6,.045f);
                    dirty=hit=true;
                }
                if(!dirty)continue;
                batch.instance.SetTriangles(batch.indices,0,false);
                batch.filter.sharedMesh=batch.instance;
            }
            if(collisionDirty)RebuildMarketCollision();
            return hit;
        }

        void DropPlant(MarketBatch batch,int item,MeshFilter fragment)
        {
            // The plant uses the same FBX coordinate system as its pot. Carry it with one fragment.
            var plant=new GameObject("Fallen leaves");
            plant.transform.SetParent(batch.reeds.transform,false);
            plant.AddComponent<MeshFilter>().sharedMesh=batch.plants[item];
            plant.AddComponent<MeshRenderer>().sharedMaterial=batch.reeds.GetComponent<MeshRenderer>().sharedMaterial;
            plant.transform.SetParent(fragment.transform,true);
            var remaining=new List<CombineInstance>();
            if(batch.reeds.name=="Vendors_Reed")remaining.Add(new CombineInstance{mesh=Resources.Load<Mesh>("Trial/Models/MarketPlants")});
            for(int i=0;i<batch.items.Length;i++)
                if(i!=item && batch.items[i].size!=Vector3.zero)remaining.Add(new CombineInstance{mesh=batch.plants[i]});
            if(!batch.remainingReeds)batch.remainingReeds=new Mesh{name="Remaining plants"};
            batch.remainingReeds.Clear();
            if(remaining.Count>0)batch.remainingReeds.CombineMeshes(remaining.ToArray(),true,false);
            batch.reeds.sharedMesh=batch.remainingReeds;
        }

        internal bool StrikeSurface(RaycastHit hit,Vector3 travel)
        {
            var surface=hit.collider;
            if(!surface.transform.IsChildOf(game.World.Root))return false;
            string id=surface.name;
            if(id.Contains("Edge") || id.Contains("界") || id=="Landing" || id=="WalkableCourt")return false;
            // Town colliders share a name. Low stall boxes and narrow timber posts
            // use wood, masonry walls use stone. Exclude the map perimeter.
            var size=surface.bounds.size;
            bool town=id=="碰撞" || id=="街巷物件碰撞";
            if(town && (size.x>80 || size.z>80) && size.y>3)return false;
            bool wood=id.Contains("树干") || id.Contains("Bark") || id.Contains("Wood") || id.Contains("木") ||
                town && size.y>.85f && (size.y<1.65f || size.x<.6f && size.z<.6f);
            bool metal=id.Contains("Bronze") || id.Contains("Metal") || id.Contains("钟");
            if(!town && !wood && !metal && !surface.GetComponent<MeshRenderer>())return false;
            Sound(wood?"woodCut":metal?"parry":"stoneClash",hit.point,.95f+(float)audioRandom.NextDouble()*.1f);
            var tangent=Vector3.ProjectOnPlane(travel,hit.normal).normalized;
            if(tangent.sqrMagnitude<.01f)tangent=Vector3.Cross(hit.normal,Mathf.Abs(hit.normal.y)>.9f?Vector3.right:Vector3.up).normalized;
            if(wood)WoodMist(hit.point,hit.normal);
            else
            {
                var side=Vector3.Cross(hit.normal,tangent);
                var origin=hit.point+hit.normal*.045f;
                contactLight.transform.position=origin+hit.normal*.24f;
                lightPeak=metal?5.4f:3.6f;
                contactLight.intensity=lightPeak;
                lightUntil=Time.unscaledTime+.115f;
                for(int i=0;i<(metal?42:28);i++)
                {
                    float angle=i*2.4f+Time.time*7;
                    bool flare=i%5==0;
                    var fan=tangent*(.48f+Mathf.Cos(angle))+side*Mathf.Sin(angle)*.74f;
                    hotSparks.Emit(new ParticleSystem.EmitParams{position=origin,
                        velocity=hit.normal*(1.2f+i%4*.63f)+fan*(flare?5.3f:2.2f+i%6*.42f),
                        startLifetime=flare?.12f:.19f+i%7*.032f,startSize=flare?.057f:.018f+i%4*.006f,
                        startColor=flare?new Color(1,.9f,.55f):new Color(1,.32f+.08f*(i%6),.065f)},1);
                }
            }
            if(town || id.Contains("树干"))
            {
                // Project onto the visible material; the street collision grid is coarser than the walls.
                int slot=townCutCount++%townCuts.Length;
                townCuts[slot]=new Vector4(hit.point.x,hit.point.y,hit.point.z,wood?1:0);
                cutAxes[slot]=tangent;
                cutNormals[slot]=hit.normal;
                Shader.SetGlobalVectorArray("_TownCuts",townCuts);
                Shader.SetGlobalVectorArray("_TownCutAxes",cutAxes);
                Shader.SetGlobalVectorArray("_TownCutNormals",cutNormals);
                Shader.SetGlobalInteger("_TownCutCount",Mathf.Min(townCutCount,townCuts.Length));
                return true;
            }
            var line=scars[nextScar];
            if(!line)
            {
                line=scars[nextScar]=new GameObject("Surface cut").AddComponent<LineRenderer>();
                line.transform.SetParent(transform,false);
                line.sharedMaterial=particles;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                line.alignment=LineAlignment.TransformZ;
                line.positionCount=3;
                line.widthCurve=new AnimationCurve(new Keyframe(0,0),new Keyframe(.48f,1),new Keyframe(1,0));
            }
            nextScar=(nextScar+1)%scars.Length;
            var point=hit.point+hit.normal*.009f;
            line.transform.rotation=Quaternion.LookRotation(hit.normal);
            line.startColor=line.endColor=wood?new Color(.38f,.18f,.06f):new Color(.18f,.17f,.16f);
            line.widthMultiplier=wood?.034f:.019f;
            for(int i=0;i<3;i++)line.SetPosition(i,point+tangent*((i-1)*(wood?.19f:.105f)));
            line.enabled=true;
            return true;
        }

        void WoodMist(Vector3 point,Vector3 direction)
        {
            for(int i=0;i<7;i++)
                vapor.Emit(new ParticleSystem.EmitParams{position=point,
                    velocity=direction*.31f+new Vector3(Mathf.Cos(i*2.4f),.6f+i*.2f,Mathf.Sin(i*2.4f))*.37f,
                    startSize=.13f+i*.023f,startLifetime=.19f+i*.034f,startColor=new Color(1,.98f,.92f,.38f)},1);
        }

        void EmitChips(Vector3 point,Vector3 normal,Color tint,int count,float size)
        {
            if(!chips)
            {
                chips=Instantiate(pool[0],transform);
                chips.name="Scenery fragments";
                var shape=chips.shape;shape.enabled=false;
                var main=chips.main;main.gravityModifier=1;main.maxParticles=112;
                var color=chips.colorOverLifetime;color.enabled=false;
                var spin=chips.rotationOverLifetime;spin.enabled=true;spin.z=new ParticleSystem.MinMaxCurve(-14,14);
                var collision=chips.collision;collision.enabled=true;collision.type=ParticleSystemCollisionType.World;
                collision.collidesWith=1;collision.bounce=.31f;collision.dampen=.43f;
                collision.quality=ParticleSystemCollisionQuality.High;
                var shrink=chips.sizeOverLifetime;shrink.enabled=true;
                shrink.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,1),new Keyframe(.73f,1),new Keyframe(1,0)));
                chipMesh=new Mesh{name="Scenery shard"};
                chipMesh.vertices=new[]{new Vector3(-.6f,-.2f,0),new Vector3(.56f,-.14f,0),new Vector3(.21f,.35f,0),new Vector3(.07f,.1f,.21f)};
                chipMesh.triangles=new[]{0,2,1,0,1,3,1,2,3,2,0,3};
                chipMesh.RecalculateNormals();
                var renderer=chips.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode=ParticleSystemRenderMode.Mesh;renderer.mesh=chipMesh;
            }
            for(int i=0;i<count;i++)
            {
                float a=i*2.4f;
                var velocity=normal*(.7f+i%3*.4f)+new Vector3(Mathf.Sin(a)*1.6f,1.1f+i%5*.52f,Mathf.Cos(a)*1.6f);
                chips.Emit(new ParticleSystem.EmitParams{position=point,velocity=velocity,startColor=tint,
                    startSize=size*(.65f+.17f*(i%5)),startLifetime=.8f+i%6*.12f,rotation=i*71},1);
            }
        }
    }
}
