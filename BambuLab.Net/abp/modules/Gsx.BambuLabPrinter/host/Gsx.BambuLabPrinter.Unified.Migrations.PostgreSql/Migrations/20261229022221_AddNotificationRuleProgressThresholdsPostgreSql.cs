using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gsx.BambuLabPrinter.Migrations;

/// <inheritdoc />
public partial class _20261229022221_AddNotificationRuleProgressThresholdsPostgreSql : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ProgressThresholds",
            table: "BambuLabPrinterDeviceNotificationRules",
            type: "character varying(512)",
            maxLength: 512,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ProgressThresholds",
            table: "BambuLabPrinterDeviceNotificationRules");
    }
}
