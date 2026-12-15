using System.Windows;
using Lecksplorer.App.Infrastructure;

namespace Lecksplorer.App.Views;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
    }

    private void Donate_Click(object sender, RoutedEventArgs e) => ExternalLinks.OpenDonate();
}
