using UnityEngine;
using UnityEngine.Rendering;

namespace TomorinTrial
{
    public sealed partial class TrialEffects
    {
        sealed class SwordVisual
        {
            public Transform root;
            public LineRenderer edge,halo;
            public Vector3 direction;
            public TrialCombatCue cue;
            public float remaining;
        }
        readonly SwordVisual[] swordVisuals=new SwordVisual[96];
        int nextSwordVisual;

        bool PlaySwordCue(TrialCombatEvent value,bool local)
        {
            if(PlaySwordArtCue(value,local))return true;
            var cue=value.cue;
            if(cue==TrialCombatCue.BlueSand)
            {
                int slot=nextSwordVisual++%swordVisuals.Length;
                var visual=swordVisuals[slot];
                if(visual==null)
                {
                    var root=new GameObject("Sword flight "+slot).transform;root.SetParent(transform,false);
                    visual=new SwordVisual{root=root};
                    visual.halo=SwordLine(root,"Aura");visual.edge=SwordLine(root,"Blade");swordVisuals[slot]=visual;
                }
                visual.root.gameObject.SetActive(true);visual.root.SetPositionAndRotation(value.position,Quaternion.LookRotation(value.forward));
                visual.direction=value.forward;visual.cue=cue;visual.remaining=TrialSwordFlight.Lifetime(cue);
                visual.edge.positionCount=visual.halo.positionCount=5;
                for(int i=0;i<5;i++)
                {
                    Vector3 point=i==0 || i==4?new Vector3(-.07f,0,0):i==1?new Vector3(0,.13f,.02f):i==2?new Vector3(.08f,0,0):new Vector3(0,-.08f,-.02f);
                    visual.edge.SetPosition(i,point);visual.halo.SetPosition(i,point);
                }
                visual.edge.widthMultiplier=.07f;visual.halo.widthMultiplier=.14f;
                visual.edge.widthCurve=visual.halo.widthCurve=new AnimationCurve(new Keyframe(0,.08f),new Keyframe(.5f,1),new Keyframe(1,.08f));
                Color tint=new Color(.12f,.28f,.55f);
                visual.edge.startColor=visual.edge.endColor=tint;tint.a=.25f;visual.halo.startColor=visual.halo.endColor=tint;
                return true;
            }
            if(cue==TrialCombatCue.SakuraScatter)
            {
                if((value.end-value.position).sqrMagnitude>.04f)Art(value,.29f);
                PressureBurst(value.end,value.forward,.82f);
                Sound("skillSakura",value.position);
                if(local)Rumble(.24f,.72f,.10f);
                return true;
            }
            if(cue==TrialCombatCue.SandImpact)
            {
                GroundWake(value.position,1.52f);
                Burst(value.position,new Color(.52f,.49f,.42f),18);Sound("skillSand",value.position);
                if(local){game.CameraRig.Kick(.38f);Rumble(.5f,.65f,.14f);}return true;
            }
            return false;
        }
        LineRenderer SwordLine(Transform root,string label)
        {
            var obj=new GameObject(label);obj.transform.SetParent(root,false);
            var line=obj.AddComponent<LineRenderer>();line.sharedMaterial=particles;line.useWorldSpace=false;
            line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;line.numCapVertices=2;return line;
        }
        internal void DashMist(Vector3 feet,Vector3 direction)
        {
            Vector3 side=Vector3.Cross(Vector3.up,direction);
            for(int sign=-1;sign<=1;sign+=2)
            {
                Vector3 sweep=side*sign;
                vapor.Emit(new ParticleSystem.EmitParams{
                    position=feet+Vector3.up*.24f+sweep*.23f,
                    velocity=sweep*2.1f-direction*1.7f+Vector3.up*(sign>0?.68f:1.25f),
                    startSize=1.04f,startLifetime=.38f,rotation=Time.time*475+sign*90,
                    startColor=new Color(.68f,.64f,.58f,.34f)},1);
            }
        }
        void TickSwordEffects()
        {
            TickSwordArtEffects();
            float dt=Time.deltaTime;
            foreach(var visual in swordVisuals)
            {
                if(visual==null || !visual.root.gameObject.activeSelf)continue;
                float travel=TrialSwordFlight.Speed(visual.cue)*Mathf.Min(dt,visual.remaining);
                bool wall=Physics.SphereCast(visual.root.position,TrialSwordFlight.Radius(visual.cue),visual.direction,out _,travel,1,QueryTriggerInteraction.Ignore);
                visual.root.position+=visual.direction*travel;visual.remaining-=dt;
                if(wall || visual.remaining<=0)visual.root.gameObject.SetActive(false);
            }
        }
    }
}
