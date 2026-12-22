using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gsx.BambuLabPrinter.Migrations;

/// <inheritdoc />
public partial class _20261221050407_AddNotificationRuleCultureNameSqlite : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CultureName",
            table: "BambuLabPrinterDeviceNotificationRules",
            type: "TEXT",
            maxLength: 32,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CultureName",
            table: "BambuLabPrinterDeviceNotificationRules");
    }
}
