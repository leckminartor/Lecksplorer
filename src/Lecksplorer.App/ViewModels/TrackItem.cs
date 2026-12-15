using System.IO;
using System.Windows.Media.Imaging;
using Lecksplorer.App.Infrastructure;
using Lecksplorer.Core.Models;

namespace Lecksplorer.App.ViewModels;

public sealed class TrackItem : ObservableObject
{
    private string _status = "Not analyzed";
    private double? _bpm;
    private string _keyText = string.Empty;
    private MusicalKey? _keyValue;
    private bool _isChecked;
    private BitmapImage? _cover;
    private string? _error;

    public TrackItem(string path)
    {
        Path = path;
        try
        {
            var info = new FileInfo(path);
            Size = info.Length;
            Modified = info.LastWriteTime;
        }
        catch { }
        Format = System.IO.Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
    }

    public string Path { get; }
    public string FileName => System.IO.Path.GetFileName(Path);
    public string Artist { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public uint Year { get; set; }
    public string Comment { get; set; } = string.Empty;
    public TimeSpan Duration { get; set; }
    public long Size { get; set; }
    public DateTime Modified { get; set; }
    public string Format { get; set; }

    public string ArtistOrFileName => string.IsNullOrWhiteSpace(Artist) ? FileName : Artist;

    public string DisplayTitle => string.IsNullOrWhiteSpace(Title)
        ? System.IO.Path.GetFileNameWithoutExtension(Path)
        : Title;

    public string DurationText => Duration.TotalHours >= 1
        ? $"{(int)Duration.TotalHours}:{Duration.Minutes:00}:{Duration.Seconds:00}"
        : $"{Duration.Minutes}:{Duration.Seconds:00}";

    public string Status
    {
        get => _status;
        set => Set(ref _status, value);
    }

    public string? Error
    {
        get => _error;
        set => Set(ref _error, value);
    }

    public double? Bpm
    {
        get => _bpm;
        set
        {
            if (!Set(ref _bpm, value)) return;
            OnPropertyChanged(nameof(BpmText));
            OnPropertyChanged(nameof(BpmEdit));
        }
    }

    public string BpmText => _bpm is null ? string.Empty : _bpm.Value.ToString("0.#");

    public string BpmEdit
    {
        get => BpmText;
        set
        {
            if (string.IsNullOrWhiteSpace(value)) Bpm = null;
            else if (double.TryParse(value, out var bpm)) Bpm = bpm;
        }
    }

    public string KeyText
    {
        get => _keyText;
        set
        {
            if (!Set(ref _keyText, value)) return;
            if (MusicalKey.TryParseClassic(value, out var parsed)) _keyValue = parsed;
            else _keyValue = null;
            OnPropertyChanged(nameof(KeyDisplay));
        }
    }

    public string KeyDisplay => string.IsNullOrWhiteSpace(_keyText) ? string.Empty : _keyText;

    public MusicalKey? KeyValue => _keyValue;

    public bool IsChecked
    {
        get => _isChecked;
        set => Set(ref _isChecked, value);
    }

    public BitmapImage? Cover
    {
        get => _cover;
        private set => Set(ref _cover, value);
    }

    public void SetKey(MusicalKey? key, KeyNotation notation)
    {
        _keyValue = key;
        _keyText = key?.ToDisplay(notation) ?? string.Empty;
        OnPropertyChanged(nameof(KeyText));
        OnPropertyChanged(nameof(KeyDisplay));
    }

    public void RefreshNotation(KeyNotation notation)
    {
        if (_keyValue is null) return;
        _keyText = _keyValue.ToDisplay(notation);
        OnPropertyChanged(nameof(KeyText));
        OnPropertyChanged(nameof(KeyDisplay));
    }

    public void ApplyTagInfo(TagInfo info, KeyNotation notation)
    {
        Artist = info.Artist;
        Title = info.Title;
        Album = info.Album;
        Genre = info.Genre;
        Year = info.Year;
        Comment = info.Comment;
        Duration = info.Duration;
        Bpm = info.Bpm;
        SetKey(MusicalKey.TryParseClassic(info.Key, out var key) ? key : null, notation);
        if (!string.IsNullOrWhiteSpace(info.Key) && _keyValue is null) KeyText = info.Key;
        Cover = LoadImage(info.Cover);
        OnPropertyChanged(nameof(ArtistOrFileName));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(DurationText));
        OnPropertyChanged(nameof(Duration));
        OnPropertyChanged(nameof(Size));
        OnPropertyChanged(nameof(Modified));
        OnPropertyChanged(nameof(Format));
    }

    public Track ToTrack() => new()
    {
        Path = Path,
        Artist = Artist,
        Title = Title,
        Album = Album,
        Genre = Genre,
        Year = Year,
        Comment = Comment,
        Duration = Duration,
        Bpm = Bpm,
        Key = _keyValue?.ClassicName ?? KeyText,
        Status = Status,
        IsChecked = IsChecked,
        Size = Size,
        Modified = Modified,
        Format = Format
    };

    private static BitmapImage? LoadImage(byte[]? data)
    {
        if (data is null || data.Length == 0) return null;
        try
        {
            using var stream = new MemoryStream(data);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch { return null; }
    }
}
