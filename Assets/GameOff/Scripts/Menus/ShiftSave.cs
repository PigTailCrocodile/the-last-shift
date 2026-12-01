using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace GameOff
{
    internal static class ShiftSave
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [Serializable]
        private sealed class Entry
        {
            public string key, value;
        }

        [Serializable]
        private sealed class SaveFile
        {
            public int version = 1;
            public List<Entry> entries = new();
        }

        private static readonly string SavePath =
            Path.Combine(Path.GetDirectoryName(Application.dataPath), "SHIFT.save.json");
        private static Dictionary<string, string> values;
        private static bool dirty, restoredBackup;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => Application.quitting += SaveOnQuit;

        private static void SaveOnQuit() => Save();

        private static Dictionary<string, string> Values
        {
            get
            {
                if (values != null) return values;
                values = Read(SavePath);
                if (values != null) return values;
                values = Read(SavePath + ".bak");
                restoredBackup = values != null;
                return values ??= new Dictionary<string, string>(StringComparer.Ordinal);
            }
        }

        private static Dictionary<string, string> Read(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                var file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(path));
                if (file == null || file.version != 1 || file.entries == null)
                    throw new InvalidDataException("Unsupported save file format.");
                var entries = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var entry in file.entries)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.key) || entry.value == null)
                        throw new InvalidDataException("The save contains an invalid entry.");
                    entries[entry.key] = entry.value;
                }
                return entries;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                Debug.LogWarning("[SHIFT] Could not read " + path + ": " + error.Message);
                return null;
            }
        }

        internal static string GetString(string key, string fallback) => Values.TryGetValue(key, out var value) ? value : fallback;
        internal static bool HasKey(string key) => Values.ContainsKey(key);
        internal static int GetInt(string key, int fallback = 0) => int.TryParse(GetString(key, null),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out int result) ? result : fallback;
        internal static float GetFloat(string key, float fallback) => float.TryParse(GetString(key, null),
            NumberStyles.Float, CultureInfo.InvariantCulture, out float result) ? result : fallback;
        internal static void SetInt(string key, int value) => SetString(key, value.ToString(CultureInfo.InvariantCulture));
        internal static void SetFloat(string key, float value) => SetString(key, value.ToString("R", CultureInfo.InvariantCulture));

        internal static void SetString(string key, string value)
        {
            if (Values.TryGetValue(key, out var previous) && previous == value) return;
            Values[key] = value;
            dirty = true;
        }

        internal static void DeleteKey(string key) => dirty |= Values.Remove(key);

        internal static bool Save()
        {
            if (!dirty) return true;
            string temporary = SavePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                var file = new SaveFile();
                foreach (var entry in Values)
                    file.entries.Add(new Entry { key = entry.Key, value = entry.Value });
                File.WriteAllText(temporary, JsonUtility.ToJson(file, true), new UTF8Encoding(false));
                if (File.Exists(SavePath))
                    File.Replace(temporary, SavePath, restoredBackup ? null : SavePath + ".bak");
                else File.Move(temporary, SavePath);
                dirty = restoredBackup = false;
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogError("[SHIFT] Could not write " + SavePath + ": " + error.Message);
                try { File.Delete(temporary); }
                catch (Exception cleanup) when (cleanup is IOException || cleanup is UnauthorizedAccessException) { }
                return false;
            }
        }
#else
        internal static string GetString(string key, string fallback) => PlayerPrefs.GetString(key, fallback);
        internal static bool HasKey(string key) => PlayerPrefs.HasKey(key);
        internal static int GetInt(string key, int fallback = 0) => PlayerPrefs.GetInt(key, fallback);
        internal static float GetFloat(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);
        internal static void SetString(string key, string value) => PlayerPrefs.SetString(key, value);
        internal static void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        internal static void SetFloat(string key, float value) => PlayerPrefs.SetFloat(key, value);
        internal static void DeleteKey(string key) => PlayerPrefs.DeleteKey(key);
        internal static bool Save()
        {
            PlayerPrefs.Save();
            return true;
        }
#endif
    }
}
