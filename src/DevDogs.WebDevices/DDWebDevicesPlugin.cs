using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Controls;
using System.Windows.Media;
using DevDogs.WebDevices.Core.Config;
using DevDogs.WebDevices.Core.Devices;
using DevDogs.WebDevices.Core.Editing;
using DevDogs.WebDevices.Core.Hosting;
using DevDogs.WebDevices.Core.Routing;
using DevDogs.WebDevices.Core.State;
using DevDogs.WebDevices.Core.Updates;
using DevDogs.WebDevices.UI;
using GameReaderCommon;
using SimHub.Plugins;

namespace DevDogs.WebDevices;

/// <summary>
/// SimHub entry point. The class name is the prefix of every property, event and action this plugin
/// registers (<c>DDWebDevicesPlugin.*</c>) and of its settings file name (docs/adr/ADR-0008).
/// </summary>
[PluginName("DevDogs Web Devices")]
[PluginDescription("Switches SimHub web dashboards on each browser device by game and game state.")]
[PluginAuthor("DevilDogTG")]
public class DDWebDevicesPlugin : IPlugin, IDataPlugin, IWPFSettingsV2
{
    /// <summary>
    /// The key SimHub stores this plugin's settings under; the file is
    /// <c>PluginsData\Common\DDWebDevicesPlugin.WebDevicesSettings.json</c> (SimHub prefixes the class name).
    /// </summary>
    private const string SettingsKey = "WebDevicesSettings";

    /// <summary>
    /// The class name up to 1.1.x (docs/adr/ADR-0005); SimHub kept the settings file under it.
    /// </summary>
    private const string PreviousClassName = "WebDevicesPlugin";

    private const string LogPrefix = "[WebDevices] ";

    /// <summary>How often Navigation Dash's properties are read; telemetry frames come far more often.</summary>
    private const int NavigationReadIntervalMs = 500;

    /// <summary>
    /// The host shared by successive plugin instances. SimHub ends this plugin and creates a new instance on
    /// every game switch; the host, and every device connection, survives that (docs/adr/ADR-0007). The grace
    /// period only matters if the plugin is ended without a successor; on SimHub exit the process ends anyway.
    /// </summary>
    private static readonly SharedInstance<RouterHost> SharedHost = new(TimeSpan.FromSeconds(10));

    /// <summary>
    /// The update check and install (docs/adr/ADR-0011), one for the whole SimHub session: the plugin instance a game
    /// switch creates, and the page it builds, see the same state and cannot install twice. <see langword="null"/> when
    /// the plugin's version or folder is unknown.
    /// </summary>
    private static readonly Lazy<Updater?> SharedUpdater = new(CreateUpdater);

    private RouterHost _host = null!; // assigned in Init, which SimHub calls before any other member

    // The raw flags last logged, so they are logged only when they change rather than every frame.
    private (string? Game, bool Process, bool Running, bool Menu, bool Paused, bool Replay)? _lastFlags;

    // Environment.TickCount of the last read of Navigation Dash's properties.
    private int? _lastNavigationRead;

    /// <summary>
    /// Gets or sets the SimHub plugin manager; assigned by SimHub before <see cref="Init"/> is called.
    /// </summary>
    public PluginManager PluginManager { get; set; } = null!; // set by SimHub before Init

    /// <summary>
    /// Gets the name shown in SimHub's left menu.
    /// </summary>
    public string LeftMenuTitle => "Web Devices";

    /// <summary>
    /// Gets the icon shown in SimHub's left menu.
    /// </summary>
    public ImageSource PictureIcon { get; } = PluginIcon.Create();

    /// <summary>
    /// Gets the user settings; loaded in <see cref="Init"/>.
    /// </summary>
    public RouterSettings Settings { get; private set; } = new();

    /// <summary>
    /// Gets the connection state of every device seen since SimHub started.
    /// </summary>
    public DeviceRegistry Devices => _host.Registry;

    /// <summary>
    /// Loads settings and attaches to the shared host, starting the device server if it is not running.
    /// </summary>
    /// <param name="pluginManager">The SimHub plugin manager.</param>
    public void Init(PluginManager pluginManager)
    {
        RemoveUpdateLeftovers();
        CarryOverPreviousSettings(pluginManager);
        Settings = this.ReadCommonSettings(SettingsKey, () => new RouterSettings());
        foreach (var problem in RouterSettingsValidator.Validate(Settings))
        {
            SimHub.Logging.Current.Warn(LogPrefix + "Settings problem: " + problem);
        }

        var reused = true;
        _host = SharedHost.Acquire(() =>
        {
            reused = false;

            // Seeding with the time keeps dashboard URLs unique across SimHub restarts.
            return new RouterHost(
                Settings,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                () => DateTime.UtcNow,
                message => SimHub.Logging.Current.Info(LogPrefix + message));
        });
        _host.Configure(Settings, SimHubCatalog.WebPorts());

        SimHub.Logging.Current.Info(
            $"{LogPrefix}{InformationalVersion} loaded with {Settings.Devices.Count} device(s){(reused ? "; server kept running" : "")}.");
    }

