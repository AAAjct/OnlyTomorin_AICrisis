using UnityEngine;
using static TomorinTrial.TrialPlayer;

namespace TomorinTrial
{
    public sealed partial class TrialRig
    {
        // The wrist, luminous edge and impact tangent sample the same oriented arc.
        readonly struct Stroke
        {
            public readonly float beat,half,angle,radius,span;
            public readonly Vector3 origin;
            public readonly Quaternion plane;
            public readonly bool left;
            public bool Pierce=>angle==0;
            public Stroke(bool left,float beat,float half,float bank,float angle,float height,float radius,float pitch=0,float offset=0,float yaw=0,float span=0)
            {
                this.left=left;this.beat=beat;this.half=half;this.angle=angle;this.radius=radius;this.span=span;
                origin=new Vector3(offset,height,.06f);
                plane=Quaternion.Euler(pitch,yaw,bank);
            }
            public float Sweep(float p)=>Ease(beat-half,beat+half,p);
            public float Yaw(float t)=>span>0?Mathf.Atan2((2*t-1)*span,radius)*Mathf.Rad2Deg:(2*t-1)*angle;
            public Vector3 Direction(float t)=>plane*Quaternion.Euler(0,Yaw(t),0)*Vector3.forward;
            public Vector3 Tip(float t)=>span>0?plane*new Vector3((2*t-1)*span,0,radius):Direction(t)*radius;
            public Vector3 Tangent=>plane*(Pierce?Vector3.forward:Vector3.right);
            public bool Active(float from,float to)=>radius>0 && from<beat+half && to>=beat-half;

            // Sweep the blade's ground projection between ticks. Subdivide fast turns so a
            // low frame rate cannot leave gaps between the boxes at the outer edge.
            public void SweepGround(TrialStrike strike,Transform actor,float from,float to,float scale)
            {
                if(!Active(from,to))return;
                float start=Sweep(from),end=Sweep(to);
                int steps=Mathf.Max(1,Mathf.CeilToInt((end-start)*angle*2/12));
                Vector3 pivot=actor.TransformPoint(new Vector3(origin.x,TrialFighter.GroundMeleeHeight*.5f,origin.z));
                Vector3 a=Tip(start);
                for(int i=1;i<=steps;i++)
                {
                    Vector3 b=Tip(Mathf.Lerp(start,end,i/(float)steps));
                    Vector3 axis=(a+b).normalized;
                    // Only the portion below head level can reach a grounded opponent.
                    float length=(span>0?(a+b).magnitude*.5f:radius)*scale;
                    if(axis.y>0)length=Mathf.Min(length,(1.75f-origin.y)/axis.y);
                    axis.y=0;
                    float reach=length*axis.magnitude;
                    if(reach>.22f)
                    {
                        Vector3 forward=actor.TransformDirection(axis.normalized);
                        float width=.18f+scale*new Vector2(b.x-a.x,b.z-a.z).magnitude;
                        strike.Box(pivot+forward*((reach+.22f)*.5f),
                            new Vector3(width,TrialFighter.GroundMeleeHeight,reach-.22f),Quaternion.LookRotation(forward));
                    }
                    a=b;
                }
            }
        }

        internal static bool HeavyActive(int move,float from,float to)
        {
            var (first,second)=Score(move,true);
            return first.Active(from,to) || second.Active(from,to);
        }

        internal void SweepLight(TrialStrike strike,float from)
        {
            var (first,second)=Score(player.Combo,false);
            first.SweepGround(strike,transform,from,player.Progress,player.ReachScale);
            second.SweepGround(strike,transform,from,player.Progress,player.ReachScale);
        }

        internal void SweepHeavy(TrialStrike strike,float from)
        {
            var (first,second)=Score(player.Combo,true);
            if(!player.FlameStrike)first.SweepGround(strike,transform,from,player.Progress,player.ReachScale);
            second.SweepGround(strike,transform,from,player.Progress,player.ReachScale);
        }

