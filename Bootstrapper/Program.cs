using System.Diagnostics;
using System.IO;

class Program
{
    static void Main(string[] args)
    {
        string target = Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "resources", "AppCore.exe");
        if (File.Exists(target))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = target,
                UseShellExecute = false,
                WorkingDirectory = Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "resources")
            });
        }
    }
}
