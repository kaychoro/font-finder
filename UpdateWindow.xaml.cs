using System.Windows;
namespace font_displayer;
public partial class UpdateWindow : Window
{
    public bool SkipRelease { get; private set; }
    public bool OpenDownload { get; private set; }
    public UpdateWindow(string version) { InitializeComponent(); ReleaseText.Text = $"Font Finder {version} is ready."; }
    private void Later(object sender, RoutedEventArgs e) => Close();
    private void Skip(object sender, RoutedEventArgs e) { SkipRelease = true; Close(); }
    private void Download(object sender, RoutedEventArgs e) { OpenDownload = true; Close(); }
}
