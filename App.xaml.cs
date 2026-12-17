using System.Windows;
using System.Windows.Threading;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using El3Almey.Services;
using El3Almey.Wpf.Views;

namespace El3Almey.Wpf;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        SettingsStore.Load();
        Loc.Apply(SettingsStore.Current.Language);
        base.OnStartup(e);

        ShutdownMode = ShutdownMode.OnLastWindowClose;
        var startupWindow = new StartupWindow();
        MainWindow = startupWindow;
        startupWindow.Show();
    }

    private static string CrashLogPath => Path.Combine(SettingsStore.DataDir, "crash.log");

    private static void LogException(string source, Exception? exception)
    {
        try
        {
            Directory.CreateDirectory(SettingsStore.DataDir);
            File.AppendAllText(CrashLogPath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {source}{Environment.NewLine}" +
                (exception?.ToString() ?? "No exception details available") + Environment.NewLine +
                new string('-', 80) + Environment.NewLine, Encoding.UTF8);
        }
        catch { /* Crash logging must never cause another crash. */ }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogException("WPF Dispatcher unhandled exception", e.Exception);
        // Do not mark handled: preserving normal failure behavior avoids hiding a corrupted UI state.
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        LogException($"AppDomain unhandled exception (terminating={e.IsTerminating})", e.ExceptionObject as Exception);
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        LogException("Unobserved task exception", e.Exception);
    }
}

/// <summary>
/// Applies native DWM shadows to regular windows and a soft WPF shadow to
/// transparent dialog surfaces. The startup window is intentionally excluded.
/// </summary>
public static class WindowShadowBehavior
{
    public static readonly DependencyProperty EnabledProperty =
        DependencyProperty.RegisterAttached(
            "Enabled",
            typeof(bool),
            typeof(WindowShadowBehavior),
            new PropertyMetadata(false, OnEnabledChanged));

    public static bool GetEnabled(DependencyObject element) =>
        (bool)element.GetValue(EnabledProperty);

    public static void SetEnabled(DependencyObject element, bool value) =>
        element.SetValue(EnabledProperty, value);

    private static void OnEnabledChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not Window window) return;

        if ((bool)e.NewValue)
            window.SourceInitialized += ApplyWindowShadow;
        else
            window.SourceInitialized -= ApplyWindowShadow;
    }

    private static void ApplyWindowShadow(object? sender, EventArgs e)
    {
        if (sender is not Window window) return;

        // Splash Screen is deliberately left untouched until its new design is approved.
        if (window.GetType().Name == "StartupWindow") return;

        if (window.AllowsTransparency)
        {
            if (window.Content is Border surface)
            {
                const double shadowGutter = 18;
                var oldMargin = surface.Margin;
                var newMargin = new Thickness(
                    Math.Max(oldMargin.Left, shadowGutter),
                    Math.Max(oldMargin.Top, shadowGutter),
                    Math.Max(oldMargin.Right, shadowGutter),
                    Math.Max(oldMargin.Bottom, shadowGutter));

                var extraWidth = (newMargin.Left - oldMargin.Left) + (newMargin.Right - oldMargin.Right);
                if (extraWidth > 0 && !double.IsNaN(window.Width) && !double.IsInfinity(window.Width))
                    window.Width += extraWidth;

                surface.Margin = newMargin;
                surface.Effect = new DropShadowEffect
                {
                    BlurRadius = 24,
                    ShadowDepth = 5,
                    Direction = 270,
                    Opacity = 0.34,
                    Color = Colors.Black,
                    RenderingBias = RenderingBias.Performance
                };
            }

            return;
        }

        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;

        try
        {
            // Enable DWM non-client rendering so Windows can draw the native window shadow.
            const int dwmwaNcrenderingPolicy = 2;
            const int dwmNcrpEnabled = 2;
            var policy = dwmNcrpEnabled;
            _ = DwmSetWindowAttribute(handle, dwmwaNcrenderingPolicy,
                ref policy, sizeof(int));

            // Ask Windows 11 for its standard rounded outer window corners.
            const int dwmwaWindowCornerPreference = 33;
            const int dwmwcpRound = 2;
            var cornerPreference = dwmwcpRound;
            _ = DwmSetWindowAttribute(handle, dwmwaWindowCornerPreference,
                ref cornerPreference, sizeof(int));
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd, int attribute, ref int attributeValue, int attributeSize);
}

