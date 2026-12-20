namespace App.Core.Cards;

public static class CardDueDateHelper
{
    public static DateOnly ResolveLocalToday(DateTimeOffset utcNow, int timezoneOffsetMinutes = 0)
    {
        var clampedOffset = Math.Clamp(timezoneOffsetMinutes, -840, 840);
        var localOffset = -TimeSpan.FromMinutes(clampedOffset);
        return DateOnly.FromDateTime(utcNow.ToOffset(localOffset).DateTime);
    }

    public static bool IsOverdue(DateTimeOffset? dueDate, DateOnly localToday) =>
        dueDate.HasValue && DateOnly.FromDateTime(dueDate.Value.UtcDateTime) < localToday;

    public static bool IsDueToday(DateTimeOffset? dueDate, DateOnly localToday) =>
        dueDate.HasValue && DateOnly.FromDateTime(dueDate.Value.UtcDateTime) == localToday;
}
