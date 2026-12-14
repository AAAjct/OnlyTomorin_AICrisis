using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialEffects
    {
        bool PlaySwordMotionCue(TrialCombatEvent cue,bool local)
        {
            if(cue.cue==TrialCombatCue.SwordTurn)return true;
            if(cue.cue==TrialCombatCue.SwordDescent)
            {
                PressureBurst(cue.position,Vector3.up,.74f);
                return true;
            }
            bool landing=cue.cue==TrialCombatCue.SwordLanding;
            if(!landing && cue.cue!=TrialCombatCue.SwordLeap)return false;
            GroundWake(cue.position,landing?1.3f:.74f);
            if(landing)
            {
                Sound("landing",cue.position,.92f);
                if(local){game.CameraRig.Kick(.14f);Rumble(.67f,.32f,.11f);}
            }
            return true;
        }

        void GroundWake(Vector3 feet,float strength)
        {
            int count=TrialGraphicsBudget.Performance?5:11;
            for(int i=0;i<count;i++)
            {
                float a=i*2.39996f;
                Vector3 outwards=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                vapor.Emit(new ParticleSystem.EmitParams{
                    position=feet+Vector3.up*.12f+outwards*.18f,
                    velocity=outwards*(strength*(2.2f+i%4))+Vector3.up*(.32f+i%3*.31f),
                    startLifetime=.21f+i%5*.043f,startSize=(.76f+i%3*.29f)*strength,
                    rotation=i*137.5f,startColor=new Color(.73f,.68f,.61f,.46f)},1);
            }
        }
    }
}
