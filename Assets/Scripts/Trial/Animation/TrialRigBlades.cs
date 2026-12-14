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
        bool struckSurface;
        readonly RaycastHit[] surfaceHits=new RaycastHit[12];

        void ContactScenery(bool changed)
        {
            if(changed)contactBlade=null;
            var blade=cuttingBlade;
            if(!blade && player.AttackActive && !TrialPlayer.IsBodyStrike(player.Combo))
                blade=player.Combo is TrialPlayer.GatheredPierce or TrialPlayer.CrossDraw or TrialPlayer.EmberReturn?offhandWeapon:weapon;
            if(!blade || !blade.gameObject.activeInHierarchy || sheathProgress>.22f || player.Action==FighterAction.Dodge)
            {contactBlade=null;return;}
            if(!scenery)scenery=GetComponentInParent<TrialEffects>();
            if(!scenery)return;
            Vector3 grip=blade.position+blade.up*.14f,tip=blade.position+blade.up*.99f;
            if(contactBlade!=blade)
            {
                previousGrip=grip;previousTip=tip;
                contactBlade=blade;struckSurface=false;
            }
            var travel=tip-previousTip;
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
                if(Physics.Linecast(chest,from,out var near,1,QueryTriggerInteraction.Ignore) && scenery.StrikeSurface(near,travel))
                {struckSurface=true;continue;}
                int n=Physics.SphereCastNonAlloc(from,.055f,(to-from).normalized,surfaceHits,Vector3.Distance(from,to),1,QueryTriggerInteraction.Ignore);
                for(int j=0;j<n;j++)
                    if(surfaceHits[j].distance>0 && scenery.StrikeSurface(surfaceHits[j],travel))
                    {struckSurface=true;break;}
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
            bool left=pair?!second:move is 18 or TrialPlayer.CrossDraw or TrialPlayer.FlowingSweep or TrialPlayer.GatheredPierce;
            bool low=move==TrialPlayer.LowReap;
            bool thrust=move is TrialPlayer.ThreadPierce or TrialPlayer.GatheredPierce;
            bool rising=move is 18 or TrialPlayer.CrossDraw || pair && !second;
            float side=left?-1:1;
            float beat=pair?(second?.59f:.24f):heavy?.33f:TrialPlayer.IsAdvancingCut(move)?.30f:.22f;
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
            float slope=rising?-.32f:low?.025f:move==19?.43f:heavy?.36f:.21f;
            float height=low?.65f:.93f;
            float yaw=thrust?0:Mathf.Lerp(78,-63,swing);
            float pitch=thrust?89:90-slope*145*(1-2*swing);
            if(move==19){yaw*=.37f;pitch=Mathf.Lerp(6,134,swing);}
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
            if(!thrust && p>=beat-half && p<=beat+half*.9f)cuttingBlade=left?offhandWeapon:weapon;

            float plant=Ease(start,beat,p)*(1-Ease(beat+.06f,end,p));
            float stride=-side*(heavy?31:24)*plant;
            Leg(leftLeg,leftFoot,-stride);
            Leg(rightLeg,rightFoot,stride);
            twist=side*Mathf.Lerp(30,-39,turn)*weight;
            bank=side*(low?9:5)*(1-2*turn)*weight;
            lean=4+(low?19:heavy?13:9)*plant;
            model.localPosition+=new Vector3(side*.056f*(1-2*turn)*weight,-dip*plant,
                (move==TrialPlayer.RetreatDraw?-.08f:.08f)*plant);
        }

        const int CutSegments=32;
        readonly Vector3[] cutSpokes=new Vector3[CutSegments+2];
        readonly Vector2[] cutLimits=new Vector2[CutSegments+2];
        Mesh cutMesh;
        Material cutMaterial;
        MeshRenderer cutRenderer;
        float cutTime,cutStart,cutProgress;

        void CreateCut()
        {
            var ribbon=new GameObject("冰霜刀 · 猩红月牙");
            ribbon.transform.SetParent(transform,false);
            cutMesh=new Mesh{name="Blade sweep"};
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

        void UpdateCut(bool changed,float now)
        {
            if(changed || sheathProgress>.22f)lastCut=null;
            if(cuttingBlade && cuttingBlade.gameObject.activeInHierarchy && sheathProgress<=.22f)
            {
                if(lastCut!=cuttingBlade)
                {
                    lastCut=cuttingBlade;
                    cutStart=now;
                    cutProgress=0;
                    bool ember=lastCut==offhandWeapon;
                    if(scenery)scenery.StirLeaves(transform,ember);
                    float tilt=player.Combo switch
                    {
                        0=>26,TrialPlayer.CrossDraw=>24,TrialPlayer.LowReap=>-3,TrialPlayer.EmberReturn=>-22,_=>ember?17:-17
                    };
                    // Anchor the arc to the swing plane, independent of wrist rotation.
                    cutRenderer.transform.localPosition=Vector3.up*(player.Combo==TrialPlayer.LowReap?.68f:.98f);
                    cutRenderer.transform.localRotation=Quaternion.Euler(0,0,tilt)*Quaternion.Euler(90,0,0);
                    cutMaterial.SetFloat("_Ember",ember?1:0);
                }
                cutTime=now;
            }
            float fade=1-Ease(0,.13f,now-cutTime);
            cutRenderer.enabled=lastCut && fade>0 && lastCut.gameObject.activeInHierarchy;
            if(!cutRenderer.enabled){lastCut=null;return;}
            float sweep=Ease(0,.135f,now-cutStart);
            cutMaterial.SetFloat("_Sweep",sweep);
            cutMaterial.SetFloat("_Fade",fade);
            // Limit the visible arc along each spoke, including during its fade-out.
            var ribbon=cutRenderer.transform;
            cutLimits[0]=Vector2.zero;
            for(int i=1;i<cutSpokes.Length;i++)
            {
                var spoke=ribbon.TransformVector(cutSpokes[i]);
                float length=spoke.magnitude;
                float limit=length;
                if(Physics.Raycast(ribbon.position,spoke,out var hit,length,1,QueryTriggerInteraction.Ignore))
                {
                    float facing=Mathf.Max(.3f,-Vector3.Dot(hit.normal,spoke/length));
                    limit=Mathf.Max(.04f,hit.distance-.105f/facing);
                    // Catch the advancing arc even when a fast animation skips the contact pose.
                    if(!struckSurface && scenery && hit.distance<=1.68f && i==1+CutSegments/2 && cutProgress<.5f && sweep>=.5f)
                        struckSurface=scenery.StrikeSurface(hit,ribbon.right*(lastCut==offhandWeapon?1:-1));
                }
                cutLimits[i]=new Vector2(length/limit,0);
            }
            cutMesh.uv=cutLimits;
            if(scenery && sweep>cutProgress)
            {
                // Sample only the advancing edge of RelicCut, in the ribbon's tilted plane.
                float sign=lastCut==offhandWeapon?-1:1;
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
                cutProgress=sweep;
            }
        }

        void OnDestroy()
        {
            if(cutMesh)Destroy(cutMesh);
            if(cutMaterial)Destroy(cutMaterial);
        }
    }
}
