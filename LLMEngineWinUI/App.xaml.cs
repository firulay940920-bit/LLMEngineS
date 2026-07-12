using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.Foundation;
using Windows.Foundation.Collections;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace LLMEngineWinUI;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : Application
{
    public Window MainWindow { get { return _window; } }
    private Window _window;
    
    /// <summary>
    /// Initializes the singleton application object.  This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
        InitializeComponent();
        
        System.AppDomain.CurrentDomain.UnhandledException += (s, e) => {
            LogCrash("AppDomain.UnhandledException", e.ExceptionObject as System.Exception);
        };
        
        Microsoft.UI.Xaml.Application.Current.UnhandledException += (s, e) => {
            LogCrash("Xaml.UnhandledException", e.Exception);
            // Optionally set handled to try and prevent the app from closing immediately
            // e.Handled = true;
        };
        
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, e) => {
            LogCrash("TaskScheduler.UnobservedTaskException", e.Exception);
            e.SetObserved();
        };
    }
    
    public static void LogCrash(string source, System.Exception ex)
    {
        try
        {
            string path = @"D:\TRABAJO\llmshort\crash_log.txt";
            string log = $"[{System.DateTime.Now:yyyy-MM-dd HH:mm:ss}] {source}\n{ex?.ToString() ?? "Unknown Error"}\n----------------------------------------\n";
            System.IO.File.AppendAllText(path, log);
        }
        catch { }
    }

    /// <summary>
    /// Invoked when the application is launched.
    /// </summary>
    /// <param name="args">Details about the launch request and process.</param>
    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(_window);
        var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
        var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);
        
        var displayArea = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(windowId, Microsoft.UI.Windowing.DisplayAreaFallback.Primary);
        if (displayArea != null)
        {
            int width = displayArea.WorkArea.Width / 3;
            int height = (int)(displayArea.WorkArea.Height * 0.90);
            
            appWindow.Resize(new Windows.Graphics.SizeInt32(width, height));
            
            // Center the window
            int x = displayArea.WorkArea.X + (displayArea.WorkArea.Width - width) / 2;
            int y = displayArea.WorkArea.Y + (displayArea.WorkArea.Height - height) / 2;
            appWindow.Move(new Windows.Graphics.PointInt32(x, y));
        }

        _window.Activate();
    }
}
