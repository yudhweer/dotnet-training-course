using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoursePlatform.Migrations
{
    /// <inheritdoc />
    public partial class CourseTracks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Logo",
                table: "CourseInfo",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SelfHosted",
                table: "CourseInfo",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Track",
                table: "CourseInfo",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TrackSummary",
                table: "CourseInfo",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Logo",
                table: "CourseInfo");

            migrationBuilder.DropColumn(
                name: "SelfHosted",
                table: "CourseInfo");

            migrationBuilder.DropColumn(
                name: "Track",
                table: "CourseInfo");

            migrationBuilder.DropColumn(
                name: "TrackSummary",
                table: "CourseInfo");
        }
    }
}
