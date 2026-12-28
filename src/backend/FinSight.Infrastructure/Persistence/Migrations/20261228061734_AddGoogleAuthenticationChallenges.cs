using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinSight.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGoogleAuthenticationChallenges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "google_auth_challenges",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nonce_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    browser_binding_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_google_auth_challenges", x => x.id);
                    table.CheckConstraint("ck_google_challenges_binding_hash", "browser_binding_hash ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("ck_google_challenges_expiration", "isfinite(created_at_utc)\nAND isfinite(expires_at_utc)\nAND expires_at_utc =\n    created_at_utc + interval '5 minutes'");
                    table.CheckConstraint("ck_google_challenges_nonce_hash", "nonce_hash ~ '^[0-9a-f]{64}$'");
                });

            migrationBuilder.CreateIndex(
                name: "ix_google_challenges_expiration",
                table: "google_auth_challenges",
                column: "expires_at_utc");

            migrationBuilder.CreateIndex(
                name: "ux_google_challenges_nonce_hash",
                table: "google_auth_challenges",
                column: "nonce_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "google_auth_challenges");
        }
    }
}
