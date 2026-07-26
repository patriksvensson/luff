namespace Luff.Server.Infrastructure;

public sealed class DaemonAppPortException : LuffException
{
    public override string Title => "Port not allowed";
    public override int StatusCode => StatusCodes.Status400BadRequest;

    public DaemonAppPortException()
        : base("A daemon is not reachable and cannot have an internal port")
    {
    }
}
