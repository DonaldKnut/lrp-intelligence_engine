using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lrp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "agencies",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    code = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    name = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    isActive = table.Column<bool>(type: "bit", nullable: false),
                    createdAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    updatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_agencies", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "analytics_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    kind = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    modelName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    modelVersion = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    parametersJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    resultSummaryJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    periodStart = table.Column<DateTime>(type: "datetime2", nullable: true),
                    periodEnd = table.Column<DateTime>(type: "datetime2", nullable: true),
                    createdAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    completedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_analytics_runs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "audit_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    actorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    action = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    resourceType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    resourceId = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    ipAddress = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    userAgent = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    metadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    createdAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "data_freshness",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    datasetKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    sourceKind = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    sourceLabel = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    asOf = table.Column<DateTime>(type: "datetime2", nullable: false),
                    notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    createdAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    updatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_data_freshness", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "ebs_sync_checkpoints",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    adapterName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    cursorUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    lastRecords = table.Column<int>(type: "int", nullable: false),
                    updatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ebs_sync_checkpoints", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "geographic_units",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    name = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    level = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    parentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    isActive = table.Column<bool>(type: "bit", nullable: false),
                    createdAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    updatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_geographic_units", x => x.id);
                    table.ForeignKey(
                        name: "FK_geographic_units_geographic_units_parentId",
                        column: x => x.parentId,
                        principalTable: "geographic_units",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "phone_verifications",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    userId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    phoneE164 = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    codeHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    expiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    attemptCount = table.Column<int>(type: "int", nullable: false),
                    maxAttempts = table.Column<int>(type: "int", nullable: false),
                    lastSentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    sendCount = table.Column<int>(type: "int", nullable: false),
                    consumed = table.Column<bool>(type: "bit", nullable: false),
                    purpose = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    createdAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_phone_verifications", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "refresh_tokens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    userId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    tokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    expiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    revokedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    replacedByTokenId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    userAgent = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    ipAddress = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    createdAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_refresh_tokens", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "whatsapp_webhook_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    idempotencyKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    eventType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    fromPhoneE164 = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    payloadSummaryJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    createdAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    processedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_whatsapp_webhook_events", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    phoneE164 = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    firstName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    lastName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    email = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    passwordHash = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    role = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    agencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    whatsappPhoneE164 = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    whatsappLinkedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    phoneVerifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    lastLoginAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    createdAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    updatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                    table.ForeignKey(
                        name: "FK_users_agencies_agencyId",
                        column: x => x.agencyId,
                        principalTable: "agencies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "revenue_collections",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    agencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    geographicUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    collectedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    externalRef = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    sourceKind = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    createdAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_revenue_collections", x => x.id);
                    table.ForeignKey(
                        name: "FK_revenue_collections_geographic_units_geographicUnitId",
                        column: x => x.geographicUnitId,
                        principalTable: "geographic_units",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "paye_profiles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    profileId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    userId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    issuerMode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    externalIssuerRef = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    immutable = table.Column<bool>(type: "bit", nullable: false),
                    issuedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_paye_profiles", x => x.id);
                    table.ForeignKey(
                        name: "FK_paye_profiles_users_userId",
                        column: x => x.userId,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_geo_permissions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    userId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    geographicUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    includeDescendants = table.Column<bool>(type: "bit", nullable: false),
                    createdAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_geo_permissions", x => x.id);
                    table.ForeignKey(
                        name: "FK_user_geo_permissions_geographic_units_geographicUnitId",
                        column: x => x.geographicUnitId,
                        principalTable: "geographic_units",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_user_geo_permissions_users_userId",
                        column: x => x.userId,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_agencies_code",
                table: "agencies",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_analytics_runs_kind",
                table: "analytics_runs",
                column: "kind");

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_action",
                table: "audit_logs",
                column: "action");

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_actorUserId",
                table: "audit_logs",
                column: "actorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_data_freshness_datasetKey",
                table: "data_freshness",
                column: "datasetKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ebs_sync_checkpoints_adapterName",
                table: "ebs_sync_checkpoints",
                column: "adapterName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_geographic_units_code",
                table: "geographic_units",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_geographic_units_parentId",
                table: "geographic_units",
                column: "parentId");

            migrationBuilder.CreateIndex(
                name: "IX_paye_profiles_profileId",
                table: "paye_profiles",
                column: "profileId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_paye_profiles_userId",
                table: "paye_profiles",
                column: "userId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_phone_verifications_userId",
                table: "phone_verifications",
                column: "userId");

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_tokenHash",
                table: "refresh_tokens",
                column: "tokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_userId",
                table: "refresh_tokens",
                column: "userId");

            migrationBuilder.CreateIndex(
                name: "IX_revenue_collections_agencyId",
                table: "revenue_collections",
                column: "agencyId");

            migrationBuilder.CreateIndex(
                name: "IX_revenue_collections_collectedAt",
                table: "revenue_collections",
                column: "collectedAt");

            migrationBuilder.CreateIndex(
                name: "IX_revenue_collections_externalRef",
                table: "revenue_collections",
                column: "externalRef",
                unique: true,
                filter: "[externalRef] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_revenue_collections_geographicUnitId",
                table: "revenue_collections",
                column: "geographicUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_user_geo_permissions_geographicUnitId",
                table: "user_geo_permissions",
                column: "geographicUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_user_geo_permissions_userId_geographicUnitId",
                table: "user_geo_permissions",
                columns: new[] { "userId", "geographicUnitId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_users_agencyId",
                table: "users",
                column: "agencyId");

            migrationBuilder.CreateIndex(
                name: "IX_users_phoneE164",
                table: "users",
                column: "phoneE164",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_whatsapp_webhook_events_idempotencyKey",
                table: "whatsapp_webhook_events",
                column: "idempotencyKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "analytics_runs");

            migrationBuilder.DropTable(
                name: "audit_logs");

            migrationBuilder.DropTable(
                name: "data_freshness");

            migrationBuilder.DropTable(
                name: "ebs_sync_checkpoints");

            migrationBuilder.DropTable(
                name: "paye_profiles");

            migrationBuilder.DropTable(
                name: "phone_verifications");

            migrationBuilder.DropTable(
                name: "refresh_tokens");

            migrationBuilder.DropTable(
                name: "revenue_collections");

            migrationBuilder.DropTable(
                name: "user_geo_permissions");

            migrationBuilder.DropTable(
                name: "whatsapp_webhook_events");

            migrationBuilder.DropTable(
                name: "geographic_units");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropTable(
                name: "agencies");
        }
    }
}
