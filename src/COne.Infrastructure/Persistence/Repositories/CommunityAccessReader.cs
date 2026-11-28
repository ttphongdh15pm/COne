using COne.Application.Authorization;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class CommunityAccessReader(AppDbContext context) : ICommunityAccessReader
{
    public async Task<CommunityAccess?> GetAsync(Guid userId, Guid communityId, Guid? channelId, CancellationToken cancellationToken)
    {
        var community = await context.Communities.AsNoTracking()
            .Where(c => c.Id == communityId)
            .Select(c => new { c.Visibility })
            .FirstOrDefaultAsync(cancellationToken);
        if (community is null)
        {
            return null;
        }

        var allowsMembersToPost = false;
        if (channelId is { } id)
        {
            var channel = await context.Channels.AsNoTracking()
                .Where(c => c.Id == id && c.CommunityId == communityId)
                .Select(c => new { c.MembersCanPost })
                .FirstOrDefaultAsync(cancellationToken);
            if (channel is null)
            {
                return null;
            }

            allowsMembersToPost = channel.MembersCanPost;
        }

        var membership = await context.Memberships.AsNoTracking()
            .Where(m => m.CommunityId == communityId && m.UserId == userId)
            .Select(m => new { m.Role, m.ExpiresAt })
            .FirstOrDefaultAsync(cancellationToken);

        return new CommunityAccess(community.Visibility, membership?.Role, membership?.ExpiresAt, allowsMembersToPost);
    }
}
