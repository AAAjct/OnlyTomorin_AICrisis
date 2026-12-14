using UnityEngine;
using UnityEngine.Rendering;

namespace TomorinTrial
{
    public sealed class TrialTownRain : MonoBehaviour
    {
        TrialPlayer player;
        Light fill,sun;
        AudioSource thunder,waterNoise;
        TrialGame world;
        float storm;
        float clock;
        readonly System.Collections.Generic.List<Light> lamps=new();
        ParticleSystem streaks,splashes,rings;
        Material rain,ring;
        Bounds river;
        float credit;
        int pendingDrops;
        readonly System.Random random=new(824);
        readonly (float time,Vector3 point,Vector3 normal,bool water)[] landings=new (float,Vector3,Vector3,bool)[4096];

        internal void Initialize(TrialPlayer target)
        {
            player=target;
            world=target.GetComponentInParent<TrialGame>();
            waterNoise=gameObject.AddComponent<AudioSource>();
            waterNoise.loop=true;waterNoise.volume=0;
            var samples=new float[44100];
            var noise=new System.Random(54);
            float low=0,high=0;
            for(int i=0;i<samples.Length;i++)
            {
                float white=(float)noise.NextDouble()*2-1;
                low+=(white-low)*.034f;high+=(white-high)*.66f;
                samples[i]=(.44f*high+.8f*low)*Mathf.Clamp01(Mathf.Min(i,samples.Length-1-i)/128f);
            }
            waterNoise.clip=AudioClip.Create("河埠雨声",samples.Length,1,22050,false);
            waterNoise.clip.SetData(samples,0);waterNoise.Play();
            foreach(var light in FindObjectsByType<Light>())
            {
                if(light.type==LightType.Directional)
                {
                    light.color=new Color(1,.90f,.77f);
                    light.intensity=light.shadows==LightShadows.None?.16f:2.45f;
                    if(light.shadows!=LightShadows.None)sun=light;
                }
                else if(light.name=="灯影")
                {
                    lamps.Add(light);
                    light.color=light.color.g<.61f?new Color(1,.22f,.16f):
                        light.color.g<.67f?new Color(1,.84f,.39f):new Color(1,.97f,.91f);
                    light.range*=1.36f;
                    light.intensity*=.51f;
                }
            }

            thunder=gameObject.AddComponent<AudioSource>();
            thunder.clip=Resources.Load<AudioClip>("Trial/Audio/TownThunder");
            ApplyWeather(0);
            fill=new GameObject("Traveller fill").AddComponent<Light>();
            fill.transform.SetParent(player.transform,false);
            fill.transform.localPosition=new Vector3(0,1.92f,-.85f);
            fill.type=LightType.Point;
            fill.range=3.65f;
            fill.color=new Color(.74f,.84f,1);
            fill.intensity=.35f;
            fill.shadows=LightShadows.None;

            var roof=new GameObject("Market eaves"){layer=1};
            roof.transform.SetParent(transform,true);
            var cover=roof.AddComponent<MeshCollider>();
            cover.excludeLayers=~0;
            cover.sharedMesh=Resources.Load<Mesh>("Trial/Models/MarketOverhangs");
            var lake=FindAnyObjectByType<TrialLake>();
            if(lake)river=lake.GetComponent<MeshRenderer>().bounds;

            rain=new Material(Resources.Load<Shader>("Trial/VFX/TownRain"));
            ring=new Material(rain);
            ring.SetFloat("_Ring",1);
            streaks=Emitter("Rain",rain,ParticleSystemRenderMode.Stretch,0);
            splashes=Emitter("Rain spray",rain,ParticleSystemRenderMode.Stretch,1.5f);
            rings=Emitter("Rain rings",ring,ParticleSystemRenderMode.HorizontalBillboard,0);
            var size=rings.sizeOverLifetime;size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.1f,1,1));
        }

        ParticleSystem Emitter(string label,Material material,ParticleSystemRenderMode mode,float gravity)
        {
            var obj=new GameObject(label);
            obj.transform.SetParent(transform,false);
            var ps=obj.AddComponent<ParticleSystem>();
            ps.Stop();
            var main=ps.main;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.gravityModifier=gravity;main.maxParticles=landings.Length;
            var emission=ps.emission;emission.enabled=false;
            var shape=ps.shape;shape.enabled=false;
            var fade=ps.colorOverLifetime;fade.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(1,gravity==0 && mode==ParticleSystemRenderMode.Stretch?.95f:0),new GradientAlphaKey(0,1)});
            fade.color=gradient;
            var renderer=obj.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=material;renderer.renderMode=mode;
            renderer.lengthScale=1;renderer.velocityScale=gravity==0?.024f:.006f;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        float Sample()=>(float)random.NextDouble();

        float ApplyWeather(float dt)
        {
            clock=Mathf.Repeat(clock+dt,120);
            float Blend(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,clock));
            float showers=1-Blend(4,16)+Blend(24,34)-Blend(37,49)+Blend(58,72);
            storm=Mathf.MoveTowards(storm,world && world.GateOpen?1:0,dt*.55f);
            showers=Mathf.Max(showers,storm*.86f);
            float mix=world && world.FishEntering?.012f:.12f;
            waterNoise.volume=Mathf.MoveTowards(waterNoise.volume,mix*showers*TrialPreferences.AudioLevel(3),dt*.21f);
            float strike=clock<85?73:clock<96?89:101;
            float age=clock-strike;
            if(age>=.55f && age-dt<.55f)thunder.Play();
            float flash=age<0 || age>1.2f || InkMainMenu.ReducedMotion?0:
                .65f*Mathf.Exp(-age*11)+Mathf.Exp(-Mathf.Abs(age-.23f)*9);
            // Fixed early evening. The weather clock still drives rain and lightning.
            const float night=.38f;
            Shader.SetGlobalVector("_TownWeather",new Vector4(1-night,night,flash,1));
            Shader.SetGlobalFloat("_TownRain",showers);
            RenderSettings.fogColor=Color.Lerp(new Color(.84f,.42f,.29f),new Color(.18f,.27f,.39f),night)+new Color(.36f,.44f,.55f)*flash;
            RenderSettings.fogDensity=.005f+.0035f*showers+.009f*night;
            RenderSettings.ambientSkyColor=Color.Lerp(new Color(.8f,.47f,.39f),new Color(.23f,.34f,.55f),night);
            RenderSettings.ambientEquatorColor=Color.Lerp(new Color(.56f,.31f,.27f),new Color(.13f,.19f,.33f),night);
            RenderSettings.ambientGroundColor=Color.Lerp(new Color(.35f,.19f,.17f),new Color(.07f,.09f,.18f),night);
            if(sun)
            {
                sun.color=Color.Lerp(new Color(1,.48f,.21f),new Color(.51f,.68f,1),night);
                sun.intensity=Mathf.Lerp(1.9f,.78f,night)+4*flash;
            }
            return showers;
        }

        void LateUpdate()
        {
            if(!player || Time.deltaTime<=0)return;
            float now=Time.time;
            float showers=ApplyWeather(Time.deltaTime);
            var center=player.transform.position;
            float nearby=0;
            foreach(var lamp in lamps)
            {
                if(!lamp || !lamp.isActiveAndEnabled)continue;
                float distance=(lamp.transform.position-center-Vector3.up).sqrMagnitude;
                nearby+=lamp.intensity*Mathf.Max(0,1-distance/(lamp.range*lamp.range))/(1+distance);
            }
            float lit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,1.25f,nearby));
            fill.intensity=Mathf.Lerp(fill.intensity,Mathf.Lerp(.35f,.12f,lit),1-Mathf.Exp(-6*Time.deltaTime));
            Shader.SetGlobalFloat("_TownBladeDim",Mathf.Lerp(.12f,.34f,Mathf.InverseLerp(.12f,.35f,fill.intensity)));
            // Trace each drop once. Its lifetime and its splash share the first surface along the wind.
            float gust=.68f+.34f*Mathf.Sin(now*.83f)+.18f*Mathf.Sin(now*2.3f);
            credit+=Mathf.Min(Time.deltaTime,.05f)*(Application.isMobilePlatform?720:1750)*showers;
            for(;credit>=1;credit--)
            {
                float drop=Sample();
                Vector3 velocity=new(gust+.35f*(Sample()-.5f),-6.6f-3.1f*drop,.24f+.26f*Sample());
                float speed=velocity.magnitude;
                var start=center+new Vector3((Sample()-.5f)*18,10,(Sample()-.5f)*18);
                bool solid=Physics.Raycast(start,velocity,out var hit,15,3,QueryTriggerInteraction.Ignore);
                float duration=solid?hit.distance/speed:15/speed;
                float waterTime=(river.center.y-start.y)/velocity.y;
                var waterPoint=start+velocity*waterTime;
                bool water=waterTime>0 && waterTime<duration && river.Contains(waterPoint);
                if(water)duration=waterTime;
                streaks.Emit(new ParticleSystem.EmitParams{position=start,velocity=velocity,startLifetime=duration,
                    startSize=.007f+.008f*drop,startColor=new Color(.77f,.84f,.92f,.21f+.34f*drop)},1);
                if((solid || water) && pendingDrops<landings.Length)
                    landings[pendingDrops++]=(now+duration,water?waterPoint:hit.point,water?Vector3.up:hit.normal,water);
            }
            for(int i=pendingDrops-1;i>=0;i--)
            {
                var impact=landings[i];
                if(impact.time>now)continue;
                landings[i]=landings[--pendingDrops];
                var point=impact.point+impact.normal*.014f;
                if((point-center).sqrMagnitude>100)continue;
                if(impact.water || impact.normal.y>.995f && Sample()<.055f)
                    rings.Emit(new ParticleSystem.EmitParams{position=point,velocity=Vector3.zero,startLifetime=impact.water?.43f:.21f,
                        startSize=impact.water?.19f+.17f*Sample():.09f+.06f*Sample(),startColor=new Color(.64f,.81f,1,impact.water?.34f:.15f)},1);
                if(Sample()>.24f)continue;
                for(int j=0;j<3;j++)
                {
                    float lift=.32f+Sample()*.62f;
                    var kick=impact.normal*lift+new Vector3(Sample()-.5f,0,Sample()-.5f);
                    splashes.Emit(new ParticleSystem.EmitParams{position=point,velocity=kick,startLifetime=lift*.136f,
                        startSize=.008f+.006f*Sample(),startColor=new Color(.78f,.86f,.96f,.25f+.26f*Sample())},1);
                }
            }
        }

        void OnEnable(){Shader.SetGlobalFloat("_TownRain",1);if(fill)fill.enabled=true;}
        void OnDisable()
        {
            Shader.SetGlobalFloat("_TownRain",0);
            Shader.SetGlobalVector("_TownWeather",Vector4.zero);
            if(thunder)thunder.Stop();
            Shader.SetGlobalFloat("_TownBladeDim",0);
            if(fill)fill.enabled=false;
        }
        void OnDestroy(){if(waterNoise)Destroy(waterNoise.clip);if(fill)Destroy(fill.gameObject);Destroy(rain);Destroy(ring);}
    }
}
