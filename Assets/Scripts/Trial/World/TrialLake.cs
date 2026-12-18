using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TomorinTrial
{
    [ExecuteAlways, DefaultExecutionOrder(300)]
    public sealed class TrialLake : MonoBehaviour
    {
        Camera mirror;
        RenderTexture image;
        readonly UniversalRenderPipeline.SingleCameraRequest request=new();
        Matrix4x4 previous;
        float nextRefresh;
        bool town;
        MaterialPropertyBlock block;
        readonly Vector4[] ripples=new Vector4[10];
        readonly Vector4[] activeRipples=new Vector4[10];
        readonly Plane[] frustum=new Plane[6];
        MeshRenderer water;
        internal void Ripple(Vector3 position,float strength)
        {
            int slot=0;
            float weakest=float.MaxValue;
            for(int i=0;i<ripples.Length;i++)
            {
                float amplitude=Amplitude(ripples[i]);
                if(amplitude>=weakest)continue;
                slot=i;weakest=amplitude;
                if(weakest==0)break;
            }
            if(strength>=weakest)ripples[slot]=new Vector4(position.x,position.z,Time.time,strength);
        }

        static float Amplitude(Vector4 wave)
        {
            float fade=Mathf.Max(0,1-(Time.time-wave.z)/(1.25f+.65f*wave.w));
            return wave.w*fade*fade;
        }

        internal void Wader(Vector3 point,Vector3 velocity)
        {
            block.SetVector("_Wader",new Vector4(point.x,point.z,velocity.x,velocity.z));
        }

        internal void Wake(Vector3 point,Vector3 velocity)
        {
            block.SetVector("_Wake",new Vector4(point.x,point.z,velocity.x,velocity.z));
        }

        internal void Flow(Vector3 position,Vector3 forward,float radius,float strength,float lane,float pool=0,TrialBoss boss=null)
        {
            block.SetVector("_Surge",new Vector4(position.x,position.z,radius,strength));
            block.SetVector("_Course",new Vector4(forward.x,forward.z,lane,pool));
            // Reserve space for visible damage fronts before packing the strongest free waves.
            int limit=Application.isMobilePlatform?4:ripples.Length;
            int fronts=boss?boss.WaterWaves(activeRipples,limit):0;
            int count=fronts;
            foreach(var wave in ripples)
            {
                float amplitude=Amplitude(wave);
                if(amplitude<=0)continue;
                float age=Time.time-wave.z;
                int slot=count;
                while(slot>fronts && activeRipples[slot-1].w<amplitude)
                {
                    if(slot<limit)activeRipples[slot]=activeRipples[slot-1];
                    slot--;
                }
                if(slot==limit)continue;
                activeRipples[slot]=new Vector4(wave.x,wave.y,age*(1.45f+1.8f*wave.w),amplitude);
                if(count<limit)count++;
            }
            block.SetFloat("_RippleCount",count);
            if(count>0)block.SetVectorArray("_Ripples",activeRipples);
            water.SetPropertyBlock(block);
        }
        internal void Shadow(Vector3 at,Vector3 direction,float opacity)
        {
            block.SetVector("_FishShadow",new Vector4(at.x,at.z,direction.x,direction.z));
            block.SetFloat("_FishOpacity",opacity);
        }
        float Surface=>transform.position.y-.532f;

        void OnEnable()
        {
            town=Application.isPlaying && gameObject.scene.name=="TomorinWorld" && (Application.isMobilePlatform || TrialPreferences.MobileFrameRate is 0 or >=120);
            water=GetComponent<MeshRenderer>();
            block=new MaterialPropertyBlock();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update+=Preview;
            RenderPipelineManager.beginCameraRendering+=SelectPreview;
#endif
        }
#if UNITY_EDITOR
        RenderTexture sceneImage;
        Matrix4x4 sceneMatrix;

        void SelectPreview(ScriptableRenderContext context,Camera source)
        {
            if(!this || !isActiveAndEnabled || Application.isPlaying || source==mirror)return;
            var texture=source.cameraType==CameraType.SceneView?sceneImage:image;
            if(!texture)return;
            block.SetTexture("_Mirror",texture);
            GetComponent<MeshRenderer>().SetPropertyBlock(block);
        }

        void Preview()
        {
            if(!this || !isActiveAndEnabled || Application.isPlaying || UnityEditor.EditorApplication.isCompiling || UnityEditor.BuildPipeline.isBuildingPlayer)return;
            var view=UnityEditor.SceneView.lastActiveSceneView;
            Render(Camera.main);
            if(!view)return;
            (image,sceneImage)=(sceneImage,image);
            (previous,sceneMatrix)=(sceneMatrix,previous);
            Render(view.camera);
            (image,sceneImage)=(sceneImage,image);
            (previous,sceneMatrix)=(sceneMatrix,previous);
        }
#endif
        void LateUpdate()
        {
            if(!Application.isPlaying)return;
            var source=Camera.main;
            if(!source || !water.enabled || (source.cullingMask & (1<<gameObject.layer))==0)return;
            GeometryUtility.CalculateFrustumPlanes(source,frustum);
            if(GeometryUtility.TestPlanesAABB(frustum,water.bounds))Render(source);
        }

        void Render(Camera source)
        {
            if(!this || !isActiveAndEnabled || !source || source.orthographic || source.transform.position.y<Surface || RenderPipelineManager.currentPipeline is not UniversalRenderPipeline)return;
            var matrix=source.projectionMatrix*source.worldToCameraMatrix;
            bool mobile=Application.isPlaying && Application.isMobilePlatform;
            bool stationary=previous==matrix;
            if(image && image.IsCreated())
            {
                if(stationary && (!Application.isPlaying || Time.timeScale==0))return;
                if(Application.isPlaying && Time.unscaledTime<nextRefresh)return;
            }
            float interval=mobile?(stationary?.065f:.032f):(stationary?.05f:.016f);
            if(town)interval=stationary?.1f:mobile?.065f:.032f;
            nextRefresh=Time.unscaledTime+interval;
            previous=matrix;
            if(!mirror)
            {
                var go=new GameObject("Lake reflection"){hideFlags=HideFlags.HideAndDontSave};
                mirror=go.AddComponent<Camera>();
                mirror.enabled=false;mirror.allowMSAA=false;
                var data=mirror.GetUniversalAdditionalCameraData();
                data.renderShadows=false;data.renderPostProcessing=false;
                data.requiresDepthTexture=false;data.requiresColorTexture=false;
            }
            int width=mobile?288:town && Application.isPlaying?576:768;
            int height=Mathf.Max(128,Mathf.RoundToInt(width/source.aspect));
            if(!image || image.width!=width || image.height!=height)
            {
                ReleaseImage();
                image=new RenderTexture(width,height,16,RenderTextureFormat.DefaultHDR)
                {
                    name="Lake surface",hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp,
                    useMipMap=true,autoGenerateMips=true,filterMode=FilterMode.Trilinear
                };
                image.Create();
                block.SetTexture("_Mirror",image);
                GetComponent<MeshRenderer>().SetPropertyBlock(block);
            }
            var pos=source.transform.position;
            pos.y=2*Surface-pos.y;
            var f=Vector3.Reflect(source.transform.forward,Vector3.up);
            var up=Vector3.Reflect(source.transform.up,Vector3.up);
            mirror.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(f,up));
            mirror.fieldOfView=source.fieldOfView;
            mirror.aspect=source.aspect;
            mirror.nearClipPlane=.1f;mirror.farClipPlane=town?65:140;
            mirror.clearFlags=CameraClearFlags.Skybox;
            mirror.cullingMask=source.cullingMask & ~((1<<4)|(1<<5));
            mirror.ResetProjectionMatrix();
            var view=mirror.worldToCameraMatrix;
            var normal=view.MultiplyVector(Vector3.up);
            var point=view.MultiplyPoint(new Vector3(0,Surface-.015f,0));
            mirror.projectionMatrix=mirror.CalculateObliqueMatrix(new Vector4(normal.x,normal.y,normal.z,-Vector3.Dot(point,normal)));
            request.destination=image;
            RenderPipeline.SubmitRenderRequest(mirror,request);
        }

        void ReleaseImage()
        {
            if(!image)return;
            image.Release();
            if(Application.isPlaying)Destroy(image);else DestroyImmediate(image);
        }

        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update-=Preview;
            RenderPipelineManager.beginCameraRendering-=SelectPreview;
            if(sceneImage)DestroyImmediate(sceneImage);
#endif
            ReleaseImage();
            if(!mirror)return;
            if(Application.isPlaying)Destroy(mirror.gameObject);else DestroyImmediate(mirror.gameObject);
        }
    }
}
