using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialRig
    {
        Transform backSheaths,iceSocket,emberSocket,cuttingBlade;
        Quaternion transitionEmber=Quaternion.identity;
        internal bool HasDualBlades=>offhandWeapon;

        void MountSheaths()
        {
            backSheaths=new GameObject("冰焰双鞘").transform;
            backSheaths.SetParent(transform,false);
            backSheaths.localPosition=new Vector3(0,.82f,-.355f);
            backSheaths.localRotation=Quaternion.Euler(16,0,0);
            backSheaths.SetParent(spine,true);
            var tint=new MaterialPropertyBlock();
            for(int side=-1;side<=1;side+=2)
            {
                var socket=TrialWorld.SwordScabbard(backSheaths);
                if(side>0)iceSocket=socket;else emberSocket=socket;
                socket.name=side>0?"冰鞘":"焰鞘";
                socket.localRotation=Quaternion.Euler(0,0,180-side*51);
                socket.localPosition=socket.localRotation*Vector3.down*.563f+Vector3.forward*(side*.033f);
                var surface=socket.GetComponentInChildren<MeshRenderer>();
                surface.transform.localRotation=Quaternion.identity;
                surface.GetComponent<MeshFilter>().sharedMesh=Resources.Load<Mesh>("Trial/Models/RelicSheath");
                tint.SetColor("_BaseColor",side>0?new Color(.27f,.77f,1):new Color(.88f,.12f,.10f));
                surface.SetPropertyBlock(tint,2);
                tint.SetColor("_BaseColor",side>0?new Color(.78f,.69f,.46f):new Color(.75f,.47f,.23f));
                surface.SetPropertyBlock(tint,0);
            }
        }

        // The short flippers lift the hilts, then the blades clear the open backs sideways.
        void GuideBlade(bool right,Quaternion drawn)
        {
            var blade=right?weapon:offhandWeapon;
            var grip=right?RightHand:leftHand;
            var socket=right?iceSocket:emberSocket;
            float side=right?1:-1;
            float s=right?sheathProgress:emberSheath;
            if(s<=0)
            {
                var center=GripCenter(grip);
                if(player && player.Action==FighterAction.Light && player.Combo==TrialPlayer.AirPierce)
                {
                    // Remove the small bob caused by the wrist rotating around the flipper.
                    float level=Ease(0,.09f,player.Progress)*(1-Ease(.40f,.86f,player.Progress));
                    center.y=Mathf.Lerp(center.y,transform.position.y+.89f,level);
                }
                blade.SetPositionAndRotation(center,drawn);
                return;
            }
            float reach=Ease(0,.49f,s)*(1-Ease(.73f,1,s));
            float lift=Ease(.45f,.72f,s);
            Vector3 raised=socket.position-socket.up*(.085f*(1-lift));
            Vector3 outside=transform.TransformPoint(new Vector3(side*.75f,1.02f,-.07f));
            Vector3 target=Vector3.Lerp(outside,raised,Ease(.25f,.58f,s));
            if(reach>0)
            {
                Vector3 hint=transform.TransformPoint(new Vector3(side*.91f,1.03f,.16f));
                SolveArm(right?rightArm:leftArm,right?rightElbow:leftElbow,grip,
                    Vector3.Lerp(grip.position,target,reach),hint);
            }
            Quaternion open=transform.rotation*Quaternion.Euler(89,side*67,0);
            var rotation=Quaternion.Slerp(Quaternion.Slerp(drawn,open,Ease(0,.34f,s)),
                socket.rotation,Ease(.30f,.55f,s));
            blade.SetPositionAndRotation(Vector3.Lerp(GripCenter(grip),raised,Ease(.43f,.58f,s)),rotation);
        }

        // The hand bone sits on the leading edge of the flipper, outside the visual grip.
        static Vector3 GripCenter(Transform grip)=>grip.position-grip.forward*.037f+grip.up*.022f;

        TrialEffects scenery;
        struct BladeSweep
        {
            public bool sampled,struck;
            public Vector3 grip,tip,water;
            public float waterTime;
        }
        BladeSweep mainSweep,otherSweep;
        bool checkedFront,touchedProp,contactHeld,secondThrust;
        readonly RaycastHit[] surfaceHits=new RaycastHit[12];

        Vector3 lastWaterPosition;
        float stepDistance;
        bool leftStep;

        void WaterSteps()
        {
            var point=player.transform.position;
            var travel=Vector3.ProjectOnPlane(point-lastWaterPosition,Vector3.up);
            lastWaterPosition=point;
            float distance=travel.magnitude;
            if(!player.Alive || distance>1.5f || !scenery.OverWater(point) || !scenery.NearSurface(point,.2f))
            {stepDistance=0;return;}
            bool dodge=player.Action==FighterAction.Dodge;
            stepDistance+=distance;
            float spacing=dodge?.55f:Mathf.Lerp(.85f,1.38f,Mathf.Clamp01(player.MoveBlend));
            if(stepDistance<spacing || distance<.001f)return;
            stepDistance%=spacing;
            leftStep=!leftStep;
            var foot=leftStep?leftFoot:rightFoot;
            if(foot && !dodge)point=foot.position;
            float speed=Mathf.Clamp01(distance/Mathf.Max(.001f,Time.deltaTime*7));
            scenery.SurfaceSplash(point,-travel.normalized*(.35f+speed*1.35f),dodge?.53f:.18f+speed*.18f,dodge?11:4+(int)(speed*5));
        }

        bool ForwardLight=>player.Action==FighterAction.Light && TrialPlayer.GroundLight(player.Combo);

        bool StrikeScenery(RaycastHit hit,Vector3 travel,bool ember)
        {
            if(hit.normal.y>.5f)return false;
            return scenery.StrikeSurface(hit,travel,ember);
        }

        void ContactScenery(bool changed)
        {
            if(!scenery)
            {
                scenery=GetComponentInParent<TrialEffects>();
                if(scenery && cutMaterial)cutMaterial.SetTexture("_Mist",scenery.BladeMist);
            }
            if(!scenery)return;
            WaterSteps();
            bool heavy=player.Action==FighterAction.Heavy;
            if(!heavy && player.Action!=FighterAction.Light)return;
            bool staggered=player.Combo is TrialPlayer.DoubleFang or TrialPlayer.FrostfireFinish;
            bool follow=player.Combo==TrialPlayer.DoubleFang && player.Progress>.41f || player.FlameStrike;
            if(changed || follow!=secondThrust)
            {
                mainSweep=otherSweep=default;
                checkedFront=touchedProp=contactHeld=false;
                secondThrust=follow;
            }
            if(sheathProgress>.22f || player.Combo==TrialPlayer.TwinDive)return;
            var (first,second)=Score(player.Combo,heavy);
            var stroke=follow?second:first;
            bool active=player.AttackActive || player.Combo==TrialPlayer.DoubleFang && player.Progress>=stroke.beat;
            var blade=cuttingBlade;
            if(!blade && active)blade=stroke.left && offhandWeapon?offhandWeapon:weapon;
            if(blade && blade.gameObject.activeInHierarchy)SweepSurface(blade,ref mainSweep);
            if(!staggered && offhandWeapon && second.radius>0 && emberSheath<=.22f &&
                Mathf.Abs(player.Progress-second.beat)<=second.half)
                SweepSurface(second.left?offhandWeapon:weapon,ref otherSweep);
            if(!active)return;
            // Check the forward strip once, even when the target is already inside the moving grip.
            if(!checkedFront)
            {
                checkedFront=true;
                var chest=player.transform.position+Vector3.up;
                var forward=player.transform.forward;
                var tangent=transform.TransformDirection(stroke.Tangent);
                var across=transform.right*(Vector3.Dot(tangent,transform.right)<0?-1:1);
                touchedProp|=scenery.BreakMarket(chest,chest+forward*1.68f,across,blade==offhandWeapon,frontCut:true);
                if(!mainSweep.struck && !otherSweep.struck && Physics.CapsuleCast(chest-Vector3.up*(ForwardLight?.32f:.85f),chest+Vector3.up*(ForwardLight?.45f:1.05f),
                    .1f,forward,out var hit,1.58f,1,QueryTriggerInteraction.Ignore))
                    mainSweep.struck=StrikeScenery(hit,tangent,blade==offhandWeapon);
            }
            if(!contactHeld && (touchedProp || mainSweep.struck || otherSweep.struck))
            {
                contactHeld=true;
                scenery.SurfaceFeedback(player,touchedProp);
            }
        }

        void SweepSurface(Transform blade,ref BladeSweep last)
        {
            Vector3 grip=blade.position+blade.up*.14f,tip=blade.position+blade.up*.99f;
            if(!last.sampled)
            {
                last.grip=grip;last.tip=last.water=tip;last.waterTime=Time.time;last.sampled=true;
            }
            var travel=tip-last.tip;
            float elapsed=Time.time-last.waterTime;
            if(elapsed>0 && (elapsed>=.045f || (tip-last.water).sqrMagnitude>.36f || (tip.y<last.water.y && scenery.NearSurface(tip,.12f))))
            {
                if(scenery.NearSurface(player.transform.position,.3f) && scenery.OverWater(player.transform.position))
                    scenery.SwordWake(last.water,tip,elapsed,player.Action==FighterAction.Heavy);
                last.water=tip;last.waterTime=Time.time;
            }
            int steps=Mathf.Clamp(Mathf.CeilToInt(travel.magnitude/.14f),1,10);
            for(int i=1;i<=steps;i++)
            {
                float f=i/(float)steps;
                var from=Vector3.Lerp(last.grip,grip,f);
                var to=Vector3.Lerp(last.tip,tip,f);
                touchedProp|=scenery.BreakMarket(from,to,travel,blade==offhandWeapon);
                if(last.struck)continue;
                var chest=transform.position+Vector3.up;
                if(Physics.Linecast(chest,from,out var near,1,QueryTriggerInteraction.Ignore) && StrikeScenery(near,travel,blade==offhandWeapon))
                {last.struck=true;continue;}
                int n=Physics.SphereCastNonAlloc(from,.055f,(to-from).normalized,surfaceHits,Vector3.Distance(from,to),1,QueryTriggerInteraction.Ignore);
                for(int j=0;j<n;j++)
                    if(surfaceHits[j].distance>0 && StrikeScenery(surfaceHits[j],travel,blade==offhandWeapon))
                    {last.struck=true;break;}
            }
            last.grip=grip;last.tip=tip;
        }

        static bool DualSequence(int move)=>move is 0 or 15 or 18 or 19 or TrialPlayer.CrossDraw or
            TrialPlayer.LowReap or TrialPlayer.DoubleFang or TrialPlayer.GatheredPierce or
            TrialPlayer.ThreadPierce or TrialPlayer.RetreatDraw or TrialPlayer.FlowingSweep or TrialPlayer.ParryMirror;

        void DualPose(int move,bool heavy,float p,ref Vector3 hand,ref Vector3 offhand,
            ref Quaternion? ice,ref Quaternion? ember,ref float lean,ref float twist,ref float bank)
        {
            bool pair=move is TrialPlayer.DoubleFang or TrialPlayer.ParryMirror;
            bool second=pair && p>=.415f;
            bool left=offhandWeapon && (pair?!second:move is 18 or TrialPlayer.CrossDraw or TrialPlayer.FlowingSweep or TrialPlayer.GatheredPierce);
            bool low=move==TrialPlayer.LowReap;
            bool thrust=move is TrialPlayer.ThreadPierce or TrialPlayer.GatheredPierce;
            bool rising=move is 18 or TrialPlayer.CrossDraw || pair && !second;
            float side=left?-1:1;
            float beat=move==TrialPlayer.ChaseRoll?.49f:move==TrialPlayer.MountainBreak?.45f:pair?(second?.59f:.24f):heavy?.33f:TrialPlayer.IsAdvancingCut(move)?.30f:.22f;
            float start=pair?(second?.415f:0):0;
            float end=pair && !second?.415f:1;
            float wind=Ease(start,beat-(pair?.095f:.13f),p);
            float release=Ease(beat+(pair?.074f:.15f),end,p);
            float weight=wind*(1-release);
            float half=pair?.112f:heavy?.165f:.128f;
            float swing=Ease(beat-half,beat+half,p);
            float turn=Ease(beat-half-.045f,beat+half-.012f,p);
            float drive=Mathf.Sin(swing*Mathf.PI);
            float dip=low?.16f:heavy?.085f:.046f;
            float slope=move is 16 or TrialPlayer.FlowingSweep?0:rising?-.32f:low?.025f:move==19?.43f:heavy?.36f:.21f;
            float height=low?.65f:.93f;
            float yaw=thrust?0:Mathf.Lerp(78,-63,swing);
            float pitch=thrust?89:90-slope*145*(1-2*swing);
            if(move is 16 or TrialPlayer.FlowingSweep){pitch=90;yaw=move==16?-yaw:yaw;}
            if(move is 19 or TrialPlayer.MountainBreak){yaw*=.37f;pitch=Mathf.Lerp(6,134,swing);}
            if(move==TrialPlayer.RetreatDraw || move==15)yaw=-yaw;

            Vector3 ready=new Vector3(side*.43f,.80f,.32f);
            Vector3 contact=new Vector3(side*Mathf.Lerp(.56f,.085f,swing),
                height+slope*(1-2*swing),.23f+.19f*swing+.32f*drive);
            if(thrust)contact=new Vector3(side*.25f,.91f,.22f+.55f*Ease(beat-.13f,beat+.035f,p));
            var active=Vector3.Lerp(ready,contact,weight);
            var support=new Vector3(-side*(.43f+.085f*weight),.80f+weight*(low?.22f:.065f),.32f-.25f*weight);
            var rotation=Quaternion.Slerp(Quaternion.Euler(105,side*27,0),
                Quaternion.Euler(pitch,side*yaw,-side*8),weight);
            var other=Quaternion.Euler(105-weight*24,-side*(27+48*weight),0);
            hand=left?support:active;offhand=left?active:support;
            ice=left?other:rotation;ember=left?rotation:other;
            if(move is 19 or TrialPlayer.MountainBreak or 15)
            {
                bool mountain=move==TrialPlayer.MountainBreak;
                float spread=mountain?Mathf.Lerp(-.10f,.39f,swing):move==15?Mathf.Lerp(.38f,-.08f,swing):.21f;
                if(mountain)
                {
                    pitch=Mathf.Lerp(45,143,swing);
                    yaw=Mathf.Lerp(-56,42,swing);
                }
                hand=Vector3.Lerp(ready,new Vector3(spread,Mathf.Lerp(mountain?1.24f:move==15?1.15f:1.48f,mountain?.42f:.58f,swing),.38f+.37f*drive),weight);
                offhand=new Vector3(-hand.x,hand.y-.075f,hand.z-.06f);
                ice=Quaternion.Slerp(Quaternion.Euler(112,12,0),Quaternion.Euler(pitch,move==15 || mountain?yaw:14,0),weight);
                ember=Quaternion.Slerp(Quaternion.Euler(121,-18,0),Quaternion.Euler(pitch,move==15 || mountain?-yaw:-14,0),weight);
            }
            if(!thrust && p>=beat-half && p<=beat+half*.9f)cuttingBlade=left?offhandWeapon:weapon;

            float plant=Ease(start,beat,p)*(1-Ease(beat+.06f,end,p));
            float stride=-side*(heavy?31:24)*plant;
            Leg(leftLeg,leftFoot,-stride);
            Leg(rightLeg,rightFoot,stride);
            twist=side*Mathf.Lerp(30,-39,turn)*weight;
            bank=side*(low?9:5)*(1-2*turn)*weight;
            lean=4+(low?19:heavy?13:9)*plant;
            if(move==TrialPlayer.MountainBreak)
            {
                lean+=17*plant;
                dip=.19f;
                twist*=.35f;
            }
            model.localPosition+=new Vector3(side*.056f*(1-2*turn)*weight,-dip*plant,
                (move==TrialPlayer.RetreatDraw?-.08f:.08f)*plant);
        }

        Mesh cutMesh,spinMesh;
        MeshFilter firstStrip,secondStrip;
        Material cutMaterial;
        MeshRenderer firstEdge,secondEdge;
        MaterialPropertyBlock edgeProperties;
        float contactAt=4;
        int firstMotes,secondMotes;
        bool secondContact;

        internal static Mesh CreateCutMesh(bool spin=false)
        {
            var cutMesh=new Mesh{name="Swept edge"};
            // Vertex shader bends the same strip for each hand, including the piercing wake.
            int segments=spin?160:64;
            int strips=spin?2:1;
            var vertices=new Vector3[(segments+1)*2*strips];
            var thrust=new Vector3[vertices.Length];
            var triangles=new int[segments*6*strips];
            for(int strip=0;strip<strips;strip++)
            for(int i=0;i<=segments;i++)
            {
                float t=i/(float)segments;
                int v=(strip*(segments+1)+i)*2,k=(strip*segments+i)*6;
                // A fixed radial sheet and a thin upright lip share the same circular edge.
                float face=spin?strip+1:0;
                vertices[v]=new Vector3(t,strip==0?.71f:1,face);
                vertices[v+1]=new Vector3(t,strip==0?-.115f:-1,face);
                var tip=ThrustPoint(t);
                var inward=new Vector3(-tip.x*.71f,0,-tip.z*.74f-.33f);
                thrust[v]=tip+inward*vertices[v].y;
                thrust[v+1]=tip+inward*vertices[v+1].y;
                if(i==segments)continue;
                triangles[k]=v;triangles[k+1]=v+1;triangles[k+2]=v+2;
                triangles[k+3]=v+2;triangles[k+4]=v+1;triangles[k+5]=v+3;
            }
            cutMesh.vertices=vertices;
            cutMesh.SetUVs(0,thrust);
            cutMesh.triangles=triangles;
            cutMesh.bounds=new Bounds(Vector3.zero,Vector3.one*8);
            return cutMesh;
        }

        void CreateCut()
        {
            var ribbon=new GameObject("Sword arc");
            ribbon.transform.SetParent(transform,false);
            cutMesh=CreateCutMesh();
            firstStrip=ribbon.AddComponent<MeshFilter>();
            firstStrip.sharedMesh=cutMesh;
            firstEdge=ribbon.AddComponent<MeshRenderer>();
            firstEdge.sharedMaterial=cutMaterial=new Material(Resources.Load<Shader>("Trial/VFX/RelicCut"));
            if(GetComponentInParent<TrialGame>() is TrialGame game && player==game.Player)
            {
                cutMaterial.SetInt("_ZTest",(int)UnityEngine.Rendering.CompareFunction.Always);
                cutMaterial.SetInt("_ActorMask",4);
                cutMaterial.SetInt("_PlayerTest",(int)UnityEngine.Rendering.CompareFunction.Equal);
            }
            firstEdge.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            firstEdge.receiveShadows=false;
            firstEdge.enabled=false;
            secondEdge=Instantiate(firstEdge,transform,false);
            secondStrip=secondEdge.GetComponent<MeshFilter>();
            edgeProperties=new MaterialPropertyBlock();
        }

        internal Vector3 GuardContact(Vector3 start,Vector3 end)
        {
            // Project both guard blades onto the incoming steel and keep the closest pair.
            var edge=end-start;
            var result=start;
            float best=float.MaxValue;
            void Test(Transform blade)
            {
                var axis=blade.up;
                var normal=Vector3.ProjectOnPlane(edge,axis);
                float t=Vector3.Dot(blade.position-start,normal)/Mathf.Max(.0001f,normal.sqrMagnitude);
                var point=start+edge*Mathf.Clamp01(t);
                var guard=blade.position+axis*Mathf.Clamp(Vector3.Dot(point-blade.position,axis),.14f,.99f);
                point=start+edge*Mathf.Clamp01(Vector3.Dot(guard-start,edge)/edge.sqrMagnitude);
                float gap=(point-guard).sqrMagnitude;
                if(gap>=best)return;
                best=gap;
                result=Vector3.Lerp(point,guard,.5f);
            }
            Test(weapon);
            if(offhandWeapon)Test(offhandWeapon);
            return result;
        }

        internal bool MarkBladeContact(Vector3 target,ref Vector3 point,ref Vector3 axis,out bool ember)
        {
            bool heavy=player.Action==FighterAction.Heavy;
            var (first,second)=Score(player.Combo,heavy);
            secondContact=player.Combo==TrialPlayer.DoubleFang && player.Progress>.41f || player.FlameStrike;
            if(heavy && second.radius>0 && player.Combo!=TrialPlayer.FrostfireFinish)
            {
                var localTarget=transform.InverseTransformPoint(target);
                Vector3 a=first.origin+first.Tip(first.Sweep(player.Progress));
                Vector3 b=second.origin+second.Tip(second.Sweep(player.Progress));
                secondContact=(localTarget-b).sqrMagnitude<(localTarget-a).sqrMagnitude;
            }
            var cut=secondContact?second:first;
            ember=cut.left && offhandWeapon;
            if(!cutMesh || cut.radius==0 || !heavy && player.Action!=FighterAction.Light || TrialPlayer.IsPlunge(player.Combo))return false;
            if(player.Combo==TrialPlayer.AirPierce)
            {
                ember=transform.InverseTransformPoint(target).x<0;
                contactAt=.5f;
                axis=transform.forward;
                point=target-axis*.16f;
                return true;
            }
            Vector3 local=Quaternion.Inverse(cut.plane)*(transform.InverseTransformPoint(target)-cut.origin);
            if(cut.span>0)
            {
                contactAt=Mathf.Clamp01(.5f+.5f*local.x*cut.radius/(cut.span*Mathf.Max(.22f,local.z)));
                axis=transform.TransformDirection(cut.Tangent);
                point=transform.TransformPoint(cut.origin+cut.Tip(contactAt)*Mathf.Clamp(local.z/cut.radius,.2f,player.ReachScale));
                return true;
            }
            float angle=cut.Pierce?0:Mathf.Atan2(local.x,local.z);
            if(heavy && TrialPlayer.GroundHeavy(player.Combo))angle=Mathf.Clamp(angle,-cut.angle*Mathf.Deg2Rad,cut.angle*Mathf.Deg2Rad);
            else if(cut.angle<170)angle=Mathf.Clamp(angle,-.82f,.82f);
            contactAt=cut.Pierce?.80f:.5f+angle/(2*cut.angle*Mathf.Deg2Rad);
            var direction=cut.Direction(contactAt);
            point=transform.TransformPoint(cut.origin+direction*Mathf.Clamp(local.magnitude,.63f,heavy?cut.radius*player.ReachScale:cut.radius));
            axis=transform.TransformDirection(cut.Pierce?direction:cut.plane*new Vector3(Mathf.Cos(angle),0,-Mathf.Sin(angle)));
            return true;
        }

        // The plane is divided by normal.y so distance is measured vertically, including on ramps.
        Vector4 cutGround;
        Vector3 AboveSurface(Vector3 point)
        {
            float low=Mathf.Max(0,.32f-Vector3.Dot((Vector3)cutGround,point)-cutGround.w);
            point.y+=low*low/(.24f+low);
            return point;
        }

        void UpdateCut(bool changed)
        {
            bool heavy=player.Action==FighterAction.Heavy;
            if(!heavy && player.Action!=FighterAction.Light || changed && !player.CombatFrozen)contactAt=4;
            var (first,second)=heavy || player.Action==FighterAction.Light?Score(player.Combo,heavy):default;
            if(changed)firstMotes=secondMotes=0;
            if(first.radius>0)
            {
                var feet=transform.position;
                cutGround=new Vector4(0,1,0,TrialPlayer.IsAerialMove(player.Combo)?10000:-feet.y);
                if(Physics.Raycast(feet+Vector3.up*.32f,Vector3.down,out var floor,3.4f,TrialWorld.WorldCollisionMask,QueryTriggerInteraction.Ignore) && floor.normal.y>.5f)
                {
                    Vector3 n=floor.normal/floor.normal.y;
                    cutGround=new Vector4(n.x,1,n.z,-Vector3.Dot(n,floor.point));
                }
                edgeProperties.SetVector("_GroundPlane",cutGround);
            }
            bool spin=player.Combo==TrialPlayer.TwinFinish;
            if(spin && !spinMesh)spinMesh=CreateCutMesh(true);
            var strip=spin?spinMesh:cutMesh;
            if(firstStrip.sharedMesh!=strip)firstStrip.sharedMesh=secondStrip.sharedMesh=strip;
            DrawEdge(firstEdge,first,false,heavy,ref firstMotes);
            DrawEdge(secondEdge,second,true,heavy,ref secondMotes);
        }

        void DrawEdge(MeshRenderer edge,Stroke cut,bool second,bool heavy,ref int emitted)
        {
            bool curved=player.Combo==TrialPlayer.AirPierce;
            if(curved && second){edge.enabled=false;return;}
            float p=player.Progress;
            float age=(p-cut.beat-cut.half)*player.ActionDuration;
            float fade=1-Ease(0,heavy?.18f:.119f,age);
            if(player.Combo==TrialPlayer.TwinDive)fade=1-player.SwordLandingBlend;
            if(player.Combo is TrialPlayer.AirPierce or TrialPlayer.AirWheel or TrialPlayer.AirCross)
                fade*=1-Ease(.43f,.55f,p);
            if(ForwardLight)
            {
                float link=TrialPlayer.GroundWindow(false,player.Combo,false);
                fade*=1-Ease(link-(player.Combo==0?.07f:.11f),link,p);
            }
            float sweep=cut.Pierce?Ease(cut.beat-cut.half,cut.beat+.015f,p):cut.Sweep(p);
            bool ember=cut.left && offhandWeapon;
            bool started=!edge.enabled;
            edge.enabled=cut.radius>0 && sweep>0 && fade>0 && (ember?emberSheath:sheathProgress)<=.24f;
            if(!edge.enabled)return;
            float contact=secondContact==second?contactAt:4;
            if(!curved && cut.span==0 && player.Combo!=TrialPlayer.TwinFinish && contact<1)sweep=Mathf.Min(1,Mathf.Max(sweep,contact+.07f));
            if(curved)fade*=Ease(0,.18f,sweep)*(1-Ease(.35f,.46f,p));
            if(scenery)fade*=scenery.MeleeEffectScale;
            edge.transform.localPosition=curved?Vector3.forward*Mathf.Lerp(-.73f,.26f,sweep):cut.origin;
            float scale=heavy && TrialPlayer.GroundHeavy(player.Combo)?player.ReachScale:1;
            edgeProperties.SetFloat("_CrossSpan",cut.span*scale);
            edgeProperties.SetFloat("_EmberAccent",ember && !heavy && player.Combo is TrialPlayer.CrossDraw or TrialPlayer.EmberReturn?1:0);
            edge.transform.localRotation=cut.plane;
            edgeProperties.SetVector("_Arc",new Vector4(curved?-1:cut.angle*Mathf.Deg2Rad,cut.radius*scale,sweep,fade));
            edgeProperties.SetVector("_Tint",new Vector4(ember?1:0,heavy?(player.WeakHeavy?.54f:1.16f):1,contact,p));
            edge.SetPropertyBlock(edgeProperties);
            if(!scenery)return;
            if(age<=0 && (second || !secondEdge.enabled))
            {
                var crest=transform.TransformPoint(curved?edge.transform.localPosition+ThrustPoint(.5f):edge.transform.localPosition+cut.Tip(sweep)*scale*(cut.Pierce?sweep:1));
                scenery.BladeLight(player,AboveSurface(crest),ember,fade*(player.WeakHeavy?.35f:1));
            }
            if(started)scenery.StirLeaves(transform,ember);
            // Space particles along distance travelled, independent of frame rate and hit stop.
            int density=curved?44:heavy?32:24;
            if(TrialGraphicsBudget.Performance || InkMainMenu.ReducedMotion)density/=2;
            int end=(int)(sweep*density);
            if(curved && emitted==0 && end>0)scenery.ThrustWake(transform);
            for(;emitted<end;emitted++)
            {
                float t=(emitted+.5f)/density;
                Vector3 radial=cut.Direction(t);
                Vector3 tangent=cut.Pierce?radial:Vector3.Cross(cut.plane*Vector3.up,radial);
                var edgePoint=edge.transform.localPosition+radial*(cut.radius*scale*(cut.Pierce?t:.96f));
                if(cut.span>0)
                {
                    edgePoint=edge.transform.localPosition+cut.Tip(t)*scale;
                    tangent=cut.Tangent;
                }
                if(curved)
                {
                    float across=.5f+(emitted%2==0?-.5f:.5f)*(1-t);
                    edgePoint=edge.transform.localPosition+ThrustPoint(across);
                    tangent=Vector3.back;
                    ember=across<.5f;
                }
                scenery.BladeMote(AboveSurface(transform.TransformPoint(edgePoint)),transform.TransformDirection(tangent),ember,emitted);
            }
        }

        void OnDestroy()
        {
            if(hatMesh)Destroy(hatMesh);
            if(cutMesh)Destroy(cutMesh);
            if(spinMesh)Destroy(spinMesh);
            if(cutMaterial)Destroy(cutMaterial);
        }
    }
}
