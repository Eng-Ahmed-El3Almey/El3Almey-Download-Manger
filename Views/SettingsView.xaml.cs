using System.Windows.Controls;
using System.Windows;
namespace El3Almey.Wpf.Views;
public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    private async void FactoryReset_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow main)
            await main.FactoryResetAsync();
    }
}
