using COne.Domain.Communities;
using COne.Domain.Posts;
using COne.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace COne.Infrastructure.Persistence.Configurations;

public sealed class PostConfiguration : IEntityTypeConfiguration<Post>
{
    public void Configure(EntityTypeBuilder<Post> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("posts");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Title).HasMaxLength(Post.MaxTitleLength);
        builder.Property(p => p.Importance).HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.CoverImageKey).HasMaxLength(Post.MaxCoverImageKeyLength);
        builder.Ignore(p => p.IsPublished);
        builder.HasQueryFilter(p => p.DeletedAt == null);

        builder.HasOne<Community>().WithMany().HasForeignKey(p => p.CommunityId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Channel>().WithMany().HasForeignKey(p => p.ChannelId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(p => p.AuthorId).OnDelete(DeleteBehavior.Restrict);

        // Feed of a channel: pinned first, newest first.
        builder.HasIndex(p => new { p.ChannelId, p.IsPinned, p.PublishAt })
            .IsDescending(false, true, true)
            .HasFilter("deleted_at IS NULL")
            .HasDatabaseName("ix_posts_channel_feed");

        // Community feed and the "important" filter (FR-27).
        builder.HasIndex(p => new { p.CommunityId, p.Importance, p.PublishAt })
            .IsDescending(false, false, true)
            .HasFilter("deleted_at IS NULL")
            .HasDatabaseName("ix_posts_community_feed");

        // Scheduler picks scheduled posts that are due (FR-21).
        builder.HasIndex(p => p.PublishAt).HasFilter("status = 'Scheduled' AND deleted_at IS NULL").HasDatabaseName("ix_posts_scheduled");
    }
}

public sealed class PostReadConfiguration : IEntityTypeConfiguration<PostRead>
{
    public void Configure(EntityTypeBuilder<PostRead> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("post_reads");
        builder.HasKey(r => r.Id);
        builder.Ignore(r => r.IsConfirmed);
        builder.HasOne<Post>().WithMany().HasForeignKey(r => r.PostId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => new { r.PostId, r.UserId }).IsUnique();
        builder.HasIndex(r => r.UserId);
    }
}

public sealed class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("attachments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.FileName).HasMaxLength(Attachment.MaxFileNameLength);
        builder.Property(a => a.ContentType).HasMaxLength(Attachment.MaxContentTypeLength);
        builder.Property(a => a.StorageKey).HasMaxLength(Attachment.MaxStorageKeyLength);
        builder.HasOne<Post>().WithMany().HasForeignKey(a => a.PostId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(a => a.PostId);
    }
}

public sealed class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
    public void Configure(EntityTypeBuilder<Comment> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("comments");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.BodyHtml).HasMaxLength(Comment.MaxBodyLength);
        builder.Ignore(c => c.IsDeleted);
        builder.HasQueryFilter(c => c.DeletedAt == null);

        builder.HasOne<Post>().WithMany().HasForeignKey(c => c.PostId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Comment>().WithMany().HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(c => c.AuthorId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => new { c.PostId, c.CreatedAt }).HasFilter("deleted_at IS NULL").HasDatabaseName("ix_comments_post_thread");
        builder.HasIndex(c => c.ParentId);
    }
}

public sealed class ReactionConfiguration : IEntityTypeConfiguration<Reaction>
{
    public void Configure(EntityTypeBuilder<Reaction> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("reactions");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.TargetType).HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Emoji).HasMaxLength(Reaction.MaxEmojiLength);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);

        // TargetId points to a post or a comment, so it has no foreign key.
        builder.HasIndex(r => new { r.TargetType, r.TargetId, r.UserId, r.Emoji }).IsUnique();
    }
}
