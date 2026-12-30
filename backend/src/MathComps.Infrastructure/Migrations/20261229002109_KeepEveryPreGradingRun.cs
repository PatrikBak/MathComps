using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MathComps.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class KeepEveryPreGradingRun : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_pre_grading_problem_id",
                table: "pre_gradings");

            migrationBuilder.CreateIndex(
                name: "ux_pre_grading_problem_id_finished_at",
                table: "pre_gradings",
                columns: new[] { "problem_id", "finished_at" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_pre_grading_problem_id_finished_at",
                table: "pre_gradings");

            migrationBuilder.CreateIndex(
                name: "ux_pre_grading_problem_id",
                table: "pre_gradings",
                column: "problem_id",
                unique: true);
        }
    }
}
