using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialRig
    {
        // Local wrist paths, blade pitch/yaw and separate hip and shoulder turns.
        // Blade directions are relative to travel so shoulder turns cannot swing them behind the body.
        readonly struct DanceKey
        {
            public readonly Vector3 right,left,body,hips;
            public readonly Vector2 ice,ember;
            public DanceKey(Vector3 right,Vector2 ice,Vector3 left,Vector2 ember,
                Vector3 body,float turn,float stride,float drop)
            {
                this.right=right;this.ice=ice;this.left=left;this.ember=ember;
                this.body=body;hips=new Vector3(turn,stride,drop);
            }
        }

        // Frame 3 crosses the centre line. Frame 5 carries the weight into the next step.
        static readonly DanceKey Ready=new(new(.398f,.682f,.305f),new(112,12),new(-.416f,.607f,.196f),new(121,-18),new(4,-6,0),0,0,0);
        static readonly DanceKey[] Opening={
            Ready,
            new(new(.51f,1.12f,.08f),new(49,78),new(-.39f,.71f,.18f),new(116,-29),new(6,11,-4),9,6,.025f),
            new(new(.55f,1.26f,.36f),new(61,62),new(-.46f,.78f,.19f),new(110,-42),new(7,8,-5),3,-8,.035f),
            new(new(.22f,1.02f,.72f),new(88,0),new(-.49f,.78f,.13f),new(104,-53),new(12,-14,4),-13,-26,.057f),
            new(new(.02f,.76f,.55f),new(113,-62),new(-.46f,.82f,.14f),new(108,-56),new(14,-17,7),-18,-25,.063f),
            new(new(.16f,.72f,.49f),new(124,-46),new(-.42f,.88f,.12f),new(102,-60),new(10,-11,5),-15,-19,.048f)
        };
        static readonly DanceKey[] Rising={
            Opening[^1],
            new(new(.36f,.81f,.32f),new(108,20),new(-.5f,.65f,.18f),new(118,-76),new(12,-14,6),-17,-14,.094f),
            new(new(.49f,.92f,.15f),new(93,58),new(-.51f,.71f,.43f),new(111,-54),new(14,-8,5),-6,4,.117f),
            new(new(.53f,.93f,.1f),new(94,72),new(-.16f,.98f,.79f),new(90,0),new(12,15,-4),15,30,.076f),
            new(new(.5f,.76f,.15f),new(108,69),new(.06f,1.2f,.58f),new(67,58),new(6,22,-8),22,28,.026f),
            new(new(.49f,.67f,.18f),new(107,74),new(.01f,1.21f,.45f),new(64,66),new(5,16,-6),18,22,.019f)
        };
        static readonly DanceKey[] Sweep={
            Rising[^1],
            new(new(.54f,.7f,.17f),new(99,83),new(-.27f,1.16f,.38f),new(72,-12),new(13,17,-7),19,14,.09f),
            new(new(.54f,.69f,.42f),new(95,61),new(-.47f,1.09f,.2f),new(70,-57),new(19,9,-5),4,-7,.14f),
            new(new(.15f,.73f,.78f),new(94,0),new(-.55f,1.08f,.13f),new(68,-72),new(21,-14,3),-16,-30,.16f),
            new(new(-.04f,.75f,.54f),new(91,-65),new(-.53f,1.1f,.16f),new(64,-79),new(18,-22,7),-23,-29,.12f),
            new(new(.14f,.76f,.48f),new(95,-51),new(-.5f,1.17f,.18f),new(61,-74),new(12,-16,5),-18,-21,.068f)
        };
        static readonly DanceKey[] EmberFinish={
            Sweep[^1],
            new(new(.4f,.77f,.33f),new(112,28),new(-.55f,1.26f,.14f),new(53,-81),new(7,-19,7),-21,-19,.04f),
            new(new(.51f,.74f,.19f),new(114,56),new(-.56f,1.22f,.44f),new(64,-61),new(9,-11,4),-7,-6,.05f),
            new(new(.53f,.78f,.1f),new(108,73),new(-.15f,1.01f,.81f),new(89,0),new(16,16,-5),17,31,.095f),
            new(new(.46f,.85f,.1f),new(98,76),new(.08f,.8f,.6f),new(111,66),new(17,23,-8),26,32,.12f),
            new(new(.44f,.86f,.15f),new(102,63),new(.02f,.73f,.49f),new(117,75),new(12,18,-6),21,23,.079f)
        };
        static Vector3 Curve(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float u)
        {
            // Cubic B-spline. Shared control points carry velocity across input links.
            float v=1-u;
            return (a*(v*v*v)+b*(4-6*u*u+3*u*u*u)+c*(4-6*v*v+3*v*v*v)+d*(u*u*u))/6;
        }

        void Dance(int move,float p,ref Vector3 hand,ref Vector3 offhand,ref Quaternion? ice,
            ref Quaternion? ember,ref float lean,ref float twist,ref float bank,ref Quaternion rootTurn)
        {
            var keys=move==0?Opening:move==TrialPlayer.CrossDraw?Rising:move==TrialPlayer.LowReap?Sweep:EmberFinish;
            var before=move==0?null:move==TrialPlayer.CrossDraw?Opening:move==TrialPlayer.LowReap?Rising:Sweep;
            var after=move==0?Rising:move==TrialPlayer.CrossDraw?Sweep:move==TrialPlayer.LowReap?EmberFinish:null;
            float link=move==0?.51f:move==TrialPlayer.CrossDraw?.53f:.56f;
            float frame=p<.30f?p*10:3+2*(p-.30f)/(link-.30f);
            int k=Mathf.Min((int)frame,keys.Length-2);
            float u=Mathf.Clamp01(frame-k);
            var a=k==0 && before!=null?before[^2]:keys[Mathf.Max(k-1,0)];
            var b=keys[k];var c=keys[k+1];
            var d=k==keys.Length-2 && after!=null?after[1]:keys[Mathf.Min(k+2,keys.Length-1)];
            float settle=Ease(link,move==TrialPlayer.EmberReturn?.89f:1,p);
            hand=Vector3.Lerp(Curve(a.right,b.right,c.right,d.right,u),Ready.right,settle);
            offhand=Vector3.Lerp(Curve(a.left,b.left,c.left,d.left,u),Ready.left,settle);
            // Pelvis leads, shoulders follow, the tips finish last.
            float lead=u*(1-u);
            Vector3 body=Vector3.Lerp(Curve(a.body,b.body,c.body,d.body,u+.32f*lead),Ready.body,settle);
            Vector3 hips=Curve(a.hips,b.hips,c.hips,d.hips,u+.56f*lead);
            lean=body.x;twist=body.y;bank=body.z;
            rootTurn=Quaternion.Euler(0,hips.x*(1-settle),0);
            float stride=hips.y*(1-settle);
            bool leftStep=move is TrialPlayer.CrossDraw or TrialPlayer.EmberReturn;
            float lift=Mathf.Sin(Mathf.PI*TrialPlayer.CutStride(move,p))*12;
            Leg(leftLeg,leftFoot,-stride-(leftStep?lift:0));
            Leg(rightLeg,rightFoot,stride-(leftStep?0:lift));
            model.localPosition+=new Vector3(-stride*.0023f,-hips.z*(1-settle),Mathf.Abs(stride)*.002f);
            ice=Quaternion.Inverse(rootTurn)*Quaternion.Euler(Vector3.Lerp(Curve(a.ice,b.ice,c.ice,d.ice,u-.41f*lead),Ready.ice,settle));
            ember=Quaternion.Inverse(rootTurn)*Quaternion.Euler(Vector3.Lerp(Curve(a.ember,b.ember,c.ember,d.ember,u-.41f*lead),Ready.ember,settle));
            if(p>=.16f && p<=.54f)
                cuttingBlade=move is TrialPlayer.CrossDraw or TrialPlayer.EmberReturn?offhandWeapon:weapon;
        }
    }
}
