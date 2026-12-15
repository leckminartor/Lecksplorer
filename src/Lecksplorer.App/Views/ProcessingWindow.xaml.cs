using System.Windows;
using Lecksplorer.Core.Settings;

namespace Lecksplorer.App.Views;

public partial class ProcessingWindow : Window
{
    public ProcessingWindow(AppSettings settings)
    {
        InitializeComponent();
        CalculateBpm = settings.GetBpm;
        CalculateKey = settings.GetKey;
        WriteTags = settings.SaveTags;
        BpmCheck.IsChecked = CalculateBpm;
        KeyCheck.IsChecked = CalculateKey;
        TagsCheck.IsChecked = WriteTags;
        RangeText.Text = $"{settings.MinBpm}–{settings.MaxBpm} BPM";
        ThreadsText.Text = $"{settings.Threads} threads";
    }

    public bool CalculateBpm { get; private set; }
    public bool CalculateKey { get; private set; }
    public bool WriteTags { get; private set; }

    private void Start_Click(object sender, RoutedEventArgs e)
    {
        CalculateBpm = BpmCheck.IsChecked == true;
        CalculateKey = KeyCheck.IsChecked == true;
        WriteTags = TagsCheck.IsChecked == true;
        DialogResult = true;
    }
}
