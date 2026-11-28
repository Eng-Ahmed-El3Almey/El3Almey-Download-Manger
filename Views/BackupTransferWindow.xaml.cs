using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using El3Almey.Services;
using El3Almey.ViewModels;

namespace El3Almey.Wpf.Views;

public partial class BackupTransferWindow : Window
{
    readonly DownloadManager _manager;
    readonly Action _restartRequested;
    bool _busy;

    public BackupTransferWindow(DownloadManager manager, Action restartRequested)
    {
        InitializeComponent();
        _manager = manager;
        _restartRequested = restartRequested;
        DestinationBox.Text = Directory.Exists(SettingsStore.Current.DownloadFolder) ? SettingsStore.Current.DownloadFolder : WindowsLibraryPaths.VideoFolder;
        FlowDirection = Loc.Language == "ar" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        StateChanged += (_, _) => UpdateMaximizeGlyph();
        UpdateMaximizeGlyph();
    }

    async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var dialog = new SaveFileDialog
        {
            Title = Loc.T("S.BackupSaveTitle"),
            Filter = "El3Almey Backup (*.elbackup)|*.elbackup",
            DefaultExt = ".elbackup",
            AddExtension = true,
            FileName = $"El3AlmeyBackup_{DateTime.Now:yyyyMMdd_HHmm}.elbackup"
        };
        if (dialog.ShowDialog(this) != true) return;

        if (PartialCheck.IsChecked == true && DatabaseCheck.IsChecked != true)
        {
            MessageBox.Show(this, Loc.T("S.BackupPartialNeedsDatabase"), Loc.T("S.BackupTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var selection = new BackupSelection
        {
            Settings = SettingsCheck.IsChecked == true,
            Database = DatabaseCheck.IsChecked == true,
            Tracking = TrackingCheck.IsChecked == true,
            PartialDownloads = PartialCheck.IsChecked == true,
            Logs = LogsCheck.IsChecked == true
        };
        var resumeAfterExport = _manager.Items
            .Where(item => item.WantsStart && (item.Status is DownloadStatus.Downloading or DownloadStatus.Queued))
            .Select(item => item.Id).ToList();
        SetBusy(true, Loc.T("S.BackupPreparing"));
        try
        {
            await _manager.PauseAndWaitForIdleAsync();
            _manager.Save();
            await BackupService.ExportAsync(dialog.FileName, selection, _manager.CreateBackupSnapshot());
            StatusText.Text = Loc.T("S.BackupExportSuccess") + " " + dialog.FileName;
            MessageBox.Show(this, Loc.T("S.BackupExportSuccess"), Loc.T("S.BackupTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.GetBaseException().Message;
            MessageBox.Show(this, ex.GetBaseException().Message, Loc.T("S.BackupTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SetBusy(false);
            foreach (var id in resumeAfterExport)
            {
                var item = _manager.Items.FirstOrDefault(x => x.Id == id);
                if (item != null) _manager.Resume(item);
            }
        }
    }

    async void Import_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var open = new OpenFileDialog
        {
            Title = Loc.T("S.BackupOpenTitle"),
            Filter = "El3Almey Backup (*.elbackup)|*.elbackup|ZIP archive (*.zip)|*.zip",
            CheckFileExists = true
        };
        if (open.ShowDialog(this) != true) return;
        if (string.IsNullOrWhiteSpace(DestinationBox.Text))
        {
            MessageBox.Show(this, Loc.T("S.BackupChooseDestination"), Loc.T("S.BackupTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var mode = ReplaceRadio.IsChecked == true ? BackupImportMode.Replace : BackupImportMode.Merge;
        var warning = mode == BackupImportMode.Replace ? Loc.T("S.BackupReplaceWarning") : Loc.T("S.BackupMergeWarning");
        if (MessageBox.Show(this, warning, Loc.T("S.BackupConfirmTitle"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

        var resumeAfterFailure = _manager.Items
            .Where(item => item.WantsStart && (item.Status is DownloadStatus.Downloading or DownloadStatus.Queued))
            .Select(item => item.Id).ToList();
        bool restoreCompleted = false;
        SetBusy(true, Loc.T("S.BackupRestoring"));
        try
        {
            await _manager.PauseAndWaitForIdleAsync();
            _manager.Save();
            await BackupService.ImportAsync(open.FileName, DestinationBox.Text.Trim(), mode);
            restoreCompleted = true;
            StatusText.Text = Loc.T("S.BackupRestoreSuccess");
            MessageBox.Show(this, Loc.T("S.BackupRestartNotice"), Loc.T("S.BackupTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
            Close();
            _restartRequested();
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.GetBaseException().Message;
            MessageBox.Show(this, ex.GetBaseException().Message, Loc.T("S.BackupTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SetBusy(false);
            if (!restoreCompleted)
                foreach (var id in resumeAfterFailure)
                {
                    var item = _manager.Items.FirstOrDefault(x => x.Id == id);
                    if (item != null) _manager.Resume(item);
                }
        }
    }

    void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Loc.T("S.BackupDestination") };
        if (!string.IsNullOrWhiteSpace(DestinationBox.Text) && Directory.Exists(DestinationBox.Text))
            dialog.InitialDirectory = DestinationBox.Text;
        if (dialog.ShowDialog(this) == true) DestinationBox.Text = dialog.FolderName;
    }

    void SetBusy(bool busy, string? message = null)
    {
        _busy = busy;
        Progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        Progress.IsIndeterminate = busy;
        StatusText.Text = message ?? "";
    }

    void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }

        try { DragMove(); }
        catch (InvalidOperationException) { }
    }

    void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    void Maximize_Click(object sender, RoutedEventArgs e) => ToggleMaximize();

    void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        UpdateMaximizeGlyph();
    }

    void UpdateMaximizeGlyph()
    {
        if (MaximizeGlyph != null)
            MaximizeGlyph.Text = WindowState == WindowState.Maximized ? "\\uE923" : "\\uE922";
    }

    void Close_Click(object sender, RoutedEventArgs e) => Close();
}
