using System.IO;
using TimeTracker.Models;
using TimeTracker.Services;
using Xunit;

namespace TimeTracker.Tests;

public class JournalTests
{
    [Fact]
    public void Journal_file_uses_the_date_as_its_name_and_keeps_the_title_line()
    {
        var folder = TempFolder();
        try
        {
            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            var date = new DateOnly(2026, 12, 18);
            store.SaveJournal(date, "  Morning notes ", "Wrote the spec.\n\nNext line.");

            var path = Path.Combine(folder, "journal", "2026-12-18.md");
            Assert.True(File.Exists(path));
            var text = File.ReadAllText(path);
            Assert.StartsWith("# Morning notes\n", text);
            Assert.Contains("Wrote the spec.", text);

            File.WriteAllText(Path.Combine(folder, "journal", "notes.md"), "# Ignore\n");
            store.SaveJournal(new DateOnly(2026, 12, 17), "Older", "Body");

            var listed = store.ListJournals();
            Assert.Equal([date, new DateOnly(2026, 12, 17)], listed.Select(entry => entry.Date).ToArray());
            Assert.Equal("Morning notes", listed[0].Title);
            Assert.Equal("Wrote the spec.\n\nNext line.", listed[0].Body);

            var reloaded = new TimeStore();
            reloaded.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            var entry = reloaded.LoadJournal(date);
            Assert.Equal("Morning notes", entry.Title);
            Assert.Equal("Wrote the spec.\n\nNext line.", entry.Body);

            reloaded.SaveJournal(date, "  ", " \n ");
            Assert.False(File.Exists(path));
        }
        finally
        {
            Delete(folder);
        }
    }

    [Fact]
    public void A_file_without_a_heading_stays_body_text()
    {
        var (title, body) = JournalText.Parse("Just the notes\nSecond");
        Assert.Equal("", title);
        Assert.Equal("Just the notes\nSecond", body);
    }

    static string TempFolder() => Path.Combine(Path.GetTempPath(), "timetracker-tests", Guid.NewGuid().ToString("N"));

    static void Delete(string folder)
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }
}
