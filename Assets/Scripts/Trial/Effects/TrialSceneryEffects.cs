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
            public Renderer fruitStems;
            public Mesh originalReeds,remainingReeds;
            public Mesh[] plants;
            public Bounds area;
            public bool fruit,wood;
            public Vector3[] vertices;
            public Color32[] tint;
            public Bounds[] items;
            public List<BoxCollider>[] cells;
            public int[] indices;
            public Color32[] colors;
        }

        readonly List<MarketBatch> market=new();
        ParticleSystem chips,relicFragments;
        Material relicImpact;
        Mesh chipMesh;
        readonly LineRenderer[] scars=new LineRenderer[16];
        int nextScar;
        readonly Vector4[] townCuts=new Vector4[8],cutAxes=new Vector4[8],cutNormals=new Vector4[8];
        int townCutCount;
        Renderer litter;
        MaterialPropertyBlock leafWind;
        readonly Vector4[] gusts=new Vector4[3],headings=new Vector4[3];
        int nextGust;

        internal void StirLeaves(Transform actor,bool left)
        {
            if(!litter)return;
            int slot=nextGust++%gusts.Length;
            var p=actor.position;
            var f=actor.forward;
            gusts[slot]=new Vector4(p.x,p.y,p.z,Time.time);
            headings[slot]=new Vector4(f.x,f.z,left?1:-1,Time.time+1.25f);
            leafWind.SetVectorArray("_LeafGust",gusts);
            leafWind.SetVectorArray("_LeafHeading",headings);
            litter.SetPropertyBlock(leafWind);
        }

        void PrepareMarket()
        {
            Mesh[] sources=null,timber=null,plants=null,baskets=null;
            foreach(var filter in game.World.Root.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.sharedMesh)continue;
                string id=filter.name;
                if(id=="Litter_Leaf")
                {
                    litter=filter.GetComponent<Renderer>();
                    leafWind=new MaterialPropertyBlock();
                    litter.GetPropertyBlock(leafWind);
                    continue;
                }
                bool fruit=id.EndsWith("_Fruit");
                bool wicker=id.EndsWith("_Wicker");
                bool wood=id.EndsWith("_Wood") || wicker;
                if(!wood && !fruit && !id.EndsWith("_Ceramic"))continue;
                var meshes=wicker?(baskets??=Resources.LoadAll<Mesh>("Trial/Models/MarketBaskets")):
                    wood?(timber??=Resources.LoadAll<Mesh>("Trial/Models/MarketWood")):
                    (sources??=Resources.LoadAll<Mesh>("Trial/Models/MarketProps"));
                var source=System.Array.Find(meshes,x=>x.name==id || id=="Fair_Ceramic" && x.name=="MarketProps" ||
                    id=="Inn_Wood" && x.name=="MarketWood" || id=="Quay_Wicker" && x.name=="MarketBaskets");
                bool harvest=id=="Harvest_Fruit";
                // The basket apples and their stems are separate FBX meshes. Each physics submesh includes both.
                if(harvest)source=Resources.Load<Mesh>("Trial/Models/Harvest_Fruit");
                if(!source || !harvest && filter.sharedMesh.vertexCount!=source.vertexCount)continue;
                var colors=source.colors32;
                // The last submesh of each wood or wicker batch holds the fixed pieces.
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
                if(harvest)batch.fruitStems=filter.transform.parent.Find("Harvest_Bark").GetComponent<Renderer>();
                market.Add(batch);
                if(!id.EndsWith("_Ceramic") || !(id.StartsWith("Yard") || id=="Vendors_Ceramic"))continue;
                plants??=Resources.LoadAll<Mesh>("Trial/Models/MarketPlants");
                string reed=id.Replace("_Ceramic","_Reed");
                batch.reeds=filter.transform.parent.Find(reed).GetComponent<MeshFilter>();
                batch.originalReeds=batch.reeds.sharedMesh;
                batch.plants=new Mesh[bounds.Length];
                for(int i=0;i<bounds.Length;i++)batch.plants[i]=System.Array.Find(plants,m=>m.name==reed+"_"+(i+1));
            }
            if(market.Count>0){PrepareMarketCollision();PrepareCutPieces();}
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
                if(batch.fruitStems)batch.fruitStems.enabled=true;
                if(batch.filter)batch.filter.sharedMesh=batch.original;
                Destroy(batch.instance);
            }
            market.Clear();
            if(litter && leafWind!=null)
            {
                System.Array.Clear(headings,0,headings.Length);
                leafWind.SetVectorArray("_LeafHeading",headings);
                litter.SetPropertyBlock(leafWind);
            }
            litter=null;
            nextGust=0;
            ResetCutPieces();
            townCutCount=0;
            Shader.SetGlobalInteger("_TownCutCount",0);
            foreach(var line in scars)if(line)line.enabled=false;
            if(chips)chips.Clear();
            if(relicFragments)relicFragments.Clear();
        }

        internal bool BreakMarket(Vector3 from,Vector3 to,Vector3 travel,bool ember,Bounds? support=null,bool frontCut=false)
        {
            Vector3 delta=to-from;
            var ray=new Ray(from,delta);
            float rangeSq=frontCut?4.6f:2.56f;
            bool hit=false;
            foreach(var batch in market)
            {
                if(support.HasValue && batch.wood)continue;
                if(batch.area.SqrDistance(from)>rangeSq || !batch.filter || !batch.filter.gameObject.activeInHierarchy)continue;
                bool dirty=false;
                for(int i=0;i<batch.items.Length;i++)
                {
                    var box=batch.items[i];
                    if(box.size==Vector3.zero || box.SqrDistance(from)>rangeSq)continue;
                    var shape=box;
                    if(!batch.fruit)box.Expand(batch.wood?.22f:.10f);
                    float d=0;
                    var origin=from;
                    if(frontCut)
                    {
                        // Sweep the forward strip at each prop's height, retaining a finite blade for mesh slicing.
                        var offset=shape.center-from;
                        if(shape.max.y<from.y-.95f || shape.min.y>from.y+1.15f || Vector3.Dot(offset,delta)<=0)continue;
                        origin+=travel*Mathf.Clamp(Vector3.Dot(offset,travel),-.62f,.62f);
                        origin.y=Mathf.Clamp(shape.center.y,from.y-.95f,from.y+1.15f);
                        ray.origin=origin;
                        if(!shape.IntersectRay(ray,out d) || d>delta.magnitude)continue;
                        // Street collision boxes can protrude slightly beyond the visible prop.
                        if(Physics.Linecast(from,ray.GetPoint(d),out var obstacle,1,QueryTriggerInteraction.Ignore) &&
                            shape.SqrDistance(obstacle.point)>.16f*.16f)continue;
                    }
                    else if(support is Bounds top)
                    {
                        var bottom=shape.center-Vector3.up*shape.extents.y;
                        if(batch.fruitStems)
                        {
                            if(Mathf.Abs(shape.center.y-top.max.y)>.16f || !top.Contains(new Vector3(shape.center.x,top.center.y,shape.center.z)))continue;
                        }
                        else if(Mathf.Abs(bottom.y-top.max.y)>.07f || top.SqrDistance(bottom)>.005f)continue;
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
                    if(!SplitProp(batch,i,shape,motion,origin,delta,support.HasValue))continue;
                    batch.items[i]=default;
                    System.Array.Clear(batch.indices,part.indexStart,part.indexCount);
                    Color tint=batch.colors[i];
                    var point=shape.ClosestPoint(ray.GetPoint(d));
                    if(!hit && !support.HasValue)Sound(batch.fruit?"hit":batch.wood?"woodCut":"potCrack",point,.94f+.04f*(i%4));
                    if(!hit && !support.HasValue)ContactSparks(point,motion,-delta.normalized,ember,batch.wood?10:7);
                    if(batch.wood)
                    {
                        WoodMist(point,delta.normalized);
                        BreakMarket(shape.center,shape.center+Vector3.up,travel,ember,shape);
                    }
                    else if(!batch.fruit && !support.HasValue)EmitChips(point,delta.normalized,Color.Lerp(tint,new Color(.89f,.81f,.66f),.4f),6,.045f);
                    dirty=hit=true;
                }
                if(!dirty)continue;
                if(batch.fruitStems)batch.fruitStems.enabled=false;
                batch.instance.SetTriangles(batch.indices,0,false);
                batch.filter.sharedMesh=batch.instance;
            }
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

        internal void SurfaceFeedback(TrialPlayer actor,bool prop)
        {
            if(actor!=game.Player || actor.CombatFrozen)return;
            bool heavy=actor.Action==FighterAction.Heavy;
            if(!TrialNetworkManager.SessionActive)
                actor.HoldCombat(heavy?.083f:prop?.056f:.042f);
            game.CameraRig.Kick(heavy?.46f:prop?.31f:.24f);
            Rumble(heavy?.54f:.23f,.5f,heavy?.12f:.074f);
        }

        void ContactSparks(Vector3 point,Vector3 tangent,Vector3 normal,bool ember,int count)
        {
            if(TrialGraphicsBudget.Performance)count=(count+1)/2;
            var across=Vector3.Cross(normal,tangent);
            for(int i=0;i<count;i++)
            {
                var flight=normal*(1+i%4*.67f)+tangent*(i%4==0?-2:3+i%6)+across*Mathf.Sin(i*2.4f)*2;
                bladeSparks.Emit(new ParticleSystem.EmitParams{
                    position=point+normal*.04f,velocity=flight,
                    startLifetime=.095f+i%6*.034f,startSize=.031f+i%5*.009f,
                    startColor=ember?new Color(1,i%5==0?.26f:.028f,.034f):new Color(.08f,i%5==0?.82f:.57f,1)},1);
            }
        }

        internal Texture BladeMist=>vaporTexture;

        void PrepareFragments()
        {
            if(!relicFragments)
            {
                relicFragments=Instantiate(pool[0],transform);
                relicFragments.name="Relic fragments";
                var main=relicFragments.main;main.maxParticles=192;main.gravityModifier=.68f;
                var shape=relicFragments.shape;shape.enabled=false;
                var color=relicFragments.colorOverLifetime;color.enabled=false;
                var size=relicFragments.sizeOverLifetime;size.enabled=true;
                size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,0));
                relicImpact=new Material(Resources.Load<Shader>("Trial/VFX/RelicImpact"));
                relicFragments.GetComponent<ParticleSystemRenderer>().sharedMaterial=relicImpact;
            }
        }

        internal void BladeMote(Vector3 point,Vector3 tangent,bool ember,int index)
        {
            PrepareFragments();
            float drift=Mathf.Sin(index*3.73f);
            var rise=Vector3.up*(ember?1.45f+drift:.23f+drift*.82f);
            relicFragments.Emit(new ParticleSystem.EmitParams{
                position=point+Vector3.up*(.064f*drift),
                velocity=tangent*(1.32f+drift)+rise,
                startLifetime=.17f+.036f*(index%5),startSize=(ember?.079f:.086f)+.031f*drift,
                startColor=ember?Color.red:Color.blue,rotation=index*137.5f,angularVelocity=drift*310},1);
            if(index%4==1)
                vapor.Emit(new ParticleSystem.EmitParams{
                    position=point,velocity=rise*.35f+tangent*.64f,
                    startSize=.45f+.11f*drift,startLifetime=.18f+.07f*drift,
                    startColor=ember?new Color(1,.035f,.012f,.34f):new Color(.42f,.84f,1,.54f)},1);
        }

        void RelicBurst(Vector3 origin,Vector3 normal,Vector3 tangent,bool ember,bool metal)
        {
            PrepareFragments();
            if(!InkMainMenu.ReducedMotion)
            {
                contactLight.transform.position=origin+normal*.24f;
                contactLight.color=ember?new Color(1,.09f,.06f):new Color(.12f,.5f,1);
                lightPeak=metal?5.2f:3.8f;
                contactLight.intensity=lightPeak;
                lightUntil=Time.unscaledTime+.115f;
                // Green selects the short central flare. Red and blue identify the emitting hand.
                relicFragments.Emit(new ParticleSystem.EmitParams{position=origin,velocity=Vector3.zero,
                    startLifetime=.14f,startSize=.88f,rotation=Random.Range(-35,35),startColor=ember?Color.yellow:Color.cyan},1);
            }
            var side=Vector3.Cross(normal,tangent);
            ContactSparks(origin,tangent,normal,ember,metal?30:19);
            int count=TrialGraphicsBudget.Performance?8:16;
            for(int i=0;i<count;i++)
            {
                bool fleck=i%3!=0;
                var spread=Random.insideUnitCircle;
                var drift=tangent*(spread.x+.47f)+side*spread.y*.83f;
                var velocity=normal*Random.Range(.45f,2.15f)+drift*Random.Range(1.2f,4.1f);
                velocity.y+=ember?1.25f:.46f;
                relicFragments.Emit(new ParticleSystem.EmitParams{
                    position=origin+tangent*Random.Range(-.15f,.15f),velocity=velocity,
                    startLifetime=Random.Range(.22f,ember?.64f:.48f),
                    startSize=fleck?Random.Range(.035f,.082f):Random.Range(.10f,.19f),
                    startColor=ember?Color.red:Color.blue,rotation=Random.Range(0,360),angularVelocity=Random.Range(-520,520)},1);
            }
        }

        internal bool StrikeSurface(RaycastHit hit,Vector3 travel,bool ember)
        {
            var surface=hit.collider;
            if(!surface.transform.IsChildOf(game.World.Root))return false;
            string id=surface.name;
            if(id.Contains("Edge") || id.Contains("界") || id=="Landing" || id=="WalkableCourt")return false;
            // Town colliders share a name. Low stall boxes and narrow timber posts
            // use wood, masonry walls use stone. Exclude the map perimeter.
            var size=surface.bounds.size;
            bool town=id=="碰撞" || id=="街巷物件碰撞";
            if(surface is BoxCollider && town && (size.x>80 || size.z>80) && size.y>3)return false;
            bool wood=id.Contains("树干") || id.Contains("Bark") || id.Contains("Wood") || id.Contains("木") ||
                town && size.y>.85f && (size.y<1.65f || size.x<.6f && size.z<.6f);
            bool metal=id.Contains("Bronze") || id.Contains("Metal") || id.Contains("钟");
            if(!town && !wood && !metal && !surface.GetComponent<MeshRenderer>())return false;
            Sound(wood?"woodCut":metal?"parry":"stoneClash",hit.point,.95f+(float)audioRandom.NextDouble()*.1f);
            var tangent=Vector3.ProjectOnPlane(travel,hit.normal).normalized;
            if(tangent.sqrMagnitude<.01f)tangent=Vector3.Cross(hit.normal,Mathf.Abs(hit.normal.y)>.9f?Vector3.right:Vector3.up).normalized;
            RelicBurst(hit.point+hit.normal*.105f,hit.normal,tangent,ember,metal);
            if(town || id.Contains("树干"))
            {
                // Project onto the visible material; the street collision grid is coarser than the walls.
                int slot=townCutCount++%townCuts.Length;
                townCuts[slot]=new Vector4(hit.point.x,hit.point.y,hit.point.z,wood?1:0);
                cutAxes[slot]=tangent;
                cutAxes[slot].w=ember?1:0;
                cutNormals[slot]=hit.normal;
                cutNormals[slot].w=Time.time;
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
                // Split the faces so each flying chip catches a different amount of light.
                Vector3[] corners={new(-.54f,-.16f,-.30f),new(.41f,-.29f,-.25f),new(.35f,-.21f,.33f),
                    new(-.35f,-.14f,.26f),new(-.32f,.32f,-.13f),new(.24f,.18f,-.23f),new(.12f,.28f,.25f)};
                int[] faces={0,1,2,0,2,3,0,4,5,0,5,1,1,5,6,1,6,2,2,6,3,3,6,4,3,4,0,4,6,5};
                var vertices=new Vector3[faces.Length];
                var shades=new Color[faces.Length];
                for(int i=0;i<faces.Length;i++)
                {
                    vertices[i]=corners[faces[i]];
                    float shade=.35f+.65f*((i/3*7)%10)/9;
                    shades[i]=new Color(shade,shade,shade);
                    faces[i]=i;
                }
                chipMesh.vertices=vertices;
                chipMesh.triangles=faces;
                chipMesh.colors=shades;
                chipMesh.RecalculateNormals();
                var renderer=chips.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial=particles;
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
