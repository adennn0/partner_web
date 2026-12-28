using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Partner.Application.Activities;
using Partner.Domain.Activities;
using Partner.Infrastructure.Activities;
using Partner.Infrastructure.Persistence;
using Xunit;

namespace Partner.Integration.Tests;

public sealed class ActivityFlowTests
{
    [PostgresFact]
    public async Task Activity_creation_join_approval_capacity_and_private_details_follow_access_rules()
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!).Options;
        var owner = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"activity-{Guid.NewGuid():N}" };
        var attendee = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"activity-{Guid.NewGuid():N}" };
        var extraAttendee = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"activity-{Guid.NewGuid():N}" };
        Guid activityId = Guid.Empty;

        try
        {
            await using (var db = new PartnerDbContext(options))
            {
                db.Users.AddRange(owner, attendee, extraAttendee);
                await db.SaveChangesAsync();
                var service = new EfActivityService(db);
                var start = DateTimeOffset.UtcNow.AddDays(2);
                var created = await service.CreateAsync(owner.Id, new CreateActivityCommand(
                    "Morning run", "Easy pace", "fitness.running", ActivityFormat.InPerson, start, start.AddHours(1),
                    "UTC", "Ankara", "Çankaya", "Meet at the park entrance", ActivityJoinPolicy.Approval, 2), default);
                activityId = created.Id;
                Assert.Equal(1, created.ParticipantCount);
                Assert.Equal("Meet at the park entrance", created.PrivateJoinDetails);

                var publicCopy = await service.GetAsync(attendee.Id, activityId, default);
                Assert.Null(publicCopy.PrivateJoinDetails);
                var discovered = await service.ListAsync(extraAttendee.Id, 0, 30,
                    new ActivityListFilter("discover", "fitness.running", "inPerson", "ank", "Morning", null, null), default);
                Assert.Equal(activityId, Assert.Single(discovered.Items).Id);
                Assert.Null(discovered.Items[0].PrivateJoinDetails);
                var requested = await service.JoinAsync(attendee.Id, activityId, default);
                Assert.Equal(ActivityParticipationStatus.Requested, requested.MyStatus);
                Assert.Null(requested.PrivateJoinDetails);

                var ownerView = await service.GetAsync(owner.Id, activityId, default);
                Assert.Single(ownerView.PendingRequests);
                await service.DecideRequestAsync(owner.Id, activityId, attendee.Id, approve: true, default);
                var acceptedCopy = await service.GetAsync(attendee.Id, activityId, default);
                Assert.Equal("Meet at the park entrance", acceptedCopy.PrivateJoinDetails);
                Assert.Equal(2, acceptedCopy.ParticipantCount);

                var edited = await service.UpdateAsync(owner.Id, activityId, new UpdateActivityCommand(
                    "Morning run together", "Easy pace", "fitness.running", ActivityFormat.InPerson, start,
                    start.AddHours(1), "UTC", "Ankara", "Çankaya", "Meet by the park", ActivityJoinPolicy.Approval, 2), default);
                Assert.Equal("Morning run together", edited.Title);
                Assert.Equal("Meet by the park", edited.PrivateJoinDetails);

                await Assert.ThrowsAsync<InvalidOperationException>(() => service.JoinAsync(extraAttendee.Id, activityId, default));
                await Assert.ThrowsAsync<KeyNotFoundException>(() => service.UpdateAsync(attendee.Id, activityId,
                    new UpdateActivityCommand("Changed", null, "fitness.running", ActivityFormat.InPerson, start,
                        start.AddHours(1), "UTC", "Ankara", null, null, ActivityJoinPolicy.Open, 2), default));

                var cancelled = await service.CancelAsync(owner.Id, activityId, default);
                Assert.Equal(ActivityStatus.Cancelled, cancelled.Status);
                Assert.Null(cancelled.PrivateJoinDetails);
                Assert.Null((await service.GetAsync(attendee.Id, activityId, default)).PrivateJoinDetails);
            }
        }
        finally
        {
            await using var cleanup = new PartnerDbContext(options);
            if (activityId != Guid.Empty)
            {
                cleanup.ActivityParticipations.RemoveRange(await cleanup.ActivityParticipations.Where(x => x.ActivityId == activityId).ToListAsync());
                cleanup.Activities.RemoveRange(await cleanup.Activities.Where(x => x.Id == activityId).ToListAsync());
            }
            cleanup.Users.RemoveRange(await cleanup.Users.Where(x => x.Id == owner.Id || x.Id == attendee.Id || x.Id == extraAttendee.Id).ToListAsync());
            await cleanup.SaveChangesAsync();
        }
    }
}
