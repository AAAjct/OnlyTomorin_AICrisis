using Esper.ESave;
using Esper.ESave.Threading;
using UnityEngine;

namespace TomorinTrial
{
    [System.Serializable, Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    internal sealed partial class WorldSave
    {
        internal static WorldSave Pending;
        static SaveFile storage;
        internal const int Count = 10;
        public string date;
        public long ticks;
        public Vector3 checkpoint, position;
        public float yaw, seconds, health, stamina;
        public int deaths, flasks, energy;
        public bool inBattle, fishDefeated;

        static SaveFile Storage => storage ??= new SaveFile(new SaveFileSetupData
        {
            fileName = "TomorinWorld", filePath = string.Empty, addToStorage = false
        });

        internal static WorldSave Latest()
        {
            WorldSave latest = null;
            for (int i = 0; i < Count; i++)
            {
                var save = Read(i);
                if (save != null && (latest == null || save.ticks > latest.ticks)) latest = save;
            }
            return latest;
        }

        internal static WorldSave Read(int slot)
        {
            string key = "Slot" + slot;
            if (!Storage.HasData(key)) return null;
            var save = JsonUtility.FromJson<WorldSave>(Storage.GetData<string>(key));
            return save != null && !string.IsNullOrEmpty(save.date) ? save : null;
        }

        internal static bool Write(TrialGame game, int slot)
        {
            var player = game.Player;
            var save = new WorldSave
            {
                ticks = System.DateTime.UtcNow.Ticks,
                date = System.DateTime.Now.ToString("yyyy-MM-dd  HH:mm"),
                checkpoint = game.Checkpoint, position = player.transform.position,
                yaw = player.transform.eulerAngles.y, seconds = game.PlaySeconds, deaths = game.Deaths,
                health = player.Health, stamina = player.Stamina, flasks = player.Flasks, energy = player.SpellEnergy,
                fishDefeated = game.FishDefeated,
                inBattle = game.GateOpen || !player.Alive
            };
            string key = "Slot" + slot;
            string previous = Storage.HasData(key) ? Storage.GetData<string>(key) : null;
            Storage.AddOrUpdateData(key, JsonUtility.ToJson(save));
            if (Storage.Save()?.state == SaveFileOperation.OperationState.Completed) return true;
            if (previous == null) Storage.DeleteData(key);
            else Storage.AddOrUpdateData(key, previous);
            return false;
        }
    }

    public sealed partial class TrialPlayer
    {
        internal void RestoreWorld(WorldSave save)
        {
            Restore(save.inBattle ? save.checkpoint : save.position);
            SpellEnergy = save.energy;
            if (save.inBattle) return;
            transform.rotation = Quaternion.Euler(0, save.yaw, 0);
            Health = save.health;
            Stamina = save.stamina;
            Flasks = save.flasks;
        }
    }

    public sealed partial class TrialGame
    {
        void RestoreWorld(WorldSave save)
        {
            if(InTown)
            {
                FishDefeated=save.fishDefeated;
                save.checkpoint=save.inBattle && !FishDefeated ? QuayStart : WorldStart;
                var p=save.position;
                if(!(FishDefeated && OnQuayWater(p)) && (Mathf.Abs(p.x)>57.6f || p.z< -271.6f || p.z> -174 || (p.z> -182 && Mathf.Abs(p.x)>5) || p.y<5.7f))
                    save.position=WorldStart;
            }
            Checkpoint = save.checkpoint;
            PlaySeconds = save.seconds;
            Deaths = save.deaths;
            ResetEnemies();
            Player.RestoreWorld(save);
            CameraRig.Snap(true);
        }

        void OnApplicationQuit()
        {
            if (Ready && !TrialNetworkManager.SessionActive && Level == TrialLevel.BigFish && Mode != TrialMode.Title)
                WorldSave.Write(this, 0);
        }
    }
}
