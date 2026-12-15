using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Lecksplorer.Analysis;
using Lecksplorer.App.Infrastructure;
using Lecksplorer.App.Views;
using Lecksplorer.Core.Models;
using Lecksplorer.Core.Services;
using Lecksplorer.Core.Settings;
using Lecksplorer.Player;
using Lecksplorer.Tags;

namespace Lecksplorer.App.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly AudioAnalyzer _analyzer = new();
    private readonly AudioPlayer _player = new();
    private readonly DispatcherTimer _timer;
    private CancellationTokenSource? _processingCts;
    private TrackItem? _selectedTrack;
    private bool _isProcessing;
    private bool _isPlaying;
    private bool _isPaused;
    private string _statusText = "Ready";
    private double _progressValue;
    private double _progressMaximum = 1;
    private double _positionSeconds;
    private double _durationSeconds;
    private string _timeText = "0:00 / 0:00";
    private bool _updatingPosition;
    private TaskbarProgress? _taskbar;
    private int _lastProcessedCount;
    private int _lastErrorCount;

    public MainViewModel(AppSettings settings)
    {
        Settings = settings;
        Tracks = new ObservableCollection<TrackItem>();
        Tracks.CollectionChanged += OnTracksChanged;
        TracksView = CollectionViewSource.GetDefaultView(Tracks);
        TracksView.SortDescriptions.Add(new SortDescription(nameof(TrackItem.ArtistOrFileName), ListSortDirection.Ascending));

        AddFilesCommand = new AsyncRelayCommand(AddFilesAsync);
        AddFolderCommand = new AsyncRelayCommand(AddFolderAsync);
        RemoveSelectedCommand = new RelayCommand(RemoveSelected, () => SelectedTrack is not null && !IsProcessing);
        ClearAllCommand = new RelayCommand(ClearAll, () => Tracks.Count > 0 && !IsProcessing);
        ProcessCommand = new AsyncRelayCommand(ProcessAsync, () => Tracks.Count > 0 && !IsProcessing);
        StopCommand = new RelayCommand(StopProcessing, () => IsProcessing);
        ExportCommand = new RelayCommand(ExportCsv, () => Tracks.Count > 0 && !IsProcessing);
        SettingsCommand = new RelayCommand(OpenSettings);
        PropertiesCommand = new AsyncRelayCommand(OpenPropertiesAsync, () => SelectedTrack is not null);
        DeleteFileCommand = new RelayCommand(DeleteSelectedFile, () => SelectedTrack is not null && !IsProcessing);
        MarkSelectedCommand = new RelayCommand(MarkSelected, () => SelectedTrack is not null);
        MarkUnknownBpmCommand = new RelayCommand(() => MarkUnknown(unknownBpm: true), () => Tracks.Count > 0);
        MarkUnknownKeyCommand = new RelayCommand(() => MarkUnknown(unknownBpm: false), () => Tracks.Count > 0);
        RefreshItunesCommand = new AsyncRelayCommand(RefreshITunesAsync, () => Tracks.Count > 0);
        CheckUpdatesCommand = new AsyncRelayCommand(CheckUpdatesAsync);
        AboutCommand = new RelayCommand(ShowAbout);
        PlayPauseCommand = new AsyncRelayCommand(TogglePlayAsync, () => SelectedTrack is not null);
        StopPlaybackCommand = new RelayCommand(StopPlayback, () => IsPlaying || IsPaused);
        SelectAllCommand = new RelayCommand(() => AllChecked = !(AllChecked == true));
        ClearCheckedCommand = new RelayCommand(() => { foreach (var t in Tracks) t.IsChecked = false; });

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _timer.Tick += (_, _) => UpdatePosition();
        _player.PlaybackStopped += (_, _) => Application.Current.Dispatcher.BeginInvoke(() =>
        {
            IsPlaying = false;
            _isPaused = false;
            _timer.Stop();
            PositionSeconds = 0;
            UpdateTimeText();
        });

        LocalizationManager.Instance.SetLanguage(settings.Language);
        StatusText = LocalizationManager.T("Ready");
    }

    public AppSettings Settings { get; private set; }
    public ObservableCollection<TrackItem> Tracks { get; }
    public ICollectionView TracksView { get; }

    public AsyncRelayCommand AddFilesCommand { get; }
    public AsyncRelayCommand AddFolderCommand { get; }
    public RelayCommand RemoveSelectedCommand { get; }
    public RelayCommand ClearAllCommand { get; }
    public AsyncRelayCommand ProcessCommand { get; }
    public RelayCommand StopCommand { get; }
    public RelayCommand ExportCommand { get; }
    public RelayCommand SettingsCommand { get; }
    public AsyncRelayCommand PropertiesCommand { get; }
    public RelayCommand DeleteFileCommand { get; }
    public RelayCommand MarkSelectedCommand { get; }
    public RelayCommand MarkUnknownBpmCommand { get; }
    public RelayCommand MarkUnknownKeyCommand { get; }
    public AsyncRelayCommand RefreshItunesCommand { get; }
    public AsyncRelayCommand CheckUpdatesCommand { get; }
    public RelayCommand AboutCommand { get; }
    public AsyncRelayCommand PlayPauseCommand { get; }
    public RelayCommand StopPlaybackCommand { get; }
    public RelayCommand SelectAllCommand { get; }
    public RelayCommand ClearCheckedCommand { get; }

    public event Action<TrackItem>? TrackQueued;

    public TrackItem? SelectedTrack
    {
        get => _selectedTrack;
        set
        {
            if (!Set(ref _selectedTrack, value)) return;
            if (value is not null && (_isPlaying || _isPaused)) StopPlayback();
            OnPropertyChanged(nameof(SelectedArtistTitle));
            OnPropertyChanged(nameof(SelectedCover));
            OnPropertyChanged(nameof(SelectedBpmText));
            OnPropertyChanged(nameof(SelectedKeyText));
            OnPropertyChanged(nameof(SelectedAlbum));
            RefreshCommands();
        }
    }

    public string SelectedArtistTitle
    {
        get
        {
            if (SelectedTrack is null) return LocalizationManager.T("NoTrack");
            var artist = string.IsNullOrWhiteSpace(SelectedTrack.Artist) ? SelectedTrack.FileName : SelectedTrack.Artist;
            return string.IsNullOrWhiteSpace(SelectedTrack.Title) ? artist : artist + " // " + SelectedTrack.Title;
        }
    }

    public ImageSource? SelectedCover => SelectedTrack?.Cover;
    public string SelectedBpmText => SelectedTrack?.BpmText ?? "—";
    public string SelectedKeyText => SelectedTrack is null || string.IsNullOrWhiteSpace(SelectedTrack.KeyDisplay)
        ? "—" : SelectedTrack.KeyDisplay;
    public string SelectedAlbum => SelectedTrack?.Album ?? string.Empty;

    public bool IsProcessing
    {
        get => _isProcessing;
        private set
        {
            if (!Set(ref _isProcessing, value)) return;
            OnPropertyChanged(nameof(IsIdle));
            RefreshCommands();
        }
    }

    public bool IsIdle => !IsProcessing;

    public bool IsPlaying
    {
        get => _isPlaying;
        private set
        {
            if (!Set(ref _isPlaying, value)) return;
            OnPropertyChanged(nameof(PlayPauseGlyph));
            RefreshCommands();
        }
    }

    public bool IsPaused
    {
        get => _isPaused;
        private set
        {
            if (!Set(ref _isPaused, value)) return;
            RefreshCommands();
        }
    }

    public string PlayPauseGlyph => IsPlaying ? "\uE769" : "\uE768";

    public string StatusText
    {
        get => _statusText;
        set => Set(ref _statusText, value);
    }

    public double ProgressValue
    {
        get => _progressValue;
        set => Set(ref _progressValue, value);
    }

    public double ProgressMaximum
    {
        get => _progressMaximum;
        set => Set(ref _progressMaximum, Math.Max(1, value));
    }

    public double PositionSeconds
    {
        get => _positionSeconds;
        set
        {
            if (_updatingPosition) { Set(ref _positionSeconds, value); return; }
            if (!Set(ref _positionSeconds, value)) return;
            if (_isPlaying || _isPaused) _player.Position = TimeSpan.FromSeconds(value);
        }
    }

    public double DurationSeconds
    {
        get => _durationSeconds;
        private set
        {
            if (!Set(ref _durationSeconds, Math.Max(0, value))) return;
            OnPropertyChanged(nameof(SliderMaximum));
        }
    }

    public double SliderMaximum => DurationSeconds > 0.1 ? DurationSeconds : 1;

    public string TimeText
    {
        get => _timeText;
        private set => Set(ref _timeText, value);
    }

    public bool? AllChecked
    {
        get
        {
            if (Tracks.Count == 0) return false;
            var checkedCount = Tracks.Count(t => t.IsChecked);
            return checkedCount == 0 ? false : checkedCount == Tracks.Count ? true : null;
        }
        set
        {
            if (value is null) return;
            foreach (var t in Tracks) t.IsChecked = value.Value;
            OnPropertyChanged();
        }
    }

    public string CountText => Tracks.Count == 0
        ? LocalizationManager.T("CountNone")
        : string.Format(LocalizationManager.T("CountTracks"), Tracks.Count, Tracks.Count(t => t.IsChecked));

    public Visibility ToolbarCaptionsVisibility =>
        Settings.ShowToolbarCaptions ? Visibility.Visible : Visibility.Collapsed;

    public Visibility EmptyStateVisibility => Tracks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    public async Task AddPathsAsync(IEnumerable<string> paths)
    {
        var inputs = paths.Where(p => !string.IsNullOrWhiteSpace(p)).ToArray();
        if (inputs.Length == 0) return;

        StatusText = LocalizationManager.T("Scanning");
        List<string> files;
        try
        {
            files = await Task.Run(() => FileScanner.Expand(inputs, Settings.Recurse));
        }
        catch (Exception ex)
        {
            StatusText = string.Format(LocalizationManager.T("ScanFailed"), ex.Message);
            return;
        }

        var existing = new HashSet<string>(Tracks.Select(t => t.Path), StringComparer.OrdinalIgnoreCase);
        var added = new List<TrackItem>();
        foreach (var file in files)
        {
            if (!existing.Add(file)) continue;
            var item = new TrackItem(file);
            item.PropertyChanged += OnTrackPropertyChanged;
            Tracks.Add(item);
            added.Add(item);
        }

        if (added.Count == 0)
        {
            StatusText = LocalizationManager.T("NoNewFiles");
            return;
        }

        if (files.Count > 0)
            Settings.RecentFolder = Path.GetDirectoryName(files[0]) ?? Settings.RecentFolder;

        StatusText = string.Format(LocalizationManager.T("ReadingTags"), added.Count);
        var notation = Settings.Notation;
        await Task.Run(() =>
        {
            Parallel.ForEach(added, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Settings.Threads) }, item =>
            {
                try
                {
                    var info = TagService.Read(item.Path);
                    Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
                    {
                        item.ApplyTagInfo(info, notation);
                        item.Status = LocalizationManager.T("NotAnalyzed");
                    });
                }
                catch (Exception ex)
                {
                    Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
                    {
                        item.Status = LocalizationManager.T("TagReadError");
                        item.Error = ex.Message;
                    });
                }
            });
        });

        StatusText = string.Format(LocalizationManager.T("AddedFiles"), added.Count);
        RefreshCounts();
    }

    private async Task AddFilesAsync()
    {
        var dialog = new OpenFileDialog
        {
            Filter = FileScanner.FilterText,
            Multiselect = true,
            InitialDirectory = Directory.Exists(Settings.RecentFolder) ? Settings.RecentFolder : null,
            Title = LocalizationManager.T("AddAudioTitle")
        };
        if (dialog.ShowDialog() == true) await AddPathsAsync(dialog.FileNames);
    }

    private async Task AddFolderAsync()
    {
        var dialog = new OpenFolderDialog
        {
            Multiselect = false,
            InitialDirectory = Directory.Exists(Settings.RecentFolder) ? Settings.RecentFolder : null,
            Title = LocalizationManager.T("AddFolderTitle")
        };
        if (dialog.ShowDialog() == true) await AddPathsAsync(new[] { dialog.FolderName });
    }

    private void RemoveSelected()
    {
        if (SelectedTrack is null) return;
        RemoveTrack(SelectedTrack);
    }

    private void RemoveTrack(TrackItem item)
    {
        item.PropertyChanged -= OnTrackPropertyChanged;
        Tracks.Remove(item);
        if (SelectedTrack == item)
        {
            StopPlayback();
            SelectedTrack = Tracks.FirstOrDefault();
        }
        RefreshCounts();
    }

    private void ClearAll()
    {
        if (Tracks.Count == 0) return;
        if (MessageBox.Show(LocalizationManager.T("ConfirmClear"), LocalizationManager.T("AppName"),
                MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        StopProcessing();
        StopPlayback();
        foreach (var t in Tracks) t.PropertyChanged -= OnTrackPropertyChanged;
        Tracks.Clear();
        SelectedTrack = null;
        StatusText = LocalizationManager.T("Ready");
        RefreshCounts();
    }

    private async Task ProcessAsync()
    {
        if (IsProcessing) return;

        var dialog = new ProcessingWindow(Settings.Clone()) { Owner = Application.Current.MainWindow };
        if (dialog.ShowDialog() != true) return;

        Settings.GetBpm = dialog.CalculateBpm;
        Settings.GetKey = dialog.CalculateKey;
        Settings.SaveTags = dialog.WriteTags;
        SettingsStore.Save(Settings);

        var targets = Tracks.Where(t => t.IsChecked).ToList();
        if (targets.Count == 0)
        {
            if (MessageBox.Show(LocalizationManager.T("NoTracksChecked"), LocalizationManager.T("AppName"),
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            targets = Tracks.ToList();
            foreach (var t in targets) t.IsChecked = true;
        }
        if (targets.Count == 0 || (!Settings.GetBpm && !Settings.GetKey))
        {
            StatusText = LocalizationManager.T("SelectBpmKey");
            return;
        }

        IsProcessing = true;
        _lastProcessedCount = 0;
        _lastErrorCount = 0;
        ProgressMaximum = targets.Count;
        ProgressValue = 0;
        _processingCts = new CancellationTokenSource();
        _taskbar = new TaskbarProgress(new System.Windows.Interop.WindowInteropHelper(Application.Current.MainWindow).Handle);
        _taskbar.SetState(TaskbarProgress.TaskbarProgressState.Normal);
        StatusText = string.Format(LocalizationManager.T("ProcessingProgress"), 0, targets.Count);

        var options = new AnalysisOptions(Settings.GetBpm, Settings.GetKey, Settings.MinBpm, Settings.MaxBpm, Settings.UseAiTempo);
        var writeOptions = BuildWriteOptions();
        var notation = Settings.Notation;
        var saveTags = Settings.SaveTags;
        var threads = Math.Clamp(Settings.Threads, 1, Math.Max(1, Environment.ProcessorCount * 2));
        var priority = MapPriority(Settings.ThreadPriority);
        var completed = 0;

        try
        {
            await Parallel.ForEachAsync(targets, new ParallelOptions
            {
                MaxDegreeOfParallelism = threads,
                CancellationToken = _processingCts.Token
            }, async (item, ct) =>
            {
                SetStatus(item, LocalizationManager.T("Analyzing") + "...");
                var oldPriority = Thread.CurrentThread.Priority;
                try
                {
                    try { Thread.CurrentThread.Priority = priority; } catch { }
                    var result = await _analyzer.AnalyzeAsync(item.Path, options, ct).ConfigureAwait(false);

                    var tagWritten = false;
                    string? tagError = null;
                    if (saveTags && (result.Bpm is not null || result.Key is not null))
                    {
                        try
                        {
                            TagService.Write(item.Path, result.Bpm, result.Key?.ClassicName, writeOptions);
                            tagWritten = true;
                        }
                        catch (Exception ex)
                        {
                            tagError = ex.Message;
                        }
                    }

                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        item.Bpm = result.Bpm is null ? null : Math.Round(result.Bpm.Value);
                        item.SetKey(result.Key, notation);
                        item.Status = tagError is not null
                            ? "Done, tag write failed"
                            : tagWritten ? LocalizationManager.T("TagsUpdated") : LocalizationManager.T("Done");
                        item.Error = tagError;
                        OnPropertyChanged(nameof(SelectedBpmText));
                        OnPropertyChanged(nameof(SelectedKeyText));
                        TrackQueued?.Invoke(item);
                    });
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref _lastErrorCount);
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        item.Status = LocalizationManager.T("Failed");
                        item.Error = ex.Message;
                    });
                }
                finally
                {
                    try { Thread.CurrentThread.Priority = oldPriority; } catch { }
                }

                var done = Interlocked.Increment(ref completed);
                Interlocked.Increment(ref _lastProcessedCount);
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    ProgressValue = done;
                    StatusText = string.Format(LocalizationManager.T("ProcessingProgress"), done, targets.Count);
                    _taskbar?.SetValue((ulong)done, (ulong)targets.Count);
                    RefreshCounts();
                });
            });
            StatusText = LocalizationManager.T("ProcessingFinished");
        }
        catch (OperationCanceledException)
        {
            StatusText = LocalizationManager.T("ProcessingStopped");
        }
        catch (Exception ex)
        {
            StatusText = string.Format(LocalizationManager.T("ProcessingFailed"), ex.Message);
        }
        finally
        {
            IsProcessing = false;
            _processingCts?.Dispose();
            _processingCts = null;
            _taskbar?.Dispose();
            _taskbar = null;
            ProgressValue = 0;
            RefreshCommands();
        }

        if (Settings.ShowCompletionDialog)
        {
            var errors = _lastErrorCount;
            var message = string.Format(LocalizationManager.T("ProcessedSummary"), _lastProcessedCount, targets.Count) +
                          (errors > 0 ? string.Format(LocalizationManager.T("ProcessedFailed"), errors) : string.Empty);
            MessageBox.Show(Application.Current.MainWindow, message, LocalizationManager.T("AppName"), MessageBoxButton.OK,
                errors > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
        }
    }

    private void StopProcessing()
    {
        if (!IsProcessing) return;
        _processingCts?.Cancel();
        StatusText = LocalizationManager.T("Stopping");
    }

    private void SetStatus(TrackItem item, string status)
    {
        Application.Current.Dispatcher.BeginInvoke(() => item.Status = status);
    }

    private TagWriteOptions BuildWriteOptions(bool forManualEdit = false) => new(
        forManualEdit || Settings.GetBpm,
        forManualEdit || Settings.GetKey,
        Settings.UpdateCommonTags,
        Settings.CommentMode,
        Settings.UpdateInitialKeyTag,
        Settings.UpdateTbpmTag,
        Settings.Id3Version,
        Settings.UpdateReadOnly,
        Settings.RetainFileDate);

    public async Task CommitEditsAsync(TrackItem item)
    {
        if (item.Bpm is null && string.IsNullOrWhiteSpace(item.KeyText)) return;
        try
        {
            var bpm = item.Bpm;
            var key = item.KeyValue?.ClassicName ?? item.KeyText;
            await Task.Run(() => TagService.Write(item.Path, bpm, key, BuildWriteOptions(forManualEdit: true)));
            item.Status = LocalizationManager.T("TagsUpdated");
            item.Error = null;
        }
        catch (Exception ex)
        {
            item.Status = LocalizationManager.T("TagWriteFailed");
            item.Error = ex.Message;
        }
    }

    private void ExportCsv()
    {
        var dialog = new SaveFileDialog
        {
            Filter = "Comma Separated Values file (*.csv)|*.csv|All files (*.*)|*.*",
            FileName = "lecksplorer.csv",
            InitialDirectory = Directory.Exists(Settings.RecentFolder) ? Settings.RecentFolder : null
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            CsvExporter.Export(Tracks.Select(t => t.ToTrack()), dialog.FileName);
            StatusText = string.Format(LocalizationManager.T("Exported"), dialog.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, LocalizationManager.T("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenSettings()
    {
        var dialog = new SettingsWindow(Settings.Clone()) { Owner = Application.Current.MainWindow };
        if (dialog.ShowDialog() != true) return;
        ApplySettings(dialog.Result);
    }

    public void ApplySettings(AppSettings settings)
    {
        settings.Normalize();
        Settings = settings;
        SettingsStore.Save(settings);
        LocalizationManager.Instance.SetLanguage(settings.Language);
        foreach (var track in Tracks) track.RefreshNotation(settings.Notation);
        OnPropertyChanged(nameof(Settings));
        OnPropertyChanged(nameof(ToolbarCaptionsVisibility));
        OnPropertyChanged(nameof(AllChecked));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(SelectedBpmText));
        OnPropertyChanged(nameof(SelectedKeyText));
        OnPropertyChanged(nameof(SelectedArtistTitle));
        RefreshCommands();
        StatusText = LocalizationManager.T("Ready");

        try
        {
            if (settings.ShellIntegration)
                ShellIntegration.Register(Environment.ProcessPath ?? string.Empty);
            else
                ShellIntegration.Unregister();
        }
        catch { }
    }

    private async Task OpenPropertiesAsync()
    {
        if (SelectedTrack is null) return;
        var index = Tracks.IndexOf(SelectedTrack);
        if (index < 0) index = 0;
        var window = new PropertiesWindow(LoadTagInfoAsync, index, Tracks.Count) { Owner = Application.Current.MainWindow };
        window.ShowDialog();
        await Task.CompletedTask;
    }

    private Task<(TagInfo Info, string Path)> LoadTagInfoAsync(int index)
    {
        if (index < 0 || index >= Tracks.Count) index = 0;
        var track = Tracks[index];
        try
        {
            var info = TagService.Read(track.Path);
            return Task.FromResult((info, track.Path));
        }
        catch (Exception ex)
        {
            return Task.FromResult((new TagInfo { Title = track.DisplayTitle, Comment = ex.Message }, track.Path));
        }
    }

    private void MarkSelected()
    {
        if (SelectedTrack is null) return;
        SelectedTrack.IsChecked = !SelectedTrack.IsChecked;
    }

    private void MarkUnknown(bool unknownBpm)
    {
        foreach (var track in Tracks)
        {
            if (unknownBpm && track.Bpm is null) track.Status = LocalizationManager.T("UnknownBpmStatus");
            if (!unknownBpm && string.IsNullOrWhiteSpace(track.KeyDisplay)) track.Status = LocalizationManager.T("UnknownKeyStatus");
        }
        RefreshCounts();
    }

    private void DeleteSelectedFile()
    {
        if (SelectedTrack is null) return;
        var track = SelectedTrack;
        if (MessageBox.Show($"{LocalizationManager.T("ConfirmDelete")}\n\n{track.FileName}\n\n{LocalizationManager.T("DeleteToRecycle")}",
                LocalizationManager.T("AppName"), MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK)
            return;
        StopPlayback();
        try
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(track.Path,
                Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            RemoveTrack(track);
            StatusText = string.Format(LocalizationManager.T("Deleted"), track.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, LocalizationManager.T("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task RefreshITunesAsync()
    {
        var library = ITunesLibraryUpdater.DefaultLibraryPath;
        if (!File.Exists(library))
        {
            var dialog = new OpenFileDialog
            {
                Filter = "iTunes library (*.xml)|*.xml|All files (*.*)|*.*",
                Title = LocalizationManager.T("SelectItunesTitle")
            };
            if (dialog.ShowDialog() != true) return;
            library = dialog.FileName;
        }

        var map = Tracks.Where(t => t.Bpm is not null)
            .GroupBy(t => t.Path, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Bpm!.Value, StringComparer.OrdinalIgnoreCase);
        if (map.Count == 0)
        {
            MessageBox.Show(LocalizationManager.T("NoBpmValues"), LocalizationManager.T("AppName"));
            return;
        }

        StatusText = LocalizationManager.T("UpdatingItunes");
        try
        {
            var count = await Task.Run(() => ITunesLibraryUpdater.UpdateBpm(library, map));
            StatusText = string.Format(LocalizationManager.T("ItunesUpdated"), count);
            MessageBox.Show(string.Format(LocalizationManager.T("ItunesUpdatedBox"), count), LocalizationManager.T("AppName"),
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusText = LocalizationManager.T("ItunesFailed");
            MessageBox.Show(ex.Message, LocalizationManager.T("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task CheckUpdatesAsync()
    {
        var result = await UpdateChecker.CheckAsync(Settings.UpdateUrl, UpdateChecker.CurrentVersion);
        MessageBox.Show(result.Message, LocalizationManager.T("CheckUpdates"), MessageBoxButton.OK,
            result.HasUpdate ? MessageBoxImage.Information : MessageBoxImage.Information);
    }

    private async Task TogglePlayAsync()
    {
        if (SelectedTrack is null) return;
        if (IsPlaying)
        {
            _player.Pause();
            IsPlaying = false;
            IsPaused = true;
            return;
        }
        if (IsPaused && _player.Duration > TimeSpan.Zero)
        {
            _player.Resume();
            IsPlaying = true;
            IsPaused = false;
            _timer.Start();
            return;
        }

        try
        {
            StatusText = "Decoding " + SelectedTrack.FileName + "...";
            await _player.PlayAsync(SelectedTrack.Path);
            IsPlaying = true;
            IsPaused = false;
            DurationSeconds = _player.Duration.TotalSeconds;
            UpdateTimeText();
            _timer.Start();
            StatusText = LocalizationManager.T("Ready");
        }
        catch (Exception ex)
        {
            StatusText = "Playback failed: " + ex.Message;
            MessageBox.Show(ex.Message, LocalizationManager.T("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void StopPlayback()
    {
        _timer.Stop();
        _player.Stop();
        IsPlaying = false;
        IsPaused = false;
        PositionSeconds = 0;
        UpdateTimeText();
    }

    private void UpdatePosition()
    {
        if (!IsPlaying) return;
        _updatingPosition = true;
        PositionSeconds = _player.Position.TotalSeconds;
        _updatingPosition = false;
        UpdateTimeText();
    }

    private void UpdateTimeText()
    {
        var pos = TimeSpan.FromSeconds(PositionSeconds);
        var total = TimeSpan.FromSeconds(Math.Max(DurationSeconds, _player.Duration.TotalSeconds));
        TimeText = $"{Format(pos)} / {Format(total)}";
    }

    private static string Format(TimeSpan t) => t.TotalHours >= 1
        ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
        : $"{t.Minutes}:{t.Seconds:00}";

    private void OnTracksChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshCounts();
        RefreshCommands();
    }

    private void OnTrackPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TrackItem.IsChecked) or nameof(TrackItem.Status))
        {
            OnPropertyChanged(nameof(AllChecked));
            RefreshCounts();
        }
        if (e.PropertyName is nameof(TrackItem.Bpm) or nameof(TrackItem.KeyText))
        {
            if (ReferenceEquals(sender, SelectedTrack))
            {
                OnPropertyChanged(nameof(SelectedBpmText));
                OnPropertyChanged(nameof(SelectedKeyText));
            }
        }
    }

    private void RefreshCounts()
    {
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(AllChecked));
        OnPropertyChanged(nameof(EmptyStateVisibility));
    }

    private void ShowAbout()
    {
        var dialog = new AboutWindow { Owner = Application.Current.MainWindow };
        dialog.ShowDialog();
    }

    private void RefreshCommands()
    {
        AddFilesCommand.RaiseCanExecuteChanged();
        AddFolderCommand.RaiseCanExecuteChanged();
        RemoveSelectedCommand.RaiseCanExecuteChanged();
        ClearAllCommand.RaiseCanExecuteChanged();
        ProcessCommand.RaiseCanExecuteChanged();
        StopCommand.RaiseCanExecuteChanged();
        ExportCommand.RaiseCanExecuteChanged();
        PropertiesCommand.RaiseCanExecuteChanged();
        DeleteFileCommand.RaiseCanExecuteChanged();
        MarkSelectedCommand.RaiseCanExecuteChanged();
        MarkUnknownBpmCommand.RaiseCanExecuteChanged();
        MarkUnknownKeyCommand.RaiseCanExecuteChanged();
        RefreshItunesCommand.RaiseCanExecuteChanged();
        PlayPauseCommand.RaiseCanExecuteChanged();
        StopPlaybackCommand.RaiseCanExecuteChanged();
    }

    private static ThreadPriority MapPriority(int value) => value switch
    {
        0 => ThreadPriority.Lowest,
        1 => ThreadPriority.BelowNormal,
        2 => ThreadPriority.BelowNormal,
        4 => ThreadPriority.AboveNormal,
        5 => ThreadPriority.Highest,
        6 => ThreadPriority.Highest,
        _ => ThreadPriority.Normal
    };

    public void Dispose()
    {
        StopPlayback();
        _player.Dispose();
        _processingCts?.Cancel();
        _processingCts?.Dispose();
    }
}
