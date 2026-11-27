using System;
using System.IO;
using UnityEngine;

namespace HotelTycoon.Core
{
    /// <summary>
    /// File-based persistence. It knows nothing about gameplay: GameManager hands it
    /// a finished <see cref="HotelSaveData"/> and it writes JSON atomically to
    /// Application.persistentDataPath.
    /// </summary>
    public sealed class SaveLoadManager : MonoBehaviour
    {
        [SerializeField] private string _fileName = "hotel_save.json";
        [SerializeField] private bool _prettyPrintJson = true;

        public event Action<HotelSaveData> SaveCompleted;
        public event Action<HotelSaveData> LoadCompleted;
        public event Action<string> SaveFailed;

        public string SavePath => Path.Combine(Application.persistentDataPath, _fileName);
        public bool HasSave => File.Exists(SavePath);

        public void Save(HotelSaveData data)
        {
            if (data == null)
            {
                return;
            }

            try
            {
                data.savedAtUtcTicks = DateTime.UtcNow.Ticks;
                string json = JsonUtility.ToJson(data, _prettyPrintJson);

                // Write to a temp file first so a crash mid-write cannot corrupt the save.
                string tempPath = SavePath + ".tmp";
                File.WriteAllText(tempPath, json);

                if (File.Exists(SavePath))
                {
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

                if (data != null)
                {
                    LoadCompleted?.Invoke(data);
                }

                return data;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[SaveLoadManager] Load failed: {exception.Message}");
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
