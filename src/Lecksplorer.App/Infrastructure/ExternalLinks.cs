using System.Diagnostics;

namespace Lecksplorer.App.Infrastructure;

public static class ExternalLinks
{
    public const string DonateUrl = "https://paypal.me/klausminator";

    public static void OpenDonate()
    {
        try
        {
            Process.Start(new ProcessStartInfo(DonateUrl) { UseShellExecute = true });
        }
        catch
        {
            // No browser available: ignore the click.
        }
    }
}
