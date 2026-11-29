using System;
using MathComps.Domain.Localization;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MathComps.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTagTexts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tag_texts",
                columns: table => new
                {
                    tag_id = table.Column<Guid>(type: "uuid", nullable: false),
                    language = table.Column<Language>(type: "language", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tag_texts", x => new { x.tag_id, x.language });
                    table.ForeignKey(
                        name: "fk_tag_texts_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "tags",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Carry the vocabulary over from approved-tags.json, once. Every tag the file holds gets its kind, and its
            // name and description in each language. A tag the file lacks goes, with its problem_tag rows. The file
            // held English descriptions only, some of them empty, so the rest are written here.
            migrationBuilder.Sql(
                """
                WITH vocabulary (
                    slug, tag_type, name_sk, name_cs, name_en, description_sk, description_cs, description_en
                ) AS (
                    VALUES
                        ('3d-geometry', 'area', '3D geometria', '3D geometrie', '3D Geometry',
                         'Len o geometrii v tradícii Euklida, teda o priamkach, bodoch, uhloch, kružniciach a '
                         'podobne. Samotný priestorový objekt nestačí (napr. štvorsten môže v úlohe vystupovať len '
                         'pre grafové vlastnosti svojich vrcholov a hrán, čo s jeho priestorovou geometriou '
                         'nesúvisí).',
                         'Jen o geometrii v tradici Eukleida, tedy o přímkách, bodech, úhlech, kružnicích a '
                         'podobně. Samotný prostorový objekt nestačí (např. čtyřstěn může v úloze vystupovat jen '
                         'kvůli grafovým vlastnostem svých vrcholů a hran, což s jeho prostorovou geometrií '
                         'nesouvisí).',
                         'This should be only about geometry in the tradition of Euclid, i.e., about lines, '
                         'points, angles, circles, etc. If merely a 3D object is used, that is not enough (e.g., a '
                         '''tetrahedron'' could be used just for its graph-theoretic properties of vertices and '
                         'edges—which has nothing to do with its 3D geometry).'),
                        ('absolute-value', 'type', 'Absolútna hodnota', 'Absolutní hodnota', 'Absolute Value',
                         'Priraď len úlohám, ktoré výslovne pracujú s funkciou absolútnej hodnoty (nie ako so '
                         'zápisom dĺžky vektora či úsečky). Nepriraďuj len preto, že sa v úlohe vyskytuje (kladný) '
                         'rozdiel.',
                         'Přiřaď jen úlohám, které výslovně pracují s funkcí absolutní hodnoty (ne jako se zápisem '
                         'délky vektoru či úsečky). Nepřiřazuj jen proto, že se v úloze vyskytuje (kladný) rozdíl.',
                         'This should be assigned only to problems that explicitly deal with the absolute value '
                         'function (and not as a vector/segment length indicator). Do not assign this just because '
                         'the problem involves a (positive) difference.'),
                        ('algebra', 'area', 'Algebra', 'Algebra', 'Algebra',
                         'Algebra stredoškolských matematických súťaží. Toto kľúčové slovo by mali mať takmer '
                         'všetky úlohy s reálnymi číslami.',
                         'Algebra středoškolských matematických soutěží. Toto klíčové slovo by měly mít téměř '
                         'všechny úlohy s reálnými čísly.',
                         'High school math competition algebra. Almost all problems involving real numbers should '
                         'have this tag.'),
                        ('am-gm-inequality', 'technique', 'AG nerovnosť', 'AG nerovnost', 'AM-GM Inequality',
                         'Riešenia, ktoré používajú nerovnosť medzi aritmetickým a geometrickým priemerom.',
                         'Řešení, která používají nerovnost mezi aritmetickým a geometrickým průměrem.',
                         'Solutions using the inequality between the arithmetic and the geometric mean.'),
                        ('angle-bisector-theorem', 'technique',
                         'Veta o osi uhla', 'Věta o ose úhlu', 'Angle Bisector Theorem',
                         'Vyžaduje sa výslovné použitie v riešení, nestačí samotná prítomnosť osi uhla. Riešenie '
                         'musí výslovne využiť, že os uhla delí protiľahlú stranu v pomere zvyšných dvoch strán.',
                         'Vyžaduje se výslovné použití v řešení, nestačí samotná přítomnost osy úhlu. Řešení musí '
                         'výslovně využít, že osa úhlu dělí protější stranu v poměru zbývajících dvou stran.',
                         'Explicit mention in the solution is required, not just there being a perpendicular angle '
                         'bisector. We need an explicit usage of the fact that the bisector divides a side in the '
                         'ratio of the other sides.'),
                        ('area', 'type', 'Obsah', 'Obsah', 'Area',
                         'Úlohy o obsahu rovinného útvaru.',
                         'Úlohy o obsahu rovinného útvaru.',
                         'Problems about the area of a plane figure.'),
                        ('arithmetic-sequence', 'type',
                         'Aritmetická postupnosť', 'Aritmetická posloupnost', 'Arithmetic Sequence',
                         'Nepriraďuj len preto, že sa v zadaní vyskytujú po sebe idúce čísla; aritmetická '
                         'postupnosť musí byť výslovne spomenutá.',
                         'Nepřiřazuj jen proto, že se v zadání vyskytují po sobě jdoucí čísla; aritmetická '
                         'posloupnost musí být výslovně zmíněna.',
                         'Do not award this just because there are consecutive numbers in the statement; there '
                         'must be an explicit mention of an arithmetic progression.'),
                        ('binomial-coefficient', 'type', 'Kombinačné číslo', 'Kombinační číslo', 'Binomial Coefficient',
                         'Priraď len vtedy, keď sa kombinačné číslo výslovne vyskytuje v zadaní; nepredpokladaj, '
                         'že je v riešení.',
                         'Přiřaď jen tehdy, když se kombinační číslo výslovně vyskytuje v zadání; nepředpokládej, '
                         'že je v řešení.',
                         'Award this only when there is a binomial number in the problem explicitly; do not assume '
                         'it is in the solution.'),
                        ('calculate-value', 'goal', 'Výpočet veličiny', 'Výpočet veličiny', 'Calculate Value',
                         'Napr. vypočítať dĺžku, obvod, uhol a podobne. Použi len vtedy, keď úloha priamo žiada '
                         'vypočítať nejakú hodnotu a *nie je hneď zrejmé, ako ju vypočítať*. Zo zadania musí byť '
                         'jasné, že hodnota je jednoznačne určená a že ťažké je ju z daných údajov vypočítať.',
                         'Např. vypočítat délku, obvod, úhel a podobně. Použij jen tehdy, když úloha přímo žádá '
                         'vypočítat nějakou hodnotu a *není hned zřejmé, jak ji vypočítat*. Ze zadání musí být '
                         'jasné, že hodnota je jednoznačně určená a že těžké je ji z daných údajů vypočítat.',
                         'E.g. calculate the length / circumference / angle / ... Use this only when the problem '
                         'asks us directly to calculate some value where it is *not immediately obvious how to '
                         'calculate it*. It must be clear from the problem statement that the value is uniquely '
                         'determined and that the hard part is calculating it from known information.'),
                        ('cauchy-schwarz-inequality', 'technique',
                         'Cauchyho nerovnosť', 'Cauchyho nerovnost', 'Cauchy-Schwarz Inequality',
                         'Riešenia, ktoré používajú Cauchyho nerovnosť v niektorom z jej tvarov.',
                         'Řešení, která používají Cauchyho nerovnost v některém z jejích tvarů.',
                         'Solutions using the Cauchy-Schwarz inequality, in any of its forms.'),
                        ('centroid', 'type', 'Ťažisko', 'Těžiště', 'Centroid',
                         'Úlohy, ktorých zadanie obsahuje ťažisko, priesečník ťažníc trojuholníka.',
                         'Úlohy, jejichž zadání obsahuje těžiště, průsečík těžnic trojúhelníku.',
                         'Problems whose statement involves the centroid, the point where a triangle''s medians '
                         'meet.'),
                        ('cevas-theorem', 'technique', 'Cevova veta', 'Cevova věta', 'Ceva''s Theorem',
                         'Riešenia, ktoré používajú Cevovu vetu, teda podmienku, kedy sa tri priamky idúce '
                         'vrcholmi trojuholníka pretínajú v jednom bode.',
                         'Řešení, která používají Cevovu větu, tedy podmínku, kdy se tři přímky procházející '
                         'vrcholy trojúhelníku protínají v jednom bodě.',
                         'Solutions using Ceva''s theorem, the condition for three lines through a triangle''s '
                         'vertices to meet in one point.'),
                        ('chinese-remainder-theorem', 'technique',
                         'Čínska zvyšková veta', 'Čínská zbytková věta', 'Chinese Remainder Theorem',
                         'Priraď len úlohám, ktoré vyžadujú abstraktné použitie tejto vety, napríklad na dôkaz '
                         'existencie nejakého čísla. Nepriraďuj len preto, že treba také číslo ručne nájsť v '
                         'špeciálnom prípade.',
                         'Přiřaď jen úlohám, které vyžadují abstraktní použití této věty, například k důkazu '
                         'existence nějakého čísla. Nepřiřazuj jen proto, že je třeba takové číslo ručně najít ve '
                         'speciálním případě.',
                         'Award only to problems that require an abstract usage of this theorem, i.e. when it is '
                         'used to prove the existence of some number. Do not award just because we manually need '
                         'to find such a problem in a special case.'),
                        ('circle-inversion', 'technique',
                         'Kružnicová inverzia', 'Kružnicová inverze', 'Circle Inversion',
                         'Riešenia, ktoré používajú kružnicovú inverziu.',
                         'Řešení, která používají kružnicovou inverzi.',
                         'Solutions using inversion with respect to a circle.'),
                        ('circumcircle', 'type', 'Kružnica opísaná', 'Kružnice opsaná', 'Circumcircle',
                         'Úlohy, ktorých zadanie obsahuje kružnicu opísanú mnohouholníku, najčastejšie '
                         'trojuholníku.',
                         'Úlohy, jejichž zadání obsahuje kružnici opsanou mnohoúhelníku, nejčastěji trojúhelníku.',
                         'Problems whose statement involves the circle through a polygon''s vertices, most often a '
                         'triangle''s.'),
                        ('combinatorial-geometry', 'area',
                         'Kombinatorická geometria', 'Kombinatorická geometrie', 'Combinatorial Geometry',
                         'Vylučuje sa s kľúčovými slovami ''Geometria'' a ''3D geometria''. Príklady pojmov: '
                         'konvexné obaly, ukladanie útvarov, dláždenia, topológia a podobne. Úloha nesmie patriť '
                         'do (syntetickej) geometrie: ak pracuje napr. s dĺžkami, uhlami, obsahmi, bodmi na jednej '
                         'priamke či na jednej kružnici, lepšie sedí ''Geometria'' alebo ''3D geometria''. Úloha s '
                         'týmto kľúčovým slovom patrí aj do oblasti ''Kombinatorika'' (to kľúčové slovo však '
                         'nedostáva, lebo je menej konkrétne).',
                         'Vylučuje se s klíčovými slovy ''Geometrie'' a ''3D geometrie''. Příklady pojmů: konvexní '
                         'obaly, skládání útvarů, dláždění, topologie a podobně. Úloha nesmí patřit do '
                         '(syntetické) geometrie: pokud pracuje např. s délkami, úhly, obsahy, body na jedné '
                         'přímce či na jedné kružnici, lépe sedí ''Geometrie'' nebo ''3D geometrie''. Úloha s '
                         'tímto klíčovým slovem patří i do oblasti ''Kombinatorika'' (to klíčové slovo ale '
                         'nedostává, protože je méně konkrétní).',
                         'This tag is mutually exclusive with the tags ''Geometry'' and ''3D Geometry''. Example '
                         'terms: convex hulls, packings, tessellations, topology, etc. Make sure that the problem '
                         'does not fall under (synthetic) geometry; e.g., if it deals with lengths, angles, areas, '
                         'collinearity, concyclic points, etc., then it''s likely a better fit for ''Geometry'' or '
                         '''3D Geometry''. Also, if a problem is tagged with this, it should also fall under the '
                         'area of ''Combinatorics'' (though it shouldn''t be tagged as such, due to being less '
                         'specific).'),
                        ('combinatorics', 'area', 'Kombinatorika', 'Kombinatorika', 'Combinatorics',
                         'Široká oblasť: kombinatorika stredoškolských matematických súťaží. Patria sem okrem '
                         'iného hry, úlohy na mriežkach, grafy, permutácie, dláždenia, hlavolamy a podobne.',
                         'Široká oblast: kombinatorika středoškolských matematických soutěží. Patří sem mimo jiné '
                         'hry, úlohy na mřížkách, grafy, permutace, dláždění, hlavolamy a podobně.',
                         'A broad area: high school math competition combinatorics. This includes, but is not '
                         'limited to, games, problems on grids, graphs, permutations, tilings, puzzles, etc.'),
                        ('coprime-numbers', 'type', 'Nesúdeliteľné čísla', 'Nesoudělná čísla', 'Coprime Numbers',
                         'Úlohy, ktorých zadanie obsahuje nesúdeliteľné čísla, teda čísla bez spoločného deliteľa '
                         'väčšieho ako 1.',
                         'Úlohy, jejichž zadání obsahuje nesoudělná čísla, tedy čísla bez společného dělitele '
                         'většího než 1.',
                         'Problems whose statement involves coprime numbers, numbers with no common divisor '
                         'greater than 1.'),
                        ('count-solutions', 'goal', 'Počet riešení', 'Počet řešení', 'Count Solutions',
                         'Cieľom je určiť počet riešení (samotné riešenia nájsť netreba, stačí ich počet). Patria '
                         'sem aj úlohy, v ktorých treba počet riešení zhora alebo zdola odhadnúť. Musí ísť naozaj '
                         'o počet riešení, nie o počet niečoho iného.',
                         'Cílem je určit počet řešení (samotná řešení není třeba najít, stačí jejich počet). Patří '
                         'sem i úlohy, ve kterých je třeba počet řešení shora nebo zdola odhadnout. Musí jít '
                         'opravdu o počet řešení, ne o počet něčeho jiného.',
                         'The objective is to find the number of solutions (we do not actually have to find the '
                         'solutions themselves, just their number). This includes problems where we are to place '
                         'an upper or lower bound on the number of solutions. Make sure that the count is the '
                         'count of solutions (and not count of something else).'),
                        ('cryptarithm', 'type', 'Algebrogram', 'Algebrogram', 'Cryptarithm',
                         'Priraď len úlohám, v ktorých treba doplniť chýbajúce číslice do daných políčok tak, aby '
                         'súčet sedel. Nepriraďuj len preto, že sa v úlohe vyskytujú číslice.',
                         'Přiřaď jen úlohám, ve kterých je třeba doplnit chybějící číslice do daných políček tak, '
                         'aby součet seděl. Nepřiřazuj jen proto, že se v úloze vyskytují číslice.',
                         'This should be assigned only to problems that involve filling in missing digits into '
                         'given cells to make a sum work. Do not assign this just because there are digits in a '
                         'problem.'),
                        ('cuboid', 'type', 'Kváder', 'Kvádr', 'Cuboid',
                         'Úlohy, v ktorých je jedným z daných telies kváder (vrátane kocky).',
                         'Úlohy, ve kterých je jedním z daných těles kvádr (včetně krychle).',
                         'Problems where a cuboid (a rectangular box, a cube included) is one of the given solids.'),
                        ('cyclic-quadrilateral', 'type',
                         'Tetivový štvoruholník', 'Tětivový čtyřúhelník', 'Cyclic Quadrilateral',
                         'Úlohy o štvoruholníku, ktorého štyri vrcholy ležia na jednej kružnici.',
                         'Úlohy o čtyřúhelníku, jehož čtyři vrcholy leží na jedné kružnici.',
                         'Problems about a quadrilateral whose four vertices lie on one circle.'),
                        ('digit-sum', 'type', 'Ciferný súčet', 'Ciferný součet', 'Digit Sum',
                         'Úlohy, v ktorých vystupuje ciferný súčet čísla.',
                         'Úlohy, ve kterých vystupuje ciferný součet čísla.',
                         'Problems involving the sum of a number''s digits.'),
                        ('divisibility', 'type', 'Deliteľnosť', 'Dělitelnost', 'Divisibility',
                         'Priraď len vtedy, keď úloha výslovne pracuje s deliteľnosťou.',
                         'Přiřaď jen tehdy, když úloha výslovně pracuje s dělitelností.',
                         'Only award this when the problem explicitly deals with divisibility.'),
                        ('does-solution-exist', 'goal',
                         'Existuje riešenie?', 'Existuje řešení?', 'Does Solution Exist?',
                         'Cieľom je zistiť, či existuje riešenie, teda buď dokázať, že riešenie existuje, alebo '
                         'dokázať, že neexistuje (pre vhodne definované ''riešenie'').',
                         'Cílem je zjistit, zda existuje řešení, tedy buď dokázat, že řešení existuje, nebo '
                         'dokázat, že neexistuje (pro vhodně definované ''řešení'').',
                         'The objective is to find out if there is a solution -- i.e. either prove that a solution '
                         'exists, or prove that a solution does not exist, for suitably defined ''solution''.'),
                        ('drawing-strategy', 'goal', 'Remizujúca stratégia', 'Remízová strategie', 'Drawing Strategy',
                         'Cieľom je pri danej hre (zvyčajne dvoch hráčov) dokázať, že istý hráč môže hrať tak, aby '
                         'neprehral, nech ostatní hráči robia čokoľvek. Predpokladá oblasť ''Kombinatorika'' alebo '
                         '''Kombinatorická geometria''.',
                         'Cílem je u dané hry (obvykle dvou hráčů) dokázat, že jistý hráč může hrát tak, aby '
                         'neprohrál, ať ostatní hráči dělají cokoli. Předpokládá oblast ''Kombinatorika'' nebo '
                         '''Kombinatorická geometrie''.',
                         'The objective is, given a game (usually with 2 players), prove that a certain player can '
                         'play such that they cannot lose, no matter what the other players are doing. Implies the '
                         'area tag ''Combinatorics'' or ''Combinatorial Geometry''.'),
                        ('equation', 'type', 'Rovnica', 'Rovnice', 'Equation',
                         'Toto kľúčové slovo prideľuj prísnejšie. To, že sa nejaká podmienka dá zapísať ako '
                         'rovnica alebo je tak zapísaná, neznamená, že treba priradiť rovnicu. Vyhraď ho úlohám o '
                         'riešení rovnice, napríklad rovníc v reálnych číslach alebo diofantických rovníc.',
                         'Toto klíčové slovo přiděluj přísněji. To, že se nějaká podmínka dá zapsat jako rovnice '
                         'nebo tak zapsaná je, neznamená, že je třeba přiřadit rovnici. Vyhraď ho úlohám o řešení '
                         'rovnice, například rovnic v reálných číslech nebo diofantických rovnic.',
                         'Be a bit stricter when awarding this tag. Just because there is a condition expressible '
                         'or expressed as an equation does not mean you have to assign the equation tag. Reserve '
                         'it for problems involving solving an equation, such as real-valued equations or '
                         'Diophantine equations.'),
                        ('euclids-theorem', 'technique', 'Euklidova veta', 'Euklidova věta', 'Euclid''s Theorem',
                         'Riešenia, ktoré používajú Euklidove vety o pravouhlom trojuholníku (o výške a o '
                         'odvesne).',
                         'Řešení, která používají Euklidovy věty o pravoúhlém trojúhelníku (o výšce a o odvěsně).',
                         'Solutions using Euclid''s theorems on a right triangle, about the altitude to the '
                         'hypotenuse and about a leg.'),
                        ('eulers-totient-function', 'technique',
                         'Eulerova funkcia', 'Eulerova funkce', 'Euler''s Totient Function',
                         'Riešenia, ktoré používajú Eulerovu funkciu φ(n), počet čísel nanajvýš n nesúdeliteľných '
                         's n, alebo Eulerovu vetu na nej založenú.',
                         'Řešení, která používají Eulerovu funkci φ(n), počet čísel nejvýše n nesoudělných s n, '
                         'nebo Eulerovu větu na ní založenou.',
                         'Solutions using Euler''s function φ(n), the count of numbers up to n coprime to n, or '
                         'Euler''s theorem built on it.'),
                        ('excircle', 'type', 'Kružnica pripísaná', 'Kružnice připsaná', 'Excircle',
                         'Úlohy, ktorých zadanie obsahuje kružnicu pripísanú trojuholníku, teda kružnicu, ktorá sa '
                         'dotýka jednej strany a predĺžení zvyšných dvoch.',
                         'Úlohy, jejichž zadání obsahuje kružnici připsanou trojúhelníku, tedy kružnici, která se '
                         'dotýká jedné strany a prodloužení zbývajících dvou.',
                         'Problems whose statement involves a triangle''s excircle, the circle touching one side '
                         'and the extensions of the other two.'),
                        ('extremal-principle', 'technique',
                         'Extremálny princíp', 'Extrémální princip', 'Extremal Principle',
                         'Priraď len úlohám, ktoré túto techniku naozaj používajú, teda výslovne predpokladajú, že '
                         'niečo je najväčšie alebo najmenšie. Je to veľmi jemná technika a patrí len tam, kde je '
                         'taký predpoklad podstatným, netriviálnym krokom riešenia, ako napríklad v dômyselnom '
                         'riešení Sylvestrovej úlohy. Nepriraďuj úlohám, ktoré len spomínajú minimum alebo maximum '
                         'v zadaní či riešení, a už vôbec nie tým, ktoré len žiadajú dokázať alebo určiť, kedy je '
                         'niečo najmenšie alebo najväčšie.',
                         'Přiřaď jen úlohám, které tuto techniku opravdu používají, tedy výslovně předpokládají, '
                         'že něco je největší nebo nejmenší. Je to velmi jemná technika a patří jen tam, kde je '
                         'takový předpoklad podstatným, netriviálním krokem řešení, jako například v důmyslném '
                         'řešení Sylvesterovy úlohy. Nepřiřazuj úlohám, které jen zmiňují minimum nebo maximum v '
                         'zadání či řešení, a už vůbec ne těm, které jen žádají dokázat nebo určit, kdy je něco '
                         'nejmenší nebo největší.',
                         'Award only to problems that actually use this technique by explicitly assuming something '
                         'is maximal or minimal. This is a very subtle technique and should only be awarded where '
                         'such an assumption is an essential, nontrivial step in the solution - for example, as in '
                         'the tricky solution to the Sylvester problem. Do not award this tag to problems that '
                         'merely mention a minimum or maximum in their text or solution, especially not to those '
                         'that simply ask to prove or determine when something is minimal or maximal.'),
                        ('factorial', 'type', 'Faktoriál', 'Faktoriál', 'Factorial',
                         'Úlohy, ktorých zadanie obsahuje faktoriál čísla.',
                         'Úlohy, jejichž zadání obsahuje faktoriál čísla.',
                         'Problems whose statement involves the factorial of a number.'),
                        ('factorization', 'technique', 'Rozklad na súčin', 'Rozklad na součin', 'Factorization',
                         'Priraď len vtedy, keď úloha obsahuje zradný, nezrejmý rozklad na súčin, napríklad '
                         'identitu Sophie Germainovej. Nepriraďuj len preto, že sa v úlohe nejaký rozklad '
                         'vyskytuje, väčšina úloh nejaký má. Toto kľúčové slovo je výlučne pre zradné použitia.',
                         'Přiřaď jen tehdy, když úloha obsahuje záludný, nezřejmý rozklad na součin, například '
                         'identitu Sophie Germainové. Nepřiřazuj jen proto, že se v úloze nějaký rozklad '
                         'vyskytuje, většina úloh nějaký má. Toto klíčové slovo je výhradně pro záludná použití.',
                         'Award only when the problem involves a tricky, unobvious factorization, such as the '
                         'Sophie Germain identity. Do not award this just because there is some factorization in a '
                         'problem - in fact, most problems will have some. This tag is exclusively for tricky '
                         'usages.'),
                        ('fermats-little-theorem', 'technique',
                         'Malá Fermatova veta', 'Malá Fermatova věta', 'Fermat''s Little Theorem',
                         'Riešenia, ktoré používajú malú Fermatovu vetu: a^p ≡ a (mod p) pre prvočíslo p.',
                         'Řešení, která používají malou Fermatovu větu: a^p ≡ a (mod p) pro prvočíslo p.',
                         'Solutions using Fermat''s little theorem: a^p ≡ a (mod p) for a prime p.'),
                        ('fibonacci-sequence', 'type',
                         'Fibonacciho postupnosť', 'Fibonacciho posloupnost', 'Fibonacci Sequence',
                         'Úlohy o Fibonacciho číslach, v ktorých je každý člen súčtom dvoch predchádzajúcich.',
                         'Úlohy o Fibonacciho číslech, ve kterých je každý člen součtem dvou předchozích.',
                         'Problems about the Fibonacci numbers, where each term is the sum of the two before it.'),
                        ('find-all-solutions', 'goal', 'Všetky riešenia', 'Všechna řešení', 'Find All Solutions',
                         'Cieľom je nájsť všetky riešenia (pre vhodne definované ''riešenia''). Napríklad ''urči '
                         'všetky možné hodnoty nejakej vlastnosti či premennej X''.',
                         'Cílem je najít všechna řešení (pro vhodně definovaná ''řešení''). Například ''urči '
                         'všechny možné hodnoty nějaké vlastnosti či proměnné X''.',
                         'The objective is to find all solutions, for suitably defined ''solutions''. For example '
                         'it could be something like ''determine all possible values of some property / variable '
                         'X''.'),
                        ('find-solution', 'goal', 'Nájdi riešenie', 'Najdi řešení', 'Find Solution',
                         'Cieľom je zostrojiť nejaký objekt (nestačí len dokázať jeho existenciu). Je to '
                         'konkrétnejšie ako ''Dôkaz existencie'', preto ak sa hodia obe, použi len toto. '
                         'Nepriraďuj, ak sa dá priradiť ''Geometrická konštrukcia''.',
                         'Cílem je sestrojit nějaký objekt (nestačí jen dokázat jeho existenci). Je to '
                         'konkrétnější než ''Důkaz existence'', proto pokud se hodí obě, použij jen toto. '
                         'Nepřiřazuj, pokud lze přiřadit ''Geometrická konstrukce''.',
                         'The objective is to construct some object (it is not enough to merely prove existence). '
                         'This is more specific than ''Prove Existence'', so use only this tag if both are '
                         'applicable. Do not award this if ''Geometric Construction'' could be awarded.'),
                        ('find-solution-if-exists', 'goal',
                         'Nájdi riešenie, ak existuje', 'Najdi řešení, pokud existuje', 'Find Solution If Exists',
                         'Cieľom je zistiť, či existuje riešenie, a ak áno, nájsť nejaké. Hodí sa len na úlohy, '
                         'pri ktorých nie je jasné, či riešenie existuje. Je to konkrétnejšie ako ''Existuje '
                         'riešenie?'', preto ak sa hodia obe, použi len toto.',
                         'Cílem je zjistit, zda existuje řešení, a pokud ano, nějaké najít. Hodí se jen na úlohy, '
                         'u kterých není jasné, zda řešení existuje. Je to konkrétnější než ''Existuje řešení?'', '
                         'proto pokud se hodí obě, použij jen toto.',
                         'The objective is to find out if there is a solution, and if there is a solution, find '
                         'one. This can only be applied to problems where it is not clear whether a solution '
                         'exists. This is more specific than the tag ''Does Solution Exist?'' so use only this tag '
                         'if both are applicable.'),
                        ('fixed-point', 'type', 'Pevný bod', 'Pevný bod', 'Fixed Point',
                         'Priraď len geometrickým úlohám, v ktorých dokazujeme, že niečo prechádza pevným bodom, '
                         'alebo (zriedka) algebraickým úlohám, ktoré výslovne pracujú s číslami t, pre ktoré f(t) '
                         '= t, či s niečím podobným.',
                         'Přiřaď jen geometrickým úlohám, ve kterých dokazujeme, že něco prochází pevným bodem, '
                         'nebo (zřídka) algebraickým úlohám, které výslovně pracují s čísly t, pro která f(t) = t, '
                         'či s něčím podobným.',
                         'Award only to geometry problems where we are proving that something passes through a '
                         'fixed point, or (rarely) to algebra problems that explicitly deal with numbers t such '
                         'that f(t) = t or something similar.'),
                        ('floor-function', 'type', 'Celá časť', 'Celá část', 'Floor Function',
                         'Úlohy, v ktorých vystupuje celá časť čísla, horná celá časť alebo zlomková časť.',
                         'Úlohy, ve kterých vystupuje celá část čísla, horní celá část nebo zlomková část.',
                         'Problems involving the integer part (floor) of a number, its ceiling or its fractional '
                         'part.'),
                        ('functional-equation', 'area',
                         'Funkcionálna rovnica', 'Funkcionální rovnice', 'Functional Equation',
                         'Úlohy o funkciách určených rovnicou, ktorú spĺňajú: treba nájsť všetky také funkcie '
                         'alebo dokázať vlastnosť, ktorú má každá z nich.',
                         'Úlohy o funkcích určených rovnicí, kterou splňují: je třeba najít všechny takové funkce '
                         'nebo dokázat vlastnost, kterou má každá z nich.',
                         'Problems about functions given by an equation they satisfy: find every such function, or '
                         'prove a property each of them has.'),
                        ('game', 'type', 'Hra', 'Hra', 'Game',
                         'Priraď len úlohám o kombinatorických hrách, zvyčajne dvoch hráčov striedajúcich sa v '
                         'ťahoch (občas o procese jedného hráča), v ktorých treba určiť víťaznú alebo remízovú '
                         'stratégiu, teda cieľ je ''Víťazná stratégia'' alebo ''Remizujúca stratégia''. Nepriraďuj '
                         'len preto, že sa vyskytujú slová ''hra'' alebo ''hrať''; musí ísť o skutočnú hru, ktorej '
                         'stratégia sa skúma.',
                         'Přiřaď jen úlohám o kombinatorických hrách, obvykle dvou hráčů střídajících se v tazích '
                         '(občas o procesu jednoho hráče), ve kterých je třeba určit vítěznou nebo remízovou '
                         'strategii, tedy cíl je ''Vítězná strategie'' nebo ''Remízová strategie''. Nepřiřazuj jen '
                         'proto, že se vyskytují slova ''hra'' nebo ''hrát''; musí jít o skutečnou hru, jejíž '
                         'strategie se zkoumá.',
                         'Award only to combinatorial game problems — typically two players alternating moves '
                         '(occasionally a solitaire process) — where the task is to determine a winning or drawing '
                         'strategy, so the Goal is ''Winning Strategy'' or ''Drawing Strategy''. Do not award just '
                         'because the words ''game'' or ''play'' appear; there must be an actual game whose '
                         'strategy is analyzed.'),
                        ('gcd', 'type', 'Najväčší spoločný deliteľ', 'Největší společný dělitel', 'GCD',
                         'Úlohy, ktorých zadanie obsahuje najväčší spoločný deliteľ čísel.',
                         'Úlohy, jejichž zadání obsahuje největší společný dělitel čísel.',
                         'Problems whose statement involves the greatest common divisor of numbers.'),
                        ('geometric-construction', 'goal',
                         'Geometrická konštrukcia', 'Geometrická konstrukce', 'Geometric Construction',
                         'Úlohou je zostrojiť nejaký geometrický útvar (napr. bod s istými vlastnosťami) len '
                         'pomocou daných nástrojov (napr. kružidla a pravítka). Predpokladá oblasť ''Geometria'' '
                         'alebo ''3D geometria''. Ak sa hodí, uprednostni ho pred ''Nájdi riešenie''.',
                         'Úkolem je sestrojit nějaký geometrický útvar (např. bod s jistými vlastnostmi) jen '
                         'pomocí daných nástrojů (např. kružítka a pravítka). Předpokládá oblast ''Geometrie'' '
                         'nebo ''3D geometrie''. Pokud se hodí, upřednostni ho před ''Najdi řešení''.',
                         'The task is to construct some geometric object (e.g., a point with some properties) '
                         'using only certain tools (e.g., compass and straightedge). Implies the area tag '
                         '''Geometry'' or ''3D Geometry''. Prefer this over ''Find Solution'' if applicable.'),
                        ('geometric-sequence', 'type',
                         'Geometrická postupnosť', 'Geometrická posloupnost', 'Geometric Sequence',
                         'Geometrická postupnosť (každý člen je predchádzajúci vynásobený pevným kvocientom) musí '
                         'byť výslovne spomenutá.',
                         'Geometrická posloupnost (každý člen je předchozí vynásobený pevným kvocientem) musí být '
                         'výslovně zmíněna.',
                         'There must be an explicit mention of a geometric progression, a sequence where each term '
                         'is the previous one times a fixed ratio.'),
                        ('geometry', 'area', 'Geometria', 'Geometrie', 'Geometry',
                         'Len o geometrii v tradícii Euklida, teda o priamkach, bodoch, uhloch, kružniciach a '
                         'podobne.',
                         'Jen o geometrii v tradici Eukleida, tedy o přímkách, bodech, úhlech, kružnicích a '
                         'podobně.',
                         'This should be only about geometry in the tradition of Euclid, i.e., about lines, '
                         'points, angles, circles, etc.'),
                        ('graph-theory', 'area', 'Teória grafov', 'Teorie grafů', 'Graph Theory',
                         'Úlohy o grafoch: vrcholoch spojených hranami, napríklad o priateľstvách medzi ľuďmi, '
                         'cestách medzi mestami či turnaji. Graf môže byť zadaný priamo alebo byť prirodzeným '
                         'modelom situácie.',
                         'Úlohy o grafech: vrcholech spojených hranami, například o přátelstvích mezi lidmi, '
                         'cestách mezi městy či turnaji. Graf může být zadán přímo nebo být přirozeným modelem '
                         'situace.',
                         'Problems about graphs: vertices joined by edges, such as friendships among people, roads '
                         'between cities or a tournament. The graph can be given outright or be the natural model '
                         'of the situation.'),
                        ('grid', 'type', 'Mriežka', 'Mřížka', 'Grid',
                         'Použi, keď úloha obsahuje mriežku bodov alebo iný druh pravidelnej siete.',
                         'Použij, když úloha obsahuje mřížku bodů nebo jiný druh pravidelné sítě.',
                         'Use this if the problem involves a lattice or some other kind of regular grid.'),
                        ('herons-formula', 'technique', 'Herónov vzorec', 'Heronův vzorec', 'Heron''s Formula',
                         'Riešenia, ktoré počítajú obsah trojuholníka z jeho troch strán Herónovým vzorcom.',
                         'Řešení, která počítají obsah trojúhelníku z jeho tří stran Heronovým vzorcem.',
                         'Solutions computing a triangle''s area from its three sides by Heron''s formula.'),
                        ('incircle', 'type', 'Kružnica vpísaná', 'Kružnice vepsaná', 'Incircle',
                         'Úlohy, ktorých zadanie obsahuje kružnicu vpísanú do mnohouholníka, najčastejšie do '
                         'trojuholníka, ktorá sa dotýka všetkých jeho strán.',
                         'Úlohy, jejichž zadání obsahuje kružnici vepsanou do mnohoúhelníku, nejčastěji do '
                         'trojúhelníku, která se dotýká všech jeho stran.',
                         'Problems whose statement involves the circle inscribed in a polygon, most often a '
                         'triangle, touching all its sides.'),
                        ('inequality', 'type', 'Nerovnosť', 'Nerovnost', 'Inequality',
                         'Pre úlohy, v ktorých treba dokázať nerovnosť alebo nájsť maximum či minimum výrazu. '
                         'Nepriraďuj len preto, že sa v úlohe vyskytuje znak nerovnosti.',
                         'Pro úlohy, ve kterých je třeba dokázat nerovnost nebo najít maximum či minimum výrazu. '
                         'Nepřiřazuj jen proto, že se v úloze vyskytuje znak nerovnosti.',
                         'This tag is for problems where the goal is to prove an inequality or to find the maximum '
                         'or minimum of an expression. Do not award this tag just because there is some sort of an '
                         'inequality sign.'),
                        ('invariant', 'technique', 'Invariant', 'Invariant', 'Invariant',
                         'Priraď len vtedy, keď riešenie výslovne skúma niečo, čo sa nemení. Nepriraďuj len preto, '
                         'že úloha spomína nejakú zmenu.',
                         'Přiřaď jen tehdy, když řešení výslovně zkoumá něco, co se nemění. Nepřiřazuj jen proto, '
                         'že úloha zmiňuje nějakou změnu.',
                         'Award only when the solution explicitly involves considering something which does not '
                         'change. Do not award just because the problem contains a mention of a change.'),
                        ('is-it-generally-true', 'goal',
                         'Platí vo všeobecnosti?', 'Platí obecně?', 'Is It Generally True?',
                         'Cieľom je buď dokázať, že isté objekty majú nejakú vlastnosť, alebo nájsť protipríklad.',
                         'Cílem je buď dokázat, že jisté objekty mají nějakou vlastnost, nebo najít protipříklad.',
                         'The objective is to either prove that certain objects satisfy some property, or find a '
                         'counterexample.'),
                        ('iterations', 'type', 'Iterácie', 'Iterace', 'Iterations',
                         'Použi, keď úloha obsahuje proces, ktorý sa opakuje.',
                         'Použij, když úloha obsahuje proces, který se opakuje.',
                         'Use this tag when a problem involves a process that is being repeated.'),
                        ('jensens-inequality', 'technique',
                         'Jensenova nerovnosť', 'Jensenova nerovnost', 'Jensen''s Inequality',
                         'Riešenia, ktoré používajú Jensenovu nerovnosť pre konvexnú alebo konkávnu funkciu.',
                         'Řešení, která používají Jensenovu nerovnost pro konvexní nebo konkávní funkci.',
                         'Solutions using Jensen''s inequality for a convex or concave function.'),
                        ('law-of-cosines', 'technique', 'Kosínusová veta', 'Kosinová věta', 'Law of Cosines',
                         'Vyžaduje sa výslovné použitie v riešení.',
                         'Vyžaduje se výslovné použití v řešení.',
                         'Explicit mention in the solution is required.'),
                        ('law-of-sines', 'technique', 'Sínusová veta', 'Sinová věta', 'Law of Sines',
                         'Vyžaduje sa výslovné použitie v riešení.',
                         'Vyžaduje se výslovné použití v řešení.',
                         'Explicit mention in the solution is required.'),
                        ('lcm', 'type', 'Najmenší spoločný násobok', 'Nejmenší společný násobek', 'LCM',
                         'Úlohy, ktorých zadanie obsahuje najmenší spoločný násobok čísel.',
                         'Úlohy, jejichž zadání obsahuje nejmenší společný násobek čísel.',
                         'Problems whose statement involves the least common multiple of numbers.'),
                        ('locus', 'type', 'Množina bodov', 'Množina bodů', 'Locus',
                         'Úlohy, v ktorých treba určiť množinu všetkých bodov s danou vlastnosťou, napríklad '
                         'všetky možné polohy pohyblivého bodu.',
                         'Úlohy, ve kterých je třeba určit množinu všech bodů s danou vlastností, například '
                         'všechny možné polohy pohyblivého bodu.',
                         'Problems asking for the set of all points with a given property, such as all possible '
                         'positions of a moving point.'),
                        ('logic-problem', 'area', 'Logická úloha', 'Logická úloha', 'Logic Problem',
                         'Úlohy čisto o logike, bez akejkoľvek teórie v pozadí (nejde v nich o čísla ani o '
                         'geometriu, len o čistú logiku).',
                         'Úlohy čistě o logice, bez jakékoli teorie v pozadí (nejde v nich o čísla ani o '
                         'geometrii, jen o čistou logiku).',
                         'Problems that are purely about logic, i.e., there is no underlying theory (it''s not '
                         'about numbers, not about geometry—just pure logic).'),
                        ('mathematical-induction', 'technique',
                         'Matematická indukcia', 'Matematická indukce', 'Mathematical Induction',
                         'Indukcia musí byť spomenutá výslovne, nestačí, že sa v riešení implicitne vyskytuje '
                         'nejaký proces.',
                         'Indukce musí být zmíněna výslovně, nestačí, že se v řešení implicitně vyskytuje nějaký '
                         'proces.',
                         'Induction must be mentioned explicitly, not just implicitly by there being a process.'),
                        ('mean', 'type', 'Priemer', 'Průměr', 'Mean',
                         'Ide o aritmetický alebo geometrický priemer, nie o priemer kružnice.',
                         'Jde o aritmetický nebo geometrický průměr, ne o průměr kružnice.',
                         'Here we mean an arithmetic or geometric mean, not a circle''s diameter.'),
                        ('median', 'type', 'Ťažnica', 'Těžnice', 'Median',
                         'Úlohy, ktorých zadanie obsahuje ťažnicu trojuholníka, úsečku z vrcholu do stredu '
                         'protiľahlej strany.',
                         'Úlohy, jejichž zadání obsahuje těžnici trojúhelníku, úsečku z vrcholu do středu protější '
                         'strany.',
                         'Problems whose statement involves a median of a triangle, the segment from a vertex to '
                         'the midpoint of the opposite side.'),
                        ('menelauss-theorem', 'technique', 'Menelaova veta', 'Menelaova věta', 'Menelaus''s Theorem',
                         'Riešenia, ktoré používajú Menelaovu vetu, teda podmienku, kedy tri body na priamkach '
                         'strán trojuholníka ležia na jednej priamke.',
                         'Řešení, která používají Menelaovu větu, tedy podmínku, kdy tři body na přímkách stran '
                         'trojúhelníku leží na jedné přímce.',
                         'Solutions using Menelaus''s theorem, the condition for three points on the lines of a '
                         'triangle''s sides to be collinear.'),
                        ('miquel-point', 'technique', 'Miquelov bod', 'Miquelův bod', 'Miquel Point',
                         'Riešenia, ktoré používajú Miquelovu vetu alebo Miquelov bod, napríklad spoločný bod '
                         'kružníc opísaných štyrom trojuholníkom úplného štvorstranu.',
                         'Řešení, která používají Miquelovu větu nebo Miquelův bod, například společný bod kružnic '
                         'opsaných čtyřem trojúhelníkům úplného čtyřstranu.',
                         'Solutions using Miquel''s theorem or the Miquel point, such as the common point of the '
                         'circumcircles of a complete quadrilateral''s four triangles.'),
                        ('number-base', 'type', 'Číselná sústava', 'Číselná soustava', 'Number Base',
                         'Použi len vtedy, keď úloha pracuje s inou ako desiatkovou sústavou. Väčšina úloh je v '
                         'desiatkovej sústave, takže toto kľúčové slovo zvyčajne nie je užitočné.',
                         'Použij jen tehdy, když úloha pracuje s jinou než desítkovou soustavou. Většina úloh je v '
                         'desítkové soustavě, takže toto klíčové slovo obvykle není užitečné.',
                         'Use this only when the problem involves a non-decimal system. Since most problems are in '
                         'decimal, this tag is generally not useful.'),
                        ('number-theory', 'area', 'Teória čísel', 'Teorie čísel', 'Number Theory',
                         'Súvisí s prirodzenými a celými číslami, deliteľnosťou, racionalitou a iracionalitou a '
                         'podobne. Samotná prítomnosť celých čísel NESTAČÍ, rozhoduje cieľ úlohy. Teóriu čísel '
                         'vyber, len keď je cieľ naozaj číselno-teoretický (napr. dokázať, že hodnota je druhou '
                         'mocninou celého čísla, je deliteľná alebo je sama celým číslom), aj keď je úloha zadaná '
                         'ako algebraická rovnica. Ak je cieľom niečo spočítať alebo maximalizovať veľkosť '
                         'množiny, ide o kombinatoriku; ak dokázať nerovnosť, ide o algebru, aj keď sú objekty '
                         'celé čísla.',
                         'Souvisí s přirozenými a celými čísly, dělitelností, racionalitou a iracionalitou a '
                         'podobně. Samotná přítomnost celých čísel NESTAČÍ, rozhoduje cíl úlohy. Teorii čísel '
                         'vyber, jen když je cíl opravdu číselně-teoretický (např. dokázat, že hodnota je druhou '
                         'mocninou celého čísla, je dělitelná nebo je sama celým číslem), i když je úloha zadaná '
                         'jako algebraická rovnice. Pokud je cílem něco spočítat nebo maximalizovat velikost '
                         'množiny, jde o kombinatoriku; pokud dokázat nerovnost, jde o algebru, i když jsou '
                         'objekty celá čísla.',
                         'Associated with natural numbers/integers, divisibility, rationality/irrationality, etc. '
                         'The presence of integers alone is NOT enough — let the goal decide. Choose Number Theory '
                         'only when the goal is genuinely number-theoretic (e.g. proving a value is a perfect '
                         'square, divisible, or itself an integer), even when posed as an algebraic equation. If '
                         'the goal is to count or to maximize the size of a set, it is Combinatorics; if to prove '
                         'an inequality, it is Algebra — even when the objects are integers.'),
                        ('optimization-problem', 'goal',
                         'Optimalizačná úloha', 'Optimalizační úloha', 'Optimization Problem',
                         'Úloha, v ktorej hľadáme ''najlepšie'', najmenšie či najväčšie riešenie podľa nejakej '
                         'miery. V kombinatorike to môže byť napríklad najmenší počet krokov k istému výsledku, v '
                         'algebre minimalizácia nejakého výrazu. Je to konkrétnejšie ako ''Nájdi riešenie'' '
                         '(hľadáme najlepšie riešenie, kým pri konštrukčných úlohách hľadáme len nejaké), preto ak '
                         'sa hodia obe, použi len toto.',
                         'Úloha, ve které hledáme ''nejlepší'', nejmenší či největší řešení podle nějaké míry. V '
                         'kombinatorice to může být například nejmenší počet kroků k jistému výsledku, v algebře '
                         'minimalizace nějakého výrazu. Je to konkrétnější než ''Najdi řešení'' (hledáme nejlepší '
                         'řešení, zatímco u konstrukčních úloh hledáme jen nějaké), proto pokud se hodí obě, '
                         'použij jen toto.',
                         'Problem where we are looking for a ''best'' / minimal / maximal solution according to '
                         'some metric. For example, in combinatorics, it could be about the smallest number of '
                         'steps to reach some outcome. In algebra, it could be about minimizing some formula. This '
                         'is more specific than ''Find Solution'' (since we are asking for best solution, whereas '
                         'in constructive problems we are asking only for some solution) -- so if both are '
                         'applicable, use only this tag.'),
                        ('orthocenter', 'type', 'Ortocentrum', 'Ortocentrum', 'Orthocenter',
                         'Úlohy, ktorých zadanie obsahuje ortocentrum trojuholníka, priesečník jeho výšok.',
                         'Úlohy, jejichž zadání obsahuje ortocentrum trojúhelníku, průsečík jeho výšek.',
                         'Problems whose statement involves a triangle''s orthocenter, the point where its '
                         'altitudes meet.'),
                        ('palindrome', 'type', 'Palindróm', 'Palindrom', 'Palindrome',
                         'Úlohy o palindrómoch, číslach alebo slovách, ktoré sa odzadu čítajú rovnako.',
                         'Úlohy o palindromech, číslech nebo slovech, která se pozpátku čtou stejně.',
                         'Problems about palindromes, numbers or words that read the same backwards.'),
                        ('parallelogram', 'type', 'Rovnobežník', 'Rovnoběžník', 'Parallelogram',
                         'Úlohy, v ktorých je jedným z daných útvarov rovnobežník.',
                         'Úlohy, ve kterých je jedním z daných útvarů rovnoběžník.',
                         'Problems where a parallelogram is one of the given figures.'),
                        ('pascals-theorem', 'technique', 'Pascalova veta', 'Pascalova věta', 'Pascal''s Theorem',
                         'Riešenia, ktoré používajú Pascalovu vetu o šesťuholníku vpísanom do kužeľosečky, '
                         'najčastejšie do kružnice.',
                         'Řešení, která používají Pascalovu větu o šestiúhelníku vepsaném do kuželosečky, '
                         'nejčastěji do kružnice.',
                         'Solutions using Pascal''s theorem on a hexagon inscribed in a conic, most often a '
                         'circle.'),
                        ('perimeter', 'type', 'Obvod', 'Obvod', 'Perimeter',
                         'Úlohy o obvode rovinného útvaru.',
                         'Úlohy o obvodu rovinného útvaru.',
                         'Problems about the perimeter of a plane figure.'),
                        ('periodic-sequence', 'type',
                         'Periodická postupnosť', 'Periodická posloupnost', 'Periodic Sequence',
                         'Priraď len úlohám, ktoré výslovne pracujú s periodickou postupnosťou alebo v ktorých '
                         'treba dokázať, že postupnosť je periodická.',
                         'Přiřaď jen úlohám, které výslovně pracují s periodickou posloupností nebo ve kterých je '
                         'třeba dokázat, že posloupnost je periodická.',
                         'Award only to problems where we explicitly deal with either a periodic sequence or are '
                         'proving that a sequence is periodic.'),
                        ('permutation', 'type', 'Permutácia', 'Permutace', 'Permutation',
                         'Priraď len úlohám, ktoré pracujú s permutáciou postupnosti objektov. Nepriraďuj len '
                         'preto, že treba určiť poradie niečoho; samotné slovo ''poradie'' nestačí. Rozdelenie '
                         'množiny do dvojíc alebo skupín je párovanie, nie permutácia.',
                         'Přiřaď jen úlohám, které pracují s permutací posloupnosti objektů. Nepřiřazuj jen proto, '
                         'že je třeba určit pořadí něčeho; samotné slovo ''pořadí'' nestačí. Rozdělení množiny do '
                         'dvojic nebo skupin je párování, ne permutace.',
                         'Award only to problems that deal with a permutation of a sequence of objects. Do not '
                         'award just because a problem involves determining an order of something; the word '
                         '''order'' alone is not enough. Pairing or partitioning a set into pairs or groups is a '
                         'matching, not a permutation.'),
                        ('pigeonhole-principle', 'technique',
                         'Dirichletov princíp', 'Dirichletův princip', 'Pigeonhole Principle',
                         'Priraď len úlohám, ktorých riešenie tento princíp výslovne a netriviálne používa. Musí '
                         'ísť naozaj o netriviálny a podstatný krok riešenia.',
                         'Přiřaď jen úlohám, jejichž řešení tento princip výslovně a netriviálně používá. Musí jít '
                         'opravdu o netriviální a podstatný krok řešení.',
                         'Award only to problems that actually use this principle explicitly in their solution in '
                         'a non-trivial way. Make sure it is truly a non-trivial and essential step in the '
                         'solution.'),
                        ('polynomial', 'type', 'Polynóm', 'Polynom', 'Polynomial',
                         'Použi len vtedy, keď má polynóm v úlohe neznámy alebo premenný stupeň, alebo stupeň '
                         'aspoň 3. Samotný výraz nestačí, napríklad keď len minimalizujeme nejaký výraz.',
                         'Použij jen tehdy, když má polynom v úloze neznámý nebo proměnný stupeň, nebo stupeň '
                         'alespoň 3. Samotný výraz nestačí, například když jen minimalizujeme nějaký výraz.',
                         'Use this tag only if the polynomial mentioned in the problem has an unknown or variable '
                         'degree, or a degree of at least 3. Just having an expression is not enough for this tag, '
                         'such as when merely minimizing an expression.'),
                        ('power-of-a-point', 'technique',
                         'Mocnosť bodu ku kružnici', 'Mocnost bodu ke kružnici', 'Power of a Point',
                         'Riešenia, ktoré používajú mocnosť bodu ku kružnici.',
                         'Řešení, která používají mocnost bodu ke kružnici.',
                         'Solutions using the power of a point with respect to a circle.'),
                        ('prime-numbers', 'type', 'Prvočísla', 'Prvočísla', 'Prime Numbers',
                         'Úlohy, ktorých zadanie obsahuje prvočísla.',
                         'Úlohy, jejichž zadání obsahuje prvočísla.',
                         'Problems whose statement involves prime numbers.'),
                        ('probabilistic-method', 'technique',
                         'Pravdepodobnostná metóda', 'Pravděpodobnostní metoda', 'Probabilistic Method',
                         'Riešenia, ktoré dokazujú existenciu objektu s nejakou vlastnosťou tak, že ukážu, že '
                         'náhodne zvolený objekt ju má s kladnou pravdepodobnosťou, alebo úvahou o priemere.',
                         'Řešení, která dokazují existenci objektu s nějakou vlastností tak, že ukážou, že náhodně '
                         'zvolený objekt ji má s kladnou pravděpodobností, nebo úvahou o průměru.',
                         'Solutions proving that an object with a property exists by showing that a random choice '
                         'has the property with positive probability, or by an averaging argument.'),
                        ('prove-equivalence', 'goal', 'Dôkaz ekvivalencie', 'Důkaz ekvivalence', 'Prove Equivalence',
                         'Cieľom je dokázať ekvivalenciu dvoch tvrdení. Zvyčajne je to konkrétnejšie ako ''Dôkaz '
                         'všeobecného tvrdenia'', preto ak sa hodia obe, použi len toto.',
                         'Cílem je dokázat ekvivalenci dvou tvrzení. Obvykle je to konkrétnější než ''Důkaz '
                         'obecného tvrzení'', proto pokud se hodí obě, použij jen toto.',
                         'The objective is to prove equivalence of two propositions. This is usually more specific '
                         'than ''Prove General Statement'', so use only this tag if both are applicable.'),
                        ('prove-existence', 'goal', 'Dôkaz existencie', 'Důkaz existence', 'Prove Existence',
                         'Cieľom je dokázať existenciu nejakého objektu. Dôkaz nemusí byť konštruktívny (stačí '
                         'dokázať existenciu bez toho, aby sa taký objekt zostrojil).',
                         'Cílem je dokázat existenci nějakého objektu. Důkaz nemusí být konstruktivní (stačí '
                         'dokázat existenci, aniž by se takový objekt sestrojil).',
                         'The objective is to prove the existence of some object. The proof need not necessarily '
                         'be a constructive one (i.e. proving existence without actually constructing one such '
                         'object is fine).'),
                        ('prove-general-statement', 'goal',
                         'Dôkaz všeobecného tvrdenia', 'Důkaz obecného tvrzení', 'Prove General Statement',
                         'Cieľom je dokázať, že isté objekty majú nejakú vlastnosť.',
                         'Cílem je dokázat, že jisté objekty mají nějakou vlastnost.',
                         'The objective is to prove that certain objects satisfy some property.'),
                        ('prove-non-existence', 'goal',
                         'Dôkaz neexistencie', 'Důkaz neexistence', 'Prove Non-existence',
                         'Cieľom je dokázať, že žiaden objekt nemá danú vlastnosť.',
                         'Cílem je dokázat, že žádný objekt nemá danou vlastnost.',
                         'The objective is to prove that no object satisfies the property.'),
                        ('prove-uniqueness', 'goal', 'Dôkaz jednoznačnosti', 'Důkaz jednoznačnosti', 'Prove Uniqueness',
                         'Cieľom je dokázať, že existuje práve jedno riešenie.',
                         'Cílem je dokázat, že existuje právě jedno řešení.',
                         'The objective is to prove that there is exactly one solution.'),
                        ('ptolemys-theorem', 'technique', 'Ptolemaiova veta', 'Ptolemaiova věta', 'Ptolemy''s Theorem',
                         'Riešenia, ktoré používajú Ptolemaiovu vetu alebo Ptolemaiovu nerovnosť o stranách a '
                         'uhlopriečkach štvoruholníka.',
                         'Řešení, která používají Ptolemaiovu větu nebo Ptolemaiovu nerovnost o stranách a '
                         'úhlopříčkách čtyřúhelníku.',
                         'Solutions using Ptolemy''s theorem or Ptolemy''s inequality on the sides and diagonals '
                         'of a quadrilateral.'),
                        ('pythagorean-theorem', 'technique',
                         'Pytagorova veta', 'Pythagorova věta', 'Pythagorean Theorem',
                         'Riešenia, ktoré používajú Pytagorovu vetu alebo vetu k nej obrátenú.',
                         'Řešení, která používají Pythagorovu větu nebo větu k ní obrácenou.',
                         'Solutions using the Pythagorean theorem or its converse.'),
                        ('quadratic', 'type', 'Kvadratický', 'Kvadratický', 'Quadratic',
                         'Úlohy o kvadratickej rovnici, funkcii alebo kvadratickom polynóme zo zadania.',
                         'Úlohy o kvadratické rovnici, funkci nebo kvadratickém polynomu ze zadání.',
                         'Problems about a quadratic equation, function or polynomial given in the statement.'),
                        ('rearrangement-inequality', 'technique',
                         'Permutačná nerovnosť', 'Permutační nerovnost', 'Rearrangement Inequality',
                         'Riešenia, ktoré používajú permutačnú nerovnosť: súčet súčinov je najväčší, keď sú obe '
                         'postupnosti usporiadané rovnako.',
                         'Řešení, která používají permutační nerovnost: součet součinů je největší, když jsou obě '
                         'posloupnosti uspořádané stejně.',
                         'Solutions using the rearrangement inequality: a sum of products is largest when both '
                         'sequences are ordered the same way.'),
                        ('rectangle', 'type', 'Obdĺžnik', 'Obdélník', 'Rectangle',
                         'Úlohy, v ktorých je jedným z daných útvarov obdĺžnik.',
                         'Úlohy, ve kterých je jedním z daných útvarů obdélník.',
                         'Problems where a rectangle is one of the given figures.'),
                        ('recurrence-sequence', 'type',
                         'Rekurentná postupnosť', 'Rekurentní posloupnost', 'Recurrence Sequence',
                         'Použi len vtedy, keď zadanie priamo uvádza rekurentný vzťah. Ak rekurencia nie je hneď '
                         'zrejmá, toto kľúčové slovo nepoužívaj.',
                         'Použij jen tehdy, když zadání přímo uvádí rekurentní vztah. Pokud rekurence není hned '
                         'zřejmá, toto klíčové slovo nepoužívej.',
                         'Use this tag only if the problem statement states the recurrence relation directly. If '
                         'the recurrence is not immediately obvious, do not use this tag.'),
                        ('remainder', 'type', 'Zvyšok po delení', 'Zbytek po dělení', 'Remainder',
                         'Priraď len úlohám, ktoré to výslovne spomínajú, teda zvyšok po delení.',
                         'Přiřaď jen úlohám, které to výslovně zmiňují, tedy zbytek po dělení.',
                         'Award only to problems that mention this explicitly, i.e. the remainder after a '
                         'division.'),
                        ('rhombus', 'type', 'Kosoštvorec', 'Kosočtverec', 'Rhombus',
                         'Úlohy, v ktorých je jedným z daných útvarov kosoštvorec, štvoruholník so štyrmi rovnako '
                         'dlhými stranami.',
                         'Úlohy, ve kterých je jedním z daných útvarů kosočtverec, čtyřúhelník se čtyřmi stejně '
                         'dlouhými stranami.',
                         'Problems where a rhombus, a quadrilateral with four equal sides, is one of the given '
                         'figures.'),
                        ('right-triangle', 'type', 'Pravouhlý trojuholník', 'Pravoúhlý trojúhelník', 'Right Triangle',
                         'Priraď len úlohám, ktoré sú výslovne o pravouhlom trojuholníku (je daný alebo je '
                         'ústredným objektom konfigurácie). Nepriraďuj len preto, že sa niekde na obrázku '
                         'vyskytuje pravý uhol alebo kolmé priamky.',
                         'Přiřaď jen úlohám, které jsou výslovně o pravoúhlém trojúhelníku (je daný nebo je '
                         'ústředním objektem konfigurace). Nepřiřazuj jen proto, že se někde na obrázku vyskytuje '
                         'pravý úhel nebo kolmé přímky.',
                         'Award only to problems that are explicitly about a right triangle (one is given, or is '
                         'the central object of the configuration). Do not award just because a right angle or '
                         'perpendicular lines appear somewhere in the figure.'),
                        ('speed', 'type', 'Rýchlosť', 'Rychlost', 'Speed',
                         'Slovné úlohy o pohybe: rýchlostiach, vzdialenostiach a časoch.',
                         'Slovní úlohy o pohybu: rychlostech, vzdálenostech a časech.',
                         'Word problems about motion: speeds, distances and times.'),
                        ('square', 'type', 'Štvorec', 'Čtverec', 'Square',
                         'Ak úloha obsahuje štvorcovú mriežku, použi namiesto tohto kľúčové slovo ''Mriežka''.',
                         'Pokud úloha obsahuje čtvercovou mřížku, použij místo tohoto klíčové slovo ''Mřížka''.',
                         'If the problem involves a square grid, use the ''Grid'' tag instead of this one.'),
                        ('surface-area', 'type', 'Povrch', 'Povrch', 'Surface Area',
                         'Úlohy o povrchu telesa.',
                         'Úlohy o povrchu tělesa.',
                         'Problems about the surface area of a solid.'),
                        ('system-of-equations', 'type', 'Sústava rovníc', 'Soustava rovnic', 'System of Equations',
                         'Použi, keď zadanie obsahuje výslovnú sústavu aspoň dvoch rovníc, ktoré platia súčasne. '
                         'Rekurentný vzťah (jediná rovnica s indexom, ktorá definuje postupnosť) NIE JE sústava, '
                         'na to slúži ''Rekurentná postupnosť''. Nepoužívaj zároveň toto kľúčové slovo a '
                         '''Rovnica''.',
                         'Použij, když zadání obsahuje výslovnou soustavu alespoň dvou rovnic, které platí '
                         'současně. Rekurentní vztah (jediná rovnice s indexem, která definuje posloupnost) NENÍ '
                         'soustava, na to slouží ''Rekurentní posloupnost''. Nepoužívej zároveň toto klíčové slovo '
                         'a ''Rovnice''.',
                         'Use this tag when there is an explicit system of at least two simultaneous equations in '
                         'the statement. A recurrence relation (a single equation parameterized over an index, '
                         'defining a sequence) is NOT a system — use ''Recurrence Sequence'' for that. Do not use '
                         'both this tag and ''Equation''.'),
                        ('tangent-line', 'type', 'Dotyčnica', 'Tečna', 'Tangent Line',
                         'Úlohy, ktorých zadanie obsahuje dotyčnicu ku kružnici (alebo k inej krivke).',
                         'Úlohy, jejichž zadání obsahuje tečnu ke kružnici (nebo k jiné křivce).',
                         'Problems whose statement involves a line tangent to a circle (or to another curve).'),
                        ('tangential-quadrilateral', 'type',
                         'Dotyčnicový štvoruholník', 'Tečnový čtyřúhelník', 'Tangential Quadrilateral',
                         'Úlohy o štvoruholníku s vpísanou kružnicou, teda kružnicou, ktorá sa dotýka všetkých '
                         'štyroch strán.',
                         'Úlohy o čtyřúhelníku s vepsanou kružnicí, tedy kružnicí, která se dotýká všech čtyř '
                         'stran.',
                         'Problems about a quadrilateral with an inscribed circle, one touching all four sides.'),
                        ('trapezoid', 'type', 'Lichobežník', 'Lichoběžník', 'Trapezoid',
                         'Úlohy, v ktorých je jedným z daných útvarov lichobežník, štvoruholník s dvojicou '
                         'rovnobežných strán.',
                         'Úlohy, ve kterých je jedním z daných útvarů lichoběžník, čtyřúhelník s dvojicí '
                         'rovnoběžných stran.',
                         'Problems where a trapezoid, a quadrilateral with a pair of parallel sides, is one of the '
                         'given figures.'),
                        ('trigonometry', 'area', 'Goniometria', 'Goniometrie', 'Trigonometry',
                         'Algebraické úlohy o goniometrických funkciách.',
                         'Algebraické úlohy o goniometrických funkcích.',
                         'Algebraic problems about the trigonometric functions.'),
                        ('vieta-jumping', 'technique', 'Vieta jumping', 'Vieta jumping', 'Vieta Jumping',
                         'Riešenia, ktoré používajú Vieta jumping: z jedného riešenia kvadratickej diofantickej '
                         'rovnice dajú Vietove vzťahy menšie riešenie, čo vedie k sporu alebo k zostupu.',
                         'Řešení, která používají Vieta jumping: z jednoho řešení kvadratické diofantické rovnice '
                         'dají Vietovy vzorce menší řešení, což vede ke sporu nebo k sestupu.',
                         'Solutions using Vieta jumping: from one solution of a quadratic Diophantine equation, '
                         'Vieta''s formulas give a smaller one, which leads to a contradiction or to a descent.'),
                        ('vietas-formulas', 'technique', 'Vietove vzťahy', 'Vietovy vzorce', 'Vieta''s Formulas',
                         'Riešenia, ktoré používajú Vietove vzťahy medzi koeficientmi polynómu a súčtami a súčinmi '
                         'jeho koreňov.',
                         'Řešení, která používají Vietovy vzorce mezi koeficienty polynomu a součty a součiny jeho '
                         'kořenů.',
                         'Solutions using Vieta''s formulas, which link a polynomial''s coefficients to sums and '
                         'products of its roots.'),
                        ('volume', 'type', 'Objem', 'Objem', 'Volume',
                         'Úlohy o objeme telesa.',
                         'Úlohy o objemu tělesa.',
                         'Problems about the volume of a solid.'),
                        ('winning-strategy', 'goal', 'Víťazná stratégia', 'Vítězná strategie', 'Winning Strategy',
                         'Cieľom je pri danej hre (zvyčajne dvoch hráčov) určiť, ktorý hráč má víťaznú stratégiu, '
                         'alebo dokázať, že ju má daný hráč. Predpokladá oblasť ''Kombinatorika'' alebo '
                         '''Kombinatorická geometria''.',
                         'Cílem je u dané hry (obvykle dvou hráčů) určit, který hráč má vítěznou strategii, nebo '
                         'dokázat, že ji má daný hráč. Předpokládá oblast ''Kombinatorika'' nebo ''Kombinatorická '
                         'geometrie''.',
                         'The objective is, given a game (usually with 2 players), determine which player has the '
                         'winning strategy / prove that a given player has a winning strategy. Implies the area '
                         'tag ''Combinatorics'' or ''Combinatorial Geometry''.')
                ),
                removed AS (
                    DELETE FROM tags WHERE slug NOT IN (SELECT slug FROM vocabulary)
                ),
                stored AS (
                    INSERT INTO tags (id, slug, tag_type)
                    SELECT gen_random_uuid(), slug, tag_type::tag_type
                    FROM vocabulary
                    ON CONFLICT (slug) DO UPDATE SET tag_type = EXCLUDED.tag_type
                    RETURNING id, slug
                )
                INSERT INTO tag_texts (tag_id, language, name, description)
                SELECT stored.id, localized.language, localized.name, localized.description
                FROM vocabulary
                JOIN stored USING (slug)
                CROSS JOIN LATERAL (
                    VALUES
                        ('sk'::language, vocabulary.name_sk, vocabulary.description_sk),
                        ('cs'::language, vocabulary.name_cs, vocabulary.description_cs),
                        ('en'::language, vocabulary.name_en, vocabulary.description_en)
                ) AS localized (language, name, description);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tag_texts");
        }
    }
}
