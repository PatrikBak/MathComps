---
name: add-problems
description: Use this skill when adding a competition's problems to the site database through the bulk-import draft pipeline — registering a brand-new competition in the taxonomy if it isn't there yet, authoring the draft folder (statements + solutions + images, one original language plus translations), and running the bulk-import CLI's dry run until it passes. Trigger phrases — "add a new competition", "import a competition's problems into the DB", "register a competition in the taxonomy", "create a bulk-import draft", "add a round/year of a competition". Do NOT use for editing handouts (use the handout-* skills). The skill ends at the dry run; the real import runs only on the user's explicit say-so.
---

# Add problems (bulk-import draft)

Turn a competition's problems into a validated **draft folder** under `data/problems/` that the bulk-import CLI can import. **Done = the dry run (a plain run, no `--write`) passes, registry and database checks included, with the wanted languages present.** Stop at the dry run by default — only run the real import when the user explicitly tells you to in that instruction.

`data/problems/` is **gitignored** (`data/problems/.gitignore` = `*`) — drafts are local staging input, never committed. The committable artifact is any taxonomy/code change.

The format spec is the single source of truth — read it first: `web/scripts/PREFLIGHT_README.md` (authoring) and `backend/src/MathComps.Cli.BulkImport/README.md` (CLI).

## Draft layout

```
my-draft/
  _meta.yaml        # the competition's path + season / date / language (the original language, e.g. sk)
  p1.sk.md          # problem 1 in its original language (the locale matching _meta's language): statement, optional "<!-- solution -->" and solution, optional "<!-- hint -->" rungs
  p1.cs.md          # problem 1 in another locale (cs, en, …) — a translation; statement-only ok, solution only if the original has one, and then the same hint count as every other language
  p1.yaml           # problem 1's authors / solutionLink / tags — all optional; the file itself is required only for a newly-created problem
  images/           # referenced figures (flat): .svg / .png / .jpg / .jpeg / .webp, each < 2 MB
```

Filenames are `p<number>.<locale>.md`, locale one of `sk` / `cs` / `en`. The file whose locale matches `_meta.yaml`'s `language` is the **original** (verbatim); the rest are translations. Keep `language` set to the true original even when that file is absent from the draft — else a translation gets taken as the original and collides with the stored one.

## What a draft can do

Each problem is matched to the DB by slug (`{edition}-{competitionPath}-{order}`). The one fork is **does it already exist?**

- **New problem** → the import _creates_ it: it needs its original-language body **and** a `pN.yaml`; translations optional.
- **Existing problem** → the import _patches_ it: ship only the bodies you're changing, and `pN.yaml` is optional (omit = leave authors/tags/link untouched). Statement and solution are independent halves, so adding just a solution is fine. Hints are a third piece, but one that ships in every language at once.

| Intent | `pN.<orig>.md` (e.g. `p4.sk.md`) | `pN.<trans>.md` (cs/en) | `pN.yaml` |
| --- | --- | --- | --- |
| Create a new problem | required | optional | required |
| Correct an existing original | the corrected body | optional | optional |
| Add / fix a translation (leave the original) | omit | the translation(s) | optional |
| Add a solution to an existing problem | the body, now with `<!-- solution -->` | — | optional |
| Add hints to an existing problem | the body, now with `<!-- hint -->` rungs | the same rungs, translated | optional |

A full fresh import is `p1..pN` contiguous; a re-import carries any **subset** (e.g. just `p4`, or `p3` + `p7`) since the rest already exist. A draft is just per-problem ops — mix freely; the only cross-problem rule is round contiguity, enforced by the dry run below.

