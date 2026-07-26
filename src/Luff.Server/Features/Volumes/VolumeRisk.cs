namespace Luff.Server.Features;

public static class VolumeRisk
{
    private static readonly string[] _benignPaths =
    [
        "/etc/localtime",
        "/etc/timezone",
    ];

    private static readonly (string Root, string Subject, bool ReadOnlyHelps)[] _sensitiveRoots =
    [
        ("/var/lib/docker", "Docker's own state: every image, container and volume on this host", true),
        ("/proc", "host process and kernel state", true),
        ("/sys", "host kernel interfaces", true),
        ("/boot", "the host bootloader and kernel images", true),
        ("/etc", "host system configuration, including account files", true),
        ("/var/run", "host runtime state and service sockets", false),
        ("/run", "host runtime state and service sockets", false),
        ("/usr", "host programs and libraries", true),
        ("/bin", "host programs", true),
        ("/sbin", "host system programs", true),
        ("/lib", "host libraries", true),
        ("/lib64", "host libraries", true),
        ("/root", "the root account's home directory", true),
    ];

    public static string? Describe(string source, bool readOnly)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (!source.StartsWith('/'))
        {
            return null;
        }

        var path = Normalize(source);
        if (_benignPaths.Contains(path))
        {
            return null;
        }

        if (path.EndsWith("/docker.sock", StringComparison.Ordinal))
        {
            return "Full control of the host's Docker daemon, which is effectively root on the host; "
                + "read-only does not prevent this";
        }

        if (Covers(path, "/dev"))
        {
            return string.Equals(path, "/dev", StringComparison.Ordinal)
                ? Format("every host device, including raw disks", readOnly, false)
                : Format("a host device", readOnly, false);
        }

        foreach (var (root, subject, readOnlyHelps) in _sensitiveRoots)
        {
            if (Covers(path, root))
            {
                return Format(subject, readOnly, readOnlyHelps);
            }
        }

        return null;
    }

    private static string Format(string subject, bool readOnly, bool readOnlyHelps)
    {
        if (readOnly)
        {
            return $"Read-only access to {subject}";
        }

        return readOnlyHelps
            ? $"Read-write access to {subject}; consider mounting it read-only"
            : $"Read-write access to {subject}";
    }

    private static string Normalize(string source)
    {
        var segments = source.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length == 0 ? "/" : $"/{string.Join('/', segments)}";
    }

    private static bool Covers(string path, string root)
    {
        return string.Equals(path, root, StringComparison.Ordinal)
            || path.StartsWith($"{root}/", StringComparison.Ordinal);
    }
}
