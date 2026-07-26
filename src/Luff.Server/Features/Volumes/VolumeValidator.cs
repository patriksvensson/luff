namespace Luff.Server.Features;

public static partial class VolumeValidator
{
    [GeneratedRegex("^[a-zA-Z0-9][a-zA-Z0-9_.-]*$")]
    private static partial Regex NamePattern();

    public static string? Validate(string source, string target)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);

        if (!target.StartsWith('/') || ContainsTraversal(target))
        {
            return "The target must be an absolute container path without '..'";
        }

        return source.StartsWith('/')
            ? ValidateBindSource(source)
            : ValidateVolumeName(source);
    }

    private static string? ValidateBindSource(string source)
    {
        if (ContainsTraversal(source))
        {
            return "The bind source must not contain '..'";
        }

        if (IsRoot(source))
        {
            return "The bind source must not be the entire host filesystem";
        }

        return null;
    }

    private static string? ValidateVolumeName(string source)
    {
        return NamePattern().IsMatch(source)
            ? null
            : $"'{source}' is not a valid volume name";
    }

    private static bool IsRoot(string source)
    {
        return source.Split('/', StringSplitOptions.RemoveEmptyEntries).Length == 0;
    }

    private static bool ContainsTraversal(string path)
    {
        return path.Split('/').Contains("..");
    }
}