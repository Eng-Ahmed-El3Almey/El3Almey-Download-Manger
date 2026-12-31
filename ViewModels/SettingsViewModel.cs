using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using El3Almey.Services;
using System.Windows.Threading;

namespace El3Almey.ViewModels;

public class LanguageOption
{
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public override string ToString() => Name;
}

public class IntervalChoice
{
    public int Minutes { get; init; }
    public string Label { get; init; } = "";
    public override string ToString() => Label;
}

public class QualityChoice
{
    public int Value { get; init; }
    public string Label { get; init; } = "";
    public override string ToString() => Label;
}

public class AccentColorOption
{
    public string Name { get; init; } = "";
    public string Hex { get; init; } = "#0070C0";
    public override string ToString() => Name;
}

public partial class SettingsViewModel : ObservableObject
{
    readonly bool _loading;
    private readonly DispatcherTimer _browserStatusTimer;
    static AppSettings S => SettingsStore.Current;

    public LanguageOption[] Languages { get; } =
    {
        new() { Code = "en", Name = "English" },
        new() { Code = "ar", Name = "العربية" }
    };
    public QualityChoice[] VideoChoices { get; } =
    {
        new() { Value = 4320, Label = "4320p (8K)" }, new() { Value = 2160, Label = "2160p (4K)" },
        new() { Value = 1440, Label = "1440p (2K)" }, new() { Value = 1080, Label = "1080p (Full HD)" },
        new() { Value = 720, Label = "720p (HD)" }, new() { Value = 480, Label = "480p" },
        new() { Value = 360, Label = "360p" }
    };
    public QualityChoice[] AudioChoices { get; } =
    {
        new() { Value = 320, Label = "320 kbps" }, new() { Value = 256, Label = "256 kbps" },
        new() { Value = 192, Label = "192 kbps" }, new() { Value = 128, Label = "128 kbps" }
    };
    public int[] ConcurrentChoices { get; } = { 1, 2, 3, 4, 5, 6 };
    public string[] AppearanceModes { get; } = { "Dark", "Light" };
    public AccentColorOption[] AccentColors { get; } =
    {
        new() { Name = "Dark Red", Hex = "#C00000" },
        new() { Name = "Red", Hex = "#FF0000" },
        new() { Name = "Orange", Hex = "#FFC000" },
        new() { Name = "Yellow", Hex = "#FFFF00" },
        new() { Name = "Light Green", Hex = "#92D050" },
        new() { Name = "Green", Hex = "#00B050" },
        new() { Name = "Light Blue", Hex = "#00B0F0" },
        new() { Name = "Blue", Hex = "#0070C0" },
        new() { Name = "Dark Blue", Hex = "#002060" },
        new() { Name = "Purple", Hex = "#7030A0" }
    };
    public IntervalChoice[] TrackingIntervals { get; } =
    {
        new() { Minutes = 5, Label = "Every 5 minutes" },
        new() { Minutes = 10, Label = "Every 10 minutes" },
        new() { Minutes = 15, Label = "Every 15 minutes" },
        new() { Minutes = 30, Label = "Every 30 minutes" },
        new() { Minutes = 60, Label = "Every hour" },
        new() { Minutes = 180, Label = "Every 3 hours" },
        new() { Minutes = 360, Label = "Every 6 hours" },
        new() { Minutes = 720, Label = "Every 12 hours" },
        new() { Minutes = 1440, Label = "Every 24 hours" }
    };

    [ObservableProperty] private LanguageOption _selectedLanguage;
    [ObservableProperty] private string _selectedAppearanceMode;
    [ObservableProperty] private AccentColorOption _selectedAccentColor;
    [ObservableProperty] private string _downloadFolder;
    [ObservableProperty] private string _audioDownloadFolder;
    [ObservableProperty] private bool _defaultIsAudio;
    [ObservableProperty] private QualityChoice _defaultVideo;
    [ObservableProperty] private QualityChoice _defaultAudio;
    [ObservableProperty] private bool _createSubfolder;
    [ObservableProperty] private bool _numberItems;
    [ObservableProperty] private bool _enableCustomNaming;
    [ObservableProperty] private bool _includeChaptersByDefault;
    [ObservableProperty] private bool _addThumbnailToVideo;
    [ObservableProperty] private int _maxConcurrent;
    [ObservableProperty] private bool _autoStart;
    [ObservableProperty] private bool _autoCheckTrackedPlaylists;
    [ObservableProperty] private IntervalChoice _trackingCheckInterval;
    [ObservableProperty] private bool _sleepWhenDownloadsFinish;
    [ObservableProperty] private bool _showDownloadCompletedNotification;
    [ObservableProperty] private bool _playSoundNotification;
    [ObservableProperty] private string _ffmpegPath;
    [ObservableProperty] private string _chromeExtensionId;
    [ObservableProperty] private string _edgeExtensionId;
    [ObservableProperty] private string _chromeIntegrationStatus;
    [ObservableProperty] private string _edgeIntegrationStatus;

