using TimeTracker.Models;

namespace TimeTracker.Services;

public static class LifeCalendarBuilder
{
    public static LifeCalendar Build(DateOnly birthDate, DateOnly today)
    {
        var elapsedDays = Math.Max(0, today.DayNumber - birthDate.DayNumber);
        var weeksLived = Math.Min(elapsedDays / 7, LifeCalendar.TotalWeeks);
        var currentWeek = weeksLived < LifeCalendar.TotalWeeks ? weeksLived : -1;

        var years = new List<LifeYear>(LifeCalendar.LifeExpectancyYears);
        for (var age = 0; age < LifeCalendar.LifeExpectancyYears; age++)
        {
            var weeks = new List<LifeWeek>(LifeCalendar.WeeksPerYear);
            for (var week = 0; week < LifeCalendar.WeeksPerYear; week++)
            {
                var index = age * LifeCalendar.WeeksPerYear + week;
                weeks.Add(new LifeWeek
                {
                    Index = index,
                    Age = age,
                    WeekOfYear = week,
                    Start = birthDate.AddDays(index * 7),
                    State = StateOf(index, weeksLived, currentWeek)
                });
            }

            years.Add(new LifeYear { Age = age, Weeks = weeks });
        }

        return new LifeCalendar
        {
            BirthDate = birthDate,
            Today = today,
            AgeYears = AgeInYears(birthDate, today),
            WeeksLived = weeksLived,
            CurrentWeekIndex = currentWeek,
            Years = years
        };
    }

    static int AgeInYears(DateOnly birthDate, DateOnly today)
    {
        var years = today.Year - birthDate.Year;
        if (today < birthDate.AddYears(years))
            years--;
        return Math.Max(0, years);
    }

    static LifeWeekState StateOf(int index, int weeksLived, int currentWeek)
    {
        if (index < weeksLived)
            return LifeWeekState.Lived;
        return index == currentWeek ? LifeWeekState.Current : LifeWeekState.Remaining;
    }
}
