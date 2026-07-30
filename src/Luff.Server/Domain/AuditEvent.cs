namespace Luff.Server.Features;

public sealed class AuditEvent : Entity
{
    public Guid Id { get; set; }
    public required AuditEventKind Kind { get; init; }
    public required string Actor { get; init; }
    public required string Title { get; init; }
    public required string Message { get; init; }
    public string? App { get; init; }
    public string? Agent { get; init; }
    public string? Subject { get; init; }
    public string? Detail { get; init; }

    public AuditEventResponse ToResponse()
    {
        return new AuditEventResponse(Id, Kind, Actor, Title, Message, App, Agent, Subject, Detail, CreatedAt);
    }
}
