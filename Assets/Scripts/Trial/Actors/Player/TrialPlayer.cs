using System.Collections.Generic;
using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialPlayer : TrialFighter
    {
        public const float BaseHealth=200;
        public const float BaseStamina=630;
        public const float PerfectDodgeStamina=40;
        public const float ParryStamina=30;
        public const float HitStamina=10;
        public const float KillStamina=45;
        const float TerraceDeflectWindow=.20f;
        internal bool TerraceRules=>game && (game.Level==TrialLevel.Anon || TerraceOpponent);
        TrialEnemy TerraceOpponent
        {
            get
            {
                if(!game || (!game.IsRunStage && game.Level!=TrialLevel.Anon))return null;
                for(int i=0;i<game.Enemies.Count;i++)
                {
                    var enemy=game.Enemies[i];
                    if(enemy && enemy.Alive && enemy.Champion && enemy.Champion.TerraceDuel)return enemy;
                }
                return null;
            }
        }
        bool TerraceIncomingBlade
        {
            get
            {
                var boss=TerraceOpponent;
                return boss && boss.Alive && boss.Champion && boss.Champion.Attacking && !boss.Champion.Recovering &&
                    (boss.transform.position-transform.position).sqrMagnitude<49;
            }
        }
        protected override bool CanRecoverStamina => Action!=FighterAction.Heavy && (TerraceRules?base.CanRecoverStamina:!Guarding &&
            (base.CanRecoverStamina && !guardWasHeld || Action==FighterAction.Light));
        protected override float StaminaRecoveryRate => (1+.12f*AffixStacks(TrialAffix.Recovery))*(TerraceRules?MaxStamina*(Guarding?.13f:.26f):Action==FighterAction.Light || Action==FighterAction.Heavy?18:PlanarVelocity.sqrMagnitude<.25f?165:120);
        protected override float StaminaRecoveryDelay => TerraceRules?.55f:.18f;
        public int Flasks { get; private set; } = 3;
        public TrialEnemy Target { get; private set; }
        public TrialPlayer DuelTarget { get; private set; }
        public TrialFighter LockTarget => game.IsArena?(TrialFighter)DuelTarget:Target;
        public bool Locked => LockTarget && LockTarget.Alive;
        public int Kills { get; private set; }
        public int Deaths { get; private set; }
        float protectedUntil;
        public bool SpawnProtected => Time.time<protectedUntil;
        public void GrantSpawnProtection(){protectedUntil=Time.time+2;}
        public void ResetScore(){Kills=Deaths=0;}
        public float GuardAge { get; private set; }
        public int SuccessfulDodges { get; private set; }
        public int SuccessfulParries { get; private set; }
        public Vector3 PlanarVelocity { get; private set; }
        public Vector2 LocalMotion { get; private set; }
        public bool Sprinting { get; private set; }
        float commandLightAt=-10,commandHeavyAt=-10,commandDodgeAt=-10,commandHealAt=-10;
        public bool CommandLight=>Time.time-commandLightAt<.18f;
        public bool CommandHeavy=>Time.time-commandHeavyAt<.18f;
        public bool CommandDodge=>Time.time-commandDodgeAt<.18f;
        public bool CommandHeal=>Time.time-commandHealAt<.18f;
        public float TurnLean { get; private set; }
        readonly HashSet<TrialFighter> struck = new HashSet<TrialFighter>();
        float bufferedLight = -10, bufferedDodge = -10, bufferedHeavy = -10, bufferedHeal=-10, bufferedJump=-10;
        const float InputBuffer = .36f;
        int chainCount;
        float chainUntil;
        float chargeTime;
        bool chargeReady,attackAccent,attackConnected;
        public float ChargeAmount => Action==FighterAction.Charge?Mathf.Clamp01(ActionTime/(Combo==ThunderDragon?DragonChargeLimit:.85f)):0;
        bool healingApplied;
        float hurtUntil;
        float terraceGuardTap;
        bool terraceGuardQueued;
        bool lastStandSpent;
        Vector3 dodgeDirection;
        Vector3 combatImpulse;
        Vector3 rushVelocity;
        internal float RushLift=>game.Level==TrialLevel.BigFish?Mathf.Clamp01((transform.position.y-game.WaterY-.15f)/1.2f):0;

        internal bool Down {get;private set;}
        internal const float GetUpTime=.24f;
        internal float DownAge,GetUp,RollSide,Clash;
        internal float DeflectRecoil=>game.QuayDuel?.58f:0;
        bool fallProne,guardTap,heldOnLanding;
        float guardBuffer;

        bool RecoverOnWater(float dt,TrialInput input)
        {
            if(!Down)return false;
            DownAge+=dt;
            bool moving=input.MovementHeld;
            if(!moving)heldOnLanding=false;
            if(GetUp==0 && (DownAge>=2 || DownAge>=.42f && moving))
            {
                RollSide=moving && !heldOnLanding?Vector3.Dot(MoveDirection(input),transform.right):0;
                GetUp=.001f;hurtUntil=Time.time+GetUpTime;
            }
            if(GetUp>0)
            {
                GetUp+=dt;
                if(GetUp>=GetUpTime){Down=false;GetUp=0;Begin(FighterAction.Free,0);}
            }
            return true;
        }

        internal Vector3 TailOverlap(Vector3 from,Vector3 to,float radius,out Vector3 opposite)
        {
            opposite=Vector3.zero;
            var feet=transform.position;
            var axis=to-from;
            var flat=Vector3.ProjectOnPlane(axis,Vector3.up);
            float t=flat.sqrMagnitude>.0001f?Mathf.Clamp01(Vector3.Dot(feet-from,flat)/flat.sqrMagnitude):
                Mathf.InverseLerp(from.y,to.y,feet.y+motor.height*.5f);
            float y=from.y+axis.y*t;
            float closest=Mathf.Clamp(y,feet.y+motor.radius,feet.y+motor.height-motor.radius);
            if(y!=closest && axis.sqrMagnitude>.0001f)
                t=Mathf.Clamp01(Vector3.Dot(feet+Vector3.up*(closest-feet.y)-from,axis)/axis.sqrMagnitude);
            var point=from+axis*t;
            float dy=point.y-Mathf.Clamp(point.y,feet.y+motor.radius,feet.y+motor.height-motor.radius);
            float gap=radius+motor.radius;
            var side=Vector3.ProjectOnPlane(feet-point,Vector3.up);
            if(side.sqrMagnitude+dy*dy>=gap*gap)return Vector3.zero;
            var normal=side.sqrMagnitude>.0001f?side.normalized:Vector3.Cross(Vector3.up,flat).normalized;
            if(normal==Vector3.zero)normal=-transform.forward;
            float clearance=Mathf.Sqrt(gap*gap-dy*dy)+.06f;
            opposite=-normal*(clearance+side.magnitude);
            return normal*(clearance-side.magnitude);
        }

        bool passingFish;
        float fishBraceUntil;
        internal void EndFishOverlap(CharacterController fish)
        {
            passingFish=false;
            fishBraceUntil=0;
            Physics.IgnoreCollision(motor,fish,false);
        }

        internal void ResolveFishOverlap(CharacterController fish,float lift,float radius,Vector3 push,Vector3 opposite)
        {
            if(!Alive || !motor.enabled)return;
            var feet=transform.position;
            var body=fish.transform.position;
            var away=Vector3.ProjectOnPlane(feet-body,Vector3.up);
            float gap=radius+motor.radius;
            // The tail and hem can overlap. Resume collision only after clearing both.
            bool defending=Action==FighterAction.Dodge || RollThrustEvading || Guarding || Time.time<fishBraceUntil;
            passingFish=defending || passingFish && (push.sqrMagnitude>0 || away.sqrMagnitude<gap*gap);
            if(fish.enabled && Physics.GetIgnoreCollision(motor,fish)!=passingFish)
                Physics.IgnoreCollision(motor,fish,passingFish);
            if(passingFish)return;
            if(body.y+lift>feet.y-2 && body.y+lift<feet.y+motor.height)
            {
                // Don't squeeze the player back and forth between the tail and the hem.
                if((away+push).sqrMagnitude<gap*gap && (away+opposite).sqrMagnitude>(away+push).sqrMagnitude)
                    push=opposite;
                var end=away+push;
                if(end.sqrMagnitude<gap*gap)
                    push=(end.sqrMagnitude>.001f?end.normalized:fish.transform.forward)*(gap+.08f)-away;
            }
            if(push.sqrMagnitude>0)motor.Move(push);
        }

        internal void LaunchFromRush(Vector3 direction,bool tail=false,bool slam=false,bool undertow=false)
        {
            if(Down)return;
            fallProne=game.QuayDuel && !tail && !slam;
            PlanarVelocity=Vector3.zero;LocalMotion=Vector2.zero;MoveBlend=0;Sprinting=false;TurnLean=0;
            combatImpulse=Vector3.zero;airborneCombo=false;
            direction=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
            // The headbutt knocks the player down sooner so a quick rise finishes before the sweep.
            rushVelocity=direction*(slam?8:tail?5:fallProne?11:7)+Vector3.up*(undertow?2.2f:slam?6.6f:tail?3.8f:fallProne?5.8f:8.5f);
            Begin(FighterAction.Stagger,tail?.36f:.86f);
        }

        void TickRushFlight(float dt)
        {
            var start=transform.position;
            var step=rushVelocity*dt-Vector3.up*(12*dt*dt);
            rushVelocity.y-=24*dt;
            float height=start.y-game.WaterY-motor.skinWidth;
            if(step.y<0 && height+step.y<0)
            {
                float fraction=Mathf.Clamp01(height/-step.y);
                step.x*=fraction;step.z*=fraction;
            }
            var next=start+step;
            float inset=motor.radius+motor.skinWidth+.12f;
            if(game.QuayDuel)
            {
                // An airborne controller can clear the low rocks and land on the bank.
                var probe=start;probe.y=game.WaterY+inset;
                var flat=new Vector3(step.x,0,step.z);
                if(flat.sqrMagnitude>0 && Physics.SphereCast(probe,motor.radius,flat.normalized,out var bank,
                    flat.magnitude+.12f,TrialWorld.WorldCollisionMask,QueryTriggerInteraction.Ignore))
                    next=start+Vector3.up*step.y+flat.normalized*Mathf.Max(0,bank.distance-.12f);
                next.x=Mathf.Clamp(next.x,-25+inset,25-inset);
                next.z=Mathf.Clamp(next.z,-174+inset,-144-inset);
            }
            else
            {
                var center=TrialWorld.BasinCenter;center.y=next.y;
                next=center+Vector3.ClampMagnitude(next-center,TrialWorld.BasinRadius-inset);
            }
            var contact=motor.Move(next-start);
            if((contact&CollisionFlags.Sides)!=0 || (next-start-step).sqrMagnitude>.000001f)
                rushVelocity.x=rushVelocity.z=0;
            if((contact&CollisionFlags.Above)!=0)rushVelocity.y=Mathf.Min(0,rushVelocity.y);
            if((contact&CollisionFlags.Below)==0 || rushVelocity.y>0)return;
            rushVelocity=Vector3.zero;verticalSpeed=-2;
            if(fallProne && Alive)
            {
                fallProne=false;Down=true;DownAge=GetUp=0;
                heldOnLanding=game.Input.MovementHeld;
                ClearAttackInputs();bufferedDodge=bufferedHeal=bufferedJump=-10;
                hurtUntil=Time.time+.65f;Begin(FighterAction.Stagger,1);
            }
            if(game.Effects.OverWater(transform.position) && game.Effects.NearSurface(transform.position,.25f))
                EmitCombat(TrialCombatCue.RushLanding,transform.position);
        }
        bool receivingHazard;
        Vector3 hazardSourceDirection;
        public void ApplyCombatImpulse(Vector3 velocity){combatImpulse=Vector3.ClampMagnitude(velocity,10);}
        internal float TerracePush(Vector3 step)
        {
            if(!Alive || !motor.enabled || step.sqrMagnitude<.000001f)return 0;
            Vector3 start=transform.position;
            motor.Move(TrialWorld.ClipTerraceStep(start,step,.38f));
            return Mathf.Clamp(Vector3.Dot(transform.position-start,step.normalized),0,step.magnitude);
        }
        public void ThrowFromGrapple(TrialEnemy source)
        {
            if(!Alive)return;ClearAttackInputs();chainUntil=0;Begin(FighterAction.Stagger,.72f);
            ApplyCombatImpulse(Vector3.ProjectOnPlane(transform.position-source.transform.position,Vector3.up).normalized*10+Vector3.up*2);
            if(this==game.Player)game.CameraRig.CombatFrame(source,.5f,.7f);
        }
        public bool ReceiveHazardHit(TrialFighter source,float damage,float posture,bool unblockable,Vector3 sourceDirection)
        {
            receivingHazard=true;hazardSourceDirection=sourceDirection;
            try{return ReceiveHit(source,damage,posture,unblockable);}finally{receivingHazard=false;}
        }
        public Vector3 DodgeDirection=>dodgeDirection;
        internal bool TideCounter=>game.Level==TrialLevel.BigFish && Combo==24;
        float blinkReadyUntil,nextGhostAt,nextReversalAt;
        bool perfectDodgeAwarded;
        bool dodgeEnergyAwarded;
        TrialEnemy reversalTarget;
        internal MeshFilter[] GhostAccessories {get;private set;}
        public SkinnedMeshRenderer[] GhostSkins {get;private set;}
        TrialRig animationRig;
        internal Vector3 GuardContact(Vector3 start,Vector3 end)=>animationRig.GuardContact(start,end);
        bool groundedAfterGravity,awaitingWaterLanding;
        internal bool CanAutoSheathe => !airborneCombo && !AirVolleyDescending && !AutoSwordThrowGuard &&
            (!motor.enabled || groundedAfterGravity) && Time.time >= chainUntil && Time.time >= weaveUntil &&
            !weavePending && !AttackQueued(false) && !AttackQueued(true);

        public void Initialize(TrialGame owner, GameObject model, TrialOutfit outfit)
        {
            bool onPier=owner.Level==TrialLevel.BigFish && transform.position==TrialWorld.PierStart;
            // Start the capsule clear of the uneven planks before settling it on the deck.
            if(onPier)transform.position+=Vector3.up*.1f;
            Configure(owner,BaseHealth,BaseStamina,.24f,1.64f);
            if(onPier)
                groundedAfterGravity=(motor.Move(Vector3.down*motor.stepOffset)&CollisionFlags.Below)!=0;
            name = "Tomorin · 剑行者";
            Visual = Instantiate(model,transform).transform;
            Visual.name = "Tomorin";
            foreach (var a in Visual.GetComponentsInChildren<Animator>()) a.enabled = false;
            foreach (var c in Visual.GetComponentsInChildren<Collider>()) Destroy(c);
            var skins = Visual.GetComponentsInChildren<SkinnedMeshRenderer>();
            TrialAppearance.FitModel(Visual,skins.Length>0?skins:Visual.GetComponentsInChildren<Renderer>());
            TrialAppearance.ApplyAccessories(Visual,outfit);
            GhostAccessories = Visual.GetComponentsInChildren<MeshFilter>();
            GhostSkins = Visual.GetComponentsInChildren<SkinnedMeshRenderer>();
            renderers = Visual.GetComponentsInChildren<Renderer>();
            var animation = animationRig = gameObject.AddComponent<TrialRig>();
            animation.Initialize(this,Visual);
            var sword = outfit & TrialOutfit.Swords;
            Weapon = TrialWorld.Sword(animation.RightHand != null ? animation.RightHand : Visual,owner.World.Steel,owner.World.Gold,owner.World.Glow,false,sword);
            foreach(var skin in GhostSkins)skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            animation.SetWeapon(Weapon);
            if (sword == TrialOutfit.BingYan)
            {
                var ember=Instantiate(Resources.Load<GameObject>("Trial/Models/EmberRelic"),transform,false).transform;
                DisableShadows(Weapon);
                DisableShadows(ember);
                animation.SetOffhand(ember);
            }
            var flask=Instantiate(Resources.Load<GameObject>("Trial/Models/LotusDew"),transform,false).transform;
            var bottle=flask.GetComponentInChildren<MeshRenderer>();
            bottle.sharedMaterials=new[]{owner.World.Water,owner.World.Gold,owner.World.Crimson};
            var jade=new MaterialPropertyBlock();
            jade.SetColor("_BaseColor",new Color(.12f,.87f,.67f));
            bottle.SetPropertyBlock(jade,0);
            DisableShadows(flask);
            animation.SetFlask(flask);flask.gameObject.SetActive(false);
            animation.Pose(FighterAction.Free,0,0,0,false,0);
        }

        LineRenderer glint;
        void Start()
        {
            if(!Weapon || !game || !game.Effects || animationRig.HasDualBlades)return;
            glint=Weapon.gameObject.AddComponent<LineRenderer>();
            glint.enabled=false;
            glint.useWorldSpace=false;
            glint.sharedMaterial=game.Effects.BladeGlintMaterial;
            glint.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            glint.receiveShadows=false;
            glint.positionCount=2;
            glint.SetPosition(0,Vector3.up*.18f);
            glint.SetPosition(1,Vector3.up*1.17f);
            glint.startWidth=.12f;glint.endWidth=.085f;
        }

        void LateUpdate()
        {
            if(!glint)return;
            float strength=0;
            if(Action==FighterAction.Light || Action==FighterAction.Heavy)
            {
                float p=Progress;
                if(Combo==DoubleFang || Combo==ParryMirror || Combo==CloudRake)
                    strength=1-Mathf.Abs(p-(p<.42f?.24f:.59f))/.13f;
                else if(Combo==ParryTriple)
                    strength=1-Mathf.Abs(Mathf.Repeat(p-.07f,.22f)-.11f)/.11f;
                else if(SwordGuardReturning || HasSwordContact(Combo))
                    strength=1-Mathf.Abs(p-(Action==FighterAction.Heavy?.37f:.30f))/.175f;
            }
            if(Action==FighterAction.Heavy && WeakHeavy)strength=0;
            glint.enabled=strength>0;
            if(glint.enabled)glint.startColor=glint.endColor=new Color(.28f,.30f,.65f,Mathf.SmoothStep(0,1,strength));
        }

        public void Tick(float dt, TrialInput input)
        {
            if (game.FishEntering || !Alive || RecoverFromVoid() || ChoosingBoon) return;
            UpdateLock(input.Lock);
            if(RecoverOnWater(dt,input))return;
            TickGesture(input,dt);
            if(!CombatFrozen)Clash=Mathf.MoveTowards(Clash,0,dt*(Clash<0?8:5));
            TickRoguelike(dt);
            if(TickRunSlamStun(dt))return;
            guardPressedThisTick=input.Guard && !guardWasHeld || TerraceRules && input.GuardPressed;
            guardWasHeld=input.Guard;
            if(!TrialNetworkManager.SessionActive && !TerraceRules)
            {
                if(input.GuardPressed || guardPressedThisTick){guardBuffer=game.QuayDuel?.20f:.08f;guardTap=true;}
                else if(!CombatFrozen)guardBuffer=Mathf.Max(0,guardBuffer-dt);
            }
            if(TerraceRules && guardPressedThisTick){terraceGuardTap=.18f;terraceGuardQueued=true;}
            if(input.Attack)commandLightAt=Time.time;
            if(input.Heavy || input.HeavyHeld)commandHeavyAt=Time.time;
            if(input.Dodge)commandDodgeAt=Time.time;
            if(input.Heal)commandHealAt=Time.time;
            TickSwordProjectiles(dt);TickParryFlights(dt);
            if(!Alive || game.HasResult || ChoosingBoon)return;
            TickCoffinChant();
            if(game.HasResult || !Alive || ChoosingBoon)return;
            TickMirrorRelease();
            if(game.HasResult || !Alive || ChoosingBoon)return;
            TickMirrorCuts(dt);
            if(game.HasResult || !Alive || ChoosingBoon)return;
            if(!BasicAttacksOnly)CastSpells(input.Spells);
            if(game.HasResult || !Alive || ChoosingBoon)return;
            if(!CombatFrozen && TickSpellControl(dt))return;
            // Contact pauses the pose, not input collection. Preserve taps made
            // during hit-stop so heavier impact never makes a chain unresponsive.
            if (input.Attack) bufferedLight=Time.time;
            if (input.Dodge)BufferDodge(input);
            if (input.Heavy) bufferedHeavy=Time.time;
            if (input.Heal) bufferedHeal=Time.time;
            if (input.Jump) bufferedJump=Time.time;
            CollectAttackInputs(dt,input);
            if(guardPressedThisTick && (Action==FighterAction.Dodge || Action==FighterAction.Light && Combo==RollThrust && !attackGuardLatch))
                dodgeGuardQueued=true;
            if(!input.Guard)attackGuardLatch=false;
            if(guardPressedThisTick && (Action==FighterAction.Light || Action==FighterAction.Heavy) && !attackGuardLatch)
            {guardBuffered=true;guardStick=input.Move;}
            if(CombatFrozen)return;
            if(!guardPressedThisTick)terraceGuardTap=Mathf.Max(0,terraceGuardTap-dt);
            if(terraceGuardTap==0 && !input.Guard)terraceGuardQueued=false;
            bool guardRequested=input.Guard || guardBuffer>0 || TerraceRules && terraceGuardTap>0;
            bool attackGuard=guardBuffered && (Action==FighterAction.Light || Action==FighterAction.Heavy);
            Vector2 guardDirection=attackGuard?guardStick:input.Move;
            guardBuffered=false;
            TickDodgeLink(dt);
            float previousProgress=Progress;
            TickBase(dt);
            if(RecoverFromVoid())return;
            // The following horizontal Move can clear CharacterController.isGrounded.
            groundedAfterGravity=motor.isGrounded;
            if(airborneCombo && !groundedAfterGravity)awaitingWaterLanding=true;
            if(awaitingWaterLanding && groundedAfterGravity)
            {
                awaitingWaterLanding=false;
                if(!swordGroundContact && Combo!=FallingDraw && rushVelocity==Vector3.zero &&
                    game.Effects.OverWater(transform.position) && game.Effects.NearSurface(transform.position,.32f))
                    EmitSwordCue(TrialCombatCue.SwordLanding,transform.position,transform.forward,transform.position,1);
            }
            if(Down || rushVelocity!=Vector3.zero)return;
            if(game.Level==TrialLevel.BigFish && !game.GateOpen && groundedAfterGravity && game.AtFishEntry(transform.position))
            {
                game.Effects.SkillImpact(transform.position,new Color(.18f,.76f,.88f));
                game.SealArena();return;
            }
            TickSwordThrowGuard(dt);
            if(combatImpulse.sqrMagnitude>.01f)
            {
                var next=Vector3.MoveTowards(combatImpulse,Vector3.zero,dt*38);
                if(!Invulnerable)
                {
                    if(game.QuayDuel && Clash!=0)
                        Move((combatImpulse+next)*.5f,Mathf.Min(dt,combatImpulse.magnitude/38));
                    else Move(combatImpulse,dt);
                }
                combatImpulse=next;
            }
            bool canTurn=Action==FighterAction.Free && !guardRequested && !AutoSwordThrowGuard &&
                !Jumping && !Climbing && !AttackQueued(false) && !AttackQueued(true);
            if(!Locked || !canTurn || quickTurnMove.HasValue && (input.Move-quickTurnMove.Value).sqrMagnitude>.04f)quickTurnMove=null;
            if(!canTurn)turnRemaining=0;
            if(canTurn && input.QuickTurn && turnRemaining<=0)
            {
                turnRemaining=QuickTurnDuration;
                if(Locked)quickTurnMove=input.Move;
            }
            if(turnRemaining>0)
            {
                float before=turnRemaining;
                turnRemaining=Mathf.Max(0,before-dt);
                float step=Mathf.SmoothStep(0,180,before/QuickTurnDuration)-Mathf.SmoothStep(0,180,turnRemaining/QuickTurnDuration);
                transform.Rotate(0,step,0);
                if(!Locked && this==game.Player)game.CameraRig.QuickTurn(step);
            }
            else if(Action==FighterAction.Free && Locked && !quickTurnMove.HasValue)
            {
                bool moving=canTurn && input.Move.sqrMagnitude>.01f && (!game.QuayDuel || input.Move.y<-.1f);
                var facing=LockTarget.transform.position-transform.position;
                if(moving)TurnForLocomotion(MoveDirection(input),1980,dt);
                else TurnForLocomotion(facing,guardRequested?36000:1440,dt);
            }
            if(Climbing)return;
            if(Time.time-bufferedJump<InputBuffer && TryJump(input))return;
            if(Jumping)
            {
                if(Combo==AirPierce)attackInputs.Clear();
                float steerTime=Combo==AirPierce?Mathf.Clamp(ActionTime-ThrustDriveEnd,0,dt):dt;
                if(steerTime>0)
                {
                    var steer=MoveDirection(input);
                    jumpVelocity=Vector3.MoveTowards(jumpVelocity,steer*((input.Sprint?8:5)*RunMovementScale),
                        (steer.sqrMagnitude>.01f?18:6)*steerTime);
                    Move(jumpVelocity,steerTime);
                    if(!Locked)
                    {
                        Turn(steer,540,steerTime);
                        if(Combo!=AirPierce)swordHeading=transform.forward;
                    }
                }
                if(Combo==AirStep?ActionTime>.055f:Progress>=.55f)
                {
                    if(NextAirCut>=0 && AttackQueued(false) && StartAttack(false,NextAirCut))return;
                }
            }
            if(Action==FighterAction.Charge)
            {
                PlanarVelocity=Vector3.MoveTowards(PlanarVelocity,MoveDirection(input)*(2.2f*RunMovementScale),40*dt);Move(PlanarVelocity,dt);
                Turn(Locked?LockTarget.transform.position-transform.position:MoveDirection(input),540,dt);
                chargeTime=ActionTime;
                if(!chargeReady && chargeTime>=.65f){chargeReady=true;EmitCombat(TrialCombatCue.ChargeReady,transform.position+Vector3.up);}
                if(Time.time-bufferedDodge<InputBuffer && TryDodge(input)){chargeTime=0;return;}
                if(guardRequested)
                {
                    ClearAttackInputs();chargeTime=0;Begin(FighterAction.Free,0);
                    if(TerraceRules)UpdateGuardState(input,0);
                    else{Guarding=true;GuardAge=0;}
                    return;
                }
                if(!input.HeavyHeld || chargeTime>=(Combo==ThunderDragon?DragonChargeLimit:1.25f))
                {int branch=Combo==ThunderDragon?(chargeTime<.32f?ParryAscend:ThunderDragon):chargeTime>=.65f?17:0;if(branch==ThunderDragon)dragonPower=Mathf.Clamp01(chargeTime/DragonChargeLimit);chargeTime=0;if(!StartAttack(true,branch))Begin(FighterAction.Free,0);}
                return;
            }
            if (Action != FighterAction.Free)
            {
                Sprinting=false;
                if(Action==FighterAction.Heal)TickLocomotion(dt,input,true);
                else if(Action!=FighterAction.Light || Progress<=.54f)PlanarVelocity=Vector3.zero;
                if (Action == FighterAction.Dodge)
                {
                    if((perfectDodgeAwarded || ActionTime>=DodgeSafeEnd) && Time.time-bufferedDodge<InputBuffer && TryDodge(input))return;
                    float step=Mathf.Min(dt,Mathf.Max(0,ActionDuration-ActionTime+dt));
                    Move(DodgeVelocityAt((ActionTime-dt+step*.5f)/ActionDuration)*PerfectDodgeSpeed,step);
                }
                if (Action == FighterAction.Light || Action == FighterAction.Heavy)
                {
                    bool light=Action==FighterAction.Light;
                    bool advancing=light && IsAdvancingCut(Combo);
                    bool trackingFish=AssistingFish && !Jumping && Progress<.54f;
                    if(Combo==DoubleFang && Progress<.69f)Turn(swordHeading,1800,dt);
                    else if(!trackingFish && advancing && !attackGuard && !Locked && Progress<.28f)
                        Turn(MoveDirection(input),900,dt);
                    else if(!trackingFish && !attackGuard && !IsMartialMove(Combo) && !IsLowAirMove(Combo) && !IsExtendedMove(Combo) && Combo!=2 && Combo!=5 && Combo!=6 && Combo!=SakuraFollowup && Combo!=MoonChase && Combo!=ThunderDragon && Combo!=SpiralSword && !IsDive(Combo) && (Combo!=BlinkHorizontalSlash && Combo!=MirrorPrismStrike && Progress<(light?.30f:.28f) || Progress>.54f))
                        Turn(Locked?LockTarget.transform.position-transform.position:MoveDirection(input),light?1440:1080,dt);
                    if(light && Progress>(advancing && Combo==DoubleFang?.75f:.54f) && !IsAerialMove(Combo))
                    {
                        PlanarVelocity=Vector3.MoveTowards(PlanarVelocity,MoveDirection(input)*(3.8f*RunMovementScale),52*dt);
                        Move(PlanarVelocity,dt);
                    }
                    if(!Jumping)
                    {
                        if(!Locked && chaseTarget && Vector3.Dot(MoveDirection(input),(chaseTarget.transform.position-transform.position).normalized)<-.35f)chaseTarget=null;
                        TrackSwordTarget(dt);
                        TickDodgeCarry(dt);
                    }
                    if(TickSwordMotion(dt)){}
                    else if(Combo==10 && reversalTarget && Progress>.12f && Progress<.36f && (reversalTarget.transform.position-transform.position).sqrMagnitude>3.2f)Move(transform.forward*11,dt);
                    else TickAttackChase(dt,input);
                    TickSwordArts();
                    if((Combo==9 || Combo==10) && Progress<.6f && Time.unscaledTime>=nextGhostAt){game.Effects.Afterimage(this);nextGhostAt=Time.unscaledTime+(Application.isMobilePlatform?.12f:.045f);}
                    if(Combo==17 && Progress>=.43f && !attackAccent)
                    {attackAccent=true;EmitCombat(TrialCombatCue.HeavyLand,transform.position+transform.forward*.7f);}
                    if(AttackActiveSince(previousProgress))HitEnemies(previousProgress);
                    if(Action==FighterAction.Stagger)return;
                    if(CombatFrozen){guardBuffered=attackGuard;return;}
                    // Preserve contact, then accept defensive cancels and buffered branches.
                    bool canCancel=!IsDive(Combo) || swordLanded;
                    bool lungeCommitted=Combo!=RollThrust || Progress>=RollThrustDriveEnd;
                    if(lungeCommitted && ActionTime>(light?.055f:.075f) && Time.time-bufferedDodge<InputBuffer)
                    {
                        if(airborneCombo && !IsDive(Combo) && Combo!=WallRebound && Time.time>=nextDodgeAt && !ParryEmpowered && !ParryDodgeFollowup && Time.time>=blinkReadyUntil)
                        {
                            if(StartAttack(false,WallRebound)){bufferedDodge=-10;nextDodgeAt=Time.time+DodgeCooldown;return;}
                        }
                        else if(!airborneCombo && TryDodge(input))return;
                    }
                    if (canCancel && lungeCommitted && ActionTime>.045f && Combo!=SpiralSword && (guardRequested || attackGuard || Combo==RollThrust && dodgeGuardQueued) && !attackGuardLatch && Stamina>1)
                    { BeginWeaveGuard(guardDirection); return; }
                    if(light && Combo==RollThrust && lungeCommitted && Time.time<blinkReadyUntil && AttackQueued(false) && StartAttack(false,BlinkHorizontalSlash))return;
                    // Contact confirms the landing. A short compression beat replaces
                    // the old full-duration recovery and intervening idle frame.
                    if(IsSwordLandingSource(Combo) && swordLanded && AttackQueued(false))
                    {
                        if(swordLandingAge<(BasicAttacksOnly?.115f:.025f))return;
                        if(StartAttack(false,BasicAttacksOnly?0:SakuraFollowup))return;
                    }
                    if(!BasicAttacksOnly && attackInputs.Count>0 && RecallFlight!=null && ActionTime>.075f)
                    {
                        if(AttackQueued(false) && StartAttack(false,SwordRecallCut))return;
                        if(AttackQueued(true) && (BeginDragonCharge(input) || StartAttack(true,SwordRecallRise)))return;
                    }
                    if(BasicAttacksOnly && (light?GroundLight(Combo):GroundHeavy(Combo)))
                    {
                        bool nextHeavy=AttackQueued(true);
                        if((nextHeavy || AttackQueued(false)) && Progress>=GroundWindow(!light,Combo,nextHeavy)
                            && StartAttack(nextHeavy,GroundLink(!light,Combo,nextHeavy)))return;
                    }
                    else if(!BasicAttacksOnly)
                    {
                        // A connected basic cut can blend straight into the next strike.
                        bool basicContact=light && (Combo==0 || Combo==CrossDraw || Combo==LowReap) && attackConnected;
                        float lightLink=basicContact?(Combo==LowReap?.57f:Combo==CrossDraw?.52f:.50f):LightLinkProgress(Combo);
                        if (canCancel && light && Progress>lightLink)
                        {
                            if(AttackQueued(true) && (BeginDragonCharge(input) || StartAttack(true,LightHeavyBranch(Combo))))return;
                            if(AttackQueued(false) && StartAttack(false,WeaponLightLink(Combo)))return;
                        }
                        // The grounded light finisher has a small recovery commitment,
                        // then a fresh light opener can flow without an intervening idle pose.
                        if(light && Combo==EmberReturn
                            && Progress>=(attackConnected?.74f:.82f) && AttackQueued(false) && StartAttack(false,0))return;
                    }
                    if(canCancel && !airborneCombo && Progress>(light?.62f:.76f) && TryHeal(dt,input))return;
                }
                if(!BasicAttacksOnly && Action==FighterAction.Heavy && Progress>HeavyLinkProgress(Combo) && !AwaitingDragonLanding && (!IsDive(Combo) || swordLanded))
                {
                    if(AttackQueued(false) && StartAttack(false,HeavyLightBranch(Combo)))return;
                    if(AttackQueued(true) && (BeginDragonCharge(input) || StartAttack(true,HeavyHeavyBranch(Combo))))return;
                }
                if(Action==FighterAction.Dodge)
                {
                    if(ActionTime>=.10f && dodgeGuardQueued && Stamina>1){BeginWeaveGuard(Vector2.zero);return;}
                    if(Combo==7 && Progress>.32f && Progress<.64f)HitEnemies();
                    if(ActionTime>=DodgeLightLinkAge && AttackQueued(false) && StartAttack(false,BasicAttacksOnly?0:DodgeBranch(false)))return;
                    if(ActionTime>=.10f)
                    {
                        if(AttackQueued(true) && (BeginDragonCharge(input) || StartAttack(true,DodgeBranch(true))))return;
                    }
                }
                if (Action == FighterAction.Heal && !healingApplied && Progress>(.60f))
                {
                    healingApplied=true; Flasks--; Health=Mathf.Min(MaxHealth,Health+(TerraceRules?MaxHealth*.35f:85)+(Boon==TrialBoon.SpiritDew?12:0)+18*AffixStacks(TrialAffix.FlaskPower));
                    if(!TerraceRules)RestoreCombatStamina(MaxStamina);
                    game.Effects.Burst(transform.position+Vector3.up,new Color(.35f,1,.74f),30);
                    EmitCombat(TrialCombatCue.Heal,transform.position);
                }
                if (!Jumping && !(Action==FighterAction.Heavy && AwaitingDragonLanding) && (!(Action==FighterAction.Light || Action==FighterAction.Heavy) || !IsDive(Combo) || swordLanded) && (ActionTime >= ActionDuration || IsSwordLandingSource(Combo) && swordLanded && swordLandingAge>=.16f || (Action==FighterAction.Light && Combo!=RollThrust && Combo!=AirStep && !IsComboEnd(false,Combo) && !IsAerialMove(Combo) && !AttackQueued(false) && !AttackQueued(true) && Progress>.72f && input.Move.sqrMagnitude>.01f)))
                {
                    if(Action==FighterAction.Light || Action==FighterAction.Heavy)
                    {
                        chainCount=Combo;chainHeavy=Action==FighterAction.Heavy;
                        chainUntil=Combo is AirStep or AirCross or AirWheel or AirPierce || BasicAttacksOnly && IsDive(Combo)?0:IsSwordLandingSource(Combo) && swordLanded?Time.time+LandingSakuraGrace:IsComboEnd(chainHeavy,Combo) && !(BasicAttacksOnly && (chainHeavy || Combo==TwinFinish))?0:Time.time+ChainGrace;
                        attackInputAge=0;
                    }
                    Begin(FighterAction.Free,0);
                    if(Locked && input.Move.sqrMagnitude<=.01f)TurnForLocomotion(LockTarget.transform.position-transform.position,1440,dt);
                    TickSwordThrowGuard(0);
                    if(TerraceRules)UpdateGuardState(input,0);
                }
                if(Action!=FighterAction.Heal)
                {
                    MoveBlend=Mathf.MoveTowards(MoveBlend,0,dt*5);
                    LocalMotion=Vector2.Lerp(LocalMotion,Vector2.zero,1-Mathf.Exp(-18*dt));
                }
                return;
            }
            UpdateGuardState(input,dt);
            if(Time.time-bufferedDodge<InputBuffer && TryDodge(input)) return;
            if(Guarding && GuardAge<TerraceDeflectWindow && TerraceIncomingBlade)
            {
                ClearAttackInputs();chainUntil=0;
                TickLocomotion(dt,input,false);
                return;
            }
            if(!AutoSwordThrowGuard && input.Guard && !attackGuardLatch && (Time.time<chainUntil || dodgeLinkRemaining>0)){BeginWeaveGuard(input.Move);return;}
            if(!BasicAttacksOnly && Guarding && guardPressedThisTick && !AutoSwordThrowGuard && !weavePending && !TerraceRules && !ParryEmpowered && !ParryDodgeFollowup)
            {
                weaveFrom=directionalArt=0;weaveHeavy=false;weaveStep=Vector3.zero;
                weaveAge=GuardComboWindup;weavePending=true;weaveUntil=Time.time+.30f;
            }
            if(!BasicAttacksOnly && TickGuardCombo(dt,input))return;
            if(BasicAttacksOnly && (AttackQueued(true) || AttackQueued(false)))
            {
                bool heavy=AttackQueued(true);
                if(StartAttack(heavy,Time.time<chainUntil?GroundLink(chainHeavy,chainCount,heavy):0))return;
            }
            else if(AttackQueued(true))
            {
                if(BeginDragonCharge(input))return;
                if(StartAttack(true,Mathf.Max(0,Time.time<chainUntil?(chainHeavy?HeavyHeavyBranch(chainCount):LightHeavyBranch(chainCount)):0)))return;
            }
            if(!BasicAttacksOnly && AttackQueued(false) && StartAttack(false,LandingSakuraReady?SakuraFollowup:Mathf.Max(0,Time.time<chainUntil?(chainHeavy?HeavyLightBranch(chainCount):WeaponLightLink(chainCount)):0))) return;
            if(TryHeal(dt,input))return;
            TickLocomotion(dt,input,false);
        }

        float quayTapAt=-10,quayWindow=.2f;

        void UpdateGuardState(TrialInput input,float dt)
        {
            bool wasGuarding=Guarding;
            bool terrace=TerraceRules;
            Guarding=(input.Guard || guardBuffer>0 || AutoSwordThrowGuard || terrace && terraceGuardTap>0) && Stamina>1;
            bool freshPress=terrace && terraceGuardQueued || guardTap && guardBuffer>0;guardTap=false;
            if(game.QuayDuel && Guarding && freshPress)
            {
                quayWindow=Time.time-quayTapAt<.32f?Mathf.Max(.075f,quayWindow-.055f):.2f;
                quayTapAt=Time.time;
            }
            GuardAge=AutoSwordThrowGuard?swordThrowGuardAge:Guarding?(wasGuarding && !freshPress?GuardAge+dt:0):100;
            if(Guarding && freshPress)terraceGuardQueued=false;
            var boss=TerraceOpponent;
            if(Guarding && boss && boss==LockTarget && boss.Alive && (boss.transform.position-transform.position).sqrMagnitude<=144)
                Turn(boss.transform.position-transform.position,360,1);
        }

        bool TryHeal(float dt,TrialInput input)
        {
            if(Time.time-bufferedHeal>=InputBuffer || Flasks<=0 || Health>=MaxHealth && (TerraceRules || Stamina>=MaxStamina) || Guarding)return false;
            ClearAttackInputs();bufferedHeal=-10;healingApplied=false;
            Begin(FighterAction.Heal,TerraceRules?.95f:1.02f);TickLocomotion(dt,input,true);return true;
        }

        void TickLocomotion(float dt,TrialInput input,bool drinking)
        {
            var direction=MoveDirection(input);
            bool running=input.Sprint && !Guarding && direction.sqrMagnitude>.05f;
            float speed=Guarding?3.8f:running?8f:5f;
            var desired=direction*(speed*RunMovementScale)*(1+.06f*AffixStacks(TrialAffix.Haste));
            float acceleration=direction.sqrMagnitude<.01f?72:Vector3.Dot(PlanarVelocity,direction)<0?132:82;
            PlanarVelocity=Vector3.MoveTowards(PlanarVelocity,desired,acceleration*dt);
            if(!Locked && turnRemaining<=0 && !(TerraceRules && Guarding))TurnForLocomotion(direction,Guarding?1800:1980,dt);
            else if(Locked && drinking)TurnForLocomotion(LockTarget.transform.position-transform.position,960,dt);
            var before=transform.position;
            Move(PlanarVelocity,dt);
            var actual=Vector3.ProjectOnPlane((transform.position-before)/Mathf.Max(dt,.001f),Vector3.up);
            Sprinting=running && actual.magnitude>4.7f;
            var local=transform.InverseTransformDirection(actual)/4.5f;
            LocalMotion=Vector2.Lerp(LocalMotion,new Vector2(local.x,local.z),1-Mathf.Exp(-18*dt));
            MoveBlend=Mathf.MoveTowards(MoveBlend,Mathf.Min(1.6f,actual.magnitude/4.5f),dt*12);
        }

        void TurnForLocomotion(Vector3 direction,float speed,float dt)
        {
            float oldYaw=transform.eulerAngles.y;
            Turn(direction,speed,dt);
            TurnLean=Mathf.Lerp(TurnLean,Mathf.Clamp(Mathf.DeltaAngle(oldYaw,transform.eulerAngles.y)/Mathf.Max(dt,.001f)/360,-1,1),1-Mathf.Exp(-12*dt));
        }

        Vector3 MoveDirection(TrialInput input)=>MoveDirection(input,input.Move);

        Vector3 MoveDirection(TrialInput input,Vector2 move)
        {
            var forward=input.NetworkDirected?Quaternion.Euler(0,input.NetworkYaw,0)*Vector3.forward:Vector3.ProjectOnPlane(game.CameraRig.MovementForward,Vector3.up).normalized;
            return Vector3.ClampMagnitude(forward*move.y+Vector3.Cross(Vector3.up,forward)*move.x,1);
        }

        bool counterLightReady;
        static bool BasicAttacksOnly=>true;

        bool StartAttack(bool heavy,int combo)
        {
            if(heavy && (airborneCombo || !groundedAfterGravity))return false;
            if(BasicAttacksOnly)
            {
                bool airCut=!heavy && Jumping && combo>=0 && combo==NextAirCut;
                if(startingGuardCombo || !airCut && (airborneCombo || (heavy?!GroundHeavy(combo):!GroundLight(combo))))return false;
                if(Action==FighterAction.Dodge && (heavy || combo!=0 || ActionTime<DodgeLightLinkAge))return false;
            }
            if(!heavy && combo>=0 && mirrorStrikeReady && mirrorCutsRemaining==0)return StartMirrorStrike();
            if(BasicAttacksOnly && !heavy && GroundLight(combo))
            {
                if(counterLightReady)combo=GuardCleave;
                else if(CanLinkDodgeAttack)combo=DoubleFang;
            }
            bool landingPursuit=combo==SakuraFollowup && LandingSakuraReady;
            Vector3 landingVelocity=landingPursuit?LandingCarryVelocity:Vector3.zero;
            bool dodgeFollowup=!BasicAttacksOnly && CanLinkDodgeAttack;
            Vector3 incomingDodge=Action==FighterAction.Dodge?DodgeVelocityAt(Progress):Vector3.zero;
            if(dodgeFollowup && combo==0)combo=DodgeBranch(heavy);
            if(!BasicAttacksOnly && !startingGuardCombo && RecallFlight!=null)combo=heavy?SwordRecallRise:SwordRecallCut;
            if(combo<0 || (combo==SwordRecallCut || combo==SwordRecallRise) && RecallFlight==null)return false;
            var executionTarget=Locked?LockTarget as TrialEnemy:game.NearestEnemy(transform.position,3.5f);
            bool quickReturn=!heavy && combo==0 && ParryEmpowered && game.Level==TrialLevel.Anon &&
                executionTarget && executionTarget.Champion && executionTarget.Champion.TerraceDeflectOpening;
            bool empowered=ParryEmpowered || ParryDodgeFollowup;
            if(!BasicAttacksOnly && !empowered && heavy && combo==0 && executionTarget && executionTarget.Champion && executionTarget.Vulnerable)combo=14;
            else if(!BasicAttacksOnly && combo==0 && Guarding)combo=heavy?StormWheel:GuardNeedle;
            else if(!BasicAttacksOnly && combo==0 && Sprinting)combo=12;
            if(!BasicAttacksOnly && !quickReturn)combo=EmpoweredBranch(heavy,combo);
            float cost=SwordStaminaCost(heavy,combo);
            WeakHeavy=BasicAttacksOnly && heavy && Stamina<cost;
            if(!WeakHeavy && cost>0 && !Spend(cost))return false;
            if(combo==GuardCleave)counterLightReady=false;
            dodgeLinkRemaining=0;
            attackGuardLatch=attackGuardLatch || Guarding;
            if(game.QuayDuel){guardBuffer=0;guardTap=false;}
            weaveUntil=0;
            if(!quickReturn)
            {
                if(ParryDodgeFollowup)parryDodgeUntil=0;
                else if(ParryEmpowered)parryReadyUntil=0;
                blinkReadyUntil=0;
            }
            protectedUntil=0;
            if(!startingGuardCombo && combo!=WallRebound)ConsumeAttackInput();
            bufferedLight=bufferedHeavy=bufferedHeal=-10;PlanarVelocity=Vector3.zero;
            Combo=combo;
            chainCount=0;chainUntil=0;struck.Clear();attackAccent=attackConnected=false;
            chaseTarget=IsPlunge(Combo) || Combo is AirCross or AirWheel or AirPierce?null:Locked?LockTarget:game.NearestOpponent(this,4,5.5f,true);
            chaseRemaining=Combo==0?(heavy?2.35f:2.05f):Combo==18?1.85f:Combo==19?2.65f:heavy?1.65f:Combo==1?2.1f:1.45f;
            bool rollCancel=Action==FighterAction.Dodge;
            float remainingEvasion=rollCancel?Mathf.Max(0,DodgeSafeEnd-ActionTime):0;
            if((Locked || Combo==RollThrust) && chaseTarget)
            {
                Vector3 aim=chaseTarget.transform.position-transform.position;
                if(Mathf.Abs(aim.y)<1.2f || Locked && game.QuayDuel)Turn(aim,36000,.02f);
            }
            BeginSwordArt();
            if(Combo==DoubleFang && chaseTarget)
            {
                Vector3 aim=Vector3.ProjectOnPlane(chaseTarget.transform.position-transform.position,Vector3.up);
                if(aim.sqrMagnitude>.01f)swordHeading=aim.normalized;
            }
            landingSakuraFlow=landingPursuit;
            if(landingPursuit)CarryDodgeIntoAttack(landingVelocity);
            if(dodgeFollowup)CarryDodgeIntoAttack(incomingDodge);
            if(IsMartialMove(Combo))BeginMartialArt();
            PrepareEmpoweredArt();
            if(Combo==BlinkHorizontalSlash)
            {
                var aim=chaseTarget?Vector3.ProjectOnPlane(chaseTarget.transform.position-transform.position,Vector3.up):Vector3.zero;
                if(aim.sqrMagnitude>.001f)swordHeading=aim.normalized;
                game.Effects.Afterimage(this);
                EmitSwordCue(TrialCombatCue.BlinkSlash,transform.position+Vector3.up,swordHeading,transform.position,0);
            }
            Begin(heavy?FighterAction.Heavy:FighterAction.Light,
                BasicAttacksOnly?Combo switch {AirCross=>.39f,AirWheel=>.415f,AirPierce=>.52f,20 or FrostDive or EmberDive or TwinDive=>.60f,_=>GroundDuration(heavy,Combo)}:
                !heavy && animationRig.HasDualBlades && Combo is 0 or CrossDraw or LowReap?
                    (Combo==0?.50f:Combo==CrossDraw?.54f:.58f):
                Combo==EmberReturn?.62f:IsMartialMove(Combo)?MartialDuration(Combo):Combo==AerialCascade?.94f:Combo==StormWheel?.84f:Combo==GuardBloom?.72f:Combo==GatheredPierce?.62f:Combo==GuardNeedle?.48f:IsLowAirMove(Combo)?Combo==AirStep?.56f:Combo==AirFan?.92f:Combo==WallRebound?.64f:.72f:IsExtendedMove(Combo)?Combo==DoubleFang?.85f:Combo==WheelFinish?.78f:Combo==RollThrust?.46f:Combo==RollFlash?.54f:Combo==CrossDraw?.43f:Combo==LowReap?.49f:.54f:Combo==FlowingSweep?.54f:Combo==RisingBridge?.62f:Combo==MoonChase?.60f:Combo==DodgeDragon?1.25f:Combo==ParryTriple?.78f:Combo==ThunderDragon?1.05f:Combo==SpiralSword?.85f:Combo==BehindThrust?.52f:IsAirBlade(Combo)?.56f:Combo==AirSandDive?.78f:Combo==SakuraFollowup?.64f:Combo==6?1.02f:Combo==3?.82f:Combo==20?.92f:Combo==21?.78f:Combo==22?.44f:Combo==23?.52f:Combo==24?.86f:Combo==25?.68f:Combo==19?.89f:Combo==18?.64f:Combo==17?1.0f:Combo==15?.66f:Combo==16?.46f:Combo==14?1.12f:Combo==13?.90f:Combo==12?(heavy?.68f:.48f):Combo==11?.58f:Combo==BlinkHorizontalSlash?.49f:heavy?(Combo>=4?.76f:.74f):combo==2?.46f:combo==1?.34f:combo==8?.36f:.41f);
            if(Combo==SpiralSword)BeginSwordThrowGuard();
            if(rollCancel && Combo!=DodgeDragon && !IsAerialMove(Combo)){airborneCombo=false;verticalSpeed=Mathf.Min(verticalSpeed,0);}
            if(Combo==RollThrust)
            {
                rollThrustEvasionTime=remainingEvasion;
                MoveRollThrust();
            }
            if(Combo==14 && executionTarget && this==game.Player)
                game.CameraRig.CombatFrame(executionTarget,.8f,1,executionTarget.Champion.TerraceDuel);
            if(heavy?!GroundHeavy(Combo):!IsAdvancingCut(Combo))game.Effects.MoveSound(Combo,heavy,transform.position);
            return true;
        }

        bool TryDodge(TrialInput input)
        {
            if(Time.time<nextDodgeAt) return false;
            if(!Spend(TerraceRules?MaxStamina*.16f:DodgeCost)) return false;
            // Resolve buffered input against the camera at launch, then commit to that world direction.
            bool moving=bufferedDodgeMove.sqrMagnitude>.000001f;
            dodgeDirection=MoveDirection(input,moving?bufferedDodgeMove:Vector2.down).normalized;
            if(moving || !Locked)Turn(moving?dodgeDirection:-dodgeDirection,36000,.02f);
            weaveUntil=0;
            bool enhanced=ParryEmpowered;
            if(enhanced){parryReadyUntil=0;parryDodgeUntil=Time.time+1.35f;blinkReadyUntil=0;}
            bool derivative=!BasicAttacksOnly && !enhanced && Action==FighterAction.Light && !airborneCombo && Progress>=.30f && (Combo==CrossDraw || Combo==LowReap);
            // Adjacent input frames can report the light first. Recover only
            // a fresh opener, never stale light presses from an existing chain.
            bool lightChord=!BasicAttacksOnly && Action==FighterAction.Light && Combo==0 && ActionTime<=DodgeLightChordWindow
                && Time.time-commandLightAt<=DodgeLightChordWindow;
            chainCount=0;chainUntil=0;struck.Clear();Combo=enhanced?ParryDodge:derivative?7:animationRig.SwordInHand?SwordStep:0;
            perfectDodgeAwarded=dodgeEnergyAwarded=false;ClearPerfectDodgeTrail();nextGhostAt=0;
            PreserveDodgeFollowupInputs(lightChord);bufferedDodge=bufferedHeal=-10;PlanarVelocity=Vector3.zero;Begin(FighterAction.Dodge,Combo==7?DodgeSafeEnd:StepDuration);
            ClearDodgeLink();dodgeLinkRemaining=Mathf.Max(.44f,ActionDuration)+DodgeFollowupGrace;
            dodgeGuardQueued=guardPressedThisTick;
            RunDodge();
            EmitCombat(TrialCombatCue.Dodge,transform.position);
            if(enhanced)EmitSwordCue(TrialCombatCue.EmpoweredStep,transform.position+Vector3.up,dodgeDirection,transform.position+dodgeDirection*6+Vector3.up,.5f);
            return true;
        }

        internal float ReachScale=>1+Mathf.Min(.4f,.08f*AffixStacks(TrialAffix.Reach));

        void HitEnemies(float from=0)
        {
            if(IsMartialMove(Combo) || !HasSwordContact(Combo))return;
            float reach=Combo==StormWheel || Combo==GuardBloom?4.1f:Combo==AirPierce?3.05f:Combo==GatheredPierce || Combo==GuardNeedle?4.3f:Combo==RollThrust || Combo==ThreadPierce?3.9f:Combo==RollFlash || Combo==WheelFinish?3.7f:Combo==LowReap?3.1f:Combo==MoonChase?4.2f:Combo==FlowingSweep?3.5f:Combo==RisingBridge?3.4f:Combo==BehindThrust?4.4f:Combo==SakuraFollowup?3.9f:Combo==4?4.0f:Combo==25?4.1f:Combo==24?3.6f:Combo==22?2.4f:Combo==11?3.9f:Combo==12?3.6f:Combo==2 || Combo==5?3.7f:Action==FighterAction.Heavy?3.2f:2.75f;
            if(game.Level==TrialLevel.BigFish && Action==FighterAction.Heavy && !GroundHeavy(Combo) && !game.Enemies[0].HumanPhase)
            {
                reach=TideCounter?6.5f:Mathf.Max(reach,4.35f);
            }
            bool frontCut=Action==FighterAction.Light && IsAdvancingCut(Combo) && Combo!=TwinFinish;
            if(frontCut)reach=1.68f;
            if(Combo==TwinFinish)reach=2.22f;
            bool ground=Action==FighterAction.Heavy?GroundHeavy(Combo):Action==FighterAction.Light && GroundLight(Combo);
            bool wasHeavy=Action==FighterAction.Heavy;
            var hit=GroundHit(wasHeavy);
            reach*=ReachScale;
            float arc=(Combo==StormWheel || Combo==GuardBloom || Combo==WheelFinish || Combo==FlowingSweep?180:Combo==RollFlash || Combo==LowReap || Combo==7 || Combo==24 || Combo==FlowingSweep?150:Combo==RollThrust || Combo==ThreadPierce || Combo==2 || Combo==5 || Combo==25 || Combo==MoonChase?36:85);
            if(Combo is AirWheel or TwinFinish)arc=180;
            if(Combo==AirPierce)arc=32;
            var strike=game.Strike(this);
            if(ground && wasHeavy)animationRig.SweepHeavy(strike,from);
            else if(frontCut)strike.Box(transform.position+transform.forward*((reach+.22f)*.5f)+Vector3.up*.55f,
                new Vector3(1.24f,GroundMeleeHeight,reach-.22f),transform.rotation);
            else strike.Arc(transform.position-Vector3.up*(Jumping?.65f:0),transform.forward,reach,arc,0,
                ground?GroundMeleeHeight:Jumping?2.9f:2.25f,Jumping);
            if(game.Level==TrialLevel.BigFish && wasHeavy && game.Enemies.Count>0)game.Enemies[0].Boss.CutFoam(strike);
            foreach(var foe in game.Enemies)if(foe.Champion)foe.Champion.CutHazards(strike,wasHeavy);
            // A fast air thrust can pass a close target before the first contact frame.
            bool sweepThrust=IsSakuraThrust && !frontCut || Combo==AirPierce && Progress<=.40f;
            var thrust=sweepThrust?game.Strike(this).Segment(swordStart+Vector3.up*.55f,transform.position+Vector3.up*.55f,.65f):null;
            foreach(var enemy in game.Opponents(this))
            {
                if(!enemy.Alive || struck.Contains(enemy)) continue;
                if(ground && enemy is TrialEnemy {HumanPhase:true} rival)
                {
                    var edge=strike;
                    if(!wasHeavy){edge=game.Strike(this);animationRig.SweepLight(edge,from);}
                    if(rival.CrossWeapons(this,edge)){struck.Add(enemy);return;}
                }
                bool passed=thrust!=null && thrust.Hits(enemy);
                if(!passed && !strike.Hits(enemy) &&
                    !(ground && game.QuayDuel && game.CameraRig.WaterBoss.enabled && enemy.transform==game.CameraRig.WaterBoss.transform && game.CameraRig.WaterBoss.HitsHem(strike,transform.position)))continue;
                Vector3 contactOrigin=passed?swordStart:transform.position;
                var contact=enemy.transform.position+Vector3.up*(frontCut?1.06f:1);
                if(game.QuayDuel && enemy is TrialEnemy fish && fish.IsBoss && !fish.HumanPhase)
                    contact=(passed?thrust:strike).TailContact(enemy,contactOrigin+Vector3.up,contact);
                if(Physics.Linecast(contactOrigin+Vector3.up,contact,1,QueryTriggerInteraction.Ignore)) continue;
                struck.Add(enemy);
                float multiplier=Combo==StormWheel?2.4f:Combo==GuardBloom?1.7f:Combo==GatheredPierce || Combo==GuardNeedle || Combo==AirPierce?1.6f:Combo==WheelFinish?2.1f:Combo==RollFlash?1.9f:Combo==RollThrust || Combo==ThreadPierce?1.35f:Combo==LowReap?1.1f:Combo==AirCross || Combo==AirWheel?1.2f:Combo==MoonChase?1.85f:Combo==FlowingSweep?1.7f:Combo==RisingBridge?1.8f:Combo==BehindThrust?1.9f:Combo==20?3.1f:Combo==21?2.5f:Combo==22?1.35f:Combo==23?1.5f:Combo==24?2.6f:Combo==25?2.4f:Combo==19?2.8f:Combo==18?2.3f:Combo==17?3.25f:Combo==15?2.0f:Combo==16?1.65f:Combo==14 && enemy is TrialEnemy broken && broken.Vulnerable?5.5f:Combo==13?2.65f:Combo==12?1.8f:Combo==11?1.4f:Combo==9?1.5f:Combo==10?2.1f:Action==FighterAction.Heavy?(Combo>=4?2.25f:1.9f):Combo==7?1.15f:Combo==3?1.65f:Combo==2?1.3f:1;
                if(ground)multiplier=hit.damage;
                if(TideCounter && Action==FighterAction.Heavy)multiplier*=1.45f;
                if(enemy.ReceiveHit(this,34*multiplier*(Boon==TrialBoon.Edge?1.12f:1),(ground?hit.posture:wasHeavy?56:26)*(Boon==TrialBoon.Breaker?1.15f:1)))
                {
                    if(!ground)RestoreCombatStamina(enemy.Alive?HitStamina:KillStamina);
                    else
                    {
                        if(!wasHeavy && !attackConnected)RestoreCombatStamina(Combo==TwinFinish?60:45);
                        if(!enemy.Alive)RestoreCombatStamina(KillStamina);
                    }
                    attackConnected=true;
                    if(IsSakuraThrust && TryFinishGuard(enemy,swordMoveId))continue;
                    bool heavy=Action==FighterAction.Heavy || Combo==9;
                    bool finish=IsFinishingCut;
                    bool contactOnly=IsSecondaryLightContact(CurrentLightMove);
                    bool blinkHit=Combo==BlinkHorizontalSlash && enemy.Alive;
                    // Carry the contact duration in the hit cue so clients use the same beat as the attacker.
                    bool bossHit=enemy is TrialEnemy target && target.IsBoss;
                    float stop=!enemy.Alive || finish?(bossHit?.072f:.052f):blinkHit?TrialCombatEvent.BlinkSlashHitStop:
                        bossHit?(heavy?.056f:.024f):
                        heavy?.032f:Combo==LowReap?.018f:.012f;
                    if(!TrialNetworkManager.SessionActive)
                        stop=bossHit && enemy.Alive && !blinkHit
                            ?finish?.095f:heavy?.067f:.036f
                            :finish || !enemy.Alive?.13f:heavy?.104f:bossHit?.072f:.048f;
                    if(Combo==FrostfireFinish && enemy.Alive)stop=Mathf.Min(stop,FlameStrike?.085f:.045f);
                    if(!contactOnly)HoldCombat(stop);
                    if(!(enemy is TrialEnemy boss && (boss.ResolveActive || boss.MaintainsInitiativeAgainst(this))))enemy.HoldCombat(!TrialNetworkManager.SessionActive && !contactOnly?stop:!enemy.Alive || finish?.085f:heavy?.06f:.038f);
                    EmitCombat(!enemy.Alive?TrialCombatCue.Kill:finish?TrialCombatCue.FinisherHit:heavy?TrialCombatCue.HeavyHit:TrialCombatCue.Hit,contact,contactOnly,stop);
                }
            }
        }

        Vector2? quickTurnMove;
        const float QuickTurnDuration=.23f;
        float turnRemaining;
        const float BossLockRange=32f,BossLockReleaseRange=40f;

        internal void UpdateLock(bool toggle)
        {
            var target=LockTarget;
            bool boss=target is TrialEnemy enemy && enemy && enemy.IsBoss;
            float releaseRange=boss?BossLockReleaseRange:21f;
            if(!target || !target.Alive || !target.isActiveAndEnabled ||
                (boss && !game.GateOpen) ||
                !(boss && game.QuayDuel) && (target.transform.position-transform.position).sqrMagnitude>releaseRange*releaseRange)
            {
                Target=null;
                DuelTarget=null;
            }
            if(toggle)ToggleLock();
            if(target!=LockTarget || (chaseTarget && (!chaseTarget.Alive || !chaseTarget.isActiveAndEnabled)))chaseTarget=null;
        }

        public void ToggleLock()
        {
            var target=Locked?null:game.NearestOpponent(this,18,game.QuayDuel?float.PositiveInfinity:BossLockRange);
            Target=target as TrialEnemy;
            DuelTarget=target as TrialPlayer;
            quickTurnMove=null;turnRemaining=0;
            if(target && (Action==FighterAction.Free || Action==FighterAction.Heal || Action==FighterAction.Charge))
                Turn(target.transform.position-transform.position,360,1);
        }

        internal bool TryIntercept()
        {
            if(Action!=FighterAction.Heavy || WeakHeavy || Combo!=15 || Progress is <.08f or >.30f ||
                Time.time<nextReversalAt || !Spend(12))return false;
            nextReversalAt=Time.time+2;
            return true;
        }

        public override bool ReceiveHit(TrialFighter attacker,float damage,float postureDamage,bool unblockable=false)
        {
            if(!Alive) return false;
            if(ChoosingBoon)return false;
            if(attacker is TrialPlayer player && (!game.IsArena || player==this))return false;
            if(game.IsArena && SpawnProtected && attacker!=null)return false;
            if(damage>0 && !RunSlamStunned && TryMirrorCounter(attacker))return false;
            if(attacker is TrialEnemy enemySource)damage*=enemySource.RunDamageScale*game.EnemyDamageScale*(enemySource.Champion?enemySource.Champion.KillDamageScale:enemySource.Boss && enemySource.Boss.Boon==TrialBossBoon.RagingTide?1.08f:1);
            if(Invulnerable)
            {
                SuccessfulDodges++;
                if(attacker && !dodgeEnergyAwarded && (Action==FighterAction.Dodge || RollThrustEvading))
                {dodgeEnergyAwarded=true;AwardSpellEnergy(DodgeEnergy);}
                float dodgeAge=RollThrustEvading?DodgeSafeEnd-rollThrustEvasionTime+ActionTime:ActionTime;
                if((Action==FighterAction.Dodge || RollThrustEvading) && !perfectDodgeAwarded && dodgeAge<=.24f)
                {
                    counterLightReady=perfectDodgeAwarded=true;perfectDodgeActionTime=ActionTime;
                    nextDodgeAt=Time.time;
                    RestoreCombatStamina(PerfectDodgeStamina);if(!BasicAttacksOnly)blinkReadyUntil=Time.time+1.1f;
                    EmitCombat(TrialCombatCue.PerfectDodge,transform.position+Vector3.up);
                }
                return false;
            }
            if(Time.time<hurtUntil)return false;
            Vector3 sourceDirection=receivingHazard?hazardSourceDirection:attacker?attacker.transform.position-transform.position:transform.forward;
            Vector3 planarSource=Vector3.ProjectOnPlane(sourceDirection,Vector3.up);
            bool frontal=Vector3.Angle(transform.forward,planarSource)<100;
            bool deflectable=!receivingHazard && attacker is TrialEnemy bossSource && (bossSource.Boss && bossSource.Boss.CanBeDeflected || bossSource.Champion && bossSource.Champion.CanDeflect);
            // A committed light-to-heavy cut can intercept a readable frontal strike.
            if(frontal && !receivingHazard && attacker is TrialEnemy intercepted && (!unblockable || deflectable) && TryIntercept())
            {
                SuccessfulParries++;intercepted.Parried(this);
                AwardSpellEnergy(ClashEnergy);
                HoldCombat(.09f);intercepted.HoldCombat(.12f);RestoreCombatStamina(ParryStamina);
                EmitCombat(TrialCombatCue.CutThrough,transform.position+Vector3.up);return false;
            }
            var terrace=!receivingHazard && attacker is TrialEnemy terraceEnemy && terraceEnemy.Champion && terraceEnemy.Champion.TerraceDuel
                ?terraceEnemy.Champion:null;
            bool terraceGuardBroken=false;
            bool canGuard=Guarding && (attacker || receivingHazard) && Vector3.Dot(transform.forward,planarSource)>0;
            if(canGuard && terrace)
            {
                if(!unblockable && GuardAge<TerraceDeflectWindow)
                {
                    counterLightReady=true;SuccessfulParries++;AwardSpellEnergy(ParryEnergy);RunParry();
                    GuardAge=TerraceDeflectWindow;
                    terraceGuardTap=0;
                    terraceGuardQueued=false;
                    ((TrialEnemy)attacker).Parried(this);
                    bool broken=((TrialEnemy)attacker).Vulnerable;
                    if(broken)
                        parryReadyUntil=parryDodgeUntil=blinkReadyUntil=0;
                    else
                        EmpowerParry(game.Level!=TrialLevel.Anon);
                    float stop=broken?TrialEffects.ParryStop:TrialEffects.ClashStop;
                    HoldCombat(stop);attacker.HoldCombat(stop);
                    EmitCombat(TrialCombatCue.TerraceParry,transform.position+Vector3.up+planarSource.normalized*.64f,cueAmount:broken?3:terrace.TerraceClashCount);
                    return false;
                }
                if(!unblockable && Spend(MaxStamina*terrace.TerraceGuardCost))
                {
                    terrace.TerraceBlock(this,false);
                    RecoilFromBlock(planarSource);
                    HoldCombat(.015f);attacker.HoldCombat(.015f);
                    EmitCombat(TrialCombatCue.TerraceBlock,transform.position+Vector3.up+planarSource.normalized*.64f);
                    return false;
                }
                if(!unblockable)
                {
                    terraceGuardBroken=true;terrace.TerraceBlock(this,true);
                    Stamina=0;CombatFeedback(TrialCombatCue.GuardBreak);
                }
                canGuard=false;
            }
            if(canGuard)
            {
                bool perfectGuard=GuardAge<(game.QuayDuel?quayWindow:.20f);
                bool heavyGuard=unblockable && attacker is TrialEnemy heavySource && heavySource.IsBoss;
                float perilCost=MaxStamina*(perfectGuard?.50f:.65f);
                bool canBracePeril=heavyGuard && Stamina>=perilCost;
                if(canBracePeril)
                {
                    // A rush contacts the guard just before the body arrives, even if it spends all stamina.
                    if(game.QuayDuel)fishBraceUntil=Time.time+.22f;
                    Spend(perfectGuard?perilCost:Stamina);
                    if(Stamina<=1)Guarding=false;
                    if(!perfectGuard || !deflectable)
                    {
                        if(perfectGuard)counterLightReady=true;
                        if(!perfectGuard || game.QuayDuel)RecoilFromBlock(planarSource,perfectGuard?5.3f:6.4f);
                        HoldCombat(perfectGuard?TrialEffects.ParryStop:.03f);
                        CombatFeedback(perfectGuard?TrialCombatCue.PerfectBlock:TrialCombatCue.Block,sourceDirection);
                        if(!Guarding)CombatFeedback(TrialCombatCue.GuardBreak);
                        return false;
                    }
                }
                if(perfectGuard && (canBracePeril || !heavyGuard && Spend(8)))
                {
                    if(game.QuayDuel)
                    {
                        fishBraceUntil=Time.time+.22f;quayTapAt=-10;GuardAge=.21f;
                        RecoilFromBlock(planarSource,heavyGuard?5.3f:receivingHazard?2.8f:Mathf.Lerp(3.5f,4.8f,Mathf.InverseLerp(12,40,damage)));
                    }
                    counterLightReady=true;SuccessfulParries++;AwardSpellEnergy(ParryEnergy);RunParry();
                    if(!heavyGuard)RestoreCombatStamina(ParryStamina);
                    if(attacker is TrialEnemy enemy)enemy.Parried(this,receivingHazard);
                    else if(attacker is TrialPlayer rival)rival.ReceiveParry();
                    if(!BasicAttacksOnly && TrySwordGuardReturn())return false;
                    EmpowerParry();
                    if(!TrialNetworkManager.SessionActive){attackGuardLatch=false;guardBuffer=0;}
                    if(attacker is TrialEnemy {HumanPhase:true} rivalBoss && !receivingHazard)
                    {
                        if(rivalBoss.Vulnerable)HoldCombat(TrialEffects.ParryStop);
                        EmitCombat(TrialCombatCue.TerraceParry,rivalBoss.BladeContact(this),cueAmount:rivalBoss.Vulnerable?2:rivalBoss.ReturningBlade?.5f:1);
                    }
                    else
                    {
                        HoldCombat(TrialEffects.ParryStop);attacker?.HoldCombat(TrialEffects.ParryStop);
                        CombatFeedback(TrialCombatCue.Parry,sourceDirection);
                    }
                    if(attacker is TrialEnemy cameraTarget && cameraTarget.Champion && this==game.Player)game.CameraRig.CombatFrame(cameraTarget,.28f,.45f);
                    // The player chooses the empowered follow-up after the deflect.
                    return false;
                }
                float guardCost=MaxStamina*.06f+Mathf.Clamp(damage*.42f,10,24);
                if(game.QuayDuel && !receivingHazard && attacker is TrialEnemy {HumanPhase:true} duelist &&
                    duelist.Boss.SwordRead.HoldingGuard)guardCost+=postureDamage;
                if(!heavyGuard && Stamina>=guardCost)
                {
                    if(game.QuayDuel)fishBraceUntil=Time.time+.22f;
                    Spend(guardCost);
                    float chipRate=attacker is TrialEnemy mob && !mob.IsBoss?.40f:.15f;
                    Health-=Mathf.Min(damage*chipRate,Mathf.Max(0,Health-1));
                    RecoilFromBlock(planarSource);
                    HoldCombat(.03f);
                    if(attacker is TrialEnemy {HumanPhase:true} guardBoss && !receivingHazard)
                        EmitCombat(TrialCombatCue.TerraceBlock,guardBoss.BladeContact(this));
                    else CombatFeedback(TrialCombatCue.Block,sourceDirection);
                    return false;
                }
            }
            if(canGuard){Stamina=0;CombatFeedback(TrialCombatCue.GuardBreak);}
            if(!game.IsArena && attacker is TrialEnemy mercySource && !(mercySource.Champion && mercySource.Champion.IsRemnant))
            {
                float healthRatio=Health/MaxHealth;
                damage*=Mathf.Lerp(.68f,1,Mathf.Clamp01(healthRatio/.30f));
                if(!lastStandSpent && Health>MaxHealth*.12f && damage>=Health)
                {damage=Health-1;lastStandSpent=true;hurtUntil=Time.time+.65f;}
            }
            damage=RunDefense(damage);
            EndGesture();ClearDodgeLink();Impact(attacker,damage);RunRetaliate(attacker);
            if(Mirror.NetworkServer.active)TrialNetworkManager.Current.BroadcastCombat(this,TrialCombatCue.Hurt,null,sourceDirection.normalized);
            else game.Effects.PlayCombat(new TrialCombatEvent{cue=TrialCombatCue.Hurt,position=transform.position,forward=sourceDirection.normalized},this==game.Player);
            float stagger=terrace?(terraceGuardBroken?.45f:terrace.TerraceHurtTime):.32f;
            if(RunSlamStunned)stagger=Mathf.Max(stagger,ActionDuration-ActionTime);
            float impactStop=terrace?.025f:.045f;
            HoldCombat(impactStop);
            if(terrace)
            {
                attacker.HoldCombat(impactStop);
                if(terrace.TerraceDrivingThrust && Mathf.Abs(sourceDirection.y)<.65f)combatImpulse=Vector3.zero;
                else ApplyCombatImpulse(-planarSource.normalized*5);
            }
            hurtUntil=Mathf.Max(hurtUntil,Time.time+(terrace?stagger+impactStop:.42f));
            PlanarVelocity=Vector3.zero;
            ClearAttackInputs();chainUntil=0;weaveUntil=0;
            if(Alive) {Begin(FighterAction.Stagger,stagger);recoveryDelay=.5f;}
            else
            {
                Deaths++;if(game.IsArena && attacker is TrialPlayer killer && killer!=this){killer.Kills++;killer.AwardSpellEnergyForKill();}
                if(attacker is TrialEnemy killerBoss && killerBoss.Champion)killerBoss.Champion.AwardPlayerKill();
                CombatFeedback(TrialCombatCue.Death);
            }
            return true;
        }

        void RestoreCombatStamina(float amount)
        {
            Stamina=Mathf.Min(MaxStamina,Stamina+amount);
            recoveryDelay=0;
        }

        internal void TerraceBladeBounced(Vector3 direction,float duration=.24f)
        {
            ClearAttackInputs();
            chainUntil=weaveUntil=0;
            PlanarVelocity=Vector3.zero;
            ApplyCombatImpulse(direction*(duration<.2f?2:5.2f));
            Begin(FighterAction.Stagger,duration);
        }

        void ReceiveParry(){ClearAttackInputs();chainUntil=0;Begin(FighterAction.Stagger,.8f);PlanarVelocity=Vector3.zero;recoveryDelay=1;}
        void BeginReversal(TrialEnemy target)
        {
            reversalTarget=target;nextReversalAt=Time.time+3;Combo=10;struck.Clear();Guarding=false;chainCount=0;
            bufferedLight=bufferedHeavy=bufferedDodge=bufferedHeal=-10;Turn(target.transform.position-transform.position,36000,.02f);
            Begin(FighterAction.Heavy,.82f);EmitCombat(TrialCombatCue.Reversal,transform.position+Vector3.up);
        }
        void EmitCombat(TrialCombatCue cue,Vector3 point,bool contactOnly=false,float cueAmount=0)
        {
            float amount=contactOnly?TrialCombatEvent.ContactOnlyImpact
                :cue==TrialCombatCue.HeavyHit && Combo==BlinkHorizontalSlash?TrialCombatEvent.BlinkSlashImpact:cueAmount;
            if(Mirror.NetworkServer.active)TrialNetworkManager.Current.BroadcastSwordCombat(this,cue,point,transform.forward,Vector3.zero,amount);
            else game.Effects.PlayCombat(new TrialCombatEvent{cue=cue,position=point,forward=transform.forward,player=0,amount=amount},this==game.Player);
        }

        void RecoilFromBlock(Vector3 source,float speed=5.2f)
        {
            PlanarVelocity=Vector3.zero;
            ApplyCombatImpulse(-source.normalized*speed);
        }

        void CombatFeedback(TrialCombatCue cue,Vector3? direction=null)
        {
            var forward=direction??transform.forward;
            if(Mirror.NetworkServer.active)TrialNetworkManager.Current.BroadcastCombat(this,cue,direction:forward);
            else game.Effects.PlayCombat(new TrialCombatEvent{cue=cue,position=transform.position,forward=forward},this==game.Player);
        }

        bool RecoverFromVoid()
        {
            // All trial floors sit near Y=0, including the foundation beneath the paving.
            if(transform.position.y>=-2)return false;
            var manager=TrialNetworkManager.Current;
            int slot=Mirror.NetworkServer.active && manager?manager.IdOf(this):-1;
            Vector3 spawn=slot>=0?game.CoopSpawn(slot):game.World.ArenaEntrance.activeSelf?game.ArenaSpawn(0):game.Checkpoint;
            ResetSpells(false);
            InterruptForSpell();
            PinHealth=PinEnergy=Down=fallProne=guardTap=false;guardBuffer=GetUp=Clash=0;EndGesture();
            ClearCombatHold();ResetSwordArts();ResetParryArts();counterLightReady=false;
            Target=null;DuelTarget=null;chaseTarget=null;chaseRemaining=0;groundedAfterGravity=false;rushVelocity=Vector3.zero;
            Begin(FighterAction.Free,0);
            Teleport(spawn);
            unchecked{mirrorBlink++;}

            if(this==game.Player)game.CameraRig.Snap();
            return true;
        }

        // Blinks cross fighter hitboxes but must sweep and land clear of arena geometry.
        Vector3 ClipWorldBlink(Vector3 destination)
        {
            Vector3 origin=transform.position,step=destination-origin;
            float distance=step.magnitude;
            if(distance<.001f)return origin;
            float radius=motor.radius-motor.skinWidth;
            Vector3 bottom=origin+motor.center+Vector3.down*(motor.height*.5f-motor.radius);
            Vector3 top=origin+motor.center+Vector3.up*(motor.height*.5f-motor.radius);
            if(Physics.CheckCapsule(bottom,top,radius,TrialWorld.WorldCollisionMask,QueryTriggerInteraction.Ignore))return origin;
            Vector3 direction=step/distance;
            if(Physics.CapsuleCast(bottom,top,radius,direction,out var wall,distance,TrialWorld.WorldCollisionMask,QueryTriggerInteraction.Ignore))
                step=direction*Mathf.Max(0,wall.distance-motor.skinWidth-.02f);
            return Physics.CheckCapsule(bottom+step,top+step,radius,TrialWorld.WorldCollisionMask,QueryTriggerInteraction.Ignore)?origin:origin+step;
        }

        public void Restore(Vector3 checkpoint)
        {
            quickTurnMove=null;turnRemaining=0;
            passingFish=false;fishBraceUntil=0;quayTapAt=-10;quayWindow=.2f;
            runFrostRemaining=0;runSlamStunned=false;
            ResetSpells(!Alive);
            ClearDodgeLink();
            nextDodgeAt=0;
            WeakHeavy=false;combatInputOrder=bufferedDodgeOrder=0;
            guardWasHeld=guardPressedThisTick=false;
            terraceGuardTap=0;
            terraceGuardQueued=false;
            ClearAttackInputs();weaveUntil=0;attackGuardLatch=false;
            commandLightAt=commandHeavyAt=commandDodgeAt=commandHealAt=-10;
            PinHealth=PinEnergy=Down=fallProne=guardTap=false;guardBuffer=GetUp=Clash=0;EndGesture();
            ClearCombatHold();ResetSwordArts();ResetParryArts();counterLightReady=false;
            motor.enabled=true;Teleport(checkpoint);Health=MaxHealth;Stamina=MaxStamina;Flasks=3;
            hitFlash=0;foreach(var r in renderers)if(r)r.SetPropertyBlock(null);
            Posture=0;Target=null;DuelTarget=null;protectedUntil=0;chainCount=0;chainUntil=0;bufferedLight=bufferedDodge=bufferedHeavy=bufferedHeal=bufferedJump=-10;GuardAge=100;
            blinkReadyUntil=0;reversalTarget=null;nextReversalAt=0;chaseTarget=null;chaseRemaining=0;ClearPerfectDodgeTrail();
            PlanarVelocity=Vector3.zero;LocalMotion=Vector2.zero;MoveBlend=0;Sprinting=false;TurnLean=0;hurtUntil=0;Begin(FighterAction.Free,0);
            combatImpulse=rushVelocity=Vector3.zero;
            recoveryDelay=0;perfectDodgeAwarded=dodgeEnergyAwarded=false;lastStandSpent=false;chargeTime=0;
            if(this==game.Player && game.Hud)game.Hud.ResetDamageFeedback();
            transform.rotation=Quaternion.identity;
            animationRig.ResetSwordPresentation();
        }

        public override TrialActorState CaptureNetwork(int id)
        {var state=base.CaptureNetwork(id);CaptureSpells(ref state);state.comboGrace=Mathf.Max(0,chainUntil-Time.time);state.comboHeavy=chainHeavy;state.weakHeavy=WeakHeavy;state.weaveGrace=Mathf.Max(0,weaveUntil-Time.time);state.weaveFrom=(byte)weaveFrom;state.directionalArt=(byte)directionalArt;state.weaveHeavy=weaveHeavy;state.guardComboDelay=weavePending?Mathf.Max(.001f,GuardComboWindup-weaveAge):0;state.orbitSwordTime=RecallFlight!=null?TrialParryFlight.Duration(TrialCombatCue.SpiralSword,1)-RecallFlight.age:0;state.orbitSwordPosition=OrbitSwordPosition;state.swordReturnOrigin=swordReturnOrigin;state.swordLanding=swordLanded?swordLandingAge+.001f:0;state.landingSakuraFlow=landingSakuraFlow;state.airVolleyDescending=AirVolleyDescending;state.swordCharge=SwordCharge;state.dragonLanded=dodgeDragonLanded;state.parryReady=Mathf.Max(0,parryReadyUntil-Time.time);state.dodgeFollowup=Mathf.Max(0,parryDodgeUntil-Time.time);state.dodgeDirection=dodgeDirection;CaptureRoguelike(ref state);state.flasks=(byte)Flasks;state.kills=Kills;state.deaths=Deaths;state.protection=Mathf.Max(0,protectedUntil-Time.time);state.boon=Boon;state.offerA=OfferA;state.offerB=OfferB;state.offerC=OfferC;return state;}
        public override void ApplyNetwork(TrialActorState state,float dt)
        {
            bool respawned=!Alive && state.health>0;
            if(mirrorBlink!=state.mirrorBlink)transform.position=state.position;
            Vector3 before=transform.position;
            base.ApplyNetwork(state,dt);
            if(IsSakuraThrust && Progress<.5f && (Action==FighterAction.Light || Action==FighterAction.Heavy))TraceSakura(before);
            Flasks=state.flasks;Sprinting=state.movement>1.1f;Kills=state.kills;Deaths=state.deaths;protectedUntil=Time.time+state.protection;
            ApplySpells(state);
            dodgeDirection=state.dodgeDirection;swordLanded=state.swordLanding>0;swordLandingAge=Mathf.Max(0,state.swordLanding-.001f);landingSakuraFlow=state.landingSakuraFlow;replicaVolleyDescending=state.airVolleyDescending;
            chainUntil=state.comboGrace>0?Time.time+state.comboGrace:0;chainHeavy=state.comboHeavy;WeakHeavy=state.weakHeavy;chainCount=state.combo;
            weaveUntil=state.weaveGrace>0?Time.time+state.weaveGrace:0;weaveFrom=state.weaveFrom;directionalArt=state.directionalArt;weaveHeavy=state.weaveHeavy;weavePending=state.guardComboDelay>0;weaveAge=GuardComboWindup-state.guardComboDelay;
            replicaSwordUntil=state.orbitSwordTime>0?Time.time+state.orbitSwordTime:0;replicaSwordPosition=state.orbitSwordPosition;swordReturnOrigin=state.swordReturnOrigin;
            dragonPower=state.swordCharge;dodgeDragonLanded=state.dragonLanded;parryReadyUntil=Time.time+state.parryReady;parryDodgeUntil=Time.time+state.dodgeFollowup;
            ApplyRoguelike(state);
            if(respawned)animationRig.ResetSwordPresentation();
            bool wasChoosing=ChoosingBoon;Boon=state.boon;OfferA=state.offerA;OfferB=state.offerB;OfferC=state.offerC;
            if(wasChoosing && !ChoosingBoon && this==game.Player)game.FinishBoonChoice();
            if((Combo==9 || Combo==10) && (Action==FighterAction.Light || Action==FighterAction.Heavy) && Progress<.6f && Time.unscaledTime>=nextGhostAt){game.Effects.Afterimage(this);nextGhostAt=Time.unscaledTime+(Application.isMobilePlatform?.14f:.10f);}
        }
    }
}