    public Func<string?>? PickFolder { get; set; }
    public Func<string?>? PickFile { get; set; }

    public bool IsLightMode => SelectedAppearanceMode == "Light";

    public bool DefaultIsVideo
    {
        get => !DefaultIsAudio;
        set => DefaultIsAudio = !value;
    }

    public string FfmpegStatus =>
        DownloadEngine.FindFfmpeg(FfmpegPath) is { } p ? $"{Loc.T("S.FfmpegFound")}: {p}" : Loc.T("S.FfmpegMissing");
    public bool FfmpegOk => DownloadEngine.FindFfmpeg(FfmpegPath) != null;

    public SettingsViewModel()
    {
        _loading = true;
        _selectedLanguage = Languages.First(l => l.Code == S.Language);
        _selectedAppearanceMode = AppearanceModes.Contains(S.AppearanceMode) ? S.AppearanceMode : "Dark";
        _selectedAccentColor = AccentColors.FirstOrDefault(c => c.Name == S.AccentColorName) ?? AccentColors.First(c => c.Name == "Blue");
        _downloadFolder = S.DownloadFolder;
        _audioDownloadFolder = S.AudioDownloadFolder;
        _defaultIsAudio = S.DefaultIsAudio;
        _defaultVideo = VideoChoices.FirstOrDefault(c => c.Value == S.DefaultVideoHeight) ?? VideoChoices[3];
        _defaultAudio = AudioChoices.FirstOrDefault(c => c.Value == S.DefaultAudioKbps) ?? AudioChoices[2];
        _createSubfolder = S.CreatePlaylistSubfolder;
        _numberItems = S.NumberPlaylistItems;
        _enableCustomNaming = S.EnableCustomNaming;
        _includeChaptersByDefault = S.IncludeChaptersByDefault;
        _addThumbnailToVideo = S.AddThumbnailToVideo;
        _maxConcurrent = S.MaxConcurrent;
        _autoStart = S.AutoStartQueue;
        _autoCheckTrackedPlaylists = S.AutoCheckTrackedPlaylists;
        _trackingCheckInterval = TrackingIntervals.FirstOrDefault(x => x.Minutes == S.TrackingPlaylistCheckIntervalMinutes) ?? TrackingIntervals[4];
        _sleepWhenDownloadsFinish = S.SleepWhenDownloadsFinish;
        _showDownloadCompletedNotification = S.ShowDownloadCompletedNotification;
        _playSoundNotification = S.PlaySoundNotification;
        _ffmpegPath = S.FfmpegPath;
        _chromeExtensionId = S.ChromeExtensionId;
        _edgeExtensionId = S.EdgeExtensionId;
        _chromeIntegrationStatus = BrowserIntegrationService.GetLiveStatus("chrome");
        _edgeIntegrationStatus = BrowserIntegrationService.GetLiveStatus("edge");
        _loading = false;

        _browserStatusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _browserStatusTimer.Tick += (_, _) => RefreshBrowserStatuses();
        _browserStatusTimer.Start();
        Loc.Changed += () => { OnPropertyChanged(nameof(FfmpegStatus)); };
    }

    private void RefreshBrowserStatuses()
    {
        ChromeIntegrationStatus = BrowserIntegrationService.GetLiveStatus("chrome");
        EdgeIntegrationStatus = BrowserIntegrationService.GetLiveStatus("edge");
    }

    void Commit(Action set) { if (_loading) return; set(); SettingsStore.Save(); }

