using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TomorinTrial
{
    // A runtime clone preserves the authored pipeline asset and restores it on exit.
    public sealed class TrialGraphicsBudget : MonoBehaviour
    {
        UniversalRenderPipelineAsset original,runtime;
        RenderPipelineAsset previousQualityPipeline;
        public static bool Performance=>Application.isMobilePlatform;
        static bool HighRefresh=>TrialPreferences.MobileFrameRate is 0 or >=120;
        public static float EffectDensity=>Performance?.55f:.8f;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install(){var go=new GameObject("Graphics budget");DontDestroyOnLoad(go);go.AddComponent<TrialGraphicsBudget>();}
        void Awake()
        {
            original=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;if(!original)return;
            previousQualityPipeline=QualitySettings.renderPipeline;
            runtime=Instantiate(original);runtime.name=original.name+" (runtime budget)";
            // Bound the 3D pixel cost on high-DPI phones without scaling the overlay UI.
            runtime.renderScale=Performance?Mathf.Min(.75f,720f/Mathf.Max(1,Mathf.Min(Screen.width,Screen.height))):1;
            if(Performance)runtime.msaaSampleCount=1;
            runtime.shadowDepthBias=Mathf.Max(.65f,runtime.shadowDepthBias);
            runtime.cascadeBorder=.2f;
            runtime.shadowDistance=Performance?18:26;
            runtime.shadowCascadeCount=Performance || HighRefresh?1:2;
            if(Performance || HighRefresh)
            {
                runtime.mainLightShadowmapResolution=1024;
                if(Performance)runtime.maxAdditionalLightsCount=Mathf.Min(2,runtime.maxAdditionalLightsCount);
            }
            // No project shader samples scene colour; skip the opaque colour copy.
            runtime.supportsCameraOpaqueTexture=false;
            runtime.supportsCameraDepthTexture=false;
            runtime.useSRPBatcher=true;
            QualitySettings.renderPipeline=runtime;
            ApplySceneEffects();
        }
        void OnEnable(){SceneManager.sceneLoaded+=SceneLoaded;}
        void OnDisable(){SceneManager.sceneLoaded-=SceneLoaded;}
        void SceneLoaded(Scene scene,LoadSceneMode mode){ApplySceneEffects();}
        void ApplySceneEffects()
        {
            // Temporal AA needs a single-sample colour buffer.
            if(runtime && !Performance)
            {
                bool world=SceneManager.GetActiveScene().name=="TomorinWorld";
                runtime.renderScale=world && !HighRefresh?Mathf.Clamp(1440f/Mathf.Max(1,Screen.height),1,4f/3f):1;
                runtime.msaaSampleCount=world?1:original.msaaSampleCount;
                runtime.shadowDistance=world && !HighRefresh?32:26;
                runtime.shadowCascadeCount=HighRefresh?1:2;
                runtime.mainLightShadowmapResolution=HighRefresh?1024:world?2048:original.mainLightShadowmapResolution;
            }
            foreach(var camera in Camera.allCameras)ApplyCamera(camera);
            foreach(var volume in FindObjectsByType<Volume>())
                if(volume.sharedProfile && (volume.name is "NightAtmosphere" or "Night atmosphere") && volume.profile.TryGet<Bloom>(out var bloom))bloom.active=!Performance;
        }
        public static void ApplyCamera(Camera camera)
        {
            var data=camera.GetUniversalAdditionalCameraData();
            if(!Performance && camera.gameObject.scene.name=="TomorinWorld" && camera.CompareTag("MainCamera"))
            {
                data.antialiasing=AntialiasingMode.TemporalAntiAliasing;
                data.taaSettings.quality=HighRefresh?TemporalAAQuality.Medium:TemporalAAQuality.VeryHigh;
                data.taaSettings.baseBlendFactor=.88f;
                data.taaSettings.mipBias=0;
                data.taaSettings.contrastAdaptiveSharpening=.55f;
                return;
            }
            if(!Performance)data.antialiasingQuality=HighRefresh?AntialiasingQuality.Medium:AntialiasingQuality.High;
            data.antialiasing=!Performance?AntialiasingMode.SubpixelMorphologicalAntiAliasing:AntialiasingMode.FastApproximateAntialiasing;
        }
        void OnDestroy(){if(runtime){if(QualitySettings.renderPipeline==runtime)QualitySettings.renderPipeline=previousQualityPipeline;Destroy(runtime);}}
    }
}
