using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Dispatching;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Linq;
using System.Text.Json;
using System.Runtime.InteropServices.WindowsRuntime;
using QRCoder;

namespace LLMEngineWinUI
{
    public class ChatMessage : INotifyPropertyChanged
    {
        private string _text = "";
        public string Text 
        { 
            get => _text; 
            set 
            {
                _text = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayText));
                OnPropertyChanged(nameof(UI_Visibility));
                OnPropertyChanged(nameof(TextVisibility));
                OnPropertyChanged(nameof(ThinkingVisibility));
                OnPropertyChanged(nameof(IsThinking));
            }
        }
        
        public bool IsUser { get; set; }
        
        private bool _isHidden = false;
        public bool IsHidden
        {
            get => _isHidden;
            set
            {
                _isHidden = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(UI_Visibility));
            }
        }
        
        private string _actionStatus = "Procesando...";
        public string ActionStatus
        {
            get => _actionStatus;
            set
            {
                _actionStatus = value;
                OnPropertyChanged();
            }
        }
        
        [System.Text.Json.Serialization.JsonIgnore]
        public string DisplayText 
        {
            get
            {
                string display = Text ?? "";
                int start;
                while ((start = display.IndexOf("<think>")) != -1)
                {
                    int end = display.IndexOf("</think>", start);
                    if (end != -1)
                        display = display.Remove(start, end - start + 8);
                    else
                    {
                        display = display.Remove(start);
                        break;
                    }
                }
                
                string trimmed = display.Trim();
                if (IsCanceledMessage)
                {
                    return string.IsNullOrWhiteSpace(trimmed) ? "[Operación Cancelada]" : trimmed + "\n\n[Operación Cancelada]";
                }
                return trimmed;
            }
        }
        
        public string HiddenContext { get; set; } = "";
        
        private bool _isCanceledMessage = false;
        public bool IsCanceledMessage
        {
            get => _isCanceledMessage;
            set
            {
                _isCanceledMessage = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ThinkingVisibility));
                OnPropertyChanged(nameof(IsThinking));
                OnPropertyChanged(nameof(TextVisibility));
                OnPropertyChanged(nameof(DisplayText));
            }
        }

        [System.Text.Json.Serialization.JsonIgnore]
        public HorizontalAlignment Alignment => IsUser ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        
        [System.Text.Json.Serialization.JsonIgnore]
        public Visibility UI_Visibility => IsHidden ? Visibility.Collapsed : Visibility.Visible;

        [System.Text.Json.Serialization.JsonIgnore]
        public Visibility TextVisibility => (string.IsNullOrWhiteSpace(DisplayText) && !IsCanceledMessage) ? Visibility.Collapsed : Visibility.Visible;

        [System.Text.Json.Serialization.JsonIgnore]
        public Visibility ThinkingVisibility => (string.IsNullOrWhiteSpace(DisplayText) && !IsUser && !IsCanceledMessage) ? Visibility.Visible : Visibility.Collapsed;

        [System.Text.Json.Serialization.JsonIgnore]
        public bool IsThinking => ThinkingVisibility == Visibility.Visible;
        
        [System.Text.Json.Serialization.JsonIgnore]
        public Brush BackgroundColor => IsUser ? (SolidColorBrush)Application.Current.Resources["SystemControlBackgroundAccentBrush"] : new SolidColorBrush(Windows.UI.Color.FromArgb(255, 35, 35, 38));
        
        [System.Text.Json.Serialization.JsonIgnore]
        public Brush TextColor => new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255));

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed partial class MainPage : Page
    {
        private LlamaEngine _engine;
        private ConversationManager _chatManager = new();
        private Conversation _currentConversation;
        private ObservableCollection<ChatMessage> _messages => _currentConversation?.Messages;
        
        private DispatcherQueueTimer _timer;
        private ChatMessage _currentBotMessage;
        private AppSettings _settings;
        private bool _isModelLoadedInRAM = false;

        public MainPage()
        {
            this.InitializeComponent();
            _settings = AppSettings.Load();

            _engine = new LlamaEngine();

            _timer = this.DispatcherQueue.CreateTimer();
            _timer.Interval = System.TimeSpan.FromMilliseconds(50);
            _timer.Tick += Timer_Tick;
            
            this.Loaded += MainPage_Loaded;
            this.Unloaded += (s, e) => {
                _timer.Stop();
                _engine.Dispose();
            };
        }

        private async void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            LocalizationManager.LoadLanguage(_settings.Language);
            ApplyLocalization();

            if (string.IsNullOrWhiteSpace(_settings.ProfileName))
            {
                await PromptCreateProfile(true);
            }
            else
            {
                LoadProfileConversations();
            }
        }

        private bool _isInitializing = true;

        private void LoadProfileConversations()
        {
            _isInitializing = true;
            _chatManager.Load(_settings.ProfileName);
            ConversationsList.ItemsSource = _chatManager.Conversations;
            if (_chatManager.Conversations.Count == 0)
            {
                _currentConversation = _chatManager.CreateNew();
            }
            else
            {
                _currentConversation = _chatManager.Conversations[_chatManager.Conversations.Count - 1];
            }
            ConversationsList.SelectedItem = _currentConversation;
            ChatList.ItemsSource = _messages;
            
            // Close sidebar on startup so user is directly in the chatbot
            ChatSidebar.IsPaneOpen = false;
            _isInitializing = false;
        }

        private void ApplyLocalization()
        {
            SettingsBtn.Label = LocalizationManager.GetString("Settings", "Settings");
            LoadModelBtn.Label = LocalizationManager.GetString("LoadModel", "Load Model");
            InputBox.PlaceholderText = LocalizationManager.GetString("MessageAI", "Message AI...");
            if (NewChatBtn != null) NewChatBtn.Content = LocalizationManager.GetString("NewChat", "New Chat");
        }

        private string _currentWorkspacePath = "";

        private async void Donate_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ContentDialog
            {
                Title = "Support LLMEngineS ❤️",
                CloseButtonText = "Close",
                XamlRoot = this.XamlRoot
            };

            var stack = new StackPanel { Spacing = 20 };
            string[] names = { "USDT BEP-20", "USDT TRC-20", "BTC", "TRC" };
            string[] addrs = { 
                "0x0681a65463ff450a0aeff20d97d2688baf51f8d8", 
                "TRaN2NQq9vVq5AAVVScEZVf3Bb2G4uzJKi", 
                "bc1qme9rnv52sj7rrc4zzw2g3nwf2efrar4mrqmgzu", 
                "TRaN2NQq9vVq5AAVVScEZVf3Bb2G4uzJKi" 
            };

            var pivot = new Microsoft.UI.Xaml.Controls.Pivot();

            for (int i=0; i<names.Length; i++)
            {
                var itemStack = new StackPanel { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center };
                
                var tbox = new TextBox { Text = addrs[i], IsReadOnly = true, Width = 300, TextAlignment = Microsoft.UI.Xaml.TextAlignment.Center };
                
                var copyBtn = new Button { Content = "Copy Address", HorizontalAlignment = HorizontalAlignment.Center };
                string addrToCopy = addrs[i];
                copyBtn.Click += (s, args) => {
                    var dataPackage = new Windows.ApplicationModel.DataTransfer.DataPackage();
                    dataPackage.SetText(addrToCopy);
                    Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dataPackage);
                    copyBtn.Content = "Copied!";
                };

                var image = new Image { Width = 200, Height = 200, Margin = new Thickness(0, 10, 0, 10) };
                
                try 
                {
                    using (QRCoder.QRCodeGenerator qrGenerator = new QRCoder.QRCodeGenerator())
                    {
                        QRCoder.QRCodeData qrCodeData = qrGenerator.CreateQrCode(addrs[i], QRCoder.QRCodeGenerator.ECCLevel.Q);
                        using (QRCoder.PngByteQRCode qrCode = new QRCoder.PngByteQRCode(qrCodeData))
                        {
                            byte[] qrCodeImage = qrCode.GetGraphic(20);
                            using (var stream = new System.IO.MemoryStream(qrCodeImage))
                            {
                                var ras = stream.AsRandomAccessStream();
                                var bitmap = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
                                bitmap.SetSource(ras);
                                image.Source = bitmap;
                            }
                        }
                    }
                } catch { }

                itemStack.Children.Add(image);
                itemStack.Children.Add(tbox);
                itemStack.Children.Add(copyBtn);

                pivot.Items.Add(new Microsoft.UI.Xaml.Controls.PivotItem { Header = names[i], Content = itemStack });
            }

            stack.Children.Add(pivot);
            dialog.Content = stack;
            await dialog.ShowAsync();
        }

        private async void SelectProject_Click(object sender, RoutedEventArgs e)
        {
            var folderPicker = new Windows.Storage.Pickers.FolderPicker();
            folderPicker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.Desktop;
            folderPicker.FileTypeFilter.Add("*");
            
            // Initialize for WinUI 3
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(((App)Application.Current).MainWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(folderPicker, hwnd);
            
            Windows.Storage.StorageFolder folder = await folderPicker.PickSingleFolderAsync();
            if (folder != null)
            {
                _currentWorkspacePath = folder.Path;
                SelectProjectBtn.Label = folder.Name;
                
                if (_currentConversation != null)
                {
                    _currentConversation.WorkspacePath = folder.Path;
                    _chatManager.Save();
                }
                
                // Force Agent Mode on automatically when a workspace is selected
                ModeSelector.SelectedIndex = 1; // 1 = Agente
            }
        }

        private async void ShowErrorDialog(string message)
        {
            ContentDialog dialog = new ContentDialog
            {
                Title = "Error",
                Content = message,
                CloseButtonText = "OK",
                XamlRoot = this.XamlRoot
            };
            await dialog.ShowAsync();
        }

        private void ModeSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ModeSelector.SelectedIndex == 1 || ModeSelector.SelectedIndex == 2)
            {
                if (string.IsNullOrEmpty(_currentWorkspacePath))
                {
                    ModeSelector.SelectedIndex = 0; // Revert to Chatbot
                    ShowErrorDialog("Debe seleccionar un proyecto/carpeta primero.");
                }
            }
        }

        private void ToggleSidebar_Click(object sender, RoutedEventArgs e)
        {
            ChatSidebar.IsPaneOpen = !ChatSidebar.IsPaneOpen;
        }

        private void NewChat_Click(object sender, RoutedEventArgs e)
        {
            _currentConversation = _chatManager.CreateNew();
            ConversationsList.SelectedItem = _currentConversation;
        }

        private void DeleteChat_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is Conversation conv)
            {
                _chatManager.Delete(conv);
                if (_currentConversation == conv)
                {
                    if (_chatManager.Conversations.Count > 0)
                        _currentConversation = _chatManager.Conversations[_chatManager.Conversations.Count - 1];
                    else
                        _currentConversation = _chatManager.CreateNew();
                        
                    ConversationsList.SelectedItem = _currentConversation;
                }
            }
        }

        private async void RenameChat_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is Conversation conv)
            {
                TextBox renameBox = new TextBox { Text = conv.Title, Width = 300 };
                ContentDialog dialog = new ContentDialog
                {
                    Title = "Rename Chat",
                    Content = renameBox,
                    PrimaryButtonText = "Rename",
                    CloseButtonText = "Cancel",
                    DefaultButton = ContentDialogButton.Primary,
                    XamlRoot = this.XamlRoot
                };
                
                var result = await dialog.ShowAsync();
                if (result == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(renameBox.Text))
                {
                    conv.Title = renameBox.Text.Trim();
                    _chatManager.Save();
                }
            }
        }

        private void ConversationsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ConversationsList.SelectedItem is Conversation conv)
            {
                _currentConversation = conv;
                
                if (!string.IsNullOrEmpty(conv.WorkspacePath))
                {
                    _currentWorkspacePath = conv.WorkspacePath;
                    SelectProjectBtn.Label = System.IO.Path.GetFileName(conv.WorkspacePath) ?? "Project";
                    ModeSelector.SelectedIndex = 1;
                }
                else
                {
                    _currentWorkspacePath = "";
                    SelectProjectBtn.Label = LocalizationManager.GetString("SelectProject", "Select Project");
                    ModeSelector.SelectedIndex = 0;
                }
                
                ChatList.ItemsSource = _messages;
                if (!_isInitializing)
                {
                    ChatSidebar.IsPaneOpen = false;
                }
                
                ChatList.UpdateLayout();
            }
        }

        private int _agentIterationCount = 0;
        private bool _isCanceled = false;
        private void ChatContent_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (ChatSidebar.IsPaneOpen)
            {
                ChatSidebar.IsPaneOpen = false;
            }
        }

        private async Task PromptCreateProfile(bool isStartup)
        {
            var panel = new StackPanel { Spacing = 10 };
            
            ComboBox langCombo = new ComboBox { Header = "Language / Idioma", Width = 200 };
            langCombo.Items.Add(new ComboBoxItem { Content = "English", Tag = "en" });
            langCombo.Items.Add(new ComboBoxItem { Content = "Español", Tag = "es" });
            langCombo.SelectedIndex = _settings.Language == "es" ? 1 : 0;
            
            ComboBox profileCombo = new ComboBox { Header = LocalizationManager.GetString("SelectProfile", "Select Profile"), Width = 200 };
            foreach(var p in _settings.Profiles) profileCombo.Items.Add(p);
            
            TextBox nameInput = new TextBox { Header = LocalizationManager.GetString("CreateProfile", "Create New Profile") };
            
            langCombo.SelectionChanged += (s, e) => {
                var selectedItem = langCombo.SelectedItem as ComboBoxItem;
                if (selectedItem != null) {
                    _settings.Language = selectedItem.Tag.ToString();
                    LocalizationManager.LoadLanguage(_settings.Language);
                    ApplyLocalization();
                    profileCombo.Header = LocalizationManager.GetString("SelectProfile", "Select Profile");
                    nameInput.Header = LocalizationManager.GetString("CreateProfile", "Create New Profile");
                }
            };
            
            panel.Children.Add(langCombo);
            if (_settings.Profiles.Count > 0)
            {
                panel.Children.Add(profileCombo);
                panel.Children.Add(new TextBlock { Text = "- OR -" });
            }
            panel.Children.Add(nameInput);
            
            ContentDialog dialog = new ContentDialog
            {
                Title = "Profile & Language",
                Content = panel,
                PrimaryButtonText = LocalizationManager.GetString("Save", "Save"),
                XamlRoot = this.XamlRoot
            };
            
            dialog.Closing += (s, args) => {
                if (string.IsNullOrWhiteSpace(nameInput.Text) && profileCombo.SelectedItem == null) args.Cancel = true;
            };

            await dialog.ShowAsync();
            
            bool isNew = false;
            if (profileCombo.SelectedItem != null && string.IsNullOrWhiteSpace(nameInput.Text))
            {
                _settings.ProfileName = profileCombo.SelectedItem.ToString();
            }
            else
            {
                _settings.ProfileName = nameInput.Text.Trim();
                if (!_settings.Profiles.Contains(_settings.ProfileName))
                {
                    _settings.Profiles.Add(_settings.ProfileName);
                    isNew = true;
                }
            }
            _settings.Save();
            
            LoadProfileConversations();

            if (isNew)
                _messages.Add(new ChatMessage { Text = string.Format(LocalizationManager.GetString("ProfileCreated", "Profile created: {0}"), _settings.ProfileName), IsUser = false });
            else if (!isStartup)
                _messages.Add(new ChatMessage { Text = string.Format(LocalizationManager.GetString("WelcomeBack", "Welcome back, {0}!"), _settings.ProfileName), IsUser = false });
        }

        private async void LoadModel_Click(object sender, RoutedEventArgs e)
        {
            StackPanel panel = new StackPanel { Spacing = 10 };
            TextBox pathBox = new TextBox { Text = _settings.ModelPath, IsReadOnly = true };
            Button browseBtn = new Button { Content = LocalizationManager.GetString("Browse", "Browse...") };
            
            browseBtn.Click += async (s, args) => {
                var picker = new Windows.Storage.Pickers.FileOpenPicker();
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle((Application.Current as App).MainWindow);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
                picker.FileTypeFilter.Add(".gguf");
                var file = await picker.PickSingleFileAsync();
                if (file != null)
                {
                    pathBox.Text = file.Path;
                    _settings.ModelPath = file.Path;
                    _settings.Save();
                }
            };
            
            string modelsDir = Path.Combine(AppSettings.GetAppRoot(), "model");
            if (!Directory.Exists(modelsDir)) Directory.CreateDirectory(modelsDir);

            ListView modelList = new ListView { Height = 150, BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255,100,100,100)), BorderThickness = new Thickness(1), Margin = new Thickness(0,10,0,10) };
            Action refreshList = () => {
                modelList.Items.Clear();
                foreach (var file in Directory.GetFiles(modelsDir, "*.gguf"))
                {
                    modelList.Items.Add(Path.GetFileName(file));
                }
            };
            refreshList();

            modelList.SelectionChanged += (s, args) => {
                if (modelList.SelectedItem != null)
                {
                    string selectedPath = Path.Combine(modelsDir, modelList.SelectedItem.ToString());
                    pathBox.Text = selectedPath;
                    _settings.ModelPath = selectedPath;
                    _settings.Save();
                }
            };

            TextBox downloadUrlBox = new TextBox { PlaceholderText = "https://huggingface.co/.../model.gguf" };
            Button downloadBtn = new Button { Content = "Download Model" };
            ProgressBar downloadProgress = new ProgressBar { IsIndeterminate = false, Maximum = 100, Value = 0, Visibility = Visibility.Collapsed };

            downloadBtn.Click += async (s, args) => {
                if (string.IsNullOrWhiteSpace(downloadUrlBox.Text)) return;
                string url = downloadUrlBox.Text.Trim();
                string fileName = Path.GetFileName(new Uri(url).LocalPath);
                if (!fileName.EndsWith(".gguf")) fileName = "downloaded_model.gguf";
                string destPath = Path.Combine(modelsDir, fileName);

                downloadBtn.IsEnabled = false;
                downloadProgress.Visibility = Visibility.Visible;
                
                try {
                    using (var client = new System.Net.Http.HttpClient())
                    using (var response = await client.GetAsync(url, System.Net.Http.HttpCompletionOption.ResponseHeadersRead))
                    {
                        response.EnsureSuccessStatusCode();
                        long? totalBytes = response.Content.Headers.ContentLength;
                        using (var stream = await response.Content.ReadAsStreamAsync())
                        using (var fileStream = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
                        {
                            var buffer = new byte[8192];
                            long totalRead = 0;
                            int read;
                            while ((read = await stream.ReadAsync(buffer, 0, buffer.Length)) > 0)
                            {
                                await fileStream.WriteAsync(buffer, 0, read);
                                totalRead += read;
                                if (totalBytes.HasValue)
                                {
                                    downloadProgress.Value = (double)totalRead / totalBytes.Value * 100;
                                }
                                else {
                                    downloadProgress.IsIndeterminate = true;
                                }
                            }
                        }
                    }
                    refreshList();
                    downloadUrlBox.Text = "";
                } catch (Exception ex) {
                    ShowErrorDialog("Download failed: " + ex.Message);
                } finally {
                    downloadBtn.IsEnabled = true;
                    downloadProgress.Visibility = Visibility.Collapsed;
                    downloadProgress.IsIndeterminate = false;
                    downloadProgress.Value = 0;
                }
            };

            var downloadPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            downloadPanel.Children.Add(downloadUrlBox);
            downloadPanel.Children.Add(downloadBtn);

            panel.Children.Add(new TextBlock { Text = "Local Models (in 'model' folder):", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            panel.Children.Add(modelList);
            panel.Children.Add(new TextBlock { Text = "Download GGUF (e.g. from HuggingFace):" });
            panel.Children.Add(downloadPanel);
            panel.Children.Add(downloadProgress);
            panel.Children.Add(new Microsoft.UI.Xaml.Shapes.Rectangle { Height = 10 }); // spacer
            panel.Children.Add(new TextBlock { Text = LocalizationManager.GetString("SelectedModel", "Selected Model:") });
            panel.Children.Add(pathBox);
            panel.Children.Add(browseBtn);

            ContentDialog dialog = new ContentDialog
            {
                Title = LocalizationManager.GetString("ModelConfig", "Model Configuration"),
                Content = panel,
                PrimaryButtonText = LocalizationManager.GetString("LoadToRAM", "Load to RAM"),
                CloseButtonText = LocalizationManager.GetString("Cancel", "Cancel"),
                XamlRoot = this.XamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(_settings.ModelPath))
            {
                await ExecuteLoadModelToRAM();
            }
        }

        private async Task ExecuteLoadModelToRAM()
        {
            ContentDialog loadingDialog = new ContentDialog
            {
                Title = LocalizationManager.GetString("LoadingModel", "Loading model..."),
                Content = new ProgressRing { IsActive = true, Width = 50, Height = 50, Margin = new Thickness(0, 20, 0, 0) },
                XamlRoot = this.XamlRoot
            };
            
            var showTask = loadingDialog.ShowAsync();

            bool success = false;
            await Task.Run(() => {
                success = _engine.LoadModel(_settings.ModelPath, _settings.ThreadCount, _settings.ContextSize, _settings.UseGPU, _settings.ContextInRAM);
            });

            loadingDialog.Hide();

            if (success) {
                _isModelLoadedInRAM = true;
                _messages.Add(new ChatMessage { Text = LocalizationManager.GetString("ModelLoaded", "Model successfully loaded."), IsUser = false });
            } else {
                _messages.Add(new ChatMessage { Text = LocalizationManager.GetString("ModelFailed", "Failed to load model."), IsUser = false });
            }
        }

        private string GetProcessorName()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    if (key != null)
                    {
                        return key.GetValue("ProcessorNameString")?.ToString() ?? "Unknown CPU";
                    }
                }
            }
            catch { }
            return "Unknown CPU";
        }

        private int GetPhysicalCoreCount()
        {
            try
            {
                int coreCount = 0;
                using (var searcher = new System.Management.ManagementObjectSearcher("Select NumberOfCores from Win32_Processor"))
                {
                    foreach (var item in searcher.Get())
                    {
                        coreCount += int.Parse(item["NumberOfCores"].ToString());
                    }
                }
                return coreCount > 0 ? coreCount : (Environment.ProcessorCount / 2);
            }
            catch
            {
                return Math.Max(1, Environment.ProcessorCount / 2);
            }
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
            public MEMORYSTATUSEX()
            {
                this.dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto, SetLastError = true)]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx([System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] MEMORYSTATUSEX lpBuffer);

        private ulong GetTotalMemoryInMB()
        {
            MEMORYSTATUSEX memStatus = new MEMORYSTATUSEX();
            if (GlobalMemoryStatusEx(memStatus))
            {
                return memStatus.ullTotalPhys / (1024 * 1024);
            }
            return 8192; // Default to 8GB
        }

        private async void Settings_Click(object sender, RoutedEventArgs e)
        {
            StackPanel panel = new StackPanel { Spacing = 10 };
            
            ulong totalRamMB = GetTotalMemoryInMB();
            int maxContext = 4096;
            if (totalRamMB > 16000) maxContext = 32768;
            else if (totalRamMB > 8000) maxContext = 16384;
            else if (totalRamMB > 4000) maxContext = 8192;

            string cpuInfo = $"{GetProcessorName()}\nLogical Cores: {Environment.ProcessorCount}\nTotal RAM: {totalRamMB} MB";
            panel.Children.Add(new TextBlock { Text = "System Info:", FontWeight = Microsoft.UI.Text.FontWeights.Bold });
            panel.Children.Add(new TextBlock { Text = cpuInfo, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 150, 150, 150)), Margin = new Thickness(0, 0, 0, 10) });

            TextBlock contextLabel = new TextBlock { Text = LocalizationManager.GetString("ContextSize", "Context Size") + $": {_settings.ContextSize}" };
            Slider contextSlider = new Slider 
            { 
                Minimum = 1024, 
                Maximum = maxContext, 
                StepFrequency = 1024, 
                Value = _settings.ContextSize,
                TickFrequency = 1024,
                TickPlacement = Microsoft.UI.Xaml.Controls.Primitives.TickPlacement.BottomRight
            };
            contextSlider.ValueChanged += (s, args) => {
                contextLabel.Text = LocalizationManager.GetString("ContextSize", "Context Size") + $": {args.NewValue}";
            };

            string cpuName = GetProcessorName();
            TextBlock cpuLabel = new TextBlock { Text = $"CPU: {cpuName}", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 5) };
            
            TextBox threadsBox = new TextBox { Header = LocalizationManager.GetString("ThreadCount", "Thread Count (Cores)"), Text = _settings.ThreadCount.ToString() };
            Button autoDetectBtn = new Button { Content = "Auto-Detect Optimal Cores", Margin = new Thickness(0, 5, 0, 10) };
            autoDetectBtn.Click += (s, args) => {
                threadsBox.Text = GetPhysicalCoreCount().ToString();
            };
            
            ToggleSwitch gpuSwitch = new ToggleSwitch { Header = "Enable GPU Acceleration", IsOn = _settings.UseGPU };
            ToggleSwitch ramContextSwitch = new ToggleSwitch { Header = "Keep Context in RAM (Saves VRAM)", IsOn = _settings.ContextInRAM };
            
            Button logoutBtn = new Button { Content = string.Format(LocalizationManager.GetString("Logout", "Logout from {0}"), _settings.ProfileName), Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 200, 50, 50)) };
            
            bool logoutRequested = false;
            ContentDialog dialog = null;

            logoutBtn.Click += (s, args) => {
                logoutRequested = true;
                dialog?.Hide();
            };

            panel.Children.Add(contextLabel);
            panel.Children.Add(contextSlider);
            panel.Children.Add(cpuLabel);
            panel.Children.Add(threadsBox);
            panel.Children.Add(autoDetectBtn);
            panel.Children.Add(gpuSwitch);
            panel.Children.Add(ramContextSwitch);
            panel.Children.Add(new Microsoft.UI.Xaml.Shapes.Rectangle { Height = 10, Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(0,0,0,0)) }); // spacer
            panel.Children.Add(logoutBtn);

            dialog = new ContentDialog
            {
                Title = LocalizationManager.GetString("Settings", "Settings"),
                Content = panel,
                PrimaryButtonText = LocalizationManager.GetString("Save", "Save"),
                CloseButtonText = LocalizationManager.GetString("Cancel", "Cancel"),
                XamlRoot = this.XamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                _settings.ContextSize = (int)contextSlider.Value;
                _settings.UseGPU = gpuSwitch.IsOn;
                _settings.ContextInRAM = ramContextSwitch.IsOn;
                if (int.TryParse(threadsBox.Text, out int t)) _settings.ThreadCount = t;
                _settings.Save();
            }

            if (logoutRequested)
            {
                _settings.ProfileName = "";
                _settings.Save();
                _messages.Clear();
                await PromptCreateProfile(false);
            }
            else if (result == ContentDialogResult.Primary)
            {
                _settings.ContextSize = (int)contextSlider.Value;
                _settings.UseGPU = gpuSwitch.IsOn;
                _settings.ContextInRAM = ramContextSwitch.IsOn;
                if (int.TryParse(threadsBox.Text, out int th)) _settings.ThreadCount = th;
                _settings.Save();
            }
        }

        private void InputBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            bool isShiftDown = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Shift).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
            
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                if (!isShiftDown)
                {
                    e.Handled = true;
                    // Defer to avoid altering text layout during key processing
                    this.DispatcherQueue.TryEnqueue(() => SendMessage());
                }
                // If Shift is down, we let the TextBox handle it (inserts a new line)
            }
        }

        private void Send_Click(object sender, RoutedEventArgs e)
        {
            if (_engine.IsGenerating)
            {
                _isCanceled = true;
                _engine.Stop();
                UpdateSendButtonState(false);
            }
            else
            {
                _isCanceled = false;
                SendMessage();
            }
        }

        private async void SendMessage()
        {
            if (string.IsNullOrWhiteSpace(InputBox.Text) || _engine.IsGenerating) return;

            _agentIterationCount = 0;

            // Auto-load model if not loaded yet
            if (!_isModelLoadedInRAM)
            {
                if (string.IsNullOrWhiteSpace(_settings.ModelPath))
                {
                    _messages.Add(new ChatMessage { Text = LocalizationManager.GetString("NoModelSelected", "No model selected. Please select a model in 'Load Model' first."), IsUser = false });
                    return;
                }
                await ExecuteLoadModelToRAM();
                if (!_isModelLoadedInRAM) return; // Load failed
            }

            string prompt = InputBox.Text;
            InputBox.Text = "";
            
            string originalPrompt = prompt;
            
            _messages.Add(new ChatMessage { Text = prompt, IsUser = true });
            
            if (_currentConversation.Title.StartsWith("Chat ") && _messages.Count == 1)
            {
                string firstLine = originalPrompt.Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? originalPrompt;
                _currentConversation.Title = firstLine.Length > 25 ? firstLine.Substring(0, 25).Trim() + "..." : firstLine.Trim();
                
                // Workaround to refresh the items in listview without full INotifyPropertyChanged on Title
                int idx = ConversationsList.SelectedIndex;
                ConversationsList.ItemsSource = null;
                ConversationsList.ItemsSource = _chatManager.Conversations;
                ConversationsList.SelectedIndex = idx;
            }

            _currentBotMessage = new ChatMessage { Text = "", IsUser = false };
            _messages.Add(_currentBotMessage);
            _chatManager.Save();

            string sysPrompt = GetAgentSystemPrompt();

            string formattedPrompt = $"<|system|>\n{sysPrompt}\n";
            var recentMessages = _messages.Skip(System.Math.Max(0, _messages.Count - 6)).ToList();
            int totalLength = 0;
            foreach (var msg in recentMessages)
            {
                if (!string.IsNullOrEmpty(msg.HiddenContext))
                {
                    formattedPrompt += msg.HiddenContext;
                }
                if (!string.IsNullOrEmpty(msg.Text))
                {
                    string msgText = msg.Text;
                    if (msgText.Length > 1000) msgText = msgText.Substring(0, 1000) + "\n...[truncated to save context]";
                    totalLength += msgText.Length;
                    formattedPrompt += msg.IsUser ? $"<|user|>\n{msgText}\n" : $"<|model|>\n{msgText}\n";
                }
            }
            // Safe reminder at the end of context to prevent amnesia
            if (ModeSelector.SelectedIndex == 1)
            {
                formattedPrompt += "<|user|>\n[SYSTEM REMINDER: You are in Agent Mode. If you need to use a tool, use EXACTLY the XML format wrapped in <think> tags. If you are 100% finished with all tasks, STOP using tools and just write a BRIEF text summary of what you did. DO NOT write code blocks or full code in your final response!]\n";
            }
            
            formattedPrompt += "<|model|>\n";

            // Prevent crashes by truncating the prompt if it's too long
            string sysPromptPart = $"<|system|>\n{sysPrompt}\n";
            if (formattedPrompt.Length > 8000)
            {
                string historyPart = formattedPrompt.Substring(sysPromptPart.Length);
                int allowedLength = 8000 - sysPromptPart.Length;
                if (allowedLength > 0 && historyPart.Length > allowedLength)
                {
                    historyPart = "...[context truncated]...\n" + historyPart.Substring(historyPart.Length - allowedLength);
                    formattedPrompt = sysPromptPart + historyPart;
                }
            }

            Task.Run(() => {
                try {
                    _engine.Generate(formattedPrompt);
                } catch (Exception ex) {
                    System.Diagnostics.Debug.WriteLine(ex);
                    App.LogCrash("SendMessage.Generate", ex);
                }
            });
            await Task.Delay(300);
            _timer.Start();
            UpdateSendButtonState(true);
            
            ChatList.UpdateLayout();
            if (_chatScrollViewer == null) _chatScrollViewer = GetScrollViewer(ChatList);
            if (_chatScrollViewer != null)
                _chatScrollViewer.ChangeView(null, _chatScrollViewer.ScrollableHeight, null, false);
            else
                ChatList.ScrollIntoView(_currentBotMessage);
        }

        private void UpdateSendButtonState(bool? isGenerating = null)
        {
            bool generating = isGenerating ?? _engine.IsGenerating;
            if (generating)
            {
                SendButtonIcon.Glyph = "\uE71A"; // Stop icon
                SendButton.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 200, 50, 50));
            }
            else
            {
                SendButtonIcon.Glyph = "\uE122"; // Send icon
                SendButton.ClearValue(Button.BackgroundProperty);
            }
        }

        private ScrollViewer _chatScrollViewer;

        private ScrollViewer GetScrollViewer(DependencyObject depObj)
        {
            if (depObj is ScrollViewer viewer) return viewer;

            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(depObj); i++)
            {
                var child = VisualTreeHelper.GetChild(depObj, i);
                var result = GetScrollViewer(child);
                if (result != null) return result;
            }
            return null;
        }

        private void Timer_Tick(DispatcherQueueTimer sender, object args)
        {
            if (_engine.IsGenerating)
            {
                string newTokens = _engine.GetNewTokens();
                if (!string.IsNullOrEmpty(newTokens))
                {
                    _currentBotMessage.Text += newTokens;
                    
                    // Stop sequence filtering to prevent repetition loops and hallucinated tags
                    string[] stopSequences = new[] { "<end_of_turn>", "<|eot_id|>", "<|im_end|>", "<|file_separator|>", "<|endoftext|>", "<|user|>", "<|model|>", "<|system|>" };
                    foreach (var seq in stopSequences)
                    {
                        int idx = _currentBotMessage.Text.IndexOf(seq);
                        if (idx >= 0)
                        {
                            _currentBotMessage.Text = _currentBotMessage.Text.Substring(0, idx).TrimEnd();
                            _engine.Stop();
                            break;
                        }
                    }

                    if (_currentBotMessage.Text.Contains("<create_file"))
                        _currentBotMessage.ActionStatus = "Escribiendo...";
                    else if (_currentBotMessage.Text.Contains("<run_cmd"))
                        _currentBotMessage.ActionStatus = "Ejecutando...";
                    else if (_currentBotMessage.Text.Contains("<read_file"))
                        _currentBotMessage.ActionStatus = "Leyendo...";
                    else
                        _currentBotMessage.ActionStatus = "Pensando...";
                        
                    ChatList.UpdateLayout();

                    if (_chatScrollViewer == null) _chatScrollViewer = GetScrollViewer(ChatList);
                    if (_chatScrollViewer != null)
                    {
                        // Deshabilitar animación para un scroll instantáneo a medida que llegan los tokens
                        _chatScrollViewer.ChangeView(null, _chatScrollViewer.ScrollableHeight, null, true);
                    }
                    else
                    {
                        ChatList.ScrollIntoView(_currentBotMessage);
                    }
                }
            }
            else
            {
                // Grab any remaining tokens that were generated just before IsGenerating turned false
                string finalTokens = _engine.GetNewTokens();
                if (!string.IsNullOrEmpty(finalTokens))
                {
                    _currentBotMessage.Text += finalTokens;
                }

                _timer.Stop();
                UpdateSendButtonState(false);
                
                if (_isCanceled)
                {
                    _currentBotMessage.IsCanceledMessage = true;
                    _isCanceled = false;
                    _chatManager.Save();
                    return;
                }
                
                _chatManager.Save();
                
                if (!string.IsNullOrEmpty(_currentWorkspacePath) && ModeSelector.SelectedIndex == 1)
                {
                    CheckAndExecuteToolsAsync(_currentBotMessage.Text);
                }
            }
        }

        private string GetAgentSystemPrompt()
        {
            string sysPrompt = "You are a strict, precise AI assistant. If greeted, respond with a coherent greeting. Do not hallucinate. Do not invent information. Follow the user's query strictly and accurately.";
            if (!string.IsNullOrEmpty(_currentWorkspacePath))
            {
                if (ModeSelector.SelectedIndex == 1)
                {
                    sysPrompt += $"\n\n[NEURAL ENGINE DIRECTIVE]\n" +
                                 $"You are an internal Agentic Neural Engine with full, intelligent control over the workspace at '{_currentWorkspacePath}'.\n" +
                                 "You have the capability to act autonomously in background iterations using specific tools.\n\n" +
                                 "TOOL USAGE PROTOCOL:\n" +
                                 "To use a tool, you must output EXACTLY the following XML syntax, wrapped entirely inside <think> tags. Do not forget to CLOSE your tags properly (e.g. </create_file>)!\n" +
                                 "<think>\n" +
                                 "1. Create/Edit File: <create_file path=\"relative/path.ext\">content here</create_file>\n" +
                                 "2. Run Terminal Command: <run_cmd>command here</run_cmd>\n" +
                                 "3. Read File: <read_file>relative/path.ext</read_file>\n" +
                                 "</think>\n\n" +
                                 "CRITICAL RULES FOR TOOLS:\n" +
                                 "1. NO CHAT DURING OPERATIONS: When using a tool, start your response IMMEDIATELY with <think>. Do not write conversational text outside of it.\n" +
                                 "2. MULTIPLE STEPS: You must execute as many tools as necessary (one per iteration) to completely fulfill the user's request. Create all needed files, run all needed commands.\n" +
                                 "3. ONE TOOL PER TURN: Execute ONLY ONE tool per iteration. Wait for the [System Tool Result].\n" +
                                 "4. NO LOOPS: If a tool succeeds, move on to the next file or command. Do not repeat the exact same tool call.\n" +
                                 "5. TERMINATION: When all tasks are 100% complete, STOP using tools. Output a BRIEF, normal text summary WITHOUT <think> tags explaining what you did. DO NOT output code blocks or full code in your final response. This is the ONLY way to end the agent loop.";
                }
                else if (ModeSelector.SelectedIndex == 2)
                {
                    sysPrompt += $"\n\nYou are a PLANNER for the user's workspace at '{_currentWorkspacePath}'.\n" +
                                 "Do NOT execute actions or write code yet. Your goal is to deeply analyze the user's request, break it down into a step-by-step plan, ask clarifying questions, and improve the idea. Wait for user approval before anything else.";
                }
            }
            return sysPrompt;
        }

        private async void CheckAndExecuteToolsAsync(string text)
        {
            try
            {
                System.IO.File.AppendAllText(@"D:\TRABAJO\llmshort\agent_debug.txt", "\n\n=== AGENT OUTPUT ===\n" + text + "\n====================\n");
            }
            catch { }

            string toolResult = "";
            bool executed = false;

            try
            {
                // Remove Markdown code block wrappers robustly so they don't interfere with the XML content
                text = System.Text.RegularExpressions.Regex.Replace(text, @"```\w*\r?\n", "");
                text = text.Replace("```", "");

                if (text.Contains("<create_file", StringComparison.OrdinalIgnoreCase))
                {
                    var match = System.Text.RegularExpressions.Regex.Match(text, @"<create_file\s+path=[""']([^""']+)[""']\s*>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (match.Success)
                    {
                        string relPath = match.Groups[1].Value;
                        int startIndex = match.Index + match.Length;
                        
                        // Try to find the closing tag. If it forgot, stop at </think> or end of string.
                        int endIndex = text.IndexOf("</create_file>", startIndex, StringComparison.OrdinalIgnoreCase);
                        if (endIndex == -1) endIndex = text.IndexOf("</think>", startIndex, StringComparison.OrdinalIgnoreCase);
                        if (endIndex == -1) endIndex = text.Length;

                        string content = text.Substring(startIndex, endIndex - startIndex).Trim();
                        
                        string absPath = System.IO.Path.Combine(_currentWorkspacePath, relPath);
                        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(absPath));
                        System.IO.File.WriteAllText(absPath, content);
                        
                        toolResult = $"[System]: File '{relPath}' created successfully.";
                        executed = true;
                    }
                }
                else if (text.Contains("<run_cmd", StringComparison.OrdinalIgnoreCase))
                {
                    int startIndex = text.IndexOf("<run_cmd", StringComparison.OrdinalIgnoreCase);
                    startIndex = text.IndexOf(">", startIndex) + 1;
                    
                    int endIndex = text.IndexOf("</run_cmd>", startIndex, StringComparison.OrdinalIgnoreCase);
                    if (endIndex == -1) endIndex = text.IndexOf("</think>", startIndex, StringComparison.OrdinalIgnoreCase);
                    if (endIndex == -1) endIndex = text.Length;
                    
                    string cmd = text.Substring(startIndex, endIndex - startIndex).Trim();
                    
                    var psi = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = $"/c {cmd}",
                        WorkingDirectory = _currentWorkspacePath,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    
                    var proc = System.Diagnostics.Process.Start(psi);
                    string output = await proc.StandardOutput.ReadToEndAsync();
                    string error = await proc.StandardError.ReadToEndAsync();
                    proc.WaitForExit();
                    
                    toolResult = $"[System Command Result]:\n{output}\n{error}";
                    executed = true;
                }
                else if (text.Contains("<read_file", StringComparison.OrdinalIgnoreCase))
                {
                    int startIndex = text.IndexOf("<read_file", StringComparison.OrdinalIgnoreCase);
                    startIndex = text.IndexOf(">", startIndex) + 1;
                    
                    int endIndex = text.IndexOf("</read_file>", startIndex, StringComparison.OrdinalIgnoreCase);
                    if (endIndex == -1) endIndex = text.IndexOf("</think>", startIndex, StringComparison.OrdinalIgnoreCase);
                    if (endIndex == -1) endIndex = text.Length;
                    
                    string relPath = text.Substring(startIndex, endIndex - startIndex).Trim();
                    string absPath = System.IO.Path.Combine(_currentWorkspacePath, relPath);
                    if (System.IO.File.Exists(absPath))
                    {
                        string content = System.IO.File.ReadAllText(absPath);
                        toolResult = $"[System File Content of '{relPath}']:\n{content}";
                    }
                    else
                    {
                        toolResult = $"[System Error]: File '{relPath}' not found.";
                    }
                    executed = true;
                }
                else
                {
                    // No valid XML tool found. Stop loop.
                    executed = false;
                }
            }
            catch (System.Exception ex)
            {
                toolResult = $"[System Tool Error]: {ex.Message}";
                executed = true;
            }

            if (executed)
            {
                _agentIterationCount++;
                if (_agentIterationCount >= 10)
                {
                    _currentBotMessage.Text = "Agent iteration limit reached. Stopping execution to prevent infinite loop.";
                    _currentBotMessage.IsHidden = false;
                    _currentBotMessage.ActionStatus = "";
                    _chatManager.Save();
                    return;
                }

                // Append history to HiddenContext instead of inserting into _messages to prevent UI jumping
                string oldText = _currentBotMessage.Text;
                if (!oldText.Contains("<think>"))
                    oldText = $"<think>\n{oldText}\n</think>";
                
                _currentBotMessage.HiddenContext += $"<|model|>\n{oldText}\n";
                _currentBotMessage.HiddenContext += $"<|user|>\n<think>\n[System Tool Result]:\n{toolResult}\n</think>\n";
                
                // REUSE the current bot message to avoid jumping layouts!
                _currentBotMessage.Text = "";
                _currentBotMessage.ActionStatus = "Procesando...";
                
                _chatManager.Save();
                string sysPrompt = GetAgentSystemPrompt();
                
                // Build iterative prompt
                string formattedPrompt = $"<|system|>\n{sysPrompt}\n";
                
                var recentMessages = _messages.Skip(System.Math.Max(0, _messages.Count - 6)).ToList();
                int totalLength = 0;
                foreach (var msg in recentMessages)
                {
                    if (!string.IsNullOrEmpty(msg.HiddenContext))
                    {
                        formattedPrompt += msg.HiddenContext;
                    }
                    if (!string.IsNullOrEmpty(msg.Text))
                    {
                        string msgText = msg.Text;
                        if (msgText.Length > 1000) msgText = msgText.Substring(0, 1000) + "\n...[truncated to save context]";
                        totalLength += msgText.Length;
                        formattedPrompt += msg.IsUser ? $"<|user|>\n{msgText}\n" : $"<|model|>\n{msgText}\n";
                    }
                }
                // Safe reminder at the end of context to prevent amnesia
                if (ModeSelector.SelectedIndex == 1)
                {
                    formattedPrompt += "<|user|>\n[SYSTEM REMINDER: You are in Agent Mode. If you need to use a tool, use EXACTLY the XML format wrapped in <think> tags. If you are 100% finished with all tasks, STOP using tools and just write a BRIEF text summary of what you did. DO NOT write code blocks or full code in your final response!]\n";
                }
                
                formattedPrompt += "<|model|>\n";
                
                // Prevent crashes by truncating the prompt if it's too long
                string sysPromptPart = $"<|system|>\n{sysPrompt}\n";
                if (formattedPrompt.Length > 8000)
                {
                    string historyPart = formattedPrompt.Substring(sysPromptPart.Length);
                    int allowedLength = 8000 - sysPromptPart.Length;
                    if (allowedLength > 0 && historyPart.Length > allowedLength)
                    {
                        historyPart = "...[context truncated]...\n" + historyPart.Substring(historyPart.Length - allowedLength);
                        formattedPrompt = sysPromptPart + historyPart;
                    }
                }
                
                System.Threading.Tasks.Task.Run(() => {
                    try {
                        _engine.Generate(formattedPrompt);
                    } catch (System.Exception ex) {
                        System.Diagnostics.Debug.WriteLine(ex);
                        App.LogCrash("CheckAndExecuteToolsAsync.Generate", ex);
                    }
                });
            await System.Threading.Tasks.Task.Delay(300);
            _timer.Start();
            UpdateSendButtonState(true);
            }
        }
    }
}
