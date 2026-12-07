using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using LibVLCSharp.Shared;

namespace El3Almey.Wpf.Views;

public sealed class MediaQueueItem
{
    public required string Path { get; init; }
    public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);
    public string Kind => IsAudio ? "AUDIO" : "VIDEO";
    public string Icon => IsAudio ? "♫" : "▶";
    public bool IsAudio => MediaPlayerView.AudioExtensions.Contains(System.IO.Path.GetExtension(Path));
    public string DurationText { get; set; } = "";
}

public partial class MediaPlayerView : UserControl
{
    internal static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".m4a", ".aac", ".wav", ".wma", ".flac", ".ogg", ".opus" };
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".m4v", ".webm", ".mpeg", ".mpg", ".ts" };

    private readonly ObservableCollection<MediaQueueItem> _queue = new();
    private readonly ICollectionView _filtered;
    private readonly LibVLC _libVlc;
    private readonly MediaPlayer _mediaPlayer;
    private Media? _currentMedia;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly DispatcherTimer _sleepTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private DateTime _sleepDeadline;
    private bool _isMuted;
    private bool _isFullScreen;
    private WindowState _previousWindowState;
    private WindowStyle _previousWindowStyle;
    private ResizeMode _previousResizeMode;
    private bool _isSeeking;
    private bool _repeat;
    private bool _shuffle;
    private bool _changingSelection;
    private int _currentIndex = -1;
    private TimeSpan _duration;

    public MediaPlayerView()
    {
        InitializeComponent();
        Core.Initialize();
        _libVlc = new LibVLC("--no-video-title-show");
        _mediaPlayer = new MediaPlayer(_libVlc);
        VideoSurface.MediaPlayer = _mediaPlayer;
        _mediaPlayer.Playing += (_, _) => Dispatcher.BeginInvoke(new Action(OnMediaOpened));
        _mediaPlayer.EndReached += (_, _) => Dispatcher.BeginInvoke(new Action(OnMediaEnded));
        _mediaPlayer.EncounteredError += (_, _) => Dispatcher.BeginInvoke(new Action(() => OnPlaybackError("The media engine could not decode this file. Try another file or check that it is not damaged.")));
        _filtered = System.Windows.Data.CollectionViewSource.GetDefaultView(_queue);
        QueueList.ItemsSource = _filtered;
        _timer.Tick += (_, _) => UpdatePosition();
        _sleepTimer.Tick += (_, _) => UpdateSleepTimer();
        VolumeSlider.Value = 70;
        UpdateQueueState();
    }

    private void AddFiles_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Add media files",
            Multiselect = true,
            Filter = "Media files|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.m4v;*.webm;*.mpeg;*.mpg;*.ts;*.mp3;*.m4a;*.aac;*.wav;*.wma;*.flac;*.ogg;*.opus|All files|*.*"
        };
        if (dialog.ShowDialog() == true) AddPaths(dialog.FileNames);
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Add a media folder" };
        if (dialog.ShowDialog() == true)
        {
            try
            {
                var files = Directory.EnumerateFiles(dialog.FolderName, "*", SearchOption.TopDirectoryOnly)
                    .Where(IsSupported).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToArray();
                AddPaths(files);
            }
            catch (Exception ex) { MessageBox.Show(Window.GetWindow(this), ex.Message, "Media Player", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }
    }

    private void AddPaths(IEnumerable<string> paths)
    {
        int added = 0;
        foreach (var path in paths.Where(File.Exists).Where(IsSupported))
        {
            if (_queue.Any(x => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase))) continue;
            _queue.Add(new MediaQueueItem { Path = path });
            added++;
        }
        UpdateQueueState();
        if (_currentIndex < 0 && _queue.Count > 0)
        {
            QueueList.SelectedIndex = 0;
            if (added > 0) PlayIndex(0);
        }
    }

    private static bool IsSupported(string path)
    {
        var ext = System.IO.Path.GetExtension(path);
        return AudioExtensions.Contains(ext) || VideoExtensions.Contains(ext);
    }

    private void Root_DragOver(object sender, DragEventArgs e) =>
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;

    private void Root_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) AddPaths(paths);
    }

    private void QueueList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_changingSelection || QueueList.SelectedItem is not MediaQueueItem item) return;
        int index = _queue.IndexOf(item);
        if (index >= 0 && index != _currentIndex) PlayIndex(index);
    }

    private void PlaySelected_Click(object sender, RoutedEventArgs e)
    {
        if (QueueList.SelectedItem is MediaQueueItem item) PlayIndex(_queue.IndexOf(item));
    }

    private void PlayIndex(int index)
    {
        if (index < 0 || index >= _queue.Count) return;
        _currentIndex = index;
        var item = _queue[index];
        try
        {
            _timer.Stop();
            _mediaPlayer.Stop();
            _currentMedia?.Dispose();
            _currentMedia = new Media(_libVlc, new Uri(item.Path));
            _duration = TimeSpan.Zero;
            PositionSlider.Value = 0;
            ElapsedText.Text = "00:00";
            DurationText.Text = "00:00";
            _mediaPlayer.Volume = (int)VolumeSlider.Value;
            _mediaPlayer.Mute = _isMuted;
            _mediaPlayer.Play(_currentMedia);
            EmptyState.Visibility = Visibility.Collapsed;
            AudioArtwork.Visibility = item.IsAudio ? Visibility.Visible : Visibility.Collapsed;
            AudioTitle.Text = item.Name;
            MediaTypeLabel.Text = item.Kind;
            PlayPauseGlyph.Data = (Geometry)FindResource("PauseIcon");
            _changingSelection = true;
            QueueList.SelectedItem = item;
            QueueList.ScrollIntoView(item);
            _changingSelection = false;
        }
        catch (Exception ex)
        {
            _changingSelection = false;
            MessageBox.Show(Window.GetWindow(this), ex.Message, "Unable to play media", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnMediaOpened()
    {
        _duration = TimeSpan.FromMilliseconds(Math.Max(0, _mediaPlayer.Length));
        PositionSlider.Maximum = Math.Max(1, _duration.TotalSeconds);
        DurationText.Text = FormatTime(_duration);
        _timer.Start();
    }

    private void OnMediaEnded()
    {
        if (_repeat && _currentIndex >= 0)
        {
            PlayIndex(_currentIndex);
            return;
        }
        PlayNext();
    }

    private void OnPlaybackError(string message)
    {
        _timer.Stop();
        PlayPauseGlyph.Data = (Geometry)FindResource("PlayIcon");
        MessageBox.Show(Window.GetWindow(this), message, "Media playback error", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void UpdatePosition()
    {
        if (_currentMedia is null || _duration <= TimeSpan.Zero) return;
        var position = TimeSpan.FromMilliseconds(Math.Max(0, _mediaPlayer.Time));
        if (!_isSeeking) PositionSlider.Value = Math.Clamp(position.TotalSeconds, 0, Math.Max(1, PositionSlider.Maximum));
        ElapsedText.Text = FormatTime(position);
    }

    private static string FormatTime(TimeSpan value) =>
        value.TotalHours >= 1 ? value.ToString(@"h\:mm\:ss") : value.ToString(@"mm\:ss");

    private void PositionSlider_MouseDown(object sender, MouseButtonEventArgs e) => _isSeeking = true;

    private void PositionSlider_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_currentMedia is not null) _mediaPlayer.Time = (long)(PositionSlider.Value * 1000);
        _isSeeking = false;
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMedia is null)
        {
            if (_queue.Count > 0) PlayIndex(Math.Max(0, _currentIndex));
            else AddFiles_Click(sender, e);
            return;
        }
        if (_mediaPlayer.IsPlaying)
        {
            _mediaPlayer.Pause();
            PlayPauseGlyph.Data = (Geometry)FindResource("PlayIcon");
        }
        else
        {
            _mediaPlayer.Play();
            PlayPauseGlyph.Data = (Geometry)FindResource("PauseIcon");
        }
    }

    private void Previous_Click(object sender, RoutedEventArgs e)
    {
        if (_queue.Count == 0) return;
        if (_mediaPlayer.Time > 3000) { _mediaPlayer.Time = 0; return; }
        PlayIndex(_currentIndex <= 0 ? _queue.Count - 1 : _currentIndex - 1);
    }

    private void Next_Click(object sender, RoutedEventArgs e) => PlayNext();

    private void PlayNext()
    {
        if (_queue.Count == 0) return;
        int next = _shuffle && _queue.Count > 1
            ? Random.Shared.Next(_queue.Count)
            : (_currentIndex + 1) % _queue.Count;
        if (!_repeat && !_shuffle && _currentIndex == _queue.Count - 1)
        {
            _timer.Stop();
            PlayPauseGlyph.Data = (Geometry)FindResource("PlayIcon");
            return;
        }
        PlayIndex(next);
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        _mediaPlayer.Stop();
        _timer.Stop();
        PlayPauseGlyph.Data = (Geometry)FindResource("PlayIcon");
        PositionSlider.Value = 0;
        ElapsedText.Text = "00:00";
    }

    private void Mute_Click(object sender, RoutedEventArgs e)
    {
        _isMuted = !_isMuted;
        _mediaPlayer.Mute = _isMuted;
        MuteGlyph.Data = (Geometry)FindResource(_isMuted ? "MutedIcon" : "VolumeIcon");
        MuteButton.ToolTip = _isMuted ? "Unmute" : "Mute";
    }

    private void FullScreen_Click(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (window is null) return;
        if (!_isFullScreen)
        {
            _previousWindowState = window.WindowState;
            _previousWindowStyle = window.WindowStyle;
            _previousResizeMode = window.ResizeMode;
            window.WindowStyle = WindowStyle.None;
            window.ResizeMode = ResizeMode.NoResize;
            window.WindowState = WindowState.Maximized;
            _isFullScreen = true;
            FullScreenButton.Content = "\uE73F";
            FullScreenButton.ToolTip = "Exit full screen (Esc)";
        }
        else
        {
            window.WindowState = _previousWindowState;
            window.WindowStyle = _previousWindowStyle;
            window.ResizeMode = _previousResizeMode;
            _isFullScreen = false;
            FullScreenButton.Content = "\uE740";
            FullScreenButton.ToolTip = "Full screen";
        }
    }

    private void Root_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _isFullScreen)
        {
            FullScreen_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
    }

    private void SleepTimer_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        foreach (var minutes in new[] { 15, 30, 45, 60, 120 })
        {
            var label = minutes < 60 ? $"{minutes} minutes" : $"{minutes / 60} hour{(minutes == 60 ? "" : "s")}";
            var item = new MenuItem { Header = label };
            item.Click += (_, _) => StartSleepTimer(TimeSpan.FromMinutes(minutes));
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var cancel = new MenuItem { Header = "Cancel sleep timer" };
        cancel.Click += (_, _) => CancelSleepTimer();
        menu.Items.Add(cancel);
        SleepTimerButton.ContextMenu = menu;
        menu.PlacementTarget = SleepTimerButton;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
        menu.IsOpen = true;
    }

    private void StartSleepTimer(TimeSpan duration)
    {
        _sleepDeadline = DateTime.Now.Add(duration);
        _sleepTimer.Start();
        UpdateSleepTimer();
    }

    private void CancelSleepTimer()
    {
        _sleepTimer.Stop();
        SleepTimerButton.ToolTip = "Sleep timer";
        SleepTimerButton.Opacity = 0.62;
    }

    private void UpdateSleepTimer()
    {
        var remaining = _sleepDeadline - DateTime.Now;
        if (remaining <= TimeSpan.Zero)
        {
            _sleepTimer.Stop();
            _mediaPlayer.Pause();
            PlayPauseGlyph.Data = (Geometry)FindResource("PlayIcon");
            SleepTimerButton.ToolTip = "Sleep timer finished";
            SleepTimerButton.Opacity = 0.62;
            return;
        }
        SleepTimerButton.ToolTip = $"Sleep timer: {(int)remaining.TotalMinutes:00}:{remaining.Seconds:00} remaining";
        SleepTimerButton.Opacity = 1;
    }

    private void Shuffle_Click(object sender, RoutedEventArgs e)
    {
        _shuffle = !_shuffle;
        ShuffleButtonState((Button)sender, _shuffle);
    }

    private static void ShuffleButtonState(Button button, bool active) =>
        button.Opacity = active ? 1 : 0.62;

    private void Repeat_Click(object sender, RoutedEventArgs e)
    {
        _repeat = !_repeat;
        RepeatButton.Opacity = _repeat ? 1 : 0.62;
    }

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_mediaPlayer is not null)
        {
            _mediaPlayer.Volume = (int)e.NewValue;
            if (e.NewValue > 0 && _isMuted)
            {
                _isMuted = false;
                _mediaPlayer.Mute = false;
                if (MuteButton is not null) MuteGlyph.Data = (Geometry)FindResource("VolumeIcon");
            }
        }
    }

    private void FilterBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_filtered is null) return;
        _filtered.Filter = value => value is MediaQueueItem item
            && (string.IsNullOrWhiteSpace(FilterBox.Text)
                || item.Name.Contains(FilterBox.Text, StringComparison.CurrentCultureIgnoreCase));
        _filtered.Refresh();
        UpdateQueueState();
    }

    private void RemoveSelected_Click(object sender, RoutedEventArgs e)
    {
        if (QueueList.SelectedItem is not MediaQueueItem item) return;
        int index = _queue.IndexOf(item);
        bool wasCurrent = index == _currentIndex;
        _queue.Remove(item);
        if (wasCurrent)
        {
            _mediaPlayer.Stop();
            _currentMedia?.Dispose();
            _currentMedia = null;
            _currentIndex = -1;
            EmptyState.Visibility = Visibility.Visible;
            AudioArtwork.Visibility = Visibility.Collapsed;
            PlayPauseGlyph.Data = (Geometry)FindResource("PlayIcon");
            if (_queue.Count > 0) PlayIndex(Math.Min(index, _queue.Count - 1));
        }
        else if (index < _currentIndex) _currentIndex--;
        UpdateQueueState();
    }

    private void ClearQueue_Click(object sender, RoutedEventArgs e)
    {
        _mediaPlayer.Stop();
        _currentMedia?.Dispose();
            _currentMedia = null;
        _timer.Stop();
        CancelSleepTimer();
        _queue.Clear();
        _currentIndex = -1;
        EmptyState.Visibility = Visibility.Visible;
        AudioArtwork.Visibility = Visibility.Collapsed;
        PlayPauseGlyph.Data = (Geometry)FindResource("PlayIcon");
        PositionSlider.Value = 0;
        ElapsedText.Text = DurationText.Text = "00:00";
        UpdateQueueState();
    }

    private void UpdateQueueState()
    {
        if (QueueCount is null) return;
        QueueCount.Text = $"{_queue.Count} item{(_queue.Count == 1 ? "" : "s")}";
        QueueEmpty.Visibility = _filtered?.IsEmpty == true ? Visibility.Visible : Visibility.Collapsed;
    }
}