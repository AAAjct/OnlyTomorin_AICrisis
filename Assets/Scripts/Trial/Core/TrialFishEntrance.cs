using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialGame
    {
        float fishTime=-1;
        internal bool FishEntering=>fishTime>=0;
        internal float FishHeight
        {
            get
            {
                if(!GateOpen)return -5;
                if(!FishEntering)return 0;
                float leap=Mathf.Clamp01((fishTime-.43f)/1.32f);
                return -5*(1-Mathf.SmoothStep(0,1,fishTime/.43f))+8*leap*(1-leap);
            }
        }

        void BeginFishEntrance()
        {
            fishTime=0;
            Player.transform.rotation=Quaternion.identity;
            CameraRig.Snap(true);
            CameraRig.Frozen=true;
            TickFishEntrance(0);
        }

        void TickFishEntrance(float dt)
        {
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
            Vector3 eye=boss+new Vector3(Mathf.Lerp(1.95f,-1.15f,orbit),Mathf.Lerp(.53f,1.55f,orbit),-4.75f);
            Vector3 focus=boss+Vector3.up*(1.1f+Mathf.Max(0,FishHeight)*.66f);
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
            fishTime=-1;CameraRig.Frozen=false;Input.SuppressCombat();
        }
    }
}
