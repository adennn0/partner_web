using Partner.Domain.Accounts;
using Xunit;

namespace Partner.Domain.Tests;

public sealed class MatchingDetailsTests
{
    [Theory]
    [InlineData(MatchLevel.Beginner, MatchLevel.Advanced, DesiredLevel.MoreExperienced, true)]
    [InlineData(MatchLevel.Advanced, MatchLevel.Beginner, DesiredLevel.LessExperienced, true)]
    [InlineData(MatchLevel.Intermediate, MatchLevel.Intermediate, DesiredLevel.Peer, true)]
    [InlineData(MatchLevel.Unspecified, MatchLevel.Advanced, DesiredLevel.MoreExperienced, false)]
    [InlineData(MatchLevel.Beginner, MatchLevel.Advanced, DesiredLevel.Any, false)]
    public void LevelPreferenceIsExplicit(MatchLevel mine, MatchLevel other, DesiredLevel desired, bool expected) =>
        Assert.Equal(expected, MatchScoring.LevelFits(mine, other, desired));

    [Fact]
    public void AvailabilityAccountsForTimeZonesAndDays()
    {
        var monday = new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero);
        Assert.True(WeeklyAvailability.Overlaps(new(1, 9, 11), "Europe/Istanbul",
            new(1, 6, 8), "UTC", monday));
        Assert.False(WeeklyAvailability.Overlaps(new(1, 9, 11), "Europe/Istanbul",
            new(2, 6, 8), "UTC", monday));
        Assert.False(WeeklyAvailability.Overlaps(new(1, 9, 11), "Invalid/Zone",
            new(1, 6, 8), "UTC", monday));
    }

    [Fact]
    public void InvalidWindowIsRejected()
    {
        var preference = new MatchPreference("member");
        Assert.Throws<ArgumentException>(() => preference.UpdateMatchingDetails(
            MatchLevel.Beginner, DesiredLevel.Peer, new(1, 17, 9)));
    }
}
