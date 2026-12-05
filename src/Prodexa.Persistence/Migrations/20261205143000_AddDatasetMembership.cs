using Microsoft.EntityFrameworkCore.Migrations;

namespace Prodexa.Persistence.Migrations;

/// <summary>
/// Adds explicit dataset membership without guessing the provenance of legacy records.
/// </summary>
public partial class AddDatasetMembership : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "dataset_memberships",
            columns: table => new
            {
                SourceSystem = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                DatasetId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                RecordType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                SourceRecordId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                SourceRevision = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_dataset_memberships", item => new { item.SourceSystem, item.DatasetId, item.RecordType, item.SourceRecordId, item.SourceRevision });
                table.ForeignKey(
                    name: "FK_dataset_memberships_source_records_revision",
                    columns: item => new { item.SourceSystem, item.RecordType, item.SourceRecordId, item.SourceRevision },
                    principalTable: "source_records",
                    principalColumns: new[] { "SourceSystem", "RecordType", "SourceRecordId", "SourceRevision" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_dataset_memberships_source_revision",
            table: "dataset_memberships",
            columns: new[] { "SourceSystem", "RecordType", "SourceRecordId", "SourceRevision" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "dataset_memberships");
    }
}
