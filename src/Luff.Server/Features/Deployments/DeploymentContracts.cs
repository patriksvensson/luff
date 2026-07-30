namespace Luff.Server.Features;

public sealed class DeployRequest
{
    public string? Tag { get; init; }
    public string? Title { get; init; }
    public string? Description { get; init; }
}

public sealed class DeploymentResponse
{
    public Guid Id { get; }
    public string App { get; }
    public string Tag { get; }
    public DeploymentStatus Status { get; }
    public string? FailureReason { get; }
    public string? Title { get; }
    public string? Description { get; }
    public DateTimeOffset CreatedAt { get; }

    public DeploymentResponse(
        Guid id, string app, string tag, DeploymentStatus status, string? failureReason,
        string? title, string? description, DateTimeOffset createdAt)
    {
        Id = id;
        App = app ?? throw new ArgumentNullException(nameof(app));
        Tag = tag ?? throw new ArgumentNullException(nameof(tag));
        Status = status;
        FailureReason = failureReason;
        Title = title;
        Description = description;
        CreatedAt = createdAt;
    }
}
