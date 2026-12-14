using UnityEngine;

namespace TomorinTrial
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class TrialPreferences
    {
        static float? mouseSensitivity;
        public static float MouseSensitivity
        {
            get => mouseSensitivity ??= TrialSave.GetFloat("Ink.MouseSensitivity",1.5f);
            set { mouseSensitivity=value;TrialSave.SetFloat("Ink.MouseSensitivity",value); }
        }
        static bool? toggleSprint;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache(){mouseSensitivity=null;toggleSprint=null;audioLoaded=false;}
        static bool audioLoaded;
        static readonly float[] audioLevels={1,1,1,1};
        public static float AudioLevel(int category)
        {
            if(!audioLoaded){for(int i=0;i<audioLevels.Length;i++)audioLevels[i]=Mathf.Clamp01(TrialSave.GetFloat("Ink.Sfx."+i,1));audioLoaded=true;}
            return audioLevels[Mathf.Clamp(category,0,3)];
        }
        public static void SetAudioLevel(int category,float value)
        {AudioLevel(0);category=Mathf.Clamp(category,0,3);audioLevels[category]=Mathf.Clamp01(value);TrialSave.SetFloat("Ink.Sfx."+category,audioLevels[category]);}
        public static bool ToggleSprint
        {
            get => toggleSprint ?? (toggleSprint=TrialSave.GetInt("Ink.ToggleSprint",1)!=0).Value;
            set { toggleSprint=value;TrialSave.SetInt("Ink.ToggleSprint",value?1:0);TrialSave.Save(); }
        }
        public static string SprintCaption => "奔跑模式："+(ToggleSprint?"切换":"长按");
        // Keep the saved key so existing installations retain their preference.
        // Zero means unlimited.
        public static int MobileFrameRate
        {
            get
            {
                int saved=TrialSave.GetInt("Ink.MobileFrameRate",Application.isMobilePlatform?60:120);
                return saved is 0 or 30 or 60 or 90 or 120 or 144 ? saved : 120;
            }
        }
        public static bool VibrationEnabled
        {
            get=>TrialSave.GetInt("Ink.Vibration",1)!=0;
            set{TrialSave.SetInt("Ink.Vibration",value?1:0);TrialSave.Save();}
        }

        public static bool VSyncEnabled
        {
            get=>TrialSave.GetInt("Ink.VSync",0)!=0;
            set{TrialSave.SetInt("Ink.VSync",value?1:0);TrialSave.Save();ApplyMobileFrameRate();}
        }
        public static string MobileFrameCaption => "帧率限制："+(MobileFrameRate==0?"无限制":MobileFrameRate+" FPS");
        public static void CycleMobileFrameRate()
        {
            int next=MobileFrameRate switch {30=>60,60=>90,90=>120,120=>144,144=>0,_=>30};
            TrialSave.SetInt("Ink.MobileFrameRate",next);
            TrialSave.Save();ApplyMobileFrameRate();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void ApplyMobileFrameRate()
        {
            QualitySettings.vSyncCount=VSyncEnabled?1:0;
            int requested=MobileFrameRate;
            Application.targetFrameRate=(VSyncEnabled && !Application.isMobilePlatform) || requested==0?-1:requested;
        }
    }
}
