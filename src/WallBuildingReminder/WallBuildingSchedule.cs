using Diagnostic;

namespace WallBuildingReminder;

public static class WallBuildingSchedule
{
    private const uint LongestStep = 3;

    private static readonly HashSet<(byte Month, byte Day)> ReminderDays = new()
    {
        (12, 31),
        (1, 8), (1, 16), (1, 24),
        (2, 1), (2, 9), (2, 17), (2, 25),
        (3, 5), (3, 13), (3, 21), (3, 29),
        (4, 6), (4, 14), (4, 22), (4, 30),
        (5, 8), (5, 16), (5, 24),
        (6, 1), (6, 9), (6, 17), (6, 25),
        (7, 3), (7, 11), (7, 19), (7, 27),
        (8, 4), (8, 12), (8, 20), (8, 28),
        (9, 5), (9, 13), (9, 21), (9, 29),
        (10, 7), (10, 15), (10, 23), (10, 31),
        (11, 8), (11, 16), (11, 24),
        (12, 2), (12, 10), (12, 18), (12, 26)
    };

    public static bool IsReminderDay(byte day, byte month) => ReminderDays.Contains((month, day));

    /// <summary>
    /// Ob zwischen zwei Zeitpunkten ein Erinnerungstag begonnen hat. Beim Vorspulen können Tage übersprungen
    /// werden; größere Sprünge sind ein geladener Spielstand.
    /// </summary>
    public static bool HasReminderDayBegun(uint previousRaw, uint currentRaw)
    {
        uint previousDay = previousRaw / GameTime.UnitsPerDay, currentDay = currentRaw / GameTime.UnitsPerDay;
        if (currentDay <= previousDay || currentDay - previousDay > LongestStep)
            return false;
        for (uint dayNumber = previousDay + 1; dayNumber <= currentDay; dayNumber++)
        {
            (_, int month, int day) = GameTime.ToDate(dayNumber * GameTime.UnitsPerDay);
            if (IsReminderDay((byte)day, (byte)month))
                return true;
        }

        return false;
    }
}
