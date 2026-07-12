using System;
using System.IO;
using System.Text.Json;

namespace LLMEngineWinUI
{
    public class AppSettings
    {
        public string ProfileName { get; set; } = "";
        public string Language { get; set; } = "en";
        public System.Collections.Generic.List<string> Profiles { get; set; } = new System.Collections.Generic.List<string>();
        public string ModelPath { get; set; } = "";
        public int ContextSize { get; set; } = 8192;
        public int ThreadCount { get; set; } = 0;
        public bool UseGPU { get; set; } = true;
        public bool ContextInRAM { get; set; } = true;

        public static string GetAppRoot()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            if (dir.EndsWith("resources", StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetDirectoryName(dir) ?? dir;
            }
            return dir;
        }

        public static AppSettings Load()
        {
            AppSettings s = null;
            string path = Path.Combine(GetAppRoot(), "settings.json");
            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    s = JsonSerializer.Deserialize<AppSettings>(json);
                }
                catch { }
            }
            if (s == null) s = new AppSettings();
            bool needsSave = false;
            if (s.ThreadCount == 0)
            {
                try
                {
                    int coreCount = 0;
                    using (var searcher = new System.Management.ManagementObjectSearcher("Select NumberOfCores from Win32_Processor"))
                    {
                        foreach (var item in searcher.Get())
                            coreCount += int.Parse(item["NumberOfCores"].ToString());
                    }
                    s.ThreadCount = coreCount > 0 ? coreCount : Math.Max(1, Environment.ProcessorCount / 2);
                }
                catch
                {
                    s.ThreadCount = Math.Max(1, Environment.ProcessorCount / 2);
                }
                needsSave = true;
            }
            if (s.ContextSize <= 4096)
            {
                s.ContextSize = 8192;
                needsSave = true;
            }
            if (needsSave) s.Save();
            return s;
        }

        public void Save()
        {
            string path = Path.Combine(GetAppRoot(), "settings.json");
            try
            {
                string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(path, json);
            }
            catch { }
        }
    }
}
