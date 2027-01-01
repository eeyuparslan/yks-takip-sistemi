using DataAccessLayer;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccessLayer.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261105090000_QuestionEntryExtraFields")]
    public partial class QuestionEntryExtraFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Difficulty",
                table: "QuestionEntries",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MistakeReason",
                table: "QuestionEntries",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PageInfo",
                table: "QuestionEntries",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "Difficulty", table: "QuestionEntries");
            migrationBuilder.DropColumn(name: "MistakeReason", table: "QuestionEntries");
            migrationBuilder.DropColumn(name: "PageInfo", table: "QuestionEntries");
        }
    }
}
