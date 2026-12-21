namespace TimeTracker.Services;

public static class LaunchArguments
{
    public static string? DataFolder { get; private set; }

    public static bool IsFolderOverride => !string.IsNullOrWhiteSpace(DataFolder);

    public static bool TryParse(IReadOnlyList<string> args, out string? folder, out string? error)
    {
        folder = null;
        error = null;

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (string.Equals(arg, "--folder", StringComparison.OrdinalIgnoreCase)
                || string.Equals(arg, "-folder", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Count || IsFlag(args[i + 1]))
                {
                    error = "--folder needs a path.";
                    return false;
                }

                folder = args[++i];
                continue;
            }

            const string prefix = "--folder=";
            if (arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                folder = arg[prefix.Length..];
                if (string.IsNullOrWhiteSpace(folder))
                {
                    error = "--folder needs a path.";
                    return false;
                }
            }
        }

        if (folder is null)
            return true;

        folder = folder.Trim().Trim('"');
        if (folder.Length == 0)
        {
            error = "--folder needs a path.";
            folder = null;
            return false;
        }

        try
        {
            folder = Path.GetFullPath(folder);
        }
        catch (Exception ex)
        {
            error = "The --folder path is not valid. " + ex.Message;
            folder = null;
            return false;
        }

        return true;
    }

    public static void Apply(string? folder) => DataFolder = folder;

    static bool IsFlag(string value)
        => value.StartsWith('-');
}