        static (Stroke first,Stroke second) Score(int move,bool heavy)
        {
            float b=ContactBeat(heavy,move);
            // Bank is measured from screen right. Each half-angle is swept on either side of contact.
            return move switch
            {
                0 when !heavy=>(new(false,b,.145f,178,85,1.12f,1.78f,-2),default),
                CrossDraw=>(new(true,b,.15f,26,91,1.28f,1.77f,-18),default),
                LowReap=>(new(false,b,.14f,-42,56,1.39f,1.86f,-5,-.29f),default),
                EmberReturn=>(new(true,b,.15f,213,81,1.36f,1.75f,-3),default),
                TwinFinish=>(new(false,.365f,.247f,172,180,.98f,2.22f,yaw:-90),new(true,.365f,.247f,186,180,.73f,2.12f,yaw:90)),
                16=>(new(false,b,.17f,21,108,1.03f,1.84f,-6),default),
                GuardCleave=>(new(false,b,.15f,-25,99,1.09f,1.98f),new(true,b+.052f,.15f,156,96,1.04f,1.91f)),
                DoubleFang=>(new(false,b,.11f,0,0,1.01f,2.3f,3,.17f),new(true,b+.35f,.115f,0,0,.78f,2.48f,-7,-.16f)),
                0=>(new(false,b,.15f,206,92,1.08f,1.84f,-4),default),
                18=>(new(true,b,.16f,26,92,1.13f,1.92f,-5),default),
                19=>(new(false,b,.126f,-68,34,1.31f,1.97f,0,.32f),new(true,b+.025f,.125f,-112,34,1.31f,1.97f,0,-.32f)),
                15=>(new(true,b,.16f,7,86,.98f,1.75f,-5),new(false,b+.064f,.14f,198,86,.8f,1.72f,-1)),
                ChaseRoll=>(new(false,b,.118f,159,96,1.02f,1.88f,-5),default),
                FlowingSweep=>(new(true,b,.25f,5,178,.83f,1.98f,-4),default),
                MountainBreak=>(new(false,b,.147f,209,42,1.36f,2.72f,span:2.4f),new(true,b,.147f,-29,42,1.36f,2.72f,span:2.4f)),
                FrostfireFinish=>(new(false,b,.145f,173,105,.69f,2.24f,-3),new(true,FlameBeat,FlameHalf,-77,62,1.23f,2.65f,offset:-.12f)),
                AirCross=>(new(false,b,.145f,221,103,.83f,2.14f,-3),new(true,b+.06f,.145f,-32,97,1.04f,2.06f,-3)),
                AirWheel=>(new(true,b,.214f,162,179,.85f,2.4f,yaw:90),default),
                AirPierce=>(new(false,b,.205f,0,0,0,2.95f),new(true,b,.205f,0,0,0,2.95f)),
                FrostDive=>(new(false,.208f,.164f,219,81,1.16f,1.92f,3),default),
                EmberDive=>(new(true,.23f,.212f,-14,178,.80f,1.84f,4),default),
                TwinDive=>(new(false,.22f,.105f,0,0,2.14f,2.17f,90,.55f),new(true,.22f,.105f,0,0,2.14f,2.17f,90,-.55f)),
                20=>(new(false,.23f,.17f,-78,42,1.21f,1.56f,4,.18f),new(true,.23f,.17f,-102,42,1.21f,1.56f,4,-.18f)),
                _=>default
            };
        }

        // A horizontal bow wraps from the left flank around the sword tips to the right flank.
        static Vector3 ThrustPoint(float t)
        {
            float angle=(t-.5f)*3.72f;
            // Stretch only the trailing ends, leaving the crest aligned with the sword tips.
            float tail=Mathf.InverseLerp(.94f,1.86f,Mathf.Abs(angle));
            return new Vector3(1.46f*Mathf.Sin(angle),.89f,1.85f*Mathf.Cos(angle)-1.48f*tail*tail);
        }

