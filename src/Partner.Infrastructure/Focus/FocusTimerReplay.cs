using Partner.Application.Focus;
using Partner.Domain.Focus;

namespace Partner.Infrastructure.Focus;

internal static class FocusTimerReplay
{
    public static FocusTimerSnapshot Calculate(IReadOnlyList<FocusTimerEvent> events, DateTimeOffset now)
    {
        DateTimeOffset? runningSince = null;
        double totalSeconds = 0;
        FocusTimerEventType? lastType = null;
        foreach (var timerEvent in events.OrderBy(x => x.OccurredAt).ThenBy(x => x.Id))
        {
            if (timerEvent.Type is FocusTimerEventType.Started or FocusTimerEventType.Resumed) runningSince = timerEvent.OccurredAt;
            else
            {
                if (runningSince is not null) totalSeconds += Math.Max(0, (timerEvent.OccurredAt - runningSince.Value).TotalSeconds);
                runningSince = null;
            }
            lastType = timerEvent.Type;
        }
        if (runningSince is not null) totalSeconds += Math.Max(0, (now - runningSince.Value).TotalSeconds);
        return new FocusTimerSnapshot(runningSince is not null, lastType == FocusTimerEventType.Paused,
            lastType == FocusTimerEventType.Completed, (long)Math.Floor(totalSeconds), runningSince);
    }
}
