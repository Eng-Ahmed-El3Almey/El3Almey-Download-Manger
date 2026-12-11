using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace El3Almey.Wpf.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow(UserControl settingsView)
    {
        InitializeComponent();
        SettingsHost.Content = settingsView;
        FlowDirection = Loc.Language == "ar" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        StateChanged += (_, _) => UpdateMaximizeGlyph();
        UpdateMaximizeGlyph();
    }

    void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (e.ClickCount == 2) { ToggleMaximize(); return; }
        try { DragMove(); } catch (InvalidOperationException) { }
    }

    void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void Maximize_Click(object sender, RoutedEventArgs e) => ToggleMaximize();
    void ToggleMaximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void UpdateMaximizeGlyph()
    {
        if (MaximizeGlyph != null) MaximizeGlyph.Text = WindowState == WindowState.Maximized ? "\\uE923" : "\\uE922";
    }
    void Close_Click(object sender, RoutedEventArgs e) => Close();
}