using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinSight.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuthenticationSessionsAndRefreshTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "auth_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_activity_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    revoked_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revocation_reason = table.Column<int>(type: "integer", nullable: true),
                    ip_address = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    user_agent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_auth_sessions", x => x.id);
                    table.CheckConstraint("ck_auth_sessions_activity", "last_activity_at_utc >= created_at_utc\nAND last_activity_at_utc < expires_at_utc");
                    table.CheckConstraint("ck_auth_sessions_expiration", "expires_at_utc =\n    created_at_utc + interval '720 hours'");
                    table.CheckConstraint("ck_auth_sessions_finite_dates", "isfinite(created_at_utc)\nAND isfinite(expires_at_utc)\nAND isfinite(last_activity_at_utc)\nAND (\n    revoked_at_utc IS NULL\n    OR isfinite(revoked_at_utc)\n)");
                    table.CheckConstraint("ck_auth_sessions_revocation", "(\n    revoked_at_utc IS NULL\n    AND revocation_reason IS NULL\n)\nOR\n(\n    revoked_at_utc IS NOT NULL\n    AND revocation_reason IS NOT NULL\n    AND revoked_at_utc >= last_activity_at_utc\n    AND revocation_reason BETWEEN 1 AND 8\n)");
                    table.ForeignKey(
                        name: "FK_auth_sessions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "refresh_tokens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    consumed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revoked_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    replaced_by_token_id = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_refresh_tokens", x => x.id);
                    table.UniqueConstraint("ak_refresh_tokens_session_id_id", x => new { x.session_id, x.id });
                    table.CheckConstraint("ck_refresh_tokens_consumption", "(\n    consumed_at_utc IS NULL\n    AND replaced_by_token_id IS NULL\n)\nOR\n(\n    consumed_at_utc IS NOT NULL\n    AND replaced_by_token_id IS NOT NULL\n    AND consumed_at_utc >= created_at_utc\n    AND consumed_at_utc < expires_at_utc\n    AND replaced_by_token_id <> id\n)");
                    table.CheckConstraint("ck_refresh_tokens_expiration", "expires_at_utc > created_at_utc\nAND expires_at_utc <=\n    created_at_utc + interval '168 hours'");
                    table.CheckConstraint("ck_refresh_tokens_finite_dates", "isfinite(created_at_utc)\nAND isfinite(expires_at_utc)\nAND (\n    consumed_at_utc IS NULL\n    OR isfinite(consumed_at_utc)\n)\nAND (\n    revoked_at_utc IS NULL\n    OR isfinite(revoked_at_utc)\n)");
                    table.CheckConstraint("ck_refresh_tokens_hash", "token_hash ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("ck_refresh_tokens_revocation", "revoked_at_utc IS NULL\nOR\n(\n    revoked_at_utc >= created_at_utc\n    AND (\n        consumed_at_utc IS NULL\n        OR revoked_at_utc >= consumed_at_utc\n    )\n)");
                    table.ForeignKey(
                        name: "FK_refresh_tokens_auth_sessions_session_id",
                        column: x => x.session_id,
                        principalTable: "auth_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_refresh_tokens_refresh_tokens_session_id_replaced_by_token_~",
                        columns: x => new { x.session_id, x.replaced_by_token_id },
                        principalTable: "refresh_tokens",
                        principalColumns: new[] { "session_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_auth_sessions_expiration",
                table: "auth_sessions",
                column: "expires_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_auth_sessions_user_expiration",
                table: "auth_sessions",
                columns: new[] { "user_id", "expires_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_refresh_tokens_expiration",
                table: "refresh_tokens",
                column: "expires_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_refresh_tokens_session_expiration",
                table: "refresh_tokens",
                columns: new[] { "session_id", "expires_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_session_id_replaced_by_token_id",
                table: "refresh_tokens",
                columns: new[] { "session_id", "replaced_by_token_id" });

            migrationBuilder.CreateIndex(
                name: "ux_refresh_tokens_hash",
                table: "refresh_tokens",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_refresh_tokens_replacement",
                table: "refresh_tokens",
                column: "replaced_by_token_id",
                unique: true,
                filter: "replaced_by_token_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "refresh_tokens");

            migrationBuilder.DropTable(
                name: "auth_sessions");
        }
    }
}
