using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using DayZChatReader.Config;

namespace DayZChatReader.Logging;

public sealed class ChatLogStore
{
    private const int MaxInMemoryEntries = 1000;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public ObservableCollection<ChatEntry> Entries { get; } = [];

    public string LogPath => Path.Combine(ConfigStore.AppDataDir, "chatlog.jsonl");

    public void Append(ChatEntry entry)
    {
        if (Application.Current?.Dispatcher.CheckAccess() == false)
        {
            Application.Current.Dispatcher.Invoke(() => Append(entry));
            return;
        }

        Entries.Add(entry);
        while (Entries.Count > MaxInMemoryEntries) Entries.RemoveAt(0);
        TryPersist(entry);
    }

    private void TryPersist(ChatEntry entry)
    {
        try
        {
            Directory.CreateDirectory(ConfigStore.AppDataDir);
            using var fs = new FileStream(LogPath, FileMode.Append, FileAccess.Write, FileShare.Read);
            using var sw = new StreamWriter(fs);
            var line = JsonSerializer.Serialize(new
            {
                ts = entry.Timestamp,
                text = entry.Text,
                conf = entry.Confidence,
                channel = entry.Channel.ToString(),
            }, JsonOptions);
            sw.WriteLine(line);
        }
        catch
        {
            // Persistence is best-effort; never let logging crash the app.
        }
    }
}
