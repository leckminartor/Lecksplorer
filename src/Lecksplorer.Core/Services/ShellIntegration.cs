using Microsoft.Win32;

namespace Lecksplorer.Core.Services;

/// <summary>Per-user Explorer context menu entries. No COM DLL is needed.</summary>
public static class ShellIntegration
{
    private const string FileMenu = @"Software\Classes\*\shell\Lecksplorer";
    private const string FolderMenu = @"Software\Classes\Directory\shell\Lecksplorer";
    public const string FileMenuText = "Add audio file to Lecksplorer...";
    public const string FolderMenuText = "Add folder to Lecksplorer...";

    public static void Register(string exePath)
    {
        var quoted = "\"" + exePath + "\"";
        Write(FileMenu, "Add audio file to Lecksplorer...", quoted + " \"%1\"");
        Write(FolderMenu, "Add folder to Lecksplorer...", quoted + " \"%1\"");
    }

    public static void Unregister()
    {
        try { Registry.CurrentUser.DeleteSubKeyTree(FileMenu, throwOnMissingSubKey: false); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(FolderMenu, throwOnMissingSubKey: false); } catch { }
    }

    public static bool IsRegistered()
    {
        using var key = Registry.CurrentUser.OpenSubKey(FileMenu + @"\command");
        return key?.GetValue(null) is string;
    }

    private static void Write(string path, string text, string command)
    {
        using var key = Registry.CurrentUser.CreateSubKey(path);
        key.SetValue(null, text);
        key.SetValue("MUIVerb", text);
        using var cmd = key.CreateSubKey("command");
        cmd.SetValue(null, command);
    }
}
