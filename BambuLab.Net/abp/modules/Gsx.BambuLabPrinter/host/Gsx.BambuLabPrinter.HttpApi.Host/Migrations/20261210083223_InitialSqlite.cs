using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gsx.BambuLabPrinter.Migrations;

/// <inheritdoc />
public partial class _20261210083223_InitialSqlite : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BambuLabPrinterAccounts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: true),
                OwnerId = table.Column<Guid>(type: "TEXT", nullable: false),
                Account = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                LoginMethod = table.Column<int>(type: "INTEGER", nullable: false),
                EncryptedPassword = table.Column<string>(type: "TEXT", maxLength: 4096, nullable: true),
                EncryptedAccessToken = table.Column<string>(type: "TEXT", maxLength: 4096, nullable: true),
                EncryptedRefreshToken = table.Column<string>(type: "TEXT", maxLength: 4096, nullable: true),
                TokenExpiresAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                UserName = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                CloudType = table.Column<int>(type: "INTEGER", nullable: false),
                ExtraProperties = table.Column<string>(type: "TEXT", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatorId = table.Column<Guid>(type: "TEXT", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "TEXT", nullable: true),
                LastModifierId = table.Column<Guid>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "TEXT", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BambuLabPrinterAccounts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BambuLabPrinterDevices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: true),
                OwnerId = table.Column<Guid>(type: "TEXT", nullable: false),
                AccountId = table.Column<Guid>(type: "TEXT", nullable: true),
                Serial = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                ModelName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                ProductName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                ConnectionMode = table.Column<int>(type: "INTEGER", nullable: false),
                IpAddress = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                EncryptedAccessCode = table.Column<string>(type: "TEXT", maxLength: 1024, nullable: true),
                IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                AutoConnect = table.Column<bool>(type: "INTEGER", nullable: false),
                ExtraProperties = table.Column<string>(type: "TEXT", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatorId = table.Column<Guid>(type: "TEXT", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "TEXT", nullable: true),
                LastModifierId = table.Column<Guid>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "TEXT", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BambuLabPrinterDevices", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BambuLabPrinterUsers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: true),
                UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                Surname = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                EmailConfirmed = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                PhoneNumber = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                ExtraProperties = table.Column<string>(type: "TEXT", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BambuLabPrinterUsers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "MiHomeAccounts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: true),
                OwnerId = table.Column<Guid>(type: "TEXT", nullable: false),
                XiaomiUserId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                CUserId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                LoginMethod = table.Column<int>(type: "INTEGER", nullable: false),
                DeviceId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                EncryptedServiceToken = table.Column<string>(type: "TEXT", maxLength: 4096, nullable: false),
                EncryptedSsecurity = table.Column<string>(type: "TEXT", maxLength: 4096, nullable: false),
                EncryptedPassToken = table.Column<string>(type: "TEXT", maxLength: 4096, nullable: true),
                TokenExpiresAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                ExtraProperties = table.Column<string>(type: "TEXT", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatorId = table.Column<Guid>(type: "TEXT", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "TEXT", nullable: true),
                LastModifierId = table.Column<Guid>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "TEXT", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MiHomeAccounts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "MiHomeSpeakers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: true),
                OwnerId = table.Column<Guid>(type: "TEXT", nullable: false),
                AccountId = table.Column<Guid>(type: "TEXT", nullable: false),
                Did = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                Model = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                TtsSiid = table.Column<int>(type: "INTEGER", nullable: false),
                TtsAiid = table.Column<int>(type: "INTEGER", nullable: false),
                IsOnline = table.Column<bool>(type: "INTEGER", nullable: false),
                IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                ExtraProperties = table.Column<string>(type: "TEXT", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatorId = table.Column<Guid>(type: "TEXT", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "TEXT", nullable: true),
                LastModifierId = table.Column<Guid>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "TEXT", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MiHomeSpeakers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BambuLabPrinterDeviceNotificationRules",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                DeviceId = table.Column<Guid>(type: "TEXT", nullable: false),
                TriggerState = table.Column<int>(type: "INTEGER", nullable: false),
                ProviderName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                CustomTemplate = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                ParametersJson = table.Column<string>(type: "TEXT", maxLength: 4096, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BambuLabPrinterDeviceNotificationRules", x => x.Id);
                table.ForeignKey(
                    name: "FK_BambuLabPrinterDeviceNotificationRules_BambuLabPrinterDevices_DeviceId",
                    column: x => x.DeviceId,
                    principalTable: "BambuLabPrinterDevices",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_BambuLabPrinterAccounts_TenantId_Account_CloudType_IsDeleted",
            table: "BambuLabPrinterAccounts",
            columns: new[] { "TenantId", "Account", "CloudType", "IsDeleted" });

        migrationBuilder.CreateIndex(
            name: "IX_BambuLabPrinterAccounts_TenantId_OwnerId",
            table: "BambuLabPrinterAccounts",
            columns: new[] { "TenantId", "OwnerId" });

        migrationBuilder.CreateIndex(
            name: "IX_BambuLabPrinterDeviceNotificationRules_DeviceId_TriggerState_ProviderName",
            table: "BambuLabPrinterDeviceNotificationRules",
            columns: new[] { "DeviceId", "TriggerState", "ProviderName" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BambuLabPrinterDevices_IsEnabled_AutoConnect",
            table: "BambuLabPrinterDevices",
            columns: new[] { "IsEnabled", "AutoConnect" });

        migrationBuilder.CreateIndex(
            name: "IX_BambuLabPrinterDevices_TenantId_AccountId",
            table: "BambuLabPrinterDevices",
            columns: new[] { "TenantId", "AccountId" });

        migrationBuilder.CreateIndex(
            name: "IX_BambuLabPrinterDevices_TenantId_OwnerId",
            table: "BambuLabPrinterDevices",
            columns: new[] { "TenantId", "OwnerId" });

        migrationBuilder.CreateIndex(
            name: "IX_BambuLabPrinterDevices_TenantId_Serial_IsDeleted",
            table: "BambuLabPrinterDevices",
            columns: new[] { "TenantId", "Serial", "IsDeleted" });

        migrationBuilder.CreateIndex(
            name: "IX_BambuLabPrinterUsers_TenantId_Email",
            table: "BambuLabPrinterUsers",
            columns: new[] { "TenantId", "Email" });

        migrationBuilder.CreateIndex(
            name: "IX_BambuLabPrinterUsers_TenantId_UserName",
            table: "BambuLabPrinterUsers",
            columns: new[] { "TenantId", "UserName" });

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
            name: "BambuLabPrinterAccounts");

        migrationBuilder.DropTable(
            name: "BambuLabPrinterDeviceNotificationRules");

        migrationBuilder.DropTable(
            name: "BambuLabPrinterUsers");

        migrationBuilder.DropTable(
            name: "MiHomeAccounts");

        migrationBuilder.DropTable(
            name: "MiHomeSpeakers");

        migrationBuilder.DropTable(
            name: "BambuLabPrinterDevices");
    }
}
