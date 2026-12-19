using UnityEngine;
using UnityEngine.Rendering;

namespace TomorinTrial
{
    public sealed class TrialTownRain : MonoBehaviour
    {
        TrialPlayer player;
        Light sun;
        float bladeLight=.35f;
        AudioSource thunder,waterNoise;
        TrialGame world;
        float storm;
        float clock;
        readonly System.Collections.Generic.List<Light> lamps=new();
        ParticleSystem streaks,splashes,rings;
        Material rain,ring;
        Bounds river;
        Collider waterFloor;
        Texture2D impacts;
        const int Grid=64;
        readonly Color[] drops=new Color[Grid*Grid];
        float credit;
        int pendingDrops;
        float nextImpactUpload;
        bool impactsChanged;
        readonly System.Random random=new(824);
        readonly (float time,Vector3 point,Vector3 normal,bool water,float energy)[] landings=new (float,Vector3,Vector3,bool,float)[6144];

        internal void Initialize(TrialPlayer target)
        {
            player=target;
            world=target.GetComponentInParent<TrialGame>();
            waterNoise=gameObject.AddComponent<AudioSource>();
            waterNoise.loop=true;waterNoise.volume=0;
            waterNoise.clip=Resources.Load<AudioClip>("Trial/Audio/TownRain");waterNoise.Play();
            foreach(var light in FindObjectsByType<Light>())
            {
                if(light.type==LightType.Directional)
                {
                    light.color=new Color(1,.90f,.77f);
                    light.intensity=light.shadows==LightShadows.None?.16f:2.45f;
                    if(light.shadows!=LightShadows.None)
                    {
                        sun=light;
                        sun.transform.rotation=Quaternion.Euler(32,116,0);
                        sun.shadowStrength=.97f;
                    }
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
            var roof=new GameObject("Market eaves"){layer=1};
            roof.transform.SetParent(transform,true);
            var cover=roof.AddComponent<MeshCollider>();
            cover.excludeLayers=~0;
            cover.sharedMesh=Resources.Load<Mesh>("Trial/Models/MarketOverhangs");
            var lake=FindAnyObjectByType<TrialLake>();
            if(lake)
            {
                river=lake.GetComponent<MeshRenderer>().bounds;
                foreach(var c in world.World.Root.GetComponentsInChildren<BoxCollider>(true))
                    if(c.name=="踏水"){waterFloor=c;break;}
                // One recent impact per half-metre cell. World coordinates reject wrapped neighbours.
                impacts=new Texture2D(Grid,Grid,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point};
                impacts.SetPixels(drops);impacts.Apply(false);
                Shader.SetGlobalTexture("_RainImpacts",impacts);
            }

            rain=new Material(Resources.Load<Shader>("Trial/VFX/TownRain"));
            ring=new Material(rain);
            ring.SetFloat("_Ring",1);
            streaks=Emitter("Rain",rain,ParticleSystemRenderMode.Stretch,0);
            splashes=Emitter("Rain spray",rain,ParticleSystemRenderMode.Stretch,1f);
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
                new[]{new GradientAlphaKey(1,gravity==0 && mode==ParticleSystemRenderMode.Stretch?.96f:0),new GradientAlphaKey(0,1)});
            fade.color=gradient;
            var renderer=obj.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=material;renderer.renderMode=mode;
            // Exposure time controls travel blur independently of drop diameter.
            renderer.lengthScale=1;renderer.velocityScale=gravity==0?.019f:.008f;
            renderer.freeformStretching=true;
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
            showers=Mathf.Max(Mathf.Lerp(.48f,1,showers),storm*.86f);
            float mix=world && world.FishEntering?.012f:world && world.GateOpen?.045f:.12f;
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
            RenderSettings.ambientEquatorColor=Color.Lerp(new Color(.56f,.31f,.27f),new Color(.18f,.255f,.4f),night);
            RenderSettings.ambientGroundColor=Color.Lerp(new Color(.35f,.19f,.17f),new Color(.07f,.09f,.18f),night);
            if(sun)
            {
                sun.color=Color.Lerp(new Color(1,.73f,.46f),new Color(.58f,.74f,1),night);
                sun.intensity=Mathf.Lerp(3.65f,1.45f,night)+4*flash;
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
            bladeLight=Mathf.Lerp(bladeLight,Mathf.Lerp(.35f,.12f,lit),1-Mathf.Exp(-6*Time.deltaTime));
            Shader.SetGlobalFloat("_TownBladeDim",Mathf.Lerp(.12f,.34f,Mathf.InverseLerp(.12f,.35f,bladeLight)));
            // Trace each drop once. Its lifetime and its splash share the first surface along the wind.
            float gust=1.15f+.68f*Mathf.Sin(now*.83f)+.28f*Mathf.Sin(now*2.3f);
            float crosswind=.32f+.46f*Mathf.Sin(now*.59f);
            credit+=(TrialGraphicsBudget.Performance?Mathf.Min(Time.deltaTime*720,16):Mathf.Min(Time.deltaTime,.05f)*2750)*showers;
            for(;credit>=1;credit--)
            {
                float drop=Sample();
                drop*=drop;
                float azimuth=Sample()*Mathf.PI*2;
                float radius=Mathf.Sqrt(Sample())*(Sample()<.62f?9:26);
                var target=center+new Vector3(Mathf.Cos(azimuth),0,Mathf.Sin(azimuth))*radius;
                float wind=gust+.36f*Mathf.Sin(.43f*target.x+.29f*target.z-now*1.7f);
                Vector3 velocity=new(wind*(1.15f-.35f*drop),-7.3f-3.6f*drop,crosswind+.4f*(Sample()-.5f));
                float speed=velocity.magnitude;
                var start=target-velocity*(11/-velocity.y);
                bool solid=Physics.Raycast(start,velocity,out var hit,15,3,QueryTriggerInteraction.Ignore);
                float duration=solid?hit.distance/speed:15/speed;
                float waterTime=(river.center.y-start.y)/velocity.y;
                var waterPoint=start+velocity*waterTime;
                bool water=impacts && waterTime>0 && river.Contains(waterPoint) &&
                    (waterTime<duration || solid && hit.collider==waterFloor);
                if(water)duration=waterTime;
                streaks.Emit(new ParticleSystem.EmitParams{position=start,velocity=velocity,startLifetime=duration,
                    startSize=.016f+.014f*drop,startColor=new Color(.78f,.88f,1,.17f+.36f*drop)},1);
                if((solid || water) && pendingDrops<landings.Length)
                    landings[pendingDrops++]=(now+duration,water?waterPoint:hit.point,water?Vector3.up:hit.normal,water,drop);
            }
            for(int i=pendingDrops-1;i>=0;i--)
            {
                var impact=landings[i];
                if(impact.time>now)continue;
                landings[i]=landings[--pendingDrops];
                var point=impact.point+impact.normal*.014f;
                if((point-center).sqrMagnitude>196)continue;
                float energy=.5f+.5f*impact.energy;
                if(impact.water)
                {
                    int x=Mathf.FloorToInt(point.x*2)&(Grid-1),z=Mathf.FloorToInt(point.z*2)&(Grid-1);
                    drops[z*Grid+x]=new Color(point.x,point.z,now,energy);
                    impactsChanged=true;
                }
                else if(impact.normal.y>.98f && impact.energy>.55f)
                    rings.Emit(new ParticleSystem.EmitParams{position=point,velocity=Vector3.zero,startLifetime=.12f+.13f*energy,
                        startSize=.06f+.11f*energy,startColor=new Color(.82f,.9f,1,.32f*energy)},1);
                if(Sample()>(impact.water?.52f:.46f)*energy)continue;
                float angle=Sample()*Mathf.PI*2;
                for(int j=0;j<3;j++)
                {
                    angle+=1.7f+Sample()*.8f;
                    float lift=(.48f+Sample()*.92f)*energy;
                    var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    var kick=impact.normal*lift+Vector3.ProjectOnPlane(radial,impact.normal)*(.24f+.55f*Sample());
                    splashes.Emit(new ParticleSystem.EmitParams{position=point,velocity=kick,startLifetime=2*lift/9.81f,
                        startSize=.009f+.012f*Sample(),startColor=new Color(.82f,.91f,1,.49f+.35f*Sample())},1);
                }
            }
            if(impactsChanged && now>=nextImpactUpload)
            {
                impacts.SetPixelData(drops,0);impacts.Apply(false);
                nextImpactUpload=now+(TrialGraphicsBudget.Performance?1f/24:1f/60);
                impactsChanged=false;
            }
        }

        void OnEnable(){if(impacts)Shader.SetGlobalTexture("_RainImpacts",impacts);Shader.SetGlobalFloat("_TownRain",1);}
        void OnDisable()
        {
            Shader.SetGlobalTexture("_RainImpacts",null);
            Shader.SetGlobalFloat("_TownRain",0);
            Shader.SetGlobalVector("_TownWeather",Vector4.zero);
            if(thunder)thunder.Stop();
            Shader.SetGlobalFloat("_TownBladeDim",0);
        }
        void OnDestroy(){Destroy(impacts);Destroy(rain);Destroy(ring);}
    }
}
