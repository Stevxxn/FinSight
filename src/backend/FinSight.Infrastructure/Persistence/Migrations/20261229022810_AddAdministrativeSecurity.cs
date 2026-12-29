using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinSight.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAdministrativeSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "administrative_audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<int>(type: "integer", nullable: false),
                    source = table.Column<int>(type: "integer", nullable: false),
                    occurred_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_administrative_audit", x => x.id);
                    table.CheckConstraint("ck_administrative_audit_action", "action BETWEEN 1 AND 5");
                    table.CheckConstraint("ck_administrative_audit_actor_source", "(\n    source = 1\n    AND actor_user_id IS NULL\n)\nOR\n(\n    source = 2\n    AND actor_user_id IS NOT NULL\n)");
                    table.CheckConstraint("ck_administrative_audit_finite_date", "isfinite(occurred_at_utc)");
                    table.CheckConstraint("ck_administrative_audit_promotion_source", "action <> 1 OR source = 1");
                    table.CheckConstraint("ck_administrative_audit_reason", "length(btrim(reason)) > 0");
                    table.CheckConstraint("ck_administrative_audit_source", "source IN (1, 2)");
                    table.CheckConstraint("ck_administrative_audit_valid_ids", "id <> '00000000-0000-0000-0000-000000000000'\nAND\ntarget_user_id <> '00000000-0000-0000-0000-000000000000'\nAND\n(\n    actor_user_id IS NULL\n    OR actor_user_id <> '00000000-0000-0000-0000-000000000000'\n)");
                    table.ForeignKey(
                        name: "FK_administrative_audit_users_actor_user_id",
                        column: x => x.actor_user_id,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_administrative_audit_users_target_user_id",
                        column: x => x.target_user_id,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "administrative_locks",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    locked_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    locked_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    locked_until_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_indefinite = table.Column<bool>(type: "boolean", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_administrative_locks", x => x.user_id);
                    table.CheckConstraint("ck_administrative_locks_distinct_users", "user_id <> locked_by_user_id");
                    table.CheckConstraint("ck_administrative_locks_expiration", "(\n    is_indefinite = TRUE\n    AND locked_until_utc IS NULL\n)\nOR\n(\n    is_indefinite = FALSE\n    AND locked_until_utc IS NOT NULL\n    AND locked_until_utc > locked_at_utc\n)");
                    table.CheckConstraint("ck_administrative_locks_finite_dates", "isfinite(locked_at_utc)\nAND\n(\n    locked_until_utc IS NULL\n    OR isfinite(locked_until_utc)\n)");
                    table.CheckConstraint("ck_administrative_locks_reason", "length(btrim(reason)) > 0");
                    table.CheckConstraint("ck_administrative_locks_valid_ids", "user_id <> '00000000-0000-0000-0000-000000000000'\nAND\nlocked_by_user_id <> '00000000-0000-0000-0000-000000000000'");
                    table.ForeignKey(
                        name: "FK_administrative_locks_users_locked_by_user_id",
                        column: x => x.locked_by_user_id,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_administrative_locks_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_administrative_audit_actor_date",
                table: "administrative_audit",
                columns: new[] { "actor_user_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_administrative_audit_date",
                table: "administrative_audit",
                column: "occurred_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_administrative_audit_target_date",
                table: "administrative_audit",
                columns: new[] { "target_user_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_administrative_locks_expiration",
                table: "administrative_locks",
                column: "locked_until_utc",
                filter: "locked_until_utc IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_administrative_locks_locked_by",
                table: "administrative_locks",
                column: "locked_by_user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "administrative_audit");

            migrationBuilder.DropTable(
                name: "administrative_locks");
        }
    }
}
