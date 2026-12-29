using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinSight.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAdministrativeSecurityEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "administrative_security_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    requested_target_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    operation = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    status_code = table.Column<int>(type: "integer", nullable: false),
                    occurred_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_administrative_security_events", x => x.id);
                    table.CheckConstraint("ck_admin_security_event_finite_date", "isfinite(occurred_at_utc)");
                    table.CheckConstraint("ck_admin_security_event_operation", "operation IN (\n    'ListUsers',\n    'GetUser',\n    'LockUser',\n    'UnlockUser',\n    'RevokeSessions'\n)");
                    table.CheckConstraint("ck_admin_security_event_status", "status_code IN (400, 401, 403, 404, 409)");
                    table.CheckConstraint("ck_admin_security_event_valid_ids", "id <> '00000000-0000-0000-0000-000000000000'\nAND\n(\n    actor_user_id IS NULL\n    OR actor_user_id <>\n        '00000000-0000-0000-0000-000000000000'\n)\nAND\n(\n    requested_target_user_id IS NULL\n    OR requested_target_user_id <>\n        '00000000-0000-0000-0000-000000000000'\n)");
                });

            migrationBuilder.CreateIndex(
                name: "ix_admin_security_event_actor_date",
                table: "administrative_security_events",
                columns: new[] { "actor_user_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_admin_security_event_date",
                table: "administrative_security_events",
                column: "occurred_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_admin_security_event_target_date",
                table: "administrative_security_events",
                columns: new[] { "requested_target_user_id", "occurred_at_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "administrative_security_events");
        }
    }
}
