using DevDogs.WebDevices.Core.Updates;
using FluentAssertions;
using Xunit;
using static DevDogs.WebDevices.Core.Tests.Updates.UpdateTestData;

namespace DevDogs.WebDevices.Core.Tests.Updates;

public class UpdateChecksTests
{
    [Fact]
    public void OnPageShown_FirstTimeWithTheSettingOn_Checks()
    {
        UpdateChecks.OnPageShown(Status(UpdateStage.Idle), checkForUpdates: true).Should().BeTrue();
    }

    [Fact]
    public void OnPageShown_SettingOff_DoesNotCheck()
    {
        UpdateChecks.OnPageShown(Status(UpdateStage.Idle), checkForUpdates: false).Should().BeFalse();
    }

    [Theory]
    [InlineData(UpdateStage.Checking)]
    [InlineData(UpdateStage.UpToDate)]
    [InlineData(UpdateStage.CheckFailed)]
    [InlineData(UpdateStage.Available)]
    [InlineData(UpdateStage.Installed)]
    public void OnPageShown_AlreadyCheckedThisSession_DoesNotCheckAgain(UpdateStage stage)
    {
        UpdateChecks.OnPageShown(Status(stage), checkForUpdates: true).Should().BeFalse("only the first showing in a SimHub session checks");
    }

    [Theory]
    [InlineData(UpdateStage.UpToDate)]
    [InlineData(UpdateStage.Available)]
    [InlineData(UpdateStage.CheckFailed)]
    [InlineData(UpdateStage.InstallFailed)]
    public void AfterSave_OtherChannelThanTheLastCheck_ChecksAgain(UpdateStage stage)
    {
        UpdateChecks.AfterSave(Status(stage, UpdateChannel.Stable), UpdateChannel.PreRelease).Should().BeTrue();
    }

    [Fact]
    public void AfterSave_SameChannel_DoesNotCheck()
    {
        UpdateChecks.AfterSave(Status(UpdateStage.UpToDate, UpdateChannel.PreRelease), UpdateChannel.PreRelease).Should().BeFalse();
    }

    [Theory]
    [InlineData(UpdateStage.Idle)]
    [InlineData(UpdateStage.Checking)]
    [InlineData(UpdateStage.Installing)]
    [InlineData(UpdateStage.Installed)]
    public void AfterSave_NoResultYetOrBusyOrInstalled_DoesNotCheck(UpdateStage stage)
    {
        UpdateChecks.AfterSave(Status(stage, UpdateChannel.Stable), UpdateChannel.PreRelease).Should().BeFalse();
    }

    private static UpdateStatus Status(UpdateStage stage, UpdateChannel channel = UpdateChannel.Stable) =>
        new(stage, SemVer("1.4.0"), null, null, false, channel);
}
