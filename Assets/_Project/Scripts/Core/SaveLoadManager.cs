using System;
using System.IO;
using UnityEngine;

namespace HotelTycoon.Core
{
    public sealed class SaveLoadManager : MonoBehaviour
    {
        [SerializeField] private string _fileName = "hotel_save.json";
        [SerializeField] private bool _prettyPrintJson = true;

        public event Action<HotelSaveData> SaveCompleted;
        public event Action<HotelSaveData> LoadCompleted;
        public event Action<string> SaveFailed;
        public event Action<string> LoadFailed;

        public string SavePath => Path.Combine(Application.persistentDataPath, _fileName);
        public string BackupPath => SavePath + ".bak";
        public bool HasSave => File.Exists(SavePath);

        public void Save(HotelSaveData data)
        {
            if (data == null)
            {
                return;
            }

            try
            {
                data.version = SaveMigrator.CurrentVersion;
                data.savedAtUtcTicks = DateTime.UtcNow.Ticks;
                string json = JsonUtility.ToJson(data, _prettyPrintJson);

                string tempPath = SavePath + ".tmp";
                File.WriteAllText(tempPath, json);

                if (File.Exists(SavePath))
                {
                    File.Copy(SavePath, BackupPath, overwrite: true);
                    File.Delete(SavePath);
                }

                File.Move(tempPath, SavePath);
                SaveCompleted?.Invoke(data);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[SaveLoadManager] Save failed: {exception.Message}");
                SaveFailed?.Invoke(exception.Message);
            }
        }

        public HotelSaveData Load()
        {
            if (!HasSave)
            {
                return null;
            }

            try
            {
                string json = File.ReadAllText(SavePath);
                HotelSaveData data = JsonUtility.FromJson<HotelSaveData>(json);

                if (data == null)
                {
                    const string emptyError = "Save file parsed to null.";
                    Debug.LogError($"[SaveLoadManager] Load failed: {emptyError}");
                    LoadFailed?.Invoke(emptyError);
                    return null;
                }

                if (SaveMigrator.IsFutureVersion(data))
                {
                    string versionError = $"Save version {data.version} is newer than supported version {SaveMigrator.CurrentVersion}.";
                    Debug.LogError($"[SaveLoadManager] {versionError}");
                    LoadFailed?.Invoke(versionError);
                    return null;
                }

                int originalVersion = data.version;
                if (SaveMigrator.MigrateIfNeeded(data))
                {
                    File.Copy(SavePath, $"{SavePath}.v{originalVersion}.bak", overwrite: true);
                    Debug.Log($"[SaveLoadManager] Migrated save from v{originalVersion} to v{data.version}.");
                }

                LoadCompleted?.Invoke(data);
                return data;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[SaveLoadManager] Load failed: {exception.Message}");
                LoadFailed?.Invoke(exception.Message);
                return null;
            }
        }

        public void DeleteSave()
        {
            if (HasSave)
            {
                File.Delete(SavePath);
            }
        }
    }
}
