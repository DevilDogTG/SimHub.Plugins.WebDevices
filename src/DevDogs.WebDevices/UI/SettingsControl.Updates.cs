using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using DevDogs.WebDevices.Core.Config;
using DevDogs.WebDevices.Core.Updates;

namespace DevDogs.WebDevices.UI;

/// <summary>
/// What the page needs to check for and install updates (docs/adr/ADR-0011).
/// </summary>
/// <param name="Version">The running version, for example <c>1.4.0-dev.2</c>.</param>
/// <param name="Updater">The session's updater, or <see langword="null"/> when the plugin's version or folder is unknown.</param>
/// <param name="Saved">Returns the settings in effect.</param>
/// <param name="Restart">Asks SimHub to restart; <see langword="false"/> when this SimHub cannot be asked.</param>
internal sealed record PageUpdates(
    string Version,
    Updater? Updater,
    Func<RouterSettings> Saved,
    Func<bool> Restart);

/// <summary>
/// The update bar above the tabs and the Updates block on the General tab (docs/adr/ADR-0011), as on
/// DevDogs.TruckSimulator's page (ADR-0012): both show the same notice and buttons. The updater lives for the whole
/// SimHub session and reports from any thread; this page follows it while it is shown.
/// </summary>
public partial class SettingsControl
{
    /// <summary>The choices of the "Update channel" setting, in display order.</summary>
    private static readonly ChannelOption[] ChannelOptions =
    [
        new(UpdateChannel.Stable, "Stable"),
        new(UpdateChannel.PreRelease, "Pre-release"),
    ];

    private readonly PageUpdates _updates;
    private string? _restartNotice;

    /// <summary>
    /// Checks again when a save changed the channel and this session has a result from the other one, so the bar always
    /// matches the setting.
    /// </summary>
    /// <param name="settings">The settings just saved.</param>
    internal void SettingsSaved(RouterSettings settings)
    {
        if (_updates.Updater is { } updater && UpdateChecks.AfterSave(updater.Status, settings.UpdateChannel))
        {
            RunUpdate(() => updater.CheckAsync(settings.UpdateChannel, manual: true));
        }
    }

    /// <summary>Fills the version line, the block's title and the channel box; called once, from the constructor.</summary>
    private void InitializeUpdates()
    {
        VersionText.Text = "Version " + _updates.Version;
        UpdatesBlock.Title = "Web Devices " + _updates.Version;
        UpdateChannelBox.ItemsSource = ChannelOptions;
    }

    /// <summary>Follows the updater while the page is shown, and checks the first time it is shown in the session.</summary>
    private void AttachUpdates()
    {
        if (_updates.Updater is { } updater)
        {
            updater.StatusChanged -= Updater_StatusChanged;
            updater.StatusChanged += Updater_StatusChanged;
            var saved = _updates.Saved();
            if (UpdateChecks.OnPageShown(updater.Status, saved.CheckForUpdates))
            {
                RunUpdate(() => updater.CheckAsync(saved.UpdateChannel, manual: false));
            }
        }

        ShowUpdate();
    }

    private void DetachUpdates()
    {
        if (_updates.Updater is { } updater)
        {
            updater.StatusChanged -= Updater_StatusChanged;
        }
    }

