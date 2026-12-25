using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gsx.BambuLabPrinter.Migrations;

/// <inheritdoc />
public partial class _20261225061742_AddNotificationRuleScheduleCronAndTimeZonePostgreSql : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ActiveScheduleCron",
            table: "BambuLabPrinterDeviceNotificationRules",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TimeZoneId",
            table: "BambuLabPrinterDeviceNotificationRules",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ActiveScheduleCron",
            table: "BambuLabPrinterDeviceNotificationRules");

        migrationBuilder.DropColumn(
            name: "TimeZoneId",
            table: "BambuLabPrinterDeviceNotificationRules");
    }
}
