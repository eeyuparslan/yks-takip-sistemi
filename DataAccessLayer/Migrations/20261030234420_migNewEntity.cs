using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccessLayer.Migrations
{
    /// <inheritdoc />
    public partial class migNewEntity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "HomeworkAssignmentId",
                table: "QuestionEntries",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuestionEntries_HomeworkAssignmentId",
                table: "QuestionEntries",
                column: "HomeworkAssignmentId",
                unique: true,
                filter: "[HomeworkAssignmentId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_QuestionEntries_HomeworkAssignments_HomeworkAssignmentId",
                table: "QuestionEntries",
                column: "HomeworkAssignmentId",
                principalTable: "HomeworkAssignments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_QuestionEntries_HomeworkAssignments_HomeworkAssignmentId",
                table: "QuestionEntries");

            migrationBuilder.DropIndex(
                name: "IX_QuestionEntries_HomeworkAssignmentId",
                table: "QuestionEntries");

            migrationBuilder.DropColumn(
                name: "HomeworkAssignmentId",
                table: "QuestionEntries");
        }
    }
}
