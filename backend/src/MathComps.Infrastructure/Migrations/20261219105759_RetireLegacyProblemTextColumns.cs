using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MathComps.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RetireLegacyProblemTextColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Drop the search index first, since it reads raw_text
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_problem_text_search_trgm;");

            // Drop the statement lookup, rebuilt below without its markdown filter
            migrationBuilder.DropIndex(
                name: "ix_problem_text_statement_lookup",
                table: "problem_texts");

            // Drop the legacy JSON AST
            migrationBuilder.DropColumn(
                name: "parsed_text",
                table: "problem_texts");

            // Drop the legacy TeX source
            migrationBuilder.DropColumn(
                name: "raw_text",
                table: "problem_texts");

            // Every text carries markdown, and a row without it stops the migration
            migrationBuilder.AlterColumn<string>(
                name: "markdown_text",
                table: "problem_texts",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            // Rebuild the statement lookup over every statement
            migrationBuilder.CreateIndex(
                name: "ix_problem_text_statement_lookup",
                table: "problem_texts",
                columns: new[] { "problem_id", "language", "is_original" },
                filter: "document_type = 'statement'")
                .Annotation("Npgsql:IndexInclude", new[] { "markdown_text" });

            // Rebuild the search index over the markdown alone. Raw SQL because the scaffolder can't express the
            // gin_trgm_ops expression index.
            migrationBuilder.Sql(@"
                CREATE INDEX ix_problem_text_search_trgm
                ON problem_texts
                USING gin (immutable_unaccent(markdown_text) gin_trgm_ops);
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Drop the markdown-only search index
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_problem_text_search_trgm;");

            // Drop the statement lookup, rebuilt below with its markdown filter
            migrationBuilder.DropIndex(
                name: "ix_problem_text_statement_lookup",
                table: "problem_texts");

            // Make markdown optional again
            migrationBuilder.AlterColumn<string>(
                name: "markdown_text",
                table: "problem_texts",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            // Bring back the legacy JSON AST column, empty
            migrationBuilder.AddColumn<string>(
                name: "parsed_text",
                table: "problem_texts",
                type: "jsonb",
                nullable: true);

            // Bring back the legacy TeX column, empty
            migrationBuilder.AddColumn<string>(
                name: "raw_text",
                table: "problem_texts",
                type: "text",
                nullable: true);

            // Rebuild the statement lookup over statements that carry markdown
            migrationBuilder.CreateIndex(
                name: "ix_problem_text_statement_lookup",
                table: "problem_texts",
                columns: new[] { "problem_id", "language", "is_original" },
                filter: "document_type = 'statement' AND markdown_text IS NOT NULL")
                .Annotation("Npgsql:IndexInclude", new[] { "markdown_text" });

            // Rebuild the search index over the coalesce
            migrationBuilder.Sql(@"
                CREATE INDEX ix_problem_text_search_trgm
                ON problem_texts
                USING gin (immutable_unaccent(coalesce(markdown_text, raw_text)) gin_trgm_ops);
            ");
        }
    }
}
