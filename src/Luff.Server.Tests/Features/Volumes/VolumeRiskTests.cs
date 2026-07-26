using Luff.Server.Features;
using Shouldly;
using Xunit;

namespace Luff.Server.Tests.Volumes;

public sealed class VolumeRiskTests
{
    [Theory]
    [InlineData("/srv/data")]
    [InlineData("/home/user/app")]
    [InlineData("/var/lib/myapp")]
    [InlineData("appdata")]
    public void Should_Not_Warn_About_An_Ordinary_Source(string source)
    {
        // When, Then
        VolumeRisk.Describe(source, false).ShouldBeNull();
    }

    [Theory]
    [InlineData("/etc/localtime")]
    [InlineData("/etc/timezone")]
    public void Should_Not_Warn_About_The_Host_Clock_Files(string source)
    {
        // When, Then
        VolumeRisk.Describe(source, true).ShouldBeNull();
    }

    [Theory]
    [InlineData("/etc")]
    [InlineData("/etc/passwd")]
    [InlineData("/proc/1")]
    [InlineData("/sys")]
    [InlineData("/boot")]
    [InlineData("/var/lib/docker/volumes")]
    [InlineData("/dev")]
    [InlineData("/dev/dri")]
    [InlineData("/run")]
    [InlineData("/var/run")]
    [InlineData("/usr/bin")]
    [InlineData("/root")]
    public void Should_Warn_About_A_Sensitive_Source(string source)
    {
        // When, Then
        VolumeRisk.Describe(source, false).ShouldNotBeNull();
    }

    [Theory]
    [InlineData("/var/run/docker.sock")]
    [InlineData("/run/docker.sock")]
    public void Should_Warn_That_The_Docker_Socket_Is_Root_On_The_Host(string source)
    {
        // When
        var result = VolumeRisk.Describe(source, false);

        // Then
        result.ShouldNotBeNull().ShouldContain("root on the host");
    }

    [Fact]
    public void Should_Warn_About_The_Docker_Socket_When_Read_Only()
    {
        // When
        var result = VolumeRisk.Describe("/var/run/docker.sock", true);

        // Then
        result.ShouldNotBeNull().ShouldContain("read-only does not prevent this");
    }

    [Theory]
    [InlineData("//etc/passwd")]
    [InlineData("/etc/")]
    [InlineData("/etc//passwd")]
    public void Should_Normalize_The_Source_Before_Matching(string source)
    {
        // When, Then
        VolumeRisk.Describe(source, false).ShouldNotBeNull();
    }

    [Fact]
    public void Should_Advise_Read_Only_When_The_Mount_Is_Writable()
    {
        // When
        var result = VolumeRisk.Describe("/etc", false);

        // Then
        result.ShouldNotBeNull().ShouldContain("consider mounting it read-only");
    }

    [Fact]
    public void Should_Not_Advise_Read_Only_When_The_Mount_Already_Is()
    {
        // When
        var result = VolumeRisk.Describe("/etc", true);

        // Then
        result.ShouldBe("Read-only access to host system configuration, including account files");
    }

    [Fact]
    public void Should_Not_Advise_Read_Only_For_A_Device()
    {
        // When
        var result = VolumeRisk.Describe("/dev/dri", false);

        // Then
        result.ShouldBe("Read-write access to a host device");
    }

    [Fact]
    public void Should_Not_Advise_Read_Only_For_A_Socket_Directory()
    {
        // When
        var result = VolumeRisk.Describe("/var/run", false);

        // Then
        result.ShouldBe("Read-write access to host runtime state and service sockets");
    }
}
