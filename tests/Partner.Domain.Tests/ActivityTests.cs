using Partner.Domain.Activities;
using Xunit;

namespace Partner.Domain.Tests;

public sealed class ActivityTests
{
    private static CreateValues Values(ActivityFormat format = ActivityFormat.Online) =>
        new("owner", "  Morning run  ", "  Easy pace  ", "fitness.running", format,
            DateTimeOffset.UtcNow.AddDays(2), DateTimeOffset.UtcNow.AddDays(2).AddHours(1), "Europe/Istanbul",
            format == ActivityFormat.InPerson ? "Ankara" : null,
            format == ActivityFormat.InPerson ? "Çankaya" : null,
            "Join details", ActivityJoinPolicy.Open, 5);

    [Fact]
    public void Create_trims_user_text_and_normalizes_instants_to_utc()
    {
        var values = Values(ActivityFormat.InPerson);
        var activity = Create(values);

        Assert.Equal("Morning run", activity.Title);
        Assert.Equal("Easy pace", activity.Description);
        Assert.Equal(TimeSpan.Zero, activity.StartsAt.Offset);
        Assert.Equal("Çankaya", activity.Area);
        Assert.Equal(ActivityStatus.Scheduled, activity.Status);
    }

    [Fact]
    public void Create_rejects_unmanaged_category_and_invalid_location_for_format()
    {
        var values = Values();
        Assert.Throws<ArgumentException>(() => new Activity(values.OwnerId, values.Title, values.Description, "unknown",
            values.Format, values.StartsAt, values.EndsAt, values.Timezone, values.City, values.Area,
            values.PrivateJoinDetails, values.JoinPolicy, values.Capacity));
        Assert.Throws<ArgumentException>(() => new Activity("owner", "Online session", null, "learning.study",
            ActivityFormat.Online, DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(1).AddHours(1),
            "UTC", "Ankara", null, null, ActivityJoinPolicy.Open, 5));
        Assert.Throws<ArgumentException>(() => new Activity("owner", "Walk", null, "fitness.walking",
            ActivityFormat.InPerson, DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(1).AddHours(1),
            "UTC", null, null, null, ActivityJoinPolicy.Open, 5));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(101)]
    public void Create_rejects_capacity_outside_host_inclusive_bounds(int capacity)
    {
        var values = Values();
        Assert.Throws<ArgumentOutOfRangeException>(() => new Activity(values.OwnerId, values.Title, values.Description,
            values.CategoryId, values.Format, values.StartsAt, values.EndsAt, values.Timezone, values.City,
            values.Area, values.PrivateJoinDetails, values.JoinPolicy, capacity));
    }

    [Fact]
    public void Update_cannot_reduce_capacity_below_current_members()
    {
        var values = Values();
        var activity = Create(values);
        Assert.Throws<ArgumentException>(() => activity.Update(values.Title, values.Description, values.CategoryId,
            values.Format, values.StartsAt, values.EndsAt, values.Timezone, values.City, values.Area,
            values.PrivateJoinDetails, values.JoinPolicy, 2, 3));
    }

    [Fact]
    public void Participation_respects_open_and_approval_policies_and_can_rejoin_after_withdrawal()
    {
        var open = Create(Values());
        var member = new ActivityParticipation(open.Id, "member", ActivityParticipationStatus.Withdrawn);
        member.Request(open);
        Assert.Equal(ActivityParticipationStatus.Accepted, member.Status);
        member.Leave();
        member.Request(open);
        Assert.Equal(ActivityParticipationStatus.Accepted, member.Status);

        var approvalValues = Values() with { JoinPolicy = ActivityJoinPolicy.Approval };
        var approval = Create(approvalValues);
        var request = new ActivityParticipation(approval.Id, "member-2", ActivityParticipationStatus.Withdrawn);
        request.Request(approval);
        Assert.Equal(ActivityParticipationStatus.Requested, request.Status);
        request.Approve();
        Assert.Equal(ActivityParticipationStatus.Accepted, request.Status);
    }

    private static Activity Create(CreateValues x) => new(x.OwnerId, x.Title, x.Description, x.CategoryId,
        x.Format, x.StartsAt, x.EndsAt, x.Timezone, x.City, x.Area, x.PrivateJoinDetails, x.JoinPolicy, x.Capacity);

    private sealed record CreateValues(string OwnerId, string Title, string? Description, string CategoryId,
        ActivityFormat Format, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Timezone,
        string? City, string? Area, string? PrivateJoinDetails, ActivityJoinPolicy JoinPolicy, int Capacity);
}
