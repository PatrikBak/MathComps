using MathComps.Domain.Localization;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MathComps.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCompetitionTexts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "competition_texts",
                columns: table => new
                {
                    competition_path = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    language = table.Column<Language>(type: "language", nullable: false),
                    short_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    full_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    url_slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    description = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_competition_texts", x => new { x.competition_path, x.language });
                    table.CheckConstraint("ck_competition_text_names_not_blank", "coalesce(btrim(short_name, E' \\t\\n\\r\\f'), '') <> '' AND coalesce(btrim(full_name, E' \\t\\n\\r\\f'), '') <> ''");
                    table.CheckConstraint("ck_competition_text_optional_not_blank", "(url_slug IS NULL OR coalesce(btrim(url_slug, E' \\t\\n\\r\\f'), '') <> '') AND (description IS NULL OR coalesce(btrim(description, E' \\t\\n\\r\\f'), '') <> '')");
                });

            // The hosted competitions' texts as the taxonomy files carried them, so every standing node keeps exactly
            // the names, URL names and descriptions it was shown under. Keyed by path, so a node nothing has raised
            // yet is registered all the same.
            migrationBuilder.Sql(
                """
                INSERT INTO competition_texts (competition_path, language, short_name, full_name, url_slug, description)
                VALUES
                ('mathcomps', 'sk', 'Mathildovanie', 'MathComps AI súťaže', NULL, NULL),
                ('mathcomps', 'cs', 'Mathildování', 'MathComps AI soutěže', NULL, NULL),
                ('mathcomps', 'en', 'Mathilding', 'MathComps AI competitions', NULL, NULL),
                ('mathcomps-practice', 'sk', 'Skúšobná súťaž', 'Skúšobná súťaž', 'skusobna', NULL),
                ('mathcomps-practice', 'cs', 'Zkušební soutěž', 'Zkušební soutěž', 'zkusebni', NULL),
                ('mathcomps-practice', 'en', 'Practice competition', 'Practice competition', 'practice', NULL),
                ('mathcomps-special', 'sk', 'Špeciálne súťaže', 'Špeciálne súťaže', NULL, NULL),
                ('mathcomps-special', 'cs', 'Speciální soutěže', 'Speciální soutěže', NULL, NULL),
                ('mathcomps-special', 'en', 'Special competitions', 'Special competitions', NULL, NULL),
                ('mathcomps-special-school_a', 'sk', 'Príprava na školské A', 'Príprava na školské A', 'priprava-skolske-a',
                    'Školské kolo MO kategórie A nanečisto, týždeň pred tým ostrým 8. '
                    'decembra. Úlohy sú zhruba na jeho úrovni, Mathilda ti počas súťaže dáva '
                    'spätnú väzbu a body ti udelí človek ako v ostatných súťažiach.'),
                ('mathcomps-special-school_a', 'cs', 'Příprava na školní A', 'Příprava na školní A', 'priprava-skolni-a',
                    'Školní kolo MO kategorie A nanečisto, týden před tím ostrým 8. prosince. '
                    'Úlohy jsou zhruba na jeho úrovni, Mathilda ti během soutěže dává zpětnou '
                    'vazbu a body ti udělí člověk jako v ostatních soutěžích.'),
                ('mathcomps-special-school_a', 'en', 'School round A warm-up', 'School round A warm-up', 'school-round-a-warm-up',
                    'A mock of the Mathematical Olympiad''s school round A, the week before '
                    'the real one on 8 December. The problems are roughly at its level, '
                    'Mathilda gives you feedback during the competition, and a person awards '
                    'the points, as in the other competitions.'),
                ('mathcomps-elementary', 'sk', 'Základná', 'Základná kategória', NULL, NULL),
                ('mathcomps-elementary', 'cs', 'Základní', 'Základní kategorie', NULL, NULL),
                ('mathcomps-elementary', 'en', 'Elementary', 'Elementary category', NULL, NULL),
                ('mathcomps-elementary-september', 'sk', 'September', 'September', 'zakladna-september', NULL),
                ('mathcomps-elementary-september', 'cs', 'Září', 'Září', 'zakladni-zari', NULL),
                ('mathcomps-elementary-september', 'en', 'September', 'September', 'elementary-september', NULL),
                ('mathcomps-elementary-october', 'sk', 'Október', 'Október', 'zakladna-oktober', NULL),
                ('mathcomps-elementary-october', 'cs', 'Říjen', 'Říjen', 'zakladni-rijen', NULL),
                ('mathcomps-elementary-october', 'en', 'October', 'October', 'elementary-october', NULL),
                ('mathcomps-elementary-november', 'sk', 'November', 'November', 'zakladna-november', NULL),
                ('mathcomps-elementary-november', 'cs', 'Listopad', 'Listopad', 'zakladni-listopad', NULL),
                ('mathcomps-elementary-november', 'en', 'November', 'November', 'elementary-november', NULL),
                ('mathcomps-elementary-december', 'sk', 'December', 'December', 'zakladna-december', NULL),
                ('mathcomps-elementary-december', 'cs', 'Prosinec', 'Prosinec', 'zakladni-prosinec', NULL),
                ('mathcomps-elementary-december', 'en', 'December', 'December', 'elementary-december', NULL),
                ('mathcomps-intermediate', 'sk', 'Stredná', 'Stredná kategória', NULL, NULL),
                ('mathcomps-intermediate', 'cs', 'Střední', 'Střední kategorie', NULL, NULL),
                ('mathcomps-intermediate', 'en', 'Intermediate', 'Intermediate category', NULL, NULL),
                ('mathcomps-intermediate-september', 'sk', 'September', 'September', 'stredna-september', NULL),
                ('mathcomps-intermediate-september', 'cs', 'Září', 'Září', 'stredni-zari', NULL),
                ('mathcomps-intermediate-september', 'en', 'September', 'September', 'intermediate-september', NULL),
                ('mathcomps-intermediate-october', 'sk', 'Október', 'Október', 'stredna-oktober', NULL),
                ('mathcomps-intermediate-october', 'cs', 'Říjen', 'Říjen', 'stredni-rijen', NULL),
                ('mathcomps-intermediate-october', 'en', 'October', 'October', 'intermediate-october', NULL),
                ('mathcomps-intermediate-november', 'sk', 'November', 'November', 'stredna-november', NULL),
                ('mathcomps-intermediate-november', 'cs', 'Listopad', 'Listopad', 'stredni-listopad', NULL),
                ('mathcomps-intermediate-november', 'en', 'November', 'November', 'intermediate-november', NULL),
                ('mathcomps-intermediate-december', 'sk', 'December', 'December', 'stredna-december', NULL),
                ('mathcomps-intermediate-december', 'cs', 'Prosinec', 'Prosinec', 'stredni-prosinec', NULL),
                ('mathcomps-intermediate-december', 'en', 'December', 'December', 'intermediate-december', NULL),
                ('mathcomps-advanced', 'sk', 'Pokročilá', 'Pokročilá kategória', NULL, NULL),
                ('mathcomps-advanced', 'cs', 'Pokročilá', 'Pokročilá kategorie', NULL, NULL),
                ('mathcomps-advanced', 'en', 'Advanced', 'Advanced category', NULL, NULL),
                ('mathcomps-advanced-september', 'sk', 'September', 'September', 'pokrocila-september', NULL),
                ('mathcomps-advanced-september', 'cs', 'Září', 'Září', 'pokrocila-zari', NULL),
                ('mathcomps-advanced-september', 'en', 'September', 'September', 'advanced-september', NULL),
                ('mathcomps-advanced-october', 'sk', 'Október', 'Október', 'pokrocila-oktober', NULL),
                ('mathcomps-advanced-october', 'cs', 'Říjen', 'Říjen', 'pokrocila-rijen', NULL),
                ('mathcomps-advanced-october', 'en', 'October', 'October', 'advanced-october', NULL),
                ('mathcomps-advanced-november', 'sk', 'November', 'November', 'pokrocila-november', NULL),
                ('mathcomps-advanced-november', 'cs', 'Listopad', 'Listopad', 'pokrocila-listopad', NULL),
                ('mathcomps-advanced-november', 'en', 'November', 'November', 'advanced-november', NULL),
                ('mathcomps-advanced-december', 'sk', 'December', 'December', 'pokrocila-december', NULL),
                ('mathcomps-advanced-december', 'cs', 'Prosinec', 'Prosinec', 'pokrocila-prosinec', NULL),
                ('mathcomps-advanced-december', 'en', 'December', 'December', 'advanced-december', NULL),
                ('mathcomps-proposals', 'sk', 'Návrhy', 'Návrhy úloh', 'navrhy', NULL),
                ('mathcomps-proposals', 'cs', 'Náměty', 'Náměty úloh', 'namety', NULL),
                ('mathcomps-proposals', 'en', 'Proposals', 'Problem proposals', 'proposals', NULL);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "competition_texts");
        }
    }
}
