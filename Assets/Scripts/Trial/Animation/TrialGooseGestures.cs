using UnityEngine;
namespace TomorinTrial
{
    public sealed partial class TrialPlayer
    {
        internal int Gesture=-1;
        internal Vector3 KickPoint;
        internal float GestureAge;
        internal bool Kicking=>game && game.Finishing;
        static readonly string[] clips={"Kick","Cry","Hey","Laugh","Call"};
        internal static readonly float[] lengths={2.62f,5.75f,1.28f,2.48f,2.88f};
        AudioSource call;
        static readonly float[] delays={.36f,.18f,.24f,.13f,.29f};
        internal void PrepareKick()
        {
            ClearAttackInputs();ClearCombatHold();EndGesture();Down=false;Begin(FighterAction.Free,0);
            PlanarVelocity=rushVelocity=Vector3.zero;airborneCombo=false;MoveBlend=0;
        }
        internal void GestureStart(int id)
        {
            EndGesture();Gesture=id;GestureAge=0;
            if(!call){call=gameObject.AddComponent<AudioSource>();call.playOnAwake=false;call.spatialBlend=0;}
            call.clip=Resources.Load<AudioClip>("Trial/Audio/Goose"+clips[id]);
            call.volume=.84f*TrialPreferences.AudioLevel(0)*TrialPreferences.AudioLevel(1);
            call.PlayDelayed(id==0 && Kicking?.10f:delays[id]);
        }
        internal void EndGestureSound(){if(call)call.Stop();}
        internal void EndGesture(){Gesture=-1;EndGestureSound();}
        void TickGesture(TrialInput input,float dt)
        {
            if(Gesture<0)return;
            GestureAge+=dt;
            if(Action!=FighterAction.Free || input.Move.sqrMagnitude>.01f || input.Attack || input.Heavy || input.Guard || input.Dodge || input.Heal || input.Jump || GestureAge>=lengths[Gesture])EndGesture();
        }
    }
    public sealed partial class TrialRig
    {
        bool concealed;
        bool hadHat,hadMask;
        SkinnedMeshRenderer gooseFace;
        void Expression(int id,float strength,float voice)
        {
            if(!gooseFace)return;
            // Paired eyelids and mouth shapes on Tomori_mesh.
            float eyes=id is 1 or 3?100:0;
            gooseFace.SetBlendShapeWeight(12,strength*eyes);
            gooseFace.SetBlendShapeWeight(13,strength*eyes);
            gooseFace.SetBlendShapeWeight(49,strength*eyes);
            gooseFace.SetBlendShapeWeight(50,strength*eyes);
            gooseFace.SetBlendShapeWeight(4,id==3?voice:0);
            gooseFace.SetBlendShapeWeight(27,id==1?voice:0);
            gooseFace.SetBlendShapeWeight(28,id is 0 or 2 or 4?voice:0);
        }
        void GesturePose(ref Vector3 hand,ref Vector3 other,ref float lean,ref float twist,ref float bank,ref Vector3 look,ref Quaternion turn,ref Vector3? pivot)
        {
            if(!player)return;
            int id=player.Gesture;
            if(concealed!=(id>=0))
            {
                concealed=id>=0;
                if(!gooseFace)foreach(var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                    if(skin.sharedMesh && skin.sharedMesh.blendShapeCount>50 && skin.sharedMesh.GetBlendShapeIndex("face_Base_obj_morph10")==12){gooseFace=skin;break;}
                if(!concealed)Expression(-1,0,0);
                if(concealed){hadHat=hat && hat.gameObject.activeSelf;hadMask=faceMask && faceMask.gameObject.activeSelf;}
                if(hat)hat.gameObject.SetActive(!concealed && hadHat);
                if(faceMask)faceMask.gameObject.SetActive(!concealed && hadMask);
                if(weapon)weapon.gameObject.SetActive(!concealed);
                if(backSheaths)backSheaths.gameObject.SetActive(!concealed);
            }
            if(id<0)return;
            float t=player.GestureAge;
            float w=Mathf.SmoothStep(0,1,Mathf.Min(t,TrialPlayer.lengths[id]-t)/.19f);
            float beat=Mathf.Sin(t*19);
            look=Vector3.zero;twist=bank=0;
            hand=new(.35f,.48f,.05f);other=new(-.35f,.48f,.05f);
            float voice=0;
            if(id==0)
            {
                // Hold the extended pose as in the clip, except during the timed quay hit.
                float hold=player.Kicking?0:Mathf.Clamp(t-.9f,0,.91f);
                float phase=t-hold;
                float air=Mathf.Clamp01((phase-.42f)/.94f),arc=4*air*(1-air);
                float kick=Ease(.46f,.81f,phase)*(1-Ease(.99f,1.31f,phase));
                float load=Ease(.03f,.30f,t)*(1-Ease(.30f,.45f,t));
                float land=Ease(1.23f,1.39f,phase)*(1-Ease(1.39f,1.69f,phase));
                pivot=Vector3.zero;
                model.localPosition=modelOrigin+Vector3.up*(arc*(player.Kicking?2.45f:.76f)-load*.06f-land*.065f);
                lean=load*24-17*kick+land*36;bank=8*kick-land*12;twist=-27*kick;
                turn=Quaternion.Euler(0,30*kick,16*kick);
                Leg(rightLeg,rightFoot,-105*kick,transform.right);Leg(leftLeg,leftFoot,38*arc,transform.right);
                hand+=new Vector3(.42f,.52f,-.28f)*arc;other+=new Vector3(-.21f,.31f,.29f)*arc;
                look=new(-10*land,-9*kick,-7*kick);
                voice=Ease(.26f,.49f,t)*(1-Ease(1.15f,1.41f,phase));
            }
            else if(id==1)
            {
                float sob=Ease(.44f,.98f,t);
                float gasp=Ease(1.62f,1.79f,t)*(1-Ease(1.97f,2.14f,t))
                    +Ease(2.24f,2.4f,t)*(1-Ease(2.58f,2.83f,t));
                lean=w*Mathf.Lerp(-22,40+beat*2-8*gasp,sob);
                look.x=w*Mathf.Lerp(-24,34+beat*3,sob);
                hand=Vector3.Lerp(hand,new Vector3(.17f,.91f+beat*.035f,.57f),sob*w);
                other=new(-hand.x,hand.y,hand.z);
                voice=1-Ease(1.55f,1.68f,t)+gasp+Ease(3.21f,3.44f,t)*(1-Ease(5.18f,5.44f,t));
            }
            else if(id==2)
            {
                float rise=Ease(.12f,.34f,t);
                lean=22*w*(1-rise);look.x=w*Mathf.Lerp(34,-6,rise);
                voice=.56f*rise*(1-Ease(.59f,.83f,t));
            }
            else if(id==3)
            {
                float shake=Mathf.Sin(t*7.7f)*w;
                lean=w*(6+beat*3-14*Ease(.76f,1.19f,t));
                look=new(w*(beat*4-7),26*shake,6*shake);
                twist=10*shake;bank=-4*shake;
                voice=(.79f+.21f*beat)*(1-Ease(2,2.31f,t));
            }
            else
            {
                float arch=Ease(.24f,.68f,t)*(1-Ease(1.65f,2.07f,t));
                float bow=1-Ease(.18f,.51f,t)+Ease(2.02f,2.36f,t);
                lean=w*(35*bow-25*arch);
                look=new(w*(30*bow-21*arch+3*beat),0,8*arch);
                hand+=new Vector3(.36f,.22f,-.32f)*arch+new Vector3(-.21f,.54f,.43f)*bow*w;
                other=new(-hand.x,hand.y,hand.z);
                voice=Ease(.23f,.38f,t)*(.86f+.14f*beat)*(1-Ease(2.38f,2.67f,t));
            }
            Expression(id,w,100*w*voice);
        }
    }
}
