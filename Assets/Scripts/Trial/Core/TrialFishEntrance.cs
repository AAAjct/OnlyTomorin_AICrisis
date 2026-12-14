using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialGame
    {
        float fishTime=-1;
        internal bool QuayDuel=>InTown && Level==TrialLevel.BigFish;
        internal bool FishDefeated { get; private set; }
        internal float WaterY=>QuayDuel?5.899f:0;
        internal float DepartureTime { get; private set; }=-1;
        internal Vector3 DeparturePoint {get;private set;}
        Vector3 QuayStart=>new(0,6.18f,-177);
        Renderer[] entranceRenderers;
        const float BreachAt=1.45f,LandAt=3.15f,EntranceEnd=4.35f;
        [SerializeField] GameObject quayGate;

        internal bool OnQuayWater(Vector3 p)=>Mathf.Abs(p.x)<25 && p.z>=-174 && p.z< -144;
        internal bool AtFishEntry(Vector3 p)=>QuayDuel?
            !FishDefeated && OnQuayWater(p) && p.z> -173.5f && p.y<WaterY+.16f:
            p.y<.15f && p.z>16.2f;

        void PrepareQuay()
        {
            var gate=quayGate.GetComponent<MeshCollider>();
            gate.enabled=false;
            quayGate.GetComponent<MeshRenderer>().enabled=false;
            var wall=quayGate.AddComponent<BoxCollider>();
            wall.center=gate.sharedMesh.bounds.center;
            wall.size=gate.sharedMesh.bounds.size;

            // Build the rig and wave pool during world loading, before the first water contact.
            Spawn(new Vector3(0,WaterY,-162),true);
            enemies[0].gameObject.SetActive(false);
        }

        void EnterQuay()
        {
            if(GateOpen || FishDefeated)return;
            Checkpoint=QuayStart;quayGate.SetActive(true);
            var fish=enemies[0];
            fish.gameObject.SetActive(true);
            fish.ScaleForParty(1);fish.ResetFighter();
            GateOpen=true;fish.Boss.OpenQuay();
            // Leave space behind the player for the camera when it returns from the close-up.
            var entry=Player.transform.position;
            if(entry.z< -169.5f)Player.Teleport(new Vector3(entry.x,WaterY+.03f,-169.5f));
            BeginFishEntrance();
        }

        void FinishQuay(TrialEnemy fish)
        {
            FishDefeated=true;GateOpen=false;Checkpoint=WorldStart;quayGate.SetActive(false);
            fish.Boss.CancelAttack();
            DepartureTime=Time.time;DeparturePoint=fish.transform.position;
            CameraRig.Kick(.55f);
            Effects.Sound("tideImpact",fish.transform.position,.65f);
            if(!WorldSave.Write(this,0))Hud.Notify("保存失败，请重试",3);
            StartCoroutine(DissolveFish(fish));
        }

        System.Collections.IEnumerator DissolveFish(TrialEnemy fish)
        {
            var p=fish.transform.position;
            for(int i=0;i<12;i++)
            {
                yield return new WaitForSeconds(.12f);
                Effects.Burst(p+Vector3.up*(1.65f-i*.12f),i%2==0?new Color(.025f,.08f,.1f):new Color(.42f,.84f,.92f),10);
                fish.transform.position=p-Vector3.up*(i*i*.026f);
            }
            fish.gameObject.SetActive(false);
        }

        internal float ShadowProgress=>Mathf.InverseLerp(0,BreachAt-.24f,fishTime);
        float QuayLeap=>Mathf.InverseLerp(BreachAt,LandAt,fishTime);
        void TickQuayEntrance(float dt)
        {
            float before=fishTime;
            fishTime+=dt;
            if(fishTime>=EntranceEnd)
            {
                EndFishEntrance();
                return;
            }
            var b=enemies[0].transform.position;
            if(before<.24f && fishTime>=.24f)Effects.Sound("tideCharge",b,.72f);
            if(before<BreachAt && fishTime>=BreachAt || before<LandAt && fishTime>=LandAt)
            {
                Effects.SkillImpact(b,new Color(.21f,.84f,1));
                CameraRig.Kick(.45f);
            }
            var view=CameraRig.View;
            float orbit=Mathf.SmoothStep(0,1,fishTime/LandAt);
            float rise=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.95f,BreachAt,fishTime));
            float lift=Mathf.Max(0,FishHeight);
            var eye=b+Vector3.Lerp(new Vector3(-5.2f,1.65f,-11.4f),new Vector3(2.7f,3.2f,-11),orbit);
            eye.y+=lift*.66f;
            var focus=b+Vector3.up*(.12f+3.55f*rise+lift);
            if(InkMainMenu.ReducedMotion){eye=b+new Vector3(1,3,-11.6f);focus=b+Vector3.up*4.7f;}
            float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.62f,EntranceEnd,fishTime));
            if(blend>0)CameraRig.Snap(true);
            view.transform.SetPositionAndRotation(Vector3.Lerp(eye,view.transform.position,blend),
                Quaternion.Slerp(Quaternion.LookRotation(focus-eye),view.transform.rotation,blend));
            view.fieldOfView=Mathf.Lerp(48,60,blend);
        }
        internal bool FishEntering=>fishTime>=0;
        internal float FishHeight
        {
            get
            {
                if(!GateOpen)return -11;
                if(!FishEntering)return 0;
                if(QuayDuel)return -11*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(BreachAt-.38f,BreachAt,fishTime)))+12*QuayLeap*(1-QuayLeap);
                float leap=Mathf.Clamp01((fishTime-.43f)/1.32f);
                return -11*(1-Mathf.SmoothStep(0,1,fishTime/.43f))+8*leap*(1-leap);
            }
        }

        void BeginFishEntrance()
        {
            fishTime=0;
            entranceRenderers=Player.GetComponentsInChildren<Renderer>(true);
            foreach(var part in entranceRenderers)part.forceRenderingOff=true;
            Player.transform.rotation=Quaternion.identity;
            CameraRig.Snap(true);
            CameraRig.Frozen=true;
            TickFishEntrance(0);
        }

        void EndFishEntrance()
        {
            fishTime=-1;
            foreach(var part in entranceRenderers)if(part)part.forceRenderingOff=false;
            entranceRenderers=null;
            CameraRig.Frozen=false;
            CameraRig.Snap(true);
            Input.SuppressCombat();
        }

        void TickFishEntrance(float dt)
        {
            if(QuayDuel){TickQuayEntrance(dt);return;}
            float before=fishTime;
            fishTime+=dt;
            var boss=enemies[0].transform.position;
            if(before<.43f && fishTime>=.43f || before<1.75f && fishTime>=1.75f)
            {
                Effects.SkillImpact(boss,new Color(.16f,.82f,1));
                Effects.Sound("tideCharge",boss,fishTime<1?.78f:1.1f);
            }
            var view=CameraRig.View;
            bool still=InkMainMenu.ReducedMotion;
            float orbit=still?.5f:Mathf.SmoothStep(0,1,fishTime/2.45f);
            Vector3 eye=boss+new Vector3(Mathf.Lerp(3,-2,orbit),Mathf.Lerp(1.4f,3,orbit),-11);
            Vector3 focus=boss+Vector3.up*(3.55f+Mathf.Max(0,FishHeight));
            Quaternion angle=Quaternion.LookRotation(focus-eye);
            float blend=Mathf.SmoothStep(0,1,(fishTime-2.05f)/.95f);
            if(blend>0)
            {
                CameraRig.Snap(true);
                eye=Vector3.Lerp(eye,view.transform.position,blend);
                angle=Quaternion.Slerp(angle,view.transform.rotation,blend);
            }
            view.transform.SetPositionAndRotation(eye,angle);
            view.fieldOfView=Mathf.Lerp(51,60,blend);
            if(fishTime<3)return;
            EndFishEntrance();
        }
    }
}
