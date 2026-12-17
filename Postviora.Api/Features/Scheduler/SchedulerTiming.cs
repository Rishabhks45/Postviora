using System.Globalization;

namespace Postviora.Api.Features.Scheduler;

public static class SchedulerTiming
{
    private static readonly TimeSpan IndiaOffset = TimeSpan.FromMinutes(330);

    public static bool IsDispatchDue(bool enabled, DateTimeOffset? lastRun, int intervalMinutes, DateTimeOffset now) =>
        enabled && (!lastRun.HasValue || now >= lastRun.Value.AddMinutes(Math.Clamp(intervalMinutes, 5, 1440)));

    public static bool IsItemDue(string? schedule, DateTimeOffset now, bool allowUnscheduled)
    {
        if (string.IsNullOrWhiteSpace(schedule))
            return allowUnscheduled;

        var value = schedule.Trim();
        string[] withOffset = ["yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", "yyyy-MM-dd'T'HH:mmK", "yyyy-MM-dd HH:mm zzz"];
        if ((value.EndsWith('Z') || value.LastIndexOf('+') > 10 || value.LastIndexOf('-') > 10) &&
            DateTimeOffset.TryParseExact(value, withOffset, CultureInfo.InvariantCulture, DateTimeStyles.None, out var instant))
            return instant <= now;

        string[] indiaLocal = ["yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"];
        return DateTime.TryParseExact(value, indiaLocal, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local) &&
            new DateTimeOffset(local, IndiaOffset) <= now;
    }
}