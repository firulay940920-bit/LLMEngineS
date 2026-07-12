using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;

namespace LLMEngineWinUI
{
    public class Conversation : System.ComponentModel.INotifyPropertyChanged
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        private string _title = "New Chat";
        public string Title 
        { 
            get => _title; 
            set 
            {
                if (_title != value)
                {
                    _title = value;
                    PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Title)));
                }
            } 
        }

        public ObservableCollection<ChatMessage> Messages { get; set; } = new();
        public string WorkspacePath { get; set; } = "";

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
    }

    public class ProfileHistory
    {
        public string ProfileName { get; set; } = "";
        public List<Conversation> Conversations { get; set; } = new();
    }

    public class ConversationManager
    {
        private ProfileHistory _history = new();
        public ObservableCollection<Conversation> Conversations { get; private set; } = new();
        
        public void Load(string profileName)
        {
            Conversations.Clear();
            string path = Path.Combine(AppSettings.GetAppRoot(), $"history_{profileName}.json");
            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    _history = JsonSerializer.Deserialize<ProfileHistory>(json) ?? new ProfileHistory { ProfileName = profileName };
                    foreach(var c in _history.Conversations)
                    {
                        Conversations.Add(c);
                    }
                }
                catch { }
            }
            else
            {
                _history = new ProfileHistory { ProfileName = profileName };
            }
        }

        public void Save()
        {
            if (string.IsNullOrEmpty(_history.ProfileName)) return;
            string path = Path.Combine(AppSettings.GetAppRoot(), $"history_{_history.ProfileName}.json");
            try
            {
                _history.Conversations = new List<Conversation>(Conversations);
                string json = JsonSerializer.Serialize(_history, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(path, json);
            }
            catch { }
        }

        public Conversation CreateNew()
        {
            var c = new Conversation { Title = $"Chat {Conversations.Count + 1}" };
            Conversations.Add(c);
            Save();
            return c;
        }

        public void Delete(Conversation c)
        {
            if (Conversations.Contains(c))
            {
                Conversations.Remove(c);
                Save();
            }
        }
    }
}
