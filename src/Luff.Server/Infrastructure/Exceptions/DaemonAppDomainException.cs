namespace Luff.Server.Infrastructure;

public sealed class DaemonAppDomainException : LuffException
{
    public override string Title => "Domain not allowed";
    public override int StatusCode => StatusCodes.Status400BadRequest;

    public DaemonAppDomainException()
        : base("A daemon is not reachable and cannot have a domain")
    {
    }
}
