using System;
using System.IO;
using DevDogs.WebDevices.Core.Config;
using FluentAssertions;
using Xunit;

namespace DevDogs.WebDevices.Core.Tests.Config;

public sealed class SimHubPortsTests : IDisposable
{
    private readonly string _simHub = Path.Combine(Path.GetTempPath(), "webdevices-simhub-" + Guid.NewGuid().ToString("N"));

    public SimHubPortsTests()
    {
        Directory.CreateDirectory(Path.Combine(_simHub, "PluginsData", "Common"));
    }

    // Spelled out, not taken from the code under test: this is where SimHub 9.13.15 keeps its ports.
    private string GlobalSettings => Path.Combine(_simHub, "PluginsData", "GlobalSimhubSettings.json");

    private string DashStudioSettings => Path.Combine(_simHub, "PluginsData", "Common", "DashStudioSettings_2.json");

    public void Dispose() => Directory.Delete(_simHub, recursive: true);

    private SimHubPorts ReadJson(string json)
    {
        File.WriteAllText(GlobalSettings, json);
        return SimHubPorts.Read(_simHub);
    }

    [Fact]
    public void Reads_the_web_and_https_ports_from_simhubs_global_settings()
    {
        ReadJson("""{ "SimHubWebPort": 8080, "SimHubWebHttpsEnabled": true, "SimHubWebHttpsPort": 8443 }""")
            .Should().Be(new SimHubPorts(8080, 8443));
    }

    [Fact]
    public void Dash_studios_settings_file_is_not_read_for_the_ports()
    {
        File.WriteAllText(DashStudioSettings, """{ "SimHubWebPort": 8080, "SimHubWebHttpsPort": 8443 }""");

        SimHubPorts.Read(_simHub).Should().Be(SimHubPorts.Default);
    }

    [Fact]
    public void A_missing_file_or_folder_gives_simhubs_defaults()
    {
        SimHubPorts.Read(_simHub).Should().Be(new SimHubPorts(8888, 8889));
        SimHubPorts.Read(Path.Combine(_simHub, "nope")).Should().Be(new SimHubPorts(8888, 8889));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    public void An_unreadable_file_gives_simhubs_defaults(string json)
    {
        ReadJson(json).Should().Be(SimHubPorts.Default);
    }

    [Fact]
    public void A_missing_or_invalid_value_gives_that_ports_default()
    {
        ReadJson("""{ "SimHubWebPort": "8080", "SimHubWebHttpsPort": 70000 }""").Should().Be(SimHubPorts.Default);
        ReadJson("""{ "SimHubWebPort": 8080 }""").Should().Be(new SimHubPorts(8080, 8889));
    }

    [Theory]
    [InlineData("4294967296")]
    [InlineData("99999999999999999999999999")]
    public void A_number_too_big_for_a_port_gives_that_ports_default(string port)
    {
        ReadJson($$"""{ "SimHubWebPort": {{port}}, "SimHubWebHttpsPort": 8443 }""").Should().Be(new SimHubPorts(8888, 8443));
    }

    [Fact]
    public void Conflict_explains_a_clash_with_either_port()
    {
        var ports = new SimHubPorts(8888, 8889);

        ports.Conflict(8888).Should().Contain("SimHub's own web port");
        ports.Conflict(8889).Should().Contain("SimHub's HTTPS port");
        ports.Conflict(8890).Should().BeNull();
    }
}
