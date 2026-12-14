using UnityEngine;
using UnityEngine.Rendering;

namespace TomorinTrial
{
    public sealed class TrialTownRain : MonoBehaviour
    {
        TrialPlayer player;
        Light fill;
        readonly System.Collections.Generic.List<Light> lamps=new();
        ParticleSystem streaks,splashes,rings;
        Material rain,ring;
        Bounds river;
        float credit;
        int cursor;
        readonly System.Random random=new(824);
        readonly (float time,Vector3 point,Vector3 normal,bool water)[] landings=new (float,Vector3,Vector3,bool)[4096];

        internal void Initialize(TrialPlayer target)
        {
            player=target;
            RenderSettings.fogColor=new Color(.48f,.58f,.68f);
            RenderSettings.fogDensity=.0085f;
            RenderSettings.ambientSkyColor=new Color(.71f,.79f,.9f);
            RenderSettings.ambientEquatorColor=new Color(.54f,.6f,.66f);
            RenderSettings.ambientGroundColor=new Color(.35f,.315f,.29f);
            foreach(var light in FindObjectsByType<Light>())
            {
                if(light.type==LightType.Directional)
                {
                    light.color=new Color(1,.90f,.77f);
                    light.intensity=light.shadows==LightShadows.None?.16f:2.45f;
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
            renderer.lengthScale=1;renderer.velocityScale=gravity==0?.014f:.006f;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        float Sample()=>(float)random.NextDouble();

        void LateUpdate()
        {
            if(!player || Time.deltaTime<=0)return;
            float now=Time.time;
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
            credit+=Mathf.Min(Time.deltaTime,.05f)*(Application.isMobilePlatform?720:1750);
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
                    startSize=.004f+.006f*drop,startColor=new Color(.77f,.84f,.92f,.14f+.26f*drop)},1);
                if(solid || water)landings[cursor++%landings.Length]=(now+duration,water?waterPoint:hit.point,water?Vector3.up:hit.normal,water);
            }
            for(int i=0;i<landings.Length;i++)
            {
                var impact=landings[i];
                if(impact.time==0 || impact.time>now)continue;
                landings[i]=default;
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
            Shader.SetGlobalFloat("_TownBladeDim",0);
            if(fill)fill.enabled=false;
        }
        void OnDestroy(){if(fill)Destroy(fill.gameObject);Destroy(rain);Destroy(ring);}
    }
}
