using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace LLMEngineWinUI
{
    public static class LocalizationManager
    {
        private static Dictionary<string, string> _strings = new();

        public static void LoadLanguage(string langCode)
        {
            _strings.Clear();
            string path = Path.Combine(AppSettings.GetAppRoot(), "lang", $"{langCode}.json");
            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    _strings = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new();
                }
                catch { }
            }
        }

        public static string GetString(string key, string defaultValue)
        {
            if (_strings.TryGetValue(key, out string value))
            {
                return value;
            }
            return defaultValue;
        }
    }
}
