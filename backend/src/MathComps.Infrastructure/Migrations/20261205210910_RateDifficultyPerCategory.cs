using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MathComps.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RateDifficultyPerCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Every organization so far rates beauty and one difficulty, each up to 5
            migrationBuilder.AddColumn<int>(
                name: "beauty_top",
                table: "organizations",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "difficulty_top",
                table: "organizations",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<bool>(
                name: "rates_difficulty_per_category",
                table: "organizations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // The defaults filled the standing rows; a new organization states its own setting
            migrationBuilder.Sql("ALTER TABLE organizations ALTER COLUMN beauty_top DROP DEFAULT;");
            migrationBuilder.Sql("ALTER TABLE organizations ALTER COLUMN difficulty_top DROP DEFAULT;");
            migrationBuilder.Sql("ALTER TABLE organizations ALTER COLUMN rates_difficulty_per_category DROP DEFAULT;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_organization_beauty_top_in_range",
                table: "organizations",
                sql: "\"beauty_top\" > 1 AND \"beauty_top\" <= 9");

            migrationBuilder.AddCheckConstraint(
                name: "ck_organization_difficulty_top_in_range",
                table: "organizations",
                sql: "\"difficulty_top\" > 1 AND \"difficulty_top\" <= 9");

            migrationBuilder.AddUniqueConstraint(
                name: "ak_organizations_id_beauty_top",
                table: "organizations",
                columns: new[] { "id", "beauty_top" });

            migrationBuilder.AddUniqueConstraint(
                name: "ak_organizations_id_difficulty_top",
                table: "organizations",
                columns: new[] { "id", "difficulty_top" });

            migrationBuilder.AddUniqueConstraint(
                name: "ak_organizations_id_rates_difficulty_per_category",
                table: "organizations",
                columns: new[] { "id", "rates_difficulty_per_category" });

            migrationBuilder.AddUniqueConstraint(
                name: "ak_proposals_problem_id_organization_id",
                table: "proposals",
                columns: new[] { "problem_id", "organization_id" });

            // Each rating carries its proposal's organization and that organization's beauty top
            migrationBuilder.AddColumn<Guid>(
                name: "organization_id",
                table: "proposal_ratings",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "beauty_top",
                table: "proposal_ratings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Both filled in from each standing rating's proposal
            migrationBuilder.Sql("""
                UPDATE proposal_ratings rating
                SET organization_id = organization.id, beauty_top = organization.beauty_top
                FROM proposals proposal
                JOIN organizations organization ON organization.id = proposal.organization_id
                WHERE proposal.problem_id = rating.proposal_id;
                """);

            // The scaffolding defaults, gone now the rows hold the real values
            migrationBuilder.Sql("ALTER TABLE proposal_ratings ALTER COLUMN organization_id DROP DEFAULT;");
            migrationBuilder.Sql("ALTER TABLE proposal_ratings ALTER COLUMN beauty_top DROP DEFAULT;");

            migrationBuilder.CreateIndex(
                name: "ix_proposal_ratings_organization_id_beauty_top",
                table: "proposal_ratings",
                columns: new[] { "organization_id", "beauty_top" });

            migrationBuilder.CreateIndex(
                name: "ix_proposal_ratings_proposal_id_organization_id",
                table: "proposal_ratings",
                columns: new[] { "proposal_id", "organization_id" });

            // ON UPDATE CASCADE by hand, which EF can't model, so a changed beauty top carries over to the rows
            migrationBuilder.AddForeignKey(
                name: "fk_proposal_ratings_organizations_organization_id_beauty_top",
                table: "proposal_ratings",
                columns: new[] { "organization_id", "beauty_top" },
                principalTable: "organizations",
                principalColumns: new[] { "id", "beauty_top" },
                onUpdate: ReferentialAction.Cascade,
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_proposal_ratings_proposals_proposal_id_organization_id",
                table: "proposal_ratings",
                columns: new[] { "proposal_id", "organization_id" },
                principalTable: "proposals",
                principalColumns: new[] { "problem_id", "organization_id" },
                onDelete: ReferentialAction.Cascade);

            // A beauty held to its organization's top
            migrationBuilder.DropCheckConstraint(
                name: "ck_proposal_rating_beauty_in_range",
                table: "proposal_ratings");

            migrationBuilder.AddCheckConstraint(
                name: "ck_proposal_rating_beauty_in_range",
                table: "proposal_ratings",
                sql: "\"beauty\" BETWEEN 1 AND \"beauty_top\"");

            migrationBuilder.CreateTable(
                name: "proposal_rating_difficulties",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    proposal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    difficulty_top = table.Column<int>(type: "integer", nullable: false),
                    score = table.Column<decimal>(type: "numeric(2,1)", precision: 2, scale: 1, nullable: false),
                    rates_difficulty_per_category = table.Column<bool>(type: "boolean", nullable: false, computedColumnSql: "category_id IS NOT NULL", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_proposal_rating_difficulties", x => x.id);
                    table.CheckConstraint("ck_proposal_rating_difficulty_score_in_range", "\"score\" BETWEEN 1 AND \"difficulty_top\"");
                    table.ForeignKey(
                        name: "fk_proposal_rating_difficulties_organization_categories_organi",
                        columns: x => new { x.organization_id, x.category_id },
                        principalTable: "organization_categories",
                        principalColumns: new[] { "organization_id", "id" },
                        onDelete: ReferentialAction.Cascade);

                    // ON UPDATE CASCADE by hand, which EF can't model, so a changed top carries over to the rows
                    table.ForeignKey(
                        name: "fk_proposal_rating_difficulties_organizations_organization_id_",
                        columns: x => new { x.organization_id, x.difficulty_top },
                        principalTable: "organizations",
                        principalColumns: new[] { "id", "difficulty_top" },
                        onUpdate: ReferentialAction.Cascade,
                        onDelete: ReferentialAction.Cascade);

                    table.ForeignKey(
                        name: "fk_proposal_rating_difficulties_organizations_organization_id_1",
                        columns: x => new { x.organization_id, x.rates_difficulty_per_category },
                        principalTable: "organizations",
                        principalColumns: new[] { "id", "rates_difficulty_per_category" },
                        onDelete: ReferentialAction.Cascade);

                    table.ForeignKey(
                        name: "fk_proposal_rating_difficulties_proposal_ratings_proposal_id_u",
                        columns: x => new { x.proposal_id, x.user_id },
                        principalTable: "proposal_ratings",
                        principalColumns: new[] { "proposal_id", "user_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_proposal_rating_difficulties_proposals_proposal_id_organiza",
                        columns: x => new { x.proposal_id, x.organization_id },
                        principalTable: "proposals",
                        principalColumns: new[] { "problem_id", "organization_id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_proposal_rating_difficulties_organization_id_category_id",
                table: "proposal_rating_difficulties",
                columns: new[] { "organization_id", "category_id" });

            migrationBuilder.CreateIndex(
                name: "ix_proposal_rating_difficulties_organization_id_difficulty_top",
                table: "proposal_rating_difficulties",
                columns: new[] { "organization_id", "difficulty_top" });

            migrationBuilder.CreateIndex(
                name: "ix_proposal_rating_difficulties_organization_id_rates_difficul",
                table: "proposal_rating_difficulties",
                columns: new[] { "organization_id", "rates_difficulty_per_category" });

            migrationBuilder.CreateIndex(
                name: "ix_proposal_rating_difficulties_proposal_id_organization_id",
                table: "proposal_rating_difficulties",
                columns: new[] { "proposal_id", "organization_id" });

            migrationBuilder.CreateIndex(
                name: "ux_proposal_rating_difficulty_proposal_id_user_id_category_id",
                table: "proposal_rating_difficulties",
                columns: new[] { "proposal_id", "user_id", "category_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            // Every difficulty given so far, as its rating's score on the scale naming no category
            migrationBuilder.Sql("""
                INSERT INTO proposal_rating_difficulties
                    (id, proposal_id, user_id, organization_id, category_id, difficulty_top, score)
                SELECT gen_random_uuid(), rating.proposal_id, rating.user_id, organization.id, NULL,
                       organization.difficulty_top, rating.difficulty
                FROM proposal_ratings rating
                JOIN organizations organization ON organization.id = rating.organization_id
                WHERE rating.difficulty IS NOT NULL;
                """);

            // The column, moved into the rows, goes with its checks
            migrationBuilder.DropCheckConstraint(
                name: "ck_proposal_rating_difficulty_in_range",
                table: "proposal_ratings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_proposal_rating_has_a_score",
                table: "proposal_ratings");

            migrationBuilder.DropColumn(
                name: "difficulty",
                table: "proposal_ratings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The difficulty column back
            migrationBuilder.AddColumn<decimal>(
                name: "difficulty",
                table: "proposal_ratings",
                type: "numeric(2,1)",
                precision: 2,
                scale: 1,
                nullable: true);

            // Each rating's score on the scale naming no category, moved back into it
            migrationBuilder.Sql("""
                UPDATE proposal_ratings rating
                SET difficulty = difficulty_row.score
                FROM proposal_rating_difficulties difficulty_row
                WHERE difficulty_row.proposal_id = rating.proposal_id
                  AND difficulty_row.user_id = rating.user_id
                  AND difficulty_row.category_id IS NULL;
                """);

            // A rating left with no score, its difficulties all per category, goes
            migrationBuilder.Sql("DELETE FROM proposal_ratings WHERE beauty IS NULL AND difficulty IS NULL;");

            migrationBuilder.DropForeignKey(
                name: "fk_proposal_ratings_organizations_organization_id_beauty_top",
                table: "proposal_ratings");

            migrationBuilder.DropForeignKey(
                name: "fk_proposal_ratings_proposals_proposal_id_organization_id",
                table: "proposal_ratings");

            migrationBuilder.DropTable(
                name: "proposal_rating_difficulties");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_proposals_problem_id_organization_id",
                table: "proposals");

            migrationBuilder.DropIndex(
                name: "ix_proposal_ratings_organization_id_beauty_top",
                table: "proposal_ratings");

            migrationBuilder.DropIndex(
                name: "ix_proposal_ratings_proposal_id_organization_id",
                table: "proposal_ratings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_proposal_rating_beauty_in_range",
                table: "proposal_ratings");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_organizations_id_beauty_top",
                table: "organizations");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_organizations_id_difficulty_top",
                table: "organizations");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_organizations_id_rates_difficulty_per_category",
                table: "organizations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_organization_beauty_top_in_range",
                table: "organizations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_organization_difficulty_top_in_range",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "beauty_top",
                table: "proposal_ratings");

            migrationBuilder.DropColumn(
                name: "organization_id",
                table: "proposal_ratings");

            migrationBuilder.DropColumn(
                name: "beauty_top",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "difficulty_top",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "rates_difficulty_per_category",
                table: "organizations");

            migrationBuilder.AddCheckConstraint(
                name: "ck_proposal_rating_beauty_in_range",
                table: "proposal_ratings",
                sql: "\"beauty\" BETWEEN 1 AND 5");

            migrationBuilder.AddCheckConstraint(
                name: "ck_proposal_rating_difficulty_in_range",
                table: "proposal_ratings",
                sql: "\"difficulty\" BETWEEN 1 AND 5");

            migrationBuilder.AddCheckConstraint(
                name: "ck_proposal_rating_has_a_score",
                table: "proposal_ratings",
                sql: "\"beauty\" IS NOT NULL OR \"difficulty\" IS NOT NULL");
        }
    }
}
