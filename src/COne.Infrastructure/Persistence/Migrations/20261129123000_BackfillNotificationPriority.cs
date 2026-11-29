using COne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace COne.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Data only (CT-080): AddNotificationDeliveries gave existing notifications an empty priority, which is not a valid
    /// value. The model does not change, so there is no designer file or snapshot change.
    /// </summary>
    [DbContext(typeof(AppDbContext))]
    [Migration("20261129123000_BackfillNotificationPriority")]
    public partial class BackfillNotificationPriority : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE notifications SET priority = 'Normal' WHERE priority = '';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
