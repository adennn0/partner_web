using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Partner.Infrastructure.Persistence;

namespace Partner.Api.Focus;

public sealed class FocusRoomOutboxDispatcher(
    IServiceScopeFactory scopeFactory,
    IHubContext<FocusRoomHub> hub,
    ILogger<FocusRoomOutboxDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<PartnerDbContext>();
                var events = await db.FocusRoomMessageOutbox
                    .Where(x => x.PublishedAt == null && x.NextAttemptAt <= DateTimeOffset.UtcNow)
                    .OrderBy(x => x.Id).Take(100).ToListAsync(stoppingToken);
                if (events.Count == 0)
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                    continue;
                }

                foreach (var item in events)
                {
                    try
                    {
                        var activeAfter = DateTimeOffset.UtcNow.AddSeconds(-90);
                        var activeUserIds = await db.FocusRoomParticipants.AsNoTracking()
                            .Where(x => x.SessionId == item.SessionId && x.LeftAt == null && x.LastSeenAt >= activeAfter)
                            .Select(x => x.UserId).Distinct().ToArrayAsync(stoppingToken);
                        if (activeUserIds.Length > 0)
                            await hub.Clients.Users(activeUserIds).SendAsync("MessageAvailable", item.MessageId, stoppingToken);
                        item.MarkPublished();
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
                    catch (Exception exception)
                    {
                        item.MarkFailed(exception.GetType().Name);
                        logger.LogWarning(exception, "Could not publish Focus Room message event {OutboxId}.", item.Id);
                    }
                }
                await db.SaveChangesAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                logger.LogError(exception, "Focus Room outbox dispatch cycle failed.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
