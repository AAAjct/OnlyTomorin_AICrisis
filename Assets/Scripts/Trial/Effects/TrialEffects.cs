using System.Collections.Generic;
using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialEffects : MonoBehaviour
    {
        readonly List<ParticleSystem> pool=new List<ParticleSystem>();
        readonly Dictionary<string,AudioClip> sounds=new Dictionary<string,AudioClip>();
        readonly List<AudioSource> sources=new List<AudioSource>();
        Material particles;
        TrialGame game;
        float stopUntil,perfectDodgeSlowUntil;
        int nextSource,nextWarningSource;

        public void Initialize(TrialGame owner)
        {
            game=owner;
            particles=new Material(owner.ParticleShader);
            particles.SetFloat("_Surface",1);particles.SetFloat("_Blend",0);particles.SetOverrideTag("RenderType","Transparent");particles.renderQueue=3000;
            particles.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);particles.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);particles.SetInt("_ZWrite",0);
            particles.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            particles.SetInt("_Cull",0);
            for(int i=0;i<10;i++)
            {
                var obj=new GameObject("Spark pool "+i);obj.transform.SetParent(transform,false);
                var ps=obj.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=ps.main;main.playOnAwake=false;main.loop=false;main.duration=.5f;main.startLifetime=new ParticleSystem.MinMaxCurve(.18f,.55f);main.startSpeed=new ParticleSystem.MinMaxCurve(1.5f,4.5f);main.startSize=new ParticleSystem.MinMaxCurve(.025f,.065f);main.gravityModifier=.5f;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=100;
                var emission=ps.emission;emission.enabled=false;
                var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.10f;
                var color=ps.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(1,.35f,.05f),1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});color.color=gradient;
                ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=particles;pool.Add(ps);
            }
            LoadCombatAudio();
            sounds["spellCoffin"]=Resources.Load<AudioClip>("Trial/Audio/blackCoffinImpact");
            for(int i=0;i<14;i++){var voice=new GameObject("SFX voice "+i);voice.transform.SetParent(transform,false);var s=voice.AddComponent<AudioSource>();s.spatialBlend=.65f;s.rolloffMode=AudioRolloffMode.Linear;s.minDistance=2;s.maxDistance=24;s.volume=.55f;sources.Add(s);}
            CreateAmbience();
            InitializeImpactEffects();InitializeTides();InitializeSpellVoices();
            PrepareMarket();
            if(owner.Level==TrialLevel.Anon)return;
            AmbientParticles(owner.World.Root,new Vector3(0,5,5),100,new Color(.65f,.11f,.035f),.065f,.7f,24);
        }

        void CreateAmbience()
        {
            var clip=Resources.Load<AudioClip>("Trial/Audio/ambience");
            var source=gameObject.AddComponent<AudioSource>();source.clip=clip;source.volume=game.Level==TrialLevel.BigFish?.11f:.35f;source.loop=true;source.spatialBlend=0;source.Play();
        }

        void AmbientParticles(Transform parent,Vector3 point,int count,Color tint,float size,float speed,float radius=.25f)
        {
            var obj=new GameObject("Drifting incense and maple leaves");obj.transform.SetParent(parent);obj.transform.position=point;
            var ps=obj.AddComponent<ParticleSystem>();var main=ps.main;main.startLifetime=radius>1?12:2;main.startSpeed=speed;main.startSize=size;main.startColor=tint;main.maxParticles=count*2;main.simulationSpace=ParticleSystemSimulationSpace.World;main.gravityModifier=radius>1?.015f:-.03f;
            var shape=ps.shape;shape.shapeType=radius>1?ParticleSystemShapeType.Box:ParticleSystemShapeType.Cone;shape.scale=radius>1?new Vector3(radius,3,55):Vector3.one*.3f;
            var emission=ps.emission;emission.rateOverTime=count/(radius>1?12f:2);
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=particles;
        }

        int burstFrame=-1,burstParticles;
        public void Burst(Vector3 position,Color tint,int count)
        {
            if(Application.isMobilePlatform)count=Mathf.Max(1,Mathf.CeilToInt(count*.55f));
            count=Mathf.Max(1,Mathf.CeilToInt(count*TrialGraphicsBudget.EffectDensity));
            if(burstFrame!=Time.frameCount){burstFrame=Time.frameCount;burstParticles=0;}
            count=Mathf.Min(count,(TrialGraphicsBudget.Performance?90:180)-burstParticles);
            if(count<=0)return;burstParticles+=count;
            ParticleSystem selected=pool[0];foreach(var ps in pool) if(!ps.IsAlive()){selected=ps;break;}
            selected.transform.position=position;selected.Play();var emit=new ParticleSystem.EmitParams{startColor=tint};selected.Emit(emit,count);
        }
        public void Sound(string key,Vector3 point,float pitch=1)
        {
            if((key is "footstep" or "sprint" or "landing") && OverWater(point) && NearSurface(point,.32f))
                key=key=="landing"?"waterLand":"wade";
            if(!sounds.TryGetValue(key,out var clip))return;
            // A fan of simultaneous projectiles has one launch cue, not several stacked copies.
            if(key=="skillCrimson" || key=="skillMoon")
            {
                if(nextFlightSound.TryGetValue(key,out float next) && Time.unscaledTime<next)return;
                nextFlightSound[key]=Time.unscaledTime+.075f;
            }
            clip=NextCombatClip(key,clip);
            bool boss=key=="quayChamber" || key=="bossSink" || key=="warning" || key=="terraceBell" || key=="tideCharge" || key=="tideImpact" || key=="bubbleCast" || key=="bubblePop" || key=="heavy";
            bool clash=key is "parry" or "block" or "counter" or "quayDeflect";
            bool deflect=key is "quayDeflect" or "quayBlock";
            bool attack=ComboAudioSet.Contains(key) || key=="swing" || key=="hit" || key=="impactHeavy" || key=="finish" || key=="charge" || key=="landing";
            // Keep movement and release sounds off the reserved warning sources.
            var source=sources[boss?10+nextWarningSource++%4:nextSource++%10];
            boss|=key.StartsWith("boss",System.StringComparison.Ordinal);
            float gain=TrialPreferences.AudioLevel(0)*(boss?TrialPreferences.AudioLevel(3):clash || deflect?TrialPreferences.AudioLevel(2):attack?TrialPreferences.AudioLevel(1):1);
            bool fish=game.Level==TrialLevel.BigFish;
            bool blade=fish && (key.StartsWith("cut",System.StringComparison.Ordinal) || key is "bladeContact" or "hit" or "impactHeavy" or "impactPierce" or "finish");
            float volume=key switch
            {
                "wade"=>.085f,
                "waterLand"=>.21f,
                "tideImpact" or "bossWave" or "bossDive" or "bossRush" or "bubblePop" when fish=>.29f,
                "quayDeflect"=>.88f,
                "block"=>.82f,
                "footstep" or "sprint"=>.24f,
                _=>blade?.81f:boss?.92f:.62f
            };
            source.volume=volume*gain;source.priority=deflect?16:boss?24:blade?48:128;
            source.spatialBlend=boss?.18f:.65f;source.minDistance=boss?8:2;source.maxDistance=boss?45:24;
            if(blade || deflect)source.minDistance=10;
            if(attack){pitch*=.975f+(float)audioRandom.NextDouble()*.05f;source.volume*=.96f+(float)audioRandom.NextDouble()*.08f;}
            source.transform.position=point;source.pitch=pitch;source.Stop();source.clip=clip;source.Play();
        }
        public void HitStop(float duration){stopUntil=Mathf.Max(stopUntil,Time.unscaledTime+duration);}
        internal const float ParryStop=.14f,ClashStop=.10f;
        void PerfectGuardFeedback(Vector3 point,float stop,bool local)
        {
            if(stop>=ParryStop)Sound("impactHeavy",point,.78f);
            if(!local)return;
            HitStop(stop);
            game.CameraRig.ParryImpact(game.QuayDuel && stop<ParryStop);
            if(game.QuayDuel && stop<ParryStop)Rumble(.45f,.94f,stop+.034f);
            else Rumble(.85f,1,.18f);
        }
        public void PlayCombat(TrialCombatEvent value,bool localPlayer)
        {
            if(value.cue is TrialCombatCue.TerraceParry or TrialCombatCue.TerraceBlock)
            {
                bool parry=value.cue==TrialCombatCue.TerraceParry;
                bool broken=parry && value.amount>=3;
                Vector3 point=value.position;
                GuardImpact(value,point,value.forward,parry);
                Sound(parry?"quayDeflect":"quayBlock",point,!parry?.97f:value.amount<1?1.04f:value.amount>=2?.96f:1);
                if(parry)
                {
                    float stop=game.QuayDuel?(value.amount<1?.052f:value.amount<2?.07f:ParryStop):broken?ParryStop:ClashStop;
                    PerfectGuardFeedback(point,stop,localPlayer);
                    if(broken)
                    {
                        Sound("counter",point,.83f);
                        if(localPlayer)game.Hud.Notify("脱拍失衡 · 近身重击可处决",1.65f);
                    }
                }
                else if(localPlayer)
                {
                    HitStop(.034f);
                    game.CameraRig.Kick(game.QuayDuel?.2f:.12f);Rumble(.22f,.4f,.065f);
                }
                return;
            }
            if(PlaySpellCue(value,localPlayer))return;
            if(game.Level==TrialLevel.BigFish)
            {
                if(value.cue==TrialCombatCue.SwordTurn)return;
            }
            else PolishPlayerArt(value);
            if(PlaySwordCue(value,localPlayer))return;
            if(TrialNetworkManager.SessionActive)
            {
                float hold=value.cue is TrialCombatCue.Parry or TrialCombatCue.PerfectBlock?ParryStop:value.cue==TrialCombatCue.Block?.03f:value.cue==TrialCombatCue.Kill || value.cue==TrialCombatCue.FinisherHit?.12f:value.cue==TrialCombatCue.HeavyHit?.095f:value.cue==TrialCombatCue.Hit?.065f:0;
                if(value.cue is TrialCombatCue.Hit or TrialCombatCue.HeavyHit or TrialCombatCue.FinisherHit or TrialCombatCue.Kill)
                    hold=ContactDuration(value,hold);
                if(hold>0 && value.amount!=TrialCombatEvent.ContactOnlyImpact)TrialNetworkManager.Current.PlayerById(value.player)?.HoldCombat(hold);
            }
            if(PlayImpactCue(value,localPlayer))return;
            if(value.cue is TrialCombatCue.Parry or TrialCombatCue.PerfectBlock or TrialCombatCue.Block)
            {
                bool perfect=value.cue!=TrialCombatCue.Block;
                Vector3 direction=Vector3.ProjectOnPlane(value.forward,Vector3.up).normalized;
                Vector3 contact=value.position+direction*.62f+Vector3.up*1.08f;
                GuardImpact(value,contact,direction,perfect);
                if(perfect)
                {
                    Sound("quayDeflect",contact);
                    PerfectGuardFeedback(contact,ParryStop,localPlayer);
                    if(localPlayer && value.cue==TrialCombatCue.Parry && TrialNetworkManager.SessionActive)
                        game.Hud.Notify("完美格挡",1.5f);
                }
                else
                {
                    Sound("quayBlock",contact);
                    if(localPlayer){game.CameraRig.Kick(.18f);HitStop(.034f);Rumble(.32f,.55f,.08f);}
                }
            }
            else if(localPlayer && value.cue==TrialCombatCue.GuardBreak)
            {
                Rumble(.95f,.35f,.19f);
                game.Hud.Notify("架势崩溃",1.2f);
            }
            else if(localPlayer && value.cue==TrialCombatCue.Death)game.OnPlayerDied();
        }
        public void TickTime()
        {
            TickSignatureEffects();TickImpactEffects();TickTides();TickCombatAudio();TickSwordEffects();TickSpellVisuals();
            float now=Time.unscaledTime;
            if(game.HasResult)Time.timeScale=game.ResultInProgress?TrialGame.ResultSlowScale:0;
            else if(TrialNetworkManager.SessionActive)Time.timeScale=now<slowUntil?.35f:1;
            else if(game.Mode!=TrialMode.Playing || game.Player.ChoosingBoon)Time.timeScale=0;
            else if(now<stopUntil)Time.timeScale=.08f;
            else if(now<slowUntil)Time.timeScale=.30f;
            else if(perfectDodgeSlowUntil>0 && now<perfectDodgeSlowUntil+.16f)
                Time.timeScale=Mathf.SmoothStep(.32f,1,(now-perfectDodgeSlowUntil)/.16f);
            else Time.timeScale=1;
        }
        public void ResumeSwordReturn(){stopUntil=slowUntil=perfectDodgeSlowUntil=0;}
        void OnDestroy(){ReleaseMarket();if(chipMesh)Destroy(chipMesh);if(strokes)Destroy(strokes);if(droplets)Destroy(droplets);if(signatureMaterial)Destroy(signatureMaterial);if(bladeGlint)Destroy(bladeGlint);DisposeImpactEffects();DisposeSwordArtEffects();DisposeSpellVisuals();Time.timeScale=1;foreach(var clip in generatedSounds)if(clip)Destroy(clip);if(particles)Destroy(particles);}
    }
}
