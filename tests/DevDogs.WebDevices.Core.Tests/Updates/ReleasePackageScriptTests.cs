using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DevDogs.WebDevices.Core.Updates;
using FluentAssertions;
using Xunit;

namespace DevDogs.WebDevices.Core.Tests.Updates;

/// <summary>
/// The release zip that <c>build/New-ReleasePackage.ps1</c> writes must be one the plugin page can install
/// (docs/adr/ADR-0011): a file the updater does not know makes the page send users to a manual install.
/// </summary>
public class ReleasePackageScriptTests
{
    [Fact]
    public void EveryFileThePackageScriptShips_IsOnTheAllowList()
    {
        var script = File.ReadAllText(Path.Combine(RepositoryRoot(), "build", "New-ReleasePackage.ps1"));

        var shipped = Regex.Matches(script, @"'(DevDogs\.WebDevices\.[^'\\/]+)'")
            .Cast<Match>()
            .Select(m => m.Groups[1].Value)
            .Distinct()
            .ToList();

        shipped.Should().Contain(UpdatePackage.RequiredFiles);
        shipped.Should().OnlyContain(name => UpdatePackage.AllowedFiles.Contains(name), "the updater takes only allow-listed files");
        shipped.Should().HaveCount(UpdatePackage.AllowedFiles.Count, "every allowed file is shipped, so the lists move together");
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "DevDogs.WebDevices.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException("The repository root (DevDogs.WebDevices.slnx) was not found above " + AppContext.BaseDirectory);
    }
}