    partial void OnSelectedLanguageChanged(LanguageOption value) => Commit(() => { S.Language = value.Code; Loc.Apply(value.Code); });
    partial void OnSelectedAppearanceModeChanged(string value)
    {
        OnPropertyChanged(nameof(IsLightMode));
        Commit(() => S.AppearanceMode = value);
        El3Almey.Wpf.App.ApplyTheme(S.AppearanceMode, S.AccentColorName);
    }
    partial void OnSelectedAccentColorChanged(AccentColorOption value)
    {
        if (value == null) return;
        Commit(() => S.AccentColorName = value.Name);
        El3Almey.Wpf.App.ApplyTheme(S.AppearanceMode, S.AccentColorName);
    }
    partial void OnDownloadFolderChanged(string value) => Commit(() => S.DownloadFolder = value);
    partial void OnAudioDownloadFolderChanged(string value) => Commit(() => S.AudioDownloadFolder = value);
    partial void OnDefaultIsAudioChanged(bool value) { OnPropertyChanged(nameof(DefaultIsVideo)); Commit(() => S.DefaultIsAudio = value); }
    partial void OnDefaultVideoChanged(QualityChoice value) => Commit(() => S.DefaultVideoHeight = value.Value);
    partial void OnDefaultAudioChanged(QualityChoice value) => Commit(() => S.DefaultAudioKbps = value.Value);
    partial void OnCreateSubfolderChanged(bool value) => Commit(() => S.CreatePlaylistSubfolder = value);
    partial void OnNumberItemsChanged(bool value) => Commit(() => S.NumberPlaylistItems = value);
    partial void OnEnableCustomNamingChanged(bool value) => Commit(() => S.EnableCustomNaming = value);
    partial void OnIncludeChaptersByDefaultChanged(bool value) => Commit(() => S.IncludeChaptersByDefault = value);
    partial void OnAddThumbnailToVideoChanged(bool value) => Commit(() => S.AddThumbnailToVideo = value);
    partial void OnMaxConcurrentChanged(int value) => Commit(() => S.MaxConcurrent = value);
    partial void OnAutoStartChanged(bool value) => Commit(() => S.AutoStartQueue = value);
    partial void OnAutoCheckTrackedPlaylistsChanged(bool value) => Commit(() => S.AutoCheckTrackedPlaylists = value);
    partial void OnTrackingCheckIntervalChanged(IntervalChoice value) => Commit(() => S.TrackingPlaylistCheckIntervalMinutes = value.Minutes);
    partial void OnSleepWhenDownloadsFinishChanged(bool value) => Commit(() => S.SleepWhenDownloadsFinish = value);
    partial void OnShowDownloadCompletedNotificationChanged(bool value) => Commit(() => S.ShowDownloadCompletedNotification = value);
    partial void OnPlaySoundNotificationChanged(bool value) => Commit(() => S.PlaySoundNotification = value);
    partial void OnFfmpegPathChanged(string value)
    {
        Commit(() => S.FfmpegPath = value);
        OnPropertyChanged(nameof(FfmpegStatus)); OnPropertyChanged(nameof(FfmpegOk));
    }

    [RelayCommand]
    void ConnectChrome() => ConnectBrowser("chrome", ChromeExtensionId);

    [RelayCommand]
    void ConnectEdge() => ConnectBrowser("edge", EdgeExtensionId);

    [RelayCommand]
    void DisconnectChrome()
    {
        try
        {
            BrowserIntegrationService.Disconnect("chrome");
            S.ChromeExtensionId = "";
            SettingsStore.Save();
            ChromeExtensionId = "";
            ChromeIntegrationStatus = "Not registered";
        }
        catch (Exception ex)
        {
            ChromeIntegrationStatus = ex.Message;
        }
    }

    [RelayCommand]
    void DisconnectEdge()
    {
        try
        {
            BrowserIntegrationService.Disconnect("edge");
            S.EdgeExtensionId = "";
            SettingsStore.Save();
            EdgeExtensionId = "";
            EdgeIntegrationStatus = "Not registered";
        }
        catch (Exception ex)
        {
            EdgeIntegrationStatus = ex.Message;
        }
    }

    void ConnectBrowser(string browser, string extensionId)
    {
        try
        {
            BrowserIntegrationService.Connect(browser, extensionId);
            if (browser == "chrome")
            {
                S.ChromeExtensionId = extensionId.Trim();
                ChromeIntegrationStatus = "Extension not connected";
            }
            else
            {
                S.EdgeExtensionId = extensionId.Trim();
                EdgeIntegrationStatus = "Extension not connected";
            }
            SettingsStore.Save();
        }
        catch (Exception ex)
        {
            if (browser == "chrome") ChromeIntegrationStatus = ex.Message;
            else EdgeIntegrationStatus = ex.Message;
        }
    }

    [RelayCommand] void BrowseFolder() { var p = PickFolder?.Invoke(); if (!string.IsNullOrEmpty(p)) DownloadFolder = p; }
    [RelayCommand] void BrowseAudioFolder() { var p = PickFolder?.Invoke(); if (!string.IsNullOrEmpty(p)) AudioDownloadFolder = p; }
    [RelayCommand] void BrowseFfmpeg() { var p = PickFile?.Invoke(); if (!string.IsNullOrEmpty(p)) FfmpegPath = p; }
}
