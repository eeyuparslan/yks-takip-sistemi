using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccessLayer.Migrations
{
    /// <inheritdoc />
    public partial class TopicMultiClass : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Units_SchoolClasses_SchoolClassId",
                table: "Units");

            migrationBuilder.DropIndex(
                name: "IX_Units_SchoolClassId",
                table: "Units");

            migrationBuilder.DropColumn(
                name: "SchoolClassId",
                table: "Units");

            migrationBuilder.AddColumn<bool>(
                name: "RequiresApproval",
                table: "Topics",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "TopicSchoolClasses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TopicId = table.Column<int>(type: "int", nullable: false),
                    SchoolClassId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TopicSchoolClasses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TopicSchoolClasses_SchoolClasses_SchoolClassId",
                        column: x => x.SchoolClassId,
                        principalTable: "SchoolClasses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TopicSchoolClasses_Topics_TopicId",
                        column: x => x.TopicId,
                        principalTable: "Topics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TopicSchoolClasses_SchoolClassId",
                table: "TopicSchoolClasses",
                column: "SchoolClassId");

            migrationBuilder.CreateIndex(
                name: "IX_TopicSchoolClasses_TopicId_SchoolClassId",
                table: "TopicSchoolClasses",
                columns: new[] { "TopicId", "SchoolClassId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TopicSchoolClasses");

            migrationBuilder.DropColumn(
                name: "RequiresApproval",
                table: "Topics");

            migrationBuilder.AddColumn<int>(
                name: "SchoolClassId",
                table: "Units",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Units_SchoolClassId",
                table: "Units",
                column: "SchoolClassId");

            migrationBuilder.AddForeignKey(
                name: "FK_Units_SchoolClasses_SchoolClassId",
                table: "Units",
                column: "SchoolClassId",
                principalTable: "SchoolClasses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
