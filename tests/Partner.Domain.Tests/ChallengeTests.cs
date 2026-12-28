using Partner.Domain.Challenges;
using Xunit;

namespace Partner.Domain.Tests;

public sealed class ChallengeTests
{
    [Fact]
    public void LifecycleUsesTimeAndCancellationIsTerminal()
    {
        var start = DateTimeOffset.UtcNow;
        var end = start.AddHours(1);
        var challenge = new Challenge("owner", "Reading", null, null, 10, "pages",
            ChallengeType.Private, start, end, "UTC", false, ChallengeVisibility.ParticipantsOnly, capacity: 2);
        Assert.Equal(ChallengeStatus.Scheduled, challenge.StatusAt(start.AddTicks(-1)));
        Assert.Equal(ChallengeStatus.Active, challenge.StatusAt(start));
        Assert.Equal(ChallengeStatus.Completed, challenge.StatusAt(end));
        Assert.Throws<InvalidOperationException>(() => challenge.Cancel(end));
        challenge.Cancel(start);
        challenge.Cancel(end);
        Assert.Equal(ChallengeStatus.Cancelled, challenge.StatusAt(end));
    }

    [Fact]
    public void LateJoinUsesAcceptanceTime()
    {
        var start = DateTimeOffset.UtcNow;
        var end = start.AddDays(2);
        var member = new ChallengeParticipant(Guid.NewGuid(), "member");
        member.Accept(start.AddHours(1), start, end, true);
        Assert.Equal(start.AddHours(1), member.ParticipationStartsAt);
        Assert.Equal(end, member.ParticipationEndsAt);
    }

    [Fact]
    public void LateJoinIsRejectedWhenNotAllowed()
    {
        var start = DateTimeOffset.UtcNow;
        var member = new ChallengeParticipant(Guid.NewGuid(), "member");
        Assert.Throws<InvalidOperationException>(() => member.Accept(start, start, start.AddDays(1), false));
    }

    [Fact]
    public void AwardRequiresParticipant() =>
        Assert.Throws<ArgumentException>(() => new ChallengeAward(Guid.Empty, DateTimeOffset.UtcNow));
}
