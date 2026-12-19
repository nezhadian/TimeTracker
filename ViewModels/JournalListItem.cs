using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TimeTracker.ViewModels;

public partial class JournalListItem : ObservableObject
{
    public JournalListItem(DateOnly date, bool pinnedToday = false)
    {
        Date = date;
        IsPinnedToday = pinnedToday;
        DateText = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public DateOnly Date { get; }

    public bool IsPinnedToday { get; }

    public string DateText { get; }

    [ObservableProperty]
    public partial string Title { get; set; } = "";

    public string DisplayTitle
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Title))
                return Title.Trim();
            return IsPinnedToday ? "Today" : "Untitled";
        }
    }

    partial void OnTitleChanged(string value) => OnPropertyChanged(nameof(DisplayTitle));
}
