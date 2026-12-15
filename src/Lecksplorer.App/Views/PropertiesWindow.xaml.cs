using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Lecksplorer.App.Infrastructure;
using Lecksplorer.Core.Models;

namespace Lecksplorer.App.Views;

public partial class PropertiesWindow : Window
{
    private readonly Func<int, Task<(TagInfo Info, string Path)>> _loader;
    private readonly int _count;
    private int _index;

    public PropertiesWindow(Func<int, Task<(TagInfo Info, string Path)>> loader, int index, int count)
    {
        InitializeComponent();
        _loader = loader;
        _index = index;
        _count = count;
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var (info, path) = await _loader(_index);
            FileNameText.Text = System.IO.Path.GetFileName(path);
            PathText.Text = path;

            var fileInfo = new FileInfo(path);
            FormatText.Text = $"{info.Codec}\n{FormatSize(fileInfo.Length)} · {fileInfo.LastWriteTime:g}";

            CoverImage.Source = LoadImage(info.Cover);
            FieldsList.ItemsSource = new List<KeyValuePair<string, string>>
            {
                Row(LocalizationManager.T("Artist"), info.Artist),
                Row(LocalizationManager.T("Title"), info.Title),
                Row(LocalizationManager.T("Album"), info.Album),
                Row(LocalizationManager.T("Genre"), info.Genre),
                Row(LocalizationManager.T("Year"), info.Year == 0 ? "" : info.Year.ToString()),
                Row(LocalizationManager.T("Duration"), FormatDuration(info.Duration)),
                Row(LocalizationManager.T("Bpm"), info.Bpm is null ? "" : info.Bpm.Value.ToString("0.#")),
                Row(LocalizationManager.T("Key"), info.Key),
                Row(LocalizationManager.T("Comment"), info.Comment),
                Row(LocalizationManager.T("Bitrate"), info.Bitrate > 0 ? $"{info.Bitrate} kbps" : ""),
                Row(LocalizationManager.T("SampleRate"), info.SampleRate > 0 ? $"{info.SampleRate} Hz" : ""),
                Row(LocalizationManager.T("Channels"), info.Channels > 0 ? info.Channels.ToString() : ""),
                Row(LocalizationManager.T("TagTypes"), info.TagTypes),
                Row(LocalizationManager.T("Size"), FormatSize(fileInfo.Length)),
                Row(LocalizationManager.T("Modified"), fileInfo.LastWriteTime.ToString("G")),
                Row(LocalizationManager.T("FileName"), System.IO.Path.GetFileName(path))
            };
            FieldsScroll.ScrollToTop();

            PrevButton.IsEnabled = _index > 0;
            NextButton.IsEnabled = _index < _count - 1;
            Title = LocalizationManager.T("FileProperties") + " — " + System.IO.Path.GetFileName(path);
        }
        catch (Exception ex)
        {
            FieldsList.ItemsSource = new[] { new KeyValuePair<string, string>("Error", ex.Message) };
        }
    }

    private static KeyValuePair<string, string> Row(string key, string? value) => new(key, value ?? string.Empty);

    private static string FormatDuration(TimeSpan t) => t.TotalHours >= 1
        ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
        : $"{t.Minutes}:{t.Seconds:00}";

    private static string FormatSize(long bytes)
    {
        if (bytes > 1024L * 1024 * 1024) return $"{bytes / 1024.0 / 1024.0 / 1024.0:0.##} GB";
        if (bytes > 1024L * 1024) return $"{bytes / 1024.0 / 1024.0:0.##} MB";
        return $"{bytes / 1024.0:0.#} KB";
    }

    private static BitmapImage? LoadImage(byte[]? data)
    {
        if (data is null || data.Length == 0) return null;
        try
        {
            using var ms = new MemoryStream(data);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = ms;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch { return null; }
    }

    private async void Prev_Click(object sender, RoutedEventArgs e)
    {
        if (_index <= 0) return;
        _index--;
        await LoadAsync();
    }

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_index >= _count - 1) return;
        _index++;
        await LoadAsync();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
