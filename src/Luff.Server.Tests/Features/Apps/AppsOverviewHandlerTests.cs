using Shouldly;
using Xunit;

namespace Luff.Server.Tests.Apps;

public sealed class AppsOverviewHandlerTests
{
    [Fact]
    public async Task Should_Address_A_Direct_App_By_Its_Bare_Name()
    {
        // Given
        using var fixture = new AppsFixture();
        await fixture.HasDirectApp("seq", internalPort: 80);

        // When
        var result = await fixture.AppsOverview();

        // Then
        result.Apps.Single().SiblingAddress.ShouldBe("seq:80");
    }

    [Fact]
    public async Task Should_Address_An_Internal_App_By_Its_Bare_Name()
    {
        // Given
        using var fixture = new AppsFixture();
        await fixture.HasInternalApp("postgres", internalPort: 5432);

        // When
        var result = await fixture.AppsOverview();

        // Then
        result.Apps.Single().SiblingAddress.ShouldBe("postgres:5432");
    }

    [Fact]
    public async Task Should_Not_Address_A_Web_App_Whose_Alias_Is_Deployment_Scoped()
    {
        // Given
        using var fixture = new AppsFixture();
        await fixture.HasApp("web");

        // When
        var result = await fixture.AppsOverview();

        // Then
        result.Apps.Single().SiblingAddress.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Not_Address_A_Daemon_That_Nothing_Connects_To()
    {
        // Given
        using var fixture = new AppsFixture();
        await fixture.HasDaemonApp("datadog");

        // When
        var result = await fixture.AppsOverview();

        // Then
        result.Apps.Single().SiblingAddress.ShouldBeNull();
    }
}
