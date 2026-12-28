using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Partner.Application.Accounts;
using Partner.Domain.Accounts;
using Partner.Infrastructure.Persistence;

namespace Partner.Infrastructure.Accounts;

public sealed class EfUserBlockService(PartnerDbContext db, UserManager<IdentityUser> users) : IUserBlockService
{
    public async Task<IReadOnlyList<UserBlockView>> ListAsync(string userId, CancellationToken cancellationToken)
    {
        var items = await (from block in db.UserBlocks.AsNoTracking()
            join profile in db.UserProfiles.AsNoTracking() on block.BlockedUserId equals profile.UserId into profiles
            from profile in profiles.DefaultIfEmpty()
            where block.BlockerUserId == userId
            orderby block.CreatedAt descending
            select new UserBlockView(block.BlockedUserId, profile == null ? "Partner member" : profile.DisplayName ?? "Partner member", block.CreatedAt))
            .ToListAsync(cancellationToken);
        return items;
    }

    public async Task BlockAsync(string userId, string targetUserId, CancellationToken cancellationToken)
    {
        if (userId == targetUserId) throw new ArgumentException("You cannot block yourself.");
        if (await users.FindByIdAsync(targetUserId) is null) throw new KeyNotFoundException("The account was not found.");
        if (await db.UserBlocks.AnyAsync(x => x.BlockerUserId == userId && x.BlockedUserId == targetUserId, cancellationToken)) return;
        db.UserBlocks.Add(new UserBlock(userId, targetUserId));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task UnblockAsync(string userId, string targetUserId, CancellationToken cancellationToken)
    {
        var block = await db.UserBlocks.SingleOrDefaultAsync(x => x.BlockerUserId == userId && x.BlockedUserId == targetUserId, cancellationToken);
        if (block is null) return;
        db.UserBlocks.Remove(block);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> BlocksEitherWayAsync(string firstUserId, string secondUserId, CancellationToken cancellationToken) =>
        db.UserBlocks.AnyAsync(x => (x.BlockerUserId == firstUserId && x.BlockedUserId == secondUserId) ||
            (x.BlockerUserId == secondUserId && x.BlockedUserId == firstUserId), cancellationToken);
}
