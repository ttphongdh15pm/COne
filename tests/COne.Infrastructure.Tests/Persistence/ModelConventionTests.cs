using System.Text.RegularExpressions;
using COne.Domain.Common;
using COne.Domain.Communities;
using COne.Domain.Events;
using COne.Domain.Notifications;
using COne.Domain.Posts;
using COne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace COne.Infrastructure.Tests.Persistence;

/// <summary>Checks the EF model against TS-7.2 without a database.</summary>
public sealed partial class ModelConventionTests
{
    private static readonly IModel Model = BuildModel();

    [Fact]
    public void Tables_and_columns_are_snake_case()
    {
        var offenders = Model.GetEntityTypes()
            .SelectMany(e => e.GetProperties().Select(p => $"{e.GetTableName()}.{p.GetColumnName()}"))
            .Where(name => !SnakeCase().IsMatch(name))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Fact]
    public void Timestamps_use_datetimeoffset_not_datetime()
    {
        var offenders = Model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Where(p => (Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType) == typeof(DateTime))
            .Select(p => $"{p.DeclaringType.Name}.{p.Name}")
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Fact]
    public void Timestamps_are_stored_as_timestamptz()
    {
        var timestamps = Model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Where(p => (Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType) == typeof(DateTimeOffset))
            .ToList();

        timestamps.ShouldNotBeEmpty();
        timestamps.ShouldAllBe(p => p.GetColumnType() == "timestamp with time zone");
    }

    [Fact]
    public void Soft_deletable_entities_are_exactly_post_document_event_comment()
    {
        var softDeletable = typeof(ISoftDeletable).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ISoftDeletable).IsAssignableFrom(t))
            .Select(t => t.Name)
            .Order()
            .ToList();

        softDeletable.ShouldBe(new[] { "CalendarEvent", "Comment", "Document", "Post" });

        foreach (var name in softDeletable)
        {
            var entity = Model.GetEntityTypes().Single(e => e.ClrType.Name == name);
            entity.GetProperties().ShouldContain(p => p.GetColumnName() == "deleted_at");
        }
    }

    [Theory]
    [InlineData(typeof(Post), "channel_id", "is_pinned", "publish_at")]
    [InlineData(typeof(Post), "community_id", "importance", "publish_at")]
    [InlineData(typeof(CalendarEvent), "community_id", "starts_at")]
    [InlineData(typeof(Membership), "community_id", "user_id")]
    [InlineData(typeof(Membership), "user_id")]
    [InlineData(typeof(Notification), "user_id", "created_at")]
    public void Index_exists_for_main_queries(Type entity, params string[] columns)
    {
        var entityType = Model.FindEntityType(entity);
        entityType.ShouldNotBeNull();
        var indexes = entityType.GetIndexes().Select(i => i.Properties.Select(p => p.GetColumnName()).ToArray());

        indexes.ShouldContain(i => i.SequenceEqual(columns));
    }

    [Fact]
    public void Membership_is_unique_per_user_and_community()
    {
        var entityType = Model.FindEntityType(typeof(Membership));
        entityType.ShouldNotBeNull();
        var index = entityType.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual(new[] { "CommunityId", "UserId" }));

        index.IsUnique.ShouldBeTrue();
    }

    [Theory]
    [InlineData("Id", "id")]
    [InlineData("ExternalId", "external_id")]
    [InlineData("TimeZoneId", "time_zone_id")]
    [InlineData("MembersCanPost", "members_can_post")]
    [InlineData("IpAddress", "ip_address")]
    [InlineData("HTMLBody", "html_body")]
    public void ToSnakeCase_converts_pascal_case(string input, string expected)
    {
        AppDbContext.ToSnakeCase(input).ShouldBe(expected);
    }

    private static IModel BuildModel()
    {
        using var context = new AppDbContextFactory().CreateDbContext([]);
        return context.GetService<IDesignTimeModel>().Model;
    }

    [GeneratedRegex("^[a-z][a-z0-9_]*\\.[a-z][a-z0-9_]*$")]
    private static partial Regex SnakeCase();
}
