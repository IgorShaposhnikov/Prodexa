using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Prodexa.Persistence.Migrations
{
    /// <summary>
    /// Adds the industry-independent object, relationship and parameter model.
    /// </summary>
    public partial class AddProductionObjects : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "object_types",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_object_types", item => item.Id);
                });

            migrationBuilder.CreateTable(
                name: "relation_types",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_relation_types", item => item.Id);
                });

            migrationBuilder.CreateTable(
                name: "parameter_definitions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ValueKind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    UnitId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_parameter_definitions", item => item.Id);
                    table.UniqueConstraint("AK_parameter_definitions_Id_ValueKind", item => new { item.Id, item.ValueKind });
                    table.CheckConstraint("ck_parameter_definitions_kind", "\"ValueKind\" IN ('Number', 'Text', 'Boolean', 'DateTime')");
                    table.CheckConstraint("ck_parameter_definitions_unit", "\"UnitId\" IS NULL OR \"ValueKind\" = 'Number'");
                });

            migrationBuilder.CreateTable(
                name: "production_objects",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TypeId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    EquipmentId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    MaterialLotId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_production_objects", item => item.Id);
                    table.ForeignKey(
                        name: "FK_production_objects_object_types_TypeId",
                        column: item => item.TypeId,
                        principalTable: "object_types",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_production_objects_equipment_EquipmentId",
                        column: item => item.EquipmentId,
                        principalTable: "equipment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_production_objects_material_lots_MaterialLotId",
                        column: item => item.MaterialLotId,
                        principalTable: "material_lots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.CheckConstraint("ck_production_objects_reference", "num_nonnulls(\"EquipmentId\", \"MaterialLotId\") <= 1");
                });

            migrationBuilder.CreateTable(
                name: "object_relations",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    RelationTypeId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    FromObjectId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ToObjectId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_object_relations", item => item.Id);
                    table.UniqueConstraint("AK_object_relations_Id_FromObjectId", item => new { item.Id, item.FromObjectId });
                    table.ForeignKey(
                        name: "FK_object_relations_relation_types_RelationTypeId",
                        column: item => item.RelationTypeId,
                        principalTable: "relation_types",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_object_relations_production_objects_FromObjectId",
                        column: item => item.FromObjectId,
                        principalTable: "production_objects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_object_relations_production_objects_ToObjectId",
                        column: item => item.ToObjectId,
                        principalTable: "production_objects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "object_parameters",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ObjectId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ParameterId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ValueKind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ObservedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RelationId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    NumberValue = table.Column<decimal>(type: "numeric", nullable: true),
                    TextValue = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    BooleanValue = table.Column<bool>(type: "boolean", nullable: true),
                    DateTimeValue = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_object_parameters", item => item.Id);
                    table.ForeignKey(
                        name: "FK_object_parameters_production_objects_ObjectId",
                        column: item => item.ObjectId,
                        principalTable: "production_objects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_object_parameters_parameter_definitions_ParameterId_ValueKind",
                        columns: item => new { item.ParameterId, item.ValueKind },
                        principalTable: "parameter_definitions",
                        principalColumns: new[] { "Id", "ValueKind" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_object_parameters_object_relations_RelationId_ObjectId",
                        columns: item => new { item.RelationId, item.ObjectId },
                        principalTable: "object_relations",
                        principalColumns: new[] { "Id", "FromObjectId" },
                        onDelete: ReferentialAction.Restrict);
                    table.CheckConstraint("ck_object_parameters_value", "num_nonnulls(\"NumberValue\", \"TextValue\", \"BooleanValue\", \"DateTimeValue\") = 1 AND ((\"ValueKind\" = 'Number' AND \"NumberValue\" IS NOT NULL) OR (\"ValueKind\" = 'Text' AND \"TextValue\" IS NOT NULL) OR (\"ValueKind\" = 'Boolean' AND \"BooleanValue\" IS NOT NULL) OR (\"ValueKind\" = 'DateTime' AND \"DateTimeValue\" IS NOT NULL))");
                });

            migrationBuilder.CreateIndex(
                name: "IX_production_objects_TypeId",
                table: "production_objects",
                column: "TypeId");

            migrationBuilder.CreateIndex(
                name: "IX_production_objects_EquipmentId",
                table: "production_objects",
                column: "EquipmentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_production_objects_MaterialLotId",
                table: "production_objects",
                column: "MaterialLotId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_object_relations_RelationTypeId",
                table: "object_relations",
                column: "RelationTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_object_relations_ToObjectId",
                table: "object_relations",
                column: "ToObjectId");

            migrationBuilder.CreateIndex(
                name: "IX_object_relations_FromObjectId_RelationTypeId_ToObjectId",
                table: "object_relations",
                columns: new[] { "FromObjectId", "RelationTypeId", "ToObjectId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_object_parameters_ObjectId_ParameterId_ObservedAt",
                table: "object_parameters",
                columns: new[] { "ObjectId", "ParameterId", "ObservedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_object_parameters_ParameterId_ValueKind",
                table: "object_parameters",
                columns: new[] { "ParameterId", "ValueKind" });

            migrationBuilder.CreateIndex(
                name: "IX_object_parameters_RelationId_ObjectId",
                table: "object_parameters",
                columns: new[] { "RelationId", "ObjectId" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "object_parameters");
            migrationBuilder.DropTable(name: "object_relations");
            migrationBuilder.DropTable(name: "production_objects");
            migrationBuilder.DropTable(name: "parameter_definitions");
            migrationBuilder.DropTable(name: "relation_types");
            migrationBuilder.DropTable(name: "object_types");
        }
    }
}
