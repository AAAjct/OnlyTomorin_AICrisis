using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace TomorinTrial
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    [ExecuteAlways]
    [RequireComponent(typeof(AudioSource))]
    public sealed partial class InkWeather : MonoBehaviour
    {
        AudioSource music;
        float elapsed, windPhase;
        Vector2 look;
        public float Fade { get; set; }

        const float StartTime = 0;
        static InkWeather returning;
        internal bool Continuing { get; private set; }

        internal static InkWeather ReturnBackdrop(Camera camera, GameObject prefab)
        {
            var stage = Instantiate(prefab);
            int layer = LayerMask.NameToLayer("UI");
            foreach (var child in stage.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = layer;
            camera.cullingMask = 1 << layer;
            camera.GetUniversalAdditionalCameraData().volumeLayerMask = camera.cullingMask;
            camera.transform.SetPositionAndRotation(new Vector3(.1f,.56f,-3.6f), Quaternion.Euler(-9,0,0));
            camera.fieldOfView = 37;
            camera.nearClipPlane = .3f;
            camera.farClipPlane = 70;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;

            var audio = new GameObject("Valley music");
            DontDestroyOnLoad(audio);
            returning = audio.AddComponent<InkWeather>();
            return returning;
        }

        void OnEnable()
        {
            if (!Application.IsPlaying(gameObject))
            {
                if (gameObject.scene.isLoaded) ApplySky(StartTime, true);
                return;
            }
            if (returning)
            {
                Continuing = true;
                music = returning.music;
                elapsed = returning.elapsed;
                windPhase = returning.windPhase;
                look = returning.look;
                returning.enabled = false;
                Destroy(returning);
                returning = null;
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(music.gameObject, gameObject.scene);
                music.transform.SetParent(transform, false);
                return;
            }
            music = GetComponent<AudioSource>();
            music.clip = Resources.Load<AudioClip>("UI/AfterRain");
            music.loop = true;
            music.volume = .68f;
            music.time = StartTime;
            music.Play();
            ApplySky(StartTime, true);
        }

        void LateUpdate()
        {
            if (!Application.IsPlaying(gameObject))
            {
                ApplySky(StartTime, true);
                return;
            }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f/30);
            elapsed += dt;
            Vector2 target = Vector2.zero;
            if (Mouse.current != null && !InkMainMenu.ReducedMotion)
            {
                Vector2 pointer = Mouse.current.position.ReadValue();
                target = new Vector2(2*Mathf.Clamp01(pointer.x/Screen.width)-1, Mathf.Clamp01(pointer.y/Screen.height)-.5f);
            }
            look = Vector2.Lerp(look,target,1-Mathf.Exp(-dt*5));
            Shader.SetGlobalVector("_ValleyLook",look);
            ApplySky(music.isPlaying ? music.time : (elapsed + StartTime) % 40, InkMainMenu.ReducedMotion);
            music.volume = .68f * (1-Fade);
        }

        void ApplySky(float t, bool still)
        {
            float dawn = Mathf.SmoothStep(0,1,(t-15)/7);
            float sunset = Mathf.SmoothStep(0,1,(t-28)/6);
            float nightfall = Mathf.SmoothStep(0,1,(t-34)/5);
            float dusk = sunset - nightfall;
            float night = 1 - dawn + nightfall;
            if (!still) windPhase += Mathf.Min(Time.unscaledDeltaTime, 1f/30) * (.42f + .63f*dusk + 1.94f*night);
            float flash = still ? 0 : Pulse(t-3.12f) + Pulse(t-13.98f) + Pulse(t-37.47f);
            Shader.SetGlobalVector("_ValleyWeather",new Vector4(still ? 0 : elapsed,dawn-sunset,flash*night,Fade));
            Shader.SetGlobalVector("_ValleySeason",new Vector4(dusk,night,night+.43f*dusk,still ? 0 : windPhase));
        }

        static float Pulse(float t)
        {
            if (t < 0 || t > 1.4f) return 0;
            return .52f*Mathf.Exp(-t*8) + .76f*Mathf.Exp(-Mathf.Abs(t-.21f)*13);
        }

        void OnDisable()
        {
            Shader.SetGlobalVector("_ValleyLook", Vector4.zero);
            Shader.SetGlobalVector("_ValleyWeather", Vector4.zero);
            Shader.SetGlobalVector("_ValleySeason", Vector4.zero);
        }
    }
}
