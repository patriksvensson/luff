namespace Luff.Server.Features;

public static class AppKinds
{
    private static readonly HashSet<string> _reserved =
        new(StringComparer.OrdinalIgnoreCase) { "server", "agent", "caddy" };

    public static bool IsReservedName(string name) => _reserved.Contains(name);

    // A daemon is not reachable, so it carries no port at all. Every other kind is aimed at by something:
    // a Caddy upstream, a sibling app, or a published host port.
    public static int ResolvePort(AppKind kind, int? internalPort)
    {
        if (kind == AppKind.Daemon)
        {
            return internalPort is null ? 0 : throw new DaemonAppPortException();
        }

        return internalPort is >= 1 and <= 65535
            ? internalPort.Value
            : throw new InvalidInternalPortException();
    }
}
