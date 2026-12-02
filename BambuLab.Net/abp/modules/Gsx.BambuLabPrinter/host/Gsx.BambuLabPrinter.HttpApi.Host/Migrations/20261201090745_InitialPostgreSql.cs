using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gsx.BambuLabPrinter.Migrations
{
    /// <inheritdoc />
    public partial class InitialPostgreSql : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BambuLabPrinterAccounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Account = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    LoginMethod = table.Column<int>(type: "integer", nullable: false),
                    EncryptedPassword = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: true),
                    EncryptedAccessToken = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: true),
                    EncryptedRefreshToken = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: true),
                    TokenExpiresAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UserName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    CloudType = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_BambuLabPrinterAccounts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BambuLabPrinterDevices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    Serial = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ModelName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ProductName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ConnectionMode = table.Column<int>(type: "integer", nullable: false),
                    IpAddress = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    EncryptedAccessCode = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    AutoConnect = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_BambuLabPrinterDevices", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BambuLabPrinterUsers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                    UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Surname = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    PhoneNumber = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BambuLabPrinterUsers", x => x.Id);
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BambuLabPrinterAccounts");

            migrationBuilder.DropTable(
                name: "BambuLabPrinterDevices");

            migrationBuilder.DropTable(
                name: "BambuLabPrinterUsers");
        }
    }
}
