using Microsoft.EntityFrameworkCore.Migrations;

namespace Prodexa.Persistence.Migrations;

/// <summary>
/// Preserves the rules used by each import even when a reusable profile is edited.
/// </summary>
public partial class AddMappingExecutionSnapshot : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "MappingDefinitionJson",
            table: "csv_import_runs",
            type: "jsonb",
            nullable: true);

        // Profiles were immutable before this migration.
        migrationBuilder.Sql("""
            UPDATE csv_import_runs AS run
            SET "MappingDefinitionJson" = profile."DefinitionJson"::jsonb
            FROM csv_mapping_profiles AS profile
            WHERE run."MappingId" = profile."Id"
                AND run."SourceSystem" = profile."SourceSystem"
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "MappingDefinitionJson", table: "csv_import_runs");
    }
}
