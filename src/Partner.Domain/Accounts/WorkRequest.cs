namespace Partner.Domain.Accounts;

public sealed class WorkRequest
{
    private WorkRequest() { }

    public WorkRequest(string requesterUserId, string recipientUserId, string? message)
    {
        if (string.IsNullOrWhiteSpace(requesterUserId) || string.IsNullOrWhiteSpace(recipientUserId))
            throw new ArgumentException("Both participants are required.");
        if (requesterUserId == recipientUserId) throw new ArgumentException("You cannot connect with yourself.");
        var normalized = message?.Trim();
        if (normalized?.Length > 280) throw new ArgumentException("The note cannot exceed 280 characters.", nameof(message));
        Id = Guid.CreateVersion7();
        RequesterUserId = requesterUserId;
        RecipientUserId = recipientUserId;
        Message = string.IsNullOrWhiteSpace(normalized) ? null : normalized;
        Status = WorkRequestStatus.Pending;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public string RequesterUserId { get; private set; } = string.Empty;
    public string RecipientUserId { get; private set; } = string.Empty;
    public string? Message { get; private set; }
    public WorkRequestStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }

    public void Accept(string recipientUserId) => Decide(recipientUserId, WorkRequestStatus.Accepted);
    public void Decline(string recipientUserId) => Decide(recipientUserId, WorkRequestStatus.Declined);
    public void Withdraw(string requesterUserId) => Decide(requesterUserId, WorkRequestStatus.Withdrawn, requester: true);

    private void Decide(string actorUserId, WorkRequestStatus status, bool requester = false)
    {
        var expectedActor = requester ? RequesterUserId : RecipientUserId;
        if (actorUserId != expectedActor) throw new UnauthorizedAccessException("Only the invited participant can decide this request.");
        if (Status != WorkRequestStatus.Pending) throw new InvalidOperationException("This request is no longer pending.");
        Status = status;
        DecidedAt = DateTimeOffset.UtcNow;
    }
}

public enum WorkRequestStatus { Pending, Accepted, Declined, Withdrawn }

public sealed class Connection
{
    private Connection() { }

    public Connection(string firstUserId, string secondUserId, Guid sourceRequestId)
    {
        if (string.IsNullOrWhiteSpace(firstUserId) || string.IsNullOrWhiteSpace(secondUserId) || firstUserId == secondUserId)
            throw new ArgumentException("Two distinct participants are required.");
        Id = Guid.CreateVersion7();
        UserLowId = string.CompareOrdinal(firstUserId, secondUserId) < 0 ? firstUserId : secondUserId;
        UserHighId = string.CompareOrdinal(firstUserId, secondUserId) < 0 ? secondUserId : firstUserId;
        SourceRequestId = sourceRequestId;
        Status = ConnectionStatus.Active;
        AcceptedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public string UserLowId { get; private set; } = string.Empty;
    public string UserHighId { get; private set; } = string.Empty;
    public Guid SourceRequestId { get; private set; }
    public ConnectionStatus Status { get; private set; }
    public DateTimeOffset AcceptedAt { get; private set; }
    public DateTimeOffset? EndedAt { get; private set; }
    public bool Includes(string userId) => UserLowId == userId || UserHighId == userId;
    public string Other(string userId) => UserLowId == userId ? UserHighId : UserLowId;
    public void End(string userId)
    {
        if (!Includes(userId)) throw new UnauthorizedAccessException("Only a connection participant can end it.");
        if (Status != ConnectionStatus.Active) throw new InvalidOperationException("This connection has already ended.");
        Status = ConnectionStatus.Ended;
        EndedAt = DateTimeOffset.UtcNow;
    }
}

public enum ConnectionStatus { Active, Ended }

public sealed class DirectConversation
{
    private DirectConversation() { }
    public DirectConversation(Guid connectionId) { Id = Guid.CreateVersion7(); ConnectionId = connectionId; CreatedAt = DateTimeOffset.UtcNow; }
    public Guid Id { get; private set; }
    public Guid ConnectionId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public void Close() => ClosedAt ??= DateTimeOffset.UtcNow;
}

public sealed class DirectMessage
{
    private DirectMessage() { }
    public DirectMessage(Guid conversationId, string senderUserId, string body)
    {
        var text = body?.Trim();
        if (conversationId == Guid.Empty) throw new ArgumentException("A conversation is required.", nameof(conversationId));
        if (string.IsNullOrWhiteSpace(senderUserId)) throw new ArgumentException("A sender is required.", nameof(senderUserId));
        if (string.IsNullOrWhiteSpace(text) || text.Length > 1000) throw new ArgumentException("Messages must contain 1–1000 characters.", nameof(body));
        Id = 0;
        ConversationId = conversationId;
        SenderUserId = senderUserId;
        Body = text;
        CreatedAt = DateTimeOffset.UtcNow;
    }
    public long Id { get; private set; }
    public Guid ConversationId { get; private set; }
    public string SenderUserId { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
}
