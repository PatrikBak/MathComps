using System;
using MathComps.Domain.EfCoreEntities;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MathComps.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddGradeProposals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:comment_reaction_kind", "thumbs_down,thumbs_up")
                .Annotation("Npgsql:Enum:comment_status", "active,deleted,superseded")
                .Annotation("Npgsql:Enum:comment_target_type", "handout,hosted_grade,news,problem,proposal,selection_paper")
                .Annotation("Npgsql:Enum:defense_outcome", "confirmed_the_solution,found_the_mistake,not_enough_help,something_else,was_off")
                .Annotation("Npgsql:Enum:defense_report_category", "gave_away,missed_the_mistake,misunderstood,other,praise,said_something_wrong,tone")
                .Annotation("Npgsql:Enum:document_type", "grading_note,hints,solution,statement")
                .Annotation("Npgsql:Enum:examiner_step", "generate,language_check,leak_check,math_check,route_check")
                .Annotation("Npgsql:Enum:grade_proposal_point_kind", "help,missing,their_work")
                .Annotation("Npgsql:Enum:hosted_competition_category", "advanced,elementary,intermediate")
                .Annotation("Npgsql:Enum:language", "cs,en,sk")
                .Annotation("Npgsql:Enum:model_run_output", "notes,tags")
                .Annotation("Npgsql:Enum:outgoing_mail_status", "failed,pending,sent")
                .Annotation("Npgsql:Enum:proposal_area", "algebra,combinatorics,geometry,number_theory")
                .Annotation("Npgsql:Enum:tag_type", "area,goal,technique,type")
                .Annotation("Npgsql:Enum:transcript_role", "candidate,examiner")
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,")
                .Annotation("Npgsql:PostgresExtension:vector", ",,")
                .OldAnnotation("Npgsql:Enum:comment_reaction_kind", "thumbs_down,thumbs_up")
                .OldAnnotation("Npgsql:Enum:comment_status", "active,deleted,superseded")
                .OldAnnotation("Npgsql:Enum:comment_target_type", "handout,hosted_grade,news,problem,proposal,selection_paper")
                .OldAnnotation("Npgsql:Enum:defense_outcome", "confirmed_the_solution,found_the_mistake,not_enough_help,something_else,was_off")
                .OldAnnotation("Npgsql:Enum:defense_report_category", "gave_away,missed_the_mistake,misunderstood,other,praise,said_something_wrong,tone")
                .OldAnnotation("Npgsql:Enum:document_type", "grading_note,hints,solution,statement")
                .OldAnnotation("Npgsql:Enum:examiner_step", "generate,language_check,leak_check,math_check,route_check")
                .OldAnnotation("Npgsql:Enum:hosted_competition_category", "advanced,elementary,intermediate")
                .OldAnnotation("Npgsql:Enum:language", "cs,en,sk")
                .OldAnnotation("Npgsql:Enum:model_run_output", "notes,tags")
                .OldAnnotation("Npgsql:Enum:outgoing_mail_status", "failed,pending,sent")
                .OldAnnotation("Npgsql:Enum:proposal_area", "algebra,combinatorics,geometry,number_theory")
                .OldAnnotation("Npgsql:Enum:tag_type", "area,goal,technique,type")
                .OldAnnotation("Npgsql:Enum:transcript_role", "candidate,examiner")
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:vector", ",,");

            migrationBuilder.AddUniqueConstraint(
                name: "ak_defense_turn_id_role",
                table: "defense_turns",
                columns: new[] { "id", "role" });

            migrationBuilder.CreateTable(
                name: "pre_gradings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    problem_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scheme = table.Column<string>(type: "text", nullable: false),
                    git_commit = table.Column<string>(type: "text", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pre_gradings", x => x.id);
                    table.CheckConstraint("ck_pre_grading_git_commit_is_full_hash", "git_commit ~ '^[0-9a-f]{40}$'");
                    table.CheckConstraint("ck_pre_grading_scheme_carries_text", "coalesce(btrim(scheme, E' \\t\\n\\r\\f'), '') <> ''");
                    table.ForeignKey(
                        name: "fk_pre_gradings_problems_problem_id",
                        column: x => x.problem_id,
                        principalTable: "problems",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "grade_proposals",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pre_grading_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                    summary = table.Column<string>(type: "text", nullable: false),
                    needs_decision = table.Column<string>(type: "text", nullable: true),
                    feedback_ideas = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grade_proposals", x => x.id);
                    table.CheckConstraint("ck_grade_proposal_feedback_ideas_carries_text", "feedback_ideas IS NULL OR coalesce(btrim(feedback_ideas, E' \\t\\n\\r\\f'), '') <> ''");
                    table.CheckConstraint("ck_grade_proposal_needs_decision_carries_text", "needs_decision IS NULL OR coalesce(btrim(needs_decision, E' \\t\\n\\r\\f'), '') <> ''");
                    table.CheckConstraint("ck_grade_proposal_summary_carries_text", "coalesce(btrim(summary, E' \\t\\n\\r\\f'), '') <> ''");
                    table.ForeignKey(
                        name: "fk_grade_proposals_hosted_entries_entry_id",
                        column: x => x.entry_id,
                        principalTable: "hosted_entries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_grade_proposals_pre_gradings_pre_grading_id",
                        column: x => x.pre_grading_id,
                        principalTable: "pre_gradings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "grade_proposal_points",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    proposal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<GradeProposalPointKind>(type: "grade_proposal_point_kind", nullable: false),
                    points = table.Column<int>(type: "integer", nullable: true),
                    text = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grade_proposal_points", x => x.id);
                    table.CheckConstraint("ck_grade_proposal_point_points_in_range", "points BETWEEN 1 AND 100");
                    table.CheckConstraint("ck_grade_proposal_point_points_match_kind", "(kind = 'missing') = (points IS NULL)");
                    table.CheckConstraint("ck_grade_proposal_point_position_not_negative", "position >= 0");
                    table.CheckConstraint("ck_grade_proposal_point_text_carries_text", "coalesce(btrim(text, E' \\t\\n\\r\\f'), '') <> ''");
                    table.ForeignKey(
                        name: "fk_grade_proposal_points_grade_proposals_proposal_id",
                        column: x => x.proposal_id,
                        principalTable: "grade_proposals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "grade_proposal_remarks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    proposal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    turn_id = table.Column<Guid>(type: "uuid", nullable: false),
                    turn_role = table.Column<TranscriptRole>(type: "transcript_role", nullable: false, computedColumnSql: "'examiner'::transcript_role", stored: true),
                    category = table.Column<DefenseReportCategory>(type: "defense_report_category", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grade_proposal_remarks", x => x.id);
                    table.CheckConstraint("ck_grade_proposal_remark_category_is_failure", "category <> 'praise'");
                    table.CheckConstraint("ck_grade_proposal_remark_text_carries_text", "coalesce(btrim(text, E' \\t\\n\\r\\f'), '') <> ''");
                    table.ForeignKey(
                        name: "fk_grade_proposal_remarks_defense_turns_turn_id_turn_role",
                        columns: x => new { x.turn_id, x.turn_role },
                        principalTable: "defense_turns",
                        principalColumns: new[] { "id", "role" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_grade_proposal_remarks_grade_proposals_proposal_id",
                        column: x => x.proposal_id,
                        principalTable: "grade_proposals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "grade_proposal_point_turns",
                columns: table => new
                {
                    point_id = table.Column<Guid>(type: "uuid", nullable: false),
                    turn_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grade_proposal_point_turns", x => new { x.point_id, x.turn_id });
                    table.ForeignKey(
                        name: "fk_grade_proposal_point_turns_defense_turns_turn_id",
                        column: x => x.turn_id,
                        principalTable: "defense_turns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_grade_proposal_point_turns_grade_proposal_points_point_id",
                        column: x => x.point_id,
                        principalTable: "grade_proposal_points",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_grade_proposal_point_turns_turn_id",
                table: "grade_proposal_point_turns",
                column: "turn_id");

            migrationBuilder.CreateIndex(
                name: "ux_grade_proposal_point_proposal_id_position",
                table: "grade_proposal_points",
                columns: new[] { "proposal_id", "position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_grade_proposal_remarks_proposal_id",
                table: "grade_proposal_remarks",
                column: "proposal_id");

            migrationBuilder.CreateIndex(
                name: "ix_grade_proposal_remarks_turn_id_turn_role",
                table: "grade_proposal_remarks",
                columns: new[] { "turn_id", "turn_role" });

            migrationBuilder.CreateIndex(
                name: "ix_grade_proposals_entry_id",
                table: "grade_proposals",
                column: "entry_id");

            migrationBuilder.CreateIndex(
                name: "ux_grade_proposal_pre_grading_id_entry_id",
                table: "grade_proposals",
                columns: new[] { "pre_grading_id", "entry_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_pre_grading_problem_id",
                table: "pre_gradings",
                column: "problem_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "grade_proposal_point_turns");

            migrationBuilder.DropTable(
                name: "grade_proposal_remarks");

            migrationBuilder.DropTable(
                name: "grade_proposal_points");

            migrationBuilder.DropTable(
                name: "grade_proposals");

            migrationBuilder.DropTable(
                name: "pre_gradings");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_defense_turn_id_role",
                table: "defense_turns");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:comment_reaction_kind", "thumbs_down,thumbs_up")
                .Annotation("Npgsql:Enum:comment_status", "active,deleted,superseded")
                .Annotation("Npgsql:Enum:comment_target_type", "handout,hosted_grade,news,problem,proposal,selection_paper")
                .Annotation("Npgsql:Enum:defense_outcome", "confirmed_the_solution,found_the_mistake,not_enough_help,something_else,was_off")
                .Annotation("Npgsql:Enum:defense_report_category", "gave_away,missed_the_mistake,misunderstood,other,praise,said_something_wrong,tone")
                .Annotation("Npgsql:Enum:document_type", "grading_note,hints,solution,statement")
                .Annotation("Npgsql:Enum:examiner_step", "generate,language_check,leak_check,math_check,route_check")
                .Annotation("Npgsql:Enum:hosted_competition_category", "advanced,elementary,intermediate")
                .Annotation("Npgsql:Enum:language", "cs,en,sk")
                .Annotation("Npgsql:Enum:model_run_output", "notes,tags")
                .Annotation("Npgsql:Enum:outgoing_mail_status", "failed,pending,sent")
                .Annotation("Npgsql:Enum:proposal_area", "algebra,combinatorics,geometry,number_theory")
                .Annotation("Npgsql:Enum:tag_type", "area,goal,technique,type")
                .Annotation("Npgsql:Enum:transcript_role", "candidate,examiner")
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,")
                .Annotation("Npgsql:PostgresExtension:vector", ",,")
                .OldAnnotation("Npgsql:Enum:comment_reaction_kind", "thumbs_down,thumbs_up")
                .OldAnnotation("Npgsql:Enum:comment_status", "active,deleted,superseded")
                .OldAnnotation("Npgsql:Enum:comment_target_type", "handout,hosted_grade,news,problem,proposal,selection_paper")
                .OldAnnotation("Npgsql:Enum:defense_outcome", "confirmed_the_solution,found_the_mistake,not_enough_help,something_else,was_off")
                .OldAnnotation("Npgsql:Enum:defense_report_category", "gave_away,missed_the_mistake,misunderstood,other,praise,said_something_wrong,tone")
                .OldAnnotation("Npgsql:Enum:document_type", "grading_note,hints,solution,statement")
                .OldAnnotation("Npgsql:Enum:examiner_step", "generate,language_check,leak_check,math_check,route_check")
                .OldAnnotation("Npgsql:Enum:grade_proposal_point_kind", "help,missing,their_work")
                .OldAnnotation("Npgsql:Enum:hosted_competition_category", "advanced,elementary,intermediate")
                .OldAnnotation("Npgsql:Enum:language", "cs,en,sk")
                .OldAnnotation("Npgsql:Enum:model_run_output", "notes,tags")
                .OldAnnotation("Npgsql:Enum:outgoing_mail_status", "failed,pending,sent")
                .OldAnnotation("Npgsql:Enum:proposal_area", "algebra,combinatorics,geometry,number_theory")
                .OldAnnotation("Npgsql:Enum:tag_type", "area,goal,technique,type")
                .OldAnnotation("Npgsql:Enum:transcript_role", "candidate,examiner")
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:vector", ",,");
        }
    }
}
