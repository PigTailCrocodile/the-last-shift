using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameOff
{
    internal static class ShiftLanguage
    {
        private const string SaveKey = "SHIFT_SETTINGS_LANGUAGE";
        private static readonly Regex Han = new(@"[\u3400-\u9fff]", RegexOptions.CultureInvariant);
        private static readonly Regex Slot = new(@"\{(\d+)\}", RegexOptions.CultureInvariant);
        private static readonly Dictionary<string, string> Cache = new(StringComparer.Ordinal);
        private static Dictionary<string, string> exact;
        private static Pattern[] patterns;
        private static readonly string[] Separators = { "\n", "　", " · ", " / ", "  " };

        [Serializable] private sealed class Entry { public string source, english; }
        [Serializable] private sealed class Catalog { public Entry[] text, templates; }
        private sealed class Pattern
        {
            internal Regex Expression;
            internal string English;
            internal int Specificity;
        }

        internal static bool English => ShiftSave.GetString(SaveKey, "zh-CN") == "en";
        internal static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Changed = null;
            exact = null;
            patterns = null;
            Cache.Clear();
            SceneManager.sceneLoaded -= SceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;
            SceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects()) BindExisting(root);
        }

        internal static void UseEnglish(bool enabled)
        {
            if (English == enabled) return;
            ShiftSave.SetString(SaveKey, enabled ? "en" : "zh-CN");
            ShiftSave.Save();
            Changed?.Invoke();
        }

        internal static void BindExisting(GameObject root)
        {
            foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
                if (ContainsChinese(label.text) && !label.TryGetComponent<ShiftLocalizedText>(out _))
                    Set(label, label.text);
        }

        internal static void Set(TMP_Text label, string original)
        {
            if (label.TryGetComponent<ShiftLocalizedText>(out var binding))
                binding.Set(original);
            else if (ContainsChinese(original))
                label.gameObject.AddComponent<ShiftLocalizedText>().Set(original);
            else
                label.text = original;
        }

        internal static string Original(TMP_Text label) =>
            label.TryGetComponent<ShiftLocalizedText>(out var binding) ? binding.Original : label.text;

        internal static bool ContainsChinese(string value) => value != null && Han.IsMatch(value);

        internal static string Read(string value)
        {
            if (!English || !ContainsChinese(value)) return value;
            if (Cache.TryGetValue(value, out var found)) return found;
            Load();
            found = Translate(value);
            if (Cache.Count >= 2048) Cache.Clear();
            Cache[value] = found;
            return found;
        }

        private static string Translate(string value)
        {
            if (exact.TryGetValue(value, out var result)) return result;
            var trimmed = value.Trim();
            if (trimmed.Length < value.Length && exact.TryGetValue(trimmed, out result))
            {
                int start = value.IndexOf(trimmed, StringComparison.Ordinal);
                return value.Substring(0, start) + result + value.Substring(start + trimmed.Length);
            }
            foreach (var pattern in patterns)
            {
                var match = pattern.Expression.Match(value);
                if (match.Success)
                    return Slot.Replace(pattern.English, slot => Read(match.Groups["p" + slot.Groups[1].Value].Value));
            }
            foreach (string separator in Separators)
            {
                var parts = value.Split(new[] { separator }, StringSplitOptions.None);
                if (parts.Length > 1)
                {
                    var localized = string.Join(separator, parts.Select(Read));
                    if (localized != value) return localized;
                }
            }
            return value;
        }

        private static void Load()
        {
            if (exact != null) return;
            exact = new Dictionary<string, string>(StringComparer.Ordinal);
            var templates = new List<Pattern>();
            foreach (var asset in Resources.LoadAll<TextAsset>("Localization/English"))
            {
                var table = JsonUtility.FromJson<Catalog>(asset.text);
                foreach (var entry in table.text ?? Array.Empty<Entry>())
                    exact[entry.source] = entry.english;
                foreach (var entry in table.templates ?? Array.Empty<Entry>())
                {
                    var slots = Slot.Matches(entry.source).Cast<Match>();
                    int start = 0;
                    string expression = @"\A";
                    foreach (var slot in slots)
                    {
                        expression += Regex.Escape(entry.source.Substring(start, slot.Index - start));
                        expression += "(?<p" + slot.Groups[1].Value + ">[\\s\\S]*?)";
                        start = slot.Index + slot.Length;
                    }
                    expression += Regex.Escape(entry.source.Substring(start)) + @"\z";
                    templates.Add(new Pattern
                    {
                        Expression = new Regex(expression, RegexOptions.CultureInvariant),
                        English = entry.english,
                        Specificity = Slot.Replace(entry.source, "").Length
                    });
                }
            }
            patterns = templates.OrderByDescending(pattern => pattern.Specificity).ToArray();
        }
    }
}
