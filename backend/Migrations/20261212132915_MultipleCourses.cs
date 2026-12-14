using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoursePlatform.Migrations
{
    /// <inheritdoc />
    public partial class MultipleCourses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The course content tables are only a copy of the files in content/. Empty them first;
            // the backend copies the files in again (now one row per course) right after this runs.
            migrationBuilder.Sql("DELETE FROM Topics; DELETE FROM Modules; DELETE FROM Levels; DELETE FROM FinishPages; DELETE FROM CourseInfo;");

            migrationBuilder.DropForeignKey(
                name: "FK_Modules_Levels_LevelId",
                table: "Modules");

            migrationBuilder.DropIndex(
                name: "IX_Modules_LevelId",
                table: "Modules");

            migrationBuilder.DropIndex(
                name: "IX_Modules_Number",
                table: "Modules");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Levels",
                table: "Levels");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CourseInfo",
                table: "CourseInfo");

            migrationBuilder.RenameColumn(
                name: "Id",
                table: "CourseInfo",
                newName: "Position");

            migrationBuilder.AddColumn<string>(
                name: "CourseSlug",
                table: "Modules",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CourseSlug",
                table: "Levels",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CourseSlug",
                table: "FinishPages",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<int>(
                name: "Position",
                table: "CourseInfo",
                type: "INTEGER",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "INTEGER")
                .OldAnnotation("Sqlite:Autoincrement", true);

            migrationBuilder.AddColumn<string>(
                name: "Slug",
                table: "CourseInfo",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DatabaseScript",
                table: "CourseInfo",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Language",
                table: "CourseInfo",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Short",
                table: "CourseInfo",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Levels",
                table: "Levels",
                columns: new[] { "CourseSlug", "Id" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_CourseInfo",
                table: "CourseInfo",
                column: "Slug");

            migrationBuilder.CreateIndex(
                name: "IX_Modules_CourseSlug_Number",
                table: "Modules",
                columns: new[] { "CourseSlug", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM Topics; DELETE FROM Modules; DELETE FROM Levels; DELETE FROM FinishPages; DELETE FROM CourseInfo;");

            migrationBuilder.DropIndex(
                name: "IX_Modules_CourseSlug_Number",
                table: "Modules");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Levels",
                table: "Levels");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CourseInfo",
                table: "CourseInfo");

            migrationBuilder.DropColumn(
                name: "CourseSlug",
                table: "Modules");

            migrationBuilder.DropColumn(
                name: "CourseSlug",
                table: "Levels");

            migrationBuilder.DropColumn(
                name: "CourseSlug",
                table: "FinishPages");

            migrationBuilder.DropColumn(
                name: "Slug",
                table: "CourseInfo");

            migrationBuilder.DropColumn(
                name: "DatabaseScript",
                table: "CourseInfo");

            migrationBuilder.DropColumn(
                name: "Language",
                table: "CourseInfo");

            migrationBuilder.DropColumn(
                name: "Short",
                table: "CourseInfo");

            migrationBuilder.RenameColumn(
                name: "Position",
                table: "CourseInfo",
                newName: "Id");

            migrationBuilder.AlterColumn<int>(
                name: "Id",
                table: "CourseInfo",
                type: "INTEGER",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "INTEGER")
                .Annotation("Sqlite:Autoincrement", true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_Levels",
                table: "Levels",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CourseInfo",
                table: "CourseInfo",
                column: "Id");

            migrationBuilder.CreateIndex(
                name: "IX_Modules_LevelId",
                table: "Modules",
                column: "LevelId");

            migrationBuilder.CreateIndex(
                name: "IX_Modules_Number",
                table: "Modules",
                column: "Number",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Modules_Levels_LevelId",
                table: "Modules",
                column: "LevelId",
                principalTable: "Levels",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
