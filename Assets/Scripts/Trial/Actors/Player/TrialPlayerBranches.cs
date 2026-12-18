using System.Collections.Generic;
using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialPlayer
    {
        // Stable move IDs also drive the replicated rig; no animation events or local input shortcuts.
        public const int BlinkHorizontalSlash=9;
        public const int AirBladeFirst=26,AirBladeSecond=27,AirBladeThird=28,AirSandDive=29,SakuraFollowup=30;
        public const int ParryTriple=31,ThunderDragon=32,ParryDodge=33,BehindThrust=34,SpiralSword=35,DodgeDragon=36;
        public const int FlowingSweep=37,RisingBridge=38,MoonChase=39;
        public const int RollThrust=40,RollFlash=41,CrossDraw=42,LowReap=43,DoubleFang=44,WheelFinish=45,RetreatDraw=46,ThreadPierce=47;
        public const int AirStep=48,AirCross=49,AirWheel=50,AirFan=51,WallRebound=52;
        public const int GatheredPierce=53,StormWheel=54,GuardNeedle=55,GuardBloom=56,AirPierce=57;
        public const int HiltStrike=58,HeelTurn=59,LowVault=60,VaultSweep=61,OrbitCut=62,FallingDraw=63,ElbowBreak=64,ScissorKick=65,SheathTurn=66,CloudRake=67;
        public const int LoftingDraw=68,AerialCascade=69;
        public const int ParryMirror=70,ParryAscend=71,SwordRecallCut=72,SwordRecallRise=73;
        public const int SwordGuardReturn=74,MirrorPrismStrike=75;
        public const int EmberReturn=76, TwinFinish=77, ChaseRoll=78, MountainBreak=79, GuardCleave=80;
        public const int FrostDive=81,EmberDive=82,TwinDive=83;
        internal const int SwordStep=84,FrostfireFinish=85;
        internal const float FlameBeat=.48f,FlameHalf=.092f;
        internal bool FlameStrike=>Combo==FrostfireFinish && Progress>=FlameBeat-FlameHalf;
        internal static bool IsPlunge(int move)=>move is 20 or FrostDive or EmberDive or TwinDive;

        public bool WeakHeavy {get;private set;}
        internal static bool GroundLight(int move)=>move is 0 or CrossDraw or LowReap or EmberReturn or TwinFinish or GuardCleave or DoubleFang or 16;
        internal static bool GroundHeavy(int move)=>move is 0 or 18 or 19 or 15 or ChaseRoll or FlowingSweep or MountainBreak or FrostfireFinish;
        static int GroundLink(bool heavy,int move,bool nextHeavy)
        {
            if(heavy)
            {
                if(!nextHeavy)return 16;
                return move switch {0 or 15 or ChaseRoll=>18,18 or FlowingSweep=>19,_=>0};
            }
            return move switch
            {
                0 or 16 or DoubleFang or GuardCleave=>nextHeavy?15:CrossDraw,
                CrossDraw=>nextHeavy?ChaseRoll:LowReap,
                LowReap=>nextHeavy?FlowingSweep:EmberReturn,
                EmberReturn=>nextHeavy?MountainBreak:TwinFinish,
                TwinFinish when nextHeavy=>FrostfireFinish,
                _=>0
            };
        }
        internal static float GroundWindow(bool heavy,int move,bool nextHeavy)
        {
            if(heavy)return move is 19 or MountainBreak or FrostfireFinish?.77f:nextHeavy?.60f:.67f;
            return move switch {0=>.50f,CrossDraw=>.49f,LowReap=>.51f,EmberReturn=>.47f,TwinFinish=>.70f,GuardCleave=>.58f,DoubleFang=>.69f,_=>.54f};
        }
        static float GroundDuration(bool heavy,int move)=>heavy?
            move switch {0=>.72f,18=>.76f,19=>.92f,15=>.55f,ChaseRoll=>.82f,MountainBreak=>.76f,FrostfireFinish=>.87f,FlowingSweep=>.78f,_=>.96f}:
            move switch {0=>.425f,CrossDraw=>.45f,LowReap=>.45f,EmberReturn=>.43f,TwinFinish=>.57f,GuardCleave=>.57f,DoubleFang=>.71f,_=>.44f};

        // Normalized instant at which the cutting edge passes the line of aim.
        internal static float ContactBeat(bool heavy,int move)=>heavy?
            move switch {ChaseRoll=>.47f,MountainBreak=>.36f,FrostfireFinish=>.24f,19=>.40f,18=>.36f,_=>.33f}:
            move switch {0=>.24f,CrossDraw=>.25f,LowReap=>.27f,EmberReturn=>.24f,TwinFinish=>.284f,
                AirPierce=>.30f,
                DoubleFang=>.24f,16 or GuardCleave=>.30f,_=>.22f};

        (float damage,float posture) GroundHit(bool heavy)
        {
            if(!heavy)return Combo switch
            {
                0=>(.90f,8),CrossDraw=>(1,9),LowReap=>(1.05f,10),EmberReturn=>(1.15f,12),
                GuardCleave=>(2.45f,92),TwinFinish=>(1.55f,16),_=>(1.05f,10)
            };
            (float damage,float posture) hit=Combo switch
            {
                0=>(1.90f,48),18=>(2.25f,60),19=>(2.80f,80),15=>(1.75f,42),
                ChaseRoll=>(2,48),FlowingSweep=>(2.10f,52),
                FrostfireFinish=>FlameStrike?(1.95f,68):(1.05f,28),_=>(3,96)
            };
            return WeakHeavy?(hit.damage*.55f,hit.posture*.15f):hit;
        }
        public static bool IsMartialMove(int move)=>move>=HiltStrike && move<=LoftingDraw || move==ParryMirror || move==ParryAscend || move==SwordRecallCut || move==SwordRecallRise;
        public static bool IsBodyStrike(int move)=>move==HiltStrike || move==HeelTurn || move==ElbowBreak || move==ScissorKick;
        public static bool IsMartialAir(int move)=>move==SwordRecallRise || move==ParryAscend || move==LoftingDraw || move==LowVault || move==VaultSweep || move==ScissorKick || move==CloudRake;
        public static bool IsLowAirMove(int move)=>move==AerialCascade || IsMartialAir(move) || move==AirPierce || move>=AirStep && move<=WallRebound;
        public static bool IsExtendedMove(int move)=>move>=RollThrust && move<=ThreadPierce || move>=GatheredPierce && move<=GuardBloom;
        const float ChainGrace=.32f;
        const float LandingSakuraGrace=.75f;
        bool LandingSakuraReady=>swordLanded && IsSwordLandingSource(Combo) && (Action==FighterAction.Light || Action==FighterAction.Heavy)
            || Action==FighterAction.Free && Time.time<chainUntil && IsSwordLandingSource(chainCount) && (IsDive(chainCount) || swordLanded);
        // Two future presses are enough for L,L,H. Consume only the oldest press;
        // contact holds never age the queue, and a committed move renews the next lease.
        struct AttackPress {public bool heavy;public long order;}
        long combatInputOrder,bufferedDodgeOrder;
        readonly Queue<AttackPress> attackInputs=new Queue<AttackPress>(2);
        float attackInputAge;
        bool repeatLight,repeatHeavy,blockHeldLight,blockHeldHeavy,preferHeldHeavy;
        void ReadHeldAttacks(TrialInput input)
        {
            repeatLight=input.AttackHeld;repeatHeavy=input.HeavyHeld;
            if(!repeatLight || input.Attack)blockHeldLight=false;
            if(!repeatHeavy || input.Heavy)blockHeldHeavy=false;
            if(input.Heavy)preferHeldHeavy=true;
            else if(input.Attack)preferHeldHeavy=false;
        }
        bool HeldAttack(bool heavy)
        {
            bool light=repeatLight && !blockHeldLight, strong=repeatHeavy && !blockHeldHeavy;
            return heavy?strong && (!light || preferHeldHeavy):light && (!strong || !preferHeldHeavy);
        }
        void CollectAttackInputs(float dt,TrialInput input)
        {
            ReadHeldAttacks(input);
            bool airborne=airborneCombo || !groundedAfterGravity;
            if(airborne)
            {
                blockHeldHeavy=repeatHeavy;
                // Discard pre-jump heavy presses without losing queued air cuts.
                for(int i=attackInputs.Count;i>0;i--)
                {
                    var press=attackInputs.Dequeue();
                    if(!press.heavy)attackInputs.Enqueue(press);
                }
            }
            // A press accepted for this roll must survive until its follow-up window,
            // including the first frame that crosses the threshold at low frame rates.
            if(!CombatFrozen && Action!=FighterAction.Dodge && attackInputs.Count>0)
            {
                attackInputAge+=dt;
                bool attacking=Action==FighterAction.Light || Action==FighterAction.Heavy;
                bool heavy=Action==FighterAction.Heavy,nextHeavy=attackInputs.Peek().heavy;
                float link=1;
                if(BasicAttacksOnly)
                {
                    if(attacking && Combo!=AirStep)link=GroundWindow(heavy,Combo,nextHeavy);
                }
                else
                {
                    int followup=heavy?(nextHeavy?HeavyHeavyBranch(Combo):HeavyLightBranch(Combo)):(nextHeavy?LightHeavyBranch(Combo):WeaponLightLink(Combo));
                    if(followup>=0)link=heavy?HeavyLinkProgress(Combo):LightLinkProgress(Combo);
                }
                float lease=attacking?Mathf.Max(InputBuffer,ActionDuration*link+.15f):InputBuffer;
                if(attackInputAge>lease)ClearAttackInputs();
            }
            if(input.Attack)QueueAttack(false);
            if(input.Heavy && !airborne)QueueAttack(true);
        }
        void QueueAttack(bool heavy)
        {
            long order=++combatInputOrder;
            // A pending dodge supersedes older queued cuts. Make room for a
            // genuinely new press after that dodge, even if the old queue is full.
            while(attackInputs.Count>=2 && Time.time-bufferedDodge<InputBuffer && attackInputs.Peek().order<bufferedDodgeOrder)attackInputs.Dequeue();
            if(attackInputs.Count>=2)
            {
                // Keep the immediate buffered cut, but let a deliberate change of
                // attack type replace the last future press instead of losing it.
                var first=attackInputs.Dequeue();var last=attackInputs.Dequeue();
                attackInputs.Enqueue(first);
                attackInputs.Enqueue(last.heavy==heavy?last:new AttackPress{heavy=heavy,order=order});
                return;
            }
            if(attackInputs.Count==0)attackInputAge=0;
            attackInputs.Enqueue(new AttackPress{heavy=heavy,order=order});
        }
        void PreserveDodgeFollowupInputs(bool lightChord)
        {
            AttackPress? first=null,second=null;
            foreach(var press in attackInputs)if(press.order>bufferedDodgeOrder)
            {if(!first.HasValue)first=press;else second=press;}
            ClearAttackInputs();
            if(first.HasValue){attackInputs.Enqueue(first.Value);if(first.Value.heavy)blockHeldHeavy=false;else blockHeldLight=false;}
            else if(lightChord)attackInputs.Enqueue(new AttackPress{order=++combatInputOrder});
            if(second.HasValue){attackInputs.Enqueue(second.Value);if(second.Value.heavy)blockHeldHeavy=false;else blockHeldLight=false;}
        }
        bool AttackQueued(bool heavy)=>attackInputs.Count>0?attackInputs.Peek().heavy==heavy:HeldAttack(heavy);
        void ConsumeAttackInput()
        {if(attackInputs.Count>0)attackInputs.Dequeue();attackInputAge=0;}
        void ClearAttackInputs(bool suppressHeld=true)
        {
            attackInputs.Clear();attackInputAge=0;bufferedLight=bufferedHeavy=-10;
            if(suppressHeld)
            {
                blockHeldLight=repeatLight;blockHeldHeavy=repeatHeavy;
                weavePending=false;weaveUntil=0;guardBuffered=false;
            }
        }
        // Routes have one purpose and a recovery boundary. -1 means finish the
        // current move; a queued press can start a fresh route after recovery.
        int WeaponLightLink(int move)=>move==LowReap?EmberReturn:NextLight(move);
        static int NextLight(int move)=>move switch
        {
            0 or 12 or BlinkHorizontalSlash or MirrorPrismStrike=>CrossDraw,
            CrossDraw=>LowReap,LowReap=>DoubleFang,16=>ThreadPierce,
            HiltStrike=>ElbowBreak,ElbowBreak=>SheathTurn,
            GuardNeedle or RollThrust or ThreadPierce=>OrbitCut,
            OrbitCut or FlowingSweep=>RetreatDraw,
            RetreatDraw=>ThreadPierce,
            RollFlash or RisingBridge=>HiltStrike,
            SwordRecallCut or SwordGuardReturn or BehindThrust=>LowReap,
            ParryTriple=>ParryMirror,ParryMirror=>SheathTurn,
            SpiralSword or ThunderDragon or DodgeDragon=>MoonChase,
            MoonChase or SakuraFollowup=>CrossDraw,
            AirStep or LowVault or SwordRecallRise=>VaultSweep,
            LoftingDraw or ParryAscend or WallRebound=>AirPierce,
            CloudRake=>AirCross,VaultSweep=>AirWheel,AirWheel or AirPierce or AirCross=>FallingDraw,
            AerialCascade or AirFan=>AirSandDive,
            _=>-1
        };
        static int LightHeavyBranch(int move)=>move switch
        {
            0=>15,HiltStrike or GuardNeedle=>LoftingDraw,
            BlinkHorizontalSlash=>DodgeDragon,24=>SpiralSword,
            CrossDraw=>18,AirPierce or VaultSweep=>FallingDraw,
            LowReap or OrbitCut or RollFlash=>StormWheel,
            DoubleFang or ThreadPierce or RisingBridge=>19,
            RetreatDraw=>GatheredPierce,RollThrust=>ElbowBreak,16=>LoftingDraw,
            FlowingSweep or ElbowBreak=>18,
            SwordRecallCut or SwordGuardReturn=>RisingBridge,
            ParryTriple or MoonChase=>SpiralSword,
            ParryMirror or BehindThrust or SpiralSword=>ParryAscend,
            ThunderDragon or DodgeDragon=>GuardBloom,
            AirStep or LowVault or AirWheel or AirCross or CloudRake=>20,
            ParryAscend or LoftingDraw or WallRebound or SwordRecallRise=>AerialCascade,
            AerialCascade or AirFan=>AirSandDive,
            _=>-1
        };
        static int HeavyLightBranch(int move)=>move switch
        {
            0=>RetreatDraw,15=>16,18=>CrossDraw,GatheredPierce=>HiltStrike,
            StormWheel=>SheathTurn,GuardBloom=>ThreadPierce,_=>NextLight(move)
        };
        static int HeavyHeavyBranch(int move)=>move switch
        {
            0=>GatheredPierce,GatheredPierce or 15 or 18=>19,StormWheel=>SpiralSword,
            _=>LightHeavyBranch(move)
        };
        public static bool IsComboEnd(bool heavy,int move)=>
            BasicAttacksOnly?(heavy?move is 19 or MountainBreak or FrostfireFinish:move==TwinFinish):
            (heavy?HeavyLightBranch(move):NextLight(move))<0 && (heavy?HeavyHeavyBranch(move):LightHeavyBranch(move))<0;
        static float HeavyLinkProgress(int move)=>move==0?.53f:move==GatheredPierce?.61f:move==18?.59f:move==19?.74f:move==ParryMirror?.76f:move==AerialCascade?.80f:move==FallingDraw?.72f:move==AirFan?.78f:move==DoubleFang?.74f:move==ParryTriple?.70f:move==6?.70f:move==DodgeDragon?.84f:move==ThunderDragon?.62f:move==SpiralSword?.55f:.66f;
        public static bool IsAirBlade(int move)=>move>=AirBladeFirst && move<=AirBladeThird;
        public static bool IsDive(int move)=>IsPlunge(move) || move==AirSandDive;
        public static bool HasSwordContact(int move)=>move!=MirrorPrismStrike && move!=SwordGuardReturn && move!=AerialCascade && !IsBodyStrike(move) && move!=LowVault && move!=AirStep && move!=AirFan && move!=WallRebound && move!=DoubleFang && move!=3 && move!=6 && !IsAirBlade(move) && !IsDive(move) && move!=ParryTriple && move!=ThunderDragon && move!=SpiralSword && move!=DodgeDragon;
        public bool IsFinishingCut=>Combo is TwinFinish or GuardCleave or MountainBreak || FlameStrike || Combo==WheelFinish || Combo==RollFlash || Combo==6 || Combo==14 || Combo==17 || Combo==19 || IsDive(Combo) || Combo==24;
    }
}
