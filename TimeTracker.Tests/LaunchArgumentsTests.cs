using TimeTracker.Services;
using Xunit;

namespace TimeTracker.Tests;

public class LaunchArgumentsTests
{
    [Fact]
    public void Missing_folder_flag_keeps_the_default_store()
    {
        Assert.True(LaunchArguments.TryParse(["TimeTracker.exe"], out var folder, out var error));
        Assert.Null(folder);
        Assert.Null(error);
    }

    [Fact]
    public void Folder_flag_reads_the_next_argument()
    {
        var path = Path.Combine(Path.GetTempPath(), "focus-demo");
        Assert.True(LaunchArguments.TryParse(["--folder", path], out var folder, out var error));
        Assert.Equal(Path.GetFullPath(path), folder);
        Assert.Null(error);
    }

    [Fact]
    public void Folder_flag_accepts_equals_form()
    {
        var path = Path.Combine(Path.GetTempPath(), "focus-demo-eq");
        Assert.True(LaunchArguments.TryParse(["--folder=" + path], out var folder, out _));
        Assert.Equal(Path.GetFullPath(path), folder);
    }

    [Fact]
    public void Folder_flag_without_a_path_fails()
    {
        Assert.False(LaunchArguments.TryParse(["--folder"], out var folder, out var error));
        Assert.Null(folder);
        Assert.Equal("--folder needs a path.", error);
    }
}
