using Microsoft.EntityFrameworkCore;
using Partner.Infrastructure.Persistence;

namespace Partner.Api.Focus;

/// <summary>
/// Applies the development retention baseline for Focus Room content.
/// Report evidence is kept until the report has been reviewed and its retention window expires.
/// </summary>
public sealed class FocusRoomRetentionService(
    IServiceScopeFactory scopeFactory,
    ILogger<FocusRoomRetentionService> logger) : BackgroundService
{
    private static readonly TimeSpan RunInterval = TimeSpan.FromHours(24);
    private static readonly TimeSpan MessageRetention = TimeSpan.FromDays(90);
    private static readonly TimeSpan ReviewedReportRetention = TimeSpan.FromDays(365);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(RunInterval, stoppingToken);
                await PurgeExpiredAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Focus Room retention cycle failed.");
                await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
            }
        }
    }

    private async Task PurgeExpiredAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PartnerDbContext>();
        var now = DateTimeOffset.UtcNow;
        var reportCutoff = now.Subtract(ReviewedReportRetention);
        var messageCutoff = now.Subtract(MessageRetention);

        // Keep unresolved reports and their referenced messages as long as review is pending.
        var reportsDeleted = await db.FocusRoomReports
            .Where(x => x.ReviewedAt != null && x.ReviewedAt < reportCutoff)
            .ExecuteDeleteAsync(cancellationToken);

        // A message under an active or recently reviewed report remains available as evidence.
        var messagesDeleted = await db.FocusRoomMessages
            .Where(x => x.CreatedAt < messageCutoff &&
                !db.FocusRoomReports.Any(report => report.TargetMessageId == x.Id))
            .ExecuteDeleteAsync(cancellationToken);

        if (reportsDeleted > 0 || messagesDeleted > 0)
            logger.LogInformation("Focus Room retention removed {ReportCount} reviewed reports and {MessageCount} unreported messages.", reportsDeleted, messagesDeleted);
    }
}
