using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gsx.BambuLabPrinter.Migrations;

/// <inheritdoc />
public partial class _20261210065054_AddMiHomeModule : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MiHomeAccounts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                XiaomiUserId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                CUserId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                DisplayName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                LoginMethod = table.Column<int>(type: "integer", nullable: false),
                DeviceId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                EncryptedServiceToken = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: false),
                EncryptedSsecurity = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: false),
                EncryptedPassToken = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: true),
                TokenExpiresAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MiHomeAccounts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "MiHomeSpeakers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                Did = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Model = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                TtsSiid = table.Column<int>(type: "integer", nullable: false),
                TtsAiid = table.Column<int>(type: "integer", nullable: false),
                IsOnline = table.Column<bool>(type: "boolean", nullable: false),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MiHomeSpeakers", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_MiHomeAccounts_TenantId_OwnerId",
            table: "MiHomeAccounts",
            columns: new[] { "TenantId", "OwnerId" });

        migrationBuilder.CreateIndex(
            name: "IX_MiHomeAccounts_TenantId_OwnerId_XiaomiUserId_IsDeleted",
            table: "MiHomeAccounts",
            columns: new[] { "TenantId", "OwnerId", "XiaomiUserId", "IsDeleted" });

        migrationBuilder.CreateIndex(
            name: "IX_MiHomeSpeakers_TenantId_AccountId",
            table: "MiHomeSpeakers",
            columns: new[] { "TenantId", "AccountId" });

        migrationBuilder.CreateIndex(
            name: "IX_MiHomeSpeakers_TenantId_OwnerId_Did_IsDeleted",
            table: "MiHomeSpeakers",
            columns: new[] { "TenantId", "OwnerId", "Did", "IsDeleted" });

        migrationBuilder.CreateIndex(
            name: "IX_MiHomeSpeakers_TenantId_OwnerId_IsEnabled",
            table: "MiHomeSpeakers",
            columns: new[] { "TenantId", "OwnerId", "IsEnabled" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "MiHomeAccounts");

        migrationBuilder.DropTable(
            name: "MiHomeSpeakers");
    }
}
