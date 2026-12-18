using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialEffects
    {
        Material fractureMaterial;

        System.Collections.IEnumerator SwordFracture(Vector3 point,Vector3 forward,Vector3 normal,int move)
        {
            if(!fractureMaterial)fractureMaterial=new Material(Resources.Load<Shader>("Trial/VFX/SwordFracture"));
            var rotation=Quaternion.LookRotation(normal,forward);
            var matrix=Matrix4x4.TRS(point+normal*.035f,rotation,Vector3.one*6.6f);
            var quad=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var props=new MaterialPropertyBlock();
            var style=move switch
            {
                TrialPlayer.FrostDive=>Vector3.right,TrialPlayer.EmberDive=>Vector3.up,
                TrialPlayer.TwinDive=>Vector3.forward,_=>Vector3.zero
            };
            props.SetVector("_Style",style);
            var settings=new RenderParams(fractureMaterial){matProps=props,worldBounds=new Bounds(point,Vector3.one*7)};
            for(float age=0;age<1.1f;age+=Time.deltaTime)
            {
                props.SetFloat("_Age",age);
                Graphics.RenderMesh(settings,quad,0,matrix);
                yield return null;
            }
        }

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
            bool water=OverWater(cue.position) && NearSurface(cue.position,.32f);
            int move=cue.amount==2?20:(int)cue.amount;
            bool dive=landing && TrialPlayer.IsPlunge(move);
            if(water)
            {
                int drops=landing?56:26;
                SurfaceSplash(cue.position,Vector3.zero,landing?1.16f:.64f,TrialGraphicsBudget.Performance?drops/2:drops);
                if(!landing)Sound("wade",cue.position,1.12f);
            }
            else if(!dive)GroundWake(cue.position,landing?1.3f:.74f);
            if(landing)
            {
                Sound("landing",cue.position,.92f);
                if(dive)
                {
                    LandBlades(cue.position,cue.forward,move,water);
                    if(local){game.CameraRig.Kick(move==TrialPlayer.TwinDive?.55f:.36f);game.CameraRig.Pulse(3);Rumble(1,.88f,.23f);}
                }
                else if(local){game.CameraRig.Kick(.14f);Rumble(.67f,.32f,.11f);}
            }
            return true;
        }

        void LandBlades(Vector3 feet,Vector3 forward,int move,bool water)
        {
            bool frost=move==TrialPlayer.FrostDive,fire=move==TrialPlayer.EmberDive,twin=move==TrialPlayer.TwinDive;
            Vector3 up=Vector3.up;
            if(!water && Physics.Raycast(feet+up*.35f,-up,out var floor,.85f,TrialWorld.WorldCollisionMask,QueryTriggerInteraction.Ignore))
            {
                up=floor.normal;
                feet=floor.point;
                forward=Vector3.ProjectOnPlane(forward,up).normalized;
            }
            var right=Vector3.Cross(up,forward);
            var point=feet+forward*(twin?.13f:.38f);
            Sound("impactHeavy",point,twin?.79f:.94f);
            if(!water)
            {
                StartCoroutine(SwordFracture(point,forward,up,move));
                for(int sign=-1;sign<=1;sign+=2)
                {
                    // Dust rolls off the soles. Chips leave the ground beside the two blade tips.
                    var foot=feet+right*(sign*.18f);
                    var outward=right*sign;
                    var source=point+outward*(twin?.54f:.19f);
                    int rocks=TrialGraphicsBudget.Performance?4:8;
                    EmitChips(source+up*.18f,outward*1.35f+up*(twin?1.35f:.62f)+forward*.55f,
                        new Color(.38f,.34f,.30f),rocks,twin?.24f:.14f);
                    for(int i=0;i<rocks;i++)
                    {
                        var dir=outward*(1+(i%3)*.54f)+forward*(Mathf.Sin(i*2.4f)*1.9f);
                        vapor.Emit(new ParticleSystem.EmitParams{
                            position=foot+up*.055f+dir*.061f,velocity=dir*1.6f+up*(.14f+i%3*.13f),
                            startLifetime=.32f+i%4*.074f,startSize=.54f+i%3*.28f,rotation=i*137.5f,
                            startColor=new Color(.51f,.46f,.43f,.63f)},1);
                    }
                }
            }
            PrepareFragments();
            int count=TrialGraphicsBudget.Performance?14:28;
            for(int i=0;i<count;i++)
            {
                float a=i*2.39996f;
                var dir=right*Mathf.Cos(a)+forward*Mathf.Sin(a);
                if(frost)dir=(forward+right*(Mathf.Sin(a)*1.5f)).normalized;
                if(twin)dir=(right*(i%2==0?1:-1)+forward*Mathf.Sin(a)).normalized;
                bool ember=fire || !frost && Vector3.Dot(dir,right)<0;
                var travel=fire?dir*.55f+Vector3.Cross(up,dir):dir;
                var source=point+up*.05f+(twin?right*(ember?-.54f:.54f):dir*(fire?.52f:.12f));
                var tint=ember?new Color(1,.034f,.012f):new Color(.19f,.62f,1);
                bladeSparks.Emit(new ParticleSystem.EmitParams{
                    position=source,velocity=travel*(3+i%6)+up*(.6f+i*3%5),
                    startLifetime=.13f+i%5*.042f,startSize=.038f+i%4*.006f,startColor=tint},1);
                if(i%3!=0)
                    relicFragments.Emit(new ParticleSystem.EmitParams{
                        position=source,velocity=travel*(1.6f+i%4)+up*(1.6f+i%5*.91f),
                        startLifetime=.24f+i%4*.073f,startSize=(ember?.062f:.105f)+i%5*.032f,
                        rotation=i*137.5f,angularVelocity=240*Mathf.Cos(a),startColor=ember?Color.red:Color.blue},1);
                if(i%4<2)
                    vapor.Emit(new ParticleSystem.EmitParams{
                        position=source+dir*.21f,velocity=travel*2.1f+up*(ember?1.26f:.31f),
                        startLifetime=.42f+i%3*.13f,startSize=.88f+i%4*.21f,rotation=i*137.5f,
                        startColor=ember?new Color(.94f,.065f,.019f,.4f):new Color(.41f,.78f,1,.64f)},1);
            }
        }

        internal void ThrustWake(Transform actor)
        {
            const float length=TrialPlayer.AirThrustDistance+1.45f;
            for(int side=-1;side<=1;side+=2)
            {
                var tint=side<0?new Color(1,.016f,.041f):new Color(.09f,.52f,1);
                var line=Ribbon(tint,.125f,.13f,5);
                var start=actor.position+actor.right*(side*.36f)+Vector3.up*.89f;
                float reach=Physics.Raycast(start,actor.forward,out var wall,length,TrialWorld.WorldCollisionMask,QueryTriggerInteraction.Ignore)?wall.distance:length;
                for(int i=0;i<5;i++)RibbonPoint(line,i,start+actor.forward*(i*.25f*reach));
            }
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
