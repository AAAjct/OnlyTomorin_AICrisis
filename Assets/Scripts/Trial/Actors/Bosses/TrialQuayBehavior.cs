using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEngine;
using UnityEngine.Scripting;
using Cut=TomorinTrial.TrialEnemy.DuelMove;

namespace TomorinTrial
{
    public enum QuayMoment { Idle,Opening,Follow,Reply,Feint,Bind,Turn,Withdraw,Evade,Landing }
    public enum QuayRead
    {
        Any,First,Heal,Retreat,Circle,Guard,Light,Charge,EarlyRoll,Parries,
        Escape,Rear,Blocked,Dive,LowHealth,HeavyChain,Fake,FirstPair,Finisher,BlockedCut,ChaseStep,SecondOpening,Parried,Missed,BackAway
    }

    [Preserve,TaskCategory("大肥鱼"),TaskName("判断当前出招时机")]
    public sealed class QuayMomentCheck : Conditional
    {
        public QuayMoment moment;
        public override TaskStatus OnUpdate()
        {
            var request=Owner.GetComponent<TrialEnemy>().Decision;
            if(request==QuayMoment.Idle)return TaskStatus.Running;
            return request==moment?TaskStatus.Success:TaskStatus.Failure;
        }
    }

    [Preserve,TaskCategory("大肥鱼"),TaskName("根据玩家动作选择招式")]
    public sealed class QuayMoveTask : Action
    {
        public QuayRead when;
        public float minRange,maxRange=40;
        public bool requirePrevious;
        public Cut previous;
        public Cut attack;
        public bool avoidRepeat;

        public override TaskStatus OnUpdate() =>
            Owner.GetComponent<TrialEnemy>().TryCut(this)?TaskStatus.Success:TaskStatus.Failure;
    }

    [Preserve,TaskCategory("大肥鱼"),TaskName("选择鱼身招式")]
    public sealed class QuayFishTask : Action
    {
        public QuayRead when;
        public DeepFishSkill attack;
        public override TaskStatus OnUpdate() =>
            Owner.GetComponent<TrialEnemy>().Boss.TryFishMove(when,attack)?TaskStatus.Success:TaskStatus.Failure;
    }

    public sealed partial class TrialEnemy
    {
        BehaviorTree quayTree;
        internal QuayMoment Decision {get;private set;}
        internal float DecisionRange {get;private set;}
        DuelMove selectedCut;

        void LoadPhaseTree()
        {
            if(!quayTree)
            {
                quayTree=gameObject.AddComponent<BehaviorTree>();
                quayTree.StartWhenEnabled=false;
                quayTree.RestartWhenComplete=true;
            }
            else if(BehaviorManager.instance && BehaviorManager.instance.IsBehaviorEnabled(quayTree))
                quayTree.DisableBehavior(false);
            var name=QuayPhase==1?"大肥鱼01鱼身":QuayPhase==2?"大肥鱼02重斧":"大肥鱼03长剑";
            quayTree.ExternalBehavior=Resources.Load<ExternalBehaviorTree>("Quay/行为树/"+name);
        }

        internal DuelMove Decide(QuayMoment moment,float distance)
        {
            if(!BehaviorManager.instance || !BehaviorManager.instance.IsBehaviorEnabled(quayTree))
                quayTree.EnableBehavior();
            DecisionRange=distance;
            Decision=moment;
            selectedCut=DuelMove.Sweep;
            BehaviorManager.instance.Tick(quayTree);
            Decision=QuayMoment.Idle;
            return selectedCut;
        }

        internal bool Matches(QuayRead when)
        {
            var read=Boss.SwordRead;
            return when switch
            {
                QuayRead.Any=>true,
                QuayRead.Heal=>game.CombatTarget.CommandHeal || read.Action==FighterAction.Heal,
                QuayRead.Retreat=>read.Kiting || DecisionRange>=7,
                QuayRead.Circle=>read.Circling,
                QuayRead.Guard=>read.HoldingGuard,
                QuayRead.Light=>read.RepeatingLight,
                QuayRead.Charge=>read.Charging,
                QuayRead.EarlyRoll=>read.EarlyDodge,
                QuayRead.Parries=>read.RepeatingParry,
                QuayRead.First=>QuayPhase==2?round==1:openings==1,
                QuayRead.LowHealth=>LowSword && Time.time>=splitReady,
                QuayRead.HeavyChain=>round>=2 && (read.HoldingGuard || Health<7100),
                QuayRead.Fake=>QuayPhase==2?round%(read.RepeatingParry || read.EarlyDodge?2:3)==0:
                    Decision==QuayMoment.Follow?beat==1 && openings>1 && (read.RepeatingParry || read.EarlyDodge):
                    openings>=nextFeint && (read.EarlyDodge || read.RepeatingParry ||
                        (frequent & (Habit.Roll|Habit.Guard))!=0 || Health<3500 || Random.value<.46f),
                QuayRead.SecondOpening=>openings==2,
                QuayRead.Parried=>deflected,
                QuayRead.Missed=>missed,
                // Judge retreat in the original jump lane. A sidestep can also increase range.
                QuayRead.BackAway=>Mathf.Abs(Vector3.Dot(transform.right,
                    game.CombatTarget.transform.position-transform.position))<=1.45f,
                QuayRead.FirstPair=>beat==1 && openings==1,
                QuayRead.Finisher=>LastBeat && beat>=2,
                QuayRead.BlockedCut=>blockedCut,
                QuayRead.ChaseStep=>lastStepBack?(frequent&Habit.Chase)!=0 && Random.value<.35f:
                    (frequent&Habit.Light)==0 || Random.value<.72f,
                _=>false
            };
        }

        internal bool TryCut(QuayMoveTask option)
        {
            var cut=option.attack;
            if(DecisionRange<option.minRange || DecisionRange>option.maxRange ||
                option.requirePrevious && move!=option.previous || !Matches(option.when))return false;
            if(option.avoidRepeat && (Decision==QuayMoment.Opening?
                QuayPhase==2?cut==lastAxe:RecentOpening(cut):cut==move))return false;
            if(BodyStrike(cut) && (!CanUseBody(DecisionRange) || cut==lastBody))return false;
            if((PlayerAtEdge || Cornered) && (cut==DuelMove.Cascade && Decision==QuayMoment.Opening || cut is DuelMove.Fake or DuelMove.Cross or DuelMove.Wheel or
                DuelMove.BackCut or DuelMove.FlankRise))return false;
            if(cut==DuelMove.Cascade && Decision==QuayMoment.Opening && (Time.time<cascadeReady || lastAxe==cut))return false;
            if(cut==DuelMove.Knife && (QuayPhase!=3 || DecisionRange<KnifeRange || Time.time<knifeReady))return false;
            selectedCut=cut;
            return true;
        }
    }
}
