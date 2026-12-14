using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoursePlatform.Migrations
{
    /// <inheritdoc />
    public partial class WebCourses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Web",
                table: "CourseInfo",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Web",
                table: "CourseInfo");
        }
    }
}
