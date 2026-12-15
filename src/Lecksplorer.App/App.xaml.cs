using System.IO;
using System.Windows;
using Lecksplorer.App.Infrastructure;
using Lecksplorer.App.ViewModels;
using Lecksplorer.Core.Services;
using Lecksplorer.Core.Settings;

namespace Lecksplorer.App;

public partial class App : Application
{
    private SingleInstance? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) => LogCrash(args.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, args) => LogCrash(args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => LogCrash(args.Exception);

        if (e.Args.Contains("--selftest"))
        {
            var code = SelfTest.Run();
            Shutdown(code);
            return;
        }

        if (e.Args.Length >= 2 && e.Args[0] == "--analyze")
        {
            var code = SelfTest.AnalyzeFile(e.Args[1]).GetAwaiter().GetResult();
            Shutdown(code);
            return;
        }

        var settings = SettingsStore.Load();
        LocalizationManager.Instance.SetLanguage(settings.Language);

        _singleInstance = new SingleInstance();
        if (!_singleInstance.IsFirst)
        {
            var args = e.Args.Where(a => !a.StartsWith("--", StringComparison.Ordinal)).ToArray();
            _singleInstance.Send(args);
            Shutdown(0);
            return;
        }

        var viewModel = new MainViewModel(settings);
        var window = new MainWindow(viewModel);
        MainWindow = window;

        _singleInstance.ArgumentsReceived += args => Dispatcher.BeginInvoke(async () =>
        {
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
            await viewModel.AddPathsAsync(args);
        });
        _singleInstance.StartListening();

        window.Show();

        try
        {
            if (settings.ShellIntegration)
                ShellIntegration.Register(Environment.ProcessPath ?? string.Empty);
        }
        catch { }

        var startupPaths = e.Args.Where(a => !a.StartsWith("--", StringComparison.Ordinal)).ToArray();
        if (startupPaths.Length > 0)
            Dispatcher.BeginInvoke(async () => await viewModel.AddPathsAsync(startupPaths));

        if (settings.CheckUpdatesAtStartup && !string.IsNullOrWhiteSpace(settings.UpdateUrl))
            _ = UpdateChecker.CheckAsync(settings.UpdateUrl, UpdateChecker.CurrentVersion);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private static void LogCrash(Exception? exception)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Lecksplorer");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "crash.log"),
                $"[{DateTime.Now:O}]\n{exception}\n\n");
        }
        catch { }
    }
}
