using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MathComps.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPraiseRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_defense_turn_report_praise_alone",
                table: "defense_turn_reports",
                sql: "NOT ('praise' = ANY(categories)) OR cardinality(categories) = 1");

            migrationBuilder.AddCheckConstraint(
                name: "ck_admin_note_praise_never_resolved",
                table: "admin_notes",
                sql: "\"category\" IS DISTINCT FROM 'praise' OR \"resolved_at\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_defense_turn_report_praise_alone",
                table: "defense_turn_reports");

            migrationBuilder.DropCheckConstraint(
                name: "ck_admin_note_praise_never_resolved",
                table: "admin_notes");
        }
    }
}