The preflight checks **format only**; the DB-aware dry run is the gate (so it **needs a reachable DB**). It rejects: an import that would leave the round non-contiguous (`round-contiguity`, e.g. a `p5` whose `p4` doesn't exist yet); a problem it would create with no original (`no-original-new-problem`) or no `pN.yaml` (`missing-problem-meta`); and an original in a different language than the stored one (`original-conflict`). **A brand-new problem with only translations is _not_ valid** — translation-only drops require the problem to already exist.

## Step 1 — Register the competition (only if its slug is new)

Check `backend/src/MathComps.Infrastructure/Resources/metadata.shared.json`. If the competition slug isn't there, add it to `metadata.shared.json` and every locale's file, or the registry check fails with "no place in the taxonomy":

- `metadata.shared.json` — a tree of nodes, `{ "nodes": [ { "slug": "csmo", "children": [ … ] } ] }`. Array position = sort order **at every level**, and `children` is omitted at a leaf.
- `metadata.{cs,sk,en}.json` — one `nodes["<path>"] = { shortName, fullName }` entry per node, a path being the slugs from the competition down, hyphen-joined: the competition (`csmo`), each of its categories (`csmo-a`), and each round (`csmo-a-iii`, `memo-i`).

**The shared file and each locale file must list exactly the same paths, outside `mathcomps`** (the site's own competitions, which the database names) — a test asserts it in both directions, so a node added to one and forgotten in the other fails the suite.

Decide the shape. The tree nests as deep as the competition really does — three levels is the deepest anything runs today, not a ceiling:
- **Categories** (age/level bands like `a`,`b`,`z9`) → the competition's `children`, when it has them at all. Each carries its own `nodes["{competition}-{category}"]` name.
- **Rounds** (`i`,`ii`,`iii`, `d1`…) → the `children` of whatever they hang under, which is the category when there is one and the competition otherwise. **Each parent lists only the rounds it actually runs**, so CSMO's Z4 carries just `i`, `ii` while its A carries `i`, `s`, `ii`, `iii`.
- **One flat sitting** — a competition with no sub-rounds (IMO/EGMO) omits `children` entirely; its problems hang off the competition itself, and its own `nodes` entry is the only name needed.

Every slug is lowercase alphanumeric with **no hyphen in it** — a hyphen is what joins a slug to its parent's path, so one inside a slug would make the path ambiguous. Path composition throws on it, and a check constraint refuses the row underneath. A slug of several words joins them with single underscores instead (`school_a`).

**A problem belonging to no competition goes under `mathcomps-proposals`** — a candidate in an organization's pool, which the problem selection picks from. It is registered already, so a draft just names it as its `competition`. Give that draft `visibleSince: 9999-01-01T00:00:00Z`, the embargo that hides the pool from students; the import refuses any other (`proposals-embargo`). It also names the organization whose pool it fills, `organization: mathcomps` for MathComps' own; the import refuses a pool draft naming no organization that exists, and any other draft naming one (`proposals-organization`).

Add a test row for any new competition/round/name to `TaxonomyRegistryTests` (display order, leaf/child shape, name resolution, `Registered_competition_has_no_issues`). A new root also needs its slug in `Shared_roots_are_in_display_order`; the parity sweep walks the registry itself, so it needs no edit.

## Step 2 — Author `_meta.yaml`

```yaml
competition: csmo-b-ii  # the competition's path
season:
  year: 2025        # academic season START year — a SPRING event belongs to the previous autumn's season
date: 2026-03-31    # the round date, YYYY-MM-DD
language: sk        # the draft's original language: sk | cs | en
```

Optionally `visibleSince: 2026-09-14T18:00:00Z` and `solutionsVisibleSince: 2027-01-20T00:00:00+01:00` (see "Embargoing a round" and "Holding back the solutions alone" below).

`competition` is the path from Step 1: the slugs from the root of the taxonomy down to the competition the problems were set in, hyphen-joined, however many that is. `csmo-b-ii` is round II of category B; `memo-i` is a round of a competition with no categories; `imo` is a competition that runs as one flat sitting. Two rules the registry check enforces:

- **Every competition on the path must be registered** — `csmo-b-ii` needs `csmo`, `csmo-b` and `csmo-b-ii` all present in the shared tree and named in every locale, or you get one error per missing one.
- **The competition must be a leaf.** Naming `csmo-b` when it carries rounds fails with "has competitions nested below it" — those rounds are what a draft picks from, since problems hang off a sitting, not off a container.

Season year is the academic start, not the event year: a March-2026 event ⇒ `year: 2025` (ročník = year − 1950, shared across competitions by design — it is not each competition's own edition count).

**Single-occasion competitions — give every round the same `date`.** When a competition runs all its rounds as one event (MEMO Individual + Team, CPSJ I + T, TST d1–d5), every round's `_meta.yaml` must carry the **same date**. The problem list sorts by event **date first** (newest first), then by round order (`OrderByDefaultProblemSort`: season → date → the competition's sort path → problem number). Because date outranks round order, distinct per-paper dates scatter one occasion's papers by date — the later paper sorts ahead of the earlier one (Team before Individual). A shared date collapses the date key so the round-order key takes over and the papers group in round order (Individual before Team). This is a deliberate data-side convention — don't "correct" the shared date to the real distinct per-paper days, it re-breaks the ordering.

**Embargoing a round: `visibleSince`.** An ISO-8601 instant carrying an explicit offset (`Z` or `±HH:MM`) loads a round ahead of the day it opens. The problems land complete, and the archive begins serving them once the instant passes. Omit the field and the round is open the moment it is imported. The draft owns it, so a re-import that drops the field lifts a stored embargo. It is a different axis from `date`, which is the day the round ran and only ever sorts, so an embargoed round can perfectly well have run in the past. It hides the problems and not their figures: those go to public storage at import time under a slug-derived key. **On a round a hosted group runs, the embargo is not the draft's to move.** The import refuses unless the draft's `visibleSince` is the same instant as the round's **stored** `rounds.visible_since`; the offset and the spelling don't matter. Read that value off the DB or off the refusal, which names it, never off the group manifest, whose `closesAt` the check never consults. Declaring the group stamps the embargo from `closesAt` only while the round is still empty, and a group with no `closesAt` stamps one that never lifts. Once problems land, neither side moves it: a differing draft is refused, and so is a re-declared manifest whose `closesAt` differs (one with no `closesAt` is exempt).

**Holding back the solutions alone: `solutionsVisibleSince`.** An instant of the same form loads a round's solutions ahead of the day they may show. Until it passes, the archive serves the round's problems with their statements only, and a search in solutions passes them by, while the AI examiner reads the solutions all along. The draft owns it like `visibleSince`: a re-import that drops it shows the solutions at once. A hosted round or the pool ignores it.

## Step 3 — Write the problems

Each `pN.<lang>.md`: statement (markdown + inline `$…$` / display `$$…$$` TeX), an optional lone `<!-- solution -->` line, then the solution, then optionally one lone `<!-- hint -->` line before each hint, weakest nudge first. Each rung is one concrete step, never a second solution. No frontmatter — metadata lives in `pN.yaml`. Reference images with a **bare** ref — `![alt](images/file.png)` — the only legal query param is `?inline=true` (inline display); `width`/`height`/`scale` on a ref are a preflight error (see "Sizing figures" below). A figure with a caption is written `:::figure[Obr. 1: …]`, then the image on its own line, then a closing `:::` line; panels the source sets side by side go on consecutive lines inside it, and the site draws them in a row. A caption written as a paragraph of its own, under an image or a table, is a preflight error (`loose-figure-caption`). Every `$…$` must render in KaTeX; an odd number of unescaped `$` is an error.

**Include the solutions by default.** When the source carries them, transcribe each problem's solution under `<!-- solution -->` in every language the draft carries, remarks and alternative solutions included. A draft goes statement-only only when the source has no solutions or the user says so.

**A table the source centers goes in as a display-math array** (`$$\begin{array}{ccc}…\hline…\end{array}$$`), since the site draws markdown tables left-aligned. Prose inside a cell takes `\text{…}`.

**Grading note:** a lone `<!-- grading -->` line opens what the examiner marks by (what needs a reason, what needs none), never shown to students. One per problem, in any one language file; an empty section clears the stored note on re-import, a body without one leaves it.

**Statement shape:** the closing question/task is the last sentence of the final text paragraph — not a paragraph of its own. Split it off only when it must follow a block (bullet list, figure, or display math), where there's no sentence to attach it to.

**Transcribe math from a render, not from text extraction.** When the source is a PDF, render its pages to images and read the formulas off the render — the text layer mangles fractions, exponents, and multi-line displays (`bc/a` extracts as `bc a`; a `b³` can read as `b3`/`b2`). Zoom the region to confirm any ambiguous sub/superscript before trusting it. Drop competition-admin lines that aren't part of the problem — "write the solution in language X", per-problem time limits, partial-credit grading notes.

**Multi-language sources** (a competition authored by several countries, e.g. a Czech-Polish-Slovak match) can carry a *different* original language per problem within one round, and the source may even be in a language the site doesn't display (e.g. Polish). The pipeline still wants **one** `language:` per draft, so pick a single canonical original for the round (the source language you transcribed from, or `en` when the real source isn't a display language) and translate the rest — `is_original` is low-value, so don't build per-problem-original machinery for it.

**Figures cut from a PDF** (clip id like `svgselect-region`, or an SVG that's huge for a plain line drawing) often carry the whole page's text as **hidden clipped glyphs** — bloated and embedding unrelated content. Slim to just the figure by dropping the `<defs>` glyph outlines and every `<use>`, keeping the stroked paths. Verify with a before/after render-diff (must be pixel-identical — guards against deleting real labels), and **ask the author before replacing a file they provided**.

**Sizing figures — set the figure's INTRINSIC size, never the ref.** The import auto-stamps `?width=&height=` from the figure's own intrinsic dimensions (SVG root `width`/`height` or viewBox; raster = literal pixel size), and that IS the on-screen size (capped to the column). So the ref stays bare, and you resize by changing the figure itself: an **SVG** → set its root `width`/`height` to the target px keeping the `viewBox` (`width="240" height="240" viewBox="0 0 97.56 97.56"`); a **raster** → resize the pixels (and minify — Pillow `resize` + `quantize(colors=16)` + `save(optimize=True)`; a line drawing shrinks ~96%). The preflight rejects `width`/`height`/`scale`/any query param other than `?inline=true` on a ref (`image-ref-param`): hand-written dimensions are meaningless since the import derives and overrides them, and `scale` has no role on a problem image. So to change the displayed size, resize the figure itself — never the ref. A bloated giant figure → rebuild a small SVG from PDF vectors (the [extract-figures](../extract-figures/SKILL.md) skill) rather than shipping a huge raster.

## Step 4 — Translate to the other languages (fan out)

Generate the original first, preflight it clean, **then** translate. Spawn parallel `general-purpose` sub-agents, each owning a contiguous range, each writing `pN.<target>.md`, with these hard rules:

- Translate only the natural-language prose; render correct target-language math terminology.
- COPY every `$…$` / `$$…$$` span character-for-character (prose inside `\text{…}` may be translated, keep the wrapper).
- Keep `![alt](images/…)`, the `<!-- solution -->` and `<!-- hint -->` lines, and `---` rules byte-identical and in place; same paragraph count; body only.

Then verify in **two passes** — both mandatory, neither self-graded by the translator agent:

1. **Mechanical parity** (deterministic, you run it): per problem, assert original vs translation have equal `$` count, equal `$$` count, byte-identical `$…$`/`$$…$$` span multiset, identical image-ref set, equal `<!-- solution -->`, `<!-- hint -->` and `---` counts, and translation ≠ original. The hint count is also what the preflight enforces (`hint-count-mismatch`), since rung *n* of one language has to be rung *n* of every other.
2. **Independent semantic verification** (fan out fresh `general-purpose` agents, blind to the translators' reasoning, covering **every** problem — not a spot-check): each reads original + translation and hunts meaning differences mechanical parity can't catch — flipped quantifiers (for all / for some, exists), negations, a dropped "distinct", "at most" vs "at least", changed domain/range or conditions, wrong proper names. It reports discrepancies; you triage and fix.

Mechanical parity only proves the math and structure survived; a prose-level meaning flip leaves the math byte-identical and sails through it. The semantic pass is where the real translation bugs surface, so it is not optional.

## Step 5 — Tag the draft

Tag every problem you add, by hand, in its `pN.yaml` `tags:` list, until the new tagging mechanism is in place. Pick only tags you are sure of, and keep **exactly one Area tag**.

The vocabulary is the database's `tags` table, and each tag's English description in `tag_texts` decides the edge cases. The dry run refuses a slug no row in `tags` holds. To read the local vocabulary:

```bash
docker exec -i backend-postgres-1 psql -U postgres -d mathcomps -c "SELECT tag_type, slug, name, description FROM tags JOIN tag_texts ON tag_id = id WHERE language = 'en' ORDER BY tag_type, slug"
```

## Step 6 — Dry run (the goal)

```bash
# Fast inner loop on markdown/KaTeX/images (run from web/):
cd web && npm run draft:preflight -- ../data/problems/my-draft
# Full check (preflight + registry + the whole import, rolled back):
dotnet run --project backend/src/MathComps.Cli.BulkImport -- ./data/problems/my-draft
```

A genuine pass shows the **Database** block (create/reuse competition, season, round) then `No issues.` and `PASS`. The preflight is the fast loop for body errors; the dry run adds the registry + DB checks (including that every tag slug names a tag in the `tags` table). A draft with any error of its own never reaches the database, so its database issues show only once it is clean on its own terms.

**The real import is explicit-only.** Stop at the dry run unless the user tells you to import in that same instruction — don't run it as a default last step, and don't offer to. The import writes to whatever `ConnectionStrings:DefaultConnection` points at, which is **localhost**; promoting to prod needs the connection repointed via the user's tunnel, so that stays user-run. When told to import, run `dotnet run -c Release --project=backend/src/MathComps.Cli.BulkImport -- ./data/problems/my-draft --write` against localhost. For prod or staging, never hand-roll a `dotnet run` with a repointed connection string — `backend/scripts/invoke-tool.sh -e prod bulk-import 'data/problems/my-draft-*' --write` opens the tunnel, injects the connection and takes a glob, so several rounds go in one call; its dry run is the same call without `--write`. It runs the tool from your CWD, so relative draft paths only resolve from the repo root.
