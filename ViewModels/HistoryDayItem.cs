namespace TimeTracker.ViewModels;

public sealed class HistoryDayItem
{
    public HistoryDayItem(DateOnly date)
    {
        Date = date;
    }

    public DateOnly Date { get; }
}
