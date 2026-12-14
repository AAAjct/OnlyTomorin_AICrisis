using System.Collections.Generic;
using UnityEngine;

namespace TomorinTrial
{
    // Uses DeepSeek's own skeleton; the controller owns movement and hit timing.
    public sealed class TrialBossRig : MonoBehaviour
    {
        TrialEnemy fighter;
        TrialBoss brain;
        Transform model,spine,chest,head,leftArm,rightArm,leftForearm,rightForearm,leftLeg,rightLeg,leftKnee,rightKnee,leftFoot,rightFoot,leftToes,rightToes;
        Transform[] joints,tails,hair;
        Quaternion[] bind;
        Vector3 origin;
        Quaternion rotation;
        float clock;
        float gaitDistance,locomotion,soleHeight;
        Vector3 lastPosition;
        readonly List<(SkinnedMeshRenderer skin,int pot,int angry,int blink,int mouth)> expressions=new();
        float potWeight;
        public Transform[] DrivenBones => joints;

        public void Initialize(TrialEnemy owner,TrialBoss controller,Transform visual)
        {
            fighter=owner;brain=controller;model=visual;origin=model.localPosition;rotation=model.localRotation;
            expressions.Clear();
            foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh=skin.sharedMesh;
                if(mesh.blendShapeCount>0)expressions.Add((skin,mesh.GetBlendShapeIndex("TiePen"),mesh.GetBlendShapeIndex("angry"),mesh.GetBlendShapeIndex("blink"),mesh.GetBlendShapeIndex("oh")));
            }
            var all=model.GetComponentsInChildren<Transform>();
            spine=Find(all,"spine");chest=Find(all,"chest");head=Find(all,"head");
            leftArm=Find(all,"upper_arm.L");rightArm=Find(all,"upper_arm.R");
            leftForearm=Find(all,"lower_arm.L");rightForearm=Find(all,"lower_arm.R");
            leftLeg=Find(all,"upper_leg.L");rightLeg=Find(all,"upper_leg.R");
            leftKnee=Find(all,"lower_leg.L");rightKnee=Find(all,"lower_leg.R");
            leftFoot=Find(all,"foot.L");rightFoot=Find(all,"foot.R");
            leftToes=Find(all,"toes.L");rightToes=Find(all,"toes.R");
            lastPosition=transform.position;
            soleHeight=SupportHeight();
            var tailList=new List<Transform>();var hairList=new List<Transform>();
            foreach(var t in all)
            {
                if(t.name.StartsWith("WeiBa") && !t.name.EndsWith("_end"))tailList.Add(t);
                if((t.name.StartsWith("ErDuo") || t.name.StartsWith("DaiMao") || t.name.StartsWith("Hou_hair")) && !t.name.EndsWith("_end"))hairList.Add(t);
            }
            tails=tailList.ToArray();hair=hairList.ToArray();
            var driven=new List<Transform>{spine,chest,head,leftArm,rightArm,leftForearm,rightForearm,leftLeg,rightLeg,leftKnee,rightKnee,leftFoot,rightFoot};
            driven.AddRange(tails);driven.AddRange(hair);driven.RemoveAll(t=>!t);
            joints=driven.ToArray();bind=new Quaternion[joints.Length];
            for(int i=0;i<joints.Length;i++)bind[i]=joints[i].localRotation;
            Pose(DeepFishSkill.None,0,0,0,false);
        }

