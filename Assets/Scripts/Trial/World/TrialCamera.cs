using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RendererUtils;

namespace TomorinTrial
{
    [DefaultExecutionOrder(100)]
    public sealed class TrialCamera : MonoBehaviour
    {
        internal TrialBossRig WaterBoss;
        TrialPlayer player;
        const float IdleDistance=3.65f, IdleHeight=1.34f;
        const float FollowTime=.105f;
        const float GaitTime=.28f;
        float moveBlend,sprintBlend,moveVelocity,sprintVelocity;
        float yaw,pitch=12,shake;
        float distanceVelocity,heightVelocity,fovVelocity;
        float focusHeight,baseFov=60,pulseFov;
        Vector3 focus;
        TrialFighter trackedLock;
        Vector3 lockOffset,lockVelocity;
        float yawVelocity,airTilt,airPullback,exchangeBlend;
        bool closeLock, closeCombatFrame;
        Camera view;
        float currentDistance=IdleDistance;
        float freeZoom,lockZoom;
        float knifePullback;
        readonly System.Collections.Generic.List<Vector3> knifePoints=new(9);
        internal void FrameKnife(Vector3 point)
        {
            if(!Frozen)knifePoints.Add(point);
        }
        internal void Zoom(float scroll)
        {
            if(scroll==0)return;
            ref float offset=ref (player.Locked?ref lockZoom:ref freeZoom);
            float baseline=player.Locked?(inTown?5.2f:7.4f):3.2f;
            offset=Mathf.Clamp(offset-Mathf.Sign(scroll)*.45f,2-baseline,9-baseline);
        }
        float pulse;
        float clashUntil,parryUntil,parryDuration;
        internal void ParryImpact(bool quick)
        {
            if(InkMainMenu.ReducedMotion)return;
            parryDuration=quick?.112f:.16f;
            parryUntil=Time.unscaledTime+parryDuration;
            Pulse(quick?1.8f:3);
        }
        public void SetBladeRefraction(bool active)
        {
            view.GetUniversalAdditionalCameraData().requiresColorOption=active?CameraOverrideOption.On:CameraOverrideOption.UsePipelineSettings;
        }
        public void BladeClash(){if(InkMainMenu.ReducedMotion)return;clashUntil=Time.unscaledTime+.22f;Kick(.65f);Pulse(6);}
        TrialFighter framedOpponent;
        float frameUntil,frameStrength;
        public void CombatFrame(TrialFighter opponent,float seconds,float strength,bool close=false)
        {if(InkMainMenu.ReducedMotion || !opponent || !player.Locked || player.LockTarget!=opponent)return;framedOpponent=opponent;frameUntil=Time.unscaledTime+Mathf.Min(seconds,.9f);frameStrength=Mathf.Clamp01(strength);closeCombatFrame=close;}
        public void Pulse(float amount){if(InkMainMenu.ReducedMotion)return;pulse=Mathf.Max(pulse,amount);}
        public bool Frozen { get; set; }
        bool inTown;
        static readonly int TownPlayer=Shader.PropertyToID("_TownPlayer");
        UniversalRenderer primedRenderer;
        DepthPrimingMode previousPriming;
        const uint LocalPlayerLayer=1u<<6;
        float orbitYaw,orbitPitch;
        // Keep forward input on the original approach line as the duel camera swings aside.
        internal Vector3 MovementForward=>player.Locked && player.LockTarget is TrialEnemy {HumanPhase:true}
            ?Quaternion.Euler(0,orbitYaw,0)*Vector3.forward:transform.forward;
        Vector3 fishOffset;
        float overhead,overheadVelocity;
        float shoulderOffset,lockLift,downBlend,duelOrbit,duelVelocity,stepLead,shoulderAngle;
        internal float DuelCloseUp {get;private set;}
        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering+=SetReveal;
            RenderPipelineManager.endCameraRendering+=RestoreVisibility;
        }
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering-=SetReveal;
            RenderPipelineManager.endCameraRendering-=RestoreVisibility;
            RestoreVisibility(default,view);
            Shader.SetGlobalVector(TownPlayer,Vector4.zero);
        }

        void RestoreVisibility(ScriptableRenderContext context,Camera camera)
        {
            if(camera!=view)return;
            if(primedRenderer!=null)
            {
                primedRenderer.depthPrimingMode=previousPriming;
                primedRenderer=null;
            }
            Shader.SetGlobalVector(TownPlayer,Vector4.zero);
        }

        ActorVisibility actorVisibility;
        sealed class ActorVisibility : ScriptableRenderPass
        {
            public bool redrawPlayer;
            sealed class Data { public RendererListHandle playerDepth,playerColor,actors,localMask; }
            static readonly ShaderTagId[] tags={new("DepthOnly"),new("UniversalForward"),new("UniversalForwardOnly"),new("SRPDefaultUnlit")};
            static readonly ShaderTagId[] forward={new("UniversalForward"),new("UniversalForwardOnly"),new("SRPDefaultUnlit")};
            public ActorVisibility(){renderPassEvent=RenderPassEvent.AfterRenderingOpaques;}

            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
            {
                var resources=frame.Get<UniversalResourceData>();
                var camera=frame.Get<UniversalCameraData>().camera;
                var blend=BlendState.defaultValue;
                blend.blendState0=new RenderTargetBlendState((ColorWriteMask)0);
                var rendering=frame.Get<UniversalRenderingData>();
                // Seed only the local model's pixels with its own depth, then resolve self-occlusion
                // with the original materials. Leave the rest of the scene depth intact for effects.
                var depth=new RenderStateBlock(RenderStateMask.Depth|RenderStateMask.Blend)
                {
                    depthState=new DepthState(true,CompareFunction.Always),blendState=blend
                };
                var color=new RenderStateBlock(RenderStateMask.Depth)
                {
                    depthState=new DepthState(true,CompareFunction.LessEqual)
                };
                var stencil=new RenderStateBlock(RenderStateMask.Stencil|RenderStateMask.Depth|RenderStateMask.Blend)
                {
                    stencilReference=8,
                    stencilState=new StencilState(true,8,8,CompareFunction.Always,StencilOp.Replace),
                    depthState=new DepthState(false,CompareFunction.Equal),
                    blendState=blend
                };
                RendererListHandle List(ShaderTagId[] passes,uint mask,RenderStateBlock state)
                {
                    return graph.CreateRendererList(new RendererListDesc(passes,rendering.cullResults,camera)
                    {
                        renderingLayerMask=mask,renderQueueRange=RenderQueueRange.opaque,
                        rendererConfiguration=rendering.perObjectData,
                        sortingCriteria=SortingCriteria.CommonOpaque,stateBlock=state
                    });
                }
                using var builder=graph.AddRasterRenderPass<Data>("Player visibility and blade silhouettes",out var data);
                data.playerDepth=data.playerColor=default;
                if(redrawPlayer)
                {
                    data.playerDepth=List(tags,LocalPlayerLayer,depth);
                    data.playerColor=List(forward,LocalPlayerLayer,color);
                    builder.UseRendererList(data.playerDepth);
                    builder.UseRendererList(data.playerColor);
                }
                data.actors=List(tags,TrialFighter.ActorLayer|LocalPlayerLayer,stencil);
                builder.UseRendererList(data.actors);
                // Bit 4 isolates the local silhouette from the shared actor mask (8).
                stencil.stencilReference=4;
                stencil.stencilState=new StencilState(true,4,4,CompareFunction.Always,StencilOp.Replace);
                data.localMask=List(tags,LocalPlayerLayer,stencil);
                builder.UseRendererList(data.localMask);
                builder.SetRenderAttachment(resources.activeColorTexture,0,AccessFlags.ReadWrite);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture,AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (Data d,RasterGraphContext ctx)=>
                {
                    if(d.playerDepth.IsValid())
                    {
                        ctx.cmd.DrawRendererList(d.playerDepth);
                        ctx.cmd.DrawRendererList(d.playerColor);
                    }
                    ctx.cmd.DrawRendererList(d.actors);
                    ctx.cmd.DrawRendererList(d.localMask);
                });
            }
        }

        void SetReveal(ScriptableRenderContext context,Camera camera)
        {
            if(camera!=view || !player || (Frozen && inTown))return;
            var renderer=view.GetUniversalAdditionalCameraData().scriptableRenderer;
            // Human phases disable the fish rig but keep the boss object active.
            actorVisibility??=new ActorVisibility();
            actorVisibility.redrawPlayer=!(WaterBoss && WaterBoss.gameObject.activeInHierarchy);
            renderer.EnqueuePass(actorVisibility);
            // Reject covered fragments before evaluating the market's wet surfaces and lantern lights.
            if(inTown && !Application.isMobilePlatform && renderer is UniversalRenderer urp)
            {
                primedRenderer=urp;
                previousPriming=urp.depthPrimingMode;
                urp.depthPrimingMode=DepthPrimingMode.Forced;
            }
            if(!Frozen)
            {
                var feet=player.transform.position;
                Shader.SetGlobalVector(TownPlayer,new Vector4(feet.x,feet.y,feet.z,1));
            }
        }

        public void Initialize(TrialPlayer target,bool town=false)
        {
            inTown=town;player=target;view=GetComponent<Camera>();view.fieldOfView=58;view.nearClipPlane=.1f;view.farClipPlane=180;
            foreach(var part in player.GetComponentsInChildren<Renderer>(true))
                if(part is MeshRenderer or SkinnedMeshRenderer)part.renderingLayerMask|=LocalPlayerLayer;
            view.clearFlags=CameraClearFlags.Skybox;view.backgroundColor=new Color(.06f,.10f,.13f);
            var data=view.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            TrialGraphicsBudget.ApplyCamera(view);
            if(!inTown)
            {
                var lightObject=new GameObject("Character rim light");lightObject.transform.SetParent(transform,false);lightObject.transform.localPosition=new Vector3(-1,1,1);
                var light=lightObject.AddComponent<Light>();light.type=LightType.Point;light.color=new Color(.73f,.84f,1);light.intensity=2.8f;light.range=8;
            }
            Snap();
        }
        public Camera View => view;
        internal int InspectFrame=-1;
        float airLookUntil;
        public void Look(Vector2 input)
        {
            if(Frozen)return;
            if(player.Locked && player.Action==FighterAction.Light && player.Combo==TrialPlayer.AirPierce && input.sqrMagnitude>.0001f)
                airLookUntil=Time.unscaledTime+.25f;
            if(!player.Locked || InspectFrame==Time.frameCount || Time.unscaledTime<airLookUntil)
            {yaw+=input.x;pitch=Mathf.Clamp(pitch-input.y,-12,60);}
        }
        internal void QuickTurn(float step)
        {
            yaw+=step;
            orbitYaw+=step;
        }

        public void Snap(bool resetPitch=false)
        {
            if(!player)return;
            if(resetPitch)pitch=inTown && WaterBoss && WaterBoss.isActiveAndEnabled?1:inTown?10:15;
            trackedLock=null;framedOpponent=null;frameUntil=0;lockVelocity=Vector3.zero;yawVelocity=0;closeLock=false;
            yaw=player.transform.eulerAngles.y;
            distanceVelocity=heightVelocity=fovVelocity=0;
            moveBlend=sprintBlend=moveVelocity=sprintVelocity=0;
            orbitYaw=yaw;orbitPitch=pitch;airTilt=airPullback=exchangeBlend=duelOrbit=duelVelocity=stepLead=shoulderAngle=DuelCloseUp=0;airLookUntil=0;
            fishOffset=Vector3.zero;overhead=overheadVelocity=knifePullback=0;
            knifePoints.Clear();
            currentDistance=IdleDistance;lockLift=downBlend=shoulderOffset=0;
            baseFov=60;
            focusHeight=IdleHeight;
            focus=player.transform.position+Vector3.up*focusHeight;
            Place(1);
        }
        public void Kick(float strength){if(InkMainMenu.ReducedMotion)return;shake=Mathf.Max(shake,strength);}
        void LateUpdate()
        {
            if(!player || Frozen)return;
            float dt=Time.deltaTime;
            if(dt<=0)return;
            float move=Mathf.Clamp01(player.MoveBlend);
            moveBlend=Mathf.SmoothDamp(moveBlend,move,ref moveVelocity,GaitTime,Mathf.Infinity,dt);
            sprintBlend=Mathf.SmoothDamp(sprintBlend,player.Sprinting?move:0,ref sprintVelocity,GaitTime,Mathf.Infinity,dt);
            float height=player.Locked?1.05f:Mathf.Lerp(IdleHeight,1.68f,moveBlend)+.44f*sprintBlend;
            if(inTown)height=Mathf.Lerp(1.17f,1.43f,moveBlend);
            float previousHeight=focusHeight;
            focusHeight=Mathf.SmoothDamp(focusHeight,height,ref heightVelocity,FollowTime,Mathf.Infinity,dt);
            focus.y+=focusHeight-previousHeight;
            Vector3 desiredFocus=player.transform.position+Vector3.up*focusHeight;
            if(!player.Locked || framedOpponent!=player.LockTarget)framedOpponent=null;
            if(framedOpponent && Time.unscaledTime<frameUntil)
            {
                // Brief framing preserves heading; it never takes input away.
                float cue=Mathf.Sin(Mathf.Clamp01((frameUntil-Time.unscaledTime)/.9f)*Mathf.PI)*frameStrength;
                Vector3 framedOffset=framedOpponent.transform.position-player.transform.position;
                framedOffset.y=Mathf.Clamp(framedOffset.y,-.4f,.6f);
                desiredFocus=Vector3.Lerp(desiredFocus,player.transform.position+framedOffset*.5f+Vector3.up*1.2f,
                    (closeCombatFrame?.60f:.30f)*cue);
                if(!closeCombatFrame)pulse=Mathf.Max(pulse,cue*4);
            }
            float targetTilt=0,pullback=0;
            DuelCloseUp=0;
            if(player.Locked && InspectFrame!=Time.frameCount && Time.unscaledTime>=airLookUntil)
            {
                Vector3 rawOffset=player.LockTarget.transform.position-player.transform.position;
                bool fastLock=player.LockTarget is TrialEnemy boss && boss.IsBoss && !InkMainMenu.ReducedMotion;
                float rawDistance=Vector3.ProjectOnPlane(rawOffset,Vector3.up).magnitude;
                bool human=player.LockTarget is TrialEnemy {HumanPhase:true};
                if(human)
                    DuelCloseUp=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.6f,1.05f,rawOffset.magnitude));
                if(fastLock)
                {
                    // The fish jumps visually while its actor can remain underwater.
                    float lift=!human && WaterBoss && WaterBoss.isActiveAndEnabled && WaterBoss.transform==player.LockTarget.transform
                        ?WaterBoss.WaterLift:rawOffset.y;
                    // Keep the hilt and tip framed at the top of a jumping cut.
                    float rise=Mathf.Max(0,lift-(human?.1f:.6f));
                    pullback=Mathf.Min(3.4f,rise*(human?1.18f:.9f));
                    targetTilt=Mathf.Min(22,Mathf.Atan2(rise,currentDistance+rawDistance)*Mathf.Rad2Deg*(human?.62f:.75f));
                }
                // Follow the fight on the ground; an aerial animation must not lift the camera boom.
                rawOffset.y=Mathf.Clamp(rawOffset.y,-.4f,.6f);
                if(inTown && player.LockTarget is TrialEnemy diving && diving.Boss && diving.Boss.Diving)
                    rawOffset.y=0;
                if(trackedLock!=player.LockTarget)
                {trackedLock=player.LockTarget;lockOffset=rawOffset;lockVelocity=Vector3.zero;yawVelocity=0;closeLock=false;}
                lockOffset=Vector3.SmoothDamp(lockOffset,rawOffset,ref lockVelocity,.16f,45,dt);
                bool quayLock=inTown && player.LockTarget is TrialEnemy target && target.Boss;
                Vector3 delta=Vector3.ProjectOnPlane(fastLock && !quayLock?rawOffset:lockOffset,Vector3.up);
                // Hysteresis avoids alternating bearings when a dash passes through the player.
                closeLock=quayLock?rawDistance<(closeLock?.84f:.58f) || delta.sqrMagnitude<.36f:
                    rawDistance<(fastLock?(closeLock?1.2f:.8f):(closeLock?2.6f:1.8f));
                if(!closeLock && (quayLock || fastLock || delta.sqrMagnitude>3.24f))
                {
                    float bearing=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
                    if(Mathf.Abs(Mathf.DeltaAngle(yaw,bearing))>.8f)
                    {
                        float speed=quayLock?(fastLock?300:165):fastLock?420:110;
                        if(quayLock && yawVelocity*Mathf.DeltaAngle(yaw,bearing)<0)yawVelocity=0;
                        float next=Mathf.SmoothDampAngle(yaw,bearing,ref yawVelocity,fastLock?.095f:.24f,speed,dt);
                        yaw=Mathf.MoveTowardsAngle(yaw,next,speed*dt);
                    }
                    else yawVelocity=0;
                }
                else yawVelocity=0;
                float combatPitch=Mathf.Lerp(human?24:27,16,Mathf.InverseLerp(1.8f,7,rawDistance));
                if(human && fastLock)
                {
                    // Ease over the shoulder as the blades meet. Keep the approach line for input.
                    float close=Mathf.SmoothStep(0,1,Mathf.InverseLerp(4.5f,2,rawDistance));
                    float grounded=Mathf.InverseLerp(1.55f,.25f,pullback);
                    exchangeBlend=Mathf.Lerp(exchangeBlend,close*grounded,1-Mathf.Exp(-7*dt));
                    // Raise the view before a rush reaches the player's hat.
                    float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(6,2.4f,rawDistance));
                    bool axe=player.LockTarget is TrialEnemy {QuayPhase:2};
                    combatPitch=7+grounded*(11+(axe?25:21)*lift+9*DuelCloseUp);
                }
                else if(!human && inTown && WaterBoss && WaterBoss.isActiveAndEnabled)combatPitch=4;
                if(!fastLock)combatPitch=Mathf.Lerp(combatPitch,human?34:16,DuelCloseUp);
                pitch=Mathf.Lerp(pitch,combatPitch,1-Mathf.Exp(-(human && fastLock?9:6)*dt));
                if(player.LockTarget is TrialEnemy giant && giant.Champion && giant.Champion.IsRemnant)desiredFocus.y+=.85f;
                float framing=human?.38f:.11f;
                desiredFocus+=lockOffset*framing*Mathf.Clamp01(1-delta.magnitude/15);
            }
            else {trackedLock=null;lockVelocity=Vector3.zero;yawVelocity=0;closeLock=false;}
            airTilt=Mathf.Lerp(airTilt,targetTilt,1-Mathf.Exp(-14*dt));
            airPullback=Mathf.Lerp(airPullback,pullback,1-Mathf.Exp(-(pullback>airPullback?16:6)*dt));
            float follow=1-Mathf.Exp(-12*dt);
            float planarFollow=player.Locked?follow:1-Mathf.Exp(-(inTown?20:40)*dt);
            focus.x=Mathf.Lerp(focus.x,desiredFocus.x,planarFollow);
            focus.z=Mathf.Lerp(focus.z,desiredFocus.z,planarFollow);
            focus.y=Mathf.Lerp(focus.y,desiredFocus.y,follow);
            Place(dt);
        }
        void Place(float dt)
        {
            // Look input continues in real time during hit stop.
            float realDt=Mathf.Max(dt,Time.unscaledDeltaTime);
            bool quay=!TrialNetworkManager.SessionActive && inTown && WaterBoss && WaterBoss.isActiveAndEnabled;
            float response=inTown?1-Mathf.Exp(-(quay?32:90)*realDt):1;
            float previousHeading=orbitYaw+duelOrbit-shoulderAngle;
            orbitYaw=Mathf.LerpAngle(orbitYaw,yaw,response);
            orbitPitch=Mathf.Lerp(orbitPitch,pitch,response);
            float fall=WaterBoss && WaterBoss.isActiveAndEnabled && !InkMainMenu.ReducedMotion?WaterBoss.FallFrame:0;
            bool duel=player.Locked && player.LockTarget is TrialEnemy rival && rival.HumanPhase;
            bool axe=duel && player.LockTarget is TrialEnemy {QuayPhase:2};
            Quaternion rotation=Quaternion.Euler(Mathf.Lerp(orbitPitch,Mathf.Max(orbitPitch,29),fall),orbitYaw,0);
            Vector3 boom=rotation*Vector3.back;
            bool bossLocked=player.LockTarget is TrialEnemy enemy && enemy.IsBoss;
            float targetDistance=player.Locked?(bossLocked?7.4f:5.2f):Mathf.Lerp(IdleDistance,4.20f,moveBlend)+.65f*sprintBlend;
            if(duel)targetDistance=InkMainMenu.ReducedMotion?4.85f:(axe?4.28f:4f)-.16f*exchangeBlend;
            if(inTown && player.LockTarget is TrialEnemy fish && fish.Boss && !fish.HumanPhase)
                targetDistance=fish.Boss.Diving?6.5f:5.2f;
            if(bossLocked && player.LockTarget is TrialEnemy terrace && terrace.Champion && terrace.Champion.TerraceDuel)
                targetDistance=6.8f;
            if(player.Locked && player.LockTarget is TrialEnemy giant && giant.Champion && giant.Champion.IsRemnant)targetDistance=8.6f;
            if(closeCombatFrame && framedOpponent && !InkMainMenu.ReducedMotion && Time.unscaledTime<frameUntil)
                targetDistance-=1.35f*frameStrength*Mathf.Sin(Mathf.Clamp01((frameUntil-Time.unscaledTime)/.9f)*Mathf.PI);
            bool solo=!TrialNetworkManager.SessionActive;
            if(solo)targetDistance=Mathf.Clamp(targetDistance+(player.Locked?lockZoom:freeZoom-.45f),2,9);
            float approach=quay && !InkMainMenu.ReducedMotion?WaterBoss.Approach:0;
            targetDistance=Mathf.Lerp(targetDistance-.5f*approach,8.5f,fall);
            currentDistance=Mathf.SmoothDamp(currentDistance,targetDistance,ref distanceVelocity,player.Locked?.2f:FollowTime,Mathf.Infinity,dt);
            pulse=Mathf.MoveTowards(pulse,0,Time.unscaledDeltaTime*24);
            float targetFov=player.Locked?(player.Sprinting?66:bossLocked?64:60):60+6*sprintBlend;
            if(duel && !InkMainMenu.ReducedMotion)targetFov=56+2*exchangeBlend;
            baseFov=Mathf.SmoothDamp(baseFov,targetFov,ref fovVelocity,FollowTime,Mathf.Infinity,dt);
            pulseFov=Mathf.Lerp(pulseFov,pulse,1-Mathf.Exp(-12*Time.unscaledDeltaTime));
            view.fieldOfView=baseFov+(player.Locked || quay?pulseFov:0)+3*approach;
            shake=Mathf.MoveTowards(shake,0,dt*1.7f);
            float clash=Mathf.Clamp01((clashUntil-Time.unscaledTime)/.22f);
            // Bound follow lag and combat framing by the space available inside the view.
            var feet=player.transform.position;
            var center=feet+Vector3.up*.94f;
            float distance=Mathf.Max(solo?2:2.8f,currentDistance)+airPullback;
            if(duel)distance=Mathf.Max(distance,Mathf.Lerp(2,5.25f,Mathf.Clamp01(airPullback/1.5f)));
            float halfFov=view.fieldOfView*.5f*Mathf.Deg2Rad;
            float safeOffset=Mathf.Max(0,distance*Mathf.Sin(halfFov*.88f)-1.05f);
            var aim=center+Vector3.ClampMagnitude(focus-center,safeOffset);
            lockLift=Mathf.Lerp(lockLift,quay && player.Locked?WaterBoss.Growth:0,1-Mathf.Exp(-8*dt));
            downBlend=Mathf.Lerp(downBlend,quay && player.Down?1:0,1-Mathf.Exp(-8*dt));
            aim.y=Mathf.Lerp(aim.y+.75f*lockLift,feet.y+.5f,downBlend);
            // Leave space beneath the boss bar for an upturned sword on the return cut.
            if(duel && !InkMainMenu.ReducedMotion)aim.y+=.08f*exchangeBlend*Mathf.Clamp01((distance-2)/1.7f);
            if(fall>0)aim+=Vector3.ClampMagnitude(WaterBoss.transform.position+Vector3.up-aim,5)*(.55f*fall);
            // Clear the brim of the player's hat when the opponent steps inside sword range.
            float shoulder=duel?.55f:inTown?.88f:.76f;
            if(duel && !InkMainMenu.ReducedMotion)
            {
                float inside=Mathf.InverseLerp(2.8f,1.05f,Vector3.Distance(feet,player.LockTarget.transform.position));
                shoulder=Mathf.Lerp(1.08f,.82f,exchangeBlend)+inside*(.36f+1.75f*Mathf.Clamp01(airPullback));
            }
            shoulderOffset=Mathf.Lerp(shoulderOffset,player.Locked?shoulder:quay?.46f:0,1-Mathf.Exp(-12*dt));
            var offset=boom*distance+rotation*Vector3.right*shoulderOffset;
            // Keep both hands clear of the hat. Orbit the view without steering locked movement.
            float sideAngle=0;
            // Take the angle during the sidestep, before the return cut crosses the player.
            float crossing=duel && !InkMainMenu.ReducedMotion && player.LockTarget is TrialEnemy stepping?stepping.LockStepSide:0;
            stepLead=Mathf.Lerp(stepLead,crossing*8,1-Mathf.Exp(-12*dt));
            shoulderAngle=duel?Mathf.Atan2(shoulderOffset,distance*Mathf.Cos(orbitPitch*Mathf.Deg2Rad))*Mathf.Rad2Deg:0;
            if(duel && InspectFrame!=Time.frameCount && Time.unscaledTime>=airLookUntil)
            {
                var line=player.LockTarget.transform.position-feet;
                float lag=Mathf.DeltaAngle(orbitYaw,Mathf.Atan2(line.x,line.z)*Mathf.Rad2Deg);
                // Stay behind the player while leaving room beside the brim for the windup.
                float close=Mathf.SmoothStep(0,1,Mathf.InverseLerp(5.2f,2,line.magnitude));
                float lead=Mathf.Clamp(lag*.16f,-6,6);
                // Hand the lead back to the measured bearing as the opponent rounds the player.
                float step=stepLead*Mathf.InverseLerp(85,24,Mathf.Abs(lag));
                // Separate the windup from the brim at arm's length, then return behind the player.
                float melee=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.3f,1.05f,line.magnitude));
                float angle=axe?Mathf.Lerp(14,23,melee):Mathf.Lerp(15,25,melee);
                sideAngle=(shoulderAngle-angle+lead-step+lag)*close;
                if(InkMainMenu.ReducedMotion)
                    sideAngle=(shoulderAngle-Mathf.Lerp(12,axe?19:22,melee)+Mathf.Clamp(lag,-55,0)*.42f*DuelCloseUp+Mathf.Clamp(lag,-70,38)*Mathf.InverseLerp(135,75,Mathf.Abs(lag)))*DuelCloseUp;
            }
            // Smooth the final view heading, including changes in the shoulder offset.
            if(duel && !InkMainMenu.ReducedMotion)
            {
                float bearing=orbitYaw-shoulderAngle;
                float heading=Mathf.SmoothDampAngle(previousHeading,bearing+sideAngle,ref duelVelocity,.14f,248,dt);
                duelOrbit=Mathf.DeltaAngle(bearing,heading);
            }
            else
            {
                duelVelocity=0;
                float orbitStep=(InkMainMenu.ReducedMotion?90:210)*dt;
                duelOrbit=Mathf.MoveTowards(duelOrbit,Mathf.Lerp(duelOrbit,sideAngle,1-Mathf.Exp(-12*dt)),orbitStep);
            }
            if(Mathf.Abs(duelOrbit)>.01f)offset=Quaternion.AngleAxis(duelOrbit,Vector3.up)*offset;
            if(duel && !InkMainMenu.ReducedMotion)
            {
                // Share the frame during a fast retreat while the orbit catches up.
                var right=Vector3.Cross(offset,Vector3.up).normalized;
                float width=distance*Mathf.Tan(halfFov)*view.aspect;
                float lateral=Vector3.Dot(player.LockTarget.transform.position-aim,right);
                float shift=Mathf.Max(0,Mathf.Abs(lateral)-width*.46f);
                aim+=right*(Mathf.Sign(lateral)*Mathf.Min(width*.35f,shift*.62f));
            }
            // Orbit instead of zooming out when the fighters close to elbow distance.
            Vector3 point=aim+(duel && !InkMainMenu.ReducedMotion?offset.normalized*distance:offset);
            if(player.Locked || solo)point+=new Vector3(Mathf.Sin(Time.unscaledTime*89),Mathf.Sin(Time.unscaledTime*103),0)*shake*.045f;
            if(player.Locked || solo)point+=rotation*new Vector3(Mathf.Sin(Time.unscaledTime*171)*.065f,Mathf.Sin(Time.unscaledTime*137)*.025f,0)*clash*clash;

            point.y=Mathf.Lerp(point.y-.48f*lockLift,feet.y+1.6f,downBlend);
            point.y=Mathf.Max(point.y,feet.y+(quay?.78f:.32f));
            var look=Quaternion.LookRotation(aim-point)*Quaternion.Euler(-airTilt,0,0);
            if(quay)
            {
                var desired=point;
                var safe=WaterBoss.CameraClearance(aim,point);
                fishOffset=Vector3.Lerp(fishOffset,safe-point,1-Mathf.Exp(-12*realDt));
                point=WaterBoss.CameraClearance(aim,point+fishOffset);
                // When there is no room behind the player, pass above the hat without
                // changing yaw or letting the look vector reverse at the pivot.
                float gap=Vector3.ProjectOnPlane(point-center,Vector3.up).magnitude;
                float squeeze=Mathf.Clamp01(Vector3.ProjectOnPlane(point-desired,Vector3.up).magnitude);
                float close=squeeze*Mathf.SmoothStep(0,1,(3f-gap)/2.6f);
                overhead=Mathf.SmoothDamp(overhead,close,ref overheadVelocity,.10f,3.5f,realDt);
                float hat=squeeze*Mathf.SmoothStep(0,1,(1.55f-gap)/.95f);
                point.y=Mathf.Max(point.y,feet.y+.78f+Mathf.Max(2.65f*overhead,1.85f*hat));
                var angles=look.eulerAngles;
                look=Quaternion.Euler(Mathf.LerpAngle(angles.x,76,overhead),angles.y,0);
            }
            if(Time.unscaledTime<parryUntil)
            {
                // Apply after aiming so the camera does not track away the impact.
                float age=parryDuration-(parryUntil-Time.unscaledTime);
                float fade=1-age/parryDuration;
                float recoil=Mathf.Cos(age*72)*fade*fade;
                look*=Quaternion.Euler(-.95f*recoil,.52f*Mathf.Sin(age*91)*fade*fade,.34f*recoil);
            }
            // Fit the casting hand and all live blades along the final view axis, without steering input.
            if(knifePoints.Count>0 || knifePullback>0)
            {
                float required=0;
                if(knifePoints.Count>0)
                {
                    var inverse=Quaternion.Inverse(look);
                    float slope=Mathf.Tan(halfFov);
                    required=duel?Mathf.Max(0,5.65f-distance):0;
                    foreach(var knife in knifePoints)
                    {
                        var local=inverse*(knife-point);
                        if(!duel && local.z<=0)continue;
                        float depth=Mathf.Max((Mathf.Abs(local.x)+.35f)/(.83f*view.aspect),
                            (Mathf.Abs(local.y)+.35f)/.72f)/slope;
                        required=Mathf.Max(required,depth-local.z);
                    }
                    knifePoints.Clear();
                }
                required=Mathf.Min(required,4.5f);
                knifePullback=Mathf.MoveTowards(knifePullback,required,(required>knifePullback?14:4)*realDt);
                point-=look*Vector3.forward*knifePullback;
            }
            transform.SetPositionAndRotation(point,look);
        }
    }
}
