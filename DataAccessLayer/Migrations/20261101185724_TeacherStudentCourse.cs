using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccessLayer.Migrations
{
    /// <inheritdoc />
    public partial class TeacherStudentCourse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TeacherStudents_TeacherId_StudentId",
                table: "TeacherStudents");

            migrationBuilder.AddColumn<int>(
                name: "CourseId",
                table: "TeacherStudents",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TeacherStudents_CourseId",
                table: "TeacherStudents",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_TeacherStudents_TeacherId_StudentId_CourseId",
                table: "TeacherStudents",
                columns: new[] { "TeacherId", "StudentId", "CourseId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_TeacherStudents_Courses_CourseId",
                table: "TeacherStudents",
                column: "CourseId",
                principalTable: "Courses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TeacherStudents_Courses_CourseId",
                table: "TeacherStudents");

            migrationBuilder.DropIndex(
                name: "IX_TeacherStudents_CourseId",
                table: "TeacherStudents");

            migrationBuilder.DropIndex(
                name: "IX_TeacherStudents_TeacherId_StudentId_CourseId",
                table: "TeacherStudents");

            migrationBuilder.DropColumn(
                name: "CourseId",
                table: "TeacherStudents");

            migrationBuilder.CreateIndex(
                name: "IX_TeacherStudents_TeacherId_StudentId",
                table: "TeacherStudents",
                columns: new[] { "TeacherId", "StudentId" },
                unique: true);
        }
    }
}
