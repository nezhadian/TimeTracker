using TimeTracker.Models;

namespace TimeTracker.Services;

public static class LifeCalendarBuilder
{
    public static LifeCalendar Build(DateOnly birthDate, DateOnly today, int expectedYears = LifeCalendar.DefaultExpectedYears)
    {
        expectedYears = LifeCalendar.ClampExpectedYears(expectedYears);
        var total = LifeCalendar.DotsPerYear * expectedYears;
        var dotsLived = DotsLived(birthDate, today, expectedYears, total);
        var currentDot = dotsLived < total ? dotsLived : -1;

        var years = new List<LifeYear>(expectedYears);
        for (var age = 0; age < expectedYears; age++)
        {
            var yearStart = birthDate.AddYears(age);
            var yearDays = birthDate.AddYears(age + 1).DayNumber - yearStart.DayNumber;
            var dots = new List<LifeDot>(LifeCalendar.DotsPerYear);
            for (var dot = 0; dot < LifeCalendar.DotsPerYear; dot++)
            {
                var index = age * LifeCalendar.DotsPerYear + dot;
                dots.Add(new LifeDot
                {
                    Index = index,
                    Age = age,
                    DotOfYear = dot,
                    Start = yearStart.AddDays(DotOffset(dot, yearDays)),
                    State = StateOf(index, dotsLived, currentDot)
                });
            }

            years.Add(new LifeYear { Age = age, Dots = dots });
        }

        return new LifeCalendar
        {
            BirthDate = birthDate,
            Today = today,
            ExpectedYears = expectedYears,
            AgeYears = AgeInYears(birthDate, today),
            DotsLived = dotsLived,
            CurrentDotIndex = currentDot,
            Years = years
        };
    }

    static int DotsLived(DateOnly birthDate, DateOnly today, int expectedYears, int total)
    {
        if (today <= birthDate)
            return 0;

        var age = AgeInYears(birthDate, today);
        if (age >= expectedYears)
            return total;

        var yearStart = birthDate.AddYears(age);
        var yearDays = birthDate.AddYears(age + 1).DayNumber - yearStart.DayNumber;
        var into = today.DayNumber - yearStart.DayNumber;
        return age * LifeCalendar.DotsPerYear + (int)((long)into * LifeCalendar.DotsPerYear / yearDays);
    }

    static int DotOffset(int dot, int yearDays)
        => (int)(((long)dot * yearDays + LifeCalendar.DotsPerYear - 1) / LifeCalendar.DotsPerYear);

    static int AgeInYears(DateOnly birthDate, DateOnly today)
    {
        var years = today.Year - birthDate.Year;
        if (today < birthDate.AddYears(years))
            years--;
        return Math.Max(0, years);
    }

    static LifeDotState StateOf(int index, int dotsLived, int currentDot)
    {
        if (index < dotsLived)
            return LifeDotState.Lived;
        return index == currentDot ? LifeDotState.Current : LifeDotState.Remaining;
    }
}
