using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DanceVisualiser.Server.Data.Migrations
{
    /// <summary>Tips stand on their own: lessons and moments link to them (LessonTip, MomentTip), and a tip can
    /// name a person and a dance. Existing tips keep their lesson through LessonTip.</summary>
    public partial class SharedTips : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Dance",
                table: "Tips",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "Tips",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "tip");

            migrationBuilder.AddColumn<int>(
                name: "PersonId",
                table: "Tips",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LessonTip",
                columns: table => new
                {
                    LessonsId = table.Column<int>(type: "INTEGER", nullable: false),
                    TipsId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LessonTip", x => new { x.LessonsId, x.TipsId });
                    table.ForeignKey(
                        name: "FK_LessonTip_Lessons_LessonsId",
                        column: x => x.LessonsId,
                        principalTable: "Lessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LessonTip_Tips_TipsId",
                        column: x => x.TipsId,
                        principalTable: "Tips",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MomentTip",
                columns: table => new
                {
                    MomentsId = table.Column<int>(type: "INTEGER", nullable: false),
                    TipsId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MomentTip", x => new { x.MomentsId, x.TipsId });
                    table.ForeignKey(
                        name: "FK_MomentTip_Moments_MomentsId",
                        column: x => x.MomentsId,
                        principalTable: "Moments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MomentTip_Tips_TipsId",
                        column: x => x.TipsId,
                        principalTable: "Tips",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "People",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    Role = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_People", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Tips_PersonId",
                table: "Tips",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_LessonTip_TipsId",
                table: "LessonTip",
                column: "TipsId");

            migrationBuilder.CreateIndex(
                name: "IX_MomentTip_TipsId",
                table: "MomentTip",
                column: "TipsId");

            migrationBuilder.AddForeignKey(
                name: "FK_Tips_People_PersonId",
                table: "Tips",
                column: "PersonId",
                principalTable: "People",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Every tip so far belonged to one lesson: link it to that lesson, and give it the lesson's dance.
            // Only then does the old column go.
            migrationBuilder.Sql("INSERT INTO LessonTip (LessonsId, TipsId) SELECT LessonId, Id FROM Tips;");
            migrationBuilder.Sql(
                "UPDATE Tips SET Dance = (SELECT c.Dance FROM Lessons l JOIN Courses c ON c.Id = l.CourseId WHERE l.Id = Tips.LessonId);");

            migrationBuilder.DropForeignKey(
                name: "FK_Tips_Lessons_LessonId",
                table: "Tips");

            migrationBuilder.DropIndex(
                name: "IX_Tips_LessonId",
                table: "Tips");

            migrationBuilder.DropColumn(
                name: "LessonId",
                table: "Tips");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tips_People_PersonId",
                table: "Tips");

            migrationBuilder.DropTable(
                name: "LessonTip");

            migrationBuilder.DropTable(
                name: "MomentTip");

            migrationBuilder.DropTable(
                name: "People");

            migrationBuilder.DropIndex(
                name: "IX_Tips_PersonId",
                table: "Tips");

            migrationBuilder.DropColumn(
                name: "Dance",
                table: "Tips");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Tips");

            migrationBuilder.DropColumn(
                name: "PersonId",
                table: "Tips");

            migrationBuilder.AddColumn<int>(
                name: "LessonId",
                table: "Tips",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Tips_LessonId",
                table: "Tips",
                column: "LessonId");

            migrationBuilder.AddForeignKey(
                name: "FK_Tips_Lessons_LessonId",
                table: "Tips",
                column: "LessonId",
                principalTable: "Lessons",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
