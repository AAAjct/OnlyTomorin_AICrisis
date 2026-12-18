using UnityEngine;
using System.Linq;
namespace TomorinTrial
{
    public sealed partial class TrialBossRig
    {
        Mesh lining;
        MeshRenderer liningRenderer;
        Material cloth,coinMaterial;
        Transform[] hem;
        Vector3[] edge;
        Transform[] coins;
        float nextStep;
        bool leftStep;
        internal float Growth=>brain?brain.Growth:1;
        internal float Approach=>brain && brain.Skill is DeepFishSkill.TidalCharge or DeepFishSkill.RiptideRush or DeepFishSkill.RushTail or DeepFishSkill.SpinFan or DeepFishSkill.WakeChase
            ?Mathf.InverseLerp(9,2,Vector3.Distance(transform.position,game.Player.transform.position)):0;
        void BuildQuayDetails(Transform[] all)
        {
            hem=all.Where(t=>t.name.Contains("QunZi") && t.name.EndsWith("_end")).OrderBy(t=>{
                var v=transform.InverseTransformPoint(t.position);return Mathf.Atan2(v.x,v.z);
            }).ToArray();
            if(hem.Length<3)return;
            var obj=new GameObject("Hem lining",typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetParent(transform,false);
            var shader=Resources.Load<Shader>("Trial/QuayDetail");
            liningRenderer=obj.GetComponent<MeshRenderer>();
            cloth=new Material(shader);liningRenderer.sharedMaterial=cloth;
            lining=new Mesh();lining.MarkDynamic();obj.GetComponent<MeshFilter>().sharedMesh=lining;
            edge=new Vector3[hem.Length+1];var tris=new int[hem.Length*3];
            for(int i=0;i<hem.Length;i++){tris[i*3]=hem.Length;tris[i*3+1]=i;tris[i*3+2]=(i+1)%hem.Length;}
            CoverHem();lining.triangles=tris;
            coinMaterial=new Material(shader);coinMaterial.SetFloat("_Gold",1);
            coins=new Transform[Application.isMobilePlatform?16:30];
            for(int i=0;i<coins.Length;i++)
            {
                var c=GameObject.CreatePrimitive(PrimitiveType.Cylinder);Destroy(c.GetComponent<Collider>());
                c.name="Token";c.SetActive(false);c.transform.SetParent(transform,false);
                c.GetComponent<Renderer>().sharedMaterial=coinMaterial;coins[i]=c.transform;
            }
        }
        void CoverHem()
        {
            liningRenderer.enabled=!game.FishEntering;
            if(!liningRenderer.enabled)return;
            var center=Vector3.zero;
            for(int i=0;i<hem.Length;i++){edge[i]=transform.InverseTransformPoint(hem[i].position);center+=edge[i];}
            center/=hem.Length;edge[^1]=center;
            for(int i=0;i<hem.Length;i++)edge[i]=center+(edge[i]-center)*1.06f;
            lining.vertices=edge;lining.RecalculateBounds();
        }
        void AnimateCoins()
        {
            float p=brain.SkillProgress;
            for(int i=0;i<coins.Length;i++)
            {
                var c=coins[i];float t=Mathf.Clamp01((p-.18f*(i%7)/7)/.54f);
                bool on=brain.Skill==DeepFishSkill.Enrage && t>0 && t<1 && fighter.Alive;
                if(on!=c.gameObject.activeSelf)c.gameObject.SetActive(on);
                if(!on)continue;
                float a=i*137.5f+t*430;
                c.localPosition=Quaternion.Euler(0,a,0)*Vector3.forward*((6+i%4)*(1-t))+Vector3.up*(4.4f*t+Mathf.Sin(t*Mathf.PI)*(1+i%3));
                c.localRotation=Quaternion.Euler(78,a+t*720,10);
                c.localScale=new Vector3(.49f,.038f,.49f)*Mathf.Clamp01(Mathf.Min(t,1-t)*9);
            }
        }
        // The stem forks after joint four. Follow both branches to their end markers.
        CapsuleCollider[] tailHull=new CapsuleCollider[8];
        CharacterController fishBody;
        bool wasAirborne;
        internal void ShowFish(bool show)
        {
            enabled=show;
            waterShape.gameObject.SetActive(show);
            tailHull[0].transform.parent.gameObject.SetActive(show);
            if(liningRenderer)liningRenderer.enabled=show;
            if(coins!=null)foreach(var coin in coins)coin.gameObject.SetActive(false);
        }

        void BuildTailHull()
        {
            fishBody=GetComponent<CharacterController>();
            var root=new GameObject("Tail").transform;
            root.SetParent(transform,false);
            root.gameObject.AddComponent<Rigidbody>().isKinematic=true;
            for(int i=0;i<tailHull.Length;i++)
            {
                var link=new GameObject("Tail link");
                link.layer=gameObject.layer;
                link.transform.SetParent(root,false);
                tailHull[i]=link.AddComponent<CapsuleCollider>();
                // Keep the tail queryable by strikes without pushing character controllers.
                tailHull[i].excludeLayers=1<<link.layer;
                tailHull[i].enabled=false;
            }
        }

        // Rounded skin radii at base growth. Strike queries keep their narrower capsules.
        static float TailClearanceRadius(int i)=>i switch
        {
            0=>1.5f,1=>1.68f,2=>1.43f,3=>.85f,
            4 or 6=>.92f,_=>.58f
        };

        internal bool NearTail(TrialPlayer player)
        {
            var offset=player.transform.position-transform.position;
            if(Vector3.Dot(transform.forward,offset)>=0 || offset.sqrMagnitude>brain.SlamReach*brain.SlamReach)return false;
            for(int i=0;i<tailHull.Length;i++)
            {
                var link=tailHull[i];
                if(!link.enabled)continue;
                var center=link.transform.position;
                var half=link.transform.up*(link.height*.5f-link.radius);
                if(player.TailOverlap(center-half,center+half,TailClearanceRadius(i)*Growth+1.2f,out _)!=Vector3.zero)return true;
            }
            return false;
        }

        void UpdateTailHull()
        {
            bool active=fighter.Alive && game.GateOpen && !game.FishEntering;
            bool solid=active && !brain.Diving && fishBody.enabled;
            var player=game.Player;
            // The wider hull must not carry a prone player or push a rising player ahead of the damage trace.
            bool pushTail=player.Alive && !(brain.SweepingAfterPull && (player.Down || brain.SkillProgress is >=.36f and <=.64f));
            Vector3 push=Vector3.zero,opposite=Vector3.zero;
            for(int i=0;i<tailHull.Length;i++)
            {
                var link=tailHull[i];
                if(!solid){link.enabled=false;continue;}
                int branch=i<6?5:9;
                var a=i<4?tails[i]:i%2==0?tails[branch].parent:tails[branch+1];
                var b=i<4?tails[i+1]:i%2==0?tails[branch+1]:tails[branch+3].GetChild(0);
                // Keep the swimming tail across the walking path even when the flukes curl up.
                var from=a.position;
                var to=b.position;
                link.radius=(i<4?.49f:.35f)*Growth;
                if(pushTail)
                {
                    var step=player.TailOverlap(from,to,TailClearanceRadius(i)*Growth,out var other);
                    if(step.sqrMagnitude>push.sqrMagnitude){push=step;opposite=other;}
                }
                if(WaterLift<.35f && !brain.TailAttack)
                {
                    from.y=Mathf.Clamp(from.y,game.WaterY+.48f,game.WaterY+1.24f);
                    to.y=Mathf.Clamp(to.y,game.WaterY+.48f,game.WaterY+1.24f);
                }
                var delta=to-from;
                link.transform.SetPositionAndRotation((from+to)*.5f,Quaternion.FromToRotation(Vector3.up,delta));
                link.height=delta.magnitude+2*link.radius;
                if(link.enabled)continue;
                link.enabled=true;
            }
            bool airborne=active && (brain.Diving || WaterLift>1.64f);
            if(active && game.Mode==TrialMode.Playing)
            {
                // Only the landing frame needs clearance for the flared hem.
                float radius=wasAirborne && !airborne?2.65f*Growth:fishBody.radius;
                player.ResolveFishOverlap(fishBody,WaterLift,radius,push,opposite);
            }
            wasAirborne=airborne;
        }

        // The controller rounds off at the feet, inside the visible hem.
        internal bool HitsHem(TrialStrike strike,Vector3 feet)
        {
            if(!fishBody.enabled || brain.Diving || game.FishEntering)return false;
            float bottom=game.WaterY+WaterLift;
            if(feet.y+TrialFighter.GroundMeleeHeight<bottom || feet.y>bottom+2*Growth)return false;
            var center=transform.position;
            center.y=bottom+Growth;
            float radius=2.15f*Growth;
            foreach(var box in strike.boxes)
            {
                var local=Quaternion.Inverse(box.rotation)*(center-box.center);
                if(new Bounds(Vector3.zero,box.size).SqrDistance(local)<=radius*radius)return true;
            }
            return false;
        }

        internal Vector3 CameraClearance(Vector3 pivot,Vector3 eye)
        {
            if(!fishBody || game.FishEntering)return eye;
            float scale=Growth;
            var body=transform.position-transform.forward*(.55f*scale);
            var radial=Vector3.ProjectOnPlane(pivot-body,Vector3.up);
            var away=radial.sqrMagnitude>.01f?radial.normalized:transform.forward;
            float front=Mathf.Max(0,Vector3.Dot(away,transform.forward));
            float radius=scale*Mathf.Lerp(2.95f,2.27f,front*front*front*front)+.23f;
            body.y=Mathf.Clamp(eye.y,transform.position.y+WaterLift+scale,transform.position.y+WaterLift+5.4f*scale);

            // A parabola bounds the player-facing half of the body without a discontinuity
            // at grazing angles. Only the horizontal component toward the fish is limited.
            var delta=eye-body;
            float depth=Vector3.Dot(delta,away);
            float sideSq=(delta-away*depth).sqrMagnitude;
            float limit=radius-sideSq/(2*radius);
            eye+=away*Mathf.Max(0,limit-depth);

            // Clear the swimming tail over a broad area, independent of the animated bones.
            var local=transform.InverseTransformPoint(eye)/scale;
            float rear=Mathf.SmoothStep(0,1,-local.z/3f)*Mathf.SmoothStep(0,1,(14+local.z)/3f);
            float width=Mathf.SmoothStep(0,1,(8-Mathf.Abs(local.x))/3f);
            eye.y=Mathf.Max(eye.y,game.WaterY+2.75f*scale*rear*width);
            return eye;
        }

        void QuayMotion()
        {
            float p=brain.SkillProgress;
            if(brain.Skill==DeepFishSkill.FlipTide)
            {
                float t=Mathf.InverseLerp(.35f,.80f,p);
                float turn=Mathf.SmoothStep(0,1,t);
                float lift=4*t*(1-t)*6.7f;
                model.RotateAround(transform.position+Vector3.up*4.1f,transform.right,720*turn);
                model.position+=Vector3.up*lift;
                for(int i=0;i<tails.Length;i++)Rotate(tails[i],transform.right,16*Mathf.Sin(6.28f*t-TailSegment(i)*.23f)*Mathf.Sin(t*Mathf.PI));
                WaterLift=lift;
                float lash=Mathf.SmoothStep(0,1,(p-.65f)/.09f)*(1-Mathf.SmoothStep(0,1,(p-.88f)/.12f));
                if(lash>0)
                {
                    // Unroll the spine first, then the two flukes. Preserve every bone's length.
                    var side=Vector3.Cross(Vector3.up,brain.Course);
                    for(int i=0;i<tails.Length;i++)
                    {
                        var joint=tails[i];
                        int segment=TailSegment(i);
                        float drop=Mathf.SmoothStep(0,1,(p-.71f-segment*.004f)/.058f);
                        float spread=i<5?0:i<9?-.25f:.25f;
                        var target=brain.Landing+brain.Course*brain.SlamReach
                            +side*(spread*brain.SlamReach)
                            +Vector3.up*(.55f+(1-drop)*8);
                        var delta=Quaternion.FromToRotation(joint.GetChild(0).position-joint.position,target-joint.position);
                        joint.rotation=Quaternion.Slerp(Quaternion.identity,delta,lash)*joint.rotation;
                    }
                }
            }
            if(brain.Skill==DeepFishSkill.TailSpin)
            {
                float load=Mathf.SmoothStep(0,1,p/.22f);
                float release=Mathf.SmoothStep(0,1,(p-.22f)/.16f);
                float extend=load*(1-Mathf.SmoothStep(0,1,(p-.82f)/.18f));
                float angle=360*brain.SpinTurns-55*(load-release);
                model.RotateAround(transform.position,transform.up,angle);
                // Straighten the tail at waist height while the tips trail the turn.
                for(int i=0;i<tails.Length;i++)
                {
                    var joint=tails[i];
                    float spread=i<5?0:i<9?-12:12;
                    var radial=Quaternion.AngleAxis(angle-2*TailSegment(i)+spread,transform.up)*-transform.forward;
                    var target=transform.position+radial*brain.SlamReach;
                    target.y=game.WaterY+.85f;
                    var delta=Quaternion.FromToRotation(joint.GetChild(0).position-joint.position,target-joint.position);
                    joint.rotation=Quaternion.Slerp(Quaternion.identity,delta,extend)*joint.rotation;
                }
            }
            if(brain.Skill==DeepFishSkill.SpinFan)model.RotateAround(transform.position,transform.up,720*Mathf.SmoothStep(0,1,p/.62f));
            CoverHem();
            if(fighter.Frozen || !game.GateOpen || brain.Diving || WaterLift>.28f || Time.time<nextStep)return;
            leftStep=!leftStep;
            var foot=(leftStep?leftFoot:rightFoot).position;foot.y=game.WaterY;
            game.Effects.SurfaceSplash(foot,transform.forward,.34f,3);
            if(Approach>0)for(int side=-1;side<=1;side+=2)
                game.Effects.SurfaceSplash(transform.position+transform.right*side*1.35f,transform.right*side*3-transform.forward*4,.76f,8);
            nextStep=Time.time+(Approach>0?.11f:fighter.MoveBlend>.1f?.29f:.78f);
        }
        void OnDestroy(){if(lining)Destroy(lining);if(cloth)Destroy(cloth);if(coinMaterial)Destroy(coinMaterial);}
    }
}
