using Partner.Domain.Focus;

namespace Partner.Application.Focus;

public sealed record FocusTimerSnapshot(bool IsRunning, bool IsPaused, bool IsCompleted, long TotalFocusSeconds, DateTimeOffset? RunningSince, bool EventApplied = false);

public interface IFocusTimerService
{
    Task<FocusTimerSnapshot> GetAsync(string userId, Guid roomId, CancellationToken cancellationToken);
    Task<FocusTimerSnapshot> ApplyAsync(string userId, Guid roomId, FocusTimerEventType action, Guid commandId, CancellationToken cancellationToken);
}
