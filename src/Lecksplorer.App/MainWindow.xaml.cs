using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Lecksplorer.App.ViewModels;
using Lecksplorer.Core.Settings;

namespace Lecksplorer.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly AppSettings _settings;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _settings = viewModel.Settings;
        DataContext = viewModel;

        Width = _settings.WindowWidth;
        Height = _settings.WindowHeight;
        if (!double.IsNaN(_settings.WindowLeft) && !double.IsNaN(_settings.WindowTop))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = _settings.WindowLeft;
            Top = _settings.WindowTop;
        }
        if (_settings.WindowMaximized) WindowState = WindowState.Maximized;

        RestoreColumnWidths();
        Loaded += (_, _) => TrackGrid.Focus();
        Closing += OnClosing;
        viewModel.TrackQueued += item =>
        {
            if (_viewModel.Settings.AutoScroll)
                TrackGrid.ScrollIntoView(item);
        };
    }

    private void RestoreColumnWidths()
    {
        var widths = _settings.ColumnWidths;
        for (var i = 0; i < TrackGrid.Columns.Count && i < widths.Length; i++)
            TrackGrid.Columns[i].Width = new DataGridLength(Math.Max(50, widths[i]));
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        try
        {
            var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            _settings.WindowWidth = bounds.Width;
            _settings.WindowHeight = bounds.Height;
            _settings.WindowLeft = bounds.Left;
            _settings.WindowTop = bounds.Top;
            _settings.WindowMaximized = WindowState == WindowState.Maximized;
            for (var i = 0; i < TrackGrid.Columns.Count && i < _settings.ColumnWidths.Length; i++)
                _settings.ColumnWidths[i] = TrackGrid.Columns[i].ActualWidth;
            SettingsStore.Save(_settings);
        }
        catch { }
        _viewModel.Dispose();
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            await _viewModel.AddPathsAsync(paths);
    }

    private async void TrackGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit) return;
        if (e.Row.Item is not TrackItem item) return;
        await Dispatcher.BeginInvoke(async () => await _viewModel.CommitEditsAsync(item));
    }

    private void TrackGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (TrackGrid.SelectedItem is TrackItem && _viewModel.PlayPauseCommand.CanExecute(null))
            _viewModel.PlayPauseCommand.Execute(null);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && Keyboard.FocusedElement is not TextBox &&
            _viewModel.RemoveSelectedCommand.CanExecute(null))
        {
            _viewModel.RemoveSelectedCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
}
