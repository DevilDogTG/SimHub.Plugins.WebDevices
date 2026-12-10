using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using DevDogs.WebDevices.Core.Editing;
using Microsoft.Win32;

namespace DevDogs.WebDevices.UI;

/// <summary>
/// The "Web Devices" settings tab, laid out like DevDogs.TruckSimulator's (docs/adr/ADR-0012). All logic lives in
/// <see cref="SettingsEditor"/>, which applies each change at once; this only adds what needs WPF: file dialogs, the
/// clipboard, confirmations, committing text on Enter, the live-status timer, the dashboard scan each time the tab
/// shows, and the update bar and block (SettingsControl.Updates.cs).
/// </summary>
public partial class SettingsControl : UserControl
{
    /// <summary>Gets a converter that turns any value into whether it is set, for buttons that need a selection.</summary>
    public static IValueConverter NotNull { get; } = new NotNullConverter();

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
        AddHandler(KeyDownEvent, new KeyEventHandler(CommitOnEnter));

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

    /// <summary>
    /// Enter commits the text field it is pressed in, as leaving the field does: text fields apply only then, so a
    /// half-typed device name or port is never applied (docs/adr/ADR-0012). Controls that use Enter themselves (the
    /// dashboard picker's search) handle it first.
    /// </summary>
    private static void CommitOnEnter(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.OriginalSource is TextBox { AcceptsReturn: false } box)
        {
            box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        }
    }

    /// <summary>Removes the selected device after asking: the change applies at once and there is no Revert.</summary>
    private void RemoveDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_editor.SelectedDevice is not { } device)
        {
            return;
        }

        var answer = MessageBox.Show(
            $"Remove device '{device.Name}'? Its address stops working and its dashboards are forgotten.",
            "Remove device",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Question,
            MessageBoxResult.Cancel);
        if (answer == MessageBoxResult.OK)
        {
            _editor.RemoveDeviceCommand.Execute(null);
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

        var answer = MessageBox.Show(
            "Replace every device and general setting with the file's? The change applies at once. Update settings stay as they are.",
            "Import",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Question,
            MessageBoxResult.Cancel);
        if (answer != MessageBoxResult.OK)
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

/// <summary>Turns a value into whether it is set.</summary>
internal sealed class NotNullConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not null;

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
