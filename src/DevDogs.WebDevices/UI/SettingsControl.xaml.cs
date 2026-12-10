using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DevDogs.WebDevices.Core.Editing;
using Microsoft.Win32;

namespace DevDogs.WebDevices.UI;

/// <summary>
/// The "Web Devices" settings tab. All logic lives in <see cref="SettingsEditor"/>; this only adds what
/// needs WPF: file dialogs, the clipboard, the live-status timer, the dashboard scan each time the tab shows, and the
/// update bar (SettingsControl.Updates.cs).
/// </summary>
public partial class SettingsControl : UserControl
{
    private readonly SettingsEditor _editor;
    private readonly DispatcherTimer _statusTimer;
    private readonly Func<IReadOnlyList<DashboardInfo>> _scanDashboards;
    private Window? _window;
    private int _lastScan;

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsControl"/> class.
    /// </summary>
    /// <param name="editor">The view model.</param>
    /// <param name="refreshStatus">Refreshes the editor's live status; called every second while visible.</param>
    /// <param name="scanDashboards">
    /// Lists SimHub's installed dashboards; called each time the tab is shown and each time SimHub's window is
    /// focused again while it is shown.
    /// </param>
    /// <param name="updates">The update check and install, and how to restart SimHub (docs/adr/ADR-0011).</param>
    internal SettingsControl(
        SettingsEditor editor,
        Action<SettingsEditor> refreshStatus,
        Func<IReadOnlyList<DashboardInfo>> scanDashboards,
        PageUpdates updates)
    {
        _editor = editor;
        _scanDashboards = scanDashboards;
        _updates = updates;
        DataContext = editor;
        InitializeComponent();
        InitializeUpdates();

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _statusTimer.Tick += (_, _) => refreshStatus(_editor);
        Loaded += (_, _) =>
        {
            refreshStatus(_editor);
            _statusTimer.Start();
            WatchWindow(Window.GetWindow(this));
            RescanDashboards();
            AttachUpdates();
        };
        Unloaded += (_, _) =>
        {
            _statusTimer.Stop();
            WatchWindow(null);
            DetachUpdates();
        };
    }

    /// <summary>
    /// Rescans when the window holding the tab is focused again: Dash Studio is a window of its own, so a dashboard
    /// made or imported there arrives while this tab stays shown.
    /// </summary>
    private void WatchWindow(Window? window)
    {
        if (_window is not null)
        {
            _window.Activated -= Window_Activated;
        }

        _window = window;
        if (_window is not null)
        {
            _window.Activated += Window_Activated;
        }
    }

    private void Window_Activated(object? sender, EventArgs e) => RescanDashboards();

    /// <summary>
    /// Lists SimHub's dashboards again: SimHub builds this tab once, while dashboards can be installed, imported or
    /// made in Dash Studio at any time. The scan reads a few files per dashboard, so it runs off the UI thread; when
    /// a newer scan starts before one ends, only the newest scan's result is used.
    /// </summary>
    private async void RescanDashboards()
    {
        var scan = ++_lastScan;
        IReadOnlyList<DashboardInfo> dashboards;
        try
        {
            dashboards = await Task.Run(_scanDashboards);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The pickers keep the list they had.
            SimHub.Logging.Current.Warn("[WebDevices] Could not list SimHub's dashboards again: " + ex.Message);
            return;
        }

        if (scan == _lastScan)
        {
            _editor.UpdateDashboards(dashboards);
        }
    }

    private void CopyUrl_Click(object sender, RoutedEventArgs e)
    {
        if (_editor.SelectedDevice is { } device)
        {
            Clipboard.SetText(device.Url);
        }
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            FileName = "WebDevices.json",
            Filter = "JSON files (*.json)|*.json",
        };
        if (dialog.ShowDialog() == true)
        {
            File.WriteAllText(dialog.FileName, _editor.Export());
        }
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "JSON files (*.json)|*.json" };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var problem = _editor.Import(File.ReadAllText(dialog.FileName));
        if (problem is not null)
        {
            MessageBox.Show(problem, "Import failed", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
