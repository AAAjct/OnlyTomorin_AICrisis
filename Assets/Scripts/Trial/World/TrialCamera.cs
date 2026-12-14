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
        float yawVelocity;
        bool closeLock, closeCombatFrame;
        Camera view;
        float currentDistance=IdleDistance;
        float pulse;
        float clashUntil,recoilStart=-1,recoilStrength;
        public void CutRecoil(float strength)
        {
            if(InkMainMenu.ReducedMotion)return;
            recoilStart=Time.unscaledTime;recoilStrength=strength;
            Kick(strength*.31f);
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
        Quaternion waterCorrection=Quaternion.identity;
        float waterDistanceOffset;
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
            sealed class Data { public RendererListHandle playerDepth,playerColor,actors; }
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
                data.playerDepth=List(tags,LocalPlayerLayer,depth);
                data.playerColor=List(forward,LocalPlayerLayer,color);
                data.actors=List(tags,TrialFighter.ActorLayer,stencil);
                builder.UseRendererList(data.playerDepth);
                builder.UseRendererList(data.playerColor);
                builder.UseRendererList(data.actors);
                builder.SetRenderAttachment(resources.activeColorTexture,0,AccessFlags.ReadWrite);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture,AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (Data d,RasterGraphContext ctx)=>
                {
                    ctx.cmd.DrawRendererList(d.playerDepth);
                    ctx.cmd.DrawRendererList(d.playerColor);
                    ctx.cmd.DrawRendererList(d.actors);
                });
            }
        }

        void SetReveal(ScriptableRenderContext context,Camera camera)
        {
            if(camera!=view || !player || (Frozen && inTown))return;
            var renderer=view.GetUniversalAdditionalCameraData().scriptableRenderer;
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
            actorVisibility=new ActorVisibility();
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
        public void Look(Vector2 input)
        {
            if(!Frozen && !player.Locked){yaw+=input.x;pitch=Mathf.Clamp(pitch-input.y,-12,60);}
        }
        public void Snap(bool resetPitch=false)
        {
            if(!player)return;
            if(resetPitch)pitch=inTown && WaterBoss && WaterBoss.isActiveAndEnabled?1:inTown?10:15;
            trackedLock=null;framedOpponent=null;frameUntil=0;lockVelocity=Vector3.zero;yawVelocity=0;closeLock=false;
            yaw=player.transform.eulerAngles.y;
            distanceVelocity=heightVelocity=fovVelocity=0;
            moveBlend=sprintBlend=moveVelocity=sprintVelocity=0;
            orbitYaw=yaw;orbitPitch=pitch;
            currentDistance=IdleDistance;
            baseFov=60;
            focusHeight=IdleHeight;
            focus=player.transform.position+Vector3.up*focusHeight;
            Place(1,true);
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
            if(player.Locked)
            {
                Vector3 rawOffset=player.LockTarget.transform.position-player.transform.position;
                // Follow the fight on the ground; an aerial animation must not lift the camera boom.
                rawOffset.y=Mathf.Clamp(rawOffset.y,-.4f,.6f);
                if(inTown && player.LockTarget is TrialEnemy diving && diving.Boss && diving.Boss.Diving)
                    rawOffset.y=0;
                if(trackedLock!=player.LockTarget)
                {trackedLock=player.LockTarget;lockOffset=rawOffset;lockVelocity=Vector3.zero;yawVelocity=0;closeLock=false;}
                lockOffset=Vector3.SmoothDamp(lockOffset,rawOffset,ref lockVelocity,.16f,45,dt);
                Vector3 delta=Vector3.ProjectOnPlane(lockOffset,Vector3.up);
                float rawDistance=Vector3.ProjectOnPlane(rawOffset,Vector3.up).magnitude;
                // Hysteresis avoids alternating bearings when a dash passes through the player.
                closeLock=rawDistance<(closeLock?2.6f:1.8f);
                if(!closeLock && delta.sqrMagnitude>3.24f)
                {
                    float bearing=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
                    if(Mathf.Abs(Mathf.DeltaAngle(yaw,bearing))>.8f)
                    {
                        float next=Mathf.SmoothDampAngle(yaw,bearing,ref yawVelocity,.24f,110,dt);
                        yaw=Mathf.MoveTowardsAngle(yaw,next,110*dt);
                    }
                    else yawVelocity=0;
                }
                else yawVelocity=0;
                pitch=Mathf.Lerp(pitch,Mathf.Lerp(27,16,Mathf.InverseLerp(1.8f,7,rawDistance)),1-Mathf.Exp(-6*dt));
                if(player.LockTarget is TrialEnemy giant && giant.Champion && giant.Champion.IsRemnant)desiredFocus.y+=.85f;
                if(inTown && player.LockTarget is TrialEnemy fish && fish.Boss && !InkMainMenu.ReducedMotion &&
                    fish.Boss.Skill is DeepFishSkill.Capsize or DeepFishSkill.Enrage or DeepFishSkill.Breach or DeepFishSkill.BellySlam)
                    pitch=Mathf.Lerp(pitch,36,1-Mathf.Exp(-9*dt));
                if(inTown && closeLock && !InkMainMenu.ReducedMotion)
                    pitch=Mathf.Lerp(pitch,39,1-Mathf.Exp(-10*dt));
                desiredFocus+=lockOffset*.11f*Mathf.Clamp01(1-delta.magnitude/15);
            }
            else {trackedLock=null;lockVelocity=Vector3.zero;yawVelocity=0;closeLock=false;}
            float follow=1-Mathf.Exp(-12*dt);
            float planarFollow=player.Locked?follow:1-Mathf.Exp(-(inTown?20:40)*dt);
            focus.x=Mathf.Lerp(focus.x,desiredFocus.x,planarFollow);
            focus.z=Mathf.Lerp(focus.z,desiredFocus.z,planarFollow);
            focus.y=Mathf.Lerp(focus.y,desiredFocus.y,follow);
            Place(dt);
        }
        void Place(float dt,bool snap=false)
        {
            // Look input continues in real time during hit stop.
            float realDt=Mathf.Max(dt,Time.unscaledDeltaTime);
            float response=inTown?1-Mathf.Exp(-90*realDt):1;
            orbitYaw=Mathf.LerpAngle(orbitYaw,yaw,response);
            orbitPitch=Mathf.Lerp(orbitPitch,pitch,response);
            Quaternion rotation=Quaternion.Euler(orbitPitch,orbitYaw,0);
            Vector3 boom=rotation*Vector3.back;
            bool bossLocked=player.LockTarget is TrialEnemy enemy && enemy.IsBoss;
            float targetDistance=player.Locked?(bossLocked?7.4f:5.2f):Mathf.Lerp(IdleDistance,4.20f,moveBlend)+.65f*sprintBlend;
            if(inTown && player.LockTarget is TrialEnemy fish && fish.Boss)
                targetDistance=fish.Boss.Diving?12:10.8f;
            if(bossLocked && player.LockTarget is TrialEnemy terrace && terrace.Champion && terrace.Champion.TerraceDuel)
                targetDistance=6.8f;
            if(player.Locked && player.LockTarget is TrialEnemy giant && giant.Champion && giant.Champion.IsRemnant)targetDistance=8.6f;
            if(closeCombatFrame && framedOpponent && !InkMainMenu.ReducedMotion && Time.unscaledTime<frameUntil)
                targetDistance-=1.35f*frameStrength*Mathf.Sin(Mathf.Clamp01((frameUntil-Time.unscaledTime)/.9f)*Mathf.PI);
            currentDistance=Mathf.SmoothDamp(currentDistance,targetDistance,ref distanceVelocity,player.Locked?.2f:FollowTime,Mathf.Infinity,dt);
            pulse=Mathf.MoveTowards(pulse,0,Time.unscaledDeltaTime*24);
            float targetFov=player.Locked?(player.Sprinting?66:bossLocked?64:60):60+6*sprintBlend;
            baseFov=Mathf.SmoothDamp(baseFov,targetFov,ref fovVelocity,FollowTime,Mathf.Infinity,dt);
            pulseFov=Mathf.Lerp(pulseFov,pulse,1-Mathf.Exp(-12*Time.unscaledDeltaTime));
            float age=Time.unscaledTime-recoilStart;
            float recoil=InkMainMenu.ReducedMotion || age>.4f?0:recoilStrength*Mathf.Exp(-age*14)*Mathf.Cos(age*27);
            if(!player.Locked)recoil=0;
            view.fieldOfView=baseFov+(player.Locked?pulseFov:0)-3.8f*recoil;
            shake=Mathf.MoveTowards(shake,0,dt*1.7f);
            float clash=Mathf.Clamp01((clashUntil-Time.unscaledTime)/.22f);
            // Bound follow lag and combat framing by the space available inside the view.
            var feet=player.transform.position;
            var center=feet+Vector3.up*.94f;
            float distance=Mathf.Max(2.8f,currentDistance-.14f*recoil);
            float halfFov=view.fieldOfView*.5f*Mathf.Deg2Rad;
            float safeOffset=Mathf.Max(0,distance*Mathf.Sin(halfFov*.88f)-1.05f);
            var aim=center+Vector3.ClampMagnitude(focus-center,safeOffset);
            Vector3 point=aim+boom*distance+rotation*Vector3.right*(player.Locked?(inTown?1.22f:.76f):0);
            if(player.Locked)point+=new Vector3(Mathf.Sin(Time.unscaledTime*89),Mathf.Sin(Time.unscaledTime*103),0)*shake*.11f;
            if(player.Locked)point+=rotation*new Vector3(Mathf.Sin(Time.unscaledTime*171)*.065f,Mathf.Sin(Time.unscaledTime*137)*.025f,0)*clash*clash;

            point.y=Mathf.Max(point.y,feet.y+.32f);
            // Blend only the obstruction correction so free look stays responsive.
            Vector3 arm=point-aim;
            Vector3 safeArm=WaterBoss && WaterBoss.isActiveAndEnabled
                ?WaterBoss.KeepCameraOutside(aim,point)-aim:arm;
            // Free look can shorten the boom, but the boss cannot steer it.
            var correction=player.Locked?Quaternion.FromToRotation(arm,safeArm):Quaternion.identity;
            float step=Mathf.Min(realDt,1f/30);
            float offset=safeArm.magnitude-arm.magnitude;
            if(!player.Locked)offset=Mathf.Min(0,offset);
            waterCorrection=snap?correction:Quaternion.RotateTowards(waterCorrection,correction,210*step);
            waterDistanceOffset=snap?offset:Mathf.MoveTowards(waterDistanceOffset,offset,16*step);
            point=aim+waterCorrection*arm.normalized*Mathf.Max(1.5f,arm.magnitude+waterDistanceOffset);
            point.y=Mathf.Max(point.y,feet.y+.32f);
            transform.SetPositionAndRotation(point,Quaternion.LookRotation(aim-point));
        }
    }
}
