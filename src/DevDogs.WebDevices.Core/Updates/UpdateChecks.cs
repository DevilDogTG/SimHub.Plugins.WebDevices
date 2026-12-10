namespace DevDogs.WebDevices.Core.Updates;

/// <summary>
/// When the plugin page starts a check by itself (docs/adr/ADR-0011).
/// </summary>
public static class UpdateChecks
{
    /// <summary>
    /// Whether showing the page should check: only the first time in a SimHub session, and only with "Check for updates
    /// when this page opens" on.
    /// </summary>
    /// <param name="status">The update status.</param>
    /// <param name="checkForUpdates">The saved "Check for updates when this page opens" setting.</param>
    /// <returns><see langword="true"/> to check.</returns>
    public static bool OnPageShown(UpdateStatus status, bool checkForUpdates) =>
        checkForUpdates && status.Stage == UpdateStage.Idle;

    /// <summary>
    /// Whether saving the settings should check again: when this session already has a result from the other channel, so
    /// the notice always matches the setting. Before any check nothing runs; the next check uses the saved channel. Never
    /// while a check or an install runs, or once an install is done.
    /// </summary>
    /// <param name="status">The update status.</param>
    /// <param name="saved">The channel just saved.</param>
    /// <returns><see langword="true"/> to check again.</returns>
    public static bool AfterSave(UpdateStatus status, UpdateChannel saved) =>
        status.Stage is UpdateStage.UpToDate or UpdateStage.Available or UpdateStage.CheckFailed or UpdateStage.InstallFailed
        && status.Channel != saved;
}
