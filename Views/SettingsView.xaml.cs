using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using El3Almey.Services;

namespace El3Almey.Wpf.Views;

public partial class SettingsView : UserControl
{
    readonly string _selectedBackground = "#173B70";

    public SettingsView()
    {
        InitializeComponent();
        FlowDirection = Loc.Language == "ar" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    }

    void SelectPage(string page)
    {
        GeneralPage.Visibility = page == "General" ? Visibility.Visible : Visibility.Collapsed;
        DownloadDefaultsPage.Visibility = page == "DownloadDefaults" ? Visibility.Visible : Visibility.Collapsed;
        PlaylistsPage.Visibility = page == "Playlists" ? Visibility.Visible : Visibility.Collapsed;
        MediaPage.Visibility = page == "Media" ? Visibility.Visible : Visibility.Collapsed;
        NotificationsPage.Visibility = page == "Notifications" ? Visibility.Visible : Visibility.Collapsed;
        TrackingPage.Visibility = page == "Tracking" ? Visibility.Visible : Visibility.Collapsed;
        ApplicationPage.Visibility = page == "Application" ? Visibility.Visible : Visibility.Collapsed;

        foreach (var button in new[] { GeneralButton, DownloadDefaultsButton, PlaylistsButton, MediaButton, NotificationsButton, TrackingButton, ApplicationButton })
            button.Background = Brushes.Transparent;

        var selected = page switch
        {
            "General" => GeneralButton,
            "DownloadDefaults" => DownloadDefaultsButton,
            "Playlists" => PlaylistsButton,
            "Media" => MediaButton,
            "Notifications" => NotificationsButton,
            "Tracking" => TrackingButton,
            _ => ApplicationButton
        };
        selected.Background = (Brush)new BrushConverter().ConvertFromString(_selectedBackground)!;
    }

    void General_Click(object sender, RoutedEventArgs e) => SelectPage("General");
    void DownloadDefaults_Click(object sender, RoutedEventArgs e) => SelectPage("DownloadDefaults");
    void Playlists_Click(object sender, RoutedEventArgs e) => SelectPage("Playlists");
    void Media_Click(object sender, RoutedEventArgs e) => SelectPage("Media");
    void Notifications_Click(object sender, RoutedEventArgs e) => SelectPage("Notifications");
    void Tracking_Click(object sender, RoutedEventArgs e) => SelectPage("Tracking");
    void Application_Click(object sender, RoutedEventArgs e) => SelectPage("Application");
}