namespace Luff.Server.Features;

public sealed class Deployment : Entity
{
    public required Guid Id { get; init; }
    public required string AppName { get; init; }
    public required string Tag { get; set; }
    public required DeploymentStatus Status { get; set; }
    public string? FailureReason { get; set; }
    public List<string> Agents { get; set; } = [];
    public int AgentCursor { get; set; }
    public string TriggeredBy { get; set; } = Actors.System;
    public string? Title { get; set; }
    public string? Description { get; set; }

    public DeploymentResponse ToResponse()
    {
        return new DeploymentResponse(
            Id, AppName, Tag,
            Status,
            FailureReason, Title, Description, CreatedAt);
    }
}

public enum DeploymentStatus
{
    Pending = 0,
    InProgress = 1,
    Succeeded = 2,
    Failed = 3,
}
