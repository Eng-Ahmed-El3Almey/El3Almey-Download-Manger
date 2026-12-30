using System.Windows;
using El3Almey.Services;

namespace El3Almey.Wpf.Views;

public partial class ChannelDownloadDialog : Window
{
    public bool IncludePlaylists => PlaylistsCheckBox.IsChecked == true;
    public bool IncludeShorts => ShortsCheckBox.IsChecked == true;
    public bool IncludeVideos => VideosCheckBox.IsChecked == true;

    public ChannelDownloadDialog(YtDlpService.ChannelMetadata channel)
    {
        InitializeComponent();

        ChannelNameText.Text = channel.Title;
        PlaylistsCountText.Text = $"{channel.Playlists.Count:N0} playlists";
        ShortsCountText.Text = $"{channel.Shorts.Count:N0} shorts";
        VideosCountText.Text = channel.PlaylistScanComplete
            ? $"{channel.Videos.Count:N0} videos"
            : "Unavailable";

        PlaylistsCheckBox.IsEnabled = channel.Playlists.Count > 0;
        ShortsCheckBox.IsEnabled = channel.Shorts.Count > 0;
        VideosCheckBox.IsEnabled = channel.PlaylistScanComplete && channel.Videos.Count > 0;

        PlaylistsCheckBox.IsChecked = PlaylistsCheckBox.IsEnabled;
        ShortsCheckBox.IsChecked = ShortsCheckBox.IsEnabled;
        VideosCheckBox.IsChecked = VideosCheckBox.IsEnabled;

        if (channel.ScanWarnings.Count > 0)
        {
            WarningText.Text = "Some playlists could not be inspected. The standalone Videos option is disabled to prevent downloading videos that may already belong to a playlist.\n"
                + string.Join("\n", channel.ScanWarnings.Take(3));
            WarningText.Visibility = Visibility.Visible;
        }
    }

    private void Start_Click(object sender, RoutedEventArgs e)
    {
        if (!IncludePlaylists && !IncludeShorts && !IncludeVideos)
        {
            MessageBox.Show(this, "Select at least one content type.", "Download Channel",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
