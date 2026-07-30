namespace Luff.Server.Features;

public static class DeploymentNotes
{
    public const int TitleLimit = 200;
    public const int DescriptionLimit = 2000;

    private const string Ellipsis = "...";

    public static string? Title(string? value) => Normalize(value, TitleLimit);

    public static string? Description(string? value) => Normalize(value, DescriptionLimit);

    private static string? Normalize(string? value, int limit)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.ReplaceLineEndings("\n").Trim();

        return normalized.Length == 0 ? null : Truncate(normalized, limit);
    }

    private static string Truncate(string value, int limit)
    {
        if (value.Length <= limit)
        {
            return value;
        }

        var end = limit - Ellipsis.Length;
        if (char.IsLowSurrogate(value[end]))
        {
            end--;
        }

        return string.Concat(value.AsSpan(0, end), Ellipsis);
    }
}