        void Dance(int move,bool heavy,float p,ref Vector3 hand,ref Vector3 offhand,
            ref Quaternion? ice,ref Quaternion? ember,ref float lean,ref float twist,ref float bank,ref Quaternion rootTurn)
        {
            if(move==AirPierce)
            {
                var arc=Score(move,false).first;
                float drive=Ease(arc.beat-arc.half,arc.beat+.015f,p);
                float recover=Ease(.40f,1,p);
                float push=drive*(1-recover);
                lean=24*push-6*(1-drive)+8*recover;twist=bank=0;
                model.localPosition+=Vector3.forward*(.14f*push);
                Leg(rightLeg,rightFoot,24+45*push-14*recover,transform.right);
                Leg(leftLeg,leftFoot,-38+74*push+19*recover,transform.right);
                hand=Vector3.Lerp(new Vector3(.36f,.92f,-.15f+.79f*drive),
                    new Vector3(.51f,.69f,.09f),recover);
                offhand=new Vector3(-hand.x,hand.y,hand.z);
                ice=Quaternion.Euler(90+42*recover,62*recover,0);
                ember=Quaternion.Euler(90+42*recover,-62*recover,0);
                if(p>=arc.beat-arc.half && p<=.46f)cuttingBlade=weapon;
                return;
            }
            if(move==TwinDive)
            {
                float settle=player.SwordLandingBlend;
                float squash=Mathf.Sin(settle*Mathf.PI);
                model.localPosition-=Vector3.up*(.059f*squash);
                lean=24*squash;twist=bank=0;
                Leg(leftLeg,leftFoot,-24*settle,transform.right);
                Leg(rightLeg,rightFoot,24*settle,transform.right);
                hand=new Vector3(.55f,1.05f-.32f*settle,.13f+.17f*settle);
                offhand=new Vector3(-hand.x,hand.y,hand.z);
                float spread=Ease(.33f,1,settle);
                ice=Quaternion.Euler(180-71*spread,87,0);
                ember=Quaternion.Euler(180-71*spread,-87,0);
                return;
            }
            var (first,second)=Score(move,heavy);
            bool pair=second.radius>0,air=move is AirCross or AirWheel;
            bool plunge=IsPlunge(move);
            float land=plunge?player.SwordLandingBlend:0;
            bool wheel=move is FlowingSweep or AirWheel or EmberDive;
            bool overhead=move==19;
            bool low=move==ChaseRoll;
            bool secondBeat=move==DoubleFang && p>.405f;
            var lead=secondBeat?second:first;
            float beat=lead.beat;
            float load=Ease(secondBeat?.405f:0,beat-lead.half*.56f,p);
            float release=Ease(pair?second.beat+second.half:beat+lead.half,air?.86f:.94f,p);
            float weight=load*(1-release);
            float turn=Ease(beat-lead.half-.055f,beat+lead.half-.025f,p);
            float plant=Ease(secondBeat?.405f:0,beat+.026f,p)*(1-release);
            float side=lead.left?-1:1;
            float sign=lead.Pierce?-side:Mathf.Sign(lead.Tangent.x);
            float swing=(turn*2-1)*weight;
            float yaw=sign*swing*(overhead?7:heavy?36:27);
            float stride=side*(heavy?38:30)*plant;
            float dip=low?.21f:overhead?.26f:heavy?.16f:.095f;
            lean=5+(low?22:overhead?32:lead.Pierce?25:heavy?18:11)*plant;
            twist=sign*swing*(overhead?5:heavy?31:23);
            bank=-sign*swing*(low?15:air?24:9);
            if(move==0 && !heavy)
            {
                yaw=-21*swing;
                stride=26*plant;
                lean=5+5*plant;
                dip=.035f;
                bank=0;
            }
            if(move==CrossDraw)
            {
                float arc=first.Sweep(p);
                yaw=(-33+66*arc)*weight;
                twist=18*swing;
                stride=-34*plant;
                lean=5+(26-41*arc)*weight;
                bank=-16*swing;
                dip=.19f*(1-arc);
            }
            if(move==LowReap)
            {
                float chop=first.Sweep(p);
                yaw=16*swing;
                twist=14*swing;
                stride=38*plant;
                lean=5+(39*chop-12)*weight;
                bank=16*swing;
                dip=.15f*chop;
            }
            if(move==18)
            {
                float rise=Ease(beat-.06f,beat+.12f,p);
                lean+=weight*(13-32*rise);
                dip*=1.5f*(1-rise);
            }
            if(move==EmberReturn)
            {
                float drop=first.Sweep(p);
                yaw=-38*swing;
                stride=-34*plant;
                lean=5+(32*drop-8)*weight;
                dip=.13f*drop;
                bank=14*swing;
            }
            if(overhead)lean-=17*weight*(1-turn);
            if(wheel)
            {
                float spin=lead.Sweep(p);
                yaw=sign*(spin*360-180)*Ease(0,beat*.65f,p);
                yaw+=sign*180*Ease(beat+lead.half,.85f,p);
                if(move==AirWheel)yaw=-360*spin;
                twist=sign*(1-2*spin)*24*weight;
                bank=(move==AirWheel?34:12)*Mathf.Sin(Mathf.PI*spin);
                stride=39*Mathf.Cos(spin*Mathf.PI)*weight;
            }
            if(move==DoubleFang)
            {
                // Transfer weight between the two thrusts without snapping back to ready.
                float pass=Ease(.32f,.51f,p);
                stride=36*(1-2*pass)*Ease(0,.22f,p)*(1-release);
                yaw=twist=-stride*.78f;
                lean=6+24*(first.Sweep(p)*(1-pass)+second.Sweep(p))*(1-release);
                bank=stride*.24f;
                plant=Mathf.Abs(stride)/36;
            }
            if(move==FrostfireFinish)
            {
                // Sink into the ice sweep, then transfer the step to the overhead ember cut.
                float sweep=first.Sweep(p),lift=Ease(first.beat,second.beat-second.half,p),drop=second.Sweep(p);
                yaw=(39-84*sweep+54*drop)*weight;
                twist=(21-46*sweep+36*drop)*weight;
                bank=(-12+22*sweep-14*drop)*weight;
                stride=(34-72*Ease(.30f,second.beat,p))*plant;
                lean=5+(20-31*lift+43*drop)*weight;
                dip=.19f*(1-lift)+.23f*drop;
            }
            if(move==MountainBreak)
            {
                // Open high, cross in front of the chest and settle into the forward step.
                float cross=first.Sweep(p);
                yaw=twist=bank=0;
                lean=5+weight*(32*cross-9);
                stride=34*plant;
                dip=.09f*cross;
            }
            if(move==TwinFinish)
            {
                float spin=first.Sweep(p);
                yaw=-360*spin;
                bank=7*Mathf.Sin(2*Mathf.PI*spin);
                twist=13*(1-2*spin)*weight;
                lean=6+13*Mathf.Sin(Mathf.PI*spin);
                stride=26*Mathf.Cos(Mathf.PI*spin)*weight;
                dip=.055f;
            }
            if(plunge)
            {
                float recoil=Mathf.Sin(land*Mathf.PI);
                lean=23*plant+recoil*11;
                dip=.058f*recoil;
                stride=(move==EmberDive?-1:1)*Mathf.Lerp(48,23,land);
                if(move==EmberDive)yaw=Mathf.Lerp(yaw,360,land);
            }
            float tuck=air?34+14*Mathf.Sin(p*Mathf.PI):0;
            Leg(leftLeg,leftFoot,-stride-tuck);
            Leg(rightLeg,rightFoot,stride+tuck*.57f);
            model.localPosition+=new Vector3(move is TwinFinish or MountainBreak?0:sign*swing*.085f,air?0:-dip*plant,.10f*plant);
            rootTurn=Quaternion.Euler(0,yaw,air?bank*.5f:0);

            hand=new Vector3(.42f,.73f+.19f*weight,.30f-.48f*weight);
            offhand=new Vector3(-hand.x,hand.y,hand.z);
            ice=Quaternion.Euler(111-36*weight,18+97*weight,0);
            ember=Quaternion.Euler(118-33*weight,-21-98*weight,0);
            if(move==CrossDraw)
            {
                hand=Vector3.Lerp(hand,new Vector3(.37f,.76f,.17f),weight);
                ice=Quaternion.Euler(111-12*weight,18+38*weight,0);
            }
            if(move==LowReap)
            {
                float gather=Ease(beat,beat+first.half+.06f,p);
                offhand=Vector3.Lerp(offhand,new Vector3(-.42f+.25f*gather,.94f+.32f*gather,.45f*gather),weight);
                ember=Quaternion.Euler(118-64*weight,-21+(-57+98*gather)*weight,0);
            }
            if(first.left && offhandWeapon)Trace(first,p,rootTurn,ref offhand,ref ember);
            else Trace(first,p,rootTurn,ref hand,ref ice);
            if(pair && offhandWeapon)
            {
                if(second.left)Trace(second,p,rootTurn,ref offhand,ref ember);
                else Trace(second,p,rootTurn,ref hand,ref ice);
            }
            else if(secondBeat)Trace(second,p,rootTurn,ref hand,ref ice);
            if(plunge && land>0)
            {
                hand=Vector3.Lerp(hand,new Vector3(.52f,.62f,.31f),land);
                offhand=Vector3.Lerp(offhand,new Vector3(-.52f,.68f,.31f),land);
                ice=Quaternion.Slerp(ice.Value,Quaternion.Euler(108,84,0),land);
                ember=Quaternion.Slerp(ember.Value,Quaternion.Euler(110,-84,0),land);
            }
            if(move==FrostfireFinish && player.FlameStrike)lead=second;
            if(p>=lead.beat-lead.half && p<=lead.beat+lead.half+.04f)
                cuttingBlade=lead.left && offhandWeapon?offhandWeapon:weapon;
        }

