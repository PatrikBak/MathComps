using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MathComps.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDefenseTurnIsHintClick : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_hint_click",
                table: "defense_turns",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "ck_defense_turn_hint_click_is_candidate",
                table: "defense_turns",
                sql: "\"is_hint_click\" = false OR \"role\" = 'candidate'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_defense_turn_hint_click_is_candidate",
                table: "defense_turns");

            migrationBuilder.DropColumn(
                name: "is_hint_click",
                table: "defense_turns");
        }
    }
}
