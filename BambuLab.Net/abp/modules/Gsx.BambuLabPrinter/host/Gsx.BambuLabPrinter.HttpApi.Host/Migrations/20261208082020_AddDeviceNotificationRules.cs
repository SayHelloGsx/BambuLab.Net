using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gsx.BambuLabPrinter.Migrations
{
    /// <inheritdoc />
    public partial class AddDeviceNotificationRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BambuLabPrinterDeviceNotificationRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    TriggerState = table.Column<int>(type: "integer", nullable: false),
                    ProviderName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    CustomTemplate = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ParametersJson = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BambuLabPrinterDeviceNotificationRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BambuLabPrinterDeviceNotificationRules_BambuLabPrinterDevic~",
                        column: x => x.DeviceId,
                        principalTable: "BambuLabPrinterDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BambuLabPrinterDeviceNotificationRules_DeviceId_TriggerStat~",
                table: "BambuLabPrinterDeviceNotificationRules",
                columns: new[] { "DeviceId", "TriggerState", "ProviderName" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BambuLabPrinterDeviceNotificationRules");
        }
    }
}
