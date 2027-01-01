using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccessLayer.Migrations
{
    /// <inheritdoc />
    public partial class CourseGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExamType",
                table: "Courses",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GroupName",
                table: "Courses",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            // Mevcut dersleri adlarından sınav/gruba yerleştir (yalnızca henüz atanmamış olanlar)
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'TYT', [GroupName] = N'Türkçe' WHERE [Name] = N'TYT Türkçe' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'TYT', [GroupName] = N'Matematik' WHERE [Name] = N'TYT Matematik' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'TYT', [GroupName] = N'Matematik' WHERE [Name] = N'TYT Geometri' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'TYT', [GroupName] = N'Fen Bilimleri' WHERE [Name] = N'TYT Fizik' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'TYT', [GroupName] = N'Fen Bilimleri' WHERE [Name] = N'TYT Kimya' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'TYT', [GroupName] = N'Fen Bilimleri' WHERE [Name] = N'TYT Biyoloji' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'TYT', [GroupName] = N'Sosyal Bilimler' WHERE [Name] = N'TYT Tarih' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'TYT', [GroupName] = N'Sosyal Bilimler' WHERE [Name] = N'TYT Coğrafya' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'TYT', [GroupName] = N'Sosyal Bilimler' WHERE [Name] = N'TYT Felsefe' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'AYT', [GroupName] = N'Matematik' WHERE [Name] = N'AYT Matematik' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'AYT', [GroupName] = N'Matematik' WHERE [Name] = N'AYT Geometri' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'AYT', [GroupName] = N'Fen Bilimleri' WHERE [Name] = N'AYT Fizik' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'AYT', [GroupName] = N'Fen Bilimleri' WHERE [Name] = N'AYT Kimya' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'AYT', [GroupName] = N'Fen Bilimleri' WHERE [Name] = N'AYT Biyoloji' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'AYT', [GroupName] = N'Sosyal Bilimler' WHERE [Name] = N'AYT Edebiyat' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'AYT', [GroupName] = N'Sosyal Bilimler' WHERE [Name] = N'AYT Tarih' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'AYT', [GroupName] = N'Sosyal Bilimler' WHERE [Name] = N'AYT Coğrafya' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
            migrationBuilder.Sql("UPDATE [Courses] SET [ExamType] = N'AYT', [GroupName] = N'Sosyal Bilimler' WHERE [Name] = N'AYT Felsefe Grubu' AND [ExamType] IS NULL AND [GroupName] IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExamType",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "GroupName",
                table: "Courses");
        }
    }
}
