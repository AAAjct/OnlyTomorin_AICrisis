using Esper.ESave;
using Esper.ESave.Threading;
using UnityEngine;

namespace TomorinTrial
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class TrialSave
    {
        const string MigrationKey = "PlayerPrefsImported";
        static SaveFile file;
        static bool dirty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            file = null;
            dirty = false;
            Application.quitting -= Save;
            Application.quitting += Save;
        }

        static SaveFile File
        {
            get
            {
                if (file != null) return file;
                file = new SaveFile(new SaveFileSetupData
                {
                    fileName = "InkSettings",
                    filePath = string.Empty,
                    addToStorage = false
                });
                ImportLegacyPreferences();
                return file;
            }
        }

        static void ImportLegacyPreferences()
        {
            if (file.HasData(MigrationKey)) return;

            foreach (var key in new[] { "Ink.ToggleSprint", "Ink.MobileFrameRate", "Ink.Vibration", "Ink.VSync",
                "Ink.ReducedMotion", "Ink.Outfit", "Ink.Port" })
                if (PlayerPrefs.HasKey(key) && !file.HasData(key)) SetInt(key, PlayerPrefs.GetInt(key));

            foreach (var key in new[] { "Ink.Name", "Ink.RoomName", "Ink.Address", "Ink.PublicEndpoint" })
                ImportLegacyString(key);
            foreach (var entry in TrialBindings.Entries)
                for (int slot = 0; slot < entry.Defaults.Length; slot++)
                    ImportLegacyString(TrialBindings.Key(entry, slot));

            if (PlayerPrefs.HasKey("Ink.Volume") && !file.HasData("Ink.Volume"))
                SetFloat("Ink.Volume", PlayerPrefs.GetFloat("Ink.Volume"));
            for (int category = 0; category < 4; category++)
            {
                var key = "Ink.Sfx." + category;
                if (PlayerPrefs.HasKey(key) && !file.HasData(key)) SetFloat(key, PlayerPrefs.GetFloat(key));
            }

            SetInt(MigrationKey, 1);
            Save();
        }

        static void ImportLegacyString(string key)
        {
            if (PlayerPrefs.HasKey(key) && !file.HasData(key)) SetString(key, PlayerPrefs.GetString(key));
        }

        public static bool HasKey(string key) => File.HasData(key);
        public static int GetInt(string key, int fallback = 0) => Read(key, fallback);
        public static float GetFloat(string key, float fallback = 0) => Read(key, fallback);
        public static string GetString(string key, string fallback = "") => Read(key, fallback);
        public static void SetInt(string key, int value) => Write(key, value);
        public static void SetFloat(string key, float value) => Write(key, value);
        public static void SetString(string key, string value) => Write(key, value);

        static T Read<T>(string key, T fallback) => HasKey(key) ? File.GetData<T>(key) : fallback;

        static void Write<T>(string key, T value)
        {
            File.AddOrUpdateData(key, value);
            dirty = true;
        }

        public static void DeleteKey(string key)
        {
            if (!HasKey(key)) return;
            File.DeleteData(key);
            dirty = true;
        }

        public static void Save()
        {
            if (dirty && file.Save()?.state == SaveFileOperation.OperationState.Completed)
                dirty = false;
        }
    }
}
