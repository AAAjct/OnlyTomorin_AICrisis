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
            public readonly List<MeshRenderer> renderers=new List<MeshRenderer>();public float until,lifetime,strength;
        }
        readonly ArcEffect[] arcs=new ArcEffect[16];
        readonly GhostFrame[] ghosts=new GhostFrame[5];
        readonly GhostFrame[] perfectDodgeGhosts=new GhostFrame[8];
        readonly List<Material> ghostSlots=new List<Material>();
        static readonly Color PerfectDodgeTint=new Color(.24f,.78f,1.18f);
        readonly Vector3[] slashPoints=new Vector3[49];
        MaterialPropertyBlock ghostProperties;
        Material ghostMaterial,perfectDodgeMaterial;
        AudioSource courtMusic,bossMusic;
        float rumbleUntil,rumbleStrength,slowUntil;
        Gamepad rumblingGamepad;
        int nextArc,nextGhost,nextPerfectDodgeGhost;
        public void SlowMotion(float seconds){slowUntil=Mathf.Max(slowUntil,Time.unscaledTime+seconds);}

        ParticleSystem hotSparks,vapor;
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
        static float ContactDuration(TrialCombatEvent hit,float fallback)=>
            hit.amount==TrialCombatEvent.BlinkSlashImpact?TrialCombatEvent.BlinkSlashHitStop:
            hit.amount>0 && hit.amount<=.15f?hit.amount:fallback;

        void CutImpact(TrialCombatEvent hit,bool heavy,bool finish)
        {
            Vector3 side=Vector3.Cross(Vector3.up,hit.forward).normalized;
            if(side.sqrMagnitude<.01f)side=Vector3.right;
            var attacker=TrialNetworkManager.SessionActive?TrialNetworkManager.Current.PlayerById(hit.player):game.Player;
            bool guard=hit.cue==TrialCombatCue.Parry;
            bool secondary=hit.amount==TrialCombatEvent.ContactOnlyImpact;
            int move=!guard && attacker?attacker.Combo:0;
            TrialEnemy boss=null;
            if(!guard)
                for(int i=0;i<game.Enemies.Count;i++)
                {
                    var enemy=game.Enemies[i];
                    if(enemy && enemy.IsBoss && (enemy.transform.position+Vector3.up-hit.position).sqrMagnitude<.49f)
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
            if(move==2 || move==TrialPlayer.ThreadPierce)axis=hit.forward;
            float size=secondary?.55f:finish?1.7f:heavy?1.23f:.82f;
            Vector3 point=guard?hit.position:hit.position-hit.forward*.26f;
            bool onBlade=bossHit && attacker && attacker.GetComponent<TrialRig>().MarkBossContact(hit.position,ref point);
            if(bossHit && !onBlade)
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
                var tangent=game.CameraRig.transform.right;
                var cut=(tangent+game.CameraRig.transform.up*slope).normalized;
                axis=cut;
                var glint=Ribbon(new Color(1,.37f,.025f),1.05f*size,.22f,5,boss:true);
                for(int i=0;i<5;i++)RibbonPoint(glint,i,point+cut*((i-2)*size*.74f));
            }
            if(!guard)
            {
                bool kill=hit.cue==TrialCombatCue.Kill;
                if(game.Level==TrialLevel.BigFish)Burst(point,new Color(.78f,1,.88f),heavy?15:7);
                else Burst(point,kill?new Color(1,.4f,.12f):new Color(1,.85f,.6f),kill?32:heavy?12:6);
                if(secondary)return;
            }
            PressureBurst(point,hit.forward,size*.77f);
            for(int j=bossHit?1:0;j<2;j++)
            {
                Vector3 ray=j==0?axis:bossHit?Vector3.Cross(axis,game.CameraRig.transform.forward):Vector3.Cross(axis,hit.forward)+Vector3.up*.28f;
                var line=Ribbon(new Color(1,.64f,.16f),size*(j==0?.68f:.44f),j==0?.16f:.12f,5,true,bossHit);
                for(int k=0;k<5;k++)RibbonPoint(line,k,point+ray*((k-2)*size*(j==0?.82f:.38f)));
            }
            int count=bossHit?(finish?72:heavy?54:36):finish?34:heavy?23:14;
            if(TrialGraphicsBudget.Performance)count=bossHit?count/2:7;
            if(bossHit && OverWater(point))
                SurfaceSplash(point,side*(left?2:-2)-hit.forward*.7f,heavy?.82f:.46f,heavy?22:12);
            for(int i=0;i<count;i++)
            {
                float a=i*2.39996f;
                Vector3 cone=side*Mathf.Cos(a)+Vector3.up*Mathf.Sin(a);
                Vector3 fan=guard?Vector3.zero:side*(left?1:-1)+Vector3.up*.52f;
                Vector3 direction=cone*(i%4==0?1.4f:.66f)+fan-hit.forward*(.18f+i%4*.14f);
                bool fleck=bossHit && i%3!=0;
                if(fleck)direction=cone*1.2f+fan*.38f-hit.forward*(.12f+i%5*.15f);
                float speed=fleck?2+i*7%6:i%3==0?17:4+i*7%10;
                var spark=new ParticleSystem.EmitParams{
                    position=point+direction*.08f,velocity=direction.normalized*(speed*size),
                    startLifetime=(fleck?.24f:.085f)+i%8*.029f,startSize=.049f+i%5*.012f,
                    startColor=bossHit && i%3==0?new Color(1,.9f,.56f):fleck?new Color(1,.43f,.06f):new Color(1,.64f,.16f)};
                hotSparks.Emit(spark,1);
            }
            if(!TrialGraphicsBudget.Performance && !Application.isMobilePlatform && !InkMainMenu.ReducedMotion)
            {
                contactLight.transform.position=point-hit.forward*.42f;
                contactLight.color=new Color(1,.54f,.23f);
                lightPeak=size*4.2f;contactLight.intensity=lightPeak;lightUntil=Time.unscaledTime+.115f;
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
            bossGlow=new Material(signatureMaterial){renderQueue=3021};
            bossGlow.SetInt("_DepthTest",(int)UnityEngine.Rendering.CompareFunction.Always);
            bossGlow.SetInt("_StencilTest",(int)UnityEngine.Rendering.CompareFunction.NotEqual);
            var renderer=hotSparks.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=signatureMaterial;
            renderer.renderMode=ParticleSystemRenderMode.Stretch;renderer.velocityScale=.056f;renderer.lengthScale=1.8f;
            ghostProperties=new MaterialPropertyBlock();
            ghostMaterial=new Material(InkMaterial);ghostMaterial.SetFloat("_Feather",0);
            for(int i=0;i<arcs.Length;i++)
            {
                var obj=new GameObject("Impact slash "+i);obj.transform.SetParent(transform,false);
                var line=obj.AddComponent<LineRenderer>();line.sharedMaterial=particles;line.useWorldSpace=true;line.positionCount=slashPoints.Length;line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;line.enabled=false;
                arcs[i]=new ArcEffect{line=line};
            }
            CreateSound("impactHeavy",.38f,62,.65f,2);CreateSound("finish",.65f,46,.65f,2);
            CreateSound("blink",.36f,260,.3f,1);CreateSound("counter",.7f,1140,.42f,3);
            courtMusic=Music("Courtyard · dusk strings",false);bossMusic=Music("Deep tide · battle drums",true);bossMusic.volume=0;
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
        void TerraceClashSparks(Vector3 point,Vector3 forward,bool broken,bool parry)
        {
            Vector3 side=Vector3.Cross(Vector3.up,forward).normalized;
            int count=TrialGraphicsBudget.Performance || Application.isMobilePlatform?4:broken?12:parry?8:5;
            for(int i=0;i<count;i++)
            {
                float angle=i*2.39996f;
                float spread=.50f+(i*7%11)*.085f;
                Vector3 step=(side*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle)+forward*.22f)*spread*(broken?1.35f:1);
                var spark=Ribbon(new Color(1,.57f,.12f),broken?.61f:.39f,.13f+i%3*.024f,3,true);
                RibbonPoint(spark,0,point+step*.14f);
                RibbonPoint(spark,1,point+step*.64f);
                RibbonPoint(spark,2,point+step-Vector3.up*.12f);
            }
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

        internal void PerfectDodgeAfterimage(TrialPlayer player,Vector3 offset,int step)
        {
            if(!perfectDodgeMaterial)
            {
                var shader=Resources.Load<Shader>("Trial/VFX/PerfectDodgeGhost");
                perfectDodgeMaterial=new Material(shader?shader:ghostMaterial.shader);
            }
            bool limited=Application.isMobilePlatform || TrialGraphicsBudget.Performance;
            int index=nextPerfectDodgeGhost++%(limited?4:perfectDodgeGhosts.Length);
            CaptureGhost(player,ref perfectDodgeGhosts[index],perfectDodgeMaterial,offset,.58f-step*.045f,.82f-step*.09f,true);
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
            while(ghost.meshes.Count<skins.Length)
            {
                var obj=new GameObject("Ghost mesh");obj.transform.SetParent(ghost.root.transform,false);
                var mesh=new Mesh{name="Baked blink silhouette"};mesh.MarkDynamic();obj.AddComponent<MeshFilter>().sharedMesh=mesh;ghost.meshes.Add(mesh);
                var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;ghost.renderers.Add(renderer);
            }
            ghost.lifetime=lifetime;ghost.strength=strength;ghost.until=Time.unscaledTime+lifetime;
            for(int i=0;i<ghost.meshes.Count;i++)
            {
                var renderer=ghost.renderers[i];
                var skin=i<skins.Length?skins[i]:null;
                renderer.enabled=skin && skin.sharedMesh && skin.enabled && skin.gameObject.activeInHierarchy;
                if(!renderer.enabled)continue;
                skin.BakeMesh(ghost.meshes[i],true);
                var t=renderer.transform;
                t.SetPositionAndRotation(skin.transform.position+offset,skin.transform.rotation);
                t.localScale=skin.transform.lossyScale;
                if(dodgeTrail)
                {
                    renderer.GetSharedMaterials(ghostSlots);
                    int slots=ghost.meshes[i].subMeshCount;
                    if(ghostSlots.Count==slots)continue;
                    ghostSlots.Clear();
                    for(int slot=0;slot<slots;slot++)ghostSlots.Add(material);
                    renderer.SetSharedMaterials(ghostSlots);
                }
            }
            ghost.root.SetActive(true);
            PaintGhost(ghost,1);
        }

        internal void PerfectDodgeWake(Vector3 from,Vector3 to,int step)
        {
            Vector3 side=Vector3.Cross(Vector3.up,(to-from).normalized);
            int strands=TrialGraphicsBudget.Performance || Application.isMobilePlatform?1:2;
            for(int strand=0;strand<strands;strand++)
            {
                var ribbon=Ribbon(PerfectDodgeTint,strand==0?.10f:.055f,.32f-step*.032f,9);
                float offset=strand==0?-.32f:.34f;
                for(int i=0;i<9;i++)
                {
                    float t=i/8f;
                    Vector3 point=Vector3.Lerp(from,to,t)+side*(offset*(1-.6f*t));
                    point.y+=.54f+strand*.26f+Mathf.Sin(t*Mathf.PI)*.12f;
                    RibbonPoint(ribbon,i,point);
                }
            }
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
            {Sound("heal",value.position);if(local)game.Hud.HealFlash();return true;}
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
                    game.CameraRig.CutRecoil(kill || finish?1:heavy?.72f:game.Level==TrialLevel.BigFish?.48f:.34f);
                    Rumble(finish?.65f:heavy?.5f:.18f,kill || finish?.9f:.55f,finish?.14f:heavy?.10f:.06f);
                }
                return true;
            }
            if(cue==TrialCombatCue.PerfectDodge)
            {
                var actor=TrialNetworkManager.SessionActive?TrialNetworkManager.Current.PlayerById(value.player):game.Player;
                if(actor)actor.ShowPerfectDodge(value.position-Vector3.up);
                InkBloom(value.position,Vector3.up*.3f,.85f,new Color(.12f,.43f,.67f,.54f));
                Burst(value.position,PerfectDodgeTint,16);
                Sound("blink",value.position,.88f);
                if(local)
                {
                    if(!TrialNetworkManager.SessionActive && !InkMainMenu.ReducedMotion)perfectDodgeSlowUntil=Time.unscaledTime+.34f;
                    game.CameraRig.Pulse(3);Rumble(.10f,.80f,.14f);
                    game.Hud.Flash(new Color(.34f,.78f,1,.10f));
                    game.Hud.Notify(game.Level==TrialLevel.BigFish?"完美闪避 · 轻：闪身横斩 / 重：返潮斩":"完美闪避 · 轻：闪身横斩 / 重：后跃落劈雷吼炮·雷龙",1.8f);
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
            float brightness=Mathf.Clamp01((lightUntil-Time.unscaledTime)/.115f);
            if(contactLight.intensity>0)contactLight.intensity=lightPeak*brightness*brightness;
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
            if(courtMusic && bossMusic)
            {
                bool battle=game.IsArena || (game.Enemies.Count>0 && game.Enemies[game.Enemies.Count-1] && game.Enemies[game.Enemies.Count-1].Awakened);
                courtMusic.volume=Mathf.MoveTowards(courtMusic.volume,battle?.055f:.13f,Time.unscaledDeltaTime*.1f);
                bossMusic.volume=Mathf.MoveTowards(bossMusic.volume,battle?.20f:0,Time.unscaledDeltaTime*.13f);
            }
        }

        void FadeGhosts(GhostFrame[] frames)
        {
            foreach(var ghost in frames)if(ghost!=null && ghost.root.activeSelf)
            {
                float alpha=Mathf.Clamp01((ghost.until-Time.unscaledTime)/ghost.lifetime);
                if(alpha<=0)ghost.root.SetActive(false);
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
            if(bossGlow)Destroy(bossGlow);
            if(contactStroke)Destroy(contactStroke);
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
