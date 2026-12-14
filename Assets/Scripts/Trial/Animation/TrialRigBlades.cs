using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialRig
    {
        Transform backSheaths,iceSocket,emberSocket,cuttingBlade,lastCut;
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
            if(s<=0){blade.SetPositionAndRotation(GripCenter(grip),drawn);return;}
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
        Transform contactBlade;
        Vector3 previousGrip,previousTip;
        bool struckSurface,checkedFront;
        readonly RaycastHit[] surfaceHits=new RaycastHit[12];

        Vector3 lastWaterPosition;
        float stepDistance,nextBladeSpray;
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
            if(ForwardLight && hit.normal.y>.5f)return false;
            return scenery.StrikeSurface(hit,travel,ember);
        }

        void ContactScenery(bool changed)
        {
            if(!scenery)scenery=GetComponentInParent<TrialEffects>();
            if(!scenery)return;
            WaterSteps();
            if(changed){contactBlade=null;checkedFront=false;nextBladeSpray=0;}
            var blade=cuttingBlade;
            if(!blade && player.AttackActive && !TrialPlayer.IsBodyStrike(player.Combo))
                blade=offhandWeapon && player.Combo is (TrialPlayer.GatheredPierce or TrialPlayer.CrossDraw or TrialPlayer.EmberReturn)?offhandWeapon:weapon;
            if(!blade || !blade.gameObject.activeInHierarchy || sheathProgress>.22f || player.Action==FighterAction.Dodge)
            {contactBlade=null;return;}
            Vector3 grip=blade.position+blade.up*.14f,tip=blade.position+blade.up*.99f;
            if(contactBlade!=blade)
            {
                previousGrip=grip;previousTip=tip;
                contactBlade=blade;struckSurface=false;
            }
            var travel=tip-previousTip;
            if(!checkedFront && player.AttackActive && scenery.NearSurface(player.transform.position,.25f) && scenery.OverWater(player.transform.position))
            {
                var across=player.transform.right;
                float lateral=Vector3.Dot(travel,across);
                if(Mathf.Abs(lateral)<.01f?blade!=offhandWeapon:lateral<0)across=-across;
                scenery.SwordWake(player.transform.position,player.transform.forward,across,player.Action==FighterAction.Heavy);
                nextBladeSpray=Time.time+.14f;
            }
            else if(Time.time>=nextBladeSpray && scenery.OverWater(tip) && scenery.NearSurface(tip,.38f))
            {
                var sweep=Vector3.ProjectOnPlane(travel,Vector3.up);
                if(sweep.sqrMagnitude<.001f)sweep=Vector3.Cross(Vector3.up,transform.forward)*(blade==offhandWeapon?1:-1);
                bool heavy=player.Action==FighterAction.Heavy;
                scenery.SurfaceSplash(tip,sweep.normalized*(heavy?5.2f:3.8f),heavy?.94f:.68f,heavy?28:18);
                nextBladeSpray=Time.time+.066f;
            }
            int steps=Mathf.Clamp(Mathf.CeilToInt(travel.magnitude/.14f),1,10);
            for(int i=1;i<=steps;i++)
            {
                float f=i/(float)steps;
                var from=Vector3.Lerp(previousGrip,grip,f);
                var to=Vector3.Lerp(previousTip,tip,f);
                scenery.BreakMarket(from,to,travel);
                if(struckSurface)continue;
                // At point-blank range the entire animated grip may already be behind the surface.
                var chest=transform.position+Vector3.up;
                if(Physics.Linecast(chest,from,out var near,1,QueryTriggerInteraction.Ignore) && StrikeScenery(near,travel,blade==offhandWeapon))
                {struckSurface=true;continue;}
                int n=Physics.SphereCastNonAlloc(from,.055f,(to-from).normalized,surfaceHits,Vector3.Distance(from,to),1,QueryTriggerInteraction.Ignore);
                for(int j=0;j<n;j++)
                    if(surfaceHits[j].distance>0 && StrikeScenery(surfaceHits[j],travel,blade==offhandWeapon))
                    {struckSurface=true;break;}
            }
            if(!checkedFront && player.AttackActive)
            {
                checkedFront=true;
                var chest=player.transform.position+Vector3.up;
                var forward=player.transform.forward;
                var across=player.transform.right*(blade==offhandWeapon?1:-1);
                scenery.BreakMarket(chest,chest+forward*1.68f,across,frontCut:true);
                if(!struckSurface && Physics.CapsuleCast(chest-Vector3.up*(ForwardLight?.32f:.85f),chest+Vector3.up*(ForwardLight?.45f:1.05f),
                    .1f,forward,out var hit,1.58f,1,QueryTriggerInteraction.Ignore))
                    struckSurface=StrikeScenery(hit,across,blade==offhandWeapon);
            }
            previousGrip=grip;previousTip=tip;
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

        Mesh cutMesh;
        Material cutMaterial;
        MeshRenderer cutRenderer;
        float cutTime,cutStart,cutProgress,contactSweep;

        void CreateCut()
        {
            var ribbon=new GameObject("冰霜刀 · 猩红月牙");
            ribbon.transform.SetParent(transform,false);
            cutMesh=new Mesh{name="Blade sweep"};
            const int CutSegments=32;
            var cutSpokes=new Vector3[CutSegments+2];
            var triangles=new int[CutSegments*3];
            for(int i=0;i<=CutSegments;i++)
            {
                float angle=(.055f+.89f*i/CutSegments)*Mathf.PI;
                cutSpokes[i+1]=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*2;
                if(i==CutSegments)break;
                triangles[3*i+1]=i+1;
                triangles[3*i+2]=i+2;
            }
            cutMesh.vertices=cutSpokes;
            cutMesh.triangles=triangles;
            ribbon.AddComponent<MeshFilter>().sharedMesh=cutMesh;
            cutRenderer=ribbon.AddComponent<MeshRenderer>();
            cutRenderer.sharedMaterial=cutMaterial=new Material(Resources.Load<Shader>("Trial/VFX/RelicCut"));
            cutRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            cutRenderer.receiveShadows=false;
            cutRenderer.enabled=false;
        }

        float SweepAt(float angle)
        {
            float t=.5f+(lastCut==offhandWeapon?angle:-angle)/(.89f*Mathf.PI);
            return Mathf.Clamp01((t+.125f)/1.19f);
        }

        internal bool MarkBossContact(Vector3 target,ref Vector3 point)
        {
            if(!cutRenderer || !cutRenderer.enabled || player.Action==FighterAction.Heavy && player.WeakHeavy ||
                renderedAction!=player.Action ||
                renderedCombo!=player.Combo || player.ActionTime<renderedTime)return false;
            var ribbon=cutRenderer.transform;
            var local=ribbon.InverseTransformPoint(target);
            // Stay inside the tapered ends of the visible crescent.
            float angle=Mathf.Clamp(Mathf.Atan2(local.x,local.y),-1.12f,1.12f);
            var radial=new Vector3(Mathf.Sin(angle),Mathf.Cos(angle),0);
            point=ribbon.TransformPoint(radial*1.62f);
            cutMaterial.SetFloat("_ContactX",radial.x*1.62f);
            // Reach the shader's leading glint before hit stop freezes the pose.
            contactSweep=Mathf.Max(cutProgress,SweepAt(angle));
            cutMaterial.SetFloat("_Sweep",contactSweep);
            return true;
        }

        void UpdateCut(bool changed,float now)
        {
            if(changed || sheathProgress>.22f)lastCut=null;
            if(cuttingBlade && cuttingBlade.gameObject.activeInHierarchy && sheathProgress<=.22f)
            {
                if(lastCut!=cuttingBlade)
                {
                    lastCut=cuttingBlade;
                    cutStart=now;
                    cutProgress=contactSweep=0;
                    bool ember=lastCut==offhandWeapon;
                    if(scenery)scenery.StirLeaves(transform,ember);
                    float tilt=ForwardLight?player.Combo switch
                    {
                        0=>30,TrialPlayer.CrossDraw=>37,TrialPlayer.EmberReturn=>-34,
                        // The right blade opens from the left on both return cuts.
                        TrialPlayer.TwinFinish=>138,16=>180,_=>0
                    }:player.Combo==0?26:ember?17:-17;
                    // Anchor the arc to the swing plane, independent of wrist rotation.
                    float height=ForwardLight?(player.Combo==TrialPlayer.LowReap?.54f:1.06f):.98f;
                    cutRenderer.transform.localPosition=Vector3.up*height;
                    cutRenderer.transform.localRotation=Quaternion.Euler(0,0,tilt)*Quaternion.Euler(90,0,0);
                    cutMaterial.SetFloat("_Ember",ember?1:0);
                    cutMaterial.SetFloat("_ContactX",4);
                }
                cutTime=now;
            }
            float fade=1-Ease(0,.13f,now-cutTime);
            cutRenderer.enabled=lastCut && fade>0 && lastCut.gameObject.activeInHierarchy;
            if(!cutRenderer.enabled){lastCut=null;return;}
            var ribbon=cutRenderer.transform;
            float sweep=Ease(0,.135f,now-cutStart);
            if(ForwardLight)
            {
                // Follow the tip through hit stop and hold the trail during recovery.
                var tip=ribbon.InverseTransformPoint(lastCut.position+lastCut.up*.99f);
                float angle=Mathf.Atan2(tip.x,tip.y);
                sweep=cuttingBlade?Mathf.Max(cutProgress,SweepAt(angle)):cutProgress;
            }
            cutMaterial.SetFloat("_Sweep",Mathf.Max(sweep,contactSweep));
            cutMaterial.SetFloat("_Fade",fade*(player.Action==FighterAction.Heavy?(player.WeakHeavy?0:1.6f):1));
            if(scenery && sweep>cutProgress)
            {
                float sign=lastCut==offhandWeapon?-1:1;
                // Contact only determines the burst, never the shape or visibility of the crescent.
                if(!struckSurface && cutProgress<.5f && sweep>=.5f &&
                    Physics.Raycast(ribbon.position,ribbon.up,out var hit,1.68f,1,QueryTriggerInteraction.Ignore))
                    struckSurface=StrikeScenery(hit,-sign*ribbon.right,lastCut==offhandWeapon);
                int steps=Mathf.CeilToInt((sweep-cutProgress)*80);
                for(int i=1;i<=steps;i++)
                {
                    float t=Mathf.Lerp(cutProgress,sweep,i/(float)steps);
                    float angle=(.055f+.89f*t)*Mathf.PI;
                    var radial=new Vector3(sign*Mathf.Cos(angle),Mathf.Sin(angle),0);
                    var tangent=new Vector3(-sign*radial.y,sign*radial.x,0);
                    float width=.19f*Mathf.Sin(t*Mathf.PI);
                    scenery.BreakMarket(ribbon.TransformPoint(radial*(1.68f-width)),
                        ribbon.TransformPoint(radial*1.68f),ribbon.TransformDirection(tangent));
                }
            }
            cutProgress=sweep;
        }

        void OnDestroy()
        {
            if(hatMesh)Destroy(hatMesh);
            if(cutMesh)Destroy(cutMesh);
            if(cutMaterial)Destroy(cutMaterial);
        }
    }
}
