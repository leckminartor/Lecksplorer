using Lecksplorer.App.Infrastructure;
using Lecksplorer.Core.Models;
using Lecksplorer.Core.Settings;

namespace Lecksplorer.App.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    public SettingsViewModel(AppSettings settings)
    {
        Settings = settings;
        ThreadPriorityIndex = settings.ThreadPriority;
        NotationIndex = (int)settings.Notation;
        Id3Index = (int)settings.Id3Version;
        CommentModeIndex = (int)settings.CommentMode;
        LanguageIndex = settings.Language switch { "de" => 1, "ru" => 2, _ => 0 };
    }

    public AppSettings Settings { get; }
    public int MaxThreads => Math.Max(1, Environment.ProcessorCount * 2);

    private int _threadPriorityIndex;
    public int ThreadPriorityIndex { get => _threadPriorityIndex; set => Set(ref _threadPriorityIndex, value); }

    private int _notationIndex;
    public int NotationIndex { get => _notationIndex; set => Set(ref _notationIndex, value); }

    private int _id3Index;
    public int Id3Index { get => _id3Index; set => Set(ref _id3Index, value); }

    private int _commentModeIndex;
    public int CommentModeIndex { get => _commentModeIndex; set => Set(ref _commentModeIndex, value); }

    private int _languageIndex;
    public int LanguageIndex { get => _languageIndex; set => Set(ref _languageIndex, value); }

    public void Apply()
    {
        Settings.ThreadPriority = ThreadPriorityIndex;
        Settings.Notation = (KeyNotation)Math.Clamp(NotationIndex, 0, 2);
        Settings.Id3Version = (Id3VersionChoice)Math.Clamp(Id3Index, 0, 2);
        Settings.CommentMode = (CommentMode)Math.Clamp(CommentModeIndex, 0, 2);
        Settings.Language = LanguageIndex switch { 1 => "de", 2 => "ru", _ => "en" };
        Settings.Normalize();
    }
}
