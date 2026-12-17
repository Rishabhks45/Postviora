using Postviora.Api.Features.Scheduler;

namespace Postviora.Client.Tests;

public class SchedulerTimingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 13, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("2026-12-17 18:30", true)]
    [InlineData("2026-12-17 18:31", false)]
    [InlineData("2026-12-17T13:00:00Z", true)]
    [InlineData("2026-12-17T18:31:00+05:30", false)]
    [InlineData("2026-12-17 13:00 +00:00", true)]
    [InlineData("2026-99-17 13:00", false)]
    [InlineData("", false)]
    public void AutomaticPostsRequireADueSchedule(string value, bool expected) =>
        Assert.Equal(expected, SchedulerTiming.IsItemDue(value, Now, allowUnscheduled: false));

    [Fact]
    public void ManualPostCanBeUnscheduledButCannotBypassDueTime()
    {
        Assert.True(SchedulerTiming.IsItemDue(null, Now, allowUnscheduled: true));
        Assert.False(SchedulerTiming.IsItemDue("2026-12-17 18:31", Now, allowUnscheduled: true));
    }

    [Fact]
    public void DispatchStartsWhenEnabledAndHonorsTheInterval()
    {
        Assert.False(SchedulerTiming.IsDispatchDue(false, null, 5, Now));
        Assert.True(SchedulerTiming.IsDispatchDue(true, null, 5, Now));
        Assert.False(SchedulerTiming.IsDispatchDue(true, Now.AddMinutes(-4), 5, Now));
        Assert.True(SchedulerTiming.IsDispatchDue(true, Now.AddMinutes(-5), 5, Now));
    }
}