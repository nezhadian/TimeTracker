namespace TimeTracker.Services;

public sealed record JournalEntry(DateOnly Date, string Title, string Body)
{
    public bool HasWriting => JournalText.HasWriting(Title, Body);
}

public static class JournalText
{
    public static bool HasWriting(string? title, string? body)
        => !string.IsNullOrWhiteSpace(title) || !string.IsNullOrWhiteSpace(body);

    public static string Compose(string? title, string? body)
    {
        var heading = (title ?? "").Replace("\r", "").Replace("\n", " ").Trim();
        var rest = (body ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
        if (rest.Length > 0 && !rest.EndsWith('\n'))
            rest += "\n";
        return "# " + heading + "\n" + rest;
    }

    public static (string Title, string Body) Parse(string? text)
    {
        var normalized = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
        var split = normalized.IndexOf('\n');
        var first = split < 0 ? normalized : normalized[..split];
        var rest = split < 0 ? "" : normalized[(split + 1)..];
        if (rest.EndsWith('\n'))
            rest = rest[..^1];

        if (!first.StartsWith('#'))
            return ("", normalized.TrimEnd('\n'));

        var title = first[1..];
        if (title.StartsWith(' '))
            title = title[1..];
        return (title, rest);
    }
}
