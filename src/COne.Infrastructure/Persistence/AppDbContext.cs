using System.Text;
using COne.Domain.Auditing;
using COne.Domain.Bookmarks;
using COne.Domain.Communities;
using COne.Domain.Documents;
using COne.Domain.Events;
using COne.Domain.Files;
using COne.Domain.Moderation;
using COne.Domain.Notifications;
using COne.Domain.Posts;
using COne.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Community> Communities => Set<Community>();

    public DbSet<Channel> Channels => Set<Channel>();

    public DbSet<Membership> Memberships => Set<Membership>();

    public DbSet<Invitation> Invitations => Set<Invitation>();

    public DbSet<JoinRequest> JoinRequests => Set<JoinRequest>();

    public DbSet<Post> Posts => Set<Post>();

    public DbSet<PostRead> PostReads => Set<PostRead>();

    public DbSet<Attachment> Attachments => Set<Attachment>();

    public DbSet<Comment> Comments => Set<Comment>();

    public DbSet<Reaction> Reactions => Set<Reaction>();

    public DbSet<Folder> Folders => Set<Folder>();

    public DbSet<Document> Documents => Set<Document>();

    public DbSet<CalendarEvent> Events => Set<CalendarEvent>();

    public DbSet<EventException> EventExceptions => Set<EventException>();

    public DbSet<Reminder> Reminders => Set<Reminder>();

    public DbSet<Rsvp> Rsvps => Set<Rsvp>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();

    public DbSet<NotificationOptOut> NotificationOptOuts => Set<NotificationOptOut>();

    public DbSet<FileScan> FileScans => Set<FileScan>();

    public DbSet<ContentReport> ContentReports => Set<ContentReport>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Bookmark> Bookmarks => Set<Bookmark>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // TS-7.2 / CLAUDE.md: table and column names are snake_case. Tables are named in each configuration.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.Name));
            }
        }
    }

    internal static string ToSnakeCase(string name)
    {
        var builder = new StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c))
            {
                var startsWord = i > 0 && (char.IsLower(name[i - 1]) || char.IsDigit(name[i - 1])
                    || (i + 1 < name.Length && char.IsUpper(name[i - 1]) && char.IsLower(name[i + 1])));
                if (startsWord)
                {
                    builder.Append('_');
                }

                builder.Append(char.ToLowerInvariant(c));
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}
