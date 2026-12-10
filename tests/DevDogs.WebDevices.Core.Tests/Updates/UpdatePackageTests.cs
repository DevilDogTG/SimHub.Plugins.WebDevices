using System;
using System.Linq;
using System.Text;
using DevDogs.WebDevices.Core.Updates;
using FluentAssertions;
using Xunit;
using static DevDogs.WebDevices.Core.Tests.Updates.UpdateTestData;

namespace DevDogs.WebDevices.Core.Tests.Updates;

public class UpdatePackageTests
{
    [Fact]
    public void Read_ReleaseZip_ReturnsItsFiles()
    {
        var files = UpdatePackage.Read(ReleaseZip());

        files.Select(f => f.Name).Should().Equal(UpdatePackage.AllowedFiles);
        Encoding.UTF8.GetString(files[0].Content).Should().Be("new DevDogs.WebDevices.dll");
    }

    [Fact]
    public void Read_DllsOnly_IsEnough()
    {
        UpdatePackage.Read(Zip(UpdatePackage.PluginDll, UpdatePackage.CoreDll)).Should().HaveCount(2);
    }

    [Fact]
    public void Read_NameInOtherCase_UsesTheAllowListSpelling()
    {
        var files = UpdatePackage.Read(Zip("devdogs.webdevices.dll", UpdatePackage.CoreDll));

        files[0].Name.Should().Be(UpdatePackage.PluginDll);
    }

    [Theory]
    [InlineData("DevDogs.WebDevices.Other.dll")]
    [InlineData("SimHubWPF.exe")]
    [InlineData("sub/DevDogs.WebDevices.dll")]
    [InlineData("../DevDogs.WebDevices.dll")]
    [InlineData("README.md")]
    public void Read_FileNotInTheAllowList_Throws(string name)
    {
        var read = () => UpdatePackage.Read(Zip(UpdatePackage.PluginDll, UpdatePackage.CoreDll, name));

        read.Should().Throw<UpdateException>().WithMessage($"the zip holds {name}, which this version does not install");
    }

    [Fact]
    public void Read_NoCoreDll_Throws()
    {
        var read = () => UpdatePackage.Read(Zip(UpdatePackage.PluginDll, "DevDogs.WebDevices.CHANGELOG.md"));

        read.Should().Throw<UpdateException>().WithMessage("the zip has no DevDogs.WebDevices.Core.dll");
    }

    [Fact]
    public void Read_SameFileTwice_Throws()
    {
        var read = () => UpdatePackage.Read(Zip(UpdatePackage.PluginDll, UpdatePackage.CoreDll, "DEVDOGS.WEBDEVICES.DLL"));

        read.Should().Throw<UpdateException>().WithMessage("the zip holds DevDogs.WebDevices.dll twice");
    }

    [Fact]
    public void Read_NotAZip_Throws()
    {
        var read = () => UpdatePackage.Read(Encoding.UTF8.GetBytes("not a zip"));

        read.Should().Throw<UpdateException>().WithMessage("the zip is damaged");
    }

    [Fact]
    public void Verify_MatchingDownload_Passes()
    {
        var zip = ReleaseZip();

        var verify = () => UpdatePackage.Verify(zip, Asset(zip.Length, Sha256(zip)));

        verify.Should().NotThrow();
    }

    [Fact]
    public void Verify_OtherSize_Throws()
    {
        var zip = ReleaseZip();

        var verify = () => UpdatePackage.Verify(zip, Asset(zip.Length + 1, Sha256(zip)));

        verify.Should().Throw<UpdateException>().WithMessage("the download has *");
    }

    [Fact]
    public void Verify_OtherChecksum_Throws()
    {
        var zip = ReleaseZip();

        var verify = () => UpdatePackage.Verify(zip, Asset(zip.Length, new string('0', 64)));

        verify.Should().Throw<UpdateException>().WithMessage("the download does not match GitHub's checksum");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(UpdatePackage.MaxDownloadSize + 1)]
    public void CannotInstallReason_UnexpectedSize_SaysSo(long size)
    {
        var release = new ReleaseInfo(SemVer("1.6.0"), null, Asset(size, new string('0', 64)), IsPreRelease: false);

        UpdatePackage.CannotInstallReason(release).Should().Be("GitHub gave an unexpected size for the download");
    }

    private static ReleaseAsset Asset(long size, string sha256) =>
        new("DevDogs.WebDevices-1.6.0.zip", new Uri("https://github.com/x/y/releases/download/v1.6.0/DevDogs.WebDevices-1.6.0.zip"), size, sha256);
}