        void Trace(Stroke cut,float p,Quaternion rootTurn,ref Vector3 wrist,ref Quaternion? rotation)
        {
            float side=cut.left && offhandWeapon?-1:1;
            float start=cut.beat-cut.half;
            float u=cut.Sweep(p);
            float weight=Ease(Mathf.Max(0,start-.17f),start+.045f,p)*(1-Ease(cut.beat+cut.half,.94f,p));
            if(player.Combo is DoubleFang or FrostfireFinish && !cut.left)weight*=1-Ease(.30f,.50f,p);
            if(player.Combo==AirWheel)weight=1-Ease(.46f,.91f,p);
            var inverse=Quaternion.Inverse(rootTurn);
            Vector3 axis=cut.Direction(u);
            Vector3 grip=cut.origin+axis*(cut.Pierce?Mathf.Lerp(.04f,.84f,Ease(start,cut.beat+.01f,p)):.55f);
            grip.x+=side*(cut.Pierce?.045f:.14f);
            if(player.Combo==MountainBreak)
            {
                grip.y-=.06f;
                grip.z+=cut.left?.035f:.14f;
            }
            grip.z=Mathf.Max(.14f,grip.z);
            if(player.Combo is AirWheel or FlowingSweep or EmberDive or TwinFinish)
                grip=cut.origin+axis*.62f;
            wrist=Vector3.Lerp(wrist,inverse*grip,weight);
            var blade=cut.plane*Quaternion.Euler(90,cut.Yaw(u),0);
            // Keep the wrists upright through recovery and the handoff into the twin spin.
            if(player.Action==FighterAction.Light && player.Combo is 0 or EmberReturn or TwinFinish)blade*=Quaternion.Euler(0,180,0);
            rotation=Quaternion.Slerp(rotation.Value,inverse*blade,weight);
        }
    }
}
