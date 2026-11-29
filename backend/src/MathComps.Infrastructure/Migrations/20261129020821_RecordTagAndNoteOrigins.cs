using System;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Tagging;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MathComps.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RecordTagAndNoteOrigins : Migration
    {
        /// <summary>
        /// Records the old Gemini tagger as one run and points every tag it wrote at it. It ran Gemini 2.5 Flash with
        /// a thinking budget, which is no effort level. Its prompt is the tagging and veto prompt files as they stood
        /// when it was retired, each under its file name, and its finish is the commit that retired it, the last
        /// moment it could have written anything. A database holding none of its tags gets no run.
        /// </summary>
        private const string OldTaggerRunSql = """
            WITH old_tagger AS (
                INSERT INTO model_runs (id, output, model, reasoning_effort, prompt, finished_at)
                SELECT
                    gen_random_uuid(),
                    'tags'::model_run_output,
                    'gemini-2.5-flash',
                    NULL,
                    $prompt$--- tag-problem-statement-prompt.txt ---
            Classify a math problem using only tags from the JSON below ("CANDIDATE TAGS").
            The tag names are in English, while the problem statement is in Slovak. The format of
            the JSON is as follows:

            {[tag]: {"category": string, "description": string}}

            where 'category' is the category of the tag, and the description is optional
            (it can be an empty string). The meaning of categories is as follows:
            - Area: Mathematical fields
            - Goal: What is the problem asking of us?
            - Type: What the problem is about. This is similar to the Area category, except it is
              more detailed. Acceptable use is to flag the use of a certain term / mathematical object
              in the problem statement.

            CANDIDATE TAGS:
            {candidate_tags}

            PROBLEM: {problem_statement}

            {already_assigned_tags_text}

            Rules:
            - Use ONLY candidate tags (exact spelling, case-insensitive match). Do not create new tags.
            - Exactly 1 Area tag must be selected (approved) - prefer the most specific (e.g., "Kombinatorická geometria" not "Geometria" + "Kombinatorika").
            - Any number of Type tags may be approved, but they must be relevant.
            - For most problems there should be exactly 1 approved Goal tag. Prefer the most specific Goal tag.
            - Each tag must trivially follow from the problem statement, i.e., there must be no non-trivial inference. Otherwise, it could give away a part of the solution, which we want to avoid.
            - If there are two tags from the same category such that one is more specific than the other, only the more specific tag should be used. (E.g., if the only purpose of
              a tag is that "another relevant tag is defined in terms of it", then it should be rejected.)

            You must output a JSON (and only this JSON) with the following format:
            {[tag]: {"GoodnessOfFit": float, "Justification": string}}

            Final check:
            - Each tag from among the candidate tags must appear exactly once in the output JSON.
            - The field "GoodnessOfFit" must be a real number between 0 and 1, representing how good of a fit the tag is (0 = no fit, 1 = perfect fit).
            - Escape all double quotes in strings. 
            - Escape all TeX commands. This is very important!
            - The output must be a valid JSON

            --- tag-problem-solution-prompt.txt ---
            Classify a math problem using only tags from the JSON below ("CANDIDATE TAGS").
            The tag names are in English, while the problem and solution are in Slovak. The format of
            the JSON is as follows:

            {[tag]: {"description": string}}

            where the description is optional (it can be an empty string).

            CANDIDATE TAGS:
            {candidate_tags}

            PROBLEM: {problem_statement}
            SOLUTION: {problem_solution}

            {already_assigned_tags_text}

            Rules:
            - Use ONLY candidate tags (exact spelling, case-insensitive match). Do not create new tags.
            - Any number of tags may be approved, but they must be relevant. Each tag must be somehow related to the solution.
            - Do not suggest tags just because they are mentioned in the solution; only suggest tags that represent a significant step in the solution.

            You must output a JSON (and only this JSON) with the following format:
            {[tag]: {"GoodnessOfFit": float, "Justification": string}}

            Final check:
            - Each tag from among the candidate tags must appear exactly once in the output JSON.
            - The field "GoodnessOfFit" must be a real number between 0 and 1, representing how good of a fit the tag is (0 = no fit, 1 = perfect fit).
            - Escape all double quotes in strings.
            - Escape all TeX commands. This is very important!
            - The output must be a valid JSON.

            --- veto-problem-statement-tags-prompt.txt ---
            I will give you a math problem (in Slovak) and a candidate list of
            tags (in English, each with an optional description. and a justification why it is
            being considered for the math problem). I want you to verify each of the tags,
            i.e. either approve or reject it, based on the following rules:

            - Whether it actually fits the description, whether the justification does not
              contradict the description
            - The tag must be relevant to the problem. Even if the provided "Justification" for using
              the tag is true, if it is not relevant to the problem (e.g. it says something true
              mathematically that is not related to the problem), it should be rejected.
            - Reject any tags where their listed "Justification" is related to the problem solution.
              In particular, the justification mustn't be a speculation about how something might
              be used in the solution.
            - Each tag must trivially follow from the problem statement, i.e. there must be no non-trivial
              inference. Otherwise, it could give away a part of the solution, which we want to avoid.
            - If there are two tags from the same category such that one is more specific than the other,
              only the more specific tag should be used. (E.g. if the only purpose of
              a tag is that "another relevant tag is defined in terms of it", then it
              should be rejected.)
            - Each tag has exactly 1 category: area/goal/type. Tag categories have the following meaning:
              - Area: Mathematical fields
              - Goal: What is the problem asking of us
              - Type: What the problem is about. This is similar to the Area category, except it is
                more in detail. Acceptable use is to flag the use of a certain term / mathematical object
                in the problem statement.
              You should check that the justification provided for using a tag matches
              the intended meaning of that tag's category; if it doesn't, reject the tag.
            - There are extra rules for each category of tags:
              - If at least 1 area tag is given, then exactly 1 area tag must be approved.
                Only most specific Area tag should be approved.
              - If at least 1 goal tag is given, then only 1 goal tag should be approved
                -- the most specific one. There may be rare exceptions.

            Be strict. Mathematics is very precise; if a tag matches only roughly
            (e.g. "Počet riešení" when the problem mentions only "count"), reject it.

            PROBLEM: {problem_statement}

            List of candidate tags has the following format:

            {[tag]: {"TagCategory": string, "TagDescription": string, "Justification": string}}

            CANDIDATE TAGS:
            {candidate_tags}

            You must output a JSON (and only this JSON) with the following format:
            {[tag]: {"Approved": true | false, "Justification": string}}

            Final check:
            - Each tag from among the candidate tags must appear exactly once in the output JSON.
            - You should provide a justification only if the tag is rejected i.e. "Approved" is false;
              otherwise, leave the justification empty.
            - Escape all double quotes in strings.
            - Escape all TeX commands. This is very important!
            - The output must be a valid JSON.

            --- veto-problem-solution-tags-prompt.txt ---
            I will give you a math problem (in Slovak) and a candidate list of
            tags (in English, each with an optional description, and a justification why it is
            being considered for the math problem). Each of the tags given is about
            the problem solution. I want you to verify each of the tags,
            i.e. either approve or reject it.

            PROBLEM: {problem_statement}
            SOLUTION: {problem_solution}

            List of candidate tags has the following format:

            {[tag]: {"TagCategory": string, "TagDescription": string, "Justification": string}}

            CANDIDATE TAGS:
            {candidate_tags}

            You must output a JSON (and only this JSON) with the following format:
            {[tag]: {"Approved": true | false, "Justification": string}}

            Final check:
            - Each tag from among the candidate tags must appear exactly once in the output JSON.
            - You should provide a justification only if the tag is rejected i.e. "Approved" is false;
              otherwise, leave the justification empty.
            - Escape all double quotes in strings.
            - Escape all TeX commands. This is very important!
            - The output must be a valid JSON.$prompt$,
                    '2026-06-14T15:27:29+02:00'::timestamptz
                WHERE EXISTS (SELECT 1 FROM problem_tag WHERE confidence IS NOT NULL)
                RETURNING id
            )
            UPDATE problem_tag
            SET added_by_run_id = old_tagger.id
            FROM old_tagger
            WHERE problem_tag.confidence IS NOT NULL;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_problem_tag_tags_tag_id",
                table: "problem_tag");

            migrationBuilder.DropIndex(
                name: "ix_problem_tag_tag_id",
                table: "problem_tag");

            // The rows under 0.5, which the site never showed: the tags the old tagger turned down, and the ones a
            // person took off through its tag manager.
            migrationBuilder.Sql("DELETE FROM problem_tag WHERE goodness_of_fit < 0.5;");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:comment_reaction_kind", "thumbs_down,thumbs_up")
                .Annotation("Npgsql:Enum:comment_status", "active,deleted,superseded")
                .Annotation("Npgsql:Enum:comment_target_type", "handout,hosted_grade,news,problem,proposal,selection_paper")
                .Annotation("Npgsql:Enum:defense_outcome", "confirmed_the_solution,found_the_mistake,not_enough_help,something_else,was_off")
                .Annotation("Npgsql:Enum:defense_report_category", "gave_away,missed_the_mistake,misunderstood,other,said_something_wrong,tone")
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
                .OldAnnotation("Npgsql:Enum:defense_report_category", "gave_away,missed_the_mistake,misunderstood,other,said_something_wrong,tone")
                .OldAnnotation("Npgsql:Enum:document_type", "grading_note,hints,solution,statement")
                .OldAnnotation("Npgsql:Enum:examiner_step", "generate,language_check,leak_check,math_check,route_check")
                .OldAnnotation("Npgsql:Enum:hosted_competition_category", "advanced,elementary,intermediate")
                .OldAnnotation("Npgsql:Enum:language", "cs,en,sk")
                .OldAnnotation("Npgsql:Enum:outgoing_mail_status", "failed,pending,sent")
                .OldAnnotation("Npgsql:Enum:proposal_area", "algebra,combinatorics,geometry,number_theory")
                .OldAnnotation("Npgsql:Enum:tag_type", "area,goal,technique,type")
                .OldAnnotation("Npgsql:Enum:transcript_role", "candidate,examiner")
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:vector", ",,");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "added_at",
                table: "problem_tag",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "added_by_run_id",
                table: "problem_tag",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "added_by_user_id",
                table: "problem_tag",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_key",
                table: "problem_tag",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "removed_at",
                table: "problem_tag",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "removed_by_user_id",
                table: "problem_tag",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<TagType>(
                name: "tag_type",
                table: "problem_tag",
                type: "tag_type",
                nullable: true);

            // Each tag row copies its tag's type, which the foreign key on both columns keeps equal from here on
            migrationBuilder.Sql(
                "UPDATE problem_tag SET tag_type = tags.tag_type FROM tags WHERE tags.id = problem_tag.tag_id;");

            // Every row now holds its tag's type, so the column can require one
            migrationBuilder.Sql("ALTER TABLE problem_tag ALTER COLUMN tag_type SET NOT NULL;");

            migrationBuilder.AddColumn<ModelRunOutput>(
                name: "added_by_run_output",
                table: "problem_tag",
                type: "model_run_output",
                nullable: true,
                computedColumnSql: "CASE WHEN added_by_run_id IS NOT NULL THEN 'tags'::model_run_output END",
                stored: true);

            migrationBuilder.AddUniqueConstraint(
                name: "ak_tags_id_tag_type",
                table: "tags",
                columns: new[] { "id", "tag_type" });

            migrationBuilder.CreateTable(
                name: "model_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    output = table.Column<ModelRunOutput>(type: "model_run_output", nullable: false),
                    model = table.Column<string>(type: "text", nullable: false),
                    reasoning_effort = table.Column<string>(type: "text", nullable: true),
                    prompt = table.Column<string>(type: "text", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_model_runs", x => x.id);
                    table.UniqueConstraint("ak_model_runs_id_output", x => new { x.id, x.output });
                    table.CheckConstraint("ck_model_run_model_carries_text", "coalesce(btrim(model, E' \\t\\n\\r\\f'), '') <> ''");
                    table.CheckConstraint("ck_model_run_prompt_carries_text", "coalesce(btrim(prompt, E' \\t\\n\\r\\f'), '') <> ''");
                    table.CheckConstraint("ck_model_run_reasoning_effort_carries_text", "reasoning_effort IS NULL OR coalesce(btrim(reasoning_effort, E' \\t\\n\\r\\f'), '') <> ''");
                });

            migrationBuilder.CreateTable(
                name: "problem_notes",
                columns: table => new
                {
                    problem_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_output = table.Column<ModelRunOutput>(type: "model_run_output", nullable: false, computedColumnSql: "'notes'::model_run_output", stored: true),
                    blocks = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_problem_notes", x => x.problem_id);
                    table.CheckConstraint("ck_problem_note_has_blocks", "coalesce(jsonb_array_length(\"blocks\"), 0) > 0");
                    table.ForeignKey(
                        name: "fk_problem_notes_model_runs_run_id_run_output",
                        columns: x => new { x.run_id, x.run_output },
                        principalTable: "model_runs",
                        principalColumns: new[] { "id", "output" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_problem_notes_problems_problem_id",
                        column: x => x.problem_id,
                        principalTable: "problems",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_problem_tag_added_by_run_id_added_by_run_output",
                table: "problem_tag",
                columns: new[] { "added_by_run_id", "added_by_run_output" });

            migrationBuilder.CreateIndex(
                name: "ix_problem_tag_added_by_user_id",
                table: "problem_tag",
                column: "added_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_problem_tag_removed_by_user_id",
                table: "problem_tag",
                column: "removed_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_problem_tag_tag_id_tag_type",
                table: "problem_tag",
                columns: new[] { "tag_id", "tag_type" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_problem_tag_key_on_technique",
                table: "problem_tag",
                sql: "\"is_key\" IS NULL OR \"tag_type\" = 'technique'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_problem_tag_one_origin",
                table: "problem_tag",
                sql: "num_nonnulls(\"added_by_user_id\", \"added_by_run_id\") <= 1");

            migrationBuilder.AddCheckConstraint(
                name: "ck_problem_tag_person_add_has_time",
                table: "problem_tag",
                sql: "\"added_by_user_id\" IS NULL OR \"added_at\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_problem_tag_removed_by_whom",
                table: "problem_tag",
                sql: "(\"removed_at\" IS NULL) = (\"removed_by_user_id\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_problem_notes_run_id_run_output",
                table: "problem_notes",
                columns: new[] { "run_id", "run_output" });

            migrationBuilder.AddForeignKey(
                name: "fk_problem_tag_model_runs_added_by_run_id_added_by_run_output",
                table: "problem_tag",
                columns: new[] { "added_by_run_id", "added_by_run_output" },
                principalTable: "model_runs",
                principalColumns: new[] { "id", "output" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_problem_tag_tags_tag_id_tag_type",
                table: "problem_tag",
                columns: new[] { "tag_id", "tag_type" },
                principalTable: "tags",
                principalColumns: new[] { "id", "tag_type" },
                onUpdate: ReferentialAction.Cascade,
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_problem_tag_users_added_by_user_id",
                table: "problem_tag",
                column: "added_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_problem_tag_users_removed_by_user_id",
                table: "problem_tag",
                column: "removed_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // The old tagger becomes one run, and every tag it wrote, each carrying its confidence, points at it. The
            // tags without one came with an import or were put on through the old tag manager, which recorded nobody,
            // so they name no origin.
            migrationBuilder.Sql(OldTaggerRunSql);

            // The score and the confidence go, now that every surviving row is a tag the site shows.
            migrationBuilder.DropColumn(
                name: "confidence",
                table: "problem_tag");

            migrationBuilder.DropColumn(
                name: "goodness_of_fit",
                table: "problem_tag");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_problem_tag_model_runs_added_by_run_id_added_by_run_output",
                table: "problem_tag");

            migrationBuilder.DropForeignKey(
                name: "fk_problem_tag_tags_tag_id_tag_type",
                table: "problem_tag");

            migrationBuilder.DropForeignKey(
                name: "fk_problem_tag_users_added_by_user_id",
                table: "problem_tag");

            migrationBuilder.DropForeignKey(
                name: "fk_problem_tag_users_removed_by_user_id",
                table: "problem_tag");

            migrationBuilder.DropTable(
                name: "problem_notes");

            migrationBuilder.DropTable(
                name: "model_runs");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_tags_id_tag_type",
                table: "tags");

            migrationBuilder.DropIndex(
                name: "ix_problem_tag_added_by_run_id_added_by_run_output",
                table: "problem_tag");

            migrationBuilder.DropIndex(
                name: "ix_problem_tag_added_by_user_id",
                table: "problem_tag");

            migrationBuilder.DropIndex(
                name: "ix_problem_tag_removed_by_user_id",
                table: "problem_tag");

            migrationBuilder.DropIndex(
                name: "ix_problem_tag_tag_id_tag_type",
                table: "problem_tag");

            migrationBuilder.DropCheckConstraint(
                name: "ck_problem_tag_key_on_technique",
                table: "problem_tag");

            migrationBuilder.DropCheckConstraint(
                name: "ck_problem_tag_one_origin",
                table: "problem_tag");

            migrationBuilder.DropCheckConstraint(
                name: "ck_problem_tag_person_add_has_time",
                table: "problem_tag");

            migrationBuilder.DropCheckConstraint(
                name: "ck_problem_tag_removed_by_whom",
                table: "problem_tag");

            migrationBuilder.DropColumn(
                name: "added_by_run_output",
                table: "problem_tag");

            migrationBuilder.DropColumn(
                name: "added_at",
                table: "problem_tag");

            migrationBuilder.DropColumn(
                name: "added_by_run_id",
                table: "problem_tag");

            migrationBuilder.DropColumn(
                name: "added_by_user_id",
                table: "problem_tag");

            migrationBuilder.DropColumn(
                name: "is_key",
                table: "problem_tag");

            migrationBuilder.DropColumn(
                name: "removed_at",
                table: "problem_tag");

            migrationBuilder.DropColumn(
                name: "removed_by_user_id",
                table: "problem_tag");

            migrationBuilder.DropColumn(
                name: "tag_type",
                table: "problem_tag");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:comment_reaction_kind", "thumbs_down,thumbs_up")
                .Annotation("Npgsql:Enum:comment_status", "active,deleted,superseded")
                .Annotation("Npgsql:Enum:comment_target_type", "handout,hosted_grade,news,problem,proposal,selection_paper")
                .Annotation("Npgsql:Enum:defense_outcome", "confirmed_the_solution,found_the_mistake,not_enough_help,something_else,was_off")
                .Annotation("Npgsql:Enum:defense_report_category", "gave_away,missed_the_mistake,misunderstood,other,said_something_wrong,tone")
                .Annotation("Npgsql:Enum:document_type", "grading_note,hints,solution,statement")
                .Annotation("Npgsql:Enum:examiner_step", "generate,language_check,leak_check,math_check,route_check")
                .Annotation("Npgsql:Enum:hosted_competition_category", "advanced,elementary,intermediate")
                .Annotation("Npgsql:Enum:language", "cs,en,sk")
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
                .OldAnnotation("Npgsql:Enum:defense_report_category", "gave_away,missed_the_mistake,misunderstood,other,said_something_wrong,tone")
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

            migrationBuilder.AddColumn<int>(
                name: "confidence",
                table: "problem_tag",
                type: "integer",
                nullable: true);

            // Every row Up left is a tag the site shows, so each comes back at the full score
            migrationBuilder.AddColumn<float>(
                name: "goodness_of_fit",
                table: "problem_tag",
                type: "real",
                nullable: false,
                defaultValue: 1f);

            migrationBuilder.CreateIndex(
                name: "ix_problem_tag_tag_id",
                table: "problem_tag",
                column: "tag_id");

            migrationBuilder.AddForeignKey(
                name: "fk_problem_tag_tags_tag_id",
                table: "problem_tag",
                column: "tag_id",
                principalTable: "tags",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
