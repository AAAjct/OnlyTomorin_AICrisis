using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace TomorinTrial
{
    public sealed partial class TrialEffects
    {
        sealed class ArcEffect { public LineRenderer line;public float until,lifetime;public Color tint; }
        sealed class GhostFrame
        {
            public GameObject root;public readonly List<Mesh> meshes=new List<Mesh>();
            public readonly List<MeshRenderer> renderers=new List<MeshRenderer>();public float until,fadeDuration,strength;
        }
        readonly ArcEffect[] arcs=new ArcEffect[16];
        readonly GhostFrame[] ghosts=new GhostFrame[5];
        readonly GhostFrame[] perfectDodgeGhosts=new GhostFrame[8];
        readonly List<Material> ghostSlots=new List<Material>();

        readonly Vector3[] slashPoints=new Vector3[49];
        MaterialPropertyBlock ghostProperties;
        Material ghostMaterial,perfectDodgeMaterial;
        AudioSource courtMusic,bossMusic;
        AudioSource[] quayMusic;
        float rumbleUntil,rumbleStrength,slowUntil;
        Gamepad rumblingGamepad;
        int nextArc,nextGhost,nextPerfectDodgeGhost,nextDodgeOrigin;
        public void SlowMotion(float seconds){slowUntil=Mathf.Max(slowUntil,Time.unscaledTime+seconds);}

        ParticleSystem hotSparks,bladeSparks,clashSparks,filings,vapor;
        Material sparkMaterial;
        Texture2D vaporTexture;
        Material vaporMaterial,contactStroke;

        void InitVapor()
        {
            vapor=Instantiate(pool[0],transform);vapor.name="Pressure vapor";
            var main=vapor.main;main.gravityModifier=-.12f;main.maxParticles=80;
            var shape=vapor.shape;shape.enabled=false;
            var size=vapor.sizeOverLifetime;size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.48f,1,1.6f));
            var color=vapor.colorOverLifetime;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(.43f,.51f,.57f),1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.36f,.42f),new GradientAlphaKey(0,1)});
            color.color=gradient;
            const int n=96;
            vaporTexture=new Texture2D(n,n,TextureFormat.RGBA32,true){name="Torn mist",wrapMode=TextureWrapMode.Clamp};
            var texels=new Color32[n*n];
            for(int i=0;i<texels.Length;i++)
            {
                float x=(i%n+.5f)/n,y=(i/n+.5f)/n;
                float r=new Vector2(x-.5f,y-.5f).magnitude*2;
                float curl=Mathf.PerlinNoise(x*5,y*5);
                float wisps=Mathf.PerlinNoise(x*11+curl*2,y*9+curl*3);
                float density=Mathf.Clamp01((curl*.65f+wisps*.6f-.23f)*1.75f);
                texels[i]=new Color(1,1,1,density*(1-Mathf.SmoothStep(0,1,r)));
            }
            vaporTexture.SetPixels32(texels);vaporTexture.Apply(true,true);
            vaporMaterial=new Material(particles);vaporMaterial.SetTexture("_BaseMap",vaporTexture);
            vapor.GetComponent<ParticleSystemRenderer>().sharedMaterial=vaporMaterial;
            if(game.Level==TrialLevel.BigFish)
                foreach(var burst in pool)burst.GetComponent<ParticleSystemRenderer>().sharedMaterial=vaporMaterial;
        }
        ParticleSystem cutInk;

        internal void InkCut(Vector3 previous,Vector3 tip,Vector3 axis,Vector3? pivot=null)
        {
            float length=(tip-previous).magnitude;
            if(length<.01f || length>4)return;
            int steps=Mathf.Clamp(Mathf.CeilToInt(length/.095f),1,TrialGraphicsBudget.Performance || InkMainMenu.ReducedMotion?4:12);
            for(int i=1;i<=steps;i++)
            {
                float dry=Mathf.Sin(i*5.17f+tip.y*7);
                float t=i/(float)steps;
                var point=pivot is Vector3 c?c+Vector3.Slerp(previous-c,tip-c,t):Vector3.Lerp(previous,tip,t);
                cutInk.Emit(new ParticleSystem.EmitParams{
                    position=point-axis*(.12f+.095f*dry),
                    velocity=-axis*(1.8f+dry)+Vector3.up*.28f,startSize=.26f+dry*.08f,
                    startLifetime=.23f+dry*.05f,startColor=new Color(.012f,.032f,.047f,.87f)},1);
            }
        }

        internal float MeleeEffectScale=>1-.56f*game.CameraRig.DuelCloseUp;

        internal void QuayClash(Vector3 point,Vector3 side,bool perfect,bool playerGuard=false)
        {
            if(!clashSparks)
            {
                clashSparks=Instantiate(bladeSparks,transform);
                clashSparks.name="Tempered steel";
                var main=clashSparks.main;
                main.useUnscaledTime=true;
                main.gravityModifier=2.25f;
                var streak=clashSparks.GetComponent<ParticleSystemRenderer>();
                streak.velocityScale=.025f;
                streak.lengthScale=.74f;
                clashSparks.Play();
                filings=Instantiate(clashSparks,transform);
                filings.name="Guard embers";
                var fine=filings.main;
                fine.gravityModifier=.52f;
                filings.GetComponent<ParticleSystemRenderer>().renderMode=ParticleSystemRenderMode.Billboard;
                filings.Play();
            }
            var view=game.CameraRig.View.transform;
            var normal=(point-view.position).normalized;
            var right=Vector3.Dot(side,view.right)<0?-side:side;
            bool block=game.QuayDuel && !perfect;
            float energy=playerGuard?(perfect?1:.72f):perfect?.76f:block?.66f:.47f;
            float radius=playerGuard?(perfect?1.37f:1.02f):perfect?1.45f:block?1.08f:.74f;
            radius*=1-.26f*game.CameraRig.DuelCloseUp;
            StartCoroutine(GuardWave(point,normal,radius,perfect,playerGuard));
            if(!InkMainMenu.ReducedMotion && !TrialGraphicsBudget.Performance)
            {
                contactLight.transform.position=point-normal*.21f;
                contactLight.color=new Color(1,.44f,.115f);
                lightPeak=contactLight.intensity=energy*(playerGuard?7:5)*MeleeEffectScale;
                lightUntil=Time.unscaledTime+.125f;
            }
            // A tight, fast spray crosses the blade. Heavier orange flecks arc down afterwards.
            int count=playerGuard?(perfect?180:128):perfect?29:block?38:13;
            count=Mathf.RoundToInt(count*MeleeEffectScale);
            if(TrialGraphicsBudget.Performance || InkMainMenu.ReducedMotion)count/=2;
            float phase=Time.unscaledTime*37;
            for(int i=0;i<count;i++)
            {
                float spread=Mathf.Sin(i*4.31f+phase);
                if(playerGuard)
                {
                    // A compact shower of hot filings hangs briefly between the longer streaks.
                    bool fine=i%4!=0;
                    float angle=i*2.39996f+phase+.24f*spread;
                    float x=Mathf.Cos(angle),y=Mathf.Sin(angle)*(perfect?1:.52f)+x*(perfect?.12f:.62f);
                    var direction=(view.right*x+view.up*y+normal*(.6f*spread-.15f)).normalized;
                    var spark=new ParticleSystem.EmitParams{
                        position=point+direction*.045f,
                        velocity=direction*(energy*(fine?.55f+i%13*.22f:7+i%10))+Vector3.up*(fine?.85f:1.7f),
                        startSize=fine?.019f+.004f*(i%5):i%12==0?.086f:.031f,
                        startLifetime=fine?.25f+.019f*(i%9):.14f+.016f*(i%8),
                        startColor=fine?new Color(1,.47f,.07f):new Color(1,.34f,.035f)};
                    (fine?filings:clashSparks).Emit(spark,1);
                    continue;
                }
                float sign=i%4<2?1:-1;
                bool ember=i%2==0;
                float slope=spread*(ember?1.24f:.53f)+sign*.18f+.12f;
                var ray=(right*sign+Vector3.up*slope+normal*(.54f*Mathf.Cos(i*3.72f+phase)-.25f)).normalized;
                float speed=energy*(ember?3+i%6:7+i%9);
                var fragment=new ParticleSystem.EmitParams{
                    position=point+ray*.055f,velocity=ray*speed,
                    startSize=(ember?.034f:.046f)+.006f*(i%5),
                    startLifetime=(ember?.29f:.105f)+.019f*(i%7),
                    startColor=ember?new Color(1,.23f,.018f):Color.Lerp(new Color(1,.38f,.035f),new Color(1,.85f,.34f),energy*.7f)};
                clashSparks.Emit(fragment,1);
            }
        }

        void PressureBurst(Vector3 point,Vector3 forward,float force)
        {
            Vector3 side=Vector3.Cross(Vector3.up,forward).normalized;
            int count=TrialGraphicsBudget.Performance?5:force>1?16:9;
            for(int i=0;i<count;i++)
            {
                float angle=i*2.39996f;
                Vector3 outwards=side*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle)-forward*.21f;
                vapor.Emit(new ParticleSystem.EmitParams{
                    position=point+outwards*.17f*force,velocity=outwards*((1.7f+i%4)*force),
                    startLifetime=.18f+i%5*.048f,rotation=i*137.5f,angularVelocity=i%2==0?68:-51,
                    startSize=(.78f+i%4*.22f)*force,startColor=new Color(.86f,.93f,1,.46f)},1);
            }
        }
        Light contactLight;
        float lightUntil,lightPeak;
        float bladeUntil;

        internal void BladeLight(TrialPlayer owner,Vector3 crest,bool ember,float fade)
        {
            if(owner!=game.Player || InkMainMenu.ReducedMotion)return;
            float pulse=Mathf.Clamp01((lightUntil-Time.unscaledTime)/.15f);
            float power=fade*(.48f+.52f*pulse);
            bladeUntil=Time.unscaledTime+.08f;
            Shader.SetGlobalVector("_BladeGlow",new Vector4(crest.x,crest.y,crest.z,ember?power:-power));
            if(TrialGraphicsBudget.Performance || Application.isMobilePlatform)return;
            if(lightUntil>Time.unscaledTime)return;
            contactLight.transform.position=crest-owner.transform.forward*.34f;
            contactLight.color=ember?new Color(1,.055f,.1f):new Color(.09f,.56f,1);
            contactLight.intensity=power*3.1f;
        }
        static float ContactDuration(TrialCombatEvent hit,float fallback)=>
            hit.amount==TrialCombatEvent.BlinkSlashImpact?TrialCombatEvent.BlinkSlashHitStop:
            hit.amount>0 && hit.amount<=.15f?hit.amount:fallback;

        void CutImpact(TrialCombatEvent hit,bool heavy,bool finish)
        {
            Vector3 side=Vector3.Cross(Vector3.up,hit.forward).normalized;
            if(side.sqrMagnitude<.01f)side=Vector3.right;
            var attacker=TrialNetworkManager.SessionActive?TrialNetworkManager.Current.PlayerById(hit.player):game.Player;
            bool secondary=hit.amount==TrialCombatEvent.ContactOnlyImpact;
            int move=attacker?attacker.Combo:0;
            TrialEnemy boss=null;
            for(int i=0;i<game.Enemies.Count;i++)
            {
                var enemy=game.Enemies[i];
                if(enemy && enemy.IsBoss && (game.QuayDuel || (enemy.transform.position+Vector3.up-hit.position).sqrMagnitude<.49f))
                {boss=enemy;break;}
            }
            bool bossHit=boss!=null;
            bool left=move is 1 or 16 or 18 or TrialPlayer.CrossDraw or TrialPlayer.EmberReturn or TrialPlayer.TwinFinish;
            float slope=move switch
            {
                TrialPlayer.CrossDraw=>.75f,TrialPlayer.EmberReturn=>-.67f,TrialPlayer.TwinFinish=>-1.19f,16=>0,
                TrialPlayer.LowReap=>.04f,1 or TrialPlayer.WheelFinish=>.12f,18 or 19=>-.85f,_=>.62f
            };
            Vector3 axis=(side+Vector3.up*slope).normalized;
            if(move is 2 or TrialPlayer.ThreadPierce or TrialPlayer.CrossDraw)axis=hit.forward;
            float size=secondary?.55f:finish?1.7f:heavy?1.23f:.82f;
            Vector3 point=hit.position-hit.forward*.26f;
            bool ember=false;
            bool onBlade=attacker && attacker.GetComponent<TrialRig>().MarkBladeContact(hit.position,ref point,ref axis,out ember);
            bool sword=onBlade || bossHit || attacker && TrialPlayer.HasSwordContact(move);
            if(sword && !onBlade && !bossHit)axis*=left?1:-1;
            bool twin=move is TrialPlayer.AirPierce or TrialPlayer.TwinFinish or TrialPlayer.TwinDive or TrialPlayer.MountainBreak;
            Color blade=ember?new Color(1,.034f,.085f):new Color(.08f,.56f,1);
            bool lightCut=onBlade && attacker.Action==FighterAction.Light && TrialPlayer.GroundLight(move);
            if(bossHit && !onBlade && (boss.transform.position+Vector3.up-hit.position).sqrMagnitude<.49f)
            {
                // Keep the contact on the swing plane and inside the boss silhouette at close range.
                var toBlade=attacker?Vector3.ProjectOnPlane(attacker.transform.position-hit.position,Vector3.up):-hit.forward;
                var normal=toBlade.sqrMagnitude>.001f?toBlade.normalized:-hit.forward;
                point=hit.position+normal*Mathf.Min(boss.BodyRadius*.86f,toBlade.magnitude*.48f);
                if(attacker && Vector3.Dot(-normal,hit.forward)>.72f)
                {
                    var lane=Vector3.Dot(attacker.transform.position-point,side);
                    point+=side*Mathf.Clamp(lane,-.25f,.25f);
                }
            }
            if(bossHit)
            {
                if(boss.TryGetComponent<TrialBossRig>(out var rig))rig.SwordContact=new Vector4(point.x,point.y,point.z,ember?1:-1);
                if(!onBlade)axis=(game.CameraRig.transform.right+game.CameraRig.transform.up*slope).normalized*(left?1:-1);
            }
            bool kill=hit.cue==TrialCombatCue.Kill;
            if(sword)Burst(point,blade,heavy?6:3);
            else if(game.Level==TrialLevel.BigFish)Burst(point,new Color(.78f,1,.88f),heavy?15:7);
            else Burst(point,kill?new Color(1,.4f,.12f):new Color(1,.85f,.6f),kill?32:heavy?12:6);
            if(secondary && !sword)return;
            if(!secondary)PressureBurst(point,hit.forward,size*.77f*MeleeEffectScale);
            for(int j=0;!sword && j<2;j++)
            {
                Vector3 ray=j==0?axis:Vector3.Cross(axis,hit.forward)+Vector3.up*.28f;
                var line=Ribbon(new Color(1,.64f,.16f),size*(j==0?.68f:.44f),j==0?.16f:.12f,5,true);
                for(int k=0;k<5;k++)RibbonPoint(line,k,point+ray*((k-2)*size*(j==0?.82f:.38f)));
            }
            int count=sword?(secondary?10:finish?56:heavy?46:36):finish?34:heavy?23:14;
            if(TrialGraphicsBudget.Performance)count=sword?count/2:7;
            count=Mathf.RoundToInt(count*MeleeEffectScale);
            if(bossHit && !secondary && OverWater(point))
                SurfaceSplash(point,side*(left?2:-2)-hit.forward*.7f,heavy?.82f:.46f,heavy?22:12);
            for(int i=0;i<count;i++)
            {
                float a=i*2.39996f;
                Vector3 cone=side*Mathf.Cos(a)+Vector3.up*Mathf.Sin(a);
                if(sword)
                {
                    // Most streaks carry through the cut. Slower flecks fall close to the contact.
                    bool fleck=i%4==3;
                    Vector3 direction=axis*(i%5==0?-.72f:1)+cone*(fleck?1.25f:.32f)+Vector3.up*.1f-hit.forward*.17f;
                    float speed=fleck?3+i*3%5:lightCut?5+i*7%9:7+i*7%13;
                    bladeSparks.Emit(new ParticleSystem.EmitParams{
                        position=point+axis*((i%11-5)*.036f)+cone*.054f+direction*.09f,
                        velocity=direction.normalized*(speed*Mathf.Min(size,1.22f)),
                        startLifetime=(fleck?.24f:.13f)+i%7*.021f,
                        startSize=fleck?.044f:.048f+i%5*.008f,
                        startColor=bossHit && fleck?new Color(1,.64f,.19f):twin && i%2==0?new Color(1,.024f,.038f):i%5==1?Color.Lerp(blade,Color.white,.5f):ember && i%4==0?new Color(1,.19f,.014f):blade},1);
                    continue;
                }
                Vector3 fan=side*(left?1:-1)+Vector3.up*.52f;
                Vector3 ray=cone*(i%4==0?1.4f:.66f)+fan-hit.forward*(.18f+i%4*.14f);
                if(!heavy && !finish)ray=axis*(left?1:-1)+cone*.34f-hit.forward*.18f;
                hotSparks.Emit(new ParticleSystem.EmitParams{
                    position=point+ray*.08f,velocity=ray.normalized*((i%3==0?17:4+i*7%10)*size),
                    startLifetime=.085f+i%8*.029f,startSize=.049f+i%5*.012f,startColor=new Color(1,.64f,.16f)},1);
            }
            if(secondary)return;
            if(!TrialGraphicsBudget.Performance && !Application.isMobilePlatform && !InkMainMenu.ReducedMotion)
            {
                contactLight.transform.position=point-hit.forward*.42f;
                contactLight.color=sword?blade:new Color(1,.54f,.23f);
                lightPeak=size*(sword?2.1f:4.2f)*MeleeEffectScale;contactLight.intensity=lightPeak;lightUntil=Time.unscaledTime+.15f;
            }
        }

        void InitializeImpactEffects()
        {
            InitVapor();
            contactStroke=new Material(Resources.Load<Shader>("Trial/VFX/ContactStroke"));
            var objSparks=new GameObject("Blade contact");objSparks.transform.SetParent(transform,false);
            contactLight=objSparks.AddComponent<Light>();contactLight.type=LightType.Point;
            contactLight.intensity=0;contactLight.range=3.7f;contactLight.color=new Color(1,.54f,.23f);
            hotSparks=Instantiate(pool[0],transform);hotSparks.name="Hot fragments";
            var main=hotSparks.main;main.maxParticles=220;main.gravityModifier=1.65f;
            var shape=hotSparks.shape;shape.enabled=false;
            var drag=hotSparks.limitVelocityOverLifetime;drag.enabled=true;drag.drag=2.8f;
            hotSparks.Play();
            signatureMaterial=new Material(Resources.Load<Shader>("Trial/VFX/SignatureEnergy")){name="Signature combat luminous filaments"};
            var renderer=hotSparks.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=signatureMaterial;
            renderer.renderMode=ParticleSystemRenderMode.Stretch;renderer.velocityScale=.056f;renderer.lengthScale=1.8f;
            bladeSparks=Instantiate(hotSparks,transform);
            bladeSparks.name="Blade sparks";
            var colors=bladeSparks.colorOverLifetime;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.85f,.32f),new GradientAlphaKey(0,1)});
            colors.color=gradient;
            var streaks=bladeSparks.GetComponent<ParticleSystemRenderer>();
            sparkMaterial=new Material(signatureMaterial){renderQueue=3021};
            sparkMaterial.SetInt("_DepthTest",(int)CompareFunction.Always);
            sparkMaterial.SetInt("_StencilMask",4);
            sparkMaterial.SetInt("_StencilTest",(int)CompareFunction.NotEqual);
            sparkMaterial.EnableKeyword("_BLADE_SPARK");
            streaks.sharedMaterial=sparkMaterial;
            streaks.velocityScale=.033f;
            streaks.lengthScale=.85f;
            bladeSparks.Play();
            cutInk=Instantiate(bladeSparks,transform);
            cutInk.name="Quay brushwork";
            var inkRenderer=cutInk.GetComponent<ParticleSystemRenderer>();
            inkRenderer.sharedMaterial=InkMistMaterial;
            inkRenderer.velocityScale=.075f;
            inkRenderer.lengthScale=1.45f;
            cutInk.Play();
            ghostProperties=new MaterialPropertyBlock();
            ghostMaterial=new Material(InkMaterial);ghostMaterial.SetFloat("_Feather",0);
            for(int i=0;i<arcs.Length;i++)
            {
                var obj=new GameObject("Impact slash "+i);obj.transform.SetParent(transform,false);
                var line=obj.AddComponent<LineRenderer>();line.sharedMaterial=particles;line.useWorldSpace=true;line.positionCount=slashPoints.Length;line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;line.enabled=false;
                arcs[i]=new ArcEffect{line=line};
            }
            courtMusic=Music("Courtyard · dusk strings",false);
            if(game.QuayDuel)
            {
                quayMusic=new AudioSource[3];
                for(int i=0;i<quayMusic.Length;i++)
                {
                    var track=quayMusic[i]=gameObject.AddComponent<AudioSource>();
                    track.playOnAwake=false;track.loop=true;track.volume=0;
                    track.clip=Resources.Load<AudioClip>("Trial/Music/Quay"+(i+1));
                }
            }
            else {bossMusic=Music("Deep tide · battle drums",true);bossMusic.volume=0;}
        }
        public void Rumble(float low,float high,float seconds)
        {
            var pad=game.Input.ActiveGamepad;
            if(!TrialPreferences.VibrationEnabled || pad==null || !pad.added || !Application.isFocused)return;
            float now=Time.unscaledTime,strength=low+high;
            // A regular hit can follow a signature cue in the same contact.
            if(rumblingGamepad==pad && now<rumbleUntil && strength<=rumbleStrength)return;
            if(rumblingGamepad!=pad)StopRumble();
            pad.SetMotorSpeeds(low,high);
            rumblingGamepad=pad;rumbleUntil=now+seconds;rumbleStrength=strength;
        }
        void StopRumble()
        {
            if(rumblingGamepad!=null && rumblingGamepad.added)rumblingGamepad.ResetHaptics();
            rumblingGamepad=null;rumbleUntil=rumbleStrength=0;
        }
        void ParryRing(Vector3 point,Vector3 forward)
        {
            var arc=arcs[nextArc++%arcs.Length];
            var line=arc.line;
            line.useWorldSpace=false;line.sharedMaterial=contactStroke;
            line.transform.SetPositionAndRotation(point,Quaternion.LookRotation(forward.sqrMagnitude>.01f?forward:Vector3.forward));
            line.transform.localScale=Vector3.one*.38f;
            for(int i=0;i<slashPoints.Length;i++)
            {
                float a=i*Mathf.PI*2/(slashPoints.Length-1);
                slashPoints[i]=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
            }
            line.SetPositions(slashPoints);line.widthMultiplier=.15f;
            arc.tint=new Color(.26f,.86f,1);line.startColor=line.endColor=arc.tint;
            arc.lifetime=.29f;arc.until=Time.unscaledTime+arc.lifetime;line.enabled=true;
        }
        public void SlashEffect(Vector3 position,Vector3 forward,Color tint,float radius,bool ring=false,float width=0,float duration=0)
        {
            var arc=arcs[nextArc++%arcs.Length];float yaw=Mathf.Atan2(forward.x,forward.z);
            arc.line.useWorldSpace=true;arc.line.sharedMaterial=particles;
            for(int i=0;i<slashPoints.Length;i++)
            {
                float angle=yaw+Mathf.Lerp(ring?0:-2.1f,ring?Mathf.PI*2:2.1f,(float)i/(slashPoints.Length-1));
                slashPoints[i]=position+new Vector3(Mathf.Sin(angle)*radius,ring?0:Mathf.Sin(angle-yaw)*radius*.23f,Mathf.Cos(angle)*radius);
            }
            arc.line.SetPositions(slashPoints);arc.line.widthMultiplier=width>0?width:ring?.045f:.13f;arc.tint=tint;arc.lifetime=duration>0?duration:ring?.32f:.19f;arc.until=Time.unscaledTime+arc.lifetime;arc.line.enabled=true;
            arc.line.startColor=arc.line.endColor=tint;
        }
        Material guardBloom;

        System.Collections.IEnumerator GuardWave(Vector3 point,Vector3 normal,float radius,bool perfect,bool playerGuard)
        {
            if(!guardBloom)guardBloom=new Material(Resources.Load<Shader>("Trial/VFX/GuardBloom"));
            var props=new MaterialPropertyBlock();
            var draw=new RenderParams(guardBloom){matProps=props,worldBounds=new Bounds(point,Vector3.one*radius*2)};
            var mesh=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var scale=new Vector3(playerGuard && perfect?3.5f:1,1,1)*(radius*2);
            float life=playerGuard?(perfect?.25f:.22f):perfect?.24f:.14f;
            for(float age=0;age<life;age+=Time.unscaledDeltaTime)
            {
                var facing=playerGuard?game.CameraRig.View.transform.rotation:Quaternion.LookRotation(normal);
                props.SetVector("_Pulse",new Vector4(age/life,perfect?1:0,(InkMainMenu.ReducedMotion?.55f:1)*MeleeEffectScale,playerGuard?1:0));
                Graphics.RenderMesh(draw,mesh,0,Matrix4x4.TRS(point,facing,scale));
                yield return null;
            }
        }

        void GuardImpact(TrialCombatEvent cue,Vector3 point,Vector3 forward,bool perfect)
        {
            var actor=TrialNetworkManager.SessionActive?TrialNetworkManager.Current.PlayerById(cue.player):game.Player;
            if(actor)actor.Clash=perfect?1:-1;
            var normal=Vector3.ProjectOnPlane(forward,Vector3.up).normalized;
            if(normal.sqrMagnitude<.01f)normal=actor?actor.transform.forward:Vector3.forward;
            QuayClash(point,Vector3.Cross(Vector3.up,normal),perfect,true);
        }

        float nextGhostBake;
        public void Afterimage(TrialPlayer player,bool perfect=true)
        {
            // Shared budget bounds BakeMesh cost even in a large cooperative room.
            if(Time.unscaledTime<nextGhostBake)return;
            nextGhostBake=Time.unscaledTime+(Application.isMobilePlatform || TrialGraphicsBudget.Performance?.15f:.09f);
            int index=nextGhost++%(TrialGraphicsBudget.Performance?3:ghosts.Length);
            CaptureGhost(player,ref ghosts[index],ghostMaterial,Vector3.zero,perfect?.38f:.18f,perfect?.76f:.32f,false);
            InkBloom(player.transform.position+Vector3.up*.8f,-player.DodgeDirection*.6f,perfect?1.2f:.55f);
        }

        internal void PerfectDodgeAfterimage(TrialPlayer player,Vector3 offset,bool origin)
        {
            if(!perfectDodgeMaterial)
            {
                var shader=Resources.Load<Shader>("Trial/VFX/PerfectDodgeGhost");
                perfectDodgeMaterial=new Material(shader?shader:ghostMaterial.shader);
            }
            bool limited=Application.isMobilePlatform || TrialGraphicsBudget.Performance;
            // Keep the contact pose out of the rolling trail, including on consecutive dodges.
            int index=origin?nextDodgeOrigin++%2:2+nextPerfectDodgeGhost++%(limited?3:6);
            float lifetime=origin?.76f:limited?.28f:.35f;
            CaptureGhost(player,ref perfectDodgeGhosts[index],perfectDodgeMaterial,offset,lifetime,origin?1:.68f,true);
        }

        void CaptureGhost(TrialPlayer player,ref GhostFrame ghost,Material material,Vector3 offset,float lifetime,float strength,bool dodgeTrail)
        {
            var skins=player.GhostSkins;
            if(skins==null || skins.Length==0)return;
            if(ghost==null)
            {
                ghost=new GhostFrame{root=new GameObject(dodgeTrail?"Perfect dodge afterimage":"Blink afterimage")};
                ghost.root.transform.SetParent(transform,false);
            }
            int parts=skins.Length+(dodgeTrail?player.GhostAccessories.Length:0);
            while(ghost.meshes.Count<skins.Length)
            {
                var mesh=new Mesh{name="Baked blink silhouette"};mesh.MarkDynamic();ghost.meshes.Add(mesh);
            }
            while(ghost.renderers.Count<parts)
            {
                var obj=new GameObject("Ghost mesh");obj.transform.SetParent(ghost.root.transform,false);
                obj.AddComponent<MeshFilter>();
                var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;ghost.renderers.Add(renderer);
            }
            ghost.fadeDuration=dodgeTrail?Mathf.Min(.42f,lifetime):lifetime;
            ghost.strength=strength;ghost.until=Time.unscaledTime+lifetime;
            for(int i=0;i<ghost.renderers.Count;i++)
            {
                var renderer=ghost.renderers[i];
                renderer.enabled=false;
                if(i>=parts)continue;
                Transform source;
                Mesh mesh;
                if(i<skins.Length)
                {
                    var skin=skins[i];
                    if(!skin || !skin.sharedMesh || !skin.enabled || !skin.gameObject.activeInHierarchy)continue;
                    mesh=ghost.meshes[i];skin.BakeMesh(mesh,true);
                    source=skin.transform;
                }
                else
                {
                    var accessory=player.GhostAccessories[i-skins.Length];
                    if(!accessory || !accessory.sharedMesh || !accessory.gameObject.activeInHierarchy)continue;
                    mesh=accessory.sharedMesh;source=accessory.transform;
                }
                renderer.GetComponent<MeshFilter>().sharedMesh=mesh;
                renderer.enabled=true;
                var t=renderer.transform;
                t.SetPositionAndRotation(source.position+offset,source.rotation);
                t.localScale=source.lossyScale;
                if(dodgeTrail)
                {
                    renderer.GetSharedMaterials(ghostSlots);
                    int slots=mesh.subMeshCount;
                    if(ghostSlots.Count==slots)continue;
                    ghostSlots.Clear();
                    for(int slot=0;slot<slots;slot++)ghostSlots.Add(material);
                    renderer.SetSharedMaterials(ghostSlots);
                }
            }
            ghost.root.SetActive(true);
            PaintGhost(ghost,1);
        }

        bool PlayImpactCue(TrialCombatEvent value,bool local)
        {
            var cue=value.cue;
            if(cue==TrialCombatCue.RushLanding)
            {
                if(!OverWater(value.position))return true;
                SurfaceSplash(value.position,Vector3.zero,1.55f,TrialGraphicsBudget.Performance?48:84);
                Sound("landing",value.position);
                if(local){game.CameraRig.Kick(.32f);Rumble(.35f,.45f,.1f);}
                return true;
            }
            if(cue==TrialCombatCue.HeavyLand)
            {SlashEffect(value.position+Vector3.up*.06f,value.forward,new Color(1,.68f,.26f),1.65f,true);Burst(value.position,new Color(1,.8f,.45f),30);Sound("landing",value.position);if(local){game.CameraRig.Kick(.22f);Rumble(.35f,.45f,.1f);}return true;}
            if(cue==TrialCombatCue.Dodge)
            {
                Sound("dodge",value.position);
                return true;
            }
            if(cue==TrialCombatCue.Heal)
            {Sound("drink",value.position);if(local)game.Hud.HealFlash();return true;}
            if(cue==TrialCombatCue.ChargeReady)
            {SlashEffect(value.position,value.forward,new Color(1,.72f,.25f),.9f,true);Burst(value.position,new Color(1,.8f,.3f),22);Sound("charge",value.position);if(local)Rumble(.15f,.35f,.08f);return true;}
            if(cue==TrialCombatCue.CutThrough)
            {Burst(value.position,new Color(.58f,.62f,.84f),7);Sound("counter",value.position);if(local){HitStop(.09f);Rumble(.6f,.85f,.15f);game.CameraRig.Pulse(6);game.Hud.Flash(new Color(1,.84f,.4f,.12f));}return true;}
            if(cue==TrialCombatCue.SkillImpact)
            {ShowSkillImpact(value.position,new Color(value.forward.x,value.forward.y,value.forward.z),value.amount>0);return true;}
            if(cue is TrialCombatCue.RunFrostOrbCast or TrialCombatCue.RunFrostOrbImpact)
            {
                bool impact=cue==TrialCombatCue.RunFrostOrbImpact;
                Burst(value.position,new Color(.54f,.89f,1),impact?20:8);
                Sound(impact?"bubblePop":"bubbleCast",value.position,impact?1.16f:1.24f);
                return true;
            }
            if(cue==TrialCombatCue.Hurt)
            {
                Sound("hurt",value.position,Random.Range(.94f,1.04f));
                if(local)
                {
                    if(!InkMainMenu.ReducedMotion){game.CameraRig.Kick(.32f);game.CameraRig.Pulse(2);}
                    Rumble(.65f,.28f,.18f);
                }
                return true;
            }
            if(cue==TrialCombatCue.Hit || cue==TrialCombatCue.HeavyHit || cue==TrialCombatCue.FinisherHit || cue==TrialCombatCue.Kill || cue==TrialCombatCue.SwordFlowHit)
            {
                bool heavy=cue!=TrialCombatCue.Hit,kill=cue==TrialCombatCue.Kill,finish=cue==TrialCombatCue.FinisherHit;
                CutImpact(value,heavy,kill || finish);
                if(value.amount==TrialCombatEvent.ContactOnlyImpact)return true;
                Sound(ContactSoundKey(value,kill || finish?"finish":heavy?"impactHeavy":"hit"),value.position,Random.Range(finish?.82f:.94f,finish?.92f:1.05f));
                if(local)
                {
                    game.CameraRig.Kick(kill || finish?.56f:heavy?.41f:.28f);
                    Rumble(finish?.65f:heavy?.5f:.18f,kill || finish?.9f:.55f,finish?.14f:heavy?.10f:.06f);
                }
                return true;
            }
            if(cue==TrialCombatCue.PerfectDodge)
            {
                var actor=TrialNetworkManager.SessionActive?TrialNetworkManager.Current.PlayerById(value.player):game.Player;
                if(actor)actor.ShowPerfectDodge(value.position-Vector3.up);
                Sound("perfectDodge",value.position);
                if(local)
                {
                    if(!TrialNetworkManager.SessionActive && !InkMainMenu.ReducedMotion)perfectDodgeSlowUntil=Time.unscaledTime+.12f;
                    game.Hud.PerfectDodgeFlash();
                    Rumble(.32f,.85f,.15f);
                    game.Hud.Notify("完美闪避",1.3f);
                }
                return true;
            }
            if(cue==TrialCombatCue.BlinkSlash || cue==TrialCombatCue.Reversal)
            {
                bool counter=cue==TrialCombatCue.Reversal;
                if(counter)
                {
                    Color tint=new Color(1,.73f,.22f);
                    SlashEffect(value.position,value.forward,tint,2.6f);
                    Burst(value.position,tint,85);
                }
                Sound(counter?"counter":"blink",value.position);
                if(counter)SlowMotion(.42f);
                if(local)
                {
                    if(!counter)perfectDodgeSlowUntil=Mathf.Min(perfectDodgeSlowUntil,Time.unscaledTime);
                    game.CameraRig.Pulse(counter?8:4);Rumble(.3f,counter?.9f:.4f,.12f);
                    if(counter)game.Hud.Flash(new Color(1,.73f,.22f,.16f));
                    if(counter)game.Hud.Notify("反斩",.8f);
                }
                return true;
            }
            return false;
        }
        void TickImpactEffects()
        {
            if(bladeUntil>0 && Time.unscaledTime>bladeUntil)
            {
                bladeUntil=0;
                Shader.SetGlobalVector("_BladeGlow",Vector4.zero);
            }
            float brightness=Mathf.Clamp01((lightUntil-Time.unscaledTime)/.15f);
            if(bladeUntil==0 && contactLight.intensity>0)contactLight.intensity=lightPeak*brightness*brightness;
            foreach(var arc in arcs)if(arc!=null && arc.line.enabled)
            {
                float alpha=Mathf.Clamp01((arc.until-Time.unscaledTime)/arc.lifetime);
                if(!arc.line.useWorldSpace)
                    arc.line.transform.localScale=Vector3.one*(InkMainMenu.ReducedMotion?.86f:1.55f-1.17f*alpha*alpha);
                arc.line.enabled=alpha>0;var c=arc.tint;c.a=alpha;arc.line.startColor=arc.line.endColor=c;
            }
            FadeGhosts(ghosts);FadeGhosts(perfectDodgeGhosts);
            if(rumblingGamepad!=null && (!TrialPreferences.VibrationEnabled || Time.unscaledTime>=rumbleUntil || game.Mode==TrialMode.Paused || game.Input.ActiveGamepad!=rumblingGamepad || !rumblingGamepad.added))
                StopRumble();
            if(quayMusic!=null)
            {
                var boss=game.Enemies.Count>0?game.Enemies[0]:null;
                int phase=game.GateOpen && game.Player.Alive && boss && boss.isActiveAndEnabled && boss.Alive?boss.QuayPhase:0;
                float dt=Time.unscaledDeltaTime;
                courtMusic.volume=Mathf.MoveTowards(courtMusic.volume,phase==0?.13f:0,dt*.22f);
                for(int i=0;i<quayMusic.Length;i++)
                {
                    var track=quayMusic[i];
                    bool active=phase==i+1;
                    if(active && !track.isPlaying)track.Play();
                    float level=game.Mode==TrialMode.Paused?.09f:.41f;
                    track.volume=Mathf.MoveTowards(track.volume,active?level:0,dt*.54f);
                    if(!active && track.volume==0 && track.isPlaying)track.Stop();
                }
            }
            else if(courtMusic && bossMusic)
            {
                bool battle=game.IsArena || (game.Enemies.Count>0 && game.Enemies[game.Enemies.Count-1] && game.Enemies[game.Enemies.Count-1].Alive && game.Enemies[game.Enemies.Count-1].Awakened);
                courtMusic.volume=Mathf.MoveTowards(courtMusic.volume,battle?.055f:.13f,Time.unscaledDeltaTime*.1f);
                bossMusic.volume=Mathf.MoveTowards(bossMusic.volume,battle?.20f:0,Time.unscaledDeltaTime*.13f);
            }
        }

        void FadeGhosts(GhostFrame[] frames)
        {
            foreach(var ghost in frames)if(ghost!=null && ghost.root.activeSelf)
            {
                float alpha=Mathf.Clamp01((ghost.until-Time.unscaledTime)/ghost.fadeDuration);
                if(alpha<=0)ghost.root.SetActive(false);
                else if(frames==perfectDodgeGhosts)
                    PaintGhost(ghost,Mathf.SmoothStep(0,1,alpha));
                else PaintGhost(ghost,alpha);
            }
        }

        void PaintGhost(GhostFrame ghost,float alpha)
        {
            ghostProperties.SetColor("_BaseColor",new Color(.009f,.006f,.014f,alpha*ghost.strength));
            ghostProperties.SetFloat("_Dissolve",(1-alpha)*.85f);
            foreach(var renderer in ghost.renderers)if(renderer.enabled)renderer.SetPropertyBlock(ghostProperties);
        }

        AudioSource Music(string label,bool battle)
        {
            const int rate=16000;const float length=16;
            var data=new float[(int)(rate*length)];int[] notes={0,7,10,7,3,7,12,10,0,7,15,12,10,7,3,7};
            var random=new System.Random(battle?271:773);
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/rate,beat=t%.5f;int step=(int)(t/.5f)%notes.Length;
                float frequency=220*Mathf.Pow(2,notes[step]/12f),pluck=Mathf.Exp(-beat*(battle?12:7));
                float melody=(Mathf.Sin(2*Mathf.PI*frequency*t)+.25f*Mathf.Sin(2*Mathf.PI*frequency*2*t))*pluck*.09f;
                float drone=(Mathf.Sin(2*Mathf.PI*55*t)+Mathf.Sin(2*Mathf.PI*82.5f*t))*.022f;
                float drum=battle?Mathf.Sin(2*Mathf.PI*(65*beat-45*beat*beat))*Mathf.Exp(-beat*28)*.23f:0;
                float noise=battle?((float)random.NextDouble()*2-1)*Mathf.Exp(-beat*65)*.045f:0;
                float seam=Mathf.Min(1,Mathf.Min(t,length-t)*18);
                data[i]=(melody+drone+drum+noise)*seam;
            }
            var clip=AudioClip.Create(label,data.Length,1,rate,false);clip.SetData(data,0);sounds[label]=clip;generatedSounds.Add(clip);
            var source=gameObject.AddComponent<AudioSource>();source.clip=clip;source.loop=true;source.spatialBlend=0;source.volume=.13f;source.Play();return source;
        }
        void DisposeImpactEffects()
        {
            StopRumble();
            if(vaporMaterial)Destroy(vaporMaterial);
            if(guardBloom)Destroy(guardBloom);
            if(fractureMaterial)Destroy(fractureMaterial);
            if(quayTrace!=null)
            {
                Destroy(quayTrace.mesh);
                Destroy(quayTrace.renderer.sharedMaterial);
            }
            if(contactStroke)Destroy(contactStroke);
            if(sparkMaterial)Destroy(sparkMaterial);
            Shader.SetGlobalVector("_BladeGlow",Vector4.zero);
            if(relicImpact)Destroy(relicImpact);
            if(vaporTexture)Destroy(vaporTexture);
            if(tideMaterial)Destroy(tideMaterial);
            foreach(var ghost in ghosts)if(ghost!=null)foreach(var mesh in ghost.meshes)Destroy(mesh);
            foreach(var ghost in perfectDodgeGhosts)if(ghost!=null)foreach(var mesh in ghost.meshes)Destroy(mesh);
            if(ghostMaterial)Destroy(ghostMaterial);
            if(perfectDodgeMaterial)Destroy(perfectDodgeMaterial);
            DisposeInkEffects();
        }
        void OnApplicationFocus(bool focus){if(!focus)StopRumble();}
        void OnApplicationPause(bool paused){if(paused)StopRumble();}
    }
}
