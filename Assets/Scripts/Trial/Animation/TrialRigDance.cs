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
            new(new(.54f,1.39f,.19f),new(34,64),new(-.39f,.74f,.23f),new(114,-35),new(5,24,-9),18,12,.04f),
            new(new(.56f,1.35f,.38f),new(50,51),new(-.53f,.82f,.12f),new(105,-62),new(9,13,-5),6,-11,.06f),
            new(new(.21f,1.11f,.81f),new(87,0),new(-.54f,.91f,.07f),new(97,-78),new(18,-16,5),-19,-33,.11f),
            new(new(-.06f,.81f,.64f),new(118,-61),new(-.50f,.88f,.11f),new(94,-73),new(22,-28,11),-26,-32,.15f),
            new(new(.12f,.76f,.54f),new(116,-52),new(-.45f,.74f,.24f),new(118,-60),new(17,-17,7),-19,-25,.11f)
        };
        static readonly DanceKey[] Rising={
            Opening[^1],
            new(new(.35f,.87f,.25f),new(105,20),new(-.53f,.69f,.26f),new(129,-52),new(19,-26,9),-21,-22,.14f),
            new(new(.5f,.84f,.13f),new(115,55),new(-.49f,.75f,.51f),new(122,-44),new(15,-16,6),-7,9,.13f),
            new(new(.56f,.86f,.09f),new(103,78),new(-.17f,1.08f,.84f),new(86,0),new(7,20,-6),22,35,.05f),
            new(new(.54f,.76f,.16f),new(103,75),new(.10f,1.41f,.56f),new(44,51),new(-4,31,-10),27,28,.01f),
            new(new(.50f,.71f,.19f),new(101,69),new(-.04f,1.49f,.45f),new(31,52),new(2,25,-6),21,20,.02f)
        };
        static readonly DanceKey[] Sweep={
            Rising[^1],
            new(new(.54f,.76f,.05f),new(97,91),new(-.23f,1.32f,.38f),new(42,-11),new(8,32,-11),29,26,.06f),
            new(new(.6f,.74f,.38f),new(93,65),new(-.49f,1.17f,.13f),new(62,-51),new(24,19,-5),9,9,.19f),
            new(new(.22f,.76f,.78f),new(90,0),new(-.53f,1.12f,.07f),new(73,-81),new(29,-22,4),-26,-29,.24f),
            new(new(-.13f,.74f,.54f),new(89,-82),new(-.52f,.98f,.09f),new(91,-94),new(23,-39,8),-39,-36,.18f),
            new(new(.05f,1.05f,.42f),new(66,-61),new(-.45f,.78f,.15f),new(106,-81),new(13,-24,5),-27,-24,.08f)
        };
        static readonly DanceKey[] Slide={
            Sweep[^1],
            new(new(.29f,1.18f,.35f),new(47,14),new(-.50f,1.38f,.21f),new(31,-67),new(5,-30,12),-22,-13,.15f),
            new(new(.52f,1.08f,.21f),new(63,59),new(-.53f,1.36f,.49f),new(43,-48),new(9,-11,8),-6,16,.06f),
            new(new(.53f,1.06f,.14f),new(72,76),new(-.16f,1.10f,.81f),new(86,0),new(16,20,-8),22,38,.12f),
            new(new(.45f,1.05f,.12f),new(73,72),new(.08f,.78f,.61f),new(126,55),new(22,34,-10),31,35,.17f),
            new(new(.41f,1.06f,.24f),new(64,49),new(-.04f,.74f,.51f),new(119,60),new(16,26,-8),23,24,.12f)
        };
        static readonly DanceKey[] Finish={
            Slide[^1],
            new(new(.11f,1.41f,.47f),new(21,-39),new(-.08f,1.28f,.62f),new(32,42),new(11,15,-3),11,11,.09f),
            new(new(-.18f,1.53f,.51f),new(28,-51),new(.09f,1.36f,.63f),new(37,53),new(4,3,1),0,-9,.025f),
            new(new(.08f,1.14f,.76f),new(88,0),new(-.13f,1.05f,.79f),new(88,-2),new(19,-7,3),-8,-31,.12f),
            new(new(.52f,.84f,.50f),new(125,48),new(-.52f,.8f,.47f),new(122,-48),new(32,-12,6),-13,-39,.21f),
            new(new(.49f,.82f,.32f),new(117,61),new(-.51f,.8f,.31f),new(115,-61),new(15,-9,5),-11,-31,.10f)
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
            var keys=move switch {0=>Opening,TrialPlayer.CrossDraw=>Rising,TrialPlayer.LowReap=>Sweep,TrialPlayer.EmberReturn=>Slide,_=>Finish};
            var before=keys==Opening?null:keys==Rising?Opening:keys==Sweep?Rising:keys==Slide?Sweep:Slide;
            var after=keys==Opening?Rising:keys==Rising?Sweep:keys==Sweep?Slide:keys==Slide?Finish:null;
            float link=keys==Finish?.58f:TrialPlayer.GroundWindow(false,move,false);
            float frame=p<.30f?p*10:3+2*(p-.30f)/(link-.30f);
            int k=Mathf.Min((int)frame,keys.Length-2);
            float u=Mathf.Clamp01(frame-k);
            var a=k==0 && before!=null?before[^2]:keys[Mathf.Max(k-1,0)];
            var b=keys[k];var c=keys[k+1];
            var d=k==keys.Length-2 && after!=null?after[1]:keys[Mathf.Min(k+2,keys.Length-1)];
            float settle=Ease(keys==Finish?.69f:link,1,p);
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
            if(!offhandWeapon && leftStep)
            {
                hand=new Vector3(-offhand.x,offhand.y,offhand.z);
                offhand=new Vector3(-.41f,.82f,.19f);
                var direction=rootTurn*ember.Value*Vector3.up;
                direction.x=-direction.x;
                ice=Quaternion.Inverse(rootTurn)*Quaternion.FromToRotation(Vector3.up,direction);
            }
            if(p>=.16f && p<=.54f)cuttingBlade=leftStep && offhandWeapon?offhandWeapon:weapon;
        }
    }
}
