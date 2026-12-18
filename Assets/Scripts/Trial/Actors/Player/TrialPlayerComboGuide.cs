using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialPlayer
    {
        public static string SwordMoveName(bool heavy,int move)=>move switch
        {
            0=>heavy?"沉锋":"掠影",1=>"折风",2=>"穿云",3=>"空跃",
            4=>"反向斜劈",5=>"樱花突刺",6=>"后撤三月刃",9=>"闪身横斩",
            11=>"架势直刺",12=>"奔跑横斩",14=>"破势处决",15=>"截锋",16=>"回身抽斩",17=>"蓄力下劈",
            18=>"逆潮",19=>"断岳",20=>"插剑落地",FrostDive=>"落霜",EmberDive=>"焰轮",TwinDive=>"冰焰坠",22=>"收刀斩",24=>"返潮斩",
            AirBladeFirst=>"空中剑气一",AirBladeSecond=>"空中剑气二",AirBladeThird=>"空中剑气三",
            AirSandDive=>"俯冲落地",SakuraFollowup=>"追击樱花突刺",
            ParryTriple=>"格挡三连刺",ThunderDragon=>"雷吼炮·雷龙",BehindThrust=>"背闪突刺",SpiralSword=>"投刀回旋",DodgeDragon=>"后跃雷吼炮·雷龙",
            FlowingSweep=>"风轮",RisingBridge=>"进步上挑",MoonChase=>"月刃追刺",
            RollThrust=>"回步刺",RollFlash=>"进步斩",CrossDraw=>"逆焰",LowReap=>"回澜",
            DoubleFang=>"双剑突刺",GuardCleave=>"交叉反斩",EmberReturn=>"流火",TwinFinish=>"双剑旋斩",ChaseRoll=>"翻身追月",MountainBreak=>"冰焰X斩",FrostfireFinish=>"霜扫焰落",WheelFinish=>"满月回锋",RetreatDraw=>"后撤抽刀",ThreadPierce=>"穿针突刺",
            AirStep=>"小跃",AirCross=>"空中交错",AirWheel=>"空中回旋",AirFan=>"三连飞刃",WallRebound=>"蹬墙借步",
            GatheredPierce=>"蓄势穿针",StormWheel=>"风轮",GuardNeedle=>"反架针刺",GuardBloom=>"散华扇刃",AirPierce=>"双剑前刺",
            HiltStrike=>"剑柄击",HeelTurn=>"扫腿收势",LowVault=>"低跃",VaultSweep=>"腾身横扫",
            OrbitCut=>"绕身回刀",FallingDraw=>"落地抽刀",ElbowBreak=>"贴身肘击",ScissorKick=>"空中剪脚",
            SheathTurn=>"纳刀收势",CloudRake=>"云回挑斩",LoftingDraw=>"挑空抽刀",AerialCascade=>"空中三飞刃",
            SwordRecallCut=>"追剑收斩",SwordRecallRise=>"追剑升龙",SwordGuardReturn=>"接刀返斩",ParryMirror=>"影返交错",ParryAscend=>"踏空回斩",
            _=>"剑招"
        };

        public string ComboGuideTitle
        {
            get
            {
                if(SwordGuardReturning)return "投刀完美格挡 · 接刀返斩";
                if(ParryDodgeFollowup)return "完美格挡 · 远闪追击";
                if(ParryEmpowered)return "完美格挡 · 选择反击";
                if(weavePending)return "收剑 · 选择反击";
                if(Action==FighterAction.Charge)return Combo==ThunderDragon?"强化 · 雷吼炮·雷龙蓄力":"蓄力 · 松开重击出招";
                if(CanLinkDodgeAttack)return "闪避 · 选择追击";
                if(LandingSakuraReady)return "落地 · 樱花追击";
                bool attacking=Action==FighterAction.Light || Action==FighterAction.Heavy;
                if(!attacking && Time.time>=chainUntil)return "剑术 · 选择起手";
                bool heavy=attacking?Action==FighterAction.Heavy:chainHeavy;
                string route=IsAerialMove(Combo)?"空中":heavy?"重击":"轻击";
                return route+" · "+SwordMoveName(heavy,Combo);
            }
        }

        public string ComboGuideHint(string light,string heavy,string jump,string guard="格挡")
        {
            if(BasicAttacksOnly)
            {
                if(Jumping)return NextAirCut>=0?light+" → "+SwordMoveName(false,NextAirCut):"";
                if(counterLightReady)return light+" → "+SwordMoveName(false,GuardCleave);
                if(CanLinkDodgeAttack)return light+" → "+SwordMoveName(false,DoubleFang);
                bool active=Action is FighterAction.Light or FighterAction.Heavy;
                if(airborneCombo || Action is FighterAction.Stagger or FighterAction.Heal)return "动作结束后重新起手";
                if(!active && Time.time>=chainUntil)return "长按 "+light+" 五连回气 / "+heavy+" 三连破势";
                bool strong=active?Action==FighterAction.Heavy:chainHeavy;
                int current=active?Combo:chainCount;
                return light+" → "+SwordMoveName(false,GroundLink(strong,current,false))+" / "+
                    heavy+" → "+SwordMoveName(true,GroundLink(strong,current,true));
            }
            if(SwordGuardReturning)return "瞬移接刀 → 快速返斩至投刀起点";
            if(AutoSwordThrowGuard)return "投刀自动格挡 · 完美格挡后瞬移接刀返斩\n"+light+" 追剑收斩 / "+heavy+" 追剑升龙";
            if(ParryDodgeFollowup)return light+" 背闪突刺 / "+heavy+" 三连刺";
            if(ParryEmpowered)return light+" 影返交错 / "+heavy+" 踏空回斩 / 长按蓄雷";
            if(Time.time<blinkReadyUntil)return light+" 闪身横斩 / "+heavy+" 返潮斩";
            if(Action==FighterAction.Charge && Combo==ThunderDragon && ActionTime<.32f)return "松开踏空回斩 / 按住蓄雷";
            if(Action==FighterAction.Charge)return $"蓄力 {ChargeAmount*100:0}% · 松开释放 · 格挡 / 闪避取消";
            if(CanLinkDodgeAttack)return light+" "+SwordMoveName(false,DodgeBranch(false))+" / "+heavy+" "+SwordMoveName(true,DodgeBranch(true));
            if(LandingSakuraReady)return light+" → 追击樱花突刺 / "+heavy+" 重新起手\n触地轻击直接续接 · 松开停止";
            if(Action==FighterAction.Stagger || Action==FighterAction.Heal)return "动作结束后重新起手";
            if(SwordRecallReady && !weavePending)return light+" → 追剑收斩 / "+heavy+" → 追剑升龙\n瞬移至飞剑实际位置 · 收剑后继续连招";
            if(weavePending)return light+" "+SwordMoveName(false,GuardFollowupMove)+" / "+heavy+" "+SwordMoveName(true,GuardHeavyMove);
            if(Guarding)return light+" 反架针刺 / "+heavy+" 风轮 / "+jump+" 低跃";
            bool attacking=Action==FighterAction.Light || Action==FighterAction.Heavy;
            if(!attacking && Time.time>=chainUntil)return "长按 "+light+" 地面四连 / "+heavy+" 重击三连\n"+jump+" 起跳 · 连段中 "+guard+" 收剑";
            bool fromHeavy=attacking?Action==FighterAction.Heavy:chainHeavy;
            int l=fromHeavy?HeavyLightBranch(Combo):WeaponLightLink(Combo),h=fromHeavy?HeavyHeavyBranch(Combo):LightHeavyBranch(Combo);
            string guardHint="\n"+guard+" 收剑待反击";
            if(l<0 && h<0)return "终结 · 松开停止 / 长按重新起手"+guardHint;
            string phase=!attacking?"可续接":Progress>(fromHeavy?HeavyLinkProgress(Combo):LightLinkProgress(Combo))?"可接招":"可预输入";
            return phase+" · "+(l>=0?light+" → "+SwordMoveName(false,l):"轻击收招")+" / "+(h>=0?heavy+" → "+SwordMoveName(true,h):"重击收招")+guardHint;
        }
    }
}