    /// <summary>
    /// Copies the settings file kept under the previous class name, so devices set up before the rename survive
    /// it (docs/adr/ADR-0008). Never throws: if the copy fails the previous file stays on disk and the failure
    /// is logged.
    /// </summary>
    /// <param name="pluginManager">The SimHub plugin manager.</param>
    private void CarryOverPreviousSettings(PluginManager pluginManager)
    {
        // Named exactly as SimHub's ReadCommonSettings names them ("<class>.<key>.json" under PluginsData\Common,
        // relative to SimHub's working folder), so both paths resolve where SimHub reads and writes.
        var previousName = $"{PreviousClassName}.{SettingsKey}.json";
        var previous = pluginManager.GetCommonStoragePath(previousName);
        var current = pluginManager.GetCommonStoragePath($"{GetType().Name}.{SettingsKey}.json");
        try
        {
            if (SettingsCarryOver.CopyIfMissing(previous, current))
            {
                SimHub.Logging.Current.Info($"{LogPrefix}Settings carried over from {previousName}.");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SimHub.Logging.Current.Warn($"{LogPrefix}Could not carry settings over from {previousName}: {ex.Message}");
        }
    }

    /// <summary>
    /// Called by SimHub on every telemetry frame, whether or not a game is running.
    /// </summary>
    /// <param name="pluginManager">The SimHub plugin manager.</param>
    /// <param name="data">The current game data.</param>
    public void DataUpdate(PluginManager pluginManager, ref GameData data)
    {
        LogFlagChanges(data);

        var signals = new GameSignals(data.GameName, data.RunningGameProcessDetected, data.GameRunning, data.GameInMenu, data.GamePaused);
        if (_host.Observe(signals))
        {
            var state = _host.Router.State;
            SimHub.Logging.Current.Info($"{LogPrefix}State: {state.State}{(state.GameName is null ? "" : " (" + state.GameName + ")")}");
        }

        ObserveNavigationDash(pluginManager);
    }

    /// <summary>
    /// Reads DevDogs Navigation Dash's SimHub properties (docs/adr/ADR-0009).
    /// </summary>
    /// <param name="pluginManager">The SimHub plugin manager.</param>
    /// <returns>The status; not installed when its properties do not exist.</returns>
    private static NavigationDashStatus ReadNavigationDash(PluginManager pluginManager) =>
        NavigationDashStatus.From(
            pluginManager.GetPropertyValue(NavigationDash.UrlProperty),
            pluginManager.GetPropertyValue(NavigationDash.ReadyProperty),
            pluginManager.GetPropertyValue(NavigationDash.StatusProperty));

    /// <summary>
    /// Hands Navigation Dash's status to the router every <see cref="NavigationReadIntervalMs"/>, logging changes.
    /// </summary>
    /// <param name="pluginManager">The SimHub plugin manager.</param>
    private void ObserveNavigationDash(PluginManager pluginManager)
    {
        var now = Environment.TickCount;
        if (_lastNavigationRead is { } last && unchecked(now - last) < NavigationReadIntervalMs)
        {
            return;
        }

        _lastNavigationRead = now;
        var status = ReadNavigationDash(pluginManager);
        if (_host.Router.UpdateNavigation(status))
        {
            SimHub.Logging.Current.Info(LogPrefix + "Navigation Dash: " + (status switch
            {
                { Installed: false } => "not installed",
                { Ready: true } => "ready on port " + status.Port,
                _ => "not ready" + (status.Reason is null ? "" : " (" + status.Reason + ")"),
            }));
        }
    }

    /// <summary>
    /// Logs SimHub's raw game flags whenever any of them changes, so per-game detection (process, menu,
    /// pause) can be checked against what the router decided. Replay is not used for routing; it is logged
    /// to see what games report.
    /// </summary>
    /// <param name="data">The current game data.</param>
    private void LogFlagChanges(GameData data)
    {
        var flags = (data.GameName, data.RunningGameProcessDetected, data.GameRunning, data.GameInMenu,
            data.GamePaused, data.GameReplay);
        if (_lastFlags == flags)
        {
            return;
        }

        _lastFlags = flags;
        SimHub.Logging.Current.Info(
            $"{LogPrefix}Flags: game={flags.GameName ?? "(none)"} process={flags.RunningGameProcessDetected} " +
            $"running={flags.GameRunning} menu={flags.GameInMenu} paused={flags.GamePaused} " +
            $"replay={flags.GameReplay}");
    }

    /// <summary>
    /// Returns the "Web Devices" settings tab.
    /// </summary>
    /// <param name="pluginManager">The SimHub plugin manager.</param>
    /// <returns>The tab.</returns>
    public Control GetWPFSettingsControl(PluginManager pluginManager)
    {
        var host = _host;
        var simHubPorts = SimHubCatalog.WebPorts();
        SettingsControl? control = null;
        var editor = new SettingsEditor(
            Settings,
            SimHubCatalog.Dashboards(),
            SimHubCatalog.Games(),
            () => string.IsNullOrWhiteSpace(pluginManager.GameName) ? null : pluginManager.GameName,
            SimHubCatalog.LanAddress,
            settings =>
            {
                this.SaveCommonSettings(SettingsKey, settings);
                Settings = settings;
                var status = host.Configure(settings, simHubPorts);
                SimHub.Logging.Current.Info($"{LogPrefix}Settings saved: {settings.Devices.Count} device(s). {status.Message}");
                control?.SettingsSaved(settings);
            },
            simHubPorts,
            ReadNavigationDash(pluginManager).Installed);

        control = new SettingsControl(
            editor,
            e => e.RefreshStatus(host.Router.State, host.Server.Status, host.Registry.Snapshot(), host.Router.GetTarget, DateTime.UtcNow),
            SimHubCatalog.Dashboards,
            new PageUpdates(InformationalVersion, SharedUpdater.Value, () => Settings, RestartSimHub));
        return control;
    }

    /// <summary>
    /// Called by SimHub when this instance ends: on every game switch and on exit. The shared host keeps
    /// running for the next instance. Settings are saved only when they are changed on the settings page, never
    /// here, so an unchanged copy can never overwrite newer settings.
    /// </summary>
    /// <param name="pluginManager">The SimHub plugin manager.</param>
    public void End(PluginManager pluginManager)
    {
        SharedHost.Release();
    }

    /// <summary>
    /// Gets the version including any pre-release suffix, for example <c>1.4.0-dev.1</c>.
    /// </summary>
    private static string InformationalVersion =>
        typeof(DDWebDevicesPlugin).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "unknown";

    /// <summary>
    /// Gets the folder SimHub loaded this plugin from (its install folder), where updates replace the plugin files.
    /// </summary>
    private static string PluginFolder => Path.GetDirectoryName(typeof(DDWebDevicesPlugin).Assembly.Location) ?? "";

    /// <summary>
    /// Creates the shared updater and logs what it finds and does.
    /// </summary>
    /// <returns>The updater, or <see langword="null"/> when the plugin's version or folder is unknown.</returns>
    private static Updater? CreateUpdater()
    {
        if (!SemanticVersion.TryParse(InformationalVersion, out var installed))
        {
            SimHub.Logging.Current.Warn($"{LogPrefix}Version '{InformationalVersion}' is not X.Y.Z; update checks are off.");
            return null;
        }

        if (PluginFolder.Length == 0)
        {
            SimHub.Logging.Current.Warn($"{LogPrefix}The plugin's folder is unknown; update checks are off.");
            return null;
        }

        var updater = Updater.ForGitHub(installed!, PluginFolder);
        var logged = (UpdateStage.Idle, UpdateChannel.Stable);
        updater.StatusChanged += (_, _) =>
        {
            var status = updater.Status;
            if ((status.Stage, status.Channel) == logged || status.Stage is UpdateStage.Checking or UpdateStage.Installing)
            {
                return;
            }

            logged = (status.Stage, status.Channel);
            var message = $"{LogPrefix}Update ({status.Channel}): {status.Stage}"
                + (status.Release is { } release ? $" {release.Version}" : "")
                + (status.Error is { } error ? $": {error}" : "");
            if (status.Stage is UpdateStage.CheckFailed or UpdateStage.InstallFailed)
            {
                SimHub.Logging.Current.Warn(message);
            }
            else
            {
                SimHub.Logging.Current.Info(message);
            }
        };
        return updater;
    }

    /// <summary>
    /// Deletes the plugin files an earlier update replaced (docs/adr/ADR-0011). One SimHub still has loaded (a game
    /// switch after an install, before the restart) stays for the next start.
    /// </summary>
    private static void RemoveUpdateLeftovers()
    {
        if (PluginFolder.Length == 0)
        {
            return;
        }

        try
        {
            var removed = PluginFileSwap.RemoveLeftovers(PluginFolder);
            if (removed > 0)
            {
                SimHub.Logging.Current.Info($"{LogPrefix}Removed {removed} file(s) the last update replaced.");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            SimHub.Logging.Current.Warn($"{LogPrefix}Could not look for files the last update replaced: {ex.Message}");
        }
    }

    /// <summary>
    /// Asks SimHub to exit and start again, so it loads the plugin files an update installed.
    /// </summary>
    /// <returns><see langword="false"/> when this SimHub has no way for a plugin to restart it.</returns>
    private bool RestartSimHub()
    {
        try
        {
            RequestRestart(PluginManager);
            return true;
        }
        catch (MissingMethodException)
        {
            return false;
        }
    }

    /// <summary>
    /// Calls <c>PluginManager.RequestApplicationExit(true)</c>. Kept in its own method so that a SimHub without it fails
    /// with <see cref="MissingMethodException"/> when this method is compiled, which <see cref="RestartSimHub"/> catches.
    /// </summary>
    /// <param name="pluginManager">The SimHub plugin manager.</param>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RequestRestart(PluginManager pluginManager) => pluginManager.RequestApplicationExit(true);
}
