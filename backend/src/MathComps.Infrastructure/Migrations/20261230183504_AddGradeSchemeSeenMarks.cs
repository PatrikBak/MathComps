using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MathComps.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddGradeSchemeSeenMarks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "grade_scheme_seen_marks",
                columns: table => new
                {
                    grader_id = table.Column<Guid>(type: "uuid", nullable: false),
                    problem_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scheme_since = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    newer_scheme_since = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grade_scheme_seen_marks", x => new { x.grader_id, x.problem_id, x.scheme_since, x.newer_scheme_since });
                    table.ForeignKey(
                        name: "fk_grade_scheme_seen_marks_problems_problem_id",
                        column: x => x.problem_id,
                        principalTable: "problems",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_grade_scheme_seen_marks_users_grader_id",
                        column: x => x.grader_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_grade_scheme_seen_marks_problem_id",
                table: "grade_scheme_seen_marks",
                column: "problem_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "grade_scheme_seen_marks");
        }
    }
}
