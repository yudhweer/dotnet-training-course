using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoursePlatform.Migrations
{
    /// <inheritdoc />
    public partial class CourseSharedFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FilesJson",
                table: "CourseInfo",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Packages",
                table: "CourseInfo",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FilesJson",
                table: "CourseInfo");

            migrationBuilder.DropColumn(
                name: "Packages",
                table: "CourseInfo");
        }
    }
}