        Mesh crown;
        internal void AttachCrown(Material gilt)
        {
            if(!head)return;
            var obj=new GameObject("潮冠",typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetPositionAndRotation(transform.TransformPoint(0,1.89f,-.46f),transform.rotation);
            obj.transform.SetParent(head,true);
            var points=new List<Vector3>();
            var faces=new List<int>();
            // Thin, broken crescents and swept vanes form one head-bound silhouette.
            for(int side=-1;side<=1;side+=2)
            for(int arc=0;arc<2;arc++)
            for(int i=0;i<=32;i++)
            {
                float t=i/32f;
                float a=Mathf.Lerp(.08f+arc*.27f,2.25f-arc*.54f,t);
                var radial=new Vector3(side*Mathf.Sin(a),Mathf.Cos(a),0);
                float r=1.29f+arc*.13f;
                float tooth=arc==0 && i%4==1?.24f*(1-t):0;
                int n=points.Count;
                points.Add(radial*r);
                points.Add(radial*(r+tooth+.012f+(1-arc)*.05f*(1-t)));
                if(i>0)faces.AddRange(new[]{n-2,n-1,n,n,n-1,n+1,n,n-1,n-2,n+1,n-1,n});
            }
            crown=new Mesh{name="Tidal diadem"};
            crown.SetVertices(points);crown.SetTriangles(faces,0);var normals=new Vector3[points.Count];
            System.Array.Fill(normals,Vector3.forward);
            crown.normals=normals;
            obj.GetComponent<MeshFilter>().sharedMesh=crown;
            var renderer=obj.GetComponent<MeshRenderer>();renderer.sharedMaterial=gilt;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        void OnDestroy(){if(crown)Destroy(crown);}

        static Transform Find(Transform[] all,string label)
        {foreach(var t in all)if(t.name==label)return t;return null;}

        void LateUpdate()
        {
            var displacement=Vector3.ProjectOnPlane(transform.position-lastPosition,Vector3.up);
            lastPosition=transform.position;
            if(!fighter || fighter.CombatFrozen || Time.deltaTime<=0)return;
            clock+=Time.deltaTime;
            // Observe the actor, including interpolated network movement and skill rushes.
            // Teleports must not turn into a burst of footsteps.
            float distance=displacement.magnitude<2?displacement.magnitude:0;
            locomotion=Mathf.MoveTowards(locomotion,Mathf.Clamp01(distance/Time.deltaTime/2.6f),Time.deltaTime*12);
            gaitDistance+=distance;
            Pose(brain.Skill,brain.SkillProgress,locomotion,clock,brain.Enraged,!fighter.Alive,fighter.Progress,fighter.Vulnerable || fighter.Flinching,gaitDistance*Mathf.PI*2/1.25f);
        }

        public void Pose(DeepFishSkill skill,float p,float movement,float time,bool enraged,bool dead=false,float death=0,bool stagger=false,float gaitPhase=-1)
        {
            potWeight=Mathf.MoveTowards(potWeight,enraged?100:0,Time.unscaledDeltaTime*160);
            float blink=Mathf.Pow(Mathf.Max(0,Mathf.Sin(time*1.55f)),24)*100;
            foreach(var face in expressions)
            {
                if(face.pot>=0)face.skin.SetBlendShapeWeight(face.pot,potWeight);
                if(face.angry>=0)face.skin.SetBlendShapeWeight(face.angry,enraged?65:skill!=DeepFishSkill.None?25:0);
                if(face.blink>=0)face.skin.SetBlendShapeWeight(face.blink,blink);
                if(face.mouth>=0)face.skin.SetBlendShapeWeight(face.mouth,skill==DeepFishSkill.Enrage?70:0);
            }
            float turn=0;
            if(skill==DeepFishSkill.ReverseTail)
            {
                turn=p<.43f?0:p<.66f?Mathf.SmoothStep(0,180,Mathf.InverseLerp(.43f,.63f,p)):p<.84f?180:Mathf.SmoothStep(180,0,Mathf.InverseLerp(.84f,1,p));
                skill=DeepFishSkill.TailSweep;
                p=p<.30f?p/.30f*.36f:p<.43f?.36f+(p-.30f)/.13f*.28f:p<.50f?.64f+(p-.43f)/.07f*.36f:p<.66f?(p-.50f)/.16f*.36f:p<.80f?.36f+(p-.66f)/.14f*.28f:.64f+(p-.80f)/.20f*.36f;
            }
            else if(skill==DeepFishSkill.RiptideRush){skill=DeepFishSkill.TidalCharge;p=p<.46f?p/.46f:(p-.46f)/.54f;}
            else if(skill==DeepFishSkill.DelayedSlam){skill=DeepFishSkill.BellySlam;p=p<.42f?p/.42f*.24f:p<.72f?.24f+(p-.42f):.54f+(p-.72f)/.28f*.46f;}
            else if(skill==DeepFishSkill.AbyssRain)skill=DeepFishSkill.Maelstrom;
            for(int i=0;i<joints.Length;i++)joints[i].localRotation=bind[i];
            // FBX bind rotation tilts its local Y axis; yaw in actor space keeps the turn upright.
            model.localPosition=origin;model.localRotation=Quaternion.AngleAxis(turn,Vector3.up)*rotation;
            bool swimming=brain && brain.WaterDuel && !dead && !stagger;
            if(swimming)
            {
                float stroke=Mathf.Sin(time*6);
                float dive=skill==DeepFishSkill.Undertow?Mathf.Sin(Mathf.Clamp01(p/.62f)*Mathf.PI):0;
                float depth=(skill==DeepFishSkill.None?.82f:skill==DeepFishSkill.TidalCharge?.94f:.46f)+.52f*dive;
                model.localPosition+=Vector3.up*(.09f*stroke-depth+brain.EntryHeight);
                model.localRotation=Quaternion.Euler(14*movement,0,6*stroke*movement)*model.localRotation;
            }
            bool walking=!swimming && !dead && !stagger && (skill==DeepFishSkill.None || skill==DeepFishSkill.TidalCharge);
            movement=walking?Mathf.Clamp01(movement):0;
            float gait=Mathf.Sin(gaitPhase>=0?gaitPhase:time*7.6f),sway=Mathf.Sin(time*2.2f);
            float lean=5,twist=sway*(3+movement*4),arms=68,lift=0,tail=0;
            float leftSwing=gait*38*movement,rightSwing=-leftSwing;
            float leftBend=Mathf.Max(0,-gait)*58*movement,rightBend=Mathf.Max(0,gait)*58*movement;
            Rotate(leftLeg,transform.right,leftSwing);Rotate(rightLeg,transform.right,rightSwing);
            Rotate(leftKnee,transform.right,leftBend);Rotate(rightKnee,transform.right,rightBend);
            Rotate(leftFoot,transform.right,-leftSwing-leftBend);Rotate(rightFoot,transform.right,-rightSwing-rightBend);
            if(skill==DeepFishSkill.TailSweep)
            {
                float wind=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.36f,p));
                float strike=TrialBoss.TailStrike(Mathf.InverseLerp(.36f,.64f,p));
                float recover=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,1,p));
                twist=(-48*wind+150*strike)*recover;tail=(-30*wind+95*strike)*recover;arms=46;lean=12;
            }
            if(skill==DeepFishSkill.TidalCharge)
            {float thrust=Mathf.Sin(Mathf.InverseLerp(.27f,.79f,p)*Mathf.PI);lean=15+thrust*25;arms=26;tail=22;}
            if(skill==DeepFishSkill.BellySlam)
            {
                float coil=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.2f,p))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,.3f,p)));
                float flight=Mathf.InverseLerp(.24f,.54f,p);
                float jump=4*flight*(1-flight);
                float impact=Mathf.Sin(Mathf.InverseLerp(.54f,.82f,p)*Mathf.PI);
                float crouch=coil+impact;
                lift=jump*2.85f-crouch*.08f;
                lean=5+32*crouch-18*jump;arms=68-95*jump-30*coil;
                twist=26*coil-34*jump+18*impact;
                Rotate(leftLeg,transform.right,-jump*65-crouch*36);
                Rotate(rightLeg,transform.right,-jump*26-crouch*36);
                Rotate(leftKnee,transform.right,jump*95+crouch*66);
                Rotate(rightKnee,transform.right,jump*67+crouch*66);
                Rotate(leftForearm,transform.right,-55*coil+35*impact);
                Rotate(rightForearm,transform.right,-54*jump);
                tail=22*coil-32*jump+42*impact;
            }
            if(skill==DeepFishSkill.TideRake)
            {
                for(int i=0;i<3;i++)
                {
                    float t=p-TrialBoss.PulseTime(i);
                    float strike=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Abs(t)/.1f));
                    float reach=Mathf.Sin(Mathf.InverseLerp(-.16f,0,t)*Mathf.PI);
                    float side=i==1?-1:1;
                    lean+=strike*35-reach*13;twist+=side*(reach*31-strike*22);
                    tail+=side*strike*47;arms-=reach*54+strike*14;
                    Rotate(i==1?leftForearm:rightForearm,transform.right,28*strike-66*reach);
                }
            }
            if(skill==DeepFishSkill.BubbleBarrage)
            {arms=15;lean=-12;twist=Mathf.Sin(p*Mathf.PI*6)*7;Rotate(leftForearm,transform.right,-65);Rotate(rightForearm,transform.right,-65);}
            if(skill==DeepFishSkill.Maelstrom || skill==DeepFishSkill.Enrage)
            {arms=-35;lean=-12;twist=Mathf.Sin(p*Mathf.PI*2)*22;tail=Mathf.Sin(p*Mathf.PI*6)*25;}
            if(skill==DeepFishSkill.None && !dead && !stagger)
            {
                float breath=Mathf.Sin(time*2.7f);
                lean+=breath*2+movement*4;
                arms-=7+breath*3;
                Rotate(leftForearm,transform.right,-26+breath*5);
                Rotate(rightForearm,transform.right,-14-breath*4);
                Rotate(head,transform.up,-twist*.7f);
            }
            if(stagger){lean=-28;arms=80;lift=-.06f;twist=8;}
            Rotate(leftArm,transform.forward,arms);Rotate(rightArm,transform.forward,-arms);
            Rotate(leftArm,transform.right,-12-gait*movement*10);Rotate(rightArm,transform.right,-12+gait*movement*10);
            Rotate(leftForearm,transform.right,-22);Rotate(rightForearm,transform.right,-22);
            Rotate(spine,transform.right,lean*.65f);Rotate(chest,transform.right,lean*.35f);
            Rotate(chest,transform.up,twist);Rotate(head,transform.right,-lean*.4f);
            for(int i=0;i<tails.Length;i++)
                Rotate(tails[i],transform.up,Mathf.Sin(time*(enraged?5:3.5f)-i*.55f)*(enraged?13:8)+tail/(1+i*.22f));
            for(int i=0;i<hair.Length;i++)Rotate(hair[i],transform.right,Mathf.Sin(time*3.7f-i*.6f)*3.2f);
            // Ground the supporting sole after the full pose. Only the slam deliberately jumps.
            if(!dead && !swimming)model.localPosition+=Vector3.up*(soleHeight-SupportHeight());
            model.localPosition+=Vector3.up*lift;
            if(dead)
            {
                float fall=Mathf.SmoothStep(0,1,death);
                model.localRotation=rotation*Quaternion.Euler(-78*fall,0,12*fall);
                model.localPosition+=Vector3.down*(.15f*fall);
            }
        }

        float SupportHeight()
        {
            if(!leftFoot || !rightFoot || !leftToes || !rightToes)return 0;
            return Mathf.Min(Mathf.Min(transform.InverseTransformPoint(leftFoot.position).y,transform.InverseTransformPoint(rightFoot.position).y),
                Mathf.Min(transform.InverseTransformPoint(leftToes.position).y,transform.InverseTransformPoint(rightToes.position).y));
        }

        static void Rotate(Transform joint,Vector3 axis,float degrees)
        {if(joint)joint.rotation=Quaternion.AngleAxis(degrees,axis)*joint.rotation;}
    }
}
