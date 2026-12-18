using UnityEngine;
namespace TomorinTrial
{
    public sealed partial class TrialEnemy
    {
        internal void KickDeath(){ClearCombatHold();Impact(null,Health,true);}
        internal void Sink(float t){ActionTime=t*ActionDuration;}
    }
    public sealed partial class TrialGame
    {
        TrialEnemy victim;
        Vector3 launch,landing,axis;
        float kickAge;
        internal bool Finishing=>victim!=null;
        internal void StartKick(TrialEnemy fish)
        {
            victim=fish;kickAge=0;CameraRig.Frozen=true;Hud.KickUI(true);
            fish.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(Player.transform.position-fish.transform.position,Vector3.up).normalized+Vector3.forward*.0001f);
            launch=Player.transform.position;
            axis=Vector3.ProjectOnPlane(fish.transform.position-launch,Vector3.up).normalized;
            if(axis==Vector3.zero)axis=Player.transform.forward;
            landing=fish.transform.position-axis*(fish.BodyRadius+.56f);
            landing.y=WaterY+.04f;
            Player.transform.rotation=Quaternion.LookRotation(axis);
            Player.PrepareKick();
        }
        internal void TickKick()
        {
            float prev=kickAge;kickAge+=Time.unscaledDeltaTime;
            float t=kickAge-Mathf.Clamp(kickAge-1.25f,0,.18f);
            if(prev<.35f && kickAge>=.35f)Player.GestureStart(0);
            if(prev<.85f && kickAge>=.85f)Effects.SurfaceSplash(launch,axis,1,25);
            Player.GestureAge=Mathf.Max(0,t-.35f);
            float drive=Mathf.SmoothStep(0,1,(t-.8f)/.45f)*(1-Mathf.SmoothStep(0,1,(t-1.25f)/.42f));
            Player.transform.position=Vector3.Lerp(launch,landing,Mathf.SmoothStep(0,1,(t-.65f)/.6f))+axis*(1.16f*drive);
            if(prev<1.25f && kickAge>=1.25f)
            {
                victim.KickDeath();
                Effects.Burst(Player.KickPoint,new Color(1,.74f,.35f),65);
                Effects.Sound("impactHeavy",Player.KickPoint);Effects.SurfaceSplash(landing,axis*5,1.8f,90);
                CameraRig.Kick(1);Player.EndGestureSound();
            }
            if(!victim.Alive)victim.Sink((t-1.25f)/1.07f);
            var view=CameraRig.View;
            var flank=Vector3.Cross(Vector3.up,axis);
            float contact=Mathf.SmoothStep(0,1,(t-.72f)/.5f);
            float fall=Mathf.SmoothStep(0,1,(t-1.25f)/.63f);
            var focus=Player.transform.position+axis*(.4f+.45f*contact+fall)+Vector3.up*(1+contact*1.7f);
            var eye=focus+flank*(3.25f+contact+fall*2)+axis*(1.9f-contact*3-fall*3)+Vector3.up*(.45f+fall);
            if(InkMainMenu.ReducedMotion)eye=landing+flank*6-axis*4+Vector3.up*3;
            else if(kickAge>=1.25f && kickAge<1.43f)eye+=flank*(.13f*Mathf.Sin(110*kickAge));
            var rotation=Quaternion.LookRotation(focus-eye);
            float blend=Mathf.SmoothStep(0,1,(kickAge-2.02f)/.38f);
            if(blend>0)CameraRig.Snap(true);
            view.transform.SetPositionAndRotation(Vector3.Lerp(eye,view.transform.position,blend),Quaternion.Slerp(rotation,view.transform.rotation,blend));
            view.fieldOfView=Mathf.Lerp(50-contact*5+fall*11,60,blend);
            if(kickAge<2.4f)return;
            Player.EndGesture();Player.Teleport(landing);CameraRig.Frozen=false;
            var fish=victim;victim=null;OnEnemyDied(fish,Player);Hud.KickUI(false);Hud.Farewell();Input.SuppressCombat();
        }
    }
}