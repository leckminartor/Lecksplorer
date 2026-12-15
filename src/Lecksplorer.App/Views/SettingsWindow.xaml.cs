using System.Windows;
using System.Windows.Controls;
using Lecksplorer.App.Infrastructure;
using Lecksplorer.App.ViewModels;
using Lecksplorer.Core.Services;
using Lecksplorer.Core.Settings;

namespace Lecksplorer.App.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;
    private readonly StackPanel[] _pages;

    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        _viewModel = new SettingsViewModel(settings);
        DataContext = _viewModel;
        _pages = new[] { PageGeneral, PagePerformance, PageTags, PageColumns, PageLanguage, PageAbout };
    }

    public AppSettings Result => _viewModel.Settings;

    private void NavList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_pages is null) return;
        var index = Math.Clamp(NavList.SelectedIndex, 0, _pages.Length - 1);
        for (var i = 0; i < _pages.Length; i++)
            _pages[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.Apply();
        DialogResult = true;
    }

    private void ResetColumns_Click(object sender, RoutedEventArgs e)
    {
        var widths = _viewModel.Settings.ColumnWidths;
        var defaults = new double[] { 250, 250, 105, 80, 80, 150 };
        for (var i = 0; i < widths.Length && i < defaults.Length; i++) widths[i] = defaults[i];
        // The array itself does not notify, so refresh the binding source.
        _viewModel.Settings.ColumnWidths = (double[])widths.Clone();
        DataContext = null;
        DataContext = _viewModel;
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        var result = await UpdateChecker.CheckAsync(_viewModel.Settings.UpdateUrl, UpdateChecker.CurrentVersion);
        MessageBox.Show(result.Message, LocalizationManager.T("CheckUpdates"), MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Donate_Click(object sender, RoutedEventArgs e) => ExternalLinks.OpenDonate();
}
