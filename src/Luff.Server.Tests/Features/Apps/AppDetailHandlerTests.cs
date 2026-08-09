using Luff.Server.Infrastructure;
using Shouldly;
using Xunit;

namespace Luff.Server.Tests.Apps;

public sealed class AppDetailHandlerTests
{
    [Fact]
    public async Task Should_Address_An_Internal_App_By_Its_Bare_Name()
    {
        // Given
        using var fixture = new AppsFixture();
        await fixture.HasInternalApp("postgres", internalPort: 5432);

        // When
        var result = await fixture.AppDetail("postgres");

        // Then
        result.SiblingAddresses.ShouldBe(["postgres:5432"]);
    }

    [Fact]
    public async Task Should_Address_A_Direct_App_On_Every_Published_Container_Port()
    {
        // Given
        using var fixture = new AppsFixture();
        await fixture.HasDirectApp("seq", internalPort: 80);
        await fixture.HasPort("seq", hostPort: 5341, containerPort: 5341);
        await fixture.HasPort("seq", hostPort: 5342, containerPort: 80);

        // When
        var result = await fixture.AppDetail("seq");

        // Then
        result.SiblingAddresses.ShouldBe(["seq:80", "seq:5341"]);
    }

    [Fact]
    public async Task Should_Not_Repeat_A_Published_Port_That_Is_Also_The_Internal_Port()
    {
        // Given
        using var fixture = new AppsFixture();
        await fixture.HasDirectApp("seq", internalPort: 5341);
        await fixture.HasPort("seq", hostPort: 5341, containerPort: 5341);

        // When
        var result = await fixture.AppDetail("seq");

        // Then
        result.SiblingAddresses.ShouldBe(["seq:5341"]);
    }

    [Fact]
    public async Task Should_Not_Address_A_Web_App_Whose_Alias_Is_Deployment_Scoped()
    {
        // Given
        using var fixture = new AppsFixture();
        await fixture.HasApp("web");

        // When
        var result = await fixture.AppDetail("web");

        // Then
        result.SiblingAddresses.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Not_Address_A_Daemon_That_Nothing_Connects_To()
    {
        // Given
        using var fixture = new AppsFixture();
        await fixture.HasDaemonApp("datadog");

        // When
        var result = await fixture.AppDetail("datadog");

        // Then
        result.SiblingAddresses.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Throw_When_The_App_Does_Not_Exist()
    {
        // Given
        using var fixture = new AppsFixture();

        // When
        var result = await Record.ExceptionAsync(() => fixture.AppDetail("ghost"));

        // Then
        result.ShouldBeOfType<AppNotFoundException>();
    }
}