    /// <summary>Shows the updater's new status; it may change on any thread.</summary>
    private void Updater_StatusChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(ShowUpdate));

    /// <summary>
    /// Shows the notice, with the buttons and link that fit the status, on the bar above the tabs and in the Updates
    /// block, as DevDogs.TruckSimulator's page does.
    /// </summary>
    private void ShowUpdate()
    {
        if (_updates.Updater is not { } updater)
        {
            UpdateBar.Visibility = Visibility.Collapsed;
            BlockUpdateText.Text = "Updates cannot be checked from here (this build's version or folder is unknown).";
            BlockNoticePanel.Visibility = Visibility.Visible;
            BlockButtons.Visibility = Visibility.Collapsed;
            CheckNowButton.IsEnabled = false;
            return;
        }

        var status = updater.Status;
        var text = status.Stage == UpdateStage.Installed && _restartNotice is not null ? _restartNotice : UpdateNotice.Text(status);
        var shown = text is null ? Visibility.Collapsed : Visibility.Visible;
        UpdateBar.Visibility = shown;
        BlockNoticePanel.Visibility = shown;
        UpdateText.Text = text ?? "";
        BlockUpdateText.Text = text ?? "";

        var installable = status.Stage is UpdateStage.Available or UpdateStage.InstallFailed && status.CannotInstallReason is null;
        var install = installable ? Visibility.Visible : Visibility.Collapsed;
        var installText = status.Stage == UpdateStage.InstallFailed ? "Try again" : "Install";
        var restart = status.Stage == UpdateStage.Installed ? Visibility.Visible : Visibility.Collapsed;
        InstallButton.Visibility = install;
        BlockInstallButton.Visibility = install;
        InstallButton.Content = installText;
        BlockInstallButton.Content = installText;
        RestartButton.Visibility = restart;
        BlockRestartButton.Visibility = restart;
        RestartButton.IsEnabled = _restartNotice is null;
        BlockRestartButton.IsEnabled = _restartNotice is null;

        var showLink = status.Release?.PageUrl is not null
            && status.Stage is UpdateStage.Available or UpdateStage.Installing or UpdateStage.Installed or UpdateStage.InstallFailed;
        var link = showLink ? Visibility.Visible : Visibility.Collapsed;
        var linkText = status.Stage == UpdateStage.InstallFailed || status.CannotInstallReason is not null ? "Release page" : "What's new";
        ReleaseLinkBlock.Visibility = link;
        BlockReleaseLinkBlock.Visibility = link;
        ReleaseLinkText.Text = linkText;
        BlockReleaseLinkText.Text = linkText;
        BlockButtons.Visibility = installable || showLink || status.Stage == UpdateStage.Installed ? Visibility.Visible : Visibility.Collapsed;

        CheckNowButton.IsEnabled = status.Stage is not (UpdateStage.Checking or UpdateStage.Installing or UpdateStage.Installed);
    }

    private void CheckNowButton_Click(object sender, RoutedEventArgs e)
    {
        if (_updates.Updater is { } updater)
        {
            RunUpdate(() => updater.CheckAsync(_updates.Saved().UpdateChannel, manual: true));
        }
    }

    private void InstallButton_Click(object sender, RoutedEventArgs e)
    {
        if (_updates.Updater is { } updater)
        {
            RunUpdate(() => updater.InstallAsync());
        }
    }

    /// <summary>Restarts SimHub so it loads the installed release, or says how to when this SimHub cannot be asked.</summary>
    private void RestartButton_Click(object sender, RoutedEventArgs e)
    {
        var name = _updates.Updater?.Status.Release is { } release ? UpdateNotice.Name(release) : "the new version";
        _restartNotice = _updates.Restart()
            ? "Restarting SimHub..."
            : $"This SimHub cannot be restarted by a plugin. To start using {name}, right-click the SimHub icon next to the clock, choose Exit, then start SimHub again.";
        ShowUpdate();
    }

    private void ReleaseLink_Click(object sender, RoutedEventArgs e)
    {
        if (_updates.Updater?.Status.Release?.PageUrl is not { } page)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Win32Exception ex)
        {
            // No browser registered for links: the address is in the log to copy.
            SimHub.Logging.Current.Warn($"[WebDevices] Could not open {page.AbsoluteUri}: {ex.Message}");
        }
    }

    /// <summary>
    /// Runs an update step without blocking the page. The updater reports expected failures in its status; anything else
    /// is logged rather than thrown on the UI thread.
    /// </summary>
    private static async void RunUpdate(Func<Task> step)
    {
        try
        {
            await step();
        }
        catch (Exception ex)
        {
            SimHub.Logging.Current.Error("[WebDevices] Update step failed", ex);
        }
    }

    /// <summary>One choice of the channel box.</summary>
    /// <param name="Value">The channel.</param>
    /// <param name="Label">What the box shows.</param>
    private sealed record ChannelOption(UpdateChannel Value, string Label);
}
