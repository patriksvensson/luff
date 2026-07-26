namespace Luff.Server.Infrastructure;

public sealed class InvalidInternalPortException : LuffException
{
    public override string Title => "Invalid port";
    public override int StatusCode => StatusCodes.Status400BadRequest;

    public InvalidInternalPortException()
        : base("An internal port between 1 and 65535 is required")
    {
    }
}
