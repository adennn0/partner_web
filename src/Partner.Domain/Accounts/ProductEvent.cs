namespace Partner.Domain.Accounts;

public enum ProductEvent
{
    GoalCreated,
    GoalProgressRecorded,
    GoalTaskCreated,
    ChallengeCreated,
    FocusRoomCreated,
    ConnectionRequested,
    FocusSessionCompleted,
    ChallengeProgressRecorded,
    FocusValueHelpful,
    FocusValueNeutral,
    FocusValueNotHelpful
}

public static class ProductEventCatalog
{
    public const int Version = 1;
    public static string Name(ProductEvent kind) => kind switch
    {
        ProductEvent.GoalCreated => "goal.created",
        ProductEvent.GoalProgressRecorded => "goal.progress_recorded",
        ProductEvent.GoalTaskCreated => "goal.task_created",
        ProductEvent.ChallengeCreated => "challenge.created",
        ProductEvent.FocusRoomCreated => "focus.room_created",
        ProductEvent.ConnectionRequested => "connection.requested",
        ProductEvent.FocusSessionCompleted => "focus.session_completed",
        ProductEvent.ChallengeProgressRecorded => "challenge.progress_recorded",
        ProductEvent.FocusValueHelpful => "focus.value_helpful",
        ProductEvent.FocusValueNeutral => "focus.value_neutral",
        ProductEvent.FocusValueNotHelpful => "focus.value_not_helpful",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}

public sealed class ProductEventCount
{
    private ProductEventCount() { }
    public DateOnly Day { get; private set; }
    public string EventName { get; private set; } = string.Empty;
    public int Version { get; private set; }
    public long Count { get; private set; }
}
