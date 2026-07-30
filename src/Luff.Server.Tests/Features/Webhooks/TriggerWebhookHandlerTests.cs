using Luff.Server.Features;
using Luff.Server.Infrastructure;
using Shouldly;
using Xunit;

namespace Luff.Server.Tests.Webhooks;

public sealed class TriggerWebhookHandlerTests
{
    [Fact]
    public async Task Should_Start_A_Deployment_For_The_Tokens_App()
    {
        // Given
        using var fixture = new WebhooksFixture();
        await fixture.HasApp("web");
        await fixture.HasAttachment("web", "agent-1");
        var token = WebhookToken.Generate();
        await fixture.HasToken("web", token);

        // When
        var result = await fixture.TriggerWebhook(token, "v1");

        // Then
        result.ShouldSatisfyAllConditions(
            deployment => deployment.App.ShouldBe("web"),
            deployment => deployment.Tag.ShouldBe("v1"),
            deployment => deployment.Status.ShouldBe(DeploymentStatus.InProgress));
    }

    [Fact]
    public async Task Should_Refuse_To_Deploy_A_Stopped_App()
    {
        // Given
        using var fixture = new WebhooksFixture();
        await fixture.HasApp("web", stopped: true);
        await fixture.HasAttachment("web", "agent-1");
        var token = WebhookToken.Generate();
        await fixture.HasToken("web", token);

        // When
        var exception = await Record.ExceptionAsync(() =>
            fixture.TriggerWebhook(token, "v1"));

        // Then
        exception.ShouldBeOfType<AppStoppedException>();
    }

    [Fact]
    public async Task Should_Record_When_The_Token_Was_Last_Used()
    {
        // Given
        using var fixture = new WebhooksFixture();
        await fixture.HasApp("web");
        var token = WebhookToken.Generate();
        await fixture.HasToken("web", token);

        // When
        await fixture.TriggerWebhook(token, "v1");

        // Then
        var stored = await fixture.GetTokens("web");
        stored.ShouldHaveSingleItem()
            .LastUsedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task Should_Throw_When_The_Token_Is_Unknown()
    {
        // Given
        using var fixture = new WebhooksFixture();
        await fixture.HasApp("web");

        // When
        var exception = await Record.ExceptionAsync(() =>
            fixture.TriggerWebhook("luff_unknown", "v1"));

        // Then
        exception.ShouldBeOfType<InvalidWebhookTokenException>();
    }

    [Fact]
    public async Task Should_Throw_When_No_Tag_Is_Given()
    {
        // Given
        using var fixture = new WebhooksFixture();
        await fixture.HasApp("web");
        var token = WebhookToken.Generate();
        await fixture.HasToken("web", token);

        // When
        var exception = await Record.ExceptionAsync(() =>
            fixture.TriggerWebhook(token, tag: null));

        // Then
        exception.ShouldBeOfType<WebhookTagRequiredException>();
    }

    [Fact]
    public async Task Should_Record_The_Release_Notes_From_The_Payload()
    {
        // Given
        using var fixture = new WebhooksFixture();
        await fixture.HasApp("web");
        await fixture.HasAttachment("web", "agent-1");
        var token = WebhookToken.Generate();
        await fixture.HasToken("web", token);

        // When
        var result = await fixture.TriggerWebhook(
            token, "v1", "Fix checkout race condition", "Bumps stripe sdk, adds retry on 429.");

        // Then
        result.ShouldSatisfyAllConditions(
            deployment => deployment.Title.ShouldBe("Fix checkout race condition"),
            deployment => deployment.Description.ShouldBe("Bumps stripe sdk, adds retry on 429."));
    }

    [Fact]
    public async Task Should_Trim_The_Release_Notes()
    {
        // Given
        using var fixture = new WebhooksFixture();
        await fixture.HasApp("web");
        await fixture.HasAttachment("web", "agent-1");
        var token = WebhookToken.Generate();
        await fixture.HasToken("web", token);

        // When
        var result = await fixture.TriggerWebhook(token, "v1", "  Ship it  ", "  Notes  ");

        // Then
        result.ShouldSatisfyAllConditions(
            deployment => deployment.Title.ShouldBe("Ship it"),
            deployment => deployment.Description.ShouldBe("Notes"));
    }

    [Fact]
    public async Task Should_Store_Blank_Release_Notes_As_Nothing_At_All()
    {
        // Given
        using var fixture = new WebhooksFixture();
        await fixture.HasApp("web");
        await fixture.HasAttachment("web", "agent-1");
        var token = WebhookToken.Generate();
        await fixture.HasToken("web", token);

        // When
        var result = await fixture.TriggerWebhook(token, "v1", string.Empty, "   ");

        // Then
        result.ShouldSatisfyAllConditions(
            deployment => deployment.Title.ShouldBeNull(),
            deployment => deployment.Description.ShouldBeNull());
    }

    [Fact]
    public async Task Should_Truncate_Release_Notes_That_Run_Past_The_Limit()
    {
        // Given
        using var fixture = new WebhooksFixture();
        await fixture.HasApp("web");
        await fixture.HasAttachment("web", "agent-1");
        var token = WebhookToken.Generate();
        await fixture.HasToken("web", token);

        // When
        var result = await fixture.TriggerWebhook(
            token, "v1",
            new string('t', DeploymentNotes.TitleLimit + 40),
            new string('d', DeploymentNotes.DescriptionLimit + 40));

        // Then
        result.ShouldSatisfyAllConditions(
            deployment => deployment.Title!.Length.ShouldBe(DeploymentNotes.TitleLimit),
            deployment => deployment.Title!.ShouldEndWith("..."),
            deployment => deployment.Description!.Length.ShouldBe(DeploymentNotes.DescriptionLimit),
            deployment => deployment.Description!.ShouldEndWith("..."));
    }
}
