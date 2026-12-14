using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialPlayer
    {
        TrialFighter chaseTarget;
        float chaseRemaining;

        void TickAttackChase(float dt,TrialInput input)
        {
            if(Combo==23){if(Progress>.40f && Progress<.70f)Move(-transform.forward*3.2f,dt);return;}
            if(Progress<.08f || Progress>.50f || chaseRemaining<=0 || dt<=0)return;
            Vector3 direction=transform.forward;float step;
            if(chaseTarget && chaseTarget.Alive)
            {
                var offset=Vector3.ProjectOnPlane(chaseTarget.transform.position-transform.position,Vector3.up);
                // Backward input deliberately cancels assistance; never reacquire mid-swing.
                if(Vector3.Dot(MoveDirection(input),offset.normalized)<-.35f)return;
                if(Vector3.Angle(transform.forward,offset)>100 || Mathf.Abs(chaseTarget.transform.position.y-transform.position.y)>1.8f)return;
                float radius=chaseTarget is TrialEnemy enemy?enemy.BodyRadius:.28f;
                float gap=Mathf.Max(0,offset.magnitude-(1.45f+radius));
                if(gap<=.01f)return;
                if(Physics.Linecast(transform.position+Vector3.up,chaseTarget.transform.position+Vector3.up,1,QueryTriggerInteraction.Ignore))return;
                if(Progress<.30f)Turn(offset,600,dt);
                direction=transform.forward;
                float stride=(Combo==1 || Combo==5?10:8)*dt;
                if(Combo==0 || Combo==1 || Combo==18 || Combo==19)
                {
                    // Integrate the advance over the frame so the burst travels equally at 30 and 120 Hz.
                    bool heavy=Action==FighterAction.Heavy;
                    float start=heavy?.15f:.08f,end=heavy?.40f:.32f;
                    float previous=Mathf.InverseLerp(start,end,Progress-dt/ActionDuration);
                    float current=Mathf.InverseLerp(start,end,Progress);
                    float remaining=1-Mathf.SmoothStep(0,1,previous);
                    stride=remaining>0?chaseRemaining*(1-(1-Mathf.SmoothStep(0,1,current))/remaining):0;
                }
                step=Mathf.Min(gap,chaseRemaining,stride);
            }
            else step=Mathf.Min(chaseRemaining,2.2f*dt);
            Move(direction*(step/dt),dt);chaseRemaining-=step;
        }
    }
}
