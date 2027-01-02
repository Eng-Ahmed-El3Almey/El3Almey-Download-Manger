using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using El3Almey.Services;

namespace El3Almey.Wpf.Views;

public partial class AddVideoView : UserControl
{
    public AddVideoView() => InitializeComponent();


    private void PlaylistEntries_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not ListBox list) return;

        var innerScrollViewer = FindVisualChild<ScrollViewer>(list);
        if (innerScrollViewer is null)
        {
            MainContentScrollViewer.ScrollToVerticalOffset(
                MainContentScrollViewer.VerticalOffset - e.Delta);
            e.Handled = true;
            return;
        }

        const double epsilon = 0.5;
        var atTop = innerScrollViewer.VerticalOffset <= epsilon;
        var atBottom = innerScrollViewer.VerticalOffset >= innerScrollViewer.ScrollableHeight - epsilon;
        var canScrollInside = e.Delta < 0
            ? !atBottom && innerScrollViewer.ScrollableHeight > epsilon
            : !atTop && innerScrollViewer.ScrollableHeight > epsilon;

        if (canScrollInside)
            innerScrollViewer.ScrollToVerticalOffset(innerScrollViewer.VerticalOffset - e.Delta);
        else
            MainContentScrollViewer.ScrollToVerticalOffset(
                MainContentScrollViewer.VerticalOffset - e.Delta);

        // Handle the wheel here so the ListBox cannot swallow it at its boundary.
        e.Handled = true;
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is T match) return match;
            var nested = FindVisualChild<T>(child);
            if (nested is not null) return nested;
        }

        return null;
    }

    private void OriginalSubtitleCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not ComboBox combo || combo.SelectedItem is not MediaTrackOption track) return;
        if (!track.Id.Equals("none", StringComparison.OrdinalIgnoreCase))
            track.IsSelected = true;
        combo.SelectedIndex = -1;
    }

    private void GeneratedSubtitleCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not ComboBox combo || combo.SelectedItem is not MediaTrackOption track) return;
        if (!track.Id.Equals("none", StringComparison.OrdinalIgnoreCase))
            track.IsSelected = true;
        combo.SelectedIndex = -1;
    }

    private void UrlBox_PreviewMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBox box) return;
        try
        {
            var text = Clipboard.GetText();
            if (!string.IsNullOrWhiteSpace(text))
            {
                box.Text = text.Trim();
                box.CaretIndex = box.Text.Length;
                box.SelectAll();
                e.Handled = true;
            }
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            // Clipboard may be temporarily unavailable when another application owns it.
        }
    }
}
