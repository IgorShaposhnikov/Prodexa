using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Prodexa.Persistence.Migrations
{
    /// <summary>
    /// Adds explicit external identities without modifying canonical object identifiers.
    /// </summary>
    public partial class AddObjectAliases : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "object_aliases",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SourceSystem = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ExternalId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ObjectId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_object_aliases", item => item.Id);
                    table.ForeignKey(
                        name: "FK_object_aliases_production_objects_ObjectId",
                        column: item => item.ObjectId,
                        principalTable: "production_objects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_object_aliases_ObjectId",
                table: "object_aliases",
                column: "ObjectId");

            migrationBuilder.CreateIndex(
                name: "IX_object_aliases_SourceSystem_ExternalId",
                table: "object_aliases",
                columns: new[] { "SourceSystem", "ExternalId" },
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "object_aliases");
        }
    }
}
