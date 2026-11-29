namespace COne.Application.Posts;

/// <summary>FR-21: every minute, scheduled posts whose time has come are published (CT-031, TS-10).</summary>
public sealed class PublishDuePostsJob(PostService posts)
{
    public const string RecurringJobId = "publish-due-posts";

    public Task<int> RunAsync(CancellationToken cancellationToken) => posts.PublishDueAsync(cancellationToken);
}
