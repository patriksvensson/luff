using Luff.Server.Features;
using Shouldly;
using Xunit;

namespace Luff.Server.Tests.Notifications;

public sealed class NotificationListenerTests
{
    private const string Webhook = "https://discord.com/api/webhooks/1/2";

    [Fact]
    public async Task Should_Enqueue_A_Delivery_To_Each_Enabled_Channel()
    {
        // Given
        using var fixture = new NotificationsFixture();
        await fixture.AddChannel("team-discord", "discord", Webhook);

        // When
        await fixture.Publish(new AuditEvent
        {
            Kind = AuditEventKind.DeployFailed,
            Actor = Actors.System,
            Title = "Deploy failed: web",
            Message = "web @ v2 on agent-1: boom",
        });

        // Then
        var delivery = fixture.Dispatcher.Deliveries.ShouldHaveSingleItem();
        delivery.Url.ShouldBe(Webhook);
        delivery.Body.ShouldBe(
            """
            {
              "embeds": [
                {
                  "title": "\u274C Deploy failed: web",
                  "description": "web @ v2 on agent-1: boom",
                  "color": 15548997,
                  "fields": []
                }
              ]
            }
            """);
    }

    [Fact]
    public async Task Should_Skip_Disabled_Channels()
    {
        // Given
        using var fixture = new NotificationsFixture();
        var channel = await fixture.AddChannel("team-discord", "discord", Webhook);
        await fixture.DisableChannel(channel.Id);

        // When
        await fixture.Publish(new AuditEvent
        {
            Kind = AuditEventKind.AgentDisconnected,
            Actor = Actors.Agent("agent-1"),
            Title = "Agent disconnected: agent-1",
            Message = "gone",
        });

        // Then
        fixture.Dispatcher.Deliveries.ShouldBeEmpty();
    }

    [Fact]
    public void Should_Format_Discord_As_A_Coloured_Embed()
    {
        // Given
        var auditEvent = new AuditEvent
        {
            Kind = AuditEventKind.AppUnhealthy,
            Actor = Actors.Agent("agent-1"),
            Title = "App unhealthy: web",
            Message = "web on agent-1 reported unhealthy.",
            App = "web",
            Agent = "agent-1",
        };

        // When
        var body = NotificationFormat.Build(NotificationChannelType.Discord, auditEvent);

        // Then
        body.ShouldBe(
            """
            {
              "embeds": [
                {
                  "title": "\u26A0\uFE0F App unhealthy: web",
                  "description": "web on agent-1 reported unhealthy.",
                  "color": 15105570,
                  "fields": [
                    {
                      "name": "App",
                      "value": "web",
                      "inline": true
                    },
                    {
                      "name": "Machine",
                      "value": "agent-1",
                      "inline": true
                    }
                  ]
                }
              ]
            }
            """);
    }

    [Fact]
    public void Should_Format_Generic_As_A_Structured_Event()
    {
        // Given
        var auditEvent = new AuditEvent
        {
            Kind = AuditEventKind.AppUnhealthy,
            Actor = Actors.Agent("agent-1"),
            Title = "App unhealthy: web",
            Message = "reported unhealthy.",
            App = "web",
            Agent = "agent-1",
        };

        // When
        var body = NotificationFormat.Build(NotificationChannelType.Generic, auditEvent);

        // Then
        body.ShouldBe(
            """
            {
              "kind": "AppUnhealthy",
              "title": "App unhealthy: web",
              "message": "reported unhealthy.",
              "app": "web",
              "agent": "agent-1",
              "subject": null,
              "detail": null
            }
            """);
    }

    [Fact]
    public void Should_Follow_The_Discord_Message_With_The_Release_Notes()
    {
        // Given
        var auditEvent = new AuditEvent
        {
            Kind = AuditEventKind.DeploySucceeded,
            Actor = Actors.Ci,
            Title = "Deploy succeeded: web",
            Message = "web @ v1.4.4 is live across 1 machine.",
            App = "web",
            Subject = "Fix checkout race condition",
            Detail = "Bumps stripe sdk, adds retry on 429.",
        };

        // When
        var body = NotificationFormat.Build(NotificationChannelType.Discord, auditEvent);

        // Then
        body.ShouldBe(
            """
            {
              "embeds": [
                {
                  "title": "\u2705 Deploy succeeded: web",
                  "description": "web @ v1.4.4 is live across 1 machine.\n\n**Fix checkout race condition**\nBumps stripe sdk, adds retry on 429.",
                  "color": 3066993,
                  "fields": [
                    {
                      "name": "App",
                      "value": "web",
                      "inline": true
                    }
                  ]
                }
              ]
            }
            """);
    }

    [Fact]
    public void Should_Carry_The_Release_Notes_On_The_Generic_Payload()
    {
        // Given
        var auditEvent = new AuditEvent
        {
            Kind = AuditEventKind.DeploySucceeded,
            Actor = Actors.Ci,
            Title = "Deploy succeeded: web",
            Message = "web @ v1.4.4 is live across 1 machine.",
            App = "web",
            Subject = "Fix checkout race condition",
            Detail = "Bumps stripe sdk, adds retry on 429.",
        };

        // When
        var body = NotificationFormat.Build(NotificationChannelType.Generic, auditEvent);

        // Then
        body.ShouldBe(
            """
            {
              "kind": "DeploySucceeded",
              "title": "Deploy succeeded: web",
              "message": "web @ v1.4.4 is live across 1 machine.",
              "app": "web",
              "agent": null,
              "subject": "Fix checkout race condition",
              "detail": "Bumps stripe sdk, adds retry on 429."
            }
            """);
    }
}
